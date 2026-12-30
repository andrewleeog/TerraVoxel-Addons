using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Mono.Cecil;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;

namespace VoxelSmartCrosshair;

public sealed class VoxelSmartCrosshair : Mod
{
    // Coalesce adjacent pixels of equal opacity once, outside the draw loop.
    private static readonly (Rectangle Rect, float Alpha)[] Ring = BuildRing();

    public override void Load()
    {
        var voxel = ModLoader.GetMod("TerraVoxel");
        if (voxel.Version != new Version(0,1,149)) {
            Logger.Warn($"Smart crosshair inactive for unverified TerraVoxel {voxel.Version}.");
            return;
        }
        var type = voxel.Code.GetType("TerraVoxel.Core.VoxelGame", true);
        var overlay = type.GetMethod("DrawOverlay", BindingFlags.Instance |
            BindingFlags.NonPublic | BindingFlags.Public);
        MonoModHooks.Modify(overlay, Patch);
        Logger.Info("Smart Cursor circle enabled.");
    }

    private static void Patch(ILContext il)
    {
        // Limit changes to the two arms between the setting check and hammer hint.
        var draws = il.Body.Instructions
            .SkipWhile(i => i.Operand is not FieldReference f || f.Name != "ShowCrosshair")
            .TakeWhile(i => i.Operand is not MethodReference m || m.Name != "DrawHammerShape")
            .Where(i => i.OpCode == OpCodes.Callvirt && i.Operand is MethodReference m &&
                m.DeclaringType.FullName == typeof(SpriteBatch).FullName && m.Name == "Draw" &&
                m.Parameters.Count == 3 && m.Parameters[0].ParameterType.FullName == typeof(Texture2D).FullName &&
                m.Parameters[1].ParameterType.FullName == typeof(Rectangle).FullName &&
                m.Parameters[2].ParameterType.FullName == typeof(Color).FullName).ToArray();
        if (draws.Length != 2) throw new InvalidOperationException("Unexpected crosshair layout.");
        foreach (var draw in draws) {
            var c = new ILCursor(il);
            c.Goto(draw);
            c.Remove();
            c.EmitDelegate<Action<SpriteBatch,Texture2D,Rectangle,Color>>(DrawArm);
        }
    }

    private static void DrawArm(SpriteBatch batch, Texture2D pixel, Rectangle arm, Color tint)
    {
        if (!Main.SmartCursorWanted) {
            batch.Draw(pixel, arm, tint);
            return;
        }
        // Both arms have the same center, including in the shoulder camera.
        if (arm.Width <= arm.Height) return;
        var center = arm.Center;
        foreach (var span in Ring) {
            var rect = span.Rect;
            rect.Offset(center.X,center.Y);
            batch.Draw(pixel, rect, tint * span.Alpha);
        }
    }

    private static (Rectangle,float)[] BuildRing()
    {
        var spans = new List<(Rectangle,float)>();
        for (int y = -7; y < 7; y++) {
            int start = -7, last = 0;
            for (int x = -7; x <= 7; x++) {
                float radius = MathF.Sqrt((x+.5f)*(x+.5f) + (y+.5f)*(y+.5f));
                int alpha = x == 7 ? 0 : (int)MathF.Round(4 * Math.Clamp(1.5f - MathF.Abs(radius-6f), 0f, 1f));
                if (alpha == last) continue;
                if (last > 0) spans.Add((new Rectangle(start,y,x-start,1),last*.25f));
                start = x;
                last = alpha;
            }
        }
        return spans.ToArray();
    }
}
