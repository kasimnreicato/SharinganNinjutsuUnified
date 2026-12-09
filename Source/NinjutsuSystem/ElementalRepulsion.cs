using NinjutsuSystem.Visuals215;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // A pulse uses the same world-space slice or ring as the Shinra damage.
    // It carries momentum and never removes the elemental payload.
    public readonly struct ElementalRepulsion
    {
        internal readonly Vector3 Center, Direction;
        internal readonly float Inner, Outer, Speed;
        internal readonly object Wave;
        internal float Distance => Speed * .31f;

        private ElementalRepulsion(Vector3 center, Vector3 direction, float inner, float outer, float speed, object wave)
        {
            Center = center;
            Direction = direction;
            Inner = inner;
            Outer = outer;
            Speed = speed;
            Wave = wave;
        }

        public static ElementalRepulsion Directional(Vector3 center, float radius, Vector3 direction, object wave) =>
            new ElementalRepulsion(center, direction, 0f, radius, 34f, wave);

        public static ElementalRepulsion Radial(IntVec3 center, float inner, float outer, float strength, bool super, object wave) =>
            new ElementalRepulsion(center.ToVector3Shifted(), Vector3.zero, inner, outer,
                (super ? 60f : 34f) * strength, wave);

        internal bool PushAt(Vector3 point, Vector3 incoming, out Vector3 push, float padding = 0f)
        {
            push = Vector3.zero;
            if (Speed <= 0f) return false;
            Vector3 offset = point - Center;
            offset.y = 0f;
            float distanceSquared = offset.sqrMagnitude;
            float outer = Outer + padding, inner = Mathf.Max(0f, Inner - padding);
            if (distanceSquared > outer * outer || distanceSquared < inner * inner) return false;
            push = Direction;
            if (push.sqrMagnitude < .01f)
                push = distanceSquared > .0001f ? offset.normalized : -incoming.normalized;
            if (push.sqrMagnitude < .01f) push = Vector3.forward;
            return true;
        }

        public bool Reaches(IntVec3 cell) => PushAt(cell.ToVector3Shifted(), Vector3.zero, out _);

        public void PushAttacks(Map map)
        {
            if (Speed <= 0f || map == null) return;
            NinjaMapComponents225.Get<MapComponent_FireWindArts>(map)?.RepelMissiles(this);
            NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(map)?.RepelLegacyWaves(this);
            NinjaMapComponents225.Get<MapComponent_LightningArts>(map)?.RepelLightning(this);
            NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(map)?.RepelTravelingCasts(this);
            if (VfxMod.ActiveAtStartup)
                NinjaMapComponents225.Get<ElementalFlowMap>(map)?.QueueRepulsion(this);
        }

        public bool PushFire(Thing thing)
        {
            if (!(thing is Fire) && !(thing is NinjutsuGroundFire)) return false;
            if (!thing.Spawned || !PushAt(thing.Position.ToVector3Shifted(), Vector3.zero, out var direction)) return true;

            Map map = thing.Map;
            IntVec3 origin = thing.Position;
            var pressure = NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map);
            IntVec3 landing = IntVec3.Invalid;
            if (thing is Fire fire && fire.parent == null)
            {
                float remainingSize = fire.fireSize - Speed * .008f;
                if (remainingSize >= .1f)
                    landing = FindFireLanding(map, origin, direction, pressure);
                if (landing.IsValid)
                {
                    // Moving the original Fire keeps its source, saved state and ash tracking.
                    fire.DeSpawn();
                    fire.fireSize = remainingSize;
                    GenSpawn.Spawn(fire, landing, map, fire.Rotation);
                }
            }
            if (!landing.IsValid)
            {
                thing.Destroy(DestroyMode.Vanish);
                FleckMaker.ThrowSmoke(origin.ToVector3Shifted(), map, .65f);
            }
            pressure.MoveNativeFire(origin, landing);
            if (!origin.ContainsStaticFire(map))
                NinjaMapComponents225.Get<MapComponent_FireWindArts>(map).Extinguish(origin);
            return true;
        }

        private IntVec3 FindFireLanding(Map map, IntVec3 start, Vector3 direction, MapComponent_ElementalPressure pressure)
        {
            Vector3 origin = start.ToVector3Shifted();
            IntVec3 previous = start, landing = IntVec3.Invalid;
            float reach = Mathf.Clamp(Distance * .3f, 1f, 5f);
            for (float distance = .35f; distance <= reach; distance += .35f)
            {
                IntVec3 cell = (origin + direction * distance).ToIntVec3();
                if (cell == previous) continue;
                if (!cell.InBounds(map) || NinjutsuWalls204.Blocks(cell.GetEdifice(map))) break;
                if (cell.x != previous.x && cell.z != previous.z &&
                    NinjutsuWalls204.Blocks(new IntVec3(cell.x, 0, previous.z).GetEdifice(map)) &&
                    NinjutsuWalls204.Blocks(new IntVec3(previous.x, 0, cell.z).GetEdifice(map))) break;
                previous = cell;
                if (cell.GetTerrain(map).IsWater || pressure.HasWater(cell)) continue;
                if (FireUtility.ChanceToStartFireIn(cell, map) > 0f) landing = cell;
            }
            return landing;
        }

        internal static IntVec3 Landing(Map map, Vector3 start, Vector3 direction, float distance)
        {
            // Keep the new trajectory in bounds. It is still a real flight,
            // so walls and targets are resolved by the spell's own collision.
            for (float travel = distance; travel >= .5f; travel -= .5f)
            {
                IntVec3 cell = (start + direction * travel).ToIntVec3();
                if (cell != start.ToIntVec3() && cell.InBounds(map)) return cell;
            }
            return IntVec3.Invalid;
        }
    }

    public partial class MapComponent_NinjutsuEffects
    {
        internal void RepelLegacyWaves(ElementalRepulsion pulse)
        {
            foreach (var stream in streams)
            {
                if (stream.front <= 0f || stream.repelledBy == pulse.Wave) continue;
                Vector3 front = stream.origin.ToVector3Shifted() + stream.direction * Mathf.Min(stream.front, stream.maxDistance);
                if (!pulse.PushAt(front, stream.direction, out var direction, 1f)) continue;
                var landing = ElementalRepulsion.Landing(map, front, direction, pulse.Distance);
                if (!landing.IsValid) continue;
                stream.repelledBy = pulse.Wave;
                stream.origin = front.ToIntVec3();
                stream.direction = direction;
                stream.front = 0f;
                stream.maxDistance = stream.origin.DistanceTo(landing);
                stream.visualUntil = 0;
                stream.clip = new ElementalWaveClip();
                stream.contacts.Clear();
            }
            foreach (var wind in windWaves)
            {
                if (wind.distance <= 0f || wind.repelledBy == pulse.Wave) continue;
                Vector3 front = wind.origin.ToVector3Shifted() + wind.dir * wind.distance;
                if (!pulse.PushAt(front, wind.dir, out var direction, 1f)) continue;
                var landing = ElementalRepulsion.Landing(map, front, direction, pulse.Distance);
                if (!landing.IsValid) continue;
                wind.repelledBy = pulse.Wave;
                wind.origin = front.ToIntVec3();
                wind.dir = direction;
                wind.distance = 0f;
                wind.maxDistance = wind.origin.DistanceTo(landing);
            }
        }
    }

    public sealed partial class MapComponent_LightningArts
    {
        internal void RepelLightning(ElementalRepulsion wave)
        {
            foreach (var pulse in pulses)
            {
                if (pulse.repelledBy == wave.Wave) continue;
                Vector3 position = pulse.CurrentPosition;
                Vector3 incoming = (pulse.destination.ToVector3Shifted() - pulse.origin).Yto0();
                if (!wave.PushAt(position, incoming, out var direction, .75f)) continue;
                IntVec3 destination = ElementalRepulsion.Landing(map, position, direction, wave.Distance);
                if (!destination.IsValid) continue;
                pulse.repelledBy = wave.Wave;
                pulse.origin = position;
                pulse.destination = destination;
                pulse.elapsed = 0;
                pulse.totalTicks = Mathf.Max(2, Mathf.CeilToInt(position.ToIntVec3().DistanceTo(destination) / 1.8f));
                pulse.target = null;
            }
            foreach (var fan in fans)
            {
                if (fan.index <= 0 || fan.index >= fan.count || fan.repelledBy == wave.Wave) continue;
                Vector3 front = fan.origin.ToVector3Shifted() + fan.direction * (fan.range * fan.index / fan.count);
                if (!wave.PushAt(front, fan.direction, out var direction, 1f)) continue;
                IntVec3 landing = ElementalRepulsion.Landing(map, front, direction, wave.Distance);
                if (!landing.IsValid) continue;
                // Keep spent bands and hit history consumed; only redirect the remaining bands.
                fan.repelledBy = wave.Wave;
                fan.count -= fan.index;
                fan.index = 0;
                fan.origin = front.ToIntVec3();
                Vector3 path = (landing - fan.origin).ToVector3();
                fan.range = path.magnitude;
                fan.direction = path.normalized;
                fan.target = null;
            }
        }
    }

    public partial class MapComponent_EarthWaterArts
    {
        internal void RepelTravelingCasts(ElementalRepulsion pulse)
        {
            int now = Find.TickManager.TicksGame;
            foreach (var cast in casts)
            {
                if (cast.impacted || cast.repelledBy == pulse.Wave) continue;
                if (cast.ability == "NS_EarthBoulder")
                {
                    int age = now - cast.startTick;
                    if (age < 11 || age >= BoulderImpactAge) continue;
                    Vector3 position = BoulderPosition(cast, age);
                    if (!pulse.PushAt(position, -Vector3.forward, out var push, 1.6f)) continue;
                    var landing = ElementalRepulsion.Landing(map, position, push, pulse.Distance);
                    if (!landing.IsValid) continue;
                    cast.repelledBy = pulse.Wave;
                    cast.boulderRepelOffset = position - (landing.ToVector3Shifted() + BoulderHeightOffset(age));
                    cast.boulderRepelAge = age;
                    cast.target = landing;
                    cast.targetThing = null;
                    continue;
                }
                bool cone = cast.ability == "NS_WaterWildWave";
                bool cannon = cast.ability == "NS_WaterBullet";
                if (cast.progress <= 0f || !(cone || cannon || cast.ability == "NS_GreatWaterfall")) continue;
                Vector3 direction = Direction(cast), front = cast.origin.ToVector3Shifted() + direction * cast.progress;
                if (!pulse.PushAt(front, direction, out var outgoing, 1f)) continue;
                IntVec3 target = ElementalRepulsion.Landing(map, front, outgoing, pulse.Distance);
                if (!target.IsValid) continue;
                cast.repelledBy = pulse.Wave;
                cast.origin = front.ToIntVec3();
                cast.target = target;
                cast.targetThing = null;
                cast.progress = 0f;
                cast.clip = new ElementalWaveClip();
                float distance = cast.origin.DistanceTo(target);
                if (cone) cast.radius = distance;
                cast.endTick = now + Mathf.CeilToInt(distance / (cannon ? 1.5f : .65f)) + (cannon ? 20 : 75);
            }
        }
    }
}
