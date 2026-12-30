using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.ModLoader;

namespace VoxelVisibleSpawns;

public sealed class VoxelVisibleSpawns : Mod
{
    private const string Mobs = "TerraVoxel.Physics.Mobs";
    private const string Game = "TerraVoxel.Core.VoxelGame";
    private const string Vector = "Microsoft.Xna.Framework.Vector3";

    public override void Load()
    {
        var voxel = ModLoader.GetMod("TerraVoxel");
        if (voxel.Version != new Version(0, 1, 146) && voxel.Version != new Version(0, 1, 149)) {
            Logger.Warn($"TerraVoxel {voxel.Version} is unverified. No visibility changes applied.");
            return;
        }
        Install(voxel.Code);
        Logger.Info("Visible spawns enabled at 30 blocks. Applied 15 checks in 9 spawn methods.");
    }

    internal static void Install(Assembly assembly)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        foreach (var (type, name, args) in new[] {
            (Mobs, "FindSpotR20", 5), (Mobs, "FindCaveSpot", 4),
            (Mobs, "FindEventSurface", 5), (Mobs, "SkySpot", 4),
            (Mobs, "FitEncounter", 6), (Mobs, "PatrolSpot", 4),
            (Mobs, "FindSpawnSpot", 6), (Mobs, "FindSpawnSpot", 5),
            (Game, "SpawnSurfaceFight", 2)
        }) {
            var method = assembly.GetType(type, true).GetMethods(flags)
                .Single(m => m.Name == name && m.GetParameters().Length == args);
            MonoModHooks.Modify(method, Patch);
        }
    }

    // Preserve the original verdict inside the radius, including hidden spawns.
    internal static bool Reject(bool seen, Vector3 player, Vector3 feet) =>
        seen && !(Vector3.DistanceSquared(player, feet) >= 30f * 30f);

    private static void Patch(ILContext il)
    {
        var method = il.Method;
        var name = method.Name.Split(':').Last();
        bool surface = name == "SpawnSurfaceFight";
        int offset = method.HasThis ? 0 : 1;
        var player = method.Parameters[offset + (surface ? 0 : 1)];
        var checks = il.Body.Instructions.Where(i =>
            i.Operand is MethodReference m && m.DeclaringType.FullName == Mobs &&
            (m.Name == "SeenR20" || m.Name == "Seen") &&
            m.Parameters.Count == 2 && m.Parameters[1].ParameterType.FullName == Vector).ToArray();
        int expected = name switch {
            "FitEncounter" => 4,
            "FindSpotR20" or "PatrolSpot" => 2,
            "FindSpawnSpot" when method.Parameters.Count - offset == 6 => 2,
            _ => 1
        };
        if (checks.Length != expected || player.ParameterType.FullName != Vector)
            throw new InvalidOperationException($"Unexpected spawn method {method.Name} ({checks.Length}/{expected}, {player.ParameterType.FullName})");

        foreach (var call in checks) {
            // Reload the base position, even when the original ray targets the head.
            var origin = call.Previous;
            int budget = 18;
            while (origin != null && budget-- > 0) {
                if (origin.OpCode == OpCodes.Ldobj && origin.Operand is TypeReference t &&
                    t.FullName == Vector && origin.Previous.Operand is ParameterDefinition p &&
                    p.Index == method.Parameters.Count - 1) break;
                if ((origin.OpCode == OpCodes.Ldloc_S || origin.OpCode == OpCodes.Ldloc) &&
                    origin.Operand is VariableDefinition v && v.VariableType.FullName == Vector) break;
                origin = origin.Previous;
            }
            if (origin == null || budget < 0)
                throw new InvalidOperationException("Missing candidate position in " + method.Name);
            var c = new ILCursor(il);
            c.Goto(call, MoveType.After);
            c.Emit(OpCodes.Ldarg, player);
            if (origin.OpCode == OpCodes.Ldobj) {
                c.Emit(OpCodes.Ldarg, method.Parameters[method.Parameters.Count - 1]);
                c.Emit(OpCodes.Ldobj, (TypeReference)origin.Operand);
            } else {
                c.Emit(OpCodes.Ldloc, (VariableDefinition)origin.Operand);
            }
            c.EmitDelegate<Func<bool, Vector3, Vector3, bool>>(Reject);
        }
    }
}

