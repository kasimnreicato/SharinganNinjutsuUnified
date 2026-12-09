using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;
using UnityEngine;

namespace NinjutsuSystem
{
    public sealed class Building_BountyBoard : Building
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos()) yield return gizmo;
            if (Faction!=RimWorld.Faction.OfPlayer) yield break;
            yield return BountyHandIn156.Command(this);
            yield return new Command_Action { icon=ContentFinder<Texture2D>.Get("UI/Bounty/ClanCall"),defaultLabel="NSTI_Title224".Translate(),defaultDesc="NSTI_Help224".Translate(TailedBeastIntel224.Price),action=()=>TailedBeastIntel224.Open(this) };
            yield return new Command_Action { icon=ContentFinder<Texture2D>.Get("UI/Bounty/BountyOffers"),defaultLabel="NBC_Offers".Translate(),defaultDesc="NBC_OffersDesc".Translate(),action=()=>BountyBoardUI.Offers(this) };
            yield return new Command_Action { icon=ContentFinder<Texture2D>.Get("UI/Bounty/BountyContracts"),defaultLabel="NBC_Contracts".Translate(),defaultDesc="NBC_ContractsDesc".Translate(),action=()=>BountyBoardUI.Contracts(this) };
            yield return new Command_Action { icon=ContentFinder<Texture2D>.Get("UI/Bounty/ClanCall"),defaultLabel="NBC_Publish".Translate(),defaultDesc="NBC_PublishDesc".Translate(),action=()=>BountyBoardUI.Support(this) };
            yield return new Command_Action { icon=ContentFinder<Texture2D>.Get("UI/Bounty/ClanCall"),defaultLabel="NBC_CallTraders".Translate(),defaultDesc="NBC_CallTradersDesc".Translate(),action=()=>BountyBoardUI.Traders(this) };
            yield return new Command_Action { icon=ContentFinder<Texture2D>.Get("UI/Bounty/ClanCall"),defaultLabel="NCC_Title195".Translate(),defaultDesc="NCC_OpenHelp195".Translate(),action=()=>BountyBoardUI.Clans(this) };
        }
    }
    public static class BountyBoardUI
    {
        public static void Clans(Building board)
        {
            if(!Valid(board))return;
            var method=Type.GetType("SharinganCybernetics.ClanDirectory195, SharinganCybernetics",false)?.GetMethod("Open",BindingFlags.Public|BindingFlags.Static);
            if(method!=null)method.Invoke(null,new object[]{board});else Result(false,"NBC_ServiceUnavailable");
        }
        private static DiaOption Back(Action action) => new DiaOption("GoBack".Translate()) { action=action,resolveTree=true };
        private static DiaOption Close() => new DiaOption("Close".Translate()) { resolveTree=true };
        private static void Show(DiaNode node,string title) => Find.WindowStack.Add(new Dialog_NodeTree(node,title:title));
        private static bool Valid(Building board) => GameComponent_NinjaBounties.ValidBoard(board)&&GameComponent_NinjaBounties.Current!=null;
        private static void Result(bool ok,string reason)
        { Messages.Message((ok?"NBC_Success":reason??"NBC_AcceptFailed").Translate(),ok?MessageTypeDefOf.PositiveEvent:MessageTypeDefOf.RejectInput,false); }
        public static void Offers(Building board)
        {
            if (!Valid(board)) return;
            Find.WindowStack.Add(new Dialog_BountyOffers(board));
        }
        public static void Offer(Building board,BountyOffer offer)
        {
            if (!Valid(board)) return;
            var node=new DiaNode(BountyPresentation.Offer(offer));
            node.options.Add(new DiaOption("NBC_Accept".Translate()) { resolveTree=true,action=()=>
                { if(offer.rules>0){Find.WindowStack.Add(new Dialog_BountyDispatch(board,offer));return;}bool ok=GameComponent_NinjaBounties.Current.Accept(board,offer.id,out string reason); Result(ok,reason); } });
            node.options.Add(Back(()=>Offers(board))); Show(node,offer.Title);
        }
        public static void Contracts(Building board)
        {
            if (!Valid(board)) return;
            var ledger=GameComponent_NinjaBounties.Current;
            var node=new DiaNode("NBC_ContractsIntro".Translate(ledger.OpenCount,ledger.MaxOpenCount));
            foreach (BountyContract contract in ledger.contracts.Where(c=>c.Open).ToArray())
            {
                ledger.Check(contract);
                if (!contract.Open) continue;
                node.options.Add(new DiaOption(contract.offer.Title+" — "+("NBC_State_"+contract.state).Translate())
                    { resolveTree=true,action=()=>Contract(board,contract.id) });
            }
            node.options.Add(Close()); Show(node,"NBC_Contracts".Translate());
        }
        private static void Contract(Building board,string id)
        {
            if (!Valid(board)) return;
            var ledger=GameComponent_NinjaBounties.Current; var contract=ledger.FindContract(id);
            if (contract?.Open!=true) return;
            ledger.Check(contract);
            var node=new DiaNode(BountyMissions.Description(contract));
            var claim=new DiaOption(BountyPresentation.ClaimLabel(contract))
                { resolveTree=true,action=()=>{ bool ok=ledger.Claim(board,id,out string reason); Result(ok,reason); } };
            string claimReason=BountyPresentation.ClaimBlock(contract);
            if(claimReason!=null)claim.Disable(claimReason.Translate());
            node.options.Add(claim);
            if (contract.offer.HasSite&&contract.site!=null&&!contract.site.Destroyed)
                node.options.Add(new DiaOption("NBC_ViewSite".Translate()) { resolveTree=true,action=()=>CameraJumper.TryJump(contract.site) });
            node.options.Add(new DiaOption("NBC_Abandon".Translate()) { resolveTree=true,action=()=>
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation((contract.offer.rules>0?"NBC_AbandonOperation".Translate(contract.depositPaid):"NBC_AbandonConfirm".Translate()),()=>ledger.Abandon(id))) });
            node.options.Add(Back(()=>Contracts(board))); Show(node,contract.offer.Title);
        }
        public static void Support(Building board)
        {
            if(!Valid(board))return;
            try
            {
                var service=Type.GetType("SharinganCybernetics.NinjaSupportService, SharinganCybernetics",false);
                var open=service?.GetMethod("Open",BindingFlags.Public|BindingFlags.Static);
                if(open==null){Result(false,"NBC_ServiceUnavailable");return;}open.Invoke(null,new object[]{board});
            }
            catch(Exception e){Log.Warning("[NinjutsuSystem] Support menu failed: "+e.Message);Result(false,"NBC_ServiceUnavailable");}
        }
        public static void Traders(Building board)
        {
            if (!Valid(board)) return;
            var node=new DiaNode("NBC_CallTradersDesc".Translate());
            foreach (Faction faction in Find.FactionManager.AllFactionsListForReading.Where(f=>!f.defeated&&IsNinjaFaction(f)))
            {
                var option=new DiaOption(faction.Name) { resolveTree=true,action=()=>CallTrader(board,faction) };
                if(faction.HostileTo(RimWorld.Faction.OfPlayer))option.Disable("NBC_HostileFaction".Translate());
                node.options.Add(option);
            }
            node.options.Add(Close()); Show(node,"NBC_CallTraders".Translate());
        }
        private static bool IsNinjaFaction(Faction faction)
        {
            if(BountyCatalog.Clans.Contains(faction.def.defName))return true;
            return faction.def.modExtensions?.Any(e=>e.GetType().FullName=="SharinganCybernetics.NinjaClanFactionExtension")==true;
        }
        public static void Trade(Building board)
        {
            if (!Valid(board)) return;
            try
            {
                Type service=Type.GetType("SharinganCybernetics.NinjaClanService, SharinganCybernetics",false);
                MethodInfo method=service?.GetMethod("OpenTradeMenu",BindingFlags.Public|BindingFlags.Static);
                if (method==null) { Result(false,"NBC_ServiceUnavailable"); return; }
                method.Invoke(null,new object[] { board });
            }
            catch (Exception error)
            { Log.Error("[NinjutsuSystem] Clan trade menu failed: "+error); Result(false,"NBC_ServiceUnavailable"); }
        }
        private static void CallTrader(Building board,Faction faction)
        {
            if (!Valid(board)) return;
            try
            {
                Type service=Type.GetType("SharinganCybernetics.NinjaClanService, SharinganCybernetics",false);
                MethodInfo method=service?.GetMethod("CallTraders",BindingFlags.Public|BindingFlags.Static);
                if (method==null) { Result(false,"NBC_ServiceUnavailable"); return; }
                method.Invoke(null,new object[] { board,faction });
            }
            catch (Exception error)
            { Log.Error("[NinjutsuSystem] Clan trader request failed: "+error); Result(false,"NBC_ServiceUnavailable"); }
        }
    }
}
