using System.Collections.Generic;
using NinjutsuSystem.Visuals215;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal enum BeastSignatureMotion { Cast, Impact, Shield, Mirror, Trail, Wave, Area, Binding, Rescue, Ink, PowderWake, SteamStep }

    internal static class BeastSignatureVfx
    {
        internal static void Cast(Pawn caster, IntVec3 destination, int tail, bool transformed)
        {
            if (caster?.Spawned != true || !destination.InBounds(caster.Map)) return;
            var runtime = NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(caster.Map);
            int duration = tail == 4 && transformed ? 66 : 48;
            runtime?.Add(BeastSignatureMotion.Cast, caster.DrawPos, destination.ToVector3Shifted(),
                tail, transformed, duration, 1f);
        }

        internal static void Impact(Map map, Vector3 position, int tail, bool transformed, float scale = 1f)
        {
            if (map == null || !position.ToIntVec3().InBounds(map)) return;
            if (tail == 5) SteamWisps(map, position, Vector3.back, .82f * Mathf.Sqrt(scale), true);
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(map)?.Add(BeastSignatureMotion.Impact,
                position, position, tail, transformed, 34, scale);
        }

        internal static void Area(Map map, IntVec3 cell, int tail, float radius, int duration)
        {
            if (map == null || !cell.InBounds(map) || duration <= 0) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(map)?.HoldArea(
                cell.ToVector3Shifted(), tail, radius, duration);
        }

        internal static void Binding(Pawn victim, int duration)
        {
            if (victim?.Spawned != true) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(victim.Map)?.Add(BeastSignatureMotion.Binding,
                victim.DrawPos, victim.DrawPos, 1, true, duration, .66f, victim);
        }

        internal static void Rescue(Pawn caster, Vector3 from, Vector3 to)
        {
            if (caster?.Spawned != true) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(caster.Map)?.Add(BeastSignatureMotion.Rescue,
                from, to, 8, false, 26, 1f);
        }

        internal static void InkField(Map map, IntVec3 cell, int duration)
        {
            if (map == null || !cell.InBounds(map) || duration <= 0) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(map)?.HoldInk(cell.ToVector3Shifted(), duration);
        }

        internal static void StopInk(Map map, IntVec3 cell) =>
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(map)?.StopInkAt(cell);

        internal static void PowderWake(Projectile shot)
        {
            if (shot?.Spawned != true) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(shot.Map)?.Add(BeastSignatureMotion.PowderWake,
                shot.ExactPosition, shot.ExactPosition, 7, true, 180, .65f, shot: shot);
        }

        internal static void Shield(Pawn receiver, int tail, bool transformed, int durationTicks,
            float radius = 1.15f, float arc = 360f, Vector3? fixedDirection = null)
        {
            if (receiver?.Spawned != true) return;
            Vector3 direction = fixedDirection ?? receiver.Rotation.FacingCell.ToVector3();
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(receiver.Map)?.Add(BeastSignatureMotion.Shield,
                receiver.DrawPos, receiver.DrawPos + direction, tail, transformed, durationTicks, radius, receiver, arc);
        }

        internal static void Mirror(Pawn caster, Vector3 center, int durationTicks)
        {
            if (caster?.Spawned != true || !center.ToIntVec3().InBounds(caster.Map)) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(caster.Map)?.Add(BeastSignatureMotion.Mirror,
                caster.DrawPos, center, 3, false, durationTicks, .66f, caster);
        }

        internal static void Trail(Pawn caster, int tail, bool transformed, int durationTicks)
        {
            if (caster?.Spawned != true) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(caster.Map)?.Add(BeastSignatureMotion.Trail,
                caster.DrawPos, caster.DrawPos, tail, transformed, durationTicks, 1f, caster);
        }

        internal static void SteamStep(Map map, IntVec3 from, IntVec3 to)
        {
            if (map == null || !from.InBounds(map) || !to.InBounds(map)) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(map)?.Add(BeastSignatureMotion.SteamStep,
                from.ToVector3Shifted(), to.ToVector3Shifted(), 5, false, 5, 1f);
            Vector3 delta = (to - from).ToVector3().normalized;
            SteamWisps(map, from.ToVector3Shifted() + delta * .23f, -delta, .84f, false);
        }

        // Advected native wisps give the dilute outer vapor a smoothly feathered
        // silhouette over the faster geometric pressure jet.
        internal static void SteamWisps(Map map, Vector3 at, Vector3 drift, float scale, bool impact)
        {
            var def = DefDatabase<FleckDef>.GetNamedSilentFail("NS_BeastSignatureSteamVapor");
            IntVec3 cell = at.ToIntVec3();
            if (map == null || def == null || !cell.InBounds(map) || cell.Fogged(map)) return;
            int count = VfxMod.ActiveAtStartup && VfxMod.Settings.quality != VfxQuality.Low ? (impact ? 4 : 3) : 1;
            Vector3 cross = new Vector3(-drift.z, 0f, drift.x);
            int seed = Gen.HashCombineInt(cell.GetHashCode(), Find.TickManager.TicksGame);
            for (int i = 0; i < count; i++)
            {
                float side = WoodMeshFrame.Noise(seed, i * 3 + 1) - .5f;
                float spin = WoodMeshFrame.Noise(seed, i * 3 + 2) - .5f;
                var position = at + cross * side * (impact ? .95f : .60f);
                var fleck = FleckMaker.GetDataStatic(position, map, def, scale * (1f + Mathf.Abs(side) * .64f));
                fleck.velocity = drift * (impact ? .36f : 1.25f) + cross * side * 1.17f;
                fleck.rotation = spin * 360f;
                fleck.rotationRate = side * 30f;
                fleck.instanceColor = new Color(1f, 1f, 1f, .84f);
                map.flecks.CreateFleck(fleck);
            }
        }

        internal static void Wave(Pawn caster, Vector3 destination, int tail, bool transformed, float width)
        {
            if (caster?.Spawned != true || !destination.ToIntVec3().InBounds(caster.Map)) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(caster.Map)?.Add(BeastSignatureMotion.Wave,
                caster.DrawPos, destination, tail, transformed, 35, width);
        }

        internal static void Stop(Pawn pawn, int tail, bool transformed, BeastSignatureMotion motion)
        {
            if (pawn?.Map == null) return;
            NinjaMapComponents225.Get<MapComponent_BeastSignatureVfx>(pawn.Map)?.Stop(pawn, tail, transformed, motion);
        }
    }

    public sealed class MapComponent_BeastSignatureVfx : MapComponent
    {
        private const int MaxCues = 32;
        private const int StepTicks = 2;
        private readonly List<BeastSignatureFlow> flows = new List<BeastSignatureFlow>();
        private readonly WoodMeshFrame frame = new WoodMeshFrame();
        private int serial;
        private static VfxQuality Quality => VfxMod.ActiveAtStartup ? VfxMod.Settings.quality : VfxQuality.Low;

        public MapComponent_BeastSignatureVfx(Map map) : base(map) { }

        public override void FinalizeInit()
        {
            base.FinalizeInit();
            // Particles are transient. Restore the bound pawn's flow from the
            // saved status on map load rather than persisting the grains.
            var root = DefDatabase<HediffDef>.GetNamedSilentFail(BeastSignatureTransformed.SandRoot);
            if (root == null || map.mapPawns == null) return;
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                var timer = pawn.health?.hediffSet?.GetFirstHediffOfDef(root)?.TryGetComp<HediffComp_Disappears>();
                if (timer?.ticksToDisappear > 0)
                    Add(BeastSignatureMotion.Binding, pawn.DrawPos, pawn.DrawPos, 1, true,
                        timer.ticksToDisappear, .66f, pawn);
            }
        }

        internal void Add(BeastSignatureMotion motion, Vector3 start, Vector3 target, int tail, bool transformed,
            int duration, float scale, Pawn anchor = null, float arc = 360f, Projectile shot = null)
        {
            if (anchor != null) Stop(anchor, tail, transformed, motion);
            if (flows.Count == MaxCues)
            {
                int free = flows.FindIndex(flow => !flow.Persistent);
                if (free >= 0) flows.RemoveAt(free);
                else if (motion == BeastSignatureMotion.Impact || motion == BeastSignatureMotion.Cast) return;
                else flows.RemoveAt(0);
            }
            var flow = new BeastSignatureFlow(motion, start, target, tail, transformed, duration,
                Mathf.Clamp(scale, .18f, 11f), anchor, arc, Find.TickManager.TicksGame, ++serial, shot);
            flows.Add(flow);
            flow.Update(0, Quality);
        }

        internal void HoldArea(Vector3 center, int tail, float radius, int duration) =>
            HoldAt(BeastSignatureMotion.Area, center, tail, radius, duration);

        internal void HoldInk(Vector3 center, int duration) =>
            HoldAt(BeastSignatureMotion.Ink, center, 8, .9f, duration);

        internal void StopInkAt(IntVec3 cell)
        {
            for (int i = flows.Count - 1; i >= 0; --i)
                if (flows[i].IsAt(BeastSignatureMotion.Ink, cell, 8)) flows.RemoveAt(i);
        }

        private void HoldAt(BeastSignatureMotion motion, Vector3 center, int tail, float radius, int duration)
        {
            for (int i = flows.Count - 1; i >= 0; --i)
                if (flows[i].KeepAt(motion, center.ToIntVec3(), tail, duration)) return;
            Add(motion, center, center, tail, true, duration, radius);
        }

        internal void Stop(Pawn pawn, int tail, bool transformed, BeastSignatureMotion motion)
        {
            for (int i = flows.Count - 1; i >= 0; --i)
            {
                var flow = flows[i];
                if (!flow.Matches(pawn, tail, transformed, motion)) continue;
                if (motion == BeastSignatureMotion.Trail && tail == 5) flow.LetTrailDissipate(Find.TickManager.TicksGame);
                else flows.RemoveAt(i);
            }
        }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            for (int i = flows.Count - 1; i >= 0; --i)
            {
                BeastSignatureFlow flow = flows[i];
                int age = now - flow.Born;
                if (!flow.Active(map, age))
                {
                    flows.RemoveAt(i);
                    continue;
                }
                if (age > 0 && age % StepTicks == 0) flow.Update(age, Quality);
            }
        }

        public override void MapComponentDraw()
        {
            if (flows.Count == 0 || Find.CurrentMap != map || Find.CameraDriver == null) return;
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(19);
            frame.Reset();
            // Keep active defensive/area boundaries readable if many impacts share the mesh.
            foreach (BeastSignatureFlow flow in flows)
                if (flow.Persistent && flow.Visible(map, view)) flow.Draw(frame, Quality);
            foreach (BeastSignatureFlow flow in flows)
                if (!flow.Persistent && flow.Visible(map, view)) flow.Draw(frame, Quality);
            frame.Draw();
        }

        public override void MapRemoved()
        {
            flows.Clear();
            frame.Dispose();
        }
    }

    // The source shapes control where new grains enter. Their subsequent velocity,
    // curling, cooling and breakup are integrated independently at fixed intervals.
    internal sealed partial class BeastSignatureFlow
    {
        private const int MaxGrains = 155;
        private const float TimeStep = 2f / 60f;
        private static readonly float Circle = 2f * Mathf.PI;
        private enum GrainShape { Default, SandGrain, SandDust, Steam, LavaDrop, Ember }

        private struct Grain
        {
            internal Vector3 point, velocity;
            internal float age, life, size, phase, heat, curl;
            internal GrainShape shape;
        }

        private readonly List<Grain> grains = new List<Grain>(MaxGrains);
        private readonly BeastSignatureMotion motion;
        private readonly Pawn anchor;
        private readonly Projectile shot;
        private readonly int tail, seed;
        private int lifespan;
        private readonly bool transformed;
        private readonly Vector3 start, target, direction, side;
        private readonly float scale, arc;
        private readonly BeastSignatureFluid fluid;
        private Vector3 last;
        private int randomIndex, nextReplacement, grainLimit;

        internal int Born { get; }

        internal BeastSignatureFlow(BeastSignatureMotion motion, Vector3 start, Vector3 target, int tail,
            bool transformed, int duration, float scale, Pawn anchor, float arc, int born, int seed, Projectile shot)
        {
            this.motion = motion;
            this.tail = Mathf.Clamp(tail, 1, 9);
            this.transformed = transformed;
            this.seed = seed;
            this.scale = scale;
            this.arc = Mathf.Clamp(arc, 5f, 360f);
            this.anchor = anchor;
            this.shot = shot;
            Born = born;
            lifespan = duration;
            start.y = target.y = AltitudeLayer.MoteOverhead.AltitudeFor() + .048f;
            this.start = last = start;
            this.target = target;
            var delta = target - start;
            direction = delta.sqrMagnitude < .001f ? Vector3.forward : delta.normalized;
            side = new Vector3(-direction.z, 0f, direction.x);
            fluid = BeastSignatureFluid.For(this.tail, transformed);
        }

        internal bool Persistent => motion == BeastSignatureMotion.Shield || motion == BeastSignatureMotion.Mirror ||
            motion == BeastSignatureMotion.Area || motion == BeastSignatureMotion.Binding || motion == BeastSignatureMotion.Ink;

        internal bool KeepAt(BeastSignatureMotion kind, IntVec3 cell, int species, int remaining)
        {
            if (!IsAt(kind, cell, species)) return false;
            lifespan = Mathf.Max(lifespan, Find.TickManager.TicksGame - Born + remaining);
            return true;
        }

        internal bool IsAt(BeastSignatureMotion kind, IntVec3 cell, int species) =>
            motion == kind && tail == species && target.ToIntVec3() == cell;

        internal void LetTrailDissipate(int now) => lifespan = Mathf.Min(lifespan, Mathf.Max(0, now - Born));

        internal bool Matches(Pawn pawn, int species, bool manifested, BeastSignatureMotion kind) =>
            pawn == anchor && tail == species && transformed == manifested && motion == kind;

        internal bool Active(Map map, int age) => age < lifespan + (motion == BeastSignatureMotion.Trail ? 64 : 47) &&
            (anchor == null || (anchor.Spawned && !anchor.Dead && anchor.Map == map)) &&
            (shot == null || shot.Spawned || grains.Count > 0);

        internal bool Visible(Map map, CellRect view)
        {
            var begin = (anchor?.Position ?? start.ToIntVec3());
            var end = (anchor != null || shot != null ? last : target).ToIntVec3();
            return (view.Contains(begin) || view.Contains(end)) &&
                (begin.InBounds(map) && !begin.Fogged(map) || end.InBounds(map) && !end.Fogged(map));
        }

        private float Random() => WoodMeshFrame.Noise(seed, ++randomIndex);
        private float Range(float min, float max) => Mathf.Lerp(min, max, Random());
        private static float Ease(float time) => WoodMeshFrame.Smooth(time);
        private static Vector3 Flat(Vector3 value, float y)
        {
            value.y = y;
            return value;
        }

        internal void Update(int age, VfxQuality quality)
        {
            float time = age / 60f + seed * .031f;
            grainLimit = quality == VfxQuality.High ? MaxGrains : quality == VfxQuality.Low ? 55 : 102;
            if (grains.Count > grainLimit) grains.RemoveRange(grainLimit, grains.Count - grainLimit);
            for (int i = grains.Count - 1; i >= 0; --i)
            {
                Grain g = grains[i];
                g.age += TimeStep;
                if (g.age >= g.life)
                {
                    // These grains are unordered. Avoid shifting the rest of the stream.
                    int end = grains.Count - 1;
                    grains[i] = grains[end];
                    grains.RemoveAt(end);
                    continue;
                }
                g.velocity = fluid.Advance(g.velocity, g.point, time, g.phase, g.curl, TimeStep);
                g.point += g.velocity * TimeStep;
                grains[i] = g;
            }
            if (age >= lifespan) return;
            int density = quality == VfxQuality.High ? 3 : quality == VfxQuality.Low ? 1 : 2;
            switch (motion)
            {
                case BeastSignatureMotion.Impact: EmitImpact(age, density); break;
                case BeastSignatureMotion.Shield: EmitShield(age, density); break;
                case BeastSignatureMotion.Mirror: EmitMirror(age, density); break;
                case BeastSignatureMotion.Trail: EmitSteamTrailMaterial(age, density); break;
                case BeastSignatureMotion.Wave: EmitWave(age, density); break;
                case BeastSignatureMotion.Area: EmitArea(age, density); break;
                case BeastSignatureMotion.Binding: EmitSandBindingMaterial(age, density); break;
                case BeastSignatureMotion.Rescue: EmitRescue(age, density); break;
                case BeastSignatureMotion.Ink: EmitInkVeil(age, density); break;
                case BeastSignatureMotion.PowderWake: EmitPowderWake(density); break;
                case BeastSignatureMotion.SteamStep: EmitSteamStepMaterial(age, density); break;
                default: EmitCast(age, density); break;
            }
        }

        private void Emit(Vector3 at, Vector3 heading, float speed, float radius, float life, float heat, float curl, int count,
            GrainShape shape = GrainShape.Default)
        {
            for (int i = 0; i < count; ++i)
            {
                Vector3 spread = WoodMeshFrame.Dir(Range(0f, Circle));
                var grain = new Grain
                {
                    point = at + spread * Range(0f, radius * .64f),
                    velocity = heading * Range(.59f, 1.43f) * speed + spread * Range(.4f, 2.9f) * radius,
                    life = life * Range(.58f, 1.23f),
                    size = radius * Range(.27f, .95f),
                    heat = heat * Range(.57f, 1.1f),
                    phase = Range(0f, Circle),
                    curl = curl * Range(.54f, 1.32f),
                    shape = shape
                };
                if (grains.Count < grainLimit) grains.Add(grain);
                else
                {
                    if (nextReplacement >= grainLimit) nextReplacement = 0;
                    grains[nextReplacement++] = grain;
                }
            }
        }

        private void EmitCast(int age, int density)
        {
            if (!transformed)
            {
                switch (tail)
                {
                    case 2: FireClaws(age, density); return;
                    case 6: Glob(age, density); return;
                    case 7: Wings(age, density); return;
                    case 9: GoldStream(age, density); return;
                }
                return;
            }
            switch (tail)
            {
                case 1: EmitSandMaterial(age, density); break;
                case 2: Breath(age, density); break;
                case 4: EmitLavaCastMaterial(age, density); break;
                case 5: EmitSteamDashMaterial(age, density); break;
                case 6: AcidFoam(age, density); break;
                case 8: Ink(age, density); break;
                case 9: GoldClaw(age, density); break;
            }
        }

        private void FireClaws(int age, int density)
        {
            if (age < 7)
                Emit(start + direction * .35f, direction, .72f, .20f + age * .023f, .21f, 1.21f, 8f, density * 3);
            for (int finger = -1; finger <= 1; ++finger)
            {
                float progress = Mathf.Clamp01((age - (finger + 1) * 2) / 14f);
                if (progress <= 0f || age > 22) continue;
                float spread = Mathf.Sin(progress * Mathf.PI * .84f) * (.83f + finger * .60f);
                Vector3 at = Vector3.Lerp(start + direction * .30f, target, progress) +
                    side * (spread + finger * progress * .52f);
                Emit(at, direction, 4.2f, .29f + .18f * progress, .37f, 1.08f, 13f, 2 * density);
                Emit(at + side * .08f, direction - side * .31f, 6.4f, .12f, .44f, 1.25f, 9.8f, density);
            }
        }

        private void Breath(int age, int density)
        {
            if (age > 34) return;
            float reach = Ease((age + 2) / 30f);
            float sideReach = Mathf.Tan(BeastSignatureTransformed.BreathHalfAngle * Mathf.Deg2Rad) *
                BeastSignatureTransformed.BreathRange;
            for (int lane = -2; lane <= 2; ++lane)
            {
                float along = Mathf.Clamp01(reach + Range(-.19f,.04f));
                float spread = lane * along * sideReach * .42f + Mathf.Sin(age * .72f + lane) * along * .95f;
                Vector3 at = start + direction * (2f + along * (BeastSignatureTransformed.BreathRange - 2f)) + side * spread;
                Emit(at, (direction + side * lane * .4f).normalized, 12f, .72f + .80f * along,
                    .60f, lane == 0 ? 1f : .79f, 22f, 2 * density);
            }
        }

        private void Wrap(Vector3 center, int age, float radius, int count, float heat)
        {
            for (int i = 0; i < count; ++i)
            {
                Vector3 radial = WoodMeshFrame.Dir((age * .31f) + i * Circle / count + Range(-.23f,.23f));
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                Emit(center + radial * radius * Range(.73f,1.16f), tangent, 2.1f,
                    radius * .19f, .37f, heat, 6f, 1);
            }
        }

        private void EmitShield(int age, int density)
        {
            Vector3 center = Flat(anchor.DrawPos, start.y);
            last = center;
            if (arc >= 359f)
            {
                EmitMantle(center, age, density);
                return;
            }
            int count = 5 * density;
            for (int i = 0; i < count; ++i)
            {
                float angle = (i / (float)(count - 1) - .5f) * arc * Mathf.Deg2Rad;
                var radial = direction * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                var tangent = new Vector3(-radial.z, 0f, radial.x) * (angle < 0f ? -1f : 1f);
                float crest = Mathf.Sin(angle * 8f - age * .27f) * .12f + 1f;
                Vector3 sheet = center + radial * scale * crest;
                Emit(sheet, tangent, 1.6f, scale * .23f, .38f, .53f, 9f, 1);
                if ((i + age) % 3 == 0)
                    Emit(sheet, radial + tangent * .44f, 2.8f, scale * .085f, .33f, 1.04f, 6f, 1);
            }
        }

        private void EmitMantle(Vector3 center, int age, int density)
        {
            if (tail == 1) { EmitSandArmorMaterial(center, age, density); return; }
            if (tail == 4) { EmitLavaMantleMaterial(center, age, density); return; }
            float gather = Ease((age + 2) / 17f);
            float radius = scale * (.52f + gather * .48f);
            int count = 4 * density;
            for (int i = 0; i < count; ++i)
            {
                float angle = age * .24f + i * Circle / count;
                Vector3 radial = WoodMeshFrame.Dir(angle);
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                float ripple = radius * (1f + .13f * Mathf.Sin(angle * 3f - age * .21f));
                Vector3 gold = center + radial * ripple;
                Emit(gold, tangent * 1.15f - radial * .27f, 2.7f, .17f, .46f, 1.26f, 9f, 1);
                if (i % 2 == 0) Emit(gold * .95f + center * .05f, tangent, .85f, .31f, .38f, .77f, 4f, 1);
            }
        }

        private void EmitMirror(int age, int density)
        {
            Vector3 center = target;
            Vector3 facing = direction;
            if (anchor?.Spawned == true)
            {
                facing = anchor.Rotation.FacingCell.ToVector3();
                center = Flat(anchor.DrawPos, start.y) + facing * .48f;
            }
            last = center;
            Vector3 across = new Vector3(-facing.z, 0f, facing.x);
            int count = density * 5;
            for (int i = 0; i < count; ++i)
            {
                float sweep = ((age * .11f + i / (float)count) % 1f - .5f) * 2f;
                float bulge = (1f - sweep * sweep) * .30f + Mathf.Sin(age * .34f + i) * .08f;
                Vector3 sheet = center + across * sweep * scale * 1.6f + facing * bulge;
                Emit(sheet, across - facing * .18f, 1.65f, .21f, .42f, .67f, 9f, 1);
                if (i % 2 == 0) Emit(sheet, -across, 1.1f, .09f, .28f, 1.17f, 5f, 1);
            }
        }

        private void Glob(int age, int density)
        {
            if (age > 19) return;
            float u = Ease((age + 2) / 20f);
            var at = Vector3.Lerp(start,target,u) - Vector3.forward * (Mathf.Sin(u*Mathf.PI) * .54f);
            Emit(at, direction, 3.4f, .31f, .37f, .71f, 5f, density * 4);
        }

        private void Wings(int age, int density)
        {
            if (age > 29) return;
            float fly = Ease(age / 28f);
            float spread = Mathf.Sin(fly * Mathf.PI);
            var at = Vector3.Lerp(start,target,fly) - Vector3.forward * spread * .62f;
            for (int j = -1; j <= 1; j += 2)
                for (int k = 0; k < 3 * density; ++k)
                {
                    float reach = Range(.26f,1.55f) * spread;
                    Emit(at + side * reach * j - direction * reach * .43f, -direction,
                        2.7f, .25f, .34f, .67f, 8f, 1);
                }
        }

        private void GoldStream(int age, int density)
        {
            if (age > 36) return;
            float far = Ease(age / 16f);
            float near = Ease((age - 18) / 16f);
            for (int i = 0; i < density * 4; ++i)
            {
                float u = Range(near, far);
                float bend = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(age * .26f + u * 5.3f);
                var at = Vector3.Lerp(start + direction * .36f, target,u) + side * bend * .8f;
                Emit(at, direction, 3.5f, .23f, .34f, 1.24f, 11f, 1);
            }
        }

        private void EmitWave(int age, int density)
        {
            if (age > 23) return;
            float u = Ease((age + 2) / 25f);
            var origin = Vector3.Lerp(start, target, u);
            int count = 6 * density;
            for (int i = 0; i < count; ++i)
            {
                float width = (i / (float)(count - 1) - .5f) * (2.6f + scale);
                var at = origin + side * width * u - direction * Mathf.Abs(width) * .29f;
                Emit(at, direction + side * width * .10f, 5.4f, .36f + .27f * u, .53f, .87f, 15f, 1);
                if (i % 3 == 0) Emit(at + direction * .2f, direction + side * width * .13f,
                    6.8f, .16f, .37f, 1.21f, 12f, 1);
            }
        }

        private void EmitArea(int age, int density)
        {
            if (tail == 4) { EmitLavaAreaMaterial(age, density); return; }
            float expand = .58f + .42f * Ease(age / 21f);
            int count = 5 * density;
            for (int i = 0; i < count; ++i)
            {
                float sector = i * Circle / count + age * .055f;
                Vector3 radial = WoodMeshFrame.Dir(sector + Range(-.21f, .21f));
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                float radius = scale * expand * (i % 3 == 0 ? Range(.84f, .99f) : Mathf.Sqrt(Random()) * .92f);
                Vector3 at = target + radial * radius;
                if (tail == 6)
                {
                    Emit(at, tangent + radial * .38f, 1.28f, .42f, .56f, .70f, 9f, 1);
                    if (i % 3 == 0) Emit(at, radial, 2.2f, .14f, .35f, 1.0f, 12f, 1);
                }
                else
                {
                    Emit(at, tangent + radial * .36f, 1.72f, .69f, .86f, .44f, 13f, 1);
                }
            }
        }

        private void EmitRescue(int age, int density)
        {
            // The movement itself has already completed on the verified landing cell.
            // The tentacle contracts from the actual pickup point into that cell.
            float retract = Ease(age / 18f);
            for (int i = 0; i < 5 * density; ++i)
            {
                float along = Mathf.Lerp(retract, 1f, Random());
                Vector3 at = Vector3.Lerp(start, target, along) +
                    side * (Mathf.Sin(along * Mathf.PI) * Mathf.Sin(age * .38f + along * 7f) * .74f);
                Emit(at, direction, 3.7f, .22f, .35f, .84f, 11f, 1);
            }
        }

        private void EmitInkVeil(int age, int density)
        {
            for (int i = 0; i < 3 * density; ++i)
            {
                Vector3 radial = WoodMeshFrame.Dir(age * .16f + i * 2.399f);
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                Emit(target + radial * scale * Range(.56f,1.04f),
                    tangent * .73f + radial * .32f, 1.8f, .26f, .52f, .82f, 8f, 1);
            }
        }

        private void EmitPowderWake(int density)
        {
            if (shot?.Spawned != true) return;
            Vector3 current = Flat(shot.ExactPosition, start.y);
            Vector3 travel = current - last;
            Vector3 wake = travel.sqrMagnitude > .001f ? travel.normalized : direction;
            for (int i = 0; i < 4 * density; ++i)
            {
                Vector3 eddy = WoodMeshFrame.Dir(Range(0f, Circle)) * Range(.32f,.94f);
                Emit(Vector3.Lerp(last,current,Random()), -wake * .39f + eddy,
                    2.42f, .27f, .55f, .76f, 11f, 1);
            }
            last = current;
        }

        private void AcidFoam(int age, int density)
        {
            float u = Mathf.Clamp01(age / 19f);
            float expansion = Ease((age - 16) / 24f);
            Vector3 middle = Vector3.Lerp(start + direction, target, u);
            for (int i = 0; i < 3 * density; ++i)
            {
                var ray = WoodMeshFrame.Dir(Range(0f,Circle));
                var at = middle + ray * Range(.08f,3.6f) * expansion;
                Emit(at, Vector3.Lerp(direction,ray,u), 3.9f, .64f, .53f, .77f, 10f, 1);
            }
        }

        private void Ink(int age, int density)
        {
            float radius = 1.28f * Ease((age + 1) / 16f);
            Wrap(target, age, radius, 5 * density, .24f);
        }

        private void GoldClaw(int age, int density)
        {
            if (age > 23) return;
            float reach = Ease((age + 1) / 16f);
            float length = Vector3.Distance(start,target);
            float curve = (WoodMeshFrame.Noise(seed,775) - .5f) * Mathf.Min(length * .55f, 6.5f);
            var root = start + direction * Mathf.Min(2.1f, length * .29f);
            var wrist = Vector3.Lerp(root,target - direction * Mathf.Min(1f,length*.19f),reach) +
                side * (curve * Mathf.Sin(reach * Mathf.PI));
            int count = 8 * density;
            for (int i = 0; i < count; ++i)
            {
                float u = i / (float)(count - 1);
                var at = Vector3.Lerp(root,wrist,u) + side *
                    (Mathf.Sin(u*Mathf.PI) * curve * reach + Mathf.Sin(age*.52f + u*12f) * .30f);
                Emit(at, direction, 3.2f, .35f + .21f * u, .27f, .99f, 12f, 1);
            }
            if (reach < .42f) return;
            Emit(wrist, direction, 4.1f, .55f, .29f, 1.22f, 9f, 2 * density);
            for (int finger = -2; finger <= 2; ++finger)
            {
                float bend = 1f - Mathf.Abs(finger) * .14f;
                var joint = wrist + side * finger * .25f * reach + direction * reach * .21f;
                var tip = joint + direction * (bend * 1.16f * reach) + side * finger * .18f * reach;
                Emit(Vector3.Lerp(joint,tip,.46f), direction, 2.4f, .21f, .24f, 1.18f, 9f, density);
                Emit(tip, direction - side * finger * .17f, 4.1f, .16f, .24f, 1.34f, 8f, density);
            }
        }

        private void EmitImpact(int age, int density)
        {
            if (tail == 1) { EmitSandImpactMaterial(age, density); return; }
            if (tail == 4) { EmitLavaImpactMaterial(age, density); return; }
            if (tail == 5) { EmitSteamImpactMaterial(age, density); return; }
            if (age > 14) return;
            float drift = tail == 3 ? 1.32f : tail == 8 && transformed ? .61f : .90f;
            float size = tail == 7 ? .29f : .21f;
            float lifetime = tail == 7 ? .69f : .49f;
            for (int i = 0; i < 6 * density; ++i)
            {
                var radial = WoodMeshFrame.Dir(Range(0f,Circle));
                float spread = Mathf.Min(2.4f,scale * .65f) + age * scale * .035f;
                Vector3 at = target + radial * Range(.14f,spread);
                float hot = tail == 2 || tail == 9 ? 1.18f : .65f;
                Emit(at, radial, (transformed ? 9f : 5.2f) * Mathf.Sqrt(scale) * drift,
                    Mathf.Min(.67f, size * scale), lifetime, hot, 10.1f, 1);
            }
        }

        internal void Draw(WoodMeshFrame mesh, VfxQuality quality)
        {
            if (tail == 4) DrawLavaMaterial(mesh, quality);
            foreach (Grain g in grains)
            {
                float u = g.age / g.life;
                if (g.shape != GrainShape.Default)
                {
                    PaintGrain(mesh, g, u, quality);
                    continue;
                }
                float fade = Mathf.Clamp01(.45f + u * 9f) * (1f - Ease(u));
                float heat = Mathf.Clamp01(g.heat * (1f - u * .85f));
                Color lit = fluid.Light(heat);
                float size = g.size * (.91f + u * fluid.Expansion);
                mesh.Disc(g.point, size, size * (.8f + u * .3f),
                    WoodMeshFrame.Alpha(Color.Lerp(fluid.Tint, lit, .26f), fade * fluid.Opacity),
                    WoodMeshFrame.Alpha(fluid.Tint, 0f), quality == VfxQuality.High ? 8 : 6);
                if (u < .73f && g.heat > (quality == VfxQuality.Low ? .93f : .48f))
                    mesh.Line(g.point - g.velocity * ((.021f + size * .013f) * fluid.Streak), g.point,
                        size * .042f, size * .17f, WoodMeshFrame.Alpha(lit, 0f), WoodMeshFrame.Alpha(lit, fade * .80f));
            }
        }
    }
}
