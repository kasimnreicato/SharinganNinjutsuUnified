using System;
using System.Linq;
using Verse;

namespace NinjutsuSystem
{
    public sealed partial class BountyOffer
    {
        public int requiredScore=-1;
        public int RequiredScore
        {
            get
            {
                if(requiredScore<0)requiredScore=BountyEvaluation.Requirement(this);
                return requiredScore;
            }
        }
        private void ExposeRequirement()=>Scribe_Values.Look(ref requiredScore,"requiredScore144",-1);
    }
    public static partial class BountyEvaluation
    {
        public static int Minimum(int rank)=>rank>=4?100:rank==3?60:rank==2?40:rank==1?20:0;
        public static int Maximum(int rank)=>rank>=4?400:rank==3?90:rank==2?60:rank==1?40:20;
        // Stable per offer, independent of UI opens, global random state and refresh ordering.
        public static int Requirement(BountyOffer offer)
        {
            if(offer==null||offer.rules<=0)return 0;
            string id=offer.id??(offer.rank+":"+offer.task+":"+offer.clan+":"+offer.reward);
            uint hash=2166136261;
            unchecked{foreach(char c in id){hash^=c;hash*=16777619;}}
            int min=Minimum(offer.rank),max=Maximum(offer.rank);
            return min+(int)(hash%(uint)(max-min+1));
        }
        public static bool UsesScore(BountyContract c)=>c?.offer?.rules>0&&c.evaluationRules>=1;
        public static double Ratio(float score,int required)
        {
            if(float.IsNaN(score)||score<0)return 0;
            double exact=Math.Round((double)score,1,MidpointRounding.AwayFromZero);
            return required<=0?1:Math.Min(1,Math.Max(0,exact)/required);
        }
        public static double Ratio(BountyContract c)=>Ratio(FinalScore(c),c.offer.RequiredScore);
        public static int Scaled(int count,double ratio)=>double.IsNaN(ratio)?0:(int)Math.Floor(Math.Max(0,(double)count)*Math.Max(0,Math.Min(1,(double)ratio))+0.000001d);
        public static string Result(BountyContract c)=>"NBC_ScoreResult144".Translate(c.offer.RequiredScore,c.evaluationScore.ToString("0.0"),
            FinalScore(c).ToString("0.0"),(Ratio(c)*100).ToString("0.#")).ToString();
    }
}
