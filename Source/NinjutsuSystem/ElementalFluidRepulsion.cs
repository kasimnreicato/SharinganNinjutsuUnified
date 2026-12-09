using System.Collections.Generic;
using UnityEngine;

namespace NinjutsuSystem.Visuals215
{
    internal static class ElementalFluidRepulsion
    {
        private static bool Overlaps(FluidBounds bounds, ElementalRepulsion wave)
        {
            float x = Mathf.Clamp(wave.Center.x, bounds.minX, bounds.maxX) - wave.Center.x;
            float z = Mathf.Clamp(wave.Center.z, bounds.minY, bounds.maxY) - wave.Center.z;
            if (x * x + z * z > wave.Outer * wave.Outer) return false;
            float farX = Mathf.Max(Mathf.Abs(bounds.minX - wave.Center.x), Mathf.Abs(bounds.maxX - wave.Center.x));
            float farZ = Mathf.Max(Mathf.Abs(bounds.minY - wave.Center.z), Mathf.Abs(bounds.maxY - wave.Center.z));
            return farX * farX + farZ * farZ >= wave.Inner * wave.Inner;
        }

        private static bool Overlaps(FluidPose pose, int width, int height, List<ElementalRepulsion> waves)
        {
            FluidBounds bounds = pose.Bounds(width, height);
            foreach (var wave in waves)
                if (Overlaps(bounds, wave)) return true;
            return false;
        }

        private static bool VelocityAt(FluidPose pose, float x, float y, float limit,
            List<ElementalRepulsion> waves, out P2 velocity)
        {
            P2 world = pose.World(x, y);
            Vector3 at = new Vector3(world.x, 0f, world.y);
            float strongest = 0f;
            velocity = default;
            foreach (var wave in waves)
            {
                if (wave.Speed < strongest || !wave.PushAt(at, Vector3.zero, out var direction)) continue;
                strongest = wave.Speed;
                velocity = LocalVelocity(pose, direction, wave.Speed, limit);
            }
            return strongest > 0f;
        }

        private static P2 LocalVelocity(FluidPose pose, Vector3 direction, float speed, float limit)
        {
            var side = pose.Side;
            float localSpeed = Mathf.Min(limit, speed / pose.unit);
            return new P2(direction.x * pose.forward.x + direction.z * pose.forward.y,
                direction.x * side.x + direction.z * side.y) * localSpeed;
        }

        internal static void Fire(FlowCast fire, List<ElementalRepulsion> waves)
        {
            if (fire.demo) return;
            var scene = fire.scene;
            var pose = fire.Pose;
            if (scene.CanRepelBall)
            {
                var head = scene.BallFront;
                P2 world = pose.World(head.x, head.y);
                Vector3 incoming = fire.direction;
                foreach (var wave in waves)
                {
                    if (!wave.PushAt(new Vector3(world.x, 0f, world.y), incoming, out var push,
                            scene.BallRadius * pose.unit * .55f)) continue;
                    scene.RepelBall(LocalVelocity(pose, push, wave.Speed, 138f));
                    fire.dirty = true;
                    return;
                }
            }
            if (scene.BallRepelled || !PushGas(scene.grid, pose, waves, 138f)) return;
            // Let the redirected flame keep travelling while the pressure
            // briefly interrupts the supply that was feeding the old path.
            if (scene.kind != FireKind.Ball) scene.RepelEmission();
            fire.dirty = true;
        }

        internal static void Wind(WindCast wind, List<ElementalRepulsion> waves)
        {
            if (wind.demo || wind.scene.kind == WindKind.Burst) return;
            var pose = wind.Pose;
            foreach (var shot in wind.scene.pulses)
            {
                if (!shot.active) continue;
                P2 world = pose.World(shot.p.x, shot.p.y), incoming = pose.Velocity(shot.v.x, shot.v.y);
                foreach (var wave in waves)
                {
                    if (shot.repelledBy == wave.Wave || !wave.PushAt(new Vector3(world.x, 0f, world.y),
                            new Vector3(incoming.x, 0f, incoming.y), out var push, shot.radius * pose.unit * .5f)) continue;
                    shot.v = LocalVelocity(pose, push, wave.Speed, 224f);
                    shot.repelledBy = wave.Wave;
                    wind.dirty = true;
                    break;
                }
            }
            if (PushGas(wind.scene.grid, pose, waves, 224f)) wind.dirty = true;
        }

        private static bool PushGas(FlowSolver grid, FluidPose pose, List<ElementalRepulsion> waves, float limit)
        {
            if (!Overlaps(pose, grid.w, grid.h, waves)) return false;
            bool touched = false;
            for (int i = 0; i < grid.n; i++)
            {
                if (grid.solid[i] || grid.fuel[i] < .025f ||
                    !VelocityAt(pose, i % grid.w, i / grid.w, limit, waves, out var push)) continue;
                grid.u[i] = grid.u[i] * .14f + push.x * .86f;
                grid.v[i] = grid.v[i] * .14f + push.y * .86f;
                touched = true;
            }
            return touched;
        }

        internal static void Water(WaterCast water, List<ElementalRepulsion> waves)
        {
            if (water.demo) return;
            var pose = water.Pose;
            bool jet = PushWater(water.scene.jet, pose, waves);
            pose.unit *= 2f;
            pose.sx *= .5f;
            pose.sy *= .5f;
            bool pool = PushWater(water.scene.pool, pose, waves);
            if (jet || pool) water.dirty = true;
        }

        private static bool PushWater(WaterLayer layer, FluidPose pose, List<ElementalRepulsion> waves)
        {
            if (!Overlaps(pose, layer.w, layer.h, waves)) return false;
            bool touched = false;
            for (int i = 0; i < layer.n; i++)
            {
                float depth = layer.depth[i];
                if (layer.solid[i] || depth < .008f ||
                    !VelocityAt(pose, i % layer.w + .5f, i / layer.w + .5f, layer.limit * .92f, waves, out var push)) continue;
                layer.qx[i] = layer.qx[i] * .14f + depth * push.x * .86f;
                layer.qy[i] = layer.qy[i] * .14f + depth * push.y * .86f;
                layer.foam[i] = Mathf.Max(layer.foam[i], .42f);
                touched = true;
            }
            if (touched) layer.Refresh();
            return touched;
        }
    }
}
