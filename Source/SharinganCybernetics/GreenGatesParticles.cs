using System.Collections.Generic;
using NinjutsuSystem;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // Shape and motion are geometry, not a full-body aura image. Native dust
    // and sparks form a hollow teardrop, then detach and disperse outwards.
    public static class GreenGatesParticleShape
    {
        public static Vector3 Outline(float angle)
        {
            float sine = Mathf.Sin(angle), cosine = Mathf.Cos(angle);
            return new Vector3(.68f * sine * (1f - .32f * cosine), 0f, .18f + 1.08f * cosine);
        }
        public static Vector3 Outward(Vector3 offset) => new Vector3(offset.x, 0f, offset.z - .18f).normalized;
        public static float Opacity(float age) => Mathf.Clamp01((1f - age) / .55f);
    }

    internal struct GreenGateParticle
    {
        public Pawn caster;
        public Vector3 offset, origin, velocity;
        public int start, lifetime, kind;
        public bool released;
        public float size, rotation;
    }

    public sealed class MapComponent_GreenGatesParticles : MapComponent
    {
        private const int MaximumParticles = 6000, FadeSteps = 12, HoldTicks = 12;
        private readonly List<GreenGateParticle> particles = new List<GreenGateParticle>(1024);
        private readonly Dictionary<int, int> lastEmission = new Dictionary<int, int>();
        private NightGuyParticleBatch[] batches;
        internal int ActiveCount => particles.Count;
        public MapComponent_GreenGatesParticles(Map map) : base(map) { }

        public void Emit(Pawn pawn, int strength) => Emit(pawn, strength, 0);
        public void Emit(Pawn pawn, int strength, int color)
        {
            if (pawn?.Spawned != true || pawn.Map != map || pawn.Dead) return;
            int tick = Find.TickManager.TicksGame;
            if (lastEmission.TryGetValue(pawn.thingIDNumber, out int last) && last == tick) return;
            lastEmission[pawn.thingIDNumber] = tick;
            int count = Mathf.Clamp(strength * 16, 24, 64);
            // Stratified births cover the full perimeter each time. A changing
            // sub-segment phase avoids a static dotted outline or rigid polygon.
            float phase = Rand.Value;
            for (int i = 0; i < count && particles.Count < MaximumParticles; i++)
            {
                if(!PawnBodyContour.TrySample(pawn,i,count,phase,out Vector3 offset,out Vector3 outward))continue;
                offset += outward * Rand.Range(0f, .025f);
                bool spark = i % 4 == 0;
                particles.Add(new GreenGateParticle
                {
                    caster = pawn, offset = offset, origin = pawn.DrawPos + offset,
                    velocity = outward * Rand.Range(.08f, .22f) + Vector3.forward * Rand.Range(.25f, .55f),
                    start = tick, lifetime = Rand.RangeInclusive(36, 48), kind = Mathf.Clamp(color, 0, 2) * 2 + (spark ? 1 : 0),
                    size = spark ? Rand.Range(.055f, .09f) : Rand.Range(.12f, .20f), rotation = Rand.Range(0f, 360f)
                });
            }
        }

        public override void MapComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                GreenGateParticle p = particles[i];
                int age = tick - p.start;
                if (age < 0 || age >= p.lifetime) { particles.RemoveAt(i); continue; }
                if (!p.released)
                {
                    if (p.caster?.Spawned == true && p.caster.Map == map) p.origin = p.caster.DrawPos + p.offset;
                    if (age >= HoldTicks) { p.released = true; p.caster = null; }
                    particles[i] = p;
                }
            }
            if (tick % 600 == 0) lastEmission.Clear();
        }

        public override void MapComponentDraw()
        {
            if (particles.Count == 0) return;
            if (batches == null)
            {
                batches = new NightGuyParticleBatch[6 * FadeSteps];
                for (int i = 0; i < batches.Length; i++) batches[i] = new NightGuyParticleBatch();
            }
            foreach (var batch in batches) batch.Clear();
            int tick = Find.TickManager.TicksGame;
            foreach (GreenGateParticle p in particles)
            {
                int age = tick - p.start;
                if (age < 0 || age >= p.lifetime) continue;
                float progress = age / (float)p.lifetime;
                Vector3 position = !p.released && p.caster?.Spawned == true ? p.caster.DrawPos + p.offset : p.origin;
                position += p.velocity * (Mathf.Max(0, age - HoldTicks) / 60f);
                if (!position.ToIntVec3().InBounds(map)) continue;
                position.y = AltitudeLayer.MoteOverhead.AltitudeFor() + p.kind * .002f;
                int fade = Mathf.Clamp(Mathf.CeilToInt(GreenGatesParticleShape.Opacity(progress) * FadeSteps) - 1, 0, FadeSteps - 1);
                batches[p.kind * FadeSteps + fade].Add(position, p.size * (1f + progress * .65f), p.rotation + age * 1.2f);
            }
            for (int kind = 0; kind < 6; kind++)
                for (int fade = 0; fade < FadeSteps; fade++) batches[kind * FadeSteps + fade].Draw(GreenGatesParticleMaterials.Get(kind, fade));
        }

        public override void MapRemoved()
        {
            if (batches != null) foreach (var batch in batches) batch.Release();
            batches = null; particles.Clear(); lastEmission.Clear();
        }
    }

    [StaticConstructorOnStartup]
    internal static class GreenGatesParticleMaterials
    {
        private static readonly Material[,] materials = new Material[6, 12];
        static GreenGatesParticleMaterials()
        {
            EightGatesVisualUtility.GreenParticles = (pawn, strength) => (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_GreenGatesParticles>(pawn.Map)).Emit(pawn, strength);
            EightGatesVisualUtility.AuraParticles = (pawn, strength, color) =>
            {
                if (color == 2 && pawn.health.hediffSet.hediffs.Exists(h => h.def.defName == "SC_NightGuyDash")) return;
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_GreenGatesParticles>(pawn.Map)).Emit(pawn, strength, color);
            };
            Texture2D dust = ContentFinder<Texture2D>.Get("Things/Mote/DustPuff");
            Texture2D spark = ContentFinder<Texture2D>.Get("Things/Mote/MicroSparks");
            for (int fade = 0; fade < 12; fade++)
            {
                float alpha = (fade + 1f) / 12f;
                materials[0, fade] = MaterialPool.MatFrom(dust, ShaderDatabase.Mote, new Color(.09f, 1f, .22f, .98f * alpha));
                materials[1, fade] = MaterialPool.MatFrom(spark, ShaderDatabase.MoteGlow, new Color(.30f, 1f, .42f, .98f * alpha));
                materials[2, fade] = MaterialPool.MatFrom(dust, ShaderDatabase.Mote, new Color(.08f, .55f, 1f, .98f * alpha));
                materials[3, fade] = MaterialPool.MatFrom(spark, ShaderDatabase.MoteGlow, new Color(.25f, .82f, 1f, .98f * alpha));
                materials[4, fade] = MaterialPool.MatFrom(dust, ShaderDatabase.Mote, new Color(1f, .06f, .02f, .98f * alpha));
                materials[5, fade] = MaterialPool.MatFrom(spark, ShaderDatabase.MoteGlow, new Color(1f, .28f, .08f, .98f * alpha));
            }
        }
        public static Material Get(int kind, int fade) => materials[kind, fade];
    }
}
