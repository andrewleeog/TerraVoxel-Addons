using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria.ID;
using Terraria.ModLoader;
using TerraVoxel.Physics;
using TerraVoxel.World;

namespace VoxelAmethystHoming;

public sealed class VoxelAmethystHoming : Mod
{
    private const float Range = 500f / 16f;
    private const float SpeedUnit = 60f / 16f; // pixels/tick to blocks/second

    public override void Load()
    {
        var version = ModLoader.GetMod("TerraVoxel").Version;
        if (version != new Version(0, 1, 149)) {
            Logger.Warn($"Amethyst homing inactive for unverified TerraVoxel {version}.");
            return;
        }
        var fly = typeof(Shots).GetMethod("Fly", BindingFlags.NonPublic | BindingFlags.Instance);
        MonoModHooks.Add(fly, Guide);
        Logger.Info("Amethyst Bolt homing enabled.");
    }

    private delegate bool Fly(Shots self, VoxelWorld world, Mobs mobs, ref Shot shot,
        in ShotKind kind, float step);

    private static bool Guide(Fly original, Shots self, VoxelWorld world, Mobs mobs,
        ref Shot shot, in ShotKind kind, float step)
    {
        if (kind.Id == ProjectileID.AmethystBolt && !kind.Hostile && step > 0) {
            int target = mobs.NearestTo(shot.Position, Range, true, world, false);
            if (target >= 0)
                Steer(ref shot.Velocity, mobs.MiddleOf(target) - shot.Position, step);
        }
        return original(self, world, mobs, ref shot, in kind, step);
    }

    // Adapt the ordinary gem staff homing curve to TerraVoxel's 3D flight steps.
    private static void Steer(ref Vector3 velocity, Vector3 offset, float step)
    {
        float distance = offset.Length();
        float speed = velocity.Length() / SpeedUnit;
        if (distance < 0.0001f || distance > Range || speed < 0.0001f)
            return;

        float ticks = Math.Min(1f, step * 60f);
        Vector3 forward = Vector3.Normalize(velocity);
        Vector3 aim = offset / distance;
        float turn = 0.01f + 0.1f * (1f - distance / Range);
        float nextSpeed = speed;
        if (speed < 8f) {
            nextSpeed = MathHelper.Lerp(speed, (speed + 0.1f) * 1.1f, ticks);
            turn = (turn + 0.05f) * MathHelper.Lerp(10f, 1f, Math.Clamp((speed - 1f) / 2f, 0f, 1f));
        }

        float cosine = Math.Clamp(Vector3.Dot(forward, aim), -1f, 1f);
        float angle = turn * ticks;
        Vector3 direction = aim;
        if (cosine < MathF.Cos(angle)) {
            Vector3 tangent = aim - forward * cosine;
            // Pick a stable turning plane for a target directly behind the bolt.
            if (tangent.LengthSquared() < 1e-10f)
                tangent = Vector3.Cross(forward, Math.Abs(forward.Y) < 0.9f ? Vector3.Up : Vector3.Right);
            direction = forward * MathF.Cos(angle) + Vector3.Normalize(tangent) * MathF.Sin(angle);
        }

        float blend = 0.2f * Math.Max(0f, 1f - distance * 16f / 150f) * ticks;
        Vector3 approach = aim * Math.Min(distance * 16f, 8f);
        velocity = Vector3.Lerp(direction * nextSpeed, approach, blend) * SpeedUnit;
    }
}
