using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    internal struct NightGuyVisualParticle
    {
        public Vector3 position, velocity;
        public float size, growth, rotation, spin;
        public int startTick, lifetime, kind;
    }

    // A short-lived visual-only particle system. It never creates Things, affects
    // gameplay or joins the global fleck quota. Save/load resumes the attack state
    // normally and discards only sub-second vapor already on screen.
    public class MapComponent_NightGuyParticles : MapComponent
    {
        private const int MaximumParticles = 8000;
        private const int FadeSteps = 12;
        private const int Kinds = 2;
        private readonly List<NightGuyVisualParticle> particles =
            new List<NightGuyVisualParticle>(MaximumParticles);
        private readonly Dictionary<int, int> chargeTicks = new Dictionary<int, int>();
        private readonly List<int> expiredCasters = new List<int>();
        private NightGuyParticleBatch[] batches;
        private int lastExpiryTick = -1;

        public MapComponent_NightGuyParticles(Map map) : base(map) { }
        internal int ActiveParticleCount => particles.Count;

        public void Add(Vector3 position, Vector3 velocity, float size,
            float growth, int lifetime, int kind)
        {
            if (particles.Count >= MaximumParticles || !position.ToIntVec3().InBounds(map)) return;
            position.y = 0f;
            velocity.y = 0f;
            particles.Add(new NightGuyVisualParticle
            {
                position = position, velocity = velocity, size = size, growth = growth,
                rotation = Rand.Range(0f, 360f), spin = Rand.Range(-100f, 100f),
                startTick = Find.TickManager.TicksGame, lifetime = lifetime,
                kind = Mathf.Clamp(kind, 0, Kinds - 1)
            });
        }

        public void EmitDeathGate(Pawn pawn)
        {
            if (pawn?.Spawned != true || pawn.Dead || pawn.Map != map) return;
            int tick = Find.TickManager.TicksGame;
            if ((tick + pawn.thingIDNumber) % 4 != 0) return;
            const int count = 24;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Rand.Value) * (Mathf.PI * 2f / count) + tick * 0.031f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                bool spark = i % 4 == 0;
                Add(pawn.DrawPos + radial * Rand.Range(0.95f, 1.25f),
                    radial * Rand.Range(3.5f, 6f),
                    spark ? Rand.Range(0.14f, 0.23f) : Rand.Range(0.24f, 0.44f),
                    spark ? 0.08f : Rand.Range(0.18f, 0.32f),
                    Rand.RangeInclusive(32, 50), spark ? 1 : 0);
            }
        }

        public void EmitCharge(Pawn pawn, float progress)
        {
            int tick = Find.TickManager.TicksGame;
            if (chargeTicks.TryGetValue(pawn.thingIDNumber, out int emitted) && emitted == tick) return;
            chargeTicks[pawn.thingIDNumber] = tick;
            progress = Mathf.Clamp01(progress);
            int count = 80 + Mathf.RoundToInt(20f * progress);
            Vector3 origin = pawn.DrawPos;
            for (int i = 0; i < count; i++)
            {
                // Stratified rays provide a full surrounding spray immediately,
                // while the random phase prevents a visible polygon or red disc.
                float angle = (i + Rand.Value) * (Mathf.PI * 2f / count)
                    + tick * 0.037f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                bool spark = i % 4 == 0;
                float size = spark ? Rand.Range(0.16f, 0.26f) : Rand.Range(0.27f, 0.48f);
                // Every sprite begins outside the pawn silhouette: radius 0.95+
                // minus half the largest initial puff 0.24 leaves a 0.71-cell gap.
                Add(origin + radial * Rand.Range(0.95f, 1.35f),
                    radial * Rand.Range(6f, 12f), size,
                    spark ? 0.10f : Rand.Range(0.24f, 0.42f),
                    Rand.RangeInclusive(30, 54), spark ? 1 : 0);
            }
        }

        public void EmitDash(Vector3 from, Vector3 to, Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;
            else direction.Normalize();
            Vector3 side = new Vector3(-direction.z, 0f, direction.x);
            float distance = (to - from).magnitude;
            int count = Mathf.Clamp(Mathf.RoundToInt(48f + distance * 42f), 48, 132);
            for (int i = 0; i < count; i++)
            {
                // Interpolation fills the entire travelled segment, including
                // fast 1-2-cell steps. All motion points backward into the wake.
                Vector3 origin = Vector3.Lerp(from, to, (i + Rand.Value) / count)
                    - direction * Rand.Range(0.95f, 1.40f)
                    + side * Rand.Range(-0.65f, 0.65f);
                Vector3 velocity = -direction * Rand.Range(8f, 16f)
                    + side * Rand.Range(-5f, 5f);
                bool spark = i % 3 == 0;
                Add(origin, velocity,
                    spark ? Rand.Range(0.15f, 0.28f) : Rand.Range(0.29f, 0.54f),
                    spark ? 0.10f : Rand.Range(0.30f, 0.60f),
                    Rand.RangeInclusive(24, 42), spark ? 1 : 0);
            }
        }

        public void EmitImpactBurst(Vector3 origin)
        {
            const int count = 1000;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Rand.Value) * (Mathf.PI * 2f / count);
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                bool spark = i % 3 == 0;
                Add(origin + radial * Rand.Range(0.95f, 2.7f),
                    radial * Rand.Range(8f, 18f),
                    spark ? Rand.Range(0.18f, 0.34f) : Rand.Range(0.36f, 0.78f),
                    spark ? 0.16f : Rand.Range(0.38f, 0.66f),
                    Rand.RangeInclusive(42, 78), spark ? 1 : 0);
            }
        }

        public void EmitImpactEdge(Vector3 origin, float radius)
        {
            int count = Mathf.Clamp(Mathf.RoundToInt(100f + radius * 16f), 128, 300);
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Rand.Value) * (Mathf.PI * 2f / count);
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                bool spark = i % 4 == 0;
                Add(origin + radial * Mathf.Max(0.95f, radius + Rand.Range(-0.45f, 0.45f)),
                    radial * Rand.Range(6f, 11f),
                    spark ? Rand.Range(0.15f, 0.29f) : Rand.Range(0.32f, 0.64f),
                    spark ? 0.12f : 0.40f, Rand.RangeInclusive(30, 48), spark ? 1 : 0);
            }
        }

        public override void MapComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                if (tick - particles[i].startTick < particles[i].lifetime) continue;
                int last = particles.Count - 1;
                particles[i] = particles[last];
                particles.RemoveAt(last);
            }
            if (tick - lastExpiryTick >= 60)
            {
                lastExpiryTick = tick;
                expiredCasters.Clear();
                foreach (KeyValuePair<int, int> pair in chargeTicks)
                    if (tick - pair.Value > 120) expiredCasters.Add(pair.Key);
                foreach (int id in expiredCasters) chargeTicks.Remove(id);
            }
        }

        public override void MapComponentUpdate()
        {
            if (Find.CurrentMap != map || particles.Count == 0) return;
            if (batches == null)
            {
                batches = new NightGuyParticleBatch[Kinds * FadeSteps];
                for (int i = 0; i < batches.Length; i++) batches[i] = new NightGuyParticleBatch();
            }
            for (int i = 0; i < batches.Length; i++) batches[i].Clear();
            int tick = Find.TickManager.TicksGame;
            float altitude = AltitudeLayer.MoteOverhead.AltitudeFor();
            for (int i = 0; i < particles.Count; i++)
            {
                NightGuyVisualParticle particle = particles[i];
                int age = tick - particle.startTick;
                if (age < 0 || age >= particle.lifetime) continue;
                float t = age / (float)particle.lifetime;
                // Fade begins only in the final 45% of life. Fresh particles have
                // full saturation, rather than the long native smoke fade-in.
                float opacity = t <= 0.55f ? 1f : (1f - t) / 0.45f;
                int fade = Mathf.Clamp(Mathf.CeilToInt(opacity * FadeSteps) - 1, 0, FadeSteps - 1);
                float seconds = age / 60f;
                Vector3 position = particle.position + particle.velocity * seconds * (1f - t * 0.18f);
                if (!position.ToIntVec3().InBounds(map)) continue;
                position.y = altitude + particle.kind * 0.002f;
                batches[particle.kind * FadeSteps + fade].Add(position,
                    particle.size + particle.growth * seconds,
                    particle.rotation + particle.spin * seconds);
            }
            for (int kind = 0; kind < Kinds; kind++)
                for (int fade = 0; fade < FadeSteps; fade++)
                    batches[kind * FadeSteps + fade].Draw(NightGuyParticleMaterials.Get(kind, fade));
        }

        public override void MapRemoved()
        {
            if (batches != null)
                foreach (NightGuyParticleBatch batch in batches) batch.Release();
            batches = null;
            particles.Clear();
            chargeTicks.Clear();
        }
    }

    [StaticConstructorOnStartup]
    internal static class NightGuyParticleMaterials
    {
        private const int FadeSteps = 12;
        private static readonly Material[,] Materials = new Material[2, FadeSteps];

        static NightGuyParticleMaterials()
        {
            // Native puff and micro-spark textures, no generated assets and no
            // solid circular overlays. Native Mote shaders interpret puff and
            // additive spark texture channels correctly, without black squares.
            Texture2D puff = ContentFinder<Texture2D>.Get("Things/Mote/DustPuff");
            Texture2D sparks = ContentFinder<Texture2D>.Get("Things/Mote/MicroSparks");
            for (int fade = 0; fade < FadeSteps; fade++)
            {
                float alpha = (fade + 1f) / FadeSteps;
                Materials[0, fade] = MaterialPool.MatFrom(puff,
                    ShaderDatabase.Mote, new Color(1f, 0.045f, 0.015f, 0.96f * alpha));
                Materials[1, fade] = MaterialPool.MatFrom(sparks,
                    ShaderDatabase.MoteGlow, new Color(1f, 0.09f, 0.025f, 0.98f * alpha));
            }
        }

        public static Material Get(int kind, int fade) => Materials[kind, fade];
    }

    internal sealed class NightGuyParticleBatch
    {
        private readonly List<Vector3> vertices = new List<Vector3>(1024);
        private readonly List<Vector2> uv = new List<Vector2>(1024);
        private readonly List<int> triangles = new List<int>(1536);
        private readonly List<Color> colors = new List<Color>(1024);
        private Mesh mesh;

        public void Clear()
        {
            vertices.Clear(); uv.Clear(); triangles.Clear(); colors.Clear();
        }

        public void Add(Vector3 center, float size, float rotation)
        {
            float angle = rotation * Mathf.Deg2Rad;
            Vector3 across = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * size * 0.5f;
            Vector3 along = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * size * 0.5f;
            int v = vertices.Count;
            vertices.Add(center - across - along);
            vertices.Add(center - across + along);
            vertices.Add(center + across + along);
            vertices.Add(center + across - along);
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, 1f));
            uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f));
            colors.Add(Color.white); colors.Add(Color.white);
            colors.Add(Color.white); colors.Add(Color.white);
            triangles.Add(v); triangles.Add(v + 1); triangles.Add(v + 2);
            triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 3);
        }

        public void Draw(Material material)
        {
            if (vertices.Count == 0) return;
            if (mesh == null)
            {
                mesh = new Mesh { name = "Night Guy native texture particle batch" };
                mesh.MarkDynamic();
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
        }

        public void Release()
        {
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            mesh = null;
        }
    }
}
