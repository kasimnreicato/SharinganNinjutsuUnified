using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public static class ShadowCloneTargetCoordinator
    {
        public static bool Ranged(Pawn enemy) => enemy?.equipment?.Primary?.def?.IsRangedWeapon == true;
        public static List<Pawn> Preferred(Pawn clone, IEnumerable<Pawn> candidates)
        {
            List<Pawn> enemies = CloneTacticsPolicy.Preferred(clone,candidates).Distinct().ToList();
            if(CloneTacticsPolicy.Mode(clone)==CloneBattleTactic.Guard||CloneTacticsPolicy.Mode(clone)==CloneBattleTactic.Focus&&enemies.Contains(CloneTacticsPolicy.Plan(clone).focus))return enemies;
            if (clone?.Map == null || enemies.Count == 0) return enemies;
            Pawn source = CloneTacticsPolicy.Source(clone);
            if(source==null)return enemies;
            var combat = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map));
            List<Pawn> squad = clone.Map.mapPawns.AllPawnsSpawned.Where(p =>
                CloneTacticsPolicy.Source(p) == source && CloneTeamPolicy.AutomaticReady(p)).ToList();
            var claimed = new HashSet<Pawn>();
            foreach (Pawn member in squad)
            {
                if (member == clone) continue;
                ShadowCloneCombatState state = combat.StateFor(member);
                Pawn target = member.CurJob?.targetA.Pawn;
                if (!ShadowCloneCombatUtility.IsCombatJob(member.CurJob)) target = null;
                if (!ShadowCloneCombatUtility.ValidEnemy(member, target) && Find.TickManager.TicksGame - state.targetAssignedTick < 1200)
                    target = state.assignedTarget;
                if (ShadowCloneCombatUtility.ValidEnemy(member, target)) claimed.Add(target);
            }
            // No duplicate target until every available enemy has an assigned clone.
            List<Pawn> free = enemies.Where(p => !claimed.Contains(p)).ToList();
            List<Pawn> pool = free.Count > 0 ? free : enemies;
            bool outnumbered = squad.Count < clone.Map.mapPawns.AllPawnsSpawned.Count(p => ShadowCloneCombatUtility.ValidEnemy(clone, p));
            Pawn previous = combat.StateFor(clone).assignedTarget;
            return pool.OrderByDescending(p =>
                    AutomaticCombatStrategy.ThreatScore(clone, p) +
                    (outnumbered && Ranged(p) ? 14f : 0f) +
                    (p == previous ? 10f : 0f))
                .ThenBy(p => clone.Position.DistanceToSquared(p.Position))
                .ThenBy(p => p.thingIDNumber).ToList();
        }
        public static void Assign(Pawn clone, Pawn target)
        {
            if (clone?.Map == null || !ShadowCloneCombatUtility.ValidEnemy(clone, target)) return;
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone);
            state.assignedTarget = target; state.targetAssignedTick = Find.TickManager.TicksGame;
        }
    }
}
