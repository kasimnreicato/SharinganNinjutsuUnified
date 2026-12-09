using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public enum BountyKind { Supply, Combat }
    public enum BountyState { Active, Ready, Claimed, Failed, Abandoned }

    public sealed class BountySupply : IExposable
    {
        public ThingDef def; public int count;
        public BountySupply() { }
        public BountySupply(ThingDef def,int count) { this.def=def;this.count=count; }
        public void ExposeData() { Scribe_Defs.Look(ref def,"def");Scribe_Values.Look(ref count,"count"); }
    }
    public sealed partial class BountyOffer : IExposable
    {
        public string id, clan;
        public int day, rank, quantity, reward, durationDays, enemies;
        public BountyKind kind;
        public ThingDef supply;
        public List<BountySupply> supplies;
        public IEnumerable<BountySupply> Requirements => supplies?.Count>0 ? supplies : new[]{new BountySupply(supply,quantity)};
        public string Rank => new[] { "D", "C", "B", "A", "S" }[Math.Max(0, Math.Min(4, rank))];
        public string Title => eternalHunt189?"NBC_EternalHuntTitle189".Translate():rules>0?"NBC_Title".Translate(Rank,("NBC_Task_"+task).Translate()):"NBC_Title".Translate(Rank, (kind == BountyKind.Supply ? "NBC_Supply" : "NBC_Combat").Translate());
        public string Objective => rules>0?BountyOperations.Objective(this):kind == BountyKind.Supply ? string.Join("\n",Requirements.Select(r=>"NBC_SupplyObjective".Translate(r.count,r.def?.LabelCap??"?").ToString())) : "NBC_CombatObjective".Translate(enemies);
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"id"); Scribe_Values.Look(ref day,"day");
            Scribe_Values.Look(ref rank,"rank"); Scribe_Values.Look(ref kind,"kind");
            Scribe_Values.Look(ref quantity,"quantity"); Scribe_Values.Look(ref reward,"reward");
            Scribe_Values.Look(ref durationDays,"durationDays"); Scribe_Values.Look(ref enemies,"enemies");
            Scribe_Values.Look(ref clan,"clan"); Scribe_Defs.Look(ref supply,"supply");
            Scribe_Collections.Look(ref supplies,"supplies",LookMode.Deep);ExposeOperations();ExposeIntel156();
        }
    }

    public sealed partial class BountyContract : IExposable
    {
        public string id;
        public BountyOffer offer;
        public BountyState state;
        public int deadline;
        public Quest quest;
        public BountySite site;
        public bool rosterSealed;
        public List<Pawn> targets = new List<Pawn>();
        public List<string> targetIds = new List<string>(), killedIds = new List<string>();
        public bool Open => state == BountyState.Active || state == BountyState.Ready;
        public bool AllTargetsKilled => rosterSealed && targetIds.Count == offer?.enemies &&
            targetIds.Count > 0 && targetIds.Distinct().Count() == targetIds.Count && targetIds.All(killedIds.Contains);
        public int KilledCount=>targetIds.Distinct().Count(killedIds.Contains);
        public void ObserveTargetDeaths()
        {
            if(!rosterSealed)return;
            foreach(Pawn pawn in targets)
                if(pawn?.Dead==true&&targetIds.Contains(pawn.ThingID)&&!killedIds.Contains(pawn.ThingID))killedIds.Add(pawn.ThingID);
        }
        public void ObserveDeaths()
        {
            if(offer?.rules>0)return;
            if (!Open || offer?.kind != BountyKind.Combat || !rosterSealed) return;
            ObserveTargetDeaths();
            state = AllTargetsKilled ? BountyState.Ready : BountyState.Active;
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"id"); Scribe_Deep.Look(ref offer,"offer");
            Scribe_Values.Look(ref state,"state"); Scribe_Values.Look(ref deadline,"deadline");
            Scribe_References.Look(ref quest,"quest"); Scribe_References.Look(ref site,"site");
            Scribe_Values.Look(ref rosterSealed,"rosterSealed");
            Scribe_Collections.Look(ref targets,"targets",LookMode.Reference);
            Scribe_Collections.Look(ref targetIds,"targetIds",LookMode.Value);
            Scribe_Collections.Look(ref killedIds,"killedIds",LookMode.Value);ExposeOperations();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            { targets ??= new List<Pawn>(); targetIds ??= new List<string>(); killedIds ??= new List<string>();
              foreach(Pawn pawn in targets.Where(p=>p?.Name is NameSingle))
              {
                  string old=pawn.Name.ToStringFull;
                  if(old=="叛忍"||old.Contains("级叛忍·")||old.StartsWith("Rank ")&&old.Contains("rogue ninja"))
                      pawn.Name=PawnBioAndNameGenerator.GeneratePawnName(pawn,NameStyle.Full);
              }
            }
        }
    }

    public static class BountyCatalog
    {
        public static readonly string[] Clans = { "SC_UchihaFaction", "SC_UzumakiFaction", "SC_SenjuFaction", "SC_HyugaFaction", "SC_KamakuraFaction", "SC_ShiomiFaction", "SC_TsubakiFaction", "SC_KazamakiFaction", "SC_ToishiFaction" };
        public static List<BountyOffer> Create(int day)
        {
            return BountyOperations.Catalog(day);
        }
    }

    // The ledger is shared by every board and survives map changes and rebuilding.
    public sealed partial class GameComponent_NinjaBounties : GameComponent
    {
        public List<BountyOffer> offers = new List<BountyOffer>();
        public List<BountyContract> contracts = new List<BountyContract>();
        private int offerDay=-1, nextId=1, catalogRevision=4, pool145Day=-1;
        private int paidRefresh;
        public const int RefreshPrice = 100;
        public GameComponent_NinjaBounties(Game game) { }
        public static GameComponent_NinjaBounties Current => (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjaBounties>(Verse.Current.Game));
        public BountyContract FindContract(string id) => contracts.FirstOrDefault(c=>c?.id==id);
        public int OpenCount => contracts.Count(c=>c?.Open==true);
        public int MaxOpenCount => BountyCapacity200.Maximum;
        public bool Used(string offerId) => contracts.Any(c=>c?.offer?.id==offerId);
        public void Refresh(int now)
        {
            offers.RemoveAll(BountySettlement.IsRetired);
            foreach(var c in contracts.ToArray())BountySettlement.Retire(c);
            int day=Math.Max(0,now/60000);
            if(day<=offerDay)
            {
                if(day==offerDay&&pool145Day!=day)
                {
                    foreach(var offer in BountyCatalog.Create(day).Where(o=>!offers.Any(x=>x.id==o.id)&&!Used(o.id)))offers.Add(offer);
                    pool145Day=day;
                }
                if(day==offerDay)BountyEternalHunt189.Append(offers,day);
                return;
            }
            offers=BountyCatalog.Create(day); offerDay=day;pool145Day=day;paidRefresh=0;
            // A stale dialog must also pass Accept's current-offer lookup.
            contracts.RemoveAll(c=>c==null || !c.Open && !c.HasAwayPawns && !c.HasCargo && c.refundPending==0 && c.offer?.day<day-2);
        }
        public bool RefreshForPayment(Building board, out string reason)
        {
            reason = "NBC_NoBoard";
            if (!ValidBoard(board)) return false;
            Refresh(Find.TickManager.TicksGame);
            int serial = paidRefresh + 1;
            var replacement = BountyOperations.Catalog(offerDay, serial);
            reason = "NBC_RefreshFunds";
            if (!RyoEconomy.TrySpend(board.Map, RefreshPrice)) return false;
            offers = replacement;
            paidRefresh = serial;
            reason = null;
            return true;
        }
        public bool TryGetOffer(string offerId,int now,out BountyOffer offer,out string reason)
        {
            Refresh(now); reason=null;
            offer=offers.FirstOrDefault(o=>o.id==offerId);
            if (offer==null||Used(offerId)) { reason="NBC_Used"; return false; }
            if (OpenCount>=MaxOpenCount) { reason="NBC_Limit"; return false; }
            return true;
        }
        public bool Accept(Building board,string offerId,out string reason)
            => Accept(board,offerId,BountyOperations.Candidates(board?.Map).Take(2).ToList(),out reason);
        public bool Accept(Building board,string offerId,List<Pawn> squad,out string reason)
        {
            reason=null;
            if (!ValidBoard(board)) { reason="NBC_NoBoard"; return false; }
            int now=Find.TickManager.TicksGame; Refresh(now);
            if (!TryGetOffer(offerId,now,out BountyOffer offer,out reason)) return false;
            if(!BountyOperations.ValidateSquad(this,board,offer,squad,out reason))return false;
            Pawn accepter=board.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p=>!p.Dead&&!p.Downed&&!CloneTacticsPolicy.IsClone(p));
            if (accepter==null) { reason="NBC_NoColonist"; return false; }
            var contract=new BountyContract { id="NinjaBounty_"+nextId++, offer=offer,
                deadline=now+offer.durationDays*60000, state=BountyState.Active };
            BountyOperations.Initialize(contract,board,squad);
            if (offer.HasSite && !BountyMissions.TryCreateSite(board.Map,contract,out reason)) return false;
            try
            {
                contracts.Add(contract);
                contract.quest=BountyMissions.CreateQuest(contract);
                contract.quest.Accept(accepter);
                if(offer.rules>0){if(offer.deposit>0&&!RyoEconomy.TrySpend(board.Map,offer.deposit))throw new InvalidOperationException("Deposit unavailable.");BountyOperations.Accepted(contract);}
                contract.quest.description=BountyMissions.Description(contract);
                return true;
            }
            catch (Exception error)
            {
                contracts.Remove(contract);
                if (contract.quest!=null&&!contract.quest.Historical) contract.quest.End(QuestEndOutcome.Fail,false,false);
                if (contract.site!=null&&!contract.site.Destroyed&&!contract.site.HasMap) contract.site.Destroy();
                Log.Error("[NinjutsuSystem] Unable to accept bounty: "+error);
                reason="NBC_AcceptFailed"; return false;
            }
        }
        public static bool ValidBoard(Building board) => board?.Spawned==true&&!board.Destroyed&&board.Faction==Faction.OfPlayer;
        public bool Claim(Building board,string contractId,out string reason)
        {
            reason=null;
            if (!ValidBoard(board)) { reason="NBC_NoBoard"; return false; }
            BountyContract contract=FindContract(contractId);
            if (contract==null||!contract.Open||contract.quest?.State!=QuestState.Ongoing) { reason="NBC_NotActive"; return false; }
            if(contract.offer.rules>0)return BountyOperations.Claim(this,board,contract,out reason);
            Check(contract);
            if (!contract.Open) { reason="NBC_Expired"; return false; }
            if (contract.offer.kind==BountyKind.Combat&&contract.state!=BountyState.Ready) { reason="NBC_NotFinished"; return false; }
            if (contract.offer.kind==BountyKind.Supply&&contract.offer.Requirements.Any(r=>r.def==null||RyoEconomy.CountAvailable(board.Map,r.def)<r.count))
            { reason="NBC_MissingSupplies"; return false; }
            ThingDef ryo=DefDatabase<ThingDef>.GetNamedSilentFail("SC_Ryo");
            bool delivered=ryo!=null&&(contract.offer.kind==BountyKind.Supply
                ?RyoEconomy.TryExchangeMany(board.Map,board.Position,contract.offer.Requirements,ryo,BountySettlement.ColonyShare(BountySettlement.Gross(contract)))
                :RyoEconomy.TryDeliver(board.Map,board.Position,ryo,BountySettlement.ColonyShare(BountySettlement.Gross(contract))));
            if (!delivered) { reason="NBC_DeliveryFailed"; return false; }
            contract.state=BountyState.Claimed;
            BountyTraining.Award(contract);
            contract.quest.description=BountyMissions.Description(contract);
            contract.quest.End(QuestEndOutcome.Success);
            return true;
        }
        public void Abandon(string id)
        {
            BountyContract contract=FindContract(id);
            if (contract?.Open!=true) return;
            if(contract.offer.rules>0){BountyOperations.Fail(this,contract,BountyState.Abandoned);return;}
            contract.state=BountyState.Abandoned;
            if (contract.quest!=null) contract.quest.description=BountyMissions.Description(contract);
            if (contract.quest!=null&&!contract.quest.Historical) contract.quest.End(QuestEndOutcome.Fail);
            BountyMissions.CleanupSite(contract);
        }
        public void Check(BountyContract contract)
        {
            if (contract==null||!contract.Open&&!contract.HasAwayPawns&&!contract.HasCargo&&contract.refundPending<=0) return;
            if(contract.offer.rules>0){BountyOperations.Check(this,contract);return;}
            if (contract.quest!=null&&contract.quest.Historical)
            { contract.state=BountyState.Abandoned; contract.quest.description=BountyMissions.Description(contract); BountyMissions.CleanupSite(contract); return; }
            if (contract.state==BountyState.Active&&Find.TickManager.TicksGame>=contract.deadline)
            {
                contract.state=BountyState.Failed;
                if (contract.quest!=null&&!contract.quest.Historical) contract.quest.End(QuestEndOutcome.Fail);
                BountyMissions.CleanupSite(contract);
            }
            contract.ObserveDeaths();
            if (contract.quest!=null) contract.quest.description=BountyMissions.Description(contract);
        }
        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame%250!=0) return;
            foreach (BountyContract contract in contracts.ToArray()) Check(contract);
        }
        public override void ExposeData()
        {
            ExposeOperations();
            Scribe_Values.Look(ref offerDay,"ninjaBountyOfferDay",-1);
            Scribe_Values.Look(ref paidRefresh, "ninjaBountyPaidRefresh");
            Scribe_Values.Look(ref pool145Day,"ninjaBountyPool145Day",-1);
            Scribe_Values.Look(ref catalogRevision,"ninjaBountyCatalogRevision",0);
            Scribe_Values.Look(ref nextId,"ninjaBountyNextId",1);
            Scribe_Collections.Look(ref offers,"ninjaBountyOffers",LookMode.Deep);
            Scribe_Collections.Look(ref contracts,"ninjaBountyContracts",LookMode.Deep);
            if (Scribe.mode==LoadSaveMode.PostLoadInit)
            { offers??=new List<BountyOffer>(); contracts??=new List<BountyContract>();foreach(var p in progress)MigrateMidProgress(p); nextId=Math.Max(1,nextId); if(catalogRevision<4){offerDay=-1;catalogRevision=4;} }
        }
    }
}
