using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.ModLoader;
using TerraVoxel.World;
using TerraVoxel.Core;

namespace VoxelHousing;

public sealed class VoxelHousing : Mod
{
    const RoomNeed Furniture = RoomNeed.Table | RoomNeed.Chair;
    const BindingFlags Methods = BindingFlags.Static | BindingFlags.Instance |
        BindingFlags.Public | BindingFlags.NonPublic;
    readonly ConditionalWeakTable<TerrainGenerator, Cache> caches = new();
    readonly ConditionalWeakTable<Room, object> rejected = new();
    bool warned;

    public override void Load()
    {
        var voxel = ModLoader.GetMod("TerraVoxel");
        if (voxel.Version != new Version(0, 1, 146) && voxel.Version != new Version(0, 1, 149)) {
            Logger.Warn("Housing filter inactive for unverified TerraVoxel " + voxel.Version);
            return;
        }
        var query = voxel.Code.GetType("TerraVoxel.World.HousingQuery", true);
        var host = voxel.Code.GetType("TerraVoxel.Core.VoxelGame+TownHost", true);
        // Only NPC decisions use the wrapper. Beds, blueprint scans and building
        // tools still call the unmodified room checker directly.
        foreach (var (type,name,count) in new[] {
            (typeof(HouseScan),"Check",1), (query,"Cast",4),
            (query,"AtDoor",2), (host,"Grant",1)
        }) {
            MonoModHooks.Modify(type.GetMethod(name,Methods), il => {
                var calls = il.Body.Instructions.Where(i => i.OpCode == OpCodes.Call &&
                    i.Operand is MethodReference m && m.Name == "Check" &&
                    m.DeclaringType.FullName == typeof(TownRooms).FullName).ToArray();
                if (calls.Length != count) throw new InvalidOperationException("Unexpected housing code in " + name);
                foreach (var call in calls) {
                    var c = new ILCursor(il);
                    c.Goto(call);
                    c.Remove();
                    c.EmitDelegate<Func<VoxelWorld,int,int,int,int,Room>>(Check);
                }
            });
        }
        MonoModHooks.Modify(typeof(VoxelGame).GetMethod("HousingAnswer",Methods), il => {
            var c = new ILCursor(il);
            var ordinary = c.DefineLabel();
            c.Emit(OpCodes.Ldarg_1);
            c.EmitDelegate<Func<Room,bool>>(r => r != null && rejected.TryGetValue(r, out _));
            c.Emit(OpCodes.Brfalse, ordinary);
            c.Emit(OpCodes.Ldstr, "Natural room. Move a table or chair to a new spot to make this NPC housing.");
            c.Emit(OpCodes.Ret);
            c.MarkLabel(ordinary);
        });
        Logger.Info("Housing filter active for NPC scans, housing queries and assignments.");
    }

    Room Check(VoxelWorld world, int x, int y, int z, int limit)
    {
        var room = TownRooms.Check(world,x,y,z,limit);
        if (room == null || !room.IsHouse) return room;
        try {
            var objects = new List<ObjectRef>();
            Bounds(room, out var center, out int across, out int up);
            world.ObjectsNear(center.x,center.y,center.z,across,up,objects,false);
            var generator = world.Generator;
            var cache = caches.GetValue(generator, _ => new Cache());
            if (Natural(room, objects, o => cache.Generated(generator,o))) {
                rejected.GetValue(room, _ => new object());
                room.HasHome = false;
            }
        } catch (Exception e) {
            if (!warned) Logger.Warn("Cannot verify generated furniture. Keeping original housing result. " + e);
            warned = true;
        }
        return room;
    }

    // TerraVoxel 0.1.146 and 0.1.149 CellKey packs signed 22-bit X/Z and biased 20-bit Y.
    static void Bounds(Room r, out (int x,int y,int z) center, out int across, out int up)
    {
        int x0=r.HomeX,x1=x0,y0=r.HomeY,y1=y0,z0=r.HomeZ,z1=z0;
        foreach (long key in r.Inside) {
            int x=(int)(key>>42), z=(int)((key<<22)>>42), y=(int)(key&0xfffff)-524288;
            x0=Math.Min(x0,x); x1=Math.Max(x1,x);
            y0=Math.Min(y0,y); y1=Math.Max(y1,y);
            z0=Math.Min(z0,z); z1=Math.Max(z1,z);
        }
        center=((x0+x1)/2,(y0+y1)/2,(z0+z1)/2);
        across=Math.Max(x1-x0,z1-z0)/2+12;
        up=(y1-y0)/2+12;
    }

    internal static bool Natural(Room room, List<ObjectRef> objects, Func<ObjectRef,bool> generated)
    {
        RoomNeed found = 0;
        foreach (var o in objects) {
            var kind = o.Kind;
            if (kind == null || kind.Door) continue;
            var need = kind.Room & Furniture;
            if (kind.Tile < 0 && TownRooms.Nameless != null) {
                var (role,width,height) = TownRooms.Nameless(kind.Key);
                need = role & Furniture;
                if (need == 0) continue;
                kind = new ObjectKind { Wide = Math.Max(1,width), Tall = Math.Max(1,height) };
            }
            if (need == 0) continue;
            ObjectShape.Cells(o.Placed,kind,o.ColumnX,o.ColumnZ,
                out int x0,out int y0,out int z0,out int x1,out int y1,out int z1);
            bool inside=false;
            for (int y=y0;y<=y1 && !inside;y++)
                for (int z=z0;z<=z1 && !inside;z++)
                    for (int x=x0;x<=x1;x++)
                        if (room.Contains(x,y,z)) { inside=true; break; }
            if (!inside) continue;
            if (!generated(o)) return false;
            found |= need;
        }
        return found == Furniture;
    }

    // Keep only reference object locations and kinds, never live world chunks.
    sealed class Cache
    {
        readonly Dictionary<(int,int,int),PlacedObject[]> sections = new();
        public bool Generated(TerrainGenerator generator, ObjectRef o)
        {
            int section = Column.SectionOf(Column.ChunkIndex(o.Y));
            var key = (o.ColumnX,o.ColumnZ,section);
            lock (sections) {
                if (!sections.TryGetValue(key,out var original)) {
                    original = generator.Generate(o.ColumnX,o.ColumnZ,section).Objects;
                    if (sections.Count >= 1024) sections.Clear();
                    sections.Add(key,original);
                }
                foreach (var p in original)
                    if (p.X == o.Placed.X && p.Z == o.Placed.Z && p.Y == o.Y &&
                        p.Kind == o.Placed.Kind) return true;
                return false;
            }
        }
    }
}

