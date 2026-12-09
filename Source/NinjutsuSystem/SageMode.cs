using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public class CompProperties_SageMode : CompProperties_AbilityEffect
    {
        public HediffDef activeHediff;
        public CompProperties_SageMode() => compClass = typeof(CompAbilityEffect_SageMode);
    }

    public class CompAbilityEffect_SageMode : CompAbilityEffect
    {
        public new CompProperties_SageMode Props => (CompProperties_SageMode)props;

        public override bool GizmoDisabled(out string reason)
        {
            HediffComp_Chakra chakra = ChakraUtility.Comp(parent.pawn);
            if (chakra == null)
            {
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_EA5613245976");
                return true;
            }
            reason = null;
            return false;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn pawn = parent.pawn;
            if (pawn == null || Props.activeHediff == null) return;
            Hediff current = pawn.health.hediffSet.GetFirstHediffOfDef(Props.activeHediff);
            if (current != null)
            {
                pawn.health.RemoveHediff(current);
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_D2A2D9F84696", pawn.LabelShort), pawn, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            if (chakra == null) return;
            base.Apply(target, dest);
            chakra.naturalEnergy = chakra.NaturalEnergyMaximum;
            pawn.health.AddHediff(Props.activeHediff);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            chakra.RecordUse(parent.def.defName);
            if (pawn.Spawned)
            {
                FleckMaker.ThrowLightningGlow(pawn.DrawPos, pawn.Map, 2.2f);
                for (int i = 0; i < 10; i++) FleckMaker.ThrowDustPuffThick(pawn.DrawPos + Rand.InsideUnitCircleVec3 * 0.5f, pawn.Map, 1.1f, new Color(1f, 0.62f, 0.12f));
            }
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_829B2C9D3F63", pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    public class HediffCompProperties_SageMode : HediffCompProperties
    {
        public float drainPerSecond = 1f;
        public HediffCompProperties_SageMode() => compClass = typeof(HediffComp_SageMode);
    }

    public class HediffComp_SageMode : HediffComp
    {
        public HediffCompProperties_SageMode Props => (HediffCompProperties_SageMode)props;
        private int ticks;

        public override string CompTipStringExtra
        {
            get
            {
                HediffComp_Chakra chakra = ChakraUtility.Comp(parent.pawn);
                return NinjutsuSystem.NinjaLocalization.T("NAR_6E9DAAF778CE", chakra?.naturalEnergy ?? 0f, chakra?.NaturalEnergyMaximum ?? 0f, Props.drainPerSecond);
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn == null) return;
            ticks++;
            if (pawn.Spawned && ticks % 20 == 0)
                FleckMaker.ThrowDustPuffThick(pawn.DrawPos + Rand.InsideUnitCircleVec3 * 0.35f, pawn.Map, 0.55f, new Color(1f, 0.65f, 0.18f));
            if (ticks % 60 != 0) return;
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            if (chakra == null || chakra.naturalEnergy + 0.001f < Props.drainPerSecond)
            {
                if (chakra != null) chakra.naturalEnergy = 0f;
                pawn.health.RemoveHediff(parent);
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_3AF5B4B9A12B", pawn.LabelShort), pawn, MessageTypeDefOf.NegativeEvent, false);
                return;
            }
            chakra.naturalEnergy -= Props.drainPerSecond;
            if (ticks % 600 == 0)
            {
                Hediff_Injury injury = pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(x => x.Visible).OrderByDescending(x => x.Severity).FirstOrDefault();
                injury?.Heal(1.5f);
            }
        }
    }

    public static class SageModeUtility
    {
        public static void SpendNaturalEnergyForNinjutsu(Pawn pawn, float chakraCost)
        {
            if (!Active(pawn) || chakraCost <= 0f) return;
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            if (chakra == null) return;
            chakra.naturalEnergy = Mathf.Max(0f, chakra.naturalEnergy - chakraCost * 0.2f);
            if (chakra.naturalEnergy > 0.001f) return;
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_SageModeActive");
            Hediff mode = def == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (mode != null) pawn.health.RemoveHediff(mode);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_ED390F60C93C", pawn.LabelShort), pawn, MessageTypeDefOf.NegativeEvent, false);
        }

        public static bool KnownOrActive(Pawn pawn)
        {
            AbilityDef ability = DefDatabase<AbilityDef>.GetNamedSilentFail("NS_SageMode");
            return (ability != null && pawn?.abilities?.GetAbility(ability) != null) || Active(pawn);
        }

        public static bool Active(Pawn pawn)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_SageModeActive");
            return pawn?.health?.hediffSet != null && def != null && pawn.health.hediffSet.HasHediff(def);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class SageModeAbilityLabelPatch
    {
        public static void Postfix(Pawn __instance, ref System.Collections.Generic.IEnumerable<Gizmo> __result)
        {
            if (!SageModeUtility.Active(__instance)) return;
            __result = __result.Select(gizmo =>
            {
                if (gizmo is Command_Ability command && command.Ability?.def?.defName == "NS_Rasenshuriken")
                {
                    command.defaultLabel = NinjutsuSystem.NinjaLocalization.T("NAR_47E93FCDBF87");
                    command.defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_162A0071F316");
                }
                return gizmo;
            });
        }
    }
}
