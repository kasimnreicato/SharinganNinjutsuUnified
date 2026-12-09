using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public sealed class HediffCompProperties_KamuiUpkeep : HediffCompProperties
    {
        public HediffCompProperties_KamuiUpkeep() => compClass = typeof(HediffComp_KamuiUpkeep);
    }

    public sealed class HediffComp_KamuiUpkeep : HediffComp
    {
        private const double CostPerTick = 10d / 2500d;
        private double roundingRemainder;
        private bool exhausted;

        public override bool CompShouldRemove => exhausted;

        public override void CompPostTick(ref float severityAdjustment)
        {
            if (exhausted) return;
            var pool = OcularPowerUtility.PaymentComp(parent.pawn);
            if (pool != null)
            {
                double cost = CostPerTick + roundingRemainder;
                float before = pool.Power;
                pool.Spend((float)cost);
                roundingRemainder = cost - ((double)before - pool.Power);
                if (pool.Power > 0f) return;
            }

            exhausted = true;
            if (parent.pawn.Faction == Faction.OfPlayer && parent.pawn.Spawned)
                Messages.Message(NinjaLocalization.T("SC_KamuiPowerEnded", parent.pawn.LabelShortCap), parent.pawn, MessageTypeDefOf.NeutralEvent, false);
        }

        public override void CompExposeData()
        {
            Scribe_Values.Look(ref roundingRemainder, "kamuiUpkeepRemainder");
            Scribe_Values.Look(ref exhausted, "kamuiUpkeepExhausted");
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    [HarmonyAfter("KasiNotFound.NinjutsuSystem")]
    internal static class KamuiEndGizmo
    {
        internal const string AbilityId = "SC_KamuiIntangibility";

        internal static Hediff Active(Pawn pawn) =>
            pawn?.health?.hediffSet?.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamedSilentFail("SC_KamuiIntangible"));

        private static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (NinjaCommandDeck163.InPanel || __instance.Faction != Faction.OfPlayer || !__instance.Spawned) return;
            var effect = Active(__instance);
            if (effect == null) return;

            var command = new Command_Action
            {
                defaultLabel = NinjaLocalization.T("SC_KamuiEnd"),
                defaultDesc = NinjaLocalization.T("SC_KamuiEndDesc"),
                icon = DefDatabase<AbilityDef>.GetNamed(AbilityId).uiIcon,
                action = () =>
                {
                    if (__instance.health.hediffSet.hediffs.Contains(effect))
                        __instance.health.RemoveHediff(effect);
                }
            };
            __result = __result.Concat(new[] { command });
        }
    }
}