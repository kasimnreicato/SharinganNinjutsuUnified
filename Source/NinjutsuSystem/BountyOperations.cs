using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace NinjutsuSystem
{
    public enum BountyTask { Legacy, Delivery, Gather, Work, Beasts, Bandits, Ninja, Escort, Capture, Rescue }
    public sealed partial class BountyOffer
    {
        public int rules, deposit, workRequired, harvestRequired;
        public BountyTask task;
        public List<BountySupply> rewardItems=new List<BountySupply>();
        // Keep the serialized Capture enum ordinal for old saves.
        internal bool captureMigrated;
        public bool NormalizeTask()
        {
            if(rules<=0||task!=BountyTask.Capture)return false;
            task=BountyTask.Ninja;captureMigrated=true;return true;
        }
        public int MinimumNinjas=>rules>0&&rank>=3?2:0;
        public bool HasSite=>rules>0?task!=BountyTask.Delivery&&!BountyAway.IsTask(this):kind==BountyKind.Combat;
        public string RewardText=>BountySettlement.OfferText(this);
        public void ExposeOperations()
        {
            Scribe_Values.Look(ref rules,"rules");Scribe_Values.Look(ref task,"task");ExposeRequirement();ExposeHunt189();
            Scribe_Values.Look(ref deposit,"deposit");Scribe_Values.Look(ref workRequired,"workRequired");Scribe_Values.Look(ref harvestRequired,"harvestRequired");
            Scribe_Collections.Look(ref rewardItems,"rewardItems",LookMode.Deep);rewardItems??=new List<BountySupply>();
            if(Scribe.mode==LoadSaveMode.PostLoadInit)NormalizeTask();
        }
    }
    public sealed partial class BountyContract
    {
        public int acceptedAt,enteredAt=-1,completedAt=-1,workTicks,harvests,depositPaid,homeMapId=-1,refundPending;
        public bool teamArrived,injured,casualties,penaltyApplied,progressAwarded,escorted;
        public List<Pawn> squad=new List<Pawn>(),protectedPawns=new List<Pawn>();
        public List<string> gatherIds=new List<string>(),harvestedIds=new List<string>();
        public IntVec3 exitCell=IntVec3.Invalid;
        public string grade;
        public void ExposeOperations()
        {
            Scribe_Values.Look(ref acceptedAt,"acceptedAt");Scribe_Values.Look(ref enteredAt,"enteredAt",-1);Scribe_Values.Look(ref completedAt,"completedAt",-1);
            Scribe_Values.Look(ref workTicks,"workTicks");Scribe_Values.Look(ref harvests,"harvests");Scribe_Values.Look(ref depositPaid,"depositPaid");Scribe_Values.Look(ref homeMapId,"homeMapId",-1);Scribe_Values.Look(ref refundPending,"refundPending");
            Scribe_Values.Look(ref teamArrived,"teamArrived");Scribe_Values.Look(ref injured,"injured");Scribe_Values.Look(ref casualties,"casualties");
            Scribe_Values.Look(ref penaltyApplied,"penaltyApplied");Scribe_Values.Look(ref progressAwarded,"progressAwarded");Scribe_Values.Look(ref escorted,"escorted");Scribe_Values.Look(ref grade,"grade");
            Scribe_Values.Look(ref exitCell,"exitCell",IntVec3.Invalid);
            Scribe_Collections.Look(ref squad,"squad",LookMode.Reference);Scribe_Collections.Look(ref protectedPawns,"protectedPawns",LookMode.Reference);
            Scribe_Collections.Look(ref gatherIds,"gatherIds",LookMode.Value);Scribe_Collections.Look(ref harvestedIds,"harvestedIds",LookMode.Value);
            ExposeAway();ExposeSettlement();ExposeDispatch();ExposeTraining();
            squad??=new List<Pawn>();protectedPawns??=new List<Pawn>();gatherIds??=new List<string>();harvestedIds??=new List<string>();
        }
    }
    public sealed class BountyFactionProgress : IExposable
    {
        public string faction;public int completed,lowCompleted,trust,midCompleted;public int highestCompletedRank=-1;
        public void ExposeData(){Scribe_Values.Look(ref faction,"faction");Scribe_Values.Look(ref completed,"completed");Scribe_Values.Look(ref lowCompleted,"lowCompleted");Scribe_Values.Look(ref trust,"trust");Scribe_Values.Look(ref highestCompletedRank,"highestCompletedRank",-1);Scribe_Values.Look(ref midCompleted,"midCompleted224",-1);}
        public int CompletionsFor(int rank)=>rank==3?lowCompleted:Math.Max(0,midCompleted);
        public bool RankUnlocked(int rank,int goodwill)=>rank<3||
            CompletionsFor(rank)>=(rank==3?6:12)&&trust>=(rank==3?6:12)&&goodwill>=(rank==3?10:25);
    }
    public sealed partial class GameComponent_NinjaBounties
    {
        public List<BountyFactionProgress> progress=new List<BountyFactionProgress>();
        public BountyFactionProgress Progress(string faction)
        {
            var p=progress.FirstOrDefault(x=>x.faction==faction);
            if(p==null){p=new BountyFactionProgress{faction=faction};progress.Add(p);}
            MigrateMidProgress(p);return p;
        }
        private void MigrateMidProgress(BountyFactionProgress p)
        {
            if(p.midCompleted>=0)return;
            // Old ledgers only stored D/C and the total; completed contracts are
            // pruned after two days. Before any S success, total minus D/C is exact.
            // With old S successes, recover only identifiable B/A history instead
            // of falsely counting S contracts towards the new B/A requirement.
            int known=(contracts??new List<BountyContract>()).Count(c=>c?.offer?.clan==p.faction&&
                c.offer.rank>=2&&c.offer.rank<=3&&(c.progressAwarded||c.state==BountyState.Claimed));
            p.midCompleted=p.highestCompletedRank>=0&&p.highestCompletedRank<4?
                Math.Max(known,Math.Max(0,p.completed-p.lowCompleted)):known;
        }
        private void ExposeOperations()
        {
            Scribe_Collections.Look(ref progress,"ninjaBountyProgress",LookMode.Deep);progress??=new List<BountyFactionProgress>();
            progress.RemoveAll(x=>x==null||x.faction.NullOrEmpty());
        }
    }
    public static class BountyOperations
    {
        public static int Now=>Find.TickManager?.TicksGame??0;
        public static bool IsNinja(Pawn p)=>p!=null&&ChakraUtility.Comp(p)!=null&&!CloneTacticsPolicy.IsClone(p);
        public static bool Available(Pawn p)=>p?.Spawned==true&&p.IsColonistPlayerControlled&&!p.Dead&&!p.Downed&&!p.InMentalState&&!CloneTacticsPolicy.IsClone(p);
        public static List<Pawn> Candidates(Map map)
        {
            if(map==null)return new List<Pawn>();
            var assigned=BountyCapacity200.Assigned(GameComponent_NinjaBounties.Current);
            return map.mapPawns.FreeColonistsSpawned.Where(p=>Available(p)&&!assigned.Contains(p)).ToList();
        }
        public static Faction Issuer(BountyOffer o)=>Find.FactionManager?.AllFactionsListForReading.FirstOrDefault(f=>f.def.defName==o.clan&&!f.defeated);
        public static string FactionLabel(BountyOffer o)=>o==null||o.clan.NullOrEmpty()?"?":Issuer(o)?.Name??DefDatabase<FactionDef>.GetNamedSilentFail(o.clan)?.LabelCap.ToString()??o.clan??"?";
        public static List<BountyOffer> Catalog(int day) => Catalog(day, 0);

        internal static List<BountyOffer> Catalog(int day, int refresh)
        {
            var list=new List<BountyOffer>();int nextSlot=0;
            var issuers=Find.FactionManager?.AllFactionsListForReading.Where(f=>f!=null&&!f.defeated&&BountyCatalog.Clans.Contains(f.def.defName)).Select(f=>f.def.defName).Distinct().ToArray();
            if(issuers==null||issuers.Length==0)issuers=BountyCatalog.Clans;
            void Add(int rank,BountyTask task,int reward,int enemies=0,string item="MedicineHerbal",int count=5,string scroll=null)
            {
                int n=nextSlot++;var def=DefDatabase<ThingDef>.GetNamedSilentFail(item);
                var o=new BountyOffer{id=day+"_ops_"+n,day=day,rank=rank,rules=1,task=task,kind=task==BountyTask.Delivery?BountyKind.Supply:BountyKind.Combat,
                    clan=issuers[(day*3+n)%issuers.Length],reward=reward,enemies=enemies,durationDays=new[]{3,4,6,8,10}[rank],
                    deposit=new[]{0,0,100,400,1200}[rank],workRequired=12000,harvestRequired=8};
                if (refresh > 0)
                {
                    o.id += "_refresh_" + refresh;
                    o.clan = issuers[(int)((BountyIntel156.Hash(o.id) + (uint)n) % (uint)issuers.Length)];
                    int variation = (int)(BountyIntel156.Hash(o.id, 413) % 21) - 10;
                    o.reward = (reward * (100 + variation) + 50) / 100;
                    if (enemies > 0) o.enemies = Math.Max(1, enemies + (int)(BountyIntel156.Hash(o.id, 414) % 3) - 1);
                }
                if(def!=null)o.rewardItems.Add(new BountySupply(def,count));
                if (scroll != null && DefDatabase<ThingDef>.GetNamedSilentFail(scroll) is ThingDef scrollDef)
                    o.rewardItems.Add(new BountySupply(scrollDef, 1));
                if(task==BountyTask.Delivery)
                {
                    string id=(day+refresh)%2==0?"Cloth":"Steel";o.supply=DefDatabase<ThingDef>.GetNamedSilentFail(id);o.quantity=(id=="Cloth"?120:300)*(rank+1);
                    o.supplies=new List<BountySupply>{new BountySupply(o.supply,o.quantity)};
                }
                _=o.RequiredScore;list.Add(o);
            }
            Add(0,BountyTask.Delivery,60);Add(0,BountyTask.Gather,75,0,"NS_Onigiri",3);Add(0,BountyTask.Work,100,0,"Steel",80);
            Add(1,BountyTask.Beasts,180,3,"MedicineHerbal",10,"NS_ScrollGenjutsuRelease");Add(1,BountyTask.Bandits,220,3,"ComponentIndustrial",3,"NS_ScrollGenjutsuBlur");Add(1,BountyTask.Ninja,260,2,"NS_ExplosiveTag",3,"NS_ScrollGenjutsuFear");
            Add(2,BountyTask.Bandits,700,6,"ComponentIndustrial",8);Add(2,BountyTask.Escort,850,0,"MedicineIndustrial",10);Add(2,BountyTask.Ninja,1000,5,"NS_ExplosiveTag",8);
            Add(3,BountyTask.Ninja,2600,8,"Plasteel",90);nextSlot++; // Retired rescue slot stays reserved to preserve existing offer IDs.
            Add(4,BountyTask.Ninja,8000,18,"ComponentSpacer",8);
            // Append new slots; existing offers and the retired rescue slot keep their IDs.
            Add(2,BountyTask.Work,700,0,"Steel",200);
            Add(2,BountyTask.Gather,650,0,"MedicineHerbal",30);
            Add(2,BountyTask.Delivery,750,0,"ComponentIndustrial",8);
            Add(3,BountyTask.Escort,2400,0,"MedicineIndustrial",20);
            Add(3,BountyTask.Work,2100,0,"Plasteel",70);
            Add(3,BountyTask.Gather,1900,0,"MedicineUltratech",8);
            Add(3,BountyTask.Delivery,2200,0,"ComponentSpacer",5);
            BountyIntel156.Enrich(list,day);
            BountyEternalHunt189.Append(list,day);
            return list;
        }
        public static string Objective(BountyOffer o)=>BountyPresentation.Objective(o);
        public static bool Access(GameComponent_NinjaBounties ledger,Building board,BountyOffer o,out string reason)
        {
            if(BountySettlement.IsRetired(o)){reason="NBC_RescueRetired";return false;}
            if(o.rules==0){reason=null;return true;}
            return Access(ledger,board,o,RyoEconomy.CountAvailable(board?.Map),out reason);
        }
        // The offers window checks many contracts together. Let it supply one shared
        // currency snapshot instead of rescanning every map and digital network per offer.
        public static bool Access(GameComponent_NinjaBounties ledger,Building board,BountyOffer o,int availableRyo,out string reason)
        {
            reason=null;if(BountySettlement.IsRetired(o)){reason="NBC_RescueRetired";return false;}if(o.rules==0)return true;
            var faction=Issuer(o);
            if(faction==null||faction.HostileTo(Faction.OfPlayer)){reason="NBC_IssuerUnavailable";return false;}
            var p=ledger.Progress(o.clan);
            int goodwill=faction.Hidden?Math.Min(100,p.trust*3):faction.GoodwillWith(Faction.OfPlayer);
            if(o.rank>=3)
            {
                bool unlock=p.RankUnlocked(o.rank,goodwill);
                if(!unlock){reason=faction.Hidden?(o.rank==3?"NBC_UnlockAHidden":"NBC_UnlockSHidden"):(o.rank==3?"NBC_UnlockA":"NBC_UnlockS");return false;}
            }
            if(availableRyo<o.deposit){reason="NBC_DepositMissing";return false;}
            return true;
        }
        public static bool ValidateSquad(GameComponent_NinjaBounties ledger,Building board,BountyOffer o,List<Pawn> squad,out string reason)
        {
            if(!Access(ledger,board,o,out reason))return false;
            if(o.rules==0)return true;
            if(squad==null||squad.Count==0||squad.Distinct().Count()!=squad.Count||squad.Any(p=>!Available(p)||p.Map!=board.Map))
            {reason="NBC_SquadUnavailable";return false;}
            if(o.task==BountyTask.Delivery&&!BountyCargo.Sufficient(board.Map,o)){reason="NBC_MissingSupplies";return false;}
            if(BountyAway.IsTask(o)&&squad.Any(p=>p.carryTracker?.CarriedThing is Pawn)){reason="NBC_AwayCarryingPawn";return false;}
            var assigned=BountyCapacity200.Assigned(ledger);
            if(squad.Any(assigned.Contains)){reason="NBC_SquadBusy";return false;}
            if(o.MinimumNinjas>0&&squad.Count(IsNinja)<o.MinimumNinjas){reason="NBC_RequiresTwo";return false;}
            return true;
        }
        public static void Initialize(BountyContract c,Building board,List<Pawn> squad)
        {c.acceptedAt=Now;c.homeMapId=board.Map.uniqueID;c.squad=squad.ToList();}
        public static void Accepted(BountyContract c)
        {
            c.depositPaid=c.offer.deposit;BountyEvaluation.Lock(c);
            if(BountyAway.IsTask(c.offer))BountyAway.Initialize(c);
        }
        public static bool TeamPresent(BountyContract c,Map map)
        {
            if(map==null)return false;
            var members=c.squad.Where(p=>p!=null&&!p.Dead&&!p.Downed&&p.Spawned&&p.Map==map&&p.Faction==Faction.OfPlayer&&!CloneTacticsPolicy.IsClone(p)).ToList();
            return c.offer.MinimumNinjas>0&&!c.teamArrived?members.Count(IsNinja)>=c.offer.MinimumNinjas:members.Count>0;
        }
        public static bool IsElimination(BountyOffer o)=>o!=null&&(o.rules==0?o.kind==BountyKind.Combat:
            o.task==BountyTask.Ninja||o.task==BountyTask.Beasts||o.task==BountyTask.Bandits||o.task==BountyTask.Capture);
        public static bool LethalTarget(Pawn pawn)
        {
            if(pawn==null||pawn.Dead||!pawn.Spawned)return false;
            return GameComponent_NinjaBounties.Current?.contracts.Any(c=>c!=null&&c.Open&&IsElimination(c.offer)&&
                Now<c.deadline&&c.rosterSealed&&c.targetIds.Contains(pawn.ThingID)&&c.targets.Any(p=>ReferenceEquals(p,pawn)))==true;
        }
        public static bool TakenAlive(Pawn p)=>p!=null&&!p.Dead&&(p.IsPrisonerOfColony||BountyCapture.InCustody(p));
        public static int Score(BountyContract c)
        {
            int elapsed=Math.Max(0,(c.completedAt>=0?c.completedAt:Now)-c.acceptedAt);
            if(BountyAway.IsTask(c.offer))elapsed=Math.Max(0,elapsed-BountyAway.Days(c.offer)*60000);
            int score=elapsed<=c.offer.durationDays*60000/3?2:elapsed<=c.offer.durationDays*60000*2/3?1:0;
            if(!c.injured&&!c.casualties)score+=2;
            if(c.casualties)score=Math.Min(score,1);
            return score;
        }
        public static string Grade(int score)=>score>=4?"S":score>=3?"A":score>=2?"B":"C";
        public static float Bonus(string grade)=>grade=="S"?1.4f:grade=="A"?1.2f:grade=="B"?1.05f:1f;
        public static int RewardCount(int count,string grade)=>(int)(((long)count*(grade=="S"?140:grade=="A"?120:grade=="B"?105:100)+99)/100);
        public static void Ready(BountyContract c)
        {
            if(c.state!=BountyState.Active)return;
            BountyEvaluation.Lock(c);
            c.completedAt=Now;c.grade=BountyEvaluation.UsesScore(c)?"C":c.offer.rules>0&&c.squad.Count>0?BountyEvaluation.Grade(BountyEvaluation.FinalScore(c)):Grade(Score(c));c.state=BountyState.Ready;
        }
        public static void Fail(GameComponent_NinjaBounties ledger,BountyContract c,BountyState state=BountyState.Failed)
        {
            if(c==null||!c.Open)return;c.state=state;
            if(c.offer.rules>0&&!c.penaltyApplied)
            {
                c.penaltyApplied=true;var p=ledger.Progress(c.offer.clan);p.trust=Math.Max(0,p.trust-(2+c.offer.rank));
                var f=Issuer(c.offer);f?.TryAffectGoodwillWith(Faction.OfPlayer,-(3+c.offer.rank*2),true,true);
                Messages.Message("NBC_FailureCost".Translate(c.offer.Title,c.depositPaid),MessageTypeDefOf.NegativeEvent,false);
            }
            if(c.quest!=null){c.quest.description=Description(c);if(!c.quest.Historical)c.quest.End(QuestEndOutcome.Fail);}
            if(c.HasAwayPawns||c.HasCargo)BountyAway.Return(c);
            BountyMissions.CleanupSite(c);
        }
        public static void Check(GameComponent_NinjaBounties ledger,BountyContract c)
        {
            if(c==null)return;
            BountySettlement.Retire(c);
            if(c.Open&&c.offer.rules>0&&c.squad.Count>0)BountyEvaluation.Lock(c);
            if(c.refundPending>0)
            {
                var board=Find.Maps.Where(m=>m.uniqueID==c.homeMapId||!Find.Maps.Any(x=>x.uniqueID==c.homeMapId))
                    .SelectMany(m=>m.listerBuildings.allBuildingsColonist).OfType<Building_BountyBoard>().FirstOrDefault(GameComponent_NinjaBounties.ValidBoard);
                if(board!=null&&RyoEconomy.TryDeliver(board.Map,board.Position,RyoEconomy.Currency,c.refundPending))c.refundPending=0;
            }
            if(BountyAway.IsTask(c.offer)&&(c.Open||c.HasAwayPawns||c.HasCargo))
            {BountyAway.Tick(ledger,c);if(c.quest!=null)c.quest.description=Description(c);return;}
            if(!c.Open)return;
            if(c.quest?.Historical==true){Fail(ledger,c,BountyState.Abandoned);return;}
            if(c.offer.NormalizeTask()||c.offer.captureMigrated)
            {if(c.quest!=null)c.quest.name=c.offer.Title;c.offer.captureMigrated=false;}
            c.ObserveTargetDeaths();
            if(c.state==BountyState.Ready)
            {
                if(IsElimination(c.offer))
                {
                    if(c.AllTargetsKilled)return;
                    c.state=BountyState.Active;c.grade=null;c.completedAt=-1;
                }
                else return;
            }
            if(Now>=c.deadline){Fail(ledger,c);return;}
            if(c.squad.Any(p=>p==null||p.Dead)){c.casualties=true;c.injured=true;}
            if(c.squad.Count>0&&c.squad.All(p=>p==null||p.Dead||p.Faction!=Faction.OfPlayer)){Fail(ledger,c);return;}
            if(c.offer.task==BountyTask.Delivery)return;
            if(IsElimination(c.offer)&&c.teamArrived&&c.AllTargetsKilled){Ready(c);if(c.quest!=null)c.quest.description=Description(c);return;}
            var map=c.site?.Map;if(!TeamPresent(c,map))return;
            if(!c.teamArrived){c.teamArrived=true;c.enteredAt=Now;}
            switch(c.offer.task)
            {
                case BountyTask.Gather:if(c.harvests>=c.offer.harvestRequired)Ready(c);break;
                case BountyTask.Work:if(c.workTicks>=c.offer.workRequired)Ready(c);break;
                case BountyTask.Escort:TickEscort(ledger,c,map);break;
                case BountyTask.Rescue:TickRescue(ledger,c,map);break;
                default:if(c.AllTargetsKilled)Ready(c);break;
            }
            if(c.quest!=null)c.quest.description=Description(c);
        }
        public static bool Claim(GameComponent_NinjaBounties ledger,Building board,BountyContract c,out string reason)
        {
            reason=null;Check(ledger,c);
            if(!c.Open){reason="NBC_Expired";return false;}
            if(BountyCargo.IsDelivery(c)&&!c.cargoDelivered){reason=BountyPresentation.PendingReason(c);return false;}
            if(c.state!=BountyState.Ready){reason=BountyPresentation.PendingReason(c);return false;}
            var currency=RyoEconomy.Currency;if(currency==null){reason="NBC_DeliveryFailed";return false;}
            int cash=BountySettlement.ColonyShare(BountySettlement.Gross(c))+c.depositPaid;
            var rewards=new List<BountySupply>();if(cash>0)rewards.Add(new BountySupply(currency,cash));
            rewards.AddRange(c.offer.rewardItems.Where(x=>x.def!=null).Select(x=>new BountySupply(x.def,BountySettlement.RewardCount(c,x))).Where(x=>x.count>0));
            var inputs=new List<BountySupply>();
            if(rewards.Count>0&&!RyoEconomy.TryPackage(board.Map,board.Position,inputs,rewards)){reason=inputs.Any(x=>x.def==null||RyoEconomy.CountAvailable(board.Map,x.def)<x.count)?"NBC_MissingSupplies":"NBC_DeliveryFailed";return false;}
            var p=ledger.Progress(c.offer.clan);c.state=BountyState.Claimed;
            if(!c.progressAwarded)
            {
                c.progressAwarded=true;p.completed++;if(c.offer.rank<=1)p.lowCompleted++;else if(c.offer.rank<=3)p.midCompleted++;p.trust+=1+c.offer.rank;p.highestCompletedRank=Math.Max(p.highestCompletedRank,c.offer.rank);
                Issuer(c.offer)?.TryAffectGoodwillWith(Faction.OfPlayer,NinjaResearch156.Goodwill(2+c.offer.rank),true,true);
            }
            BountyTraining.Award(c);
            c.quest.description=Description(c);c.quest.End(QuestEndOutcome.Success);return true;
        }
        public static string Description(BountyContract c)=>BountyPresentation.Contract(c);
        // Site-specific actions are implemented below in BountyFieldOperations.
        public static void TickEscort(GameComponent_NinjaBounties ledger,BountyContract c,Map map)=>BountyFieldOperations.TickEscort(ledger,c,map);
        public static void TickRescue(GameComponent_NinjaBounties ledger,BountyContract c,Map map)=>BountyFieldOperations.TickRescue(ledger,c,map);
    }
}
