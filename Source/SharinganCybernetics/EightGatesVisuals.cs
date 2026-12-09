using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    internal static class WhiteAirWaveVisual
    {
        private static readonly Color WhiteAir = new Color(1f, 1f, 1f, 0.82f);
        private static FleckDef steamDef;
        private static FleckDef burstDef;

        public static void Emit(IntVec3 cell, Map map, float size)
        {
            if (!cell.InBounds(map)) return;
            if (steamDef == null)
                steamDef = DefDatabase<FleckDef>.GetNamedSilentFail("Steam") ?? FleckDefOf.DustPuffThick;
            Vector3 center = cell.ToVector3Shifted();
            FleckCreationData puff = FleckMaker.GetDataStatic(center, map, steamDef, size * 0.95f);
            puff.instanceColor = WhiteAir;
            puff.solidTimeOverride = 0.12f;
            puff.velocityAngle = Rand.Range(55f, 125f);
            puff.velocitySpeed = 0.25f;
            map.flecks.CreateFleck(puff);
        }

        public static void Burst(IntVec3 cell, Map map, float size)
        {
            if (!cell.InBounds(map)) return;
            if (burstDef == null)
                burstDef = DefDatabase<FleckDef>.GetNamedSilentFail("BlastExtinguisher");
            if (burstDef != null)
            {
                FleckCreationData flash = FleckMaker.GetDataStatic(cell.ToVector3Shifted(), map, burstDef, size);
                flash.instanceColor = WhiteAir;
                map.flecks.CreateFleck(flash);
            }
            Emit(cell, map, size * 0.6f);
        }
    }

    [StaticConstructorOnStartup]
    internal static class SekizoTrailVisual
    {
        private static readonly Material AirMaterial = MaterialPool.MatFrom(
            BaseContent.WhiteTex, ShaderDatabase.Transparent, new Color(1f, 1f, 1f, 0.26f));

        // A translucent air corridor with a flat trailing edge for each strike. It remains
        // visible while subsequent strikes launch from different positions.
        public static Mesh Create(Vector3 start, Vector3 end)
        {
            Vector3 direction = end - start;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return null;
            Vector3 side = new Vector3(-direction.z, 0f, direction.x).normalized;
            const float width = 1.35f;
            float[] progress = { 0f, 0.12f, 0.72f, 1f };
            float[] taper = { 0.9f, 0.9f, 1f, 0.12f };
            var vertices = new Vector3[8];
            var uv = new Vector2[8];
            for (int i = 0; i < 4; i++)
            {
                Vector3 middle = start + direction * progress[i];
                middle.y = 0.43f;
                vertices[i * 2] = middle - side * width * taper[i];
                vertices[i * 2 + 1] = middle + side * width * taper[i];
                uv[i * 2] = new Vector2(0f, progress[i]);
                uv[i * 2 + 1] = new Vector2(1f, progress[i]);
            }
            var triangles = new int[18];
            for (int i = 0; i < 3; i++)
            {
                int t = i * 6, v = i * 2;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v + 1; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
            }
            var mesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void Draw(Mesh mesh)
        {
            if (mesh != null) Graphics.DrawMesh(mesh, Matrix4x4.identity, AirMaterial, 0);
        }
    }

    // Night Guy uses a bounded mesh particle batch, not the native fleck quota.
    // The native dust/spark textures stay visible even in a crowded battle.
    internal static class NightGuySteamVisual
    {
        public static void Emit(Pawn pawn) => EmitCharge(pawn, 0f);

        public static void EmitCharge(Pawn pawn, float progress, Vector3? direction = null, float distance = 0f)
        {
            if (pawn?.Spawned != true || pawn.Map == null) return;
#if RIMWORLD_1_7
            if (direction.HasValue && NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NightGuyDragon>(pawn.Map)
                ?.Track(pawn, direction.Value, distance, progress, 0f) == true) return;
#endif
            int tick = Find.TickManager.TicksGame;
            if ((tick + pawn.thingIDNumber) % 2 != 0) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NightGuyParticles>(pawn.Map))?.EmitCharge(pawn, progress);
        }

        public static void EmitDash(Pawn pawn, Vector3 from, Vector3 to, Vector3 direction, float distance, float progress)
        {
            if (pawn?.Spawned != true || pawn.Map == null) return;
#if RIMWORLD_1_7
            if (NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NightGuyDragon>(pawn.Map)
                ?.Track(pawn, direction, distance, 1f, progress) == true) return;
#endif
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NightGuyParticles>(pawn.Map))?.EmitDash(from, to, direction);
        }

        public static bool Strike(Pawn pawn)
        {
#if RIMWORLD_1_7
            return pawn?.Map != null && NinjutsuSystem.NinjaMapComponents225
                .Get<MapComponent_NightGuyDragon>(pawn.Map)?.Strike(pawn) == true;
#else
            return false;
#endif
        }
    }

    internal static class NightGuyVaporVisual
    {
        private static FleckDef impactDustDef;
        private static FleckDef impactHeavyDustDef;
        public static void ThrowOutward(Map map, Vector3 center, float angle,
            float radius, float size, Color color, float speed, FleckDef def = null)
        {
            if (map == null) return;
            float radians = angle * Mathf.Deg2Rad;
            Vector3 radial = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NightGuyParticles>(map))?.Add(
                center + radial * Mathf.Max(0.95f, radius), radial * speed,
                size, 0.25f, 42, def == FleckDefOf.FireGlow ? 1 : 0);
        }

        public static void EmitImpactEdge(IntVec3 center, Map map, float radius)
        {
            if (map == null || radius <= 0f || !center.InBounds(map)) return;
            Vector3 origin = center.ToVector3Shifted();
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NightGuyParticles>(map))?.EmitImpactEdge(origin, radius);
            if (impactDustDef == null)
                impactDustDef = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraDust")
                    ?? FleckDefOf.DustPuffThick;
            if (impactHeavyDustDef == null)
                impactHeavyDustDef = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraHeavyDust")
                    ?? FleckDefOf.DustPuffThick;
            // Every two game ticks, 50-160 evenly distributed clouds cover the
            // complete circumference. The dense dust sits behind the white lip.
            int count = Mathf.Clamp(Mathf.CeilToInt(radius * 8f), 50, 160);
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Rand.Value) * 360f / count;
                float radians = angle * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
                Vector3 pos = origin + radial * Mathf.Max(0.5f,
                    radius - Rand.Range(1.8f, 3f));
                if (!pos.ToIntVec3().InBounds(map)) continue;
                FleckCreationData dust = FleckMaker.GetDataStatic(pos, map,
                    i % 3 == 0 ? impactDustDef : impactHeavyDustDef,
                    Rand.Range(1.8f, 3.4f));
                dust.solidTimeOverride = 0.13f;
                map.flecks.CreateFleck(dust);
                if (i % 3 != 0) continue;
                // Native thrown dust drifts outward and lingers behind the
                // pressure front after the short dense dust band has faded.
                Vector3 wakePos = origin + radial * Mathf.Max(0.5f,
                    radius - Rand.Range(2.6f, 4.1f));
                if (!wakePos.ToIntVec3().InBounds(map)) continue;
                FleckCreationData wake = FleckMaker.GetDataStatic(wakePos, map,
                    FleckDefOf.DustPuffThick, Rand.Range(1.1f, 1.9f));
                wake.velocityAngle = angle;
                wake.velocitySpeed = Rand.Range(1.2f, 3.2f);
                wake.solidTimeOverride = 0.12f;
                map.flecks.CreateFleck(wake);
            }
        }

        public static void EmitImpactBurst(IntVec3 center, Map map, bool emitRedSteam = true)
        {
            if (map == null || !center.InBounds(map)) return;
            if (emitRedSteam)
                NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NightGuyParticles>(map)
                    ?.EmitImpactBurst(center.ToVector3Shifted());
            // Native debris-colored dust supplements the red vapor at impact.
            for (int i = 0; i < 36; i++)
            {
                float angle = i * 10f + Rand.Range(-3f, 3f);
                float radians = angle * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
                Vector3 pos = center.ToVector3Shifted() + radial * Rand.Range(1.5f, 3.5f);
                if (!pos.ToIntVec3().InBounds(map)) continue;
                FleckCreationData dust = FleckMaker.GetDataStatic(pos, map,
                    FleckDefOf.DustPuffThick, Rand.Range(1.6f, 2.8f));
                dust.velocityAngle = angle;
                dust.velocitySpeed = Rand.Range(3.5f, 6.5f);
                dust.solidTimeOverride = 0.35f;
                map.flecks.CreateFleck(dust);
            }
        }
    }

    // Dead Gate always emits red vapor. Night Guy substitutes a much denser
    // burst while active; removal/death stops emission at the next game tick.
    [HarmonyPatch(typeof(NinjutsuSystem.HediffComp_EightGates),
        nameof(NinjutsuSystem.HediffComp_EightGates.CompPostTick))]
    internal static class NightGuyDeathGateVaporPatch
    {
        private static void Postfix(NinjutsuSystem.HediffComp_EightGates __instance)
        {
            Pawn pawn = __instance?.parent?.pawn;
            if (pawn?.Spawned != true || pawn.Dead || pawn.Map == null
                || __instance.parent.Severity < 7.5f) return;
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
                if (hediff.def.defName == "SC_NightGuyDash") return;
            // The shared hollow perimeter now owns normal Dead Gate emission.
        }
    }

    // Replace only the legacy Dead Gate flecks, so its idle emission is 360/s
    // and Night Guy really is 6-8 times as dense. Green and blue stay native.
    [HarmonyPatch(typeof(NinjutsuSystem.EightGatesVisualUtility),
        nameof(NinjutsuSystem.EightGatesVisualUtility.EmitVapor))]
    internal static class NightGuyReplaceDeathGateVaporPatch
    {
        private static bool Prefix(int gate) => true;
    }

    [HarmonyPatch(typeof(Ability), "WarmupTick")]
    internal static class NightGuySteamWarmupPatch
    {
        private static void Postfix(Ability __instance)
        {
            if (__instance?.def?.defName == "SC_NightGuy"
                && EightGatesUltimateUtility.CurrentGate(__instance.pawn) >= 8)
                NightGuySteamVisual.EmitCharge(__instance.pawn, 0f);
        }
    }
}
