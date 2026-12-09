using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class NinjaTrainingWork185
    {
        public const string WorkName = "NS_NinjaTraining";
        public static WorkTypeDef Type => DefDatabase<WorkTypeDef>.GetNamedSilentFail(WorkName);
        public static bool Enabled(Pawn pawn) => pawn?.workSettings?.EverWork == true && Type != null
            && !pawn.WorkTypeIsDisabled(Type) && pawn.workSettings.WorkIsActive(Type);
        public static bool Scheduled(Pawn pawn)
        {
            var assignment = pawn?.timetable?.CurrentAssignment;
            return assignment == null || assignment == TimeAssignmentDefOf.Work || assignment == TimeAssignmentDefOf.Anything;
        }
        public static bool Healthy(Pawn pawn) => pawn?.Spawned == true && pawn.IsColonistPlayerControlled
            && !pawn.Dead && !pawn.Downed && !pawn.Drafted && !pawn.InMentalState
            && pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving) && !pawn.IsBurning()
            && (pawn.needs?.food?.CurLevelPercentage ?? 1f) >= .25f && (pawn.needs?.rest?.CurLevelPercentage ?? 1f) >= .25f;
        public static bool CanWork(Pawn pawn) => Enabled(pawn) && Scheduled(pawn) && Healthy(pawn);
        public static bool ShouldStop(Pawn pawn, Job job)
        {
            if (job?.playerForced == true) return false;
            if (DailyTrainingRequirement.TryStopFacilityJob(pawn, job, out bool stop)) return stop;
            return NinjaTrainingRecreation.IsRecreation(job)
                ? !NinjaTrainingRecreation.Scheduled(pawn) || !Healthy(pawn)
                : !CanWork(pawn);
        }

        internal static Job TrainingJob(Thing spot, int category, WorkGiverDef giver, bool body = false, bool timed = true)
        {
            var id = body ? NinjaTrainingRecreation.TaijutsuJob : NinjaTrainingRecreation.ChakraJob;
            var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(id), spot);
            job.count = category;
            job.workGiverDef = giver;
            if (timed)
            {
                job.expiryInterval = 600;
                job.checkOverrideOnExpire = true;
            }
            return job;
        }
        public static bool AutoMentorCandidate(Pawn pawn) => CanWork(pawn) && !CloneTacticsPolicy.IsClone(pawn) && pawn.CurJob?.playerForced != true
            && pawn.CurJob?.workGiverDef?.workType == Type
            && (pawn.CurJob.def.defName == "NS_ChakraTraining" || pawn.CurJob.def.defName == "NS_TaijutsuTraining");
        public static void Initialize(Pawn pawn)
        {
            if (pawn?.Spawned != true || pawn.IsColonistPlayerControlled != true || pawn.workSettings?.EverWork != true || Type == null || pawn.WorkTypeIsDisabled(Type)) return;
            var body = TaijutsuUtility.Ensure(pawn);
            if (body == null || body.trainingWorkInitialized185) return;
            // Add only this new work type. Never rebuild the pawn's existing work settings.
            body.trainingWorkInitialized185 = true;
            pawn.workSettings.SetPriority(Type, 4);
        }
        public static bool Spot(Pawn pawn, Thing spot, string defName, PathEndMode endMode) => spot?.Spawned == true
            && spot.def.defName == defName && spot.Map == pawn.Map && !spot.IsForbidden(pawn)
            && spot.Position.InAllowedArea(pawn) && !spot.Position.Fogged(pawn.Map)
            && pawn.CanReserveAndReach(spot, endMode, Danger.None);
    }

    public class WorkGiver_ChakraTraining : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(DefDatabase<ThingDef>.GetNamed("NS_ChakraTrainingSpot"));
        public override PathEndMode PathEndMode => PathEndMode.OnCell;
        public override Danger MaxPathDanger(Pawn pawn) => Danger.None;
        public override bool ShouldSkip(Pawn pawn, bool forced = false) => !NinjaTrainingWork185.CanWork(pawn) || !ChakraMeridian.CanTrain(pawn, ChakraUtility.Comp(pawn));
        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false) => !ShouldSkip(pawn, forced)
            && NinjaTrainingWork185.Spot(pawn, t, "NS_ChakraTrainingSpot", PathEndMode);
        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!HasJobOnThing(pawn, t, forced)) return null;
            return NinjaTrainingWork185.TrainingJob(t, DailyTraining.NextChakra(pawn), def, timed: !forced);
        }
    }
    public class WorkGiver_TaijutsuTraining : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForDef(DefDatabase<ThingDef>.GetNamed("NS_TaijutsuTrainingSpot"));
        public override PathEndMode PathEndMode => PathEndMode.Touch;
        public override Danger MaxPathDanger(Pawn pawn) => Danger.None;
        public override bool ShouldSkip(Pawn pawn, bool forced = false) => !NinjaTrainingWork185.CanWork(pawn) || !TaijutsuUtility.CanTrain(pawn);
        public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false) => !ShouldSkip(pawn, forced)
            && NinjaTrainingWork185.Spot(pawn, t, "NS_TaijutsuTrainingSpot", PathEndMode);
        public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
        {
            if (!HasJobOnThing(pawn, t, forced)) return null;
            return NinjaTrainingWork185.TrainingJob(t, TaijutsuUtility.Get(pawn).NextBodyTraining(), def, body: true, timed: !forced);
        }
    }

    // New/returning colonists are initialized once; the per-pawn marker is saved
    // with the existing training ledger and preserves later player choices, including 0.
    public sealed class GameComponent_NinjaTrainingWork185 : GameComponent
    {
        public GameComponent_NinjaTrainingWork185(Game game) { }
        public override void FinalizeInit() { base.FinalizeInit(); InitializeAll(); }
        public override void LoadedGame() { base.LoadedGame(); InitializeAll(); }
        private void InitializeAll(bool reviewDailyPlans = false)
        {
            if (Find.Maps == null) return;
            foreach (var pawn in Find.Maps.SelectMany(m => m.mapPawns.FreeColonistsSpawned).ToList())
            {
                NinjaTrainingWork185.Initialize(pawn);
                if (reviewDailyPlans) DailyTrainingRequirement.Recheck(pawn);
            }
        }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 250 == 0) InitializeAll(reviewDailyPlans: true);
        }
    }
    [HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.SetPriority))]
    static class RememberTrainingWork185
    {
        [ThreadStatic] internal static int initializationDepth;
        static void Postfix(Pawn ___pawn, WorkTypeDef w)
        {
            if (initializationDepth == 0 && w?.defName == NinjaTrainingWork185.WorkName && ___pawn?.IsColonistPlayerControlled == true)
            {
                var body = TaijutsuUtility.Get(___pawn);
                if (body != null) body.trainingWorkInitialized185 = true;
            }
        }
    }
    [HarmonyPatch(typeof(Pawn_WorkSettings), nameof(Pawn_WorkSettings.EnableAndInitialize))]
    static class TrainingWorkInitialization185
    {
        static void Prefix() { RememberTrainingWork185.initializationDepth++; }
        static Exception Finalizer(Exception __exception)
        { RememberTrainingWork185.initializationDepth--; return __exception; }
    }
}
