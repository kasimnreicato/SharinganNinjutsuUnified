using System;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public sealed partial class BountyContract
    {
        public bool rescueRetired;
        private void ExposeSettlement()=>Scribe_Values.Look(ref rescueRetired,"rescueRetired140");
    }
    public static class BountySettlement
    {
        // A task keeps its gross advertised reward. Fees are applied once, at delivery.
        public static int ColonyShare(int gross)=>(int)(Math.Max(0,(long)gross)*80/100);
        public static int WageShare(int gross)=>Math.Max(0,gross)-ColonyShare(gross);
        public static int BoardShare(int gross)=>0;
        private static int BaseGross(BountyOffer offer,string grade=null)=>offer==null?0:
            Math.Max(0,offer.rules>0?BountyOperations.RewardCount(offer.reward,grade):offer.reward);
        // Apply the balance bonus when quoting/settling, never by mutating saved
        // offers. Existing unclaimed tasks receive it once; deposits do not.
        public static int RankBonus(BountyOffer offer,int count)=>(int)Math.Min(int.MaxValue,
            Math.Max(0,(long)count)*(offer!=null&&offer.rank>=0&&offer.rank<=3?2:1));
        public static int CashGross(int evaluatedGross)=>CashGross(evaluatedGross,null);
        public static int CashGross(int evaluatedGross,BountyOffer offer)=>RankBonus(offer,
            (int)Math.Min(int.MaxValue,2L*NinjaResearch156.GrossBonus(evaluatedGross)));
        public static int Gross(BountyOffer offer,string grade=null)=>CashGross(BaseGross(offer,grade),offer);
        public static int Gross(BountyContract contract)=>CashGross(BountyEvaluation.UsesScore(contract)?
            BountyEvaluation.Scaled(contract.offer.reward,BountyEvaluation.Ratio(contract)):BaseGross(contract?.offer,contract?.grade),contract?.offer);
        public static int OfferItemCount(BountyOffer offer, BountySupply item) =>
            BasicGenjutsu.IsScroll(item.def) ? item.count : RankBonus(offer, item.count);

        public static int RewardCount(BountyContract contract, BountySupply item) =>
            BasicGenjutsu.IsScroll(item.def) ? item.count : RewardCount(contract, item.count);

        public static int RewardCount(BountyContract contract,int count)=>RankBonus(contract?.offer,BountyEvaluation.UsesScore(contract)?
            BountyEvaluation.Scaled(count,BountyEvaluation.Ratio(contract)):BountyOperations.RewardCount(count,contract?.grade));
        public static string Breakdown(BountyContract contract)
        {
            int gross=Gross(contract);
            return "NBC_CommissionBreakdown".Translate(gross,WageShare(gross),BoardShare(gross),ColonyShare(gross)).ToString();
        }
        public static string OfferText(BountyOffer offer)=>BountyPresentation.Reward(offer);
        public static string Breakdown(BountyOffer offer,string grade=null)
        {
            int gross=Gross(offer,grade);
            return "NBC_CommissionBreakdown".Translate(gross,WageShare(gross),BoardShare(gross),ColonyShare(gross)).ToString();
        }
        // Keep Rescue's enum ordinal and old classes so existing saves still deserialize.
        public static bool IsRetired(BountyOffer offer)=>offer?.task==BountyTask.Rescue;
        public static bool Retire(BountyContract contract)
        {
            if(contract?.Open!=true||!IsRetired(contract.offer))return false;
            contract.rescueRetired=true;
            contract.state=BountyState.Abandoned; // Close before native quest cleanup can apply a failure penalty.
            contract.refundPending=(int)Math.Min(int.MaxValue,Math.Max(0,(long)contract.refundPending)+Math.Max(0,contract.depositPaid));
            contract.depositPaid=0;
            if(contract.HasAwayPawns)BountyAway.Return(contract);
            if(contract.quest!=null)
            {
                contract.quest.description=BountyOperations.Description(contract);
                if(!contract.quest.Historical)contract.quest.End(QuestEndOutcome.Unknown,false,false);
            }
            BountyMissions.CleanupSite(contract);
            return true;
        }
    }
}
