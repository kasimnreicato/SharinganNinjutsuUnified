using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public static class ChakraTrainingRules
    {
        public static float Progress(float points)=>Mathf.Max(0f,points)/(Mathf.Max(0f,points)+1000f);
        public static bool Applies(string id)=>!string.IsNullOrEmpty(id)&&id.StartsWith("NS_")&&!ChakraAffinityUtility.IsTaijutsu(id);
        public static float Seals(Pawn pawn)=>Progress(ChakraUtility.Comp(pawn)?.sealControl??0f);
        public static float Capacity(Pawn pawn)=>Progress(ChakraUtility.Comp(pawn)?.TrainedCapacity??0f);
        public static float Nature(Pawn pawn,ChakraNature nature)
        { var a=ChakraAffinityUtility.Get(pawn);return a==null||a.HasNoChakra||!a.Knows(nature)?0f:Progress(ChakraUtility.Comp(pawn)?.natureMastery??0f)*(a.primary==(int)nature?1f:.4f); }
        public static float ChargeFactor(Pawn pawn, string id) =>
            Applies(id) || NinjaAttributes.OrdinaryNinjutsu(id) ? 1f - .6f * Seals(pawn) : 1f;
        public static float CooldownFactor(Pawn pawn,string id)=>Applies(id)?1f-.4f*Seals(pawn):1f;
        public static float InterruptFactor(Pawn pawn)=>1f-.7f*Seals(pawn);
        public static float CostFactor(Pawn pawn,string id)=>Applies(id)?1f-.4f*Capacity(pawn):1f;
        public static float ExhaustionRecovery(Pawn pawn)=>1f+2f*Capacity(pawn);
        public static float RecoilFactor(Pawn pawn)=>1f-.5f*Capacity(pawn);
        public static float PowerFactor(Pawn pawn,ChakraNature nature)=>1f+Nature(pawn,nature);
        internal static float NeutralPowerFactor(Pawn pawn, string id) =>
            NinjaAttributes.OrdinaryNinjutsu(id) && !NatureUtility.TryNatureOf(id, out _)
                ? 1f + .4f * NinjaAttributes.NinjutsuProgress(pawn) : 1f;

        public static float RangeFactor(Pawn pawn, string id)
        {
            if (NatureUtility.TryNatureOf(id, out ChakraNature nature))
                return 1f + RangeBonus(pawn, nature);
            return NinjaAttributes.OrdinaryNinjutsu(id) ? 1f + .16f * NinjaAttributes.NinjutsuProgress(pawn) : 1f;
        }
        internal static float RangeBonus(Pawn pawn, ChakraNature nature) => .4f * Nature(pawn, nature);
        public static float CounterFactor(Pawn pawn,ChakraNature nature)=>1f+.3f*Nature(pawn,nature);
        public static float ResistanceBypass(Pawn pawn,ChakraNature nature)=>.5f*Nature(pawn,nature);
        public static float ArmorPenetration(Pawn pawn,ChakraNature nature)=>.3f*Nature(pawn,nature);
        public static float DurationFactor(Pawn pawn,ChakraNature nature)=>1f+.6f*Nature(pawn,nature);
        public static bool ComplexStable(Pawn pawn,string id)=>Applies(id)&&(ChakraUtility.Comp(pawn)?.sealControl??0f)>=3000f&&MasteryUtility.Value(pawn,id)>=.99999f&&NinjaRankUtility.Grade(id)>=NinjutsuGrade.A;
        public static bool Instant(Pawn pawn,string id,float baseSeconds)=>Applies(id)&&
            (ChakraUtility.Comp(pawn)?.sealControl??0f)>=2000f&&MasteryUtility.Value(pawn,id)>=.99999f&&
            NinjaRankUtility.Grade(id)<=NinjutsuGrade.C&&baseSeconds>0f&&baseSeconds<=1f;
        public static string BranchTooltip(Pawn pawn,int category)
        { return NinjaLocalization.T(category==4?"NCT_SealsHelp":category==5?"NCT_NatureHelp":category==DailyTraining.Genjutsu?"NUI_AttributeGenHelp":category==DailyTraining.Knowledge?"NUI_AttributeKenHelp":"NCT_CapacityHelp"); }
        public static string Summary(Pawn pawn) => Summary(pawn, includeTrainingValues: true);
        public static string Summary(Pawn pawn, bool includeTrainingValues)
        {
            var c=ChakraUtility.Comp(pawn);if(c==null)return "";
            ChakraNature n=c.Nature;
            string trainingValues = includeTrainingValues
                ? NinjaLocalization.T("NCT_Values",c.sealControl,c.TrainedCapacity,c.natureMastery)+"\n"
                : string.Empty;
            return trainingValues+
                NinjaLocalization.T("NCT_SealStats",(1f-ChargeFactor(pawn,"NS_Rasengan"))*100f,(1f-CooldownFactor(pawn,"NS_Rasengan"))*100f,(1f-InterruptFactor(pawn))*100f)+"\n"+
                NinjaLocalization.T("NCT_CapacityStats",c.TrainedCapacity,(1f-CostFactor(pawn,"NS_Rasengan"))*100f,ExhaustionRecovery(pawn))+"\n"+
                (c.LegacyChakraCapacity > 0 ? NinjaLocalization.T("NCT_LegacyCapacity", c.LegacyChakraCapacity) + "\n" : "") +
                NinjaLocalization.T("NCT_NatureStats",NatureUtility.Label(n),(PowerFactor(pawn,n)-1f)*100f,.4f*Nature(pawn,n)*100f,ArmorPenetration(pawn,n)*100f);
        }
    }
    [HarmonyPatch(typeof(Verb),"get_WarmupTime")]
    internal static class ChakraSealWarmup
    {
        private static void Postfix(Verb __instance,ref float __result)
        {
            if(!(__instance is Verb_CastAbility cast)||cast.Ability==null)return;
            string id=cast.Ability.def.defName;
            if(ChakraTrainingRules.Instant(cast.Ability.pawn,id,__instance.verbProps.warmupTime))__result=0f;
            else __result*=ChakraTrainingRules.ChargeFactor(cast.Ability.pawn,id)*NinjaRules214.SealWarmup(cast.Ability.pawn,id);
        }
    }
}
