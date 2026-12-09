using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public class CompProperties_LightningChakraMode : CompProperties_AbilityEffect
    {
        public HediffDef activeHediff;
        public float activationCost = 10f;
        public CompProperties_LightningChakraMode() => compClass = typeof(CompAbilityEffect_LightningChakraMode);
    }

    public class CompAbilityEffect_LightningChakraMode : CompAbilityEffect
    {
        public new CompProperties_LightningChakraMode Props => (CompProperties_LightningChakraMode)props;

        public override bool GizmoDisabled(out string reason)
        {
            Pawn pawn = parent.pawn;
            if (pawn?.health?.hediffSet?.GetFirstHediffOfDef(Props.activeHediff) != null)
            {
                reason = null;
                return false;
            }
            float adjusted = NatureUtility.Cost(pawn,parent.def.defName,Props.activationCost);
            if (!ChakraUtility.CanPay(pawn, adjusted))
            {
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_21D424CAAD2E", adjusted*NinjutsuBalance.S.chakraCost);
                return true;
            }
            reason = null;
            return false;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn pawn = parent.pawn;
            if (pawn == null || Props.activeHediff == null) return;
            Hediff active = pawn.health.hediffSet.GetFirstHediffOfDef(Props.activeHediff);
            if (active != null)
            {
                pawn.health.RemoveHediff(active);
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                parent.StartCooldown(600);
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_A0BCD106AD31", pawn.LabelShort), pawn, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            if (!ChakraUtility.TrySpend(pawn, NatureUtility.Cost(pawn,parent.def.defName,Props.activationCost))) return;
            base.Apply(target, dest);
            pawn.health.AddHediff(Props.activeHediff);
            // The definition must declare cooldown support so native ticking
            // clears a manual close cooldown. Opening has no lockout: the
            // active mode can still be switched off without waiting.
            parent.ResetCooldown();
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            ChakraUtility.Comp(pawn)?.RecordUse(parent.def.defName);
            if (pawn.Spawned)
            {
                FleckMaker.ThrowLightningGlow(pawn.DrawPos, pawn.Map, 1.8f);
                FleckMaker.ThrowMicroSparks(pawn.DrawPos, pawn.Map);
            }
        }
    }

    public class HediffCompProperties_LightningChakraMode : HediffCompProperties
    {
        public float drainPerSecond = 1f;
        public HediffCompProperties_LightningChakraMode() => compClass = typeof(HediffComp_LightningChakraMode);
    }

    public class HediffComp_LightningChakraMode : HediffComp
    {
        public HediffCompProperties_LightningChakraMode Props => (HediffCompProperties_LightningChakraMode)props;
        private int ticks;
        private bool touchingWater;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref touchingWater,"lightningTouchingWater");
        }

        public override string CompTipStringExtra
        {
            get
            {
                HediffComp_Chakra chakra = ChakraUtility.Comp(parent.pawn);
                float mastery = MasteryUtility.Value(parent.pawn, "NS_LightningChakraMode");
                return NinjutsuSystem.NinjaLocalization.T("NAR_B2315F2987A8", chakra?.chakra ?? 0f, chakra?.Maximum ?? 0f, 1f + mastery * 0.5f, NatureUtility.Cost(parent.pawn,"NS_LightningChakraMode",Props.drainPerSecond * (1f - mastery * 0.4f))*NinjutsuBalance.S.chakraCost);
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn == null) return;
            ticks++;
            if(pawn.Spawned)
            {
                bool wet=FiveElementUtility.IsConductiveWater(pawn.Position,pawn.Map);
                if(wet&&!touchingWater)touchingWater=LightningArts.TryWaterContact(pawn,"NS_LightningChakraMode",
                    pawn.Position,null,16f,75,LightningBatteryCharging.Volley(pawn));
                else if(!wet)touchingWater=false;
            }
            if (ticks % 15 == 0 && pawn.Spawned)
            {
                FleckMaker.ThrowMicroSparks(pawn.DrawPos, pawn.Map);
                FleckDef spark = DefDatabase<FleckDef>.GetNamedSilentFail("ElectricalSpark");
                if (spark != null) FleckMaker.Static(pawn.DrawPos, pawn.Map, spark, 0.55f);
                if(Visuals215.VfxMod.ActiveAtStartup)
                {
                    Vector3 side=Vector3Utility.HorizontalVectorFromAngle(ticks*17f)*.62f;
                    LightningArts.DrawArc(pawn.DrawPos-side,pawn.DrawPos+side,pawn.Map,.72f);
                }
            }
            if (ticks % 60 != 0) return;
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            float mastery = MasteryUtility.Value(pawn, "NS_LightningChakraMode");
            float drain = NatureUtility.Cost(pawn,"NS_LightningChakraMode",Props.drainPerSecond * (1f - mastery * 0.4f))*NinjutsuBalance.S.chakraCost;
            if (chakra == null || ChakraUtility.AvailableChakra(pawn) + 0.001f < drain)
            {
                if (chakra != null) chakra.chakra = 0f;
                pawn.health.RemoveHediff(parent);
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_70091491A308", pawn.LabelShort), pawn, MessageTypeDefOf.NegativeEvent, false);
                return;
            }
            ChakraUtility.SpendChakra(pawn,drain);
        }
    }

    public static class LightningChakraModeUtility
    {
        public static HediffComp_LightningChakraMode ActiveComp(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null) return null;
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
            {
                HediffComp_LightningChakraMode comp = hediff.TryGetComp<HediffComp_LightningChakraMode>();
                if (comp != null) return comp;
            }
            return null;
        }

        public static void AbsorbFinalInjury(Hediff_Injury injury, DamageInfo? dinfo)
        {
            Pawn pawn = injury?.pawn;
            if (pawn == null || !dinfo.HasValue || ActiveComp(pawn) == null) return;
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            if (chakra == null || ChakraUtility.AvailableChakra(pawn) <= 0f || injury.Severity <= 0f) return;
            float efficiency = 1f + MasteryUtility.Value(pawn, "NS_LightningChakraMode") * 0.5f;
            float absorbed = Mathf.Min(injury.Severity, ChakraUtility.AvailableChakra(pawn) * efficiency);
            if (absorbed <= 0f) return;
            ChakraUtility.SpendChakra(pawn,absorbed / efficiency);
            injury.Severity = Mathf.Max(0f, injury.Severity - absorbed);
            if (pawn.Spawned)
            {
                FleckMaker.ThrowLightningGlow(pawn.DrawPos, pawn.Map, 1.15f);
                FleckMaker.ThrowMicroSparks(pawn.DrawPos, pawn.Map);
                MoteMaker.ThrowText(pawn.DrawPos, pawn.Map, NinjutsuSystem.NinjaLocalization.T("NAR_BB730D6E5754", absorbed), new Color(0.25f, 0.8f, 1f));
            }
            if (injury.Severity <= 0.001f && pawn.health.hediffSet.hediffs.Contains(injury))
                pawn.health.RemoveHediff(injury);
            if (chakra.chakra <= 0.001f)
            {
                Hediff active = pawn.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamedSilentFail("NS_LightningChakraModeActive"));
                if (active != null) pawn.health.RemoveHediff(active);
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            }
        }
    }

    [HarmonyPatch(typeof(Hediff_Injury), nameof(Hediff_Injury.PostAdd))]
    public static class LightningChakraModeInjuryPatch
    {
        public static void Postfix(Hediff_Injury __instance, DamageInfo? dinfo) =>
            LightningChakraModeUtility.AbsorbFinalInjury(__instance, dinfo);
    }
}
