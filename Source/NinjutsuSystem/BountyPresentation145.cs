using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public sealed partial class BountyContract
    {
        public bool trainingRewarded;
        private void ExposeTraining()=>Scribe_Values.Look(ref trainingRewarded,"bountyTrainingRewarded145");
    }
    public static class BountyTraining
    {
        public static float Experience(BountyOffer offer) =>
            BountySettlement.RankBonus(offer, new[] { 200, 500, 1000, 2000, 4000 }[Math.Max(0, Math.Min(4, offer?.rank ?? 0))]) / 500f;
        public static void Award(BountyContract c)
        {
            if(c?.state!=BountyState.Claimed||c.trainingRewarded)return;
            // Latch before native learning: reentrant callbacks or a partial third-party failure cannot duplicate XP.
            c.trainingRewarded=true;
            int honor = ClanHonors.Reward(c.offer);
            var issuer = honor > 0 ? BountyOperations.Issuer(c.offer) : null;
            foreach(var pawn in c.squad.Where(p=>p?.RaceProps?.Humanlike==true&&!p.Dead&&!CloneTacticsPolicy.IsClone(p)).Distinct())
            {
                try
                {
                    ChakraUtility.Comp(pawn)?.AddNinjutsuTraining(Experience(c.offer));
                }
                catch(Exception e){Log.Warning("[NinjutsuSystem] Bounty training reward unavailable: "+e.Message);}
                if (issuer != null)
                {
                    try { ClanHonors.Award(pawn, issuer, honor); }
                    catch (Exception e) { Log.Warning("[NinjutsuSystem] Clan honor reward unavailable: " + e.Message); }
                }
            }
        }
    }
    public static class BountyPresentation
    {
        private static string T(string key,params NamedArgument[] args)=>key.Translate(args).ToString();
        private static string Items(IEnumerable<BountySupply> items)=>string.Join("、",items.Where(x=>x?.def!=null&&x.count>0).Select(x=>x.def.LabelCap+" ×"+x.count));
        public static string Objective(BountyOffer o)
        {
            string text=BountyAway.IsTask(o)?T("NR_AwayObjective156",(NinjaResearch156.AwayTicks(o)/60000f).ToString("0.##")):
                o.kind==BountyKind.Supply?T("NBC_Deliver145"):T("NBC_KillObjective145",o.enemies);
            if(o.task==BountyTask.Delivery||o.rules==0&&o.kind==BountyKind.Supply)text+="\n"+T("NBC_Cargo145",Items(o.Requirements));
            return text;
        }
        public static string Reward(BountyOffer o)
        {
            string text=T("NBC_NetPay145",BountySettlement.ColonyShare(BountySettlement.Gross(o)));
            string items=Items(o.rewardItems.Where(x=>x?.def!=null).Select(x=>new BountySupply(x.def,BountySettlement.OfferItemCount(o,x))));
            if (items.Length != 0) text += " · " + items;
            string honor = ClanHonors.RewardText(o);
            return honor == null ? text : text + " · " + honor;
        }
        private static string Terms(BountyOffer o)
        {
            var terms=new List<string>();
            if(o.deposit>0)terms.Add(T("NBC_Deposit145",o.deposit));
            if(o.MinimumNinjas>0)terms.Add(T("NBC_MinNinjas145",o.MinimumNinjas));
            return string.Join(" · ",terms);
        }
        public static string DispatchTerms(BountyOffer o)
        {string terms=Terms(o);return Objective(o)+(terms.Length==0?"":"\n"+terms);}
        public static string List(BountyOffer o)=>o.Title+" ["+BountyOperations.FactionLabel(o)+"]\n"+
            T("NBC_RequiredScore144",o.RequiredScore)+" · "+(BountyAway.IsTask(o)?T("NR_AwayShort156",(NinjaResearch156.AwayTicks(o)/60000f).ToString("0.##")):T("NBC_KillObjective145",o.enemies))+"\n"+Reward(o);
        public static string Offer(BountyOffer o)
        {
            var lines=new List<string>{T("NBC_Issuer",BountyOperations.FactionLabel(o)),Objective(o)};
            string intel=BountyIntel156.Summary(o);if(intel!=null)lines.Add(intel);
            if(o.rules>0)lines.Add(T("NBC_RequiredScore144",o.RequiredScore));
            lines.Add(Reward(o));lines.Add(T("NBC_ControlXp145",BountyTraining.Experience(o)));
            string terms=Terms(o);if(terms.Length>0)lines.Add(terms);
            lines.Add(T("NBC_Duration",o.durationDays));
            return string.Join("\n",lines);
        }
        public static string Contract(BountyContract c)
        {
            if(c.rescueRetired)return c.refundPending>0?T("NBC_RetiredShort145",c.refundPending):T("NBC_RescueRetired");
            var o=c.offer;var lines=new List<string>();if(!o.clan.NullOrEmpty())lines.Add(T("NBC_Issuer",BountyOperations.FactionLabel(o)));
            if(c.state==BountyState.Active&&BountyAway.IsTask(o))lines.Add(BountyAway.Status(c));
            else lines.Add(T("NBC_State_"+c.state));
            if(c.state==BountyState.Active&&!BountyAway.IsTask(o))lines.Add(o.kind==BountyKind.Supply?Objective(o):T("NBC_TargetProgress",c.KilledCount,o.enemies));
            string intel=BountyIntel156.Summary(o,c.rosterSealed?c.targets:null);if(intel!=null)lines.Add(intel);
            if(c.squad.Count>0)lines.Add(T("NBC_SquadNames",string.Join("、",c.squad.Where(p=>p!=null).Select(p=>p.LabelShortCap.ToString()))));
            if(BountyEvaluation.UsesScore(c))lines.Add(T("NBC_ScoreLine145",BountyEvaluation.FinalScore(c).ToString("0.0"),o.RequiredScore));
            lines.Add(T("NBC_NetPay145",BountySettlement.ColonyShare(BountySettlement.Gross(c))));
            string items=Items(o.rewardItems.Where(x=>x.def!=null).Select(x=>new BountySupply(x.def,BountySettlement.RewardCount(c,x))));
            if(items.Length>0)lines.Add(T("NBC_Materials145",items));
            lines.Add(T("NBC_ControlXp145",BountyTraining.Experience(o)));
            string honor = ClanHonors.RewardText(o);
            if (honor != null) lines.Add(honor);
            if(c.depositPaid>0)lines.Add(T("NBC_DepositReturn145",c.depositPaid));
            if(c.state==BountyState.Active&&(!BountyAway.IsTask(o)||c.awayReturnAt<0))lines.Add(T("NBC_Deadline",Math.Max(0,c.deadline-BountyOperations.Now).ToStringTicksToPeriod()));
            return string.Join("\n",lines);
        }
        public static string PendingReason(BountyContract c)=>BountyAway.IsTask(c.offer)?"NBC_WaitReturn145":"NBC_TargetsPending145";
        public static string ClaimBlock(BountyContract c)=>!c.Open?"NBC_Expired":
            c.state!=BountyState.Ready&&(c.offer.rules>0||c.offer.kind==BountyKind.Combat)?PendingReason(c):null;
        public static string ClaimLabel(BountyContract c)=>((c.offer.rules==0&&c.offer.kind==BountyKind.Supply)?"NBC_Submit":
            c.state==BountyState.Active&&BountyAway.IsTask(c.offer)?"NBC_ClaimAfterReturn145":"NBC_Claim").Translate().ToString();
    }
}
