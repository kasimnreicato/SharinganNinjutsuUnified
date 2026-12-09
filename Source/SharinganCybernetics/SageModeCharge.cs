using System;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // ────────────────────────────────────────────────────────────────
    // 仙人模式·持续蓄力改造
    // 原行为：5 秒固定咏唱后直接以固定能量进入仙人模式。
    // 新行为：点击开始凝聚自然能量（需保持静止，移动/倒地会中断），
    //         蓄力越久自然能量越多；再次点击结束凝聚并按积累量进入
    //         仙人模式；能量集满自动进入；仙人模式激活中再次点击关闭。
    // ────────────────────────────────────────────────────────────────

    /// <summary>仙人模式蓄力能力的参数定义。</summary>
    public class CompProperties_SageModeCharge : CompProperties_AbilityEffect
    {
        public HediffDef activeHediff;    // NS_SageModeActive
        public HediffDef chargingHediff;  // SC_SageCharging
        public float chargePerSecond = 2f;
        public float minEnergyToActivate = 10f;

        public CompProperties_SageModeCharge()
        {
            compClass = typeof(CompAbilityEffect_SageModeCharge);
        }
    }

    /// <summary>仙人模式蓄力能力的执行逻辑（三态切换）。</summary>
    public class CompAbilityEffect_SageModeCharge : CompAbilityEffect
    {
        public new CompProperties_SageModeCharge Props => (CompProperties_SageModeCharge)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            if (pawn == null || pawn.Dead) return;

            // ① 正在蓄力 → 结束蓄力，按积累的自然能量进入仙人模式
            Hediff charging = pawn.health.hediffSet.GetFirstHediffOfDef(Props.chargingHediff);
            if (charging != null)
            {
                pawn.health.RemoveHediff(charging);
                HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
                if (chakra != null && chakra.naturalEnergy >= Props.minEnergyToActivate)
                {
                    pawn.health.AddHediff(Props.activeHediff);
                    NinjutsuPractice.Record(pawn,"NS_SageMode");
                    Messages.Message(
                        pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_09D475DF852F") + chakra.naturalEnergy.ToString("F0")
                            + NinjutsuSystem.NinjaLocalization.T("NAR_D3EB8CFFC3FC"),
                        pawn, MessageTypeDefOf.PositiveEvent);
                }
                else
                {
                    Messages.Message(
                        NinjutsuSystem.NinjaLocalization.T("NAR_0A0819BA55F4") + Props.minEnergyToActivate.ToString("F0")
                            + NinjutsuSystem.NinjaLocalization.T("NAR_C01BF699A5D3"),
                        pawn, MessageTypeDefOf.RejectInput);
                }
                return;
            }

            // ② 仙人模式已激活 → 主动关闭
            Hediff active = pawn.health.hediffSet.GetFirstHediffOfDef(Props.activeHediff);
            if (active != null)
            {
                pawn.health.RemoveHediff(active);
                Messages.Message(pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_F59559B6CB58"), pawn, MessageTypeDefOf.NeutralEvent);
                return;
            }

            // ③ 开始蓄力
            pawn.health.AddHediff(Props.chargingHediff);
            Messages.Message(
                pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_4CE439B2D26A"),
                pawn, MessageTypeDefOf.NeutralEvent);
        }
    }

    /// <summary>蓄力 hediff 的参数。</summary>
    public class HediffCompProperties_SageCharging : HediffCompProperties
    {
        public float chargePerSecond = 2f;
        public float minEnergyToActivate = 10f;
        public HediffDef activeHediff;

        public HediffCompProperties_SageCharging()
        {
            compClass = typeof(HediffComp_SageCharging);
        }
    }

    /// <summary>蓄力 hediff 的每 tick 累积逻辑。</summary>
    public class HediffComp_SageCharging : HediffComp
    {


        public HediffCompProperties_SageCharging Props => (HediffCompProperties_SageCharging)props;

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.Map == null) return;

            // 倒地 → 中断蓄力（已积累的能量保留）
            if (pawn.Downed)
            {
                CancelCharge(pawn, pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_66411D22FABC"));
                return;
            }
            // 移动 → 中断蓄力
            if (pawn.pather != null && pawn.pather.Moving)
            {
                CancelCharge(pawn, NinjutsuSystem.NinjaLocalization.T("NAR_2DA00DEAD438") + pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_FA47BA021944"));
                return;
            }

            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            if (chakra == null)
            {
                CancelCharge(pawn, null);
                return;
            }

            // 每 tick 累积自然能量（CompPostTick 每 tick 调用一次，60 tick = 1 秒）
            float max = chakra.NaturalEnergyMaximum;
            chakra.naturalEnergy = Math.Min(max, chakra.naturalEnergy + Props.chargePerSecond * NinjutsuGrowth.SageIntake(pawn) / 60f);

            NinjaMapComponents225.Get<MapComponent_SageGatherVisual>(pawn.Map)
                ?.Touch(pawn, max > 0f ? chakra.naturalEnergy / max : 0f);

            // 能量集满 → 自动结束蓄力并进入仙人模式
            if (chakra.naturalEnergy >= max - 0.001f)
            {
                pawn.health.RemoveHediff(parent);
                pawn.health.AddHediff(Props.activeHediff);
                    NinjutsuPractice.Record(pawn,"NS_SageMode");
                Messages.Message(
                    pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_8821707B7121") + max.ToString("F0") + NinjutsuSystem.NinjaLocalization.T("NAR_9CCBD2E6B4FB"),
                    pawn, MessageTypeDefOf.PositiveEvent);
            }
        }

        private void CancelCharge(Pawn pawn, string reason)
        {
            pawn.health.RemoveHediff(parent);
            if (reason != null)
                Messages.Message(reason, pawn, MessageTypeDefOf.NeutralEvent);
        }

        public override string CompTipStringExtra
        {
            get
            {
                HediffComp_Chakra chakra = ChakraUtility.Comp(Pawn);
                if (chakra == null) return null;
                return NinjutsuSystem.NinjaLocalization.T("NAR_DC8385D2C9D9") + chakra.naturalEnergy.ToString("F0") + " / "
                    + chakra.NaturalEnergyMaximum.ToString("F0") + NinjutsuSystem.NinjaLocalization.T("NAR_708777CBC98B") + (Props.chargePerSecond * NinjutsuGrowth.SageIntake(Pawn)).ToString("F1") + NinjutsuSystem.NinjaLocalization.T("NAR_5C6EEC6944F9");
            }
        }
    }
}
