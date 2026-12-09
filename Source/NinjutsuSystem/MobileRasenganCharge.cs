using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class MobileRasenganCharge : IExposable
    {
        public Pawn caster;
        public string abilityId;
        public int ticks, totalTicks;
        public bool automatic;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref abilityId, "ability");
            Scribe_Values.Look(ref ticks, "ticks");
            Scribe_Values.Look(ref totalTicks, "totalTicks", 1);
            Scribe_Values.Look(ref automatic, "automatic", false);
        }
    }

    // Keep the original warmup duration and Activate payment/impact path, but
    // don't replace the pawn's movement job with a stationary casting job.
    public sealed class MapComponent_MobileRasenganCharge : MapComponent
    {
        private List<MobileRasenganCharge> charges = new List<MobileRasenganCharge>();
        public MapComponent_MobileRasenganCharge(Map map) : base(map) { }
        public bool Busy(Pawn pawn) => charges.Any(c => c.caster == pawn);
        public bool Progress(Pawn pawn, out string id, out float progress)
        {
            var charge = charges.FirstOrDefault(c => c.caster == pawn);
            id = charge?.abilityId; progress = charge == null ? 0f : 1f - charge.ticks / (float)Mathf.Max(1, charge.totalTicks);
            return charge != null;
        }
        public bool Start(Ability art)
        {
            Pawn pawn = art?.pawn;
            if (pawn?.Spawned != true || !FlyingRaijinComboRules.Sphere(art.def.defName) || Busy(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).Busy(pawn) || !art.CanQueueCast ||
                !FlyingRaijinCombo.CanUse(art, new LocalTargetInfo(pawn), false)) return false;
            int ticks = Mathf.Max(1, Mathf.RoundToInt(art.verb.WarmupTime * pawn.GetStatValue(StatDefOf.AimingDelayFactor) * 60f));
            charges.Add(new MobileRasenganCharge { caster = pawn, abilityId = art.def.defName, totalTicks = ticks, ticks = ticks,
                automatic = ShadowCloneCombatUtility.QueuingAutomaticCast });
            NinjutsuCastFeedback.BeginCustom(pawn, art.def.defName);
            return true;
        }
        public void Cancel(Pawn pawn, bool automaticOnly = false)
        {
            if (charges.RemoveAll(c => c.caster == pawn && (!automaticOnly || c.automatic)) > 0)
                NinjutsuCastFeedback.EndCustom(pawn, true);
        }
        public override void MapComponentTick()
        {
            foreach (var charge in charges.ToList())
            {
                Pawn pawn = charge.caster;
                if (pawn?.Spawned != true || pawn.Map != map || pawn.Dead || pawn.Downed || pawn.InMentalState ||
                    FiveElementUtility.Restrained(pawn) || pawn.stances?.stunner?.Stunned == true || NinjutsuCastState.Interrupted(pawn) ||
                    (charge.automatic && !DraftedAutoCasting.Allows(pawn, charge.abilityId)))
                { charges.Remove(charge); NinjutsuCastFeedback.EndCustom(pawn, true); continue; }
                if (NinjutsuCastFeedback.CurrentAbility(pawn) != charge.abilityId) NinjutsuCastFeedback.BeginCustom(pawn, charge.abilityId);
                NinjutsuCastFeedback.UpdateCustom(pawn, 1f - charge.ticks / (float)Mathf.Max(1, charge.totalTicks));
                if (--charge.ticks > 0) continue;
                charges.Remove(charge); NinjutsuCastFeedback.EndCustom(pawn, false);
                Ability art = FlyingRaijinCombo.Art(pawn, charge.abilityId);
                if (FlyingRaijinCombo.CanUse(art, new LocalTargetInfo(pawn), charge.automatic))
                    art.Activate(new LocalTargetInfo(pawn), LocalTargetInfo.Invalid);
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref charges, "mobileRasenganCharges", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) charges = charges ?? new List<MobileRasenganCharge>();
        }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.QueueCastingJob), new[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class MobileRasenganOrderPatch
    {
        private static bool Prefix(Ability __instance)
        {
            if (!FlyingRaijinComboRules.Sphere(__instance?.def?.defName)) return true;
            if (__instance.pawn?.Spawned == true) (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(__instance.pawn.Map)).Start(__instance);
            return false;
        }
    }
}
