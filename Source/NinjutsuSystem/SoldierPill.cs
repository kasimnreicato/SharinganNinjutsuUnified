using HarmonyLib;
using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public class IngestionOutcomeDoer_RestoreChakra:IngestionOutcomeDoer
    {
        public float chakraFraction=.7f;
        protected override void DoIngestionOutcomeSpecial(Pawn pawn,Thing ingested,int ingestedCount)
        {
            if (pawn?.health == null || ingestedCount <= 0) return;
            var historyDef = DefDatabase<HediffDef>.GetNamed("NS_SoldierPillTolerance");
            var history = pawn.health.hediffSet.GetFirstHediffOfDef(historyDef) as Hediff_SoldierPillTolerance;
            if (history == null)
            {
                history = (Hediff_SoldierPillTolerance)HediffMaker.MakeHediff(historyDef, pawn);
                pawn.health.AddHediff(history);
            }
            ChakraUtility.Ensure(pawn);
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            float restored = 0f;
            for (int i = 0; i < ingestedCount; i++)
            {
                float multiplier = history.TakeDose();
                if (chakra != null)
                {
                    float before = chakra.chakra;
                    chakra.chakra = Mathf.Min(chakra.Maximum, before + chakra.Maximum * chakraFraction * multiplier);
                    restored += chakra.chakra - before;
                }
                if (pawn.needs?.rest != null)
                    pawn.needs.rest.CurLevelPercentage = Mathf.Min(1f, pawn.needs.rest.CurLevelPercentage + .7f * multiplier);
            }
            if (pawn.needs?.food != null) pawn.needs.food.CurLevelPercentage = 1f;
            if (pawn.Spawned) MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, NinjutsuSystem.NinjaLocalization.T("NAR_275708EF0CBE", restored), new Color(.2f,.65f,1f));
        }
    }

    public class Hediff_SoldierPillTolerance : Hediff
    {
        private SoldierPillDoseHistory history = new SoldierPillDoseHistory();
        public override bool ShouldRemove => history.activeUntil == 0 && history.doseTicks.Count == 0;
        public override string LabelInBrackets => NinjutsuSystem.NinjaLocalization.T("NAR_0CF9EB37D6E7", history.doseTicks.Count);
        public override string TipStringExtra => base.TipStringExtra +
            NinjutsuSystem.NinjaLocalization.T("NAR_A017D3A87652", 70f * SoldierPillDoseHistory.RecoveryMultiplier(history.doseTicks.Count));

        public float TakeDose()
        {
            int now = Find.TickManager.TicksGame;
            Advance(now);
            float multiplier = history.TakeDose(now);
            var activeDef = DefDatabase<HediffDef>.GetNamed("NS_SoldierPillSustenance");
            var active = pawn.health.hediffSet.GetFirstHediffOfDef(activeDef) as Hediff_SoldierPillTimed;
            if (active == null)
            {
                active = (Hediff_SoldierPillTimed)HediffMaker.MakeHediff(activeDef, pawn);
                active.endTick = history.activeUntil;
                pawn.health.AddHediff(active);
            }
            active.endTick = history.activeUntil;
            return multiplier;
        }

        private void Advance(int now)
        {
            history.Prune(now);
            int peak = history.FinishEffect(now);
            if (peak < 3) return;
            var aftermathDef = DefDatabase<HediffDef>.GetNamed("NS_SoldierPillAftereffects");
            var aftermath = pawn.health.hediffSet.GetFirstHediffOfDef(aftermathDef) as Hediff_SoldierPillAftereffects;
            if (aftermath == null)
            {
                aftermath = (Hediff_SoldierPillAftereffects)HediffMaker.MakeHediff(aftermathDef, pawn);
                aftermath.Configure(peak, now);
                pawn.health.AddHediff(aftermath);
            }
            else aftermath.Configure(peak, now);
            if (pawn.Spawned && pawn.Faction == Faction.OfPlayer)
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_695FEBC7976A", pawn.LabelShort, (peak >= 4 ? NinjutsuSystem.NinjaLocalization.T("NAR_73EB0E14E307") : "")), pawn, MessageTypeDefOf.NegativeHealthEvent);
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            Advance(Find.TickManager.TicksGame);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref history.doseTicks, "soldierPillDoseTicks", LookMode.Value);
            Scribe_Values.Look(ref history.activeUntil, "soldierPillActiveUntil");
            Scribe_Values.Look(ref history.pendingPeak, "soldierPillPendingPeak");
            if (history.doseTicks == null) history.doseTicks = new System.Collections.Generic.List<int>();
        }
    }

    public class Hediff_SoldierPillTimed : Hediff
    {
        public int endTick;
        public override bool ShouldRemove => Find.TickManager.TicksGame >= endTick;
        public override string LabelInBrackets => NinjutsuSystem.NinjaLocalization.T("NAR_C151D62D3DD9", Math.Max(0, endTick - Find.TickManager.TicksGame) / 2500f);
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref endTick, "soldierPillEndTick");
        }
    }

    public class Hediff_SoldierPillAftereffects : Hediff_SoldierPillTimed
    {
        private int peakDoses;
        private bool crisisChecked;

        public void Configure(int doses, int now)
        {
            if (doses > peakDoses) crisisChecked = false;
            peakDoses = Math.Max(doses, peakDoses);
            endTick = Math.Max(endTick, now + SoldierPillDoseHistory.DayTicks * (peakDoses >= 4 ? 2 : 1));
            Severity = peakDoses >= 5 ? 3f : peakDoses >= 4 ? 2f : 1f;
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (crisisChecked || ShouldRemove || pawn.Dead) return;
            crisisChecked = true;
            if (peakDoses < 4) return;
            float chance = peakDoses >= 6 ? .9f : peakDoses == 5 ? .7f : .5f;
            // Roll once per worsening course, never once per frame or reload.
            if (Rand.Chance(chance))
            {
                var heart = pawn.health.hediffSet.GetNotMissingParts().FirstOrDefault(p => p.def == BodyPartDefOf.Heart);
                var attackDef = DefDatabase<HediffDef>.GetNamed("HeartAttack");
                if (heart != null && !pawn.health.hediffSet.HasHediff(attackDef))
                {
                    var attack = HediffMaker.MakeHediff(attackDef, pawn, heart);
                    attack.Severity = .6f;
                    pawn.health.AddHediff(attack, heart);
                    if (pawn.Spawned) Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_C97CE64E5013", pawn.LabelShort), pawn, MessageTypeDefOf.NegativeHealthEvent);
                }
            }
            if (Rand.Chance(Mathf.Min(.95f, chance + .15f)))
            {
                var shockDef = DefDatabase<HediffDef>.GetNamed("NS_SoldierPillShock");
                if (!pawn.health.hediffSet.HasHediff(shockDef)) pawn.health.AddHediff(shockDef);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref peakDoses, "soldierPillPeakDoses");
            Scribe_Values.Look(ref crisisChecked, "soldierPillCrisisChecked");
        }
    }

    public class ThoughtWorker_SoldierPillAftereffects : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn pawn)
        {
            var effect = pawn.health?.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_SoldierPillAftereffects"));
            return effect != null && !effect.ShouldRemove
                ? ThoughtState.ActiveAtStage(Mathf.Clamp((int)effect.Severity - 1, 0, 2))
                : ThoughtState.Inactive;
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.Ingested))]
    public static class ChakraFoodRecoveryPatch
    {
        public static void Postfix(Thing __instance, Pawn ingester, float __result)
        {
            if (ingester?.RaceProps?.Humanlike != true || __result <= 0f ||
                __instance?.def?.ingestible == null ||
                __instance.def.defName == "NS_SoldierPill") return;

            HediffComp_Chakra chakra = ChakraUtility.Comp(ingester);
            if (chakra == null) return;
            // Actual nutrition eaten determines the gain, so partial meals give less.
            chakra.chakra = Mathf.Min(chakra.Maximum, chakra.chakra + __result * 12f);
        }
    }
}
