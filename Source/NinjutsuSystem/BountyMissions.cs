using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.AI.Group;

namespace NinjutsuSystem
{
    public static class BountyMissions
    {
        public static bool TryCreateSite(Map home,BountyContract contract,out string reason)
        {
            reason=null;if(BountySettlement.IsRetired(contract?.offer)){reason="NBC_RescueRetired";return false;}
            try
            {
                if (!TileFinder.TryFindNewSiteTile(out var tile,home.Tile,2,7,false))
                { reason="NBC_NoSite"; return false; }
                SitePartDef part=DefDatabase<SitePartDef>.GetNamedSilentFail(contract.offer.rules>0&&contract.offer.enemies==0?"NS_NinjaBountyPeaceful":"NS_NinjaBountyCamp");
                WorldObjectDef def=DefDatabase<WorldObjectDef>.GetNamedSilentFail("NS_NinjaBountySite");
                if (part==null||def==null) { reason="NBC_AcceptFailed"; return false; }
                // The board already supplies its own quest text; no QuestGen text-resolution context is active here.
                var site=(BountySite)SiteMaker.MakeSite(
                    new[] { new SitePartDefWithParams(part,new SitePartParams { points=0,threatPoints=0 }) },
                    tile,contract.offer.rules>0&&contract.offer.enemies==0?Faction.OfAncients:Faction.OfAncientsHostile,worldObjectDef:def);
                contract.site=site; site.contractId=contract.id;
                Find.WorldObjects.Add(site);
                return true;
            }
            catch (Exception error)
            {
                if (contract.site!=null&&!contract.site.Destroyed&&!contract.site.HasMap) contract.site.Destroy();
                Log.Warning("[NinjutsuSystem] Bounty site unavailable: "+error.Message);
                reason="NBC_NoSite"; return false;
            }
        }
        public static Quest CreateQuest(BountyContract contract)
        {
            Quest quest=Quest.MakeRaw();
            quest.root=DefDatabase<QuestScriptDef>.GetNamed("NS_NinjaBounty");
            quest.name=contract.offer.Title;
            quest.description=Description(contract);
            quest.AddPart(new QuestPart_NinjaBounty { contractId=contract.id,inSignalEnable=quest.InitiateSignal,
                signalListenMode=QuestPart.SignalListenMode.OngoingOrNotYetAccepted });
            Find.QuestManager.Add(quest);
            return quest;
        }
        public static string Description(BountyContract contract)=>BountyPresentation.Contract(contract);
        public static void CleanupSite(BountyContract contract)
        {
            BountySite site=contract?.site;
            // Never remove an occupied map or its player pawns. Native cleanup removes it after they leave.
            if (site!=null&&!site.Destroyed&&!site.HasMap) site.Destroy();
        }
        public static bool PrepareNinja(Pawn pawn,string clan,int rank)
        {
            try
            {
                Type service=Type.GetType("SharinganCybernetics.NinjaClanService, SharinganCybernetics",false);
                MethodInfo prepare=service?.GetMethod("PrepareCombatPawn",BindingFlags.Public|BindingFlags.Static);
                if (prepare!=null) { prepare.Invoke(null,new object[] { pawn,clan,rank }); return true; }
            }
            catch (Exception error) { Log.Warning("[NinjutsuSystem] Bounty ninja preparation fallback: "+error.Message); }
            return false;
        }
    }

    // This root anchors raw bounty quests for native display and save loading.
    public sealed class QuestNode_Root_NinjaBounty : QuestNode
    {
        protected override bool TestRunInt(Slate slate) => false;
        protected override void RunInt() { }
    }

    public sealed class QuestPart_NinjaBounty : QuestPartActivable
    {
        public string contractId;
        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                var contract=GameComponent_NinjaBounties.Current?.FindContract(contractId);
                BountySite site=contract?.site;
                if (contract?.offer?.HasSite==true&&site!=null&&!site.Destroyed) yield return site;
                if(contract?.offer?.rules>0)
                {
                    foreach(var pawn in contract.protectedPawns.Where(p=>p?.Spawned==true))yield return pawn;
                    if(site?.HasMap==true&&contract.exitCell.IsValid&&(contract.offer.task==BountyTask.Escort||contract.offer.task==BountyTask.Rescue))
                        yield return new GlobalTargetInfo(contract.exitCell,site.Map);
                }
            }
        }
        public override void QuestPartTick()
        {
            if (Find.TickManager.TicksGame%250==0&&quest.State==QuestState.Ongoing)
                GameComponent_NinjaBounties.Current?.Check(GameComponent_NinjaBounties.Current.FindContract(contractId));
        }
        public override void Notify_PawnKilled(Pawn pawn,DamageInfo? dinfo)
        {
            if (quest.State!=QuestState.Ongoing) return;
            BountyContract contract=GameComponent_NinjaBounties.Current?.FindContract(contractId);
            if (contract?.targets.Contains(pawn)==true) GameComponent_NinjaBounties.Current.Check(contract);
        }
        public override void Cleanup()
        {
            base.Cleanup();
            BountyContract contract=GameComponent_NinjaBounties.Current?.FindContract(contractId);
            if(contract?.Open==true&&contract.offer.rules>0)BountyOperations.Fail(GameComponent_NinjaBounties.Current,contract,BountyState.Abandoned);
            if (contract?.Open==true) contract.state=BountyState.Abandoned;
            if (contract?.quest!=null) contract.quest.description=BountyMissions.Description(contract);
            BountyMissions.CleanupSite(contract);
        }
        public override void ExposeData()
        { base.ExposeData(); Scribe_Values.Look(ref contractId,"ninjaBountyContract"); }
    }

    public sealed class BountySite : Site
    {
        public string contractId;
        private bool generated;
        public override void ExposeData()
        { base.ExposeData(); Scribe_Values.Look(ref contractId,"ninjaBountyContract"); Scribe_Values.Look(ref generated,"ninjaBountyGenerated"); }
        public override string GetInspectString()
        {
            string text = base.GetInspectString();
            var c = GameComponent_NinjaBounties.Current?.FindContract(contractId);
            if (BountySquadEntry149.IsKillTask(c?.offer) && c.squad?.Count > 0)
                text += "\n" + "NBC_EntryAssigned149".Translate(BountySquadEntry149.Names(c.squad));
            return text;
        }
        public override void PostMapGenerate()
        {
            base.PostMapGenerate();
            BountyContract contract=GameComponent_NinjaBounties.Current?.FindContract(contractId);
            if(BountySettlement.IsRetired(contract?.offer)){BountySettlement.Retire(contract);return;}
            if (generated||contract?.state!=BountyState.Active) return;
            generated=true; // A partial failed generation is never retried as another roster.
            try
            {
                if(BountyAway.IsTask(contract.offer))return;
                if(contract.offer.rules>0){BountyFieldOperations.Generate(contract,Map);return;}
                PawnKindDef kind=DefDatabase<PawnKindDef>.GetNamedSilentFail(contract.offer.rank>=3?"Mercenary_Slasher":"Pirate")
                    ??DefDatabase<PawnKindDef>.GetNamed("Drifter");
                var pawns=new List<Pawn>();
                for (int i=0;i<contract.offer.enemies;i++)
                {
                    if (!CellFinder.TryFindRandomCellNear(Map.Center,Map,30,
                        c=>c.Standable(Map)&&c.GetFirstPawn(Map)==null,out IntVec3 cell)) throw new InvalidOperationException("No bounty spawn cell.");
                    Pawn pawn=PawnGenerator.GeneratePawn(kind,Faction.OfAncientsHostile);
                    // PawnGenerator supplies a personal name; renegade is a role, never a person name.
                    if (!BountyMissions.PrepareNinja(pawn,contract.offer.clan,contract.offer.rank>=3?1:0))
                    {
                        NinjaOriginUtility.Prepare(pawn,120+contract.offer.rank*100,4+contract.offer.rank*2,5,true);
                        (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjaRaiders>(Verse.Current.Game))?.Register(pawn);
                    }
                    BountyIntel156.Apply(contract.offer,pawn,i);
                    GenSpawn.Spawn(pawn,cell,Map,Rot4.South,WipeMode.VanishOrMoveAside);
                    contract.targets.Add(pawn); contract.targetIds.Add(pawn.ThingID); pawns.Add(pawn);
                }
                contract.rosterSealed=contract.targets.Count==contract.offer.enemies;
                LordMaker.MakeNewLord(Faction.OfAncientsHostile,new LordJob_DefendPoint(Map.Center),Map,pawns);
            }
            catch (Exception error)
            {
                contract.refundPending=contract.depositPaid;
                contract.state=BountyState.Failed;
                if (contract.quest!=null) contract.quest.description=BountyMissions.Description(contract);
                if (contract.quest!=null&&!contract.quest.Historical) contract.quest.End(QuestEndOutcome.Fail);
                Log.Error("[NinjutsuSystem] Bounty encounter generation failed: "+error);
            }
        }
        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
        {
            bool remove=base.ShouldRemoveMapNow(out alsoRemoveWorldObject);
            BountyContract contract=GameComponent_NinjaBounties.Current?.FindContract(contractId);
            // At most three active missions. Preserve their actual roster/map when the party retreats.
            if (contract?.state==BountyState.Active&&contract.offer.HasSite)
            { alsoRemoveWorldObject=false; return false; }
            return remove;
        }
    }
}
