using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
    public static class NinjaFireEscape
    {
        private sealed class Plan { public Map map; public IntVec3 from, target; public int tick; }
        private static readonly Dictionary<int, Plan> plans = new Dictionary<int, Plan>();
        private static readonly IntVec3[] steps = {
            new IntVec3(1,0,0), new IntVec3(-1,0,0), new IntVec3(0,0,1), new IntVec3(0,0,-1) };
        public static bool GroundFire(IntVec3 cell, Map map)
        {
            if(map==null || !cell.InBounds(map)) return false;
            foreach(Thing thing in cell.GetThingList(map))
                if(thing is Fire fire && fire.parent==null) return true;
            return false;
        }
        public static bool NearbyFire(Pawn pawn)
        {
            if (pawn?.Spawned != true) return false;
            if (GroundFire(pawn.Position,pawn.Map)) return true;
            foreach (IntVec3 step in GenAdj.AdjacentCells)
                if (GroundFire(pawn.Position+step,pawn.Map)) return true;
            return false;
        }
        public static bool CanEscape(Pawn pawn) =>
            pawn?.Spawned == true && !pawn.Dead && !pawn.Downed && !pawn.InMentalState &&
            pawn.Faction?.IsPlayer == true && ChakraUtility.Comp(pawn) != null &&
            pawn.IsBurning() && !FiveElementUtility.Restrained(pawn) &&
            pawn.stances?.stunner?.Stunned != true;
        // An explicit drafted move must not be replaced by the burning panic tree.
        // This changes job choice only; fire damage and physical pathing stay native.
        public static bool KeepOrderedMove(Pawn pawn)
        {
            Job job=pawn?.CurJob;
            return CanEscape(pawn) && pawn.Drafted && job?.def==JobDefOf.Goto &&
                job.playerForced && !job.targetA.HasThing && job.targetA.Cell.InBounds(pawn.Map) &&
                !GroundFire(job.targetA.Cell,pawn.Map);
        }
        public static bool Safe(IntVec3 cell, Map map)
        {
            if (!cell.InBounds(map) || !cell.Standable(map) || GroundFire(cell,map)) return false;
            foreach (IntVec3 step in GenAdj.AdjacentCells) if (GroundFire(cell+step,map)) return false;
            return true;
        }
        public static bool TryDestination(Pawn pawn, out IntVec3 target)
        {
            target = IntVec3.Invalid;
            if (!CanEscape(pawn) || !NearbyFire(pawn)) return false;
            Map map = pawn.Map;
            int now = Find.TickManager.TicksGame;
            if (plans.TryGetValue(pawn.thingIDNumber,out Plan failed) && failed.map==map &&
                failed.from==pawn.Position && !failed.target.IsValid && now-failed.tick<120)return false;
            if (plans.TryGetValue(pawn.thingIDNumber,out Plan saved) &&
                saved.map == map && now-saved.tick < 120 && Safe(saved.target,map) &&
                pawn.CanReach(saved.target,PathEndMode.OnCell,Danger.Deadly))
            { target=saved.target; return true; }
            var seen = new HashSet<IntVec3>{pawn.Position};
            var queue = new Queue<IntVec3>(); queue.Enqueue(pawn.Position);
            while (queue.Count>0 && seen.Count<=4096)
            {
                IntVec3 cell=queue.Dequeue();
                if (cell!=pawn.Position && Safe(cell,map) && cell.GetFirstPawn(map)==null &&
                    pawn.CanReach(cell,PathEndMode.OnCell,Danger.Deadly))
                {
                    target=cell;
                    if(plans.Count>256)plans.Clear();
                    plans[pawn.thingIDNumber]=new Plan{map=map,from=pawn.Position,target=cell,tick=now};
                    return true;
                }
                foreach(IntVec3 step in steps)
                {
                    IntVec3 next=cell+step;
                    if(next.InBounds(map) && next.DistanceToSquared(pawn.Position)<=48*48 &&
                        next.WalkableBy(map,pawn) && seen.Add(next))queue.Enqueue(next);
                }
            }
            if(plans.Count>256)plans.Clear();
            plans[pawn.thingIDNumber]=new Plan{map=map,from=pawn.Position,target=IntVec3.Invalid,tick=now};
            return false;
        }
        public static Job EscapeJob(Pawn pawn)
        {
            if(!TryDestination(pawn,out IntVec3 cell))return null;
            Job job=JobMaker.MakeJob(JobDefOf.Goto,cell);
            job.locomotionUrgency=LocomotionUrgency.Sprint;
            job.expiryInterval=600;
            job.checkOverrideOnExpire=true;
            return job;
        }
    }
    [HarmonyPatch(typeof(ThinkNode_ConditionalBurning),"Satisfied")]
    internal static class NinjaOrderedFireMovePriority
    {
        private static void Postfix(Pawn pawn,ref bool __result)
        {
            if (__result && NinjaFireEscape.KeepOrderedMove(pawn)) __result=false;
        }
    }
    [HarmonyPatch(typeof(Pawn_JobTracker),nameof(Pawn_JobTracker.TryTakeOrderedJob))]
    internal static class NinjaFireMoveOrder
    {
        private static bool Prefix(Pawn ___pawn,Job job,JobTag? tag,bool requestQueueing,ref bool __result)
        {
            if (!NinjaFireEscape.CanEscape(___pawn) ||
                !___pawn.Drafted || job?.def!=JobDefOf.Goto || job.targetA.HasThing ||
                !job.targetA.Cell.InBounds(___pawn.Map) ||
                NinjaFireEscape.GroundFire(job.targetA.Cell,___pawn.Map) || requestQueueing ||
                KeyBindingDefOf.QueueOrder.IsDownEvent ||
                ___pawn.CurJob?.def.forceCompleteBeforeNextJob==true ||
                ___pawn.CurJob?.def.playerInterruptible==false ||
                ___pawn.jobs.curDriver?.PlayerInterruptable==false ||
                !___pawn.CanReach(job.targetA,PathEndMode.OnCell,Danger.Deadly)) return true;
            job.playerForced=true;
            job.locomotionUrgency=LocomotionUrgency.Sprint;
            job.expiryInterval=600;
            job.checkOverrideOnExpire=true;
            ___pawn.jobs.ClearQueuedJobs();
            ___pawn.jobs.StartJob(job,JobCondition.InterruptForced,tag:tag);
            __result=true;
            return false;
        }
    }
    [HarmonyPatch(typeof(JobGiver_ExtinguishSelf),"TryGiveJob")]
    internal static class NinjaFireEscapePriority
    {
        private static bool Prefix(Pawn pawn,ref Job __result)
        {
            Job escape=NinjaFireEscape.EscapeJob(pawn);
            if(escape==null)return true;
            __result=escape;return false;
        }
    }
    // A spreading fire can reach a pawn after the vanilla self-extinguish
    // job has already started. Reevaluate that running job as well.
    [HarmonyPatch(typeof(JobDriver_ExtinguishSelf),"MakeNewToils")]
    internal static class NinjaRunningFireEscape
    {
        private static void Prefix(JobDriver_ExtinguishSelf __instance)
        {
            __instance.AddEndCondition(() =>
                NinjaFireEscape.TryDestination(__instance.pawn,out _) ?
                    JobCondition.InterruptForced : JobCondition.Ongoing);
        }
    }
}
