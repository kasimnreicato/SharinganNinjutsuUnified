using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class BasicGenjutsu
    {
        public const string Fear = "NS_GenjutsuFear";
        public const string Blur = "NS_GenjutsuBlur";
        public const string Release = "NS_GenjutsuRelease";
        private const string FearStatus = "NS_GenjutsuFrightened";
        private const string BlurStatus = "NS_GenjutsuBlurred";
        private const string RetreatJob = "NS_GenjutsuRetreat";

        public static bool IsTechnique(string id) => id == Fear || id == Blur || id == Release;
        public static bool IsScroll(ThingDef def) =>
            def?.defName == "NS_ScrollGenjutsuFear" || def?.defName == "NS_ScrollGenjutsuBlur" ||
            def?.defName == "NS_ScrollGenjutsuRelease";

        private static bool IsBasicEffect(Hediff h) => h.def.defName == FearStatus || h.def.defName == BlurStatus;

        public static bool CanTarget(Pawn caster, string id, Pawn target)
        {
            if (caster?.Spawned != true || target?.Spawned != true || target.Dead ||
                target.Map != caster.Map || !target.RaceProps.Humanlike || target.RaceProps.IsMechanoid ||
                (caster.Position != target.Position && !GenSight.LineOfSight(caster.Position, target.Position, caster.Map))) return false;
            if (id == Release)
                return (target == caster || target.Faction != null && target.Faction == caster.Faction) &&
                    target.health.hediffSet.hediffs.Any(IsBasicEffect);

            return !target.Downed && !target.InMentalState && target.HostileTo(caster) &&
                !ShadowCloneNinjutsuSafety.Protects(caster, target) && !TailedBeasts.IsUnique(target) &&
                target.GetStatValue(StatDefOf.PsychicSensitivity) > 0f &&
                !target.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_RinneganHediff" &&
                    (h.Part == null || !target.health.hediffSet.PartIsMissing(h.Part)));
        }

        public static void Cast(Pawn caster, string id, Pawn target)
        {
            if (!CanTarget(caster, id, target)) return;
            if (id == Release)
            {
                foreach (var effect in target.health.hediffSet.hediffs.Where(IsBasicEffect).ToList())
                    target.health.RemoveHediff(effect);
            }
            else
            {
                float strength = NinjaAttributes.GenjutsuStrength(caster, target);
                int duration = Mathf.Max(1, Mathf.RoundToInt((id == Fear ? 300 : 480) * strength));
                if (id == Fear && !StartRetreat(caster, target, duration))
                {
                    Messages.Message("NS_GenjutsuNoRetreat".Translate(), target, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                var def = DefDatabase<HediffDef>.GetNamed(id == Fear ? FearStatus : BlurStatus);
                var effect = target.health.hediffSet.GetFirstHediffOfDef(def) ?? target.health.AddHediff(def);
                if (id == Blur) effect.Severity = strength;
                effect.TryGetComp<HediffComp_Disappears>().ticksToDisappear = duration;
            }
            FleckMaker.ThrowMetaIcon(target.Position, target.Map, FleckDefOf.PsycastAreaEffect);
        }

        private static bool StartRetreat(Pawn caster, Pawn target, int duration)
        {
            // Only search when the spell hits. Prefer a reachable cell away from the caster.
            var origin = target.Position;
            int initialDistance = origin.DistanceToSquared(caster.Position);
            foreach (var cell in GenRadial.RadialCellsAround(origin, 8f, false)
                .Where(c => c.InBounds(target.Map) && c.Standable(target.Map) &&
                    c.DistanceToSquared(caster.Position) > initialDistance &&
                    c.GetFirstPawn(target.Map) == null)
                .OrderByDescending(c => c.DistanceToSquared(caster.Position)).Take(32))
            {
                if (!target.CanReach(cell, PathEndMode.OnCell, Danger.Some)) continue;
                var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(RetreatJob), cell);
                job.expiryInterval = duration;
                target.jobs.StartJob(job, JobCondition.InterruptForced);
                return target.CurJob == job;
            }
            return false;
        }

        public static void StopRetreat(Pawn pawn)
        {
            if (pawn.CurJob?.def.defName == RetreatJob)
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
        }
    }

    public sealed class HediffCompProperties_GenjutsuRetreat : HediffCompProperties
    {
        public HediffCompProperties_GenjutsuRetreat() => compClass = typeof(HediffComp_GenjutsuRetreat);
    }

    public sealed class HediffComp_GenjutsuRetreat : HediffComp
    {
        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            BasicGenjutsu.StopRetreat(parent.pawn);
        }
    }
}
