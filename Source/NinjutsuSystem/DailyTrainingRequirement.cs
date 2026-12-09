using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class DailyTrainingRequirement
    {
        private const string ChakraSpot = "NS_ChakraTrainingSpot";
        private const string BodySpot = "NS_TaijutsuTrainingSpot";
        private static bool IsFacilityJob(Job job) => job != null &&
            (job.def.defName == NinjaTrainingRecreation.ChakraJob || job.def.defName == NinjaTrainingRecreation.TaijutsuJob);

        public static bool Enabled(Pawn pawn) => TaijutsuUtility.Get(pawn)?.requireDailyTraining == true;

        public static int SetForColonists(bool enabled)
        {
            if (Current.ProgramState != ProgramState.Playing) return 0;

            int changed = 0;
            var colonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoLodgers.ToArray();
            foreach (Pawn pawn in colonists)
            {
                var body = enabled ? DailyTraining.Body(pawn) : TaijutsuUtility.Get(pawn);
                if (body == null || body.requireDailyTraining == enabled) continue;
                body.requireDailyTraining = enabled;
                changed++;
            }
            return changed;
        }

        // At this insertion point the stock tree has already looked for emergencies.
        private static string PauseReason(Pawn pawn)
        {
            if (!pawn.Spawned) return "NTR_RequiredOffMap";
            if (pawn.Drafted) return "NTR_RequiredDrafted";
            if (pawn.Downed || pawn.Dead || pawn.InMentalState || pawn.IsBurning() ||
                !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving) || HealthAIUtility.ShouldSeekMedicalRest(pawn))
                return "NTR_RequiredMedical";
            if (pawn.needs?.food?.CurCategory >= HungerCategory.Hungry) return "NTR_RequiredHungry";
            if (pawn.timetable?.CurrentAssignment == TimeAssignmentDefOf.Sleep ||
                pawn.needs?.rest?.CurLevelPercentage < .25f) return "NTR_RequiredRest";
            if (!NinjaTrainingWork185.Healthy(pawn)) return "NTR_RequiredUnavailable";
            return null;
        }

        internal static bool TryStopFacilityJob(Pawn pawn, Job job, out bool stop)
        {
            bool required = job?.workGiverDef?.workType == NinjaTrainingWork185.Type && IsFacilityJob(job) && Enabled(pawn);
            stop = required && PauseReason(pawn) != null;
            return required;
        }

        // Let an opt-in plan resume even when the pawn has taken a long-running ordinary job.
        internal static void Recheck(Pawn pawn)
        {
            if (!Enabled(pawn) || PauseReason(pawn) != null || !HasRemaining(pawn)) return;
            var job = pawn.CurJob;
            if (job?.playerForced == true || job?.workGiverDef?.emergency == true || job?.def == JobDefOf.Rescue ||
                job?.def == JobDefOf.Ingest || job?.def == JobDefOf.LayDown ||
                MentorTraining175.IsSession(pawn)) return;
            pawn.jobs.CheckForJobOverride();
        }

        private static bool HasRemaining(Pawn pawn)
        {
            var body = TaijutsuUtility.Get(pawn);
            if (body == null) return false;
            body.PrepareTraining();
            return DailyTraining.Order.Any(category =>
                NinjaResearch156.Remaining(pawn, body.dailyAllocation, body.dailySpent, category) > .0000001);
        }

        private static Thing FindSpot(Pawn pawn, string id, PathEndMode endMode)
        {
            var def = DefDatabase<ThingDef>.GetNamed(id);
            Thing nearest = null;
            int nearestDistance = int.MaxValue;
            foreach (var spot in pawn.Map.listerThings.ThingsOfDef(def))
            {
                int distance = pawn.Position.DistanceToSquared(spot.Position);
                if (distance >= nearestDistance || !NinjaTrainingWork185.Spot(pawn, spot, id, endMode)) continue;
                nearest = spot;
                nearestDistance = distance;
            }
            return nearest;
        }

        private static Job RescueBeforeTraining(Pawn pawn)
        {
            var def = DefDatabase<WorkGiverDef>.GetNamedSilentFail("DoctorRescue");
            if (def?.Worker is not WorkGiver_Scanner rescue || pawn.Map.mapPawns.SpawnedDownedPawns.Count == 0 ||
                pawn.WorkTypeIsDisabled(def.workType) || pawn.workSettings?.WorkIsActive(def.workType) != true ||
                rescue.ShouldSkip(pawn)) return null;

            foreach (var target in rescue.PotentialWorkThingsGlobal(pawn))
            {
                if (target.IsForbidden(pawn) || !rescue.HasJobOnThing(pawn, target) ||
                    !pawn.CanReach(target, rescue.PathEndMode, rescue.MaxPathDanger(pawn))) continue;
                var job = rescue.JobOnThing(pawn, target);
                if (job == null) continue;
                job.workGiverDef = def;
                return job;
            }
            return null;
        }

        public static Job NextJob(Pawn pawn)
        {
            if (!Enabled(pawn) || PauseReason(pawn) != null || !HasRemaining(pawn)) return null;
            var rescue = RescueBeforeTraining(pawn);
            if (rescue != null) return rescue;

            int chakra = DailyTraining.NextChakra(pawn);
            if (chakra >= 0 && ChakraMeridian.CanTrain(pawn, ChakraUtility.Comp(pawn)))
            {
                var spot = FindSpot(pawn, ChakraSpot, PathEndMode.OnCell);
                if (spot != null) return NinjaTrainingWork185.TrainingJob(spot, chakra,
                    DefDatabase<WorkGiverDef>.GetNamed("NS_ChakraTrainingWork"));
            }

            if (TaijutsuUtility.CanTrain(pawn))
            {
                var spot = FindSpot(pawn, BodySpot, PathEndMode.Touch);
                if (spot != null) return NinjaTrainingWork185.TrainingJob(spot, TaijutsuUtility.Get(pawn).NextBodyTraining(),
                    DefDatabase<WorkGiverDef>.GetNamed("NS_TaijutsuTrainingWork"), body: true);
            }
            return null;
        }

        internal static string Status(Pawn pawn)
        {
            if (!Enabled(pawn)) return "NTR_RequiredOff";
            var body = TaijutsuUtility.Get(pawn);
            bool hasPoints = HasRemaining(pawn);
            if (!hasPoints) return body.dailyAllocation.Sum() == 0 ? "NTR_RequiredNoPlan" : "NTR_RequiredDone";
            var current = pawn.CurJob;
            if (current?.def == JobDefOf.Rescue) return "NTR_RequiredRescue";
            if (current?.workGiverDef?.emergency == true) return "NTR_RequiredEmergency";
            if (current?.playerForced == true && !IsFacilityJob(current)) return "NTR_RequiredPlayerOrder";
            var blocked = PauseReason(pawn);
            if (blocked != null) return blocked;
            if (IsFacilityJob(pawn.CurJob)) return "NTR_RequiredTraining";

            bool needsChakra = DailyTraining.NextChakra(pawn) >= 0;
            bool needsBody = body.NextBodyTraining() >= 0;
            bool hasChakra = ChakraUtility.Comp(pawn) != null;
            if (needsChakra && hasChakra && FindSpot(pawn, ChakraSpot, PathEndMode.OnCell) != null ||
                needsBody && body.stamina > 10f && FindSpot(pawn, BodySpot, PathEndMode.Touch) != null)
                return "NTR_RequiredWaiting";
            if (needsBody && body.stamina <= 10f) return "NTR_RequiredStamina";
            if (needsChakra && !hasChakra && !needsBody) return "NTR_RequiredNoChakra";
            return "NTR_RequiredNoSpot";
        }
    }

    public sealed class JobGiver_DailyTrainingRequirement : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn) => DailyTrainingRequirement.NextJob(pawn);
    }
}
