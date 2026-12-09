using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // Gameplay and preview share the exact same fan cells. The cone points
    // beyond the selected target, along the launch heading, and clips at the map.
    internal static class HirudoraPressureUtility
    {
        internal const float BlastRadius = 15f;
        internal const float FanLength = 24f;
        internal const float FanHalfAngle = 55f;
        internal static float BlastFor(Pawn pawn) => BlastRadius * NinjutsuSystem.NinjutsuGrowth.Range(pawn,"SC_Hirudora");
        internal static float FanFor(Pawn pawn) => FanLength * NinjutsuSystem.NinjutsuGrowth.Range(pawn,"SC_Hirudora");
        private static readonly float FanCosine = Mathf.Cos(FanHalfAngle * Mathf.Deg2Rad);

        internal static Vector3 Heading(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude < 0.001f ? Vector3.forward : direction.normalized;
        }

        internal static IEnumerable<IntVec3> FanCells(IntVec3 center, Vector3 direction,
            Map map, float radius, bool includeBlast, float blastRadius = BlastRadius)
        {
            if (map == null || !center.InBounds(map)) yield break;
            direction = Heading(direction);
            radius = Mathf.Clamp(radius, 0f, GenRadial.MaxRadialPatternRadius - 1f);
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map)) continue;
                Vector3 offset = (cell - center).ToVector3();
                float distance = offset.magnitude;
                if (!includeBlast && distance <= blastRadius) continue;
                if (distance > 0.001f && Vector3.Dot(offset / distance, direction) < FanCosine) continue;
                yield return cell;
            }
        }

        internal static List<IntVec3> PreviewCells(IntVec3 caster, IntVec3 target, Map map, Pawn pawn = null)
        {
            HashSet<IntVec3> cells = new HashSet<IntVec3>();
            if (map == null || !target.InBounds(map)) return new List<IntVec3>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(target, BlastFor(pawn), true))
                if (cell.InBounds(map)) cells.Add(cell);
            foreach (IntVec3 cell in FanCells(target, (target - caster).ToVector3(),
                map, FanFor(pawn), includeBlast: false, blastRadius: BlastFor(pawn))) cells.Add(cell);
            return new List<IntVec3>(cells);
        }
    }

    // Only visuals are discarded on reload. The diffraction damage state and
    // its once-hit sets are saved by GameComponent_AirCannonWaves.
    internal static class HirudoraPressureVisual
    {
        internal static void TrackTravel(Map map, int id, Vector3 front, Vector3 direction)
        {
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_HirudoraPressureVisual>(map))?.TrackTravel(id, front, direction);
        }

        internal static void TrackDiffraction(Map map, int id, IntVec3 center,
            Vector3 direction, float radius)
        {
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_HirudoraPressureVisual>(map))?.TrackDiffraction(
                id, center.ToVector3Shifted(), direction, radius);
        }

        internal static void EmitImpact(Map map, IntVec3 center)
        {
            if (map == null || !center.InBounds(map)) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_HirudoraPressureVisual>(map))?.EmitImpact(center.ToVector3Shifted());
        }
    }

    public sealed class MapComponent_HirudoraPressureVisual : MapComponent
    {
        private const int MaximumFronts = 24;
        private const int MaximumParticles = 4000;
        private const int FadeSteps = 10;
        private const float TravelRadius = 4.6f;

        private sealed class PressureFront
        {
            public int id, lastTick;
            public bool fan;
            public Vector3 center, direction;
            public float radius;
        }

        private struct PressureParticle
        {
            public Vector3 position, velocity;
            public float size, growth, rotation;
            public int startTick, lifetime;
        }

        private readonly List<PressureFront> fronts = new List<PressureFront>();
        private readonly List<PressureParticle> particles = new List<PressureParticle>(MaximumParticles);
        private NightGuyParticleBatch[] batches;

        public MapComponent_HirudoraPressureVisual(Map map) : base(map) { }

        private PressureFront Front(int id, bool fan)
        {
            for (int i = 0; i < fronts.Count; i++)
                if (fronts[i].id == id && fronts[i].fan == fan) return fronts[i];
            if (fronts.Count >= MaximumFronts) fronts.RemoveAt(0);
            PressureFront front = new PressureFront { id = id, fan = fan };
            fronts.Add(front);
            return front;
        }

        internal void TrackTravel(int id, Vector3 position, Vector3 direction)
        {
            direction = HirudoraPressureUtility.Heading(direction);
            PressureFront front = Front(id, false);
            int tick = Find.TickManager.TicksGame;
            front.center = position - direction * TravelRadius;
            front.direction = direction;
            front.radius = TravelRadius;
            front.lastTick = tick;
            if (tick % 2 == 0) EmitArc(front, 90f, 72);
        }

        internal void TrackDiffraction(int id, Vector3 center, Vector3 direction, float radius)
        {
            PressureFront front = Front(id, true);
            int tick = Find.TickManager.TicksGame;
            front.center = center;
            front.direction = HirudoraPressureUtility.Heading(direction);
            front.radius = radius;
            front.lastTick = tick;
            if (tick % 2 == 0)
                EmitArc(front, HirudoraPressureUtility.FanHalfAngle,
                    Mathf.Clamp(Mathf.CeilToInt(radius * 10f), 28, 120));
        }

        private void AddPuff(Vector3 position, Vector3 velocity, float size, float growth, int lifetime)
        {
            if (particles.Count >= MaximumParticles || !position.ToIntVec3().InBounds(map)) return;
            position.y = 0f;
            velocity.y = 0f;
            particles.Add(new PressureParticle
            {
                position = position, velocity = velocity, size = size, growth = growth,
                lifetime = lifetime, startTick = Find.TickManager.TicksGame,
                rotation = Rand.Range(0f, 360f)
            });
        }

        private void EmitArc(PressureFront front, float halfAngle, int count)
        {
            Vector3 side = new Vector3(-front.direction.z, 0f, front.direction.x);
            for (int i = 0; i < count; i++)
            {
                float angle = Mathf.Lerp(-halfAngle, halfAngle, (i + Rand.Value) / count) * Mathf.Deg2Rad;
                Vector3 radial = front.direction * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                Vector3 edge = front.center + radial * Mathf.Max(0.2f, front.radius);
                // A dense, independently bounded native-texture batch keeps
                // the white leading band visible when vanilla flecks are busy.
                AddPuff(edge - radial * Rand.Range(0.1f, 0.55f),
                    radial * Rand.Range(2.5f, 4.5f), Rand.Range(0.5f, 1.1f),
                    Rand.Range(0.4f, 0.8f), Rand.RangeInclusive(18, 30));
                AddPuff(edge - radial * Rand.Range(0.65f, 1.4f),
                    radial * Rand.Range(1.2f, 2.8f), Rand.Range(0.8f, 1.6f),
                    Rand.Range(0.8f, 1.4f), Rand.RangeInclusive(26, 42));
                if (i % 2 != 0) continue;
                Vector3 dustPosition = edge - radial * Rand.Range(0.8f, 2.1f);
                ThrowNativeDust(dustPosition, radial, Rand.Range(1.6f, 2.8f), Rand.Range(2f, 4.2f));
                if (i % 12 == 0 && edge.ToIntVec3().InBounds(map))
                    FleckMaker.ThrowAirPuffUp(edge, map);
            }
        }

        internal void EmitImpact(Vector3 center)
        {
            const int count = 144;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Rand.Value) * Mathf.PI * 2f / count;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 position = center + radial * Rand.Range(1.5f, 6.8f);
                AddPuff(position, radial * Rand.Range(4f, 8f), Rand.Range(1.1f, 2.1f),
                    Rand.Range(1f, 1.6f), Rand.RangeInclusive(30, 54));
                ThrowNativeDust(position, radial, Rand.Range(2.3f, 3.8f), Rand.Range(3f, 6f));
                if (i % 12 == 0 && position.ToIntVec3().InBounds(map))
                    FleckMaker.ThrowAirPuffUp(position, map);
            }
        }

        private void ThrowNativeDust(Vector3 position, Vector3 direction, float size, float speed)
        {
            if (!position.ToIntVec3().InBounds(map)) return;
            FleckCreationData dust = FleckMaker.GetDataStatic(position, map, FleckDefOf.DustPuffThick, size);
            dust.instanceColor = new Color(0.83f, 0.79f, 0.7f, 0.88f);
            dust.velocityAngle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            dust.velocitySpeed = speed;
            dust.solidTimeOverride = 0.18f;
            map.flecks.CreateFleck(dust);
        }

        public override void MapComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            for (int i = fronts.Count - 1; i >= 0; i--)
                if (tick - fronts[i].lastTick >= 14 || tick < fronts[i].lastTick) fronts.RemoveAt(i);
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                if (tick - particles[i].startTick < particles[i].lifetime) continue;
                int last = particles.Count - 1;
                particles[i] = particles[last];
                particles.RemoveAt(last);
            }
        }

        public override void MapComponentUpdate()
        {
            if (Find.CurrentMap != map) return;
            int tick = Find.TickManager.TicksGame;
            for (int i = 0; i < fronts.Count; i++)
            {
                PressureFront front = fronts[i];
                float opacity = Mathf.Clamp01(1f - Mathf.Max(0, tick - front.lastTick - 2) / 12f);
                HirudoraArcMaterials.Draw(front.center, front.direction, front.radius, opacity, front.fan);
                if (!front.fan)
                    HirudoraArcMaterials.Draw(front.center - front.direction * 0.7f,
                        front.direction, front.radius * 0.83f, opacity * 0.5f, false);
            }
            if (particles.Count == 0) return;
            if (batches == null)
            {
                batches = new NightGuyParticleBatch[FadeSteps];
                for (int i = 0; i < FadeSteps; i++) batches[i] = new NightGuyParticleBatch();
            }
            for (int i = 0; i < FadeSteps; i++) batches[i].Clear();
            float altitude = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.015f;
            for (int i = 0; i < particles.Count; i++)
            {
                PressureParticle particle = particles[i];
                int age = tick - particle.startTick;
                if (age < 0 || age >= particle.lifetime) continue;
                float progress = age / (float)particle.lifetime;
                float opacity = progress <= 0.35f ? 1f : (1f - progress) / 0.65f;
                int fade = Mathf.Clamp(Mathf.CeilToInt(opacity * FadeSteps) - 1, 0, FadeSteps - 1);
                float seconds = age / 60f;
                Vector3 position = particle.position + particle.velocity * seconds;
                if (!position.ToIntVec3().InBounds(map)) continue;
                position.y = altitude;
                batches[fade].Add(position, particle.size + particle.growth * seconds, particle.rotation);
            }
            for (int i = 0; i < FadeSteps; i++) batches[i].Draw(HirudoraArcMaterials.Puff(i));
        }

        public override void MapRemoved()
        {
            if (batches != null)
                foreach (NightGuyParticleBatch batch in batches) batch.Release();
            batches = null;
            particles.Clear();
            fronts.Clear();
        }
    }

    [StaticConstructorOnStartup]
    internal static class HirudoraArcMaterials
    {
        private const int FadeSteps = 10;
        private const int Layers = 3;
        private const int Segments = 64;
        private static readonly Material[] Puffs = new Material[FadeSteps];
        private static readonly Material[,] Bands = new Material[FadeSteps, Layers];
        private static readonly Mesh[,] Arcs = new Mesh[2, Layers];
        private static readonly float[] Inner = { 0.78f, 0.9f, 0.965f };
        private static readonly float[] Outer = { 0.985f, 1.01f, 1.02f };
        private static readonly float[] Alpha = { 0.15f, 0.4f, 0.93f };

        static HirudoraArcMaterials()
        {
            // DustPuff uses RimWorld's native Mote shader; the shader reads its
            // texture channels correctly instead of drawing opaque black quads.
            Texture2D dust = ContentFinder<Texture2D>.Get("Things/Mote/DustPuff");
            for (int fade = 0; fade < FadeSteps; fade++)
            {
                float opacity = (fade + 1f) / FadeSteps;
                Puffs[fade] = MaterialPool.MatFrom(dust, ShaderDatabase.Mote,
                    new Color(0.95f, 0.985f, 1f, 0.8f * opacity));
                for (int layer = 0; layer < Layers; layer++)
                    Bands[fade, layer] = MaterialPool.MatFrom(BaseContent.WhiteTex,
                        ShaderDatabase.Transparent, new Color(0.95f, 0.99f, 1f, Alpha[layer] * opacity));
            }
            for (int kind = 0; kind < 2; kind++)
                for (int layer = 0; layer < Layers; layer++)
                    Arcs[kind, layer] = CreateArc(kind == 0 ? 90f : HirudoraPressureUtility.FanHalfAngle, layer);
        }

        internal static Material Puff(int fade) => Puffs[fade];

        internal static void Draw(Vector3 center, Vector3 direction, float radius, float opacity, bool fan)
        {
            if (radius < 0.1f || opacity < 0.01f) return;
            Quaternion rotation = Quaternion.Euler(0f,
                Mathf.Atan2(-direction.z, direction.x) * Mathf.Rad2Deg, 0f);
            int fade = Mathf.Clamp(Mathf.CeilToInt(opacity * FadeSteps) - 1, 0, FadeSteps - 1);
            for (int layer = 0; layer < Layers; layer++)
            {
                Vector3 position = center;
                position.y = AltitudeLayer.MoteOverhead.AltitudeFor() + 0.025f + layer * 0.003f;
                Graphics.DrawMesh(Arcs[fan ? 1 : 0, layer],
                    Matrix4x4.TRS(position, rotation, new Vector3(radius, 1f, radius)), Bands[fade, layer], 0);
            }
        }

        private static Mesh CreateArc(float halfAngle, int layer)
        {
            Vector3[] vertices = new Vector3[(Segments + 1) * 2];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                float fraction = i / (float)Segments;
                float angle = Mathf.Lerp(-halfAngle, halfAngle, fraction) * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float taper = 0.35f + 0.65f * Mathf.Sin(fraction * Mathf.PI);
                float inner = Outer[layer] - (Outer[layer] - Inner[layer]) * taper;
                vertices[i * 2] = radial * inner;
                vertices[i * 2 + 1] = radial * Outer[layer];
                uv[i * 2] = new Vector2(fraction, 0f);
                uv[i * 2 + 1] = new Vector2(fraction, 1f);
                if (i == Segments) continue;
                int triangle = i * 6, a = i * 2, b = (i + 1) * 2;
                triangles[triangle] = a;
                triangles[triangle + 1] = b;
                triangles[triangle + 2] = a + 1;
                triangles[triangle + 3] = a + 1;
                triangles[triangle + 4] = b;
                triangles[triangle + 5] = b + 1;
            }
            Mesh mesh = new Mesh
            {
                name = "Hirudora pressure arc " + halfAngle + "/" + layer,
                vertices = vertices, uv = uv, triangles = triangles
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
