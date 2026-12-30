using System;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria.ModLoader;
using TerraVoxel.Core;
using TerraVoxel.Rendering;

namespace VoxelPickupStacking;

public sealed class VoxelPickupStacking : Mod
{
    public override void Load()
    {
        var version = ModLoader.GetMod("TerraVoxel").Version;
        if (version != new Version(0, 1, 146) && version != new Version(0, 1, 149)) {
            Logger.Warn($"Pickup stacking inactive for unverified TerraVoxel {version}.");
            return;
        }
        MonoModHooks.Modify(typeof(PickupLabels).GetMethod(nameof(PickupLabels.Add)), Patch);
        Logger.Info("Pickup stacking active for the full label lifetime.");
    }

    private static void Patch(ILContext il)
    {
        var code = il.Body.Instructions;
        var age = code.Single(i => i.OpCode == OpCodes.Ldc_R4 && (float)i.Operand == 0.65f &&
            i.Previous.Operand is FieldReference f && f.Name == "Age");
        var distance = code.Single(i => i.OpCode == OpCodes.Ldc_R4 && (float)i.Operand == 0.0169f &&
            i.Previous.Operand is MethodReference m && m.Name == "DistanceSquared");

        // TerraVoxel already resets Age and adds the actual quantity on a match.
        age.Operand = PickupLabels.Lifetime;
        var cursor = new ILCursor(il);
        cursor.Goto(distance, MoveType.After);
        cursor.EmitDelegate<Func<float, float>>(DistanceLimit);
    }

    private static float DistanceLimit(float original)
    {
        // Read the live setting so switching layouts does not require a reload.
        var config = ModContent.GetInstance<VoxelConfig>();
        return config?.PickupText switch {
            PickupTextPosition.BottomLeft or PickupTextPosition.BesideHotbar or
                PickupTextPosition.BelowBuffs => float.PositiveInfinity,
            _ => original
        };
    }
}
