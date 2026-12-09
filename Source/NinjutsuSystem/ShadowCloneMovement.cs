using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class ShadowCloneMovement
    {
        public static Func<Pawn, IEnumerable<IntVec3>> RaijinMarks;
        private static Ability Ready(Pawn pawn, string id) => pawn.abilities?.AllAbilitiesForReading
            .FirstOrDefault(a => a.def.defName == id && CloneTacticsPolicy.Allows(pawn,a) && ShadowCloneCombatUtility.AttackReady(a));
        private static bool Safe(Pawn pawn, IntVec3 cell) => cell.InBounds(pawn.Map) && WaterCloneUtility.Standable(pawn,cell) &&
            cell.GetFirstPawn(pawn.Map) == null && !cell.GetThingList(pawn.Map).Any(t => t is Fire);
        private static bool CanCastAt(Ability ability, IntVec3 cell)
        {
            if (ability == null) return false;
            LocalTargetInfo target = new LocalTargetInfo(cell);
            return ability.verb.ValidateTarget(target, false) && ability.verb.CanHitTarget(target) &&
                ability.CanApplyOn(target) && (ability.EffectComps == null || ability.EffectComps.All(c => c.Valid(target, false))) &&
                ability.ConfirmationDialog(target, () => { }) == null;
        }
        public static IntVec3 PlannedDestination(Pawn clone)
        {
            if (clone?.Spawned != true || !CloneTacticsPolicy.IsClone(clone)) return IntVec3.Invalid;
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone);
            return state.reservedMoveUntil > Find.TickManager.TicksGame ? state.reservedMoveCell : IntVec3.Invalid;
        }
        private static void Reserve(Pawn clone, ShadowCloneCombatState state, IntVec3 cell)
        {
            state.reservedMoveCell = cell;
            state.reservedMoveUntil = Find.TickManager.TicksGame + 300;
        }
        private static bool QueueMove(Pawn clone, ShadowCloneCombatState state, Ability ability, IntVec3 cell, bool prepareMark)
        {
            if (!Safe(clone, cell) || !CanCastAt(ability, cell) ||
                !ShadowCloneCombatUtility.QueueAutomaticAbility(clone, ability, new LocalTargetInfo(cell))) return false;
            state.pendingAutomaticAbility = ability.def.defName;
            state.nextMoveTick = Find.TickManager.TicksGame + (prepareMark ? 30 : Mathf.Min(150,TeleportMovementRules.Interval(AutomaticCombatStrategy.Priority(clone,ability.def.defName))));
            state.repositionDue = prepareMark;
            state.pendingTeleportCell = prepareMark ? cell : IntVec3.Invalid;
            Reserve(clone, state, cell);
            state.lastTacticalMoveTick = Find.TickManager.TicksGame;
            if (!prepareMark) state.castsSinceMove = 0;
            return true;
        }
        public static bool TryScatterTo(Pawn clone, IntVec3 destination)
        {
            if (!CloneTeamPolicy.AutomaticReady(clone)) return false;
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone);
            state.initialSpreadDone = true;
            return TryTeleport(clone, state, destination);
        }
        private sealed class MovementCandidate
        {
            public Ability ability;public IntVec3 cell;public int priority,kind;public float error;
        }
        public static bool TryTacticalTeleport(Pawn pawn,IntVec3 destination) => TryPreferredTeleport(pawn,destination,true);
        private static bool TryTeleport(Pawn pawn,ShadowCloneCombatState state,IntVec3 cell) => TryPreferredTeleport(pawn,cell,true);

        public static bool TryPreferredTeleport(Pawn pawn,IntVec3 destination,bool tactical=false)
        {
            if(!AutomaticCombatStrategy.AutomaticReady(pawn)||!destination.InBounds(pawn.Map)||pawn.CurJob?.playerForced==true||
                pawn.stances.FullBodyBusy||pawn.stances.stunner.Stunned||FiveElementUtility.Restrained(pawn)||pawn.InMentalState||
                pawn.CurJob?.ability!=null||pawn.jobs.jobQueue.Count>0||NinjutsuCastFeedback.TryGet(pawn,out _,out _))return false;
            var state=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(pawn.Map)).StateFor(pawn);
            int now=Find.TickManager.TicksGame;if(now<state.nextMoveTick)return false;
            float currentError=pawn.Position.DistanceTo(destination);
            var candidates=new List<MovementCandidate>();
            Action<Ability,IntVec3,int,int> add=(art,cell,kind,overridePriority)=>
            {
                if(art==null||!Safe(pawn,cell)||!CanCastAt(art,cell))return;
                int priority=overridePriority>0?overridePriority:AutomaticCombatStrategy.Priority(pawn,art.def.defName);
                float error=cell.DistanceTo(destination);
                if(!TeleportMovementRules.Ready(priority,tactical,now,state.lastTacticalMoveTick)||
                    !TeleportMovementRules.Useful(currentError,error,cell.DistanceTo(pawn.Position)))return;
                float danger=CloneCombatMovement.DangerAt(pawn,cell);
                if(danger>=12f&&danger>=CloneCombatMovement.DangerAt(pawn,pawn.Position)-4f)return;
                candidates.Add(new MovementCandidate{ability=art,cell=cell,priority=priority,kind=kind,error=error});
            };
            Ability blink=Ready(pawn,"SC_FlyingRaijinBlink");
            var marks=RaijinMarks==null?new List<IntVec3>():RaijinMarks(pawn).Where(c=>c.InBounds(pawn.Map)).Distinct().ToList();
            if(blink!=null)
                foreach(IntVec3 mark in marks.OrderBy(c=>c.DistanceToSquared(destination)).Take(24))
                {
                    IntVec3 landing=GenRadial.RadialCellsAround(mark,1.9f,true).Where(c=>Safe(pawn,c))
                        .OrderBy(c=>c.DistanceToSquared(mark)).DefaultIfEmpty(IntVec3.Invalid).First();
                    if(landing.IsValid)add(blink,landing,0,0);
                }
            Ability flicker=Ready(pawn,"NS_BodyFlicker");
            if(flicker!=null)(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game)).Set(pawn,"NS_BodyFlicker",5);
            add(flicker,destination,1,0);
            // Either linked skill may request preparation; disabling either prevents automatic mark-and-blink.
            Ability record=blink==null?null:Ready(pawn,"SC_FlyingRaijinMark");
            bool hasNearby=marks.Any(c=>c.DistanceTo(destination)<=3f);
            int preparation=TeleportMovementRules.PreparationPriority(AutomaticCombatStrategy.Priority(pawn,"SC_FlyingRaijinBlink"),
                AutomaticCombatStrategy.Priority(pawn,"SC_FlyingRaijinMark"));
            if(!hasNearby&&blink!=null&&record!=null&&preparation>0)add(record,destination,2,preparation);
            MovementCandidate best=null;
            foreach(var candidate in candidates)
                if(best==null||TeleportMovementRules.Better(candidate.priority,candidate.error,candidate.kind,best.priority,best.error,best.kind))best=candidate;
            return best!=null&&QueueMove(pawn,state,best.ability,best.cell,best.kind==2);
        }

        public static bool TryMeleeApproach(Pawn pawn,Pawn enemy)
        {
            if(enemy==null||pawn.Position.DistanceTo(enemy.Position)<=6f)return false;
            IntVec3 goal=GenRadial.RadialCellsAround(enemy.Position,2.5f,false).Where(c=>Safe(pawn,c))
                .OrderBy(c=>c.DistanceToSquared(enemy.Position)).ThenBy(c=>c.DistanceToSquared(pawn.Position))
                .DefaultIfEmpty(IntVec3.Invalid).First();
            return goal.IsValid&&TryPreferredTeleport(pawn,goal,CloneCombatMovement.DangerAt(pawn,pawn.Position)>=12f||
                !GenSight.LineOfSight(pawn.Position,enemy.Position,pawn.Map));
        }

        public static bool TryFinishPending(Pawn pawn,ShadowCloneCombatState state)
        {
            if(!state.pendingTeleportCell.IsValid)return false;
            if(Find.TickManager.TicksGame<state.nextMoveTick)return true;
            IntVec3 cell=state.pendingTeleportCell;
            state.pendingTeleportCell=IntVec3.Invalid;state.repositionDue=false;
            Ability blink=Ready(pawn,"SC_FlyingRaijinBlink");
            var marks=blink==null||RaijinMarks==null?new List<IntVec3>():RaijinMarks(pawn).Where(c=>c.InBounds(pawn.Map)&&c.DistanceTo(cell)<=3f).ToList();
            foreach(IntVec3 mark in marks.OrderBy(c=>c.DistanceToSquared(cell)))
            {
                IntVec3 landing=GenRadial.RadialCellsAround(mark,1.9f,true).Where(c=>Safe(pawn,c))
                    .OrderBy(c=>c.DistanceToSquared(mark)).DefaultIfEmpty(IntVec3.Invalid).First();
                if(landing.IsValid&&TeleportMovementRules.Useful(pawn.Position.DistanceTo(cell),landing.DistanceTo(cell),landing.DistanceTo(pawn.Position))&&
                    QueueMove(pawn,state,blink,landing,false))return true;
            }
            return WalkTo(pawn,state,cell);
        }
        public static bool Crowded(Pawn clone) => clone.Map.mapPawns.AllPawnsSpawned.Any(p => p != clone &&
            p.Faction == clone.Faction && clone.Position.DistanceToSquared(p.Position) < 6.25f);
        private static bool WalkTo(Pawn clone, ShadowCloneCombatState state, IntVec3 cell)
        {
            if (!Safe(clone, cell) || !clone.CanReach(cell, PathEndMode.OnCell, Danger.None)) return false;
            Job move = JobMaker.MakeJob(JobDefOf.Goto, cell);
            move.dutyTag = ShadowCloneCombatUtility.AutomaticJobTag;
            move.playerForced = false; move.expiryInterval = 300; move.checkOverrideOnExpire = true;
            state.nextMoveTick = Find.TickManager.TicksGame + 150;
            state.repositionDue = false;
            Reserve(clone, state, cell);
            state.castsSinceMove = 0;
            clone.jobs.StartJob(move, JobCondition.InterruptForced);
            return ShadowCloneCombatUtility.IsAutomaticJob(clone.CurJob);
        }
        public static bool TryMove(Pawn clone, ShadowCloneCombatState state)
        {
            int now = Find.TickManager.TicksGame;
            if (now < state.nextMoveTick || clone.jobs == null || clone.CurJob?.playerForced == true ||
                clone.jobs.jobQueue.Count > 0 || !AutomaticCombatStrategy.AutomaticReady(clone)) return false;
            if(state.pendingTeleportCell.IsValid)return TryFinishPending(clone,state);
            if (!state.initialSpreadDone)
            {
                state.initialSpreadDone = true;
                if (ShadowCloneFormation.TryFindDestination(clone, out IntVec3 cell))
                    return TryTeleport(clone, state, cell) || WalkTo(clone, state, cell);
            }
            Pawn enemy = ShadowCloneTargetCoordinator.Preferred(clone, clone.Map.mapPawns.AllPawnsSpawned)
                .FirstOrDefault(p => clone.Position.DistanceToSquared(p.Position) <= 10000);
            if (enemy == null) return false;
            ShadowCloneTargetCoordinator.Assign(clone, enemy);
            bool crowded = Crowded(clone), obstructed = !GenSight.LineOfSight(clone.Position, enemy.Position, clone.Map);
            bool tactical = (crowded || obstructed) && ShadowCloneMovementPolicy.TacticalCooldownReady(now, state.lastTacticalMoveTick);
            Ability flicker = tactical ? Ready(clone, "NS_BodyFlicker") : null;
            Ability blink = tactical ? Ready(clone, "SC_FlyingRaijinBlink") : null;
            Ability mark = blink == null ? null : Ready(clone, "SC_FlyingRaijinMark");
            var marks = blink == null || RaijinMarks == null ? new List<IntVec3>() : RaijinMarks(clone).ToList();
            float chakra = ChakraUtility.Comp(clone)?.chakra ?? 0f;
            var arts = clone.abilities?.AllAbilitiesForReading.Where(a => ShadowCloneCombatUtility.IsAttackAbility(a.def.defName) &&
                ShadowCloneTactics.ActualCost(clone, a) <= chakra && ChakraAffinityUtility.Allowed(clone, a.def.defName, out _) &&
                ShadowCloneCombatUtility.AttackRange(a) > 3f).ToList();
            float preferred = arts?.Count > 0 ? Mathf.Clamp(ShadowCloneCombatUtility.AttackRange(
                arts.OrderBy(a => ShadowCloneTactics.ActualCost(clone, a)).First()) * .65f, 7f, 24f) : 3f;
            var friends = clone.Map.mapPawns.AllPawnsSpawned.Where(p => p != clone && p.Faction == clone.Faction).ToList();
            var occupied = friends.Select(p => p.Position).ToList();
            var reserved = friends.Select(PlannedDestination).Where(c => c.IsValid).ToList();
            occupied.AddRange(reserved);
            if (state.spreadSlot < 0)
            {
                Pawn source = ShadowCloneCombatUtility.Source(clone);
                state.spreadSlot = clone.Map.mapPawns.AllPawnsSpawned.Count(p => p.thingIDNumber < clone.thingIDNumber &&
                    ShadowCloneCombatUtility.Source(p) == source);
            }
            Vector3 heading = ShadowCloneMovementPolicy.Heading(state.spreadSlot);
            Vector3 goal = CloneTeamPolicy.Goal(clone,enemy);
            Func<IntVec3, float> score = cell =>
            {
                float distance = cell.DistanceTo(enemy.Position);
                float separation = occupied.Count == 0 ? 6f : Mathf.Min(CloneTacticsPolicy.Plan(clone).spacing, occupied.Min(c => cell.DistanceTo(c)));
                float value = -Mathf.Abs(distance - preferred) * 1.5f + separation * 3f -
                    Vector3.Distance(cell.ToVector3(), goal) * .35f - cell.DistanceTo(clone.Position) * .15f;
                if(CloneTacticsPolicy.Mode(clone)==CloneBattleTactic.Guard&&CloneTacticsPolicy.Plan(clone).source?.Spawned==true)
                    value-=cell.DistanceTo(CloneTacticsPolicy.Plan(clone).source.Position)*4f;
                if (distance < 4f && preferred >= 7f) value -= 18f;
                if (GenSight.LineOfSight(cell, enemy.Position, clone.Map)) value += 6f;
                return value;
            };
            float radius = flicker != null ? Mathf.Min(48f, flicker.verb.EffectiveRange) : mark != null ? 24f : 5f;
            IntVec3 best = IntVec3.Invalid; float bestScore = score(clone.Position) + 3f;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(clone.Position, radius, false).Concat(marks).Distinct())
            {
                if (cell.DistanceToSquared(clone.Position) < 4 || !Safe(clone, cell) ||
                    reserved.Any(c => c.DistanceToSquared(cell) < 9)) continue;
                bool teleport = marks.Contains(cell) && CanCastAt(blink, cell) || CanCastAt(flicker, cell) || CanCastAt(mark, cell);
                if (!teleport && (cell.DistanceTo(clone.Position) > 5f ||
                    !GenSight.PointsOnLineOfSight(clone.Position, cell).All(c => c.InBounds(clone.Map) && (WaterCloneUtility.IsWater(clone) ? WaterCloneUtility.WaterCell(clone.Map,c) : c.Walkable(clone.Map)) &&
                        !c.GetThingList(clone.Map).Any(t => t is Fire)) || !clone.CanReach(cell, PathEndMode.OnCell, Danger.None))) continue;
                float value = score(cell);
                if (value > bestScore) { bestScore = value; best = cell; }
            }
            if (!best.IsValid) { state.nextMoveTick = now + 120; state.repositionDue = false; return false; }
            if (TryPreferredTeleport(clone,best,tactical)) return true;
            return WalkTo(clone, state, best);
        }
    }
    public static class ShadowCloneMovementPolicy
    {
        public const int TacticalInterval = 600;
        public static bool TacticalCooldownReady(int now, int previous) => now - previous >= TacticalInterval;
        public static Vector3 Heading(int slot)
        {
            float angle = slot * 137.507764f * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }
    }

    public static class ShadowCloneExhaustion
    {
        public static bool InFlight(Pawn pawn)
        {
            Map map = pawn.Map;
            return (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(map)).Busy(pawn) || NinjutsuCastFeedback.TryGet(pawn, out _, out _) || pawn.CurJob?.ability != null ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(map)).Busy(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(map)).CloneCastInFlight(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FireWindArts>(map)).InFlight(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(map)).InFlight(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(map)).InFlight(pawn);
        }
    }

    public partial class MapComponent_NinjutsuEffects
    {
        public bool CloneCastInFlight(Pawn pawn) => streams.Any(c => c.caster == pawn) || delayedCasts.Any(c => c.caster == pawn) ||
            scheduledShots.Any(c => c.caster == pawn) || fastDashes.Any(c => c.caster == pawn) ||
            rasenshurikenCharges.Any(c => c.caster == pawn) || elementalCharges.Any(c => c.caster == pawn) ||
            windWaves.Any(c => c.caster == pawn) || waterShockwaves.Any(c => c.caster == pawn);
    }
}
