using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SharinganCybernetics
{
    /// <summary>
    /// 人间道·灵魂抽取（轮回眼六道能力之一）。
    /// 需要近身接触目标（射程 2.9），提供两种模式：
    /// 1. 抽取记忆：掠夺目标最擅长技能的经验值，转移到施术者同一技能。
    /// 2. 抽取灵魂：直接抹除目标的生命力使其当场死亡。
    /// 机械体没有灵魂，因此无法作为目标。
    /// </summary>
    public class CompProperties_NingendoSoulExtract : CompProperties_AbilityEffect
    {
        public CompProperties_NingendoSoulExtract() => compClass = typeof(CompAbilityEffect_NingendoSoulExtract);
    }

    public class CompAbilityEffect_NingendoSoulExtract : CompAbilityEffect
    {
        private const float MemoryFocusCost = 0.05f;
        private const float SoulFocusCost = 0.10f;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn victim = target.Pawn;
            if (victim == null || victim == parent.pawn)
            {
                if (throwMessages) Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_534F500572C3"), parent.pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (victim.Dead)
            {
                if (throwMessages) Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_E02D960074D7"), parent.pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (victim.RaceProps.IsMechanoid || victim.def.race?.IsMechanoid == true)
            {
                if (throwMessages) Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_C8C50FEBD1F7"), parent.pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return true;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            Pawn victim = target.Pawn;
            if (victim == null) return;

            List<FloatMenuOption> options = new List<FloatMenuOption>
            {
                new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_CAC340F37566", OcularPowerUtility.CostFor(caster, MemoryFocusCost) * 100f, MemoryFocusCost * 100f),
                    () => ExtractMemory(caster, victim)),
                new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_FB7F1CBAAFCB", OcularPowerUtility.CostFor(caster, SoulFocusCost) * 100f, SoulFocusCost * 100f),
                    () => ExtractSoul(caster, victim))
            };
            Find.WindowStack.Add(new FloatMenu(options));
            base.Apply(target, dest);
        }

        private static void ExtractMemory(Pawn caster, Pawn victim)
        {
            if (victim.Dead) return;
            if (!RinneganUtility.TryPay(caster, MemoryFocusCost)) return;

            SkillRecord best = victim.skills?.skills
                ?.Where(skill => !skill.TotallyDisabled)
                .OrderByDescending(skill => skill.Level)
                .ThenByDescending(skill => skill.xpSinceLastLevel)
                .FirstOrDefault();
            if (best == null || best.Level <= 0)
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_CA0A02E1B1A8", victim.LabelShort), caster,
                    MessageTypeDefOf.RejectInput, false);
                return;
            }

            float stolen = Mathf.Min(200f + best.Level * 150f, 4000f);
            victim.skills.Learn(best.def, -stolen, true);
            caster.skills?.Learn(best.def, stolen, true);

            DefDatabase<SoundDef>.GetNamedSilentFail("SC_SharinganActivate")
                ?.PlayOneShot(new TargetInfo(victim.Position, victim.Map));
            NinjutsuSystem.NinjutsuStageAudio.EndCharge(caster,false);NinjutsuSystem.NinjutsuStageAudio.Impact(caster,"SC_NingendoSoulExtract",victim.Position,victim.Map);
            FleckMaker.ThrowMetaIcon(victim.Position, victim.Map, FleckDefOf.PsycastAreaEffect);
            Messages.Message(
                NinjutsuSystem.NinjaLocalization.T("NAR_5B63EFC9EFB9", caster.LabelShort, victim.LabelShort, best.def.LabelCap, stolen),
                caster, MessageTypeDefOf.PositiveEvent, false);
        }

        private static void ExtractSoul(Pawn caster, Pawn victim)
        {
            if (victim.Dead) return;
            if (!RinneganUtility.TryPay(caster, SoulFocusCost)) return;

            DefDatabase<SoundDef>.GetNamedSilentFail("SC_SharinganActivate")
                ?.PlayOneShot(new TargetInfo(victim.Position, victim.Map));
            NinjutsuSystem.NinjutsuStageAudio.EndCharge(caster,false);NinjutsuSystem.NinjutsuStageAudio.Impact(caster,"SC_NingendoSoulExtract",victim.Position,victim.Map);
            FleckMaker.ThrowMetaIcon(victim.Position, victim.Map, FleckDefOf.PsycastAreaEffect);
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_6FDC6EC53084", caster.LabelShort, victim.LabelShort),
                caster, MessageTypeDefOf.ThreatBig, false);
            // 原版存在 PsychicShock 伤害定义（心灵冲击枪），用 DefDatabase 查询避免 DamageDefOf 字段名耦合。
            DamageDef soulDamage = DefDatabase<DamageDef>.GetNamedSilentFail("PsychicShock") ?? DamageDefOf.Stun;
            NinjutsuSystem.NinjutsuNonlethal.KnockOut(victim,caster);
        }
    }
}
