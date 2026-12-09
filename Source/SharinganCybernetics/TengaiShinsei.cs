using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SharinganCybernetics
{
    public class CompProperties_TengaiShinsei : CompProperties_AbilityEffect
    {
        public CompProperties_TengaiShinsei() => compClass = typeof(CompAbilityEffect_TengaiShinsei);
    }

    public class CompAbilityEffect_TengaiShinsei : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            if (!TengaiCastUtility.Ready(parent.pawn, out reason)) return true;
            return base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (!TengaiCastUtility.CanStart(parent, target, out string reason))
            {
                if (throwMessages) Messages.Message(reason, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_TengaiShinsei>(parent.pawn?.Map))?.Begin(parent.pawn, target.Cell);
        }
    }

    internal static class TengaiCastUtility
    {
        internal const float Cost = 1.2f;
        internal static bool Ready(Pawn pawn, out string reason)
        {
            reason = null;
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed || !RinneganUtility.HasRinnegan(pawn))
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_16008D555095");
            else if ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_TengaiShinsei>(pawn.Map)).IsDescending(pawn))
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_ECB637BD1EA4");
            else if (!OcularPowerUtility.CanPay(pawn, Cost, false))
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_1E5C0F9F3056");
            return reason == null;
        }

        internal static bool CanStart(Ability ability, LocalTargetInfo target, out string reason)
        {
            if (!Ready(ability?.pawn, out reason)) return false;
            if (!target.IsValid || !target.Cell.InBounds(ability.pawn.Map) ||
                ability.pawn.Position.DistanceTo(target.Cell) > ability.verb.EffectiveRange + 0.01f)
            {
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_E0881A0C2656");
                return false;
            }
            if (ability.CooldownTicksRemaining > 0)
            {
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_6337A5437DE3");
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class TengaiCastCostPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Ability __instance, LocalTargetInfo target, ref bool __result)
        {
            if (__instance?.def.defName != "SC_TengaiShinsei") return true;
            if (!TengaiCastUtility.CanStart(__instance, target, out _) ||
                !OcularPowerUtility.TryPay(__instance.pawn, TengaiCastUtility.Cost, true))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    public class TengaiMeteorState : IExposable
    {
        public Pawn caster;
        public IntVec3 target = IntVec3.Invalid;
        public int age;
        public int phase;
        public int radius;
        public HashSet<int> affected = new HashSet<int>();
        public List<IntVec3>[] rings;
        public SuperShinraWaveState visual = new SuperShinraWaveState();
        private List<int> savedAffected = new List<int>();

        public void ExposeData()
        {
            if (Scribe.mode == LoadSaveMode.Saving) savedAffected = affected.ToList();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref target, "target", IntVec3.Invalid);
            Scribe_Values.Look(ref age, "age");
            Scribe_Values.Look(ref phase, "phase");
            Scribe_Values.Look(ref radius, "radius");
            Scribe_Collections.Look(ref savedAffected, "affectedIDs", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                affected = new HashSet<int>(savedAffected ?? new List<int>());
                visual = new SuperShinraWaveState();
                rings = null;
            }
        }
    }

    [StaticConstructorOnStartup]
    internal static class TengaiMeteorVisual
    {
        private static readonly Material Rock = MaterialPool.MatFrom("Things/Effects/ChibakuRock", ShaderDatabase.TransparentPostLight);

        public static void Draw(TengaiMeteorState meteor)
        {
            float t = Mathf.Clamp01(meteor.age / (float)MapComponent_TengaiShinsei.DescentTicks);
            Vector3 position = meteor.target.ToVector3Shifted();
            position.z += (1f - t * t) * 35f;
            position.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            float size = Mathf.Lerp(16f, 23f, t);
            Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(size, size)),
                position, Quaternion.AngleAxis(t * 17f, Vector3.up), Rock, 0);
        }
    }

    public class MapComponent_TengaiShinsei : MapComponent
    {
        public const int DescentTicks = 180;
        public const int CoreRadius = 24;
        public const int MaximumRadius = 50;
        private const float CoreArmorPenetration = 2.5f;
        private const float WaveArmorPenetration = 1.8f;
        public List<TengaiMeteorState> meteors = new List<TengaiMeteorState>();
        public MapComponent_TengaiShinsei(Map map) : base(map) { }

        public bool IsDescending(Pawn caster) => meteors.Any(m => m.phase == 0 && m.caster == caster);
        public bool Begin(Pawn caster, IntVec3 target)
        {
            if (caster?.Spawned != true || caster.Map != map || caster.Dead || caster.Downed ||
                !RinneganUtility.HasRinnegan(caster) || !target.InBounds(map) || IsDescending(caster)) return false;
            meteors.Add(new TengaiMeteorState { caster = caster, target = target });
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref meteors, "tengaiMeteors", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                meteors = (meteors ?? new List<TengaiMeteorState>()).Where(m => m.target.InBounds(map) &&
                    (m.phase == 0 || m.phase == 1) && m.radius <= MaximumRadius).ToList();
        }

        public override void MapComponentUpdate()
        {
            if (Find.CurrentMap != map) return;
            foreach (TengaiMeteorState meteor in meteors)
                if (meteor.phase == 0) TengaiMeteorVisual.Draw(meteor);
                else SuperShinraRingVisual.Draw(meteor.visual);
        }

        public override void MapRemoved()
        {
            foreach (TengaiMeteorState meteor in meteors) SuperShinraRingVisual.Release(meteor.visual);
            meteors.Clear();
            base.MapRemoved();
        }

        public override void MapComponentTick()
        {
            for (int i = meteors.Count - 1; i >= 0; i--)
            {
                TengaiMeteorState meteor = meteors[i];
                if (meteor.phase == 0)
                {
                    if (meteor.caster?.Spawned != true || meteor.caster.Map != map || meteor.caster.Dead ||
                        meteor.caster.Downed || !RinneganUtility.HasRinnegan(meteor.caster))
                    { meteors.RemoveAt(i); continue; }
                    if (++meteor.age < DescentTicks)
                    {
                        if (meteor.age > 110 && meteor.age % 6 == 0)
                            FleckMaker.Static(meteor.target.ToVector3Shifted() + Rand.InsideUnitCircleVec3 * 9f,
                                map, FleckDefOf.DustPuffThick, Rand.Range(3f, 5f));
                        continue;
                    }
                    // Persist the phase before damage: a saved wave never repeats its core impact.
                    meteor.phase = 1;
                    meteor.age = 0;
                    meteor.radius = 0;
                    meteor.rings = BuildRings(meteor.target);
                    ImpactCore(meteor);
                    ProcessRing(meteor);
                }
                else if (++meteor.age % 2 == 0)
                {
                    if (++meteor.radius > MaximumRadius)
                    { SuperShinraRingVisual.Release(meteor.visual); meteors.RemoveAt(i); continue; }
                    if (meteor.rings == null) meteor.rings = BuildRings(meteor.target);
                    ProcessRing(meteor);
                }
            }
        }

        private List<IntVec3>[] BuildRings(IntVec3 center)
        {
            var rings = new List<IntVec3>[MaximumRadius + 1];
            for (int i = 0; i < rings.Length; i++) rings[i] = new List<IntVec3>();
            for (int x = -MaximumRadius; x <= MaximumRadius; x++)
            for (int z = -MaximumRadius; z <= MaximumRadius; z++)
            {
                int d2 = x * x + z * z;
                IntVec3 cell = center + new IntVec3(x, 0, z);
                if (d2 <= MaximumRadius * MaximumRadius && cell.InBounds(map))
                    rings[Mathf.CeilToInt(Mathf.Sqrt(d2))].Add(cell);
            }
            return rings;
        }

        private bool Protected(TengaiMeteorState meteor, Thing thing) => thing == meteor.caster ||
            NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(meteor.caster, thing);
        private Thing Instigator(TengaiMeteorState meteor) => meteor.caster != null &&
            !meteor.caster.Destroyed ? meteor.caster : null;

        private void ImpactCore(TengaiMeteorState meteor)
        {
            var victims = new HashSet<Thing>();
            for (int radius = 0; radius <= CoreRadius; radius++)
            foreach (IntVec3 cell in meteor.rings[radius])
            foreach (Thing thing in cell.GetThingList(map))
                if (!Protected(meteor, thing)) victims.Add(thing);
            foreach (Thing thing in victims)
            {
                if (!thing.Spawned) continue;
                if (thing is Building && thing.def.useHitPoints)
                    thing.TakeDamage(new DamageInfo(DamageDefOf.Blunt, thing.MaxHitPoints + 2500f, 2f, -1f, Instigator(meteor)));
                else if (thing is Pawn pawn && !pawn.Dead)
                    NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(pawn,
                        new DamageInfo(DamageDefOf.Blunt, 180f, CoreArmorPenetration, -1f, Instigator(meteor)));
                else if (thing is Plant)
                    thing.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 300f, 2f, -1f, Instigator(meteor)));
            }
            FleckMaker.Static(meteor.target, map, FleckDefOf.ExplosionFlash, 27f);
            if(NinjutsuSystem.NinjutsuStageAudio.Handles("SC_TengaiShinsei","impact"))NinjutsuSystem.NinjutsuStageAudio.Impact(meteor.caster,"SC_TengaiShinsei",meteor.target,map);else SoundDefOf.Thunder_OffMap.PlayOneShot(new TargetInfo(meteor.target, map));
            for (int n = 0; n < 220; n++)
            {
                IntVec3 cell = meteor.target + (Rand.InsideUnitCircleVec3 * CoreRadius).ToIntVec3();
                if (!cell.InBounds(map)) continue;
                FleckMaker.Static(cell, map, FleckDefOf.DustPuffThick, Rand.Range(3.5f, 6f));
                if (cell.Walkable(map)) FilthMaker.TryMakeFilth(cell, map, ThingDefOf.Filth_RubbleRock);
            }
            ThingDef chunk = DefDatabase<ThingDef>.GetNamedSilentFail("ChunkGranite") ??
                DefDatabase<ThingDef>.GetNamedSilentFail("ChunkSandstone");
            if (chunk != null)
            for (int n = 0; n < 45; n++)
            {
                IntVec3 cell = meteor.target + (Rand.InsideUnitCircleVec3 * 17f).ToIntVec3();
                if (!cell.InBounds(map) || !cell.Walkable(map)) continue;
                Thing rock = ThingMaker.MakeThing(chunk);
                if (!GenPlace.TryPlaceThing(rock, cell, map, ThingPlaceMode.Near)) rock.Destroy(DestroyMode.Vanish);
            }
        }

        private void ProcessRing(TengaiMeteorState meteor)
        {
            List<IntVec3> cells = meteor.rings[meteor.radius];
            var impacted = new List<Thing>();
            foreach (IntVec3 cell in cells)
            foreach (Thing thing in cell.GetThingList(map))
                if (!(thing is Pawn) && thing.Spawned && !Protected(meteor, thing) &&
                    meteor.affected.Add(thing.thingIDNumber)) impacted.Add(thing);
            // A moving pawn can enter a ring after it was processed. Check the area swept
            // so far and keep the saved hit record so a push cannot cause repeat damage.
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
                if (!pawn.Dead && pawn.Position.InHorDistOf(meteor.target, meteor.radius) &&
                    !Protected(meteor, pawn) && meteor.affected.Add(pawn.thingIDNumber))
                    impacted.Add(pawn);

            float strength = Mathf.Lerp(1f, 0.3f, meteor.radius / (float)MaximumRadius);
            foreach (Thing thing in impacted)
                if (thing.Spawned && thing is Building && thing.def.useHitPoints)
                    thing.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 2200f * strength, 1.2f, -1f, Instigator(meteor)));
            foreach (IntVec3 cell in cells)
            foreach (Thing thing in cell.GetThingList(map))
                if (thing.Spawned && thing.def.category == ThingCategory.Item &&
                    meteor.affected.Add(thing.thingIDNumber)) impacted.Add(thing);
            foreach (Thing thing in impacted)
            {
                if (!thing.Spawned) continue;
                if (thing is Pawn pawn && !pawn.Dead)
                {
                    float pawnStrength = Mathf.Lerp(1f, 0.3f, pawn.Position.DistanceTo(meteor.target) / MaximumRadius);
                    NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(pawn,
                        new DamageInfo(DamageDefOf.Blunt, 90f * pawnStrength, WaveArmorPenetration, -1f, Instigator(meteor)));
                    if (pawn.Spawned && !pawn.Dead) Push(pawn, meteor.target, pawnStrength);
                }
                else if (thing.def.category == ThingCategory.Item) Push(thing, meteor.target, strength);
                else if (thing is Projectile) thing.Destroy(DestroyMode.Vanish);
            }
            SuperShinraRingVisual.Release(meteor.visual);
            float radius = Mathf.Max(0.1f, meteor.radius);
            float width = Mathf.Clamp(radius * 0.15f, 2f, 7f);
            meteor.visual.dustMesh = SuperShinraRingVisual.Create(meteor.target, map, radius, width, 0.42f);
            meteor.visual.outerDustMesh = SuperShinraRingVisual.Create(meteor.target, map, radius + 2f, width * 0.8f, 0.43f);
            meteor.visual.edgeMesh = SuperShinraRingVisual.Create(meteor.target, map, radius + 0.5f, 1.2f, 0.45f);
            FleckDef dust = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraDust") ?? FleckDefOf.DustPuffThick;
            FleckDef heavy = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraHeavyDust") ?? FleckDefOf.DustPuffThick;
            int spacing = Mathf.Max(1, Mathf.CeilToInt(cells.Count / 140f));
            for (int i = 0; i < cells.Count; i += spacing)
            {
                Vector3 pos = cells[i].ToVector3Shifted();
                Vector3 outward = (pos - meteor.target.ToVector3Shifted()).normalized;
                FleckMaker.Static(pos + outward * Rand.Range(-2f, 2f), map, dust, Rand.Range(3f, 4.5f));
                FleckMaker.Static(pos + outward * Rand.Range(0f, 3f), map, heavy, Rand.Range(3.5f, 5.5f));
            }
        }

        private void Push(Thing thing, IntVec3 origin, float strength)
        {
            Vector3 direction = (thing.Position - origin).ToVector3().normalized;
            if (direction.sqrMagnitude < 0.01f) direction = Vector3.right;
            IntVec3 original = thing.Position;
            for (int step = Mathf.Max(1, Mathf.RoundToInt(16f * strength)); step >= 1; step--)
            {
                IntVec3 destination = original + (direction * step).ToIntVec3();
                if (!destination.InBounds(map) || !destination.Walkable(map) ||
                    (thing is Pawn && destination.GetFirstPawn(map) != null)) continue;
                if (thing is Pawn pawn)
                {
                    pawn.pather?.StopDead();
                    pawn.Position = destination;
                    pawn.Notify_Teleported(false, false);
                }
                else
                {
                    thing.DeSpawn(DestroyMode.Vanish);
                    // Spawn the existing object directly: Near placement would merge stacks,
                    // removing the pushed object's identity and its saved per-wave hit record.
                    GenSpawn.Spawn(thing, destination, map, WipeMode.Vanish);
                }
                return;
            }
        }
    }
}
