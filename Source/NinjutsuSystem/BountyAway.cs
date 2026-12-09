using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // The ledger owns the original dispatched pawns and their gear until return.
    public sealed partial class BountyContract : IThingHolder, ISuspendableThingHolder
    {
        private ThingOwner<Pawn> awayPawns;
        public bool awayInitialized;
        public int awayStartedAt=-1,awayReturnAt=-1;
        public BountyContract(){awayPawns=new ThingOwner<Pawn>(this,false,LookMode.Deep);}
        public bool HasAwayPawns=>awayPawns?.Count>0;
        public bool IsContentsSuspended=>true;
        public IThingHolder ParentHolder=>GameComponent_NinjaBounties.Current;
        public ThingOwner GetDirectlyHeldThings()=>awayPawns;
        public void GetChildHolders(List<IThingHolder> children){ThingOwnerUtility.AppendThingHoldersFromThings(children,awayPawns);if(HasCargo)children.Add(cargo);}
        public bool HoldsAway(Pawn pawn)=>awayPawns?.Contains(pawn)==true;
        public bool StoreAway(Pawn pawn)=>pawn!=null&&!pawn.Spawned&&!pawn.Dead&&pawn.holdingOwner==null&&awayPawns.TryAdd(pawn,false);
        public void ExposeAway()
        {
            Scribe_Values.Look(ref awayInitialized,"awayInitialized");
            Scribe_Values.Look(ref awayStartedAt,"awayStartedAt",-1);Scribe_Values.Look(ref awayReturnAt,"awayReturnAt",-1);
            Scribe_Deep.Look(ref awayPawns,"awayPawns",this);
            awayPawns??=new ThingOwner<Pawn>(this,false,LookMode.Deep);
        }
    }
    public sealed partial class GameComponent_NinjaBounties : IThingHolder
    {
        public IThingHolder ParentHolder=>null;
        public ThingOwner GetDirectlyHeldThings()=>null;
        public void GetChildHolders(List<IThingHolder> children)
        {foreach(var c in contracts)if(c!=null&&(c.HasAwayPawns||c.HasCargo))children.Add(c);}
    }
    public static class BountyAway
    {
        public static bool IsTask(BountyOffer offer)=>offer?.rules>0&&(offer.task==BountyTask.Work||offer.task==BountyTask.Escort||offer.task==BountyTask.Gather||offer.task==BountyTask.Delivery);
        public static int Days(BountyOffer offer)=>offer?.task==BountyTask.Delivery?1:offer?.task==BountyTask.Escort?3:2;
        public static IntVec3 EdgeFor(Pawn pawn)
        {
            if(pawn?.Map==null)return IntVec3.Invalid;
            var map=pawn.Map;
            return map.AllCells.Where(c=>BountyFieldOperations.Edge(c,map)==0&&c.Standable(map)&&!c.Fogged(map))
                .OrderBy(c=>c.DistanceToSquared(pawn.Position))
                .Where(c=>pawn.CanReach(c,PathEndMode.OnCell,Danger.Some)).DefaultIfEmpty(IntVec3.Invalid).First();
        }
        public static void Initialize(BountyContract c)
        {
            if(BountyCargo.IsDelivery(c)&&c.state==BountyState.Ready&&!c.cargoDelivered){c.state=BountyState.Active;c.grade=null;c.completedAt=-1;}
            if(c.awayInitialized)return;
            c.awayInitialized=true;
            BountyMissions.CleanupSite(c);
            // Old on-map work and escort contracts keep their roster and deposit.
            c.deadline=Math.Max(c.deadline,BountyOperations.Now+(Days(c.offer)+1)*60000);
        }
        public static bool Depart(BountyContract c,Pawn pawn)
        {
            if(c?.state!=BountyState.Active||!IsTask(c.offer)||!c.squad.Contains(pawn)||!BountyOperations.Available(pawn)||
                pawn.carryTracker?.CarriedThing is Pawn||BountyFieldOperations.Edge(pawn.Position,pawn.Map)>1)return false;
            Initialize(c);
            Map map=pawn.Map;IntVec3 cell=pawn.Position;
            if(!BountyCargo.Load(c,ReturnMap(c)??map))return false;
            if(c.homeMapId<0)c.homeMapId=map.uniqueID;
            try
            {
                pawn.DeSpawn();
                if(!c.StoreAway(pawn))throw new InvalidOperationException("Away roster transfer failed.");
            }
            catch(Exception e)
            {
                if(!pawn.Spawned&&!c.HoldsAway(pawn))GenSpawn.Spawn(pawn,cell,map,WipeMode.VanishOrMoveAside);
                Log.Warning("[NinjutsuSystem] Dispatch postponed: "+e.Message);return false;
            }
            if(c.squad.All(c.HoldsAway))
            {
                c.awayStartedAt=BountyOperations.Now;c.awayReturnAt=c.awayStartedAt+NinjaResearch156.AwayTicks(c.offer);
                // Every selected pawn receives the advertised full duty duration.
                c.deadline=Math.Max(c.deadline,c.awayReturnAt+60000);
            }
            return true;
        }
        public static Map ReturnMap(BountyContract c)=>Find.Maps.FirstOrDefault(m=>m.uniqueID==c.homeMapId)??Find.Maps.FirstOrDefault(m=>m.IsPlayerHome);
        public static bool TryReturn(BountyContract c,Map map,IntVec3 cell)
        {
            if(map==null||!cell.InBounds(map)||!cell.Standable(map))return false;
            var owner=c.GetDirectlyHeldThings();
            foreach(var pawn in owner.Cast<Pawn>().ToArray())
            {
                owner.Remove(pawn);
                try{GenSpawn.Spawn(pawn,cell,map,WipeMode.VanishOrMoveAside);}
                catch(Exception e)
                {
                    if(!pawn.Spawned)owner.TryAdd(pawn,false);
                    Log.Warning("[NinjutsuSystem] Dispatch return will retry: "+e.Message);
                }
                if(!pawn.Spawned&&!owner.Contains(pawn))owner.TryAdd(pawn,false);
            }
            return !c.HasAwayPawns;
        }
        public static bool Return(BountyContract c)
        {
            var map=ReturnMap(c);
            if(!c.HasAwayPawns)return c.Open||BountyCargo.Return(c,map);if(map==null)return false;
            var cell=map.AllCells.Where(x=>BountyFieldOperations.Edge(x,map)==0&&x.Standable(map)&&!x.Fogged(map)&&x.GetFirstPawn(map)==null)
                .DefaultIfEmpty(IntVec3.Invalid).RandomElement();
            if(!cell.IsValid)cell=map.AllCells.Where(x=>x.Standable(map)&&!x.Fogged(map)&&x.GetFirstPawn(map)==null).DefaultIfEmpty(IntVec3.Invalid).First();
            return cell.IsValid&&TryReturn(c,map,cell)&&(c.Open||BountyCargo.Return(c,map));
        }
        public static void Tick(GameComponent_NinjaBounties ledger,BountyContract c)
        {
            if(!c.Open){if(c.HasAwayPawns||c.HasCargo)Return(c);return;}
            Initialize(c);
            if(c.state==BountyState.Ready)return;
            if(c.quest?.Historical==true){BountyOperations.Fail(ledger,c,BountyState.Abandoned);return;}
            if(c.squad.Count==0||c.squad.Any(p=>p==null||p.Dead||p.Faction!=Faction.OfPlayer))
            {c.casualties=c.squad.Any(p=>p==null||p.Dead);BountyOperations.Fail(ledger,c);return;}
            if(c.awayReturnAt>=0)
            {
                if(BountyOperations.Now>=c.awayReturnAt&&BountyCargo.Complete(c)&&Return(c))
                {
                    BountyOperations.Ready(c);
                    Messages.Message("NBC_AwayReturned".Translate(c.offer.Title),MessageTypeDefOf.PositiveEvent,false);
                }
                return;
            }
            if(BountyOperations.Now>=c.deadline){BountyOperations.Fail(ledger,c);return;}
            var jobDef=DefDatabase<JobDef>.GetNamedSilentFail("NS_BountyDepart");
            if(jobDef==null)return;
            foreach(var pawn in c.squad.Where(p=>!c.HoldsAway(p)&&BountyOperations.Available(p)))
            {
                if(pawn.CurJobDef==jobDef)continue;
                var cell=EdgeFor(pawn);if(!cell.IsValid)continue;
                if(pawn.drafter!=null)pawn.drafter.Drafted=false;
                pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(jobDef,cell),JobTag.Misc);
            }
        }
        public static string Status(BountyContract c)=>c.state==BountyState.Ready?"NBC_AwayDone".Translate().ToString():
            c.awayReturnAt<0?"NBC_AwayDeparting".Translate(c.squad.Count(p=>c.HoldsAway(p)),c.squad.Count).ToString():
            BountyOperations.Now<c.awayReturnAt?"NBC_AwayRemaining".Translate((c.awayReturnAt-BountyOperations.Now).ToStringTicksToPeriod()).ToString():
            "NBC_AwayWaiting".Translate().ToString();
    }
    public sealed class JobDriver_BountyDepart : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            AddEndCondition(()=>GameComponent_NinjaBounties.Current?.contracts.Any(c=>c.state==BountyState.Active&&BountyAway.IsTask(c.offer)&&c.squad.Contains(pawn))==true?JobCondition.Ongoing:JobCondition.Incompletable);
            yield return Toils_Goto.GotoCell(TargetIndex.A,PathEndMode.OnCell);
            var leave=ToilMaker.MakeToil("NinjaBountyDepart");leave.defaultCompleteMode=ToilCompleteMode.Instant;
            leave.initAction=()=>
            {
                var c=GameComponent_NinjaBounties.Current?.contracts.FirstOrDefault(x=>x.state==BountyState.Active&&BountyAway.IsTask(x.offer)&&x.squad.Contains(pawn));
                BountyAway.Depart(c,pawn);
            };
            yield return leave;
        }
    }
    [HarmonyPatch(typeof(PawnsFinder),nameof(PawnsFinder.Temporary),MethodType.Getter)]
    public static class BountyAwayPawnRegistry
    {
        public static void Postfix(ref List<Pawn> __result)
        {
            var ledger=GameComponent_NinjaBounties.Current;if(ledger==null)return;
            foreach(var c in ledger.contracts.Where(c=>c?.HasAwayPawns==true))
                foreach(var p in c.GetDirectlyHeldThings().Cast<Pawn>())
                    if(!__result.Contains(p))__result.Add(p);
        }
    }
    [HarmonyPatch(typeof(GameEnder),nameof(GameEnder.CheckOrUpdateGameOver))]
    public static class BountyAwayGameEnd
    {
        public static bool Prefix(GameEnder __instance)
        {
            var ledger=GameComponent_NinjaBounties.Current;
            if(ledger?.contracts.Any(c=>c?.HasAwayPawns==true&&c.GetDirectlyHeldThings().Cast<Pawn>().Any(p=>!p.Dead&&p.Faction==Faction.OfPlayer))!=true)return true;
            __instance.gameEnding=false;return false;
        }
    }

}
