using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    internal static class NinjaTrainingRecreation
    {
        internal const string ChakraJob = "NS_ChakraTraining";
        internal const string TaijutsuJob = "NS_TaijutsuTraining";

        internal static bool IsRecreation(Job job) => job != null && job.workGiverDef == null && !job.playerForced &&
            (job.def.defName == ChakraJob || job.def.defName == TaijutsuJob);

        internal static bool Scheduled(Pawn pawn)
        {
            var assignment = pawn.timetable?.CurrentAssignment;
            return assignment == null || assignment == TimeAssignmentDefOf.Anything || assignment == TimeAssignmentDefOf.Joy;
        }

        internal static bool GainJoy(Pawn pawn, Job job)
        {
            if (pawn.needs?.joy == null) return false;
            bool recreation = IsRecreation(job);
            // Work and ordered training can give recreation during work hours.
            job.ignoreJoyTimeAssignment = !recreation;
            return JoyUtility.JoyTickCheckEnd(pawn, 1, recreation ? JoyTickFullJoyAction.EndJob : JoyTickFullJoyAction.None,
                1f, job.targetA.Thing as Building);
        }

        internal static void RecoverPsyfocus(Pawn pawn)
        {
            var tracker = pawn.psychicEntropy;
            if (!ModsConfig.RoyaltyActive || tracker == null) return;
            tracker.Notify_Meditated();
            if (pawn.HasPsylink && tracker.PsychicSensitivity > 0f)
                tracker.GainPsyfocus_NewTemp(1, null);
        }

        internal static bool IsMeditatingAtSpot(Pawn pawn)
        {
            var job = pawn?.CurJob;
            return ModsConfig.RoyaltyActive && pawn?.Spawned == true && !pawn.Downed && !pawn.Drafted &&
                pawn.pather?.Moving != true && job?.def.defName == ChakraJob && job.targetA.Thing?.Spawned == true &&
                pawn.Position == job.targetA.Cell;
        }
    }

    public sealed class JoyGiver_NinjaTraining : JoyGiver_InteractBuilding
    {
        private bool Chakra => def.jobDef.defName == NinjaTrainingRecreation.ChakraJob;

        public override Job TryGiveJob(Pawn pawn)
        {
            if (!NinjaTrainingWork185.Healthy(pawn) || !NinjaTrainingRecreation.Scheduled(pawn) ||
                pawn.needs?.joy == null || pawn.needs.joy.CurLevel >= .9999f) return null;
            bool canTrain = Chakra ? ChakraMeridian.CanTrain(pawn, ChakraUtility.Comp(pawn)) : TaijutsuUtility.CanTrain(pawn);
            return canTrain ? base.TryGiveJob(pawn) : null;
        }

        protected override bool CanInteractWith(Pawn pawn, Thing thing, bool inBed) =>
            base.CanInteractWith(pawn, thing, inBed) &&
            NinjaTrainingWork185.Spot(pawn, thing, thing.def.defName, Chakra ? PathEndMode.OnCell : PathEndMode.Touch);

        protected override Job TryGivePlayJob(Pawn pawn, Thing thing)
        {
            var job = JobMaker.MakeJob(def.jobDef, thing);
            job.count = Chakra ? DailyTraining.NextChakra(pawn) : TaijutsuUtility.Get(pawn).NextBodyTraining();
            return job.count < 0 ? null : job;
        }
    }

    [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), "RecoveryRate", MethodType.Getter)]
    internal static class ChakraSpotEntropyRecovery
    {
        private static void Postfix(Pawn ___pawn, ref float __result)
        {
            if (NinjaTrainingRecreation.IsMeditatingAtSpot(___pawn)) __result *= 2f;
        }
    }
}
