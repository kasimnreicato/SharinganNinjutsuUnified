using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    /// <summary>A short ordinary movement job spreads new player clones before their combat AI takes over.</summary>
    public static class ShadowCloneFormation
    {
        public const string FormationJobTag = "NS_ShadowCloneFormation";

        public static bool IsFormationJob(Job job) => job?.dutyTag == FormationJobTag;

        public static IntVec3 Destination(Pawn clone)
        {
            Job job = clone?.CurJob;
            return IsFormationJob(job) ? job.targetA.Cell : ShadowCloneMovement.PlannedDestination(clone);
        }

        private static bool EmptySafeCell(IntVec3 cell, Map map) => cell.InBounds(map) &&
            cell.Standable(map) && cell.GetFirstPawn(map) == null && !OnFire(cell, map);

        private static bool OnFire(IntVec3 cell, Map map) =>
            cell.GetThingList(map).Any(t => t is Fire || t is Pawn p && p.IsBurning());

        private static bool ClearSafeLine(IntVec3 start, IntVec3 destination, Map map)
        {
            // Favor short clear routes so the initial move never cuts through a
            // wall or a patch of fire, even when the room is crowded.
            return GenSight.PointsOnLineOfSight(start, destination).All(c =>
                c.InBounds(map) && c.Walkable(map) && (c == start || !OnFire(c, map)));
        }

        public static bool TryFindSpawnCell(Pawn source, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (source?.Spawned != true) return false;
            Map map = source.Map;
            List<IntVec3> planned = map.mapPawns.AllPawnsSpawned.Select(Destination).Where(c => c.IsValid).ToList();
            foreach (IntVec3 candidate in GenRadial.RadialCellsAround(source.Position, 8f, false)
                .OrderBy(c => c.DistanceToSquared(source.Position)))
            {
                if (!EmptySafeCell(candidate, map) || planned.Contains(candidate) || !ClearSafeLine(source.Position, candidate, map) ||
                    !source.CanReach(candidate, PathEndMode.OnCell, Danger.None)) continue;
                cell = candidate;
                return true;
            }
            return false;
        }

        public static bool TryFindDestination(Pawn clone, out IntVec3 destination)
        {
            destination = IntVec3.Invalid;
            Pawn source = ShadowCloneCombatUtility.Source(clone);
            if (clone?.Spawned != true || source?.Spawned != true || source.Map != clone.Map) return false;
            Map map = clone.Map;
            Ability flicker = clone.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_BodyFlicker"));
            if (flicker != null && ShadowCloneCombatUtility.AttackReady(flicker))
                (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game)).Set(clone, "NS_BodyFlicker", 5);
            float scatterRange = Mathf.Clamp(CloneTacticsPolicy.Plan(clone).spacing*2f,20f,48f);
            Pawn enemy = ShadowCloneTargetCoordinator.Preferred(clone, map.mapPawns.AllPawnsSpawned).FirstOrDefault();
            List<IntVec3> occupied = new List<IntVec3>();
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn == clone) continue;
                occupied.Add(pawn.Position);
                IntVec3 planned = Destination(pawn);
                if (planned.IsValid) occupied.Add(planned);
            }

            List<IntVec3> available = GenRadial.RadialCellsAround(source.Position, scatterRange, false)
                .Where(c => c != clone.Position && (WaterCloneUtility.IsWater(clone) ? WaterCloneUtility.WaterCell(map,c) && c.GetFirstPawn(map)==null && !OnFire(c,map) : EmptySafeCell(c, map)) && !occupied.Contains(c) &&
                    (enemy == null || c.DistanceTo(enemy.Position) >= 7f) &&
                    (WaterCloneUtility.IsWater(clone) || ClearSafeLine(clone.Position, c, map)) && clone.CanReach(c, PathEndMode.OnCell, Danger.None))
                .ToList();
            if (available.Count == 0) return false;

            // In a normal open area stay 2-8 cells from the original. In a small
            // room use whatever safe space exists instead of stacking pawns.
            float minimum = scatterRange >= 12f ? 8f : 2f;
            List<IntVec3> preferred = available.Where(c => c.DistanceToSquared(clone.Position) >= minimum * minimum).ToList();
            if (preferred.Count == 0) preferred = available;
            Vector3 tacticalGoal=CloneTeamPolicy.Goal(clone,enemy);
            destination = preferred.OrderByDescending(c =>
                Mathf.Min(144f, occupied.Min(p => (float)c.DistanceToSquared(p))) * 2f - Vector3.Distance(c.ToVector3(),tacticalGoal)*12f -
                c.DistanceToSquared(source.Position) * .01f -
                (enemy == null ? 0f : Mathf.Abs(c.DistanceTo(enemy.Position) - 14f) * 2f) + Rand.Value * .5f).First();
            return true;
        }

        public static bool ScatterAfterSpawn(Pawn clone)
        {
            if (!ShadowCloneCombatUtility.Managed(clone) || !DraftedAutoCasting.Enabled(clone) || clone.Dead || clone.Downed || clone.jobs == null ||
                clone.CurJob?.playerForced == true || clone.jobs.jobQueue.Count > 0 ||
                !TryFindDestination(clone, out IntVec3 destination)) return false;
            if (ShadowCloneMovement.TryScatterTo(clone, destination)) return true;
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone);
            state.initialSpreadDone = true;
            Job move = JobMaker.MakeJob(JobDefOf.Goto, destination);
            move.dutyTag = FormationJobTag;
            move.playerForced = false;
            move.expiryInterval = 600;
            move.checkOverrideOnExpire = true;
            clone.jobs.StartJob(move, JobCondition.InterruptForced);
            return IsFormationJob(clone.CurJob);
        }
    }
}
