using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class FiveElementUtility
    {
        public static bool Hit(Thing target, Pawn caster, string ability, ChakraNature nature,
            DamageDef damage, float amount, float armorPen = 0f, int volley = 0, bool applyControlEffects = true)
        {
            if (target == null || target.Destroyed) return false;
            if(nature==ChakraNature.Lightning&&LightningBatteryCharging.TryCharge(caster,ability,target,volley))return true;
            float power = caster == null ? 1f : NatureUtility.Power(caster, nature) *
                MasteryUtility.PowerFactor(caster, ability);
            return NatureCombat.Hit(target, new DamageInfo(damage, amount * power * NinjutsuBalance.S.damage,
                armorPen, -1f, caster), nature, volley, applyControlEffects);
        }

        public static Hediff AddStatus(Pawn pawn, string defName, int ticks,
            float severity = 1f, Pawn caster = null)
        {
            if (pawn?.health == null || pawn.Dead || pawn.Destroyed) return null;
            if (defName != "NS_EarthFistArmor" && defName != "NS_LightningFangsActive" &&
                ShadowCloneNinjutsuSafety.Protects(caster, pawn)) return null;
            if(caster!=null&&(defName=="NS_ElementalBurn"||defName=="NS_Wet"))ticks=Mathf.RoundToInt(ticks*ChakraTrainingRules.DurationFactor(caster,defName=="NS_Wet"?ChakraNature.Water:ChakraNature.Fire));
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
            if (def == null) return null;
            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (def.hediffClass != typeof(Hediff_FiveElementStatus))
            {
                Hediff generic = existing ?? pawn.health.AddHediff(def);
                generic.Severity = Math.Max(generic.Severity, severity);
                HediffComp_Disappears disappear = generic.TryGetComp<HediffComp_Disappears>();
                if (disappear != null) disappear.ticksToDisappear = Math.Max(disappear.ticksToDisappear, ticks);
                return generic;
            }
            Hediff_FiveElementStatus status = existing as Hediff_FiveElementStatus;
            if (status == null)
            {
                status = HediffMaker.MakeHediff(def, pawn) as Hediff_FiveElementStatus;
                if (status == null) return null;
                status.Severity = Math.Max(.01f, severity);
                status.Refresh(ticks, caster);
                pawn.health.AddHediff(status);
            }
            else
            {
                status.Severity = defName == "NS_ElementalBurn" || defName == "NS_ElementalBleeding"
                    ? Mathf.Min(10f, status.Severity + severity) : Math.Max(status.Severity, severity);
                status.Refresh(ticks, caster);
            }
            if (status.Immobilizes)
            {
                pawn.pather?.StopDead();
                pawn.stances?.stunner?.StunFor(Math.Min(ticks, 60), caster, false);
                NinjutsuCastState.ForceInterrupt(pawn);
            }
            return status;
        }
        public static void Burn(Pawn pawn, Pawn caster, float stacks = 1f, int ticks = 600)
        { AddStatus(pawn, "NS_ElementalBurn", ticks, stacks, caster); }
        public static void Bleed(Pawn pawn, float severity, int ticks = 600, Pawn caster = null)
        { if (pawn?.RaceProps?.IsFlesh == true) AddStatus(pawn, "NS_ElementalBleeding", ticks, severity, caster); }
        public static void Paralyze(Pawn pawn, Pawn caster, int ticks = 180, bool shutdown = false)
        { AddStatus(pawn, shutdown && pawn?.RaceProps?.IsMechanoid == true ? "NS_CircuitShutdown" : "NS_ElementalParalysis", ticks, 1f, caster); }
        public static void Wet(Pawn pawn, int ticks = 600, Pawn caster = null)
        {
            if (pawn?.health == null || pawn.Dead || ShadowCloneNinjutsuSafety.Protects(caster, pawn)) return;
            if (pawn.Spawned && !ElementalPressure.Water(caster, pawn.Position, pawn.Map)) return;
            ticks=Mathf.RoundToInt(ticks*ChakraTrainingRules.DurationFactor(caster,ChakraNature.Water));
            ClearBurn(pawn, caster);
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_Wet");
            if (def == null) return;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(def) ?? pawn.health.AddHediff(def);
            HediffComp_Disappears disappear = h.TryGetComp<HediffComp_Disappears>();
            if (disappear != null) disappear.ticksToDisappear = Math.Max(disappear.ticksToDisappear, ticks);
        }
        public static void ClearBurn(Pawn pawn, Pawn caster = null)
        {
            if (pawn?.health?.hediffSet == null) return;
            if (!ElementalPressure.StatusContest(caster, ChakraNature.Water, pawn)) return;
            if (pawn.Spawned && !ElementalPressure.Water(caster, pawn.Position, pawn.Map)) return;
            foreach (Hediff h in pawn.health.hediffSet.hediffs.Where(h => h.def.defName == "NS_ElementalBurn").ToList())
                pawn.health.RemoveHediff(h);
            if (pawn.Spawned) Extinguish(pawn.Position, pawn.Map, caster);
        }
        private static bool HasExtinguishableFire(IntVec3 cell, Map map)
        {
            var things = cell.GetThingList(map);
            for (int i = 0; i < things.Count; i++)
                if (things[i] is Fire || things[i] is NinjutsuGroundFire ||
                    things[i] is Pawn pawn && pawn.GetAttachment(ThingDefOf.Fire) is Fire)
                    return true;
            return false;
        }
        public static bool Extinguish(IntVec3 cell, Map map, Pawn caster = null, float strength = -1f)
        {
            if (map == null || !cell.InBounds(map)) return false;
            if (HasExtinguishableFire(cell, map))
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalSteam>(map)).Contact(cell);
            if (!ElementalPressure.Water(caster, cell, map, strength)) return false;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FireWindArts>(map))?.Extinguish(cell);
            ClearLocalFires(cell, map);
            return true;
        }
        internal static void ExtinguishWaterFilm(IntVec3 cell, Map map, float strength)
        {
            if (!HasExtinguishableFire(cell, map)) return;
            NinjaMapComponents225.Get<MapComponent_ElementalSteam>(map).Contact(cell);
            if (NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map).CanDouseFire(cell, strength))
                ClearLocalFires(cell, map);
        }
        private static void ClearLocalFires(IntVec3 cell, Map map)
        {
            foreach (Thing fire in cell.GetThingList(map).Where(t => t is Fire || t is NinjutsuGroundFire).ToList())
                if (!fire.Destroyed) fire.Destroy(DestroyMode.Vanish);
            foreach (Pawn pawn in cell.GetThingList(map).OfType<Pawn>())
            {
                Fire attached = pawn.GetAttachment(ThingDefOf.Fire) as Fire;
                if (attached != null && !attached.Destroyed) attached.Destroy(DestroyMode.Vanish);
            }
        }
        public static bool IsMetal(IntVec3 cell, Map map)
        {
            if (map == null || !cell.InBounds(map)) return false;
            string terrain = cell.GetTerrain(map)?.defName ?? "";
            return terrain.IndexOf("Metal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                terrain.IndexOf("Steel", StringComparison.OrdinalIgnoreCase) >= 0 ||
                cell.GetThingList(map).Any(t => t is Building &&
                    (t.Stuff?.stuffProps?.categories?.Contains(StuffCategoryDefOf.Metallic) == true ||
                     t.def.costList?.Any(c => c.thingDef == ThingDefOf.Steel) == true));
        }
        public static bool IsWater(IntVec3 cell, Map map)
        {
            if (map == null || !cell.InBounds(map)) return false;
            string name = cell.GetTerrain(map)?.defName ?? "";
            return name.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Marsh", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Swamp", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Mud", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        public static bool WaterTerrain(Pawn pawn) => pawn?.Spawned == true && IsWater(pawn.Position, pawn.Map);
        public static bool IsConductive(IntVec3 cell, Map map) => IsConductiveWater(cell, map) || IsMetal(cell, map);
        internal static bool IsConductiveWater(IntVec3 cell, Map map) => IsWater(cell, map) ||
            (map!=null && cell.InBounds(map) && cell.GetThingList(map).Any(t=>t is Building_WaterWall)) ||
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(map))?.ConductiveWaterContains(cell) == true;
        internal static System.Collections.Generic.IEnumerable<IntVec3> ConductionNeighbors(IntVec3 cell,Map map)
        {
            foreach(IntVec3 d in GenAdj.CardinalDirections)yield return cell+d;
            if(!cell.GetThingList(map).Any(t=>t is Building_WaterWall))yield break;
            foreach(IntVec3 neighbor in GenAdj.CellsAdjacent8Way(new TargetInfo(cell,map)))
                if(neighbor.InBounds(map)&&Math.Abs(neighbor.x-cell.x)+Math.Abs(neighbor.z-cell.z)==2&&
                    neighbor.GetThingList(map).Any(t=>t is Building_WaterWall))yield return neighbor;
        }
        public static bool MountainTerrain(Pawn pawn)
        {
            if (pawn?.Spawned != true) return false;
            string name = pawn.Position.GetTerrain(pawn.Map)?.defName ?? "";
            return name.IndexOf("Rough", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Smooth", StringComparison.OrdinalIgnoreCase) >= 0 ||
                pawn.Map.TileInfo.hilliness >= Hilliness.LargeHills;
        }
        public static void Push(Pawn pawn, IntVec3 origin, int distance, Pawn caster = null)
        {
            if (pawn?.Spawned != true || pawn.Dead || Restrained(pawn) || ShadowCloneNinjutsuSafety.Protects(caster, pawn)) return;
            Vector3 direction = (pawn.Position - origin).ToVector3().normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
            IntVec3 destination = pawn.Position;
            for (int i = 1; i <= distance; i++)
            {
                IntVec3 next = (pawn.Position.ToVector3Shifted() + direction * i).ToIntVec3();
                if (!next.InBounds(pawn.Map) || !next.Walkable(pawn.Map) || next.GetFirstPawn(pawn.Map) != null) break;
                destination = next;
            }
            if (destination == pawn.Position) return;
            NinjaKnockbackMovement.Move(pawn, destination);
        }
        public static bool Restrained(Pawn pawn) => pawn?.health?.hediffSet?.hediffs
            .OfType<Hediff_FiveElementStatus>().Any(h => h.Immobilizes && !h.ShouldRemove) == true;

        // Called after an elemental contest has succeeded, including older arts.
        public static void Interact(Thing target, ChakraNature nature, ref DamageInfo info)
        {
            Pawn pawn = target as Pawn;
            if (nature == ChakraNature.Fire)
            {
                if (EarthWaterArts.InWaterVortex(pawn) && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(pawn?.Map))?.HasWater(pawn.Position) == true) info.SetAmount(info.Amount * .5f);
                Hediff prison = pawn?.health?.hediffSet?.hediffs.FirstOrDefault(h => h.def.defName == "NS_EarthPrison");
                if (prison != null && info.Amount >= 24f) pawn.health.RemoveHediff(prison);
            }
            if (nature == ChakraNature.Water && pawn != null)
            {
                ClearBurn(pawn, info.Instigator as Pawn);
                if (NatureUtility.NatureOf(NinjutsuCastFeedback.CurrentAbility(pawn)) == ChakraNature.Fire &&
                    ElementalPressure.Overcomes(ElementalPressure.Strength(info.Instigator as Pawn, nature), nature,
                        ElementalPressure.Strength(pawn, ChakraNature.Fire), ChakraNature.Fire))
                    NinjutsuCastState.ForceInterrupt(pawn);
            }
            if (nature == ChakraNature.Lightning && pawn != null)
            {
                Hediff prison = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def.defName == "NS_WaterPrison");
                if (prison != null)
                {
                    pawn.health.RemoveHediff(prison);
                    info.SetAmount(info.Amount * 1.5f);
                    Paralyze(pawn, info.Instigator as Pawn, 240, pawn.RaceProps.IsMechanoid);
                }
            }
        }
    }

    public class Hediff_FiveElementStatus : HediffWithComps
    {
        private int expiresAt;
        private int nextDamageTick;
        private Pawn caster;
        public float ElementalStrength { get; private set; }
        public ChakraNature StatusNature => def.defName == "NS_ElementalBurn" ? ChakraNature.Fire :
            def.defName == "NS_WaterPrison" ? ChakraNature.Water : def.defName == "NS_EarthPrison" ? ChakraNature.Earth : (ChakraNature)(-1);
        public bool Immobilizes => def.defName == "NS_CircuitShutdown" ||
            def.defName == "NS_EarthPrison" || def.defName == "NS_WaterPrison";
        public override bool ShouldRemove => base.ShouldRemove || expiresAt > 0 && Find.TickManager.TicksGame >= expiresAt;
        public override float BleedRate => def.defName == "NS_ElementalBleeding" ? Severity * .12f : base.BleedRate;
        public override string LabelInBrackets => NinjutsuSystem.NinjaLocalization.T("NAR_3AB42F37958F", Mathf.Max(0, expiresAt - Find.TickManager.TicksGame) / 60f) +
            (def.defName == "NS_ElementalBurn" ? NinjutsuSystem.NinjaLocalization.T("NAR_E78A28FD6F20", Severity) : "");
        public void Refresh(int ticks, Pawn source)
        {
            expiresAt = Math.Max(expiresAt, Find.TickManager.TicksGame + Math.Max(1, ticks));
            if (source != null)
            {
                float strength = (int)StatusNature >= 0 ? ElementalPressure.Strength(source, StatusNature) : 1f;
                if (strength >= ElementalStrength) { caster = source; ElementalStrength = strength; }
            }
        }
        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (pawn.Dead || !pawn.Spawned || ShouldRemove) return;
            int now = Find.TickManager.TicksGame;
            if (Immobilizes)
            { pawn.pather?.StopDead(); pawn.stances?.stunner?.StunFor(delta + 2, caster, false); }
            if (now < nextDamageTick) return;
            nextDamageTick = now + 60;
            if (def.defName == "NS_ElementalBurn")
            {
                bool wet = pawn.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamedSilentFail("NS_Wet"));
                if (wet || pawn.Map.weatherManager.RainRate > .3f) { Severity -= .5f; return; }
                FiveElementUtility.Hit(pawn, caster, "NS_FireAnnihilationStrike", ChakraNature.Fire, DamageDefOf.Flame, Severity * 1.5f, applyControlEffects: false);
                FleckMaker.ThrowFireGlow(pawn.DrawPos, pawn.Map, .7f);
            }
            else if (def.defName == "NS_EarthPrison")
                FiveElementUtility.Hit(pawn, caster, "NS_EarthPrisonArt", ChakraNature.Earth, DamageDefOf.Blunt, 4f, .1f, applyControlEffects: false);
            else if (def.defName == "NS_WaterPrison")
                FiveElementUtility.Hit(pawn, caster, "NS_WaterPrisonArt", ChakraNature.Water, DamageDefOf.Blunt, 4f, 1f, applyControlEffects: false);
            if (def.defName == "NS_ElementalParalysis" || def.defName == "NS_CircuitShutdown")
                FleckMaker.ThrowMicroSparks(pawn.DrawPos, pawn.Map);
        }
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_Values.Look(ref expiresAt, "fiveElementExpiresAt");
            Scribe_Values.Look(ref nextDamageTick, "fiveElementNextDamage"); Scribe_References.Look(ref caster, "fiveElementCaster");
            float strength = ElementalStrength;
            Scribe_Values.Look(ref strength, "fiveElementStrength", 1f); ElementalStrength = strength;
        }
    }
    [HarmonyPatch(typeof(Verb), nameof(Verb.Available))]
    public static class FiveElementRestrainedVerbPatch
    {
        public static bool Prefix(Verb __instance, ref bool __result)
        { if (!FiveElementUtility.Restrained(__instance.CasterPawn)) return true; __result = false; return false; }
    }
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class FiveElementRestrainedAbilityPatch
    {
        public static bool Prefix(Ability __instance, ref bool __result)
        { if (!FiveElementUtility.Restrained(__instance.pawn)) return true; __result = false; return false; }
    }
    [HarmonyPatch(typeof(Ability), nameof(Ability.GizmoDisabled))]
    public static class FiveElementRestrainedGizmoPatch
    {
        public static bool Prefix(Ability __instance, ref string reason, ref bool __result)
        { if (!FiveElementUtility.Restrained(__instance.pawn)) return true; reason = NinjutsuSystem.NinjaLocalization.T("NAR_FFD5565A5B9C"); __result = true; return false; }
    }
}
