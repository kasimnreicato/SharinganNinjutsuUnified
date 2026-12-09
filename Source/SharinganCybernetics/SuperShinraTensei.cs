using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SharinganCybernetics
{
    public class CompProperties_SuperShinraTensei : CompProperties_AbilityEffect
    {
        public CompProperties_SuperShinraTensei() => compClass = typeof(CompAbilityEffect_SuperShinraTensei);
    }

    public class CompAbilityEffect_SuperShinraTensei : CompAbilityEffect
    {
        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest) =>
            RinneganUtility.CanPayLinked(parent.pawn, RinneganUtility.LinkedSuperShinraCost) && base.CanApplyOn(target, dest);

        public override bool GizmoDisabled(out string reason) =>
            RinneganUtility.LinkedGizmoDisabled(parent.pawn, RinneganUtility.LinkedSuperShinraCost, out reason) ||
            base.GizmoDisabled(out reason);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            if (caster?.Spawned != true || !RinneganUtility.HasRinnegan(caster)) return;
            base.Apply(target, dest);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SuperShinraTensei>(caster.Map))?.Begin(caster);
        }
    }

    public class SuperShinraCastState : IExposable
    {
        public Pawn caster;
        public IntVec3 origin = IntVec3.Invalid;
        public int elapsed;
        public int nextLine;

        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref origin, "origin", IntVec3.Invalid);
            Scribe_Values.Look(ref elapsed, "elapsed", 0);
            Scribe_Values.Look(ref nextLine, "nextLine", 0);
        }
    }

    public class SuperShinraWaveState : IExposable
    {
        public Pawn caster;
        public IntVec3 origin = IntVec3.Invalid;
        public int radius;
        public int ticks;
        public HashSet<int> affected = new HashSet<int>();
        public List<IntVec3>[] rings;
        public Mesh dustMesh;
        public Mesh outerDustMesh;
        public Mesh edgeMesh;
        private List<int> savedAffected = new List<int>();

        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving) savedAffected = affected.ToList();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref origin, "origin", IntVec3.Invalid);
            Scribe_Values.Look(ref radius, "radius", 0);
            Scribe_Values.Look(ref ticks, "ticks", 0);
            Scribe_Collections.Look(ref savedAffected, "affected", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                affected = new HashSet<int>(savedAffected ?? new List<int>());
        }
    }

    [StaticConstructorOnStartup]
    internal static class SuperShinraRingVisual
    {
        private const int Segments = 192;
        private static readonly Material DustMaterial = MaterialPool.MatFrom(
            BaseContent.WhiteTex, ShaderDatabase.Transparent, new Color(0.61f, 0.56f, 0.49f, 0.43f));
        private static readonly Material OuterDustMaterial = MaterialPool.MatFrom(
            BaseContent.WhiteTex, ShaderDatabase.Transparent, new Color(0.72f, 0.65f, 0.55f, 0.47f));
        private static readonly Material EdgeMaterial = MaterialPool.MatFrom(
            BaseContent.WhiteTex, ShaderDatabase.Transparent, new Color(0.91f, 0.84f, 0.72f, 0.28f));

        public static Mesh Create(IntVec3 origin, Map map, float radius, float width, float altitude)
        {
            Vector3 center = origin.ToVector3Shifted();
            Vector3[] vertices = new Vector3[Segments * 2];
            Vector2[] uv = new Vector2[vertices.Length];
            List<int> triangles = new List<int>(Segments * 6);
            for (int i = 0; i < Segments; i++)
            {
                float angle = 2f * Mathf.PI * i / Segments;
                Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float uneven = 0.24f * Mathf.Sin(i * 0.59f + radius * 0.45f)
                    + 0.13f * Mathf.Sin(i * 1.71f - radius * 0.27f);
                float inner = Mathf.Max(0.05f, radius - width * 0.5f + uneven * 0.35f);
                float outer = radius + width * 0.5f + uneven;
                vertices[2 * i] = center + direction * inner;
                vertices[2 * i + 1] = center + direction * outer;
                vertices[2 * i].y = altitude;
                vertices[2 * i + 1].y = altitude;
                uv[2 * i] = new Vector2((float)i / Segments, 0f);
                uv[2 * i + 1] = new Vector2((float)i / Segments, 1f);
            }
            for (int i = 0; i < Segments; i++)
            {
                int next = (i + 1) % Segments;
                if (!vertices[2 * i + 1].ToIntVec3().InBounds(map) ||
                    !vertices[2 * next + 1].ToIntVec3().InBounds(map)) continue;
                triangles.Add(2 * i);
                triangles.Add(2 * next);
                triangles.Add(2 * i + 1);
                triangles.Add(2 * i + 1);
                triangles.Add(2 * next);
                triangles.Add(2 * next + 1);
            }
            Mesh mesh = new Mesh { vertices = vertices, uv = uv, triangles = triangles.ToArray() };
            mesh.RecalculateBounds();
            return mesh;
        }

        public static void Draw(SuperShinraWaveState wave)
        {
            if (wave.dustMesh != null)
                Graphics.DrawMesh(wave.dustMesh, Matrix4x4.identity, DustMaterial, 0);
            if (wave.outerDustMesh != null)
                Graphics.DrawMesh(wave.outerDustMesh, Matrix4x4.identity, OuterDustMaterial, 0);
            if (wave.edgeMesh != null)
                Graphics.DrawMesh(wave.edgeMesh, Matrix4x4.identity, EdgeMaterial, 0);
        }

        public static void Release(SuperShinraWaveState wave)
        {
            if (wave.dustMesh != null) UnityEngine.Object.Destroy(wave.dustMesh);
            if (wave.outerDustMesh != null) UnityEngine.Object.Destroy(wave.outerDustMesh);
            if (wave.edgeMesh != null) UnityEngine.Object.Destroy(wave.edgeMesh);
            wave.dustMesh = null;
            wave.outerDustMesh = null;
            wave.edgeMesh = null;
        }
    }

    public class MapComponent_SuperShinraTensei : MapComponent
    {
        private const int ChargeTicks = 600;
        private const int FullStrengthRadius = 50;
        private const int MaximumRadius = 60;

        private static readonly int[] SpeechTicks = { 0, 75, 150, 225, 310, 430, 570 };
        private static readonly string[] Speech =
        {
            "NAR_9A938F011D8D",
            "NAR_010014D6FA35",
            "NAR_2CBAD37C3AB9",
            "NAR_78AC6769E126",
            "NAR_BE6195A4BA90",
            "NAR_40D16203520F",
            "NAR_D1C8B842977E"
        };

        private List<SuperShinraCastState> casts = new List<SuperShinraCastState>();
        private List<SuperShinraWaveState> waves = new List<SuperShinraWaveState>();

        public MapComponent_SuperShinraTensei(Map map) : base(map) { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref casts, "superShinraCasts", LookMode.Deep);
            Scribe_Collections.Look(ref waves, "superShinraWaves", LookMode.Deep);
            if (casts == null) casts = new List<SuperShinraCastState>();
            if (waves == null) waves = new List<SuperShinraWaveState>();
        }

        public void Begin(Pawn caster)
        {
            if (caster?.Spawned != true || caster.Map != map ||
                casts.Any(state => state.caster == caster)) return;
            if (!RinneganUtility.TryPayLinked(caster, RinneganUtility.LinkedSuperShinraCost)) return;
            caster.pather?.StopDead();
            SuperShinraCastState cast = new SuperShinraCastState
            {
                caster = caster,
                origin = caster.Position,
                nextLine = 1
            };
            casts.Add(cast);
            NinjutsuSystem.NinjutsuCastFeedback.BeginCustom(caster,"SC_SuperShinraTensei");
            Say(caster, NinjutsuSystem.NinjaLocalization.T(Speech[0]));
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            TickCasts();
            TickWaves();
        }

        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if (Find.CurrentMap != map) return;
            foreach (SuperShinraWaveState wave in waves)
                SuperShinraRingVisual.Draw(wave);
        }

        private void TickCasts()
        {
            for (int i = casts.Count - 1; i >= 0; i--)
            {
                SuperShinraCastState cast = casts[i];
                Pawn caster = cast.caster;
                if (caster?.Spawned != true || caster.Map != map || caster.Dead ||
                    caster.Downed || caster.Position != cast.origin ||
                    !RinneganUtility.HasRinnegan(caster))
                {
                    NinjutsuSystem.NinjutsuCastFeedback.EndCustom(caster,true);
                    casts.RemoveAt(i);
                    if (caster?.Spawned == true)
                        Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_C17531E4E20D"), caster,
                            MessageTypeDefOf.RejectInput, false);
                    continue;
                }

                caster.pather?.StopDead();
                cast.elapsed++;NinjutsuSystem.NinjutsuCastFeedback.UpdateCustom(caster,cast.elapsed/(float)ChargeTicks);
                while (cast.nextLine < Speech.Length &&
                       cast.elapsed >= SpeechTicks[cast.nextLine])
                    Say(caster, NinjutsuSystem.NinjaLocalization.T(Speech[cast.nextLine++]));

                if (cast.elapsed % 45 == 0)
                    FleckMaker.Static(caster.Position, map, FleckDefOf.PsycastAreaEffect,
                        2.2f + 1.8f * cast.elapsed / ChargeTicks);

                if (cast.elapsed < ChargeTicks) continue;
                SuperShinraWaveState wave = new SuperShinraWaveState
                {
                    caster = caster,
                    origin = cast.origin,
                    rings = BuildRings(cast.origin)
                };
                waves.Add(wave);
                ProcessRing(wave);
                NinjutsuSystem.NinjutsuCastFeedback.EndCustom(caster,false);
                if(!NinjutsuSystem.NinjutsuStageAudio.LegacyRelease(caster,"SC_SuperShinraTensei"))DefDatabase<SoundDef>.GetNamedSilentFail("SC_ShinraTenseiSound")
                    ?.PlayOneShot(new TargetInfo(cast.origin, map));
                FleckMaker.Static(cast.origin, map, FleckDefOf.PsycastAreaEffect, 6f);
                casts.RemoveAt(i);
            }
        }

        private void TickWaves()
        {
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                SuperShinraWaveState wave = waves[i];
                if (++wave.ticks % 2 != 0) continue;
                if (++wave.radius > MaximumRadius)
                {
                    SuperShinraRingVisual.Release(wave);
                    waves.RemoveAt(i);
                    continue;
                }
                if (wave.rings == null) wave.rings = BuildRings(wave.origin);
                ProcessRing(wave);
            }
        }

        private List<IntVec3>[] BuildRings(IntVec3 origin)
        {
            List<IntVec3>[] rings = new List<IntVec3>[MaximumRadius + 1];
            for (int i = 0; i < rings.Length; i++) rings[i] = new List<IntVec3>();
            if (origin.InBounds(map)) rings[0].Add(origin);
            for (int dx = -MaximumRadius; dx <= MaximumRadius; dx++)
            for (int dz = -MaximumRadius; dz <= MaximumRadius; dz++)
            {
                int distanceSquared = dx * dx + dz * dz;
                if (distanceSquared == 0 || distanceSquared > MaximumRadius * MaximumRadius) continue;
                IntVec3 cell = origin + new IntVec3(dx, 0, dz);
                if (!cell.InBounds(map)) continue;
                int radius = Mathf.CeilToInt(Mathf.Sqrt(distanceSquared));
                rings[radius].Add(cell);
            }
            return rings;
        }

        private void ProcessRing(SuperShinraWaveState wave)
        {
            int radius = wave.radius;
            List<IntVec3> cells = wave.rings[radius];
            float strength = radius <= FullStrengthRadius ? 1f :
                Mathf.Clamp01((MaximumRadius - radius) /
                              (float)(MaximumRadius - FullStrengthRadius));
            var pulse = NinjutsuSystem.ElementalRepulsion.Radial(wave.origin, radius - 1f, radius, strength, true, wave);
            RinneganUtility.PushElementalAttacks(map, pulse);
            List<Thing> impacted = new List<Thing>();
            foreach (IntVec3 cell in cells)
            foreach (Thing thing in cell.GetThingList(map))
                if (thing != wave.caster && thing.Spawned &&
                    !NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(wave.caster, thing) &&
                    wave.affected.Add(thing.thingIDNumber)) impacted.Add(thing);

            Thing instigator = wave.caster != null && !wave.caster.Destroyed ? wave.caster : null;
            foreach (Thing thing in impacted)
            {
                if (!thing.Spawned) continue;
                if (strength <= 0f) continue;
                if (pulse.PushFire(thing)) continue;
                if (thing is Plant)
                {
                    if (radius <= FullStrengthRadius) thing.Destroy(DestroyMode.KillFinalize);
                    else if (thing.def.useHitPoints)
                        thing.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 5000f * strength, 2f, -1f, instigator));
                    continue;
                }
                if (!(thing is Building)||!NinjutsuSystem.NinjutsuDestruction.Allows(thing)) continue;
                if (IsThinWall(thing))
                    thing.Destroy(DestroyMode.KillFinalize);
                else if (thing.def.useHitPoints && thing.def.building?.isNaturalRock != true)
                    thing.TakeDamage(new DamageInfo(DamageDefOf.Blunt,
                        5000f * strength, 2f, -1f, instigator));
            }
            // Destruction can create new chunks and equipment on this same ring.
            foreach (IntVec3 cell in cells)
            foreach (Thing thing in cell.GetThingList(map))
                if (thing.Spawned && thing.def.category == ThingCategory.Item &&
                    wave.affected.Add(thing.thingIDNumber)) impacted.Add(thing);
            foreach (Thing thing in impacted)
            {
                if (!thing.Spawned) continue;
                if (thing is Projectile projectile)
                    RinneganUtility.RepelProjectile(projectile, pulse);
                else if (thing is Pawn pawn && !pawn.Dead && strength > 0f)
                {
                    PushThing(pawn, wave.origin, strength);
                    if (!pawn.Dead)
                        NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(pawn, new DamageInfo(DamageDefOf.Blunt,
                            100f * strength, 0.55f, -1f, instigator));
                }
                else if (thing.def.category == ThingCategory.Item && strength > 0f)
                    PushThing(thing, wave.origin, strength);
            }

            SuperShinraRingVisual.Release(wave);
            float ringWidth = Mathf.Clamp(radius * 0.11f, 1.3f, 5.2f);
            wave.dustMesh = SuperShinraRingVisual.Create(wave.origin, map,
                Mathf.Max(0.1f, radius - 0.2f), ringWidth, 0.42f);
            wave.outerDustMesh = SuperShinraRingVisual.Create(wave.origin, map,
                radius + 1.5f, Mathf.Clamp(radius * 0.095f, 1.5f, 4.5f), 0.43f);
            wave.edgeMesh = SuperShinraRingVisual.Create(wave.origin, map,
                radius + 0.25f, Mathf.Clamp(radius * 0.025f, 0.35f, 1.1f), 0.45f);

            FleckDef dust = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraDust");
            FleckDef heavyDust = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraHeavyDust");
            FleckDef pressure = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraPressure");
            int spacing = Mathf.Max(1, cells.Count / 100);
            int particle = 0;
            for (int j = 0; j < cells.Count; j += spacing)
            {
                IntVec3 cell = cells[j];
                Vector3 pos = cell.ToVector3Shifted();
                Vector3 outward = pos - wave.origin.ToVector3Shifted();
                outward.y = 0f;
                if (outward.sqrMagnitude > 0.01f) outward.Normalize();
                float visualStrength = Mathf.Max(0.7f, strength);
                if (dust != null)
                {
                    FleckMaker.Static(pos + outward * Rand.Range(-1.6f, 1.4f), map,
                        dust, Rand.Range(2.0f, 3.0f) * visualStrength);
                    if (particle % 3 == 0)
                        FleckMaker.Static(pos + outward * Rand.Range(1.0f, 3.0f), map,
                            dust, Rand.Range(1.8f, 2.7f) * visualStrength);
                }
                if (heavyDust != null && particle % 2 == 0)
                    FleckMaker.Static(pos + outward * Rand.Range(0.0f, 2.6f), map,
                        heavyDust, Rand.Range(3.1f, 4.4f) * visualStrength);
                if (pressure != null && particle % 4 == 0)
                    FleckMaker.Static(pos, map, pressure, 2.0f * visualStrength);
                particle++;
            }
        }

        private bool IsThinWall(Thing thing)
        {
            if (!(thing is Building) || thing.def.passability != Traversability.Impassable ||
                !(thing.def.building?.isWall == true || thing.def.building?.isNaturalRock == true ||
                  thing.def.fillPercent >= 0.9f)) return false;
            IntVec3 cell = thing.Position;
            return (OpenSide(cell + IntVec3.North) && OpenSide(cell + IntVec3.South)) ||
                   (OpenSide(cell + IntVec3.East) && OpenSide(cell + IntVec3.West));
        }

        private bool OpenSide(IntVec3 cell)
        {
            if (!cell.InBounds(map)) return false;
            Building building = cell.GetFirstBuilding(map);
            return building == null || building.def.passability != Traversability.Impassable;
        }

        private void PushThing(Thing thing, IntVec3 origin, float strength)
        {
            Vector3 outward = (thing.Position - origin).ToVector3();
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f) outward = Vector3.right;
            outward.Normalize();
            int maximumPush = Mathf.Max(1, Mathf.RoundToInt(12f * strength));
            for (int step = maximumPush; step >= 1; step--)
            {
                IntVec3 destination = thing.Position + (outward * step).ToIntVec3();
                if (!destination.InBounds(map) || !destination.Walkable(map) ||
                    (thing is Pawn && destination.GetFirstPawn(map) != null)) continue;
                RinneganUtility.MoveThing(thing, destination, map);
                return;
            }
        }

        private void Say(Pawn caster, string line)
        {
            Messages.Message(caster.LabelShort + "：" + line, caster,
                MessageTypeDefOf.NeutralEvent, false);
            if (line.Length <= 10)
                MoteMaker.ThrowText(caster.DrawPos, map, line, new Color(0.87f, 0.82f, 1f));
        }
    }
}
