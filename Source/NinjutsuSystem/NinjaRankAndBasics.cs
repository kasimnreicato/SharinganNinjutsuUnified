using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public enum NinjaRank{Student,Genin,Chunin,Jonin,Kage}
    public enum NinjutsuGrade{D,C,B,A,S}
    public static class NinjaRankUtility
    {
        private static readonly Dictionary<string,NinjutsuGrade> Grades=new Dictionary<string,NinjutsuGrade>
        {
            {"NS_WaterWalking",NinjutsuGrade.D},{"NS_Transformation",NinjutsuGrade.D},{"NS_BodyFlicker",NinjutsuGrade.D},
            {"NS_GreatFireball",NinjutsuGrade.C},{"NS_WaterBullet",NinjutsuGrade.C},{"NS_PhoenixFire",NinjutsuGrade.C},{"NS_EarthBullet",NinjutsuGrade.C},{"NS_WindBreakthrough",NinjutsuGrade.C},{"NS_GroundLightning",NinjutsuGrade.C},
            {"NS_WaterClone",NinjutsuGrade.C},{"NS_ShadowClone",NinjutsuGrade.B},{"NS_WaterWall",NinjutsuGrade.B},{"NS_Swamp",NinjutsuGrade.B},{"NS_EarthWall",NinjutsuGrade.B},{"NS_GreatFireAnnihilation",NinjutsuGrade.B},
            {"NS_MysticalPalm",NinjutsuGrade.A},{"NS_Rasengan",NinjutsuGrade.A},{"NS_OdamaRasengan",NinjutsuGrade.A},{"NS_MultiShadowClone",NinjutsuGrade.A},{"NS_Chidori",NinjutsuGrade.A},{"NS_WaterShockwave",NinjutsuGrade.A},{"NS_LightningChakraMode",NinjutsuGrade.A},
            {"NS_Rasenshuriken",NinjutsuGrade.S},{"NS_EightGates",NinjutsuGrade.S},{"NS_SageMode",NinjutsuGrade.S},{"NS_EdoTensei",NinjutsuGrade.S},
            {"SC_FlyingRaijinMark",NinjutsuGrade.S},{"SC_FlyingRaijinBlink",NinjutsuGrade.S}
        };
        // Retain the former rank ABI for old saves and dependent assemblies.
        // Rank no longer affects capacity, learning or promotion.
        public static string Label(NinjaRank rank)=>NinjutsuSystem.NinjaLocalization.T("NAR_97F50710FF8A");
        public static float CapacityMultiplier(NinjaRank rank)=>1f;
        public static NinjutsuGrade Grade(string defName)=>string.IsNullOrEmpty(defName)?NinjutsuGrade.C:
            Mokuton.Art(defName)?.grade??FiveElementCatalog.Get(defName)?.Grade??(Grades.TryGetValue(defName,out NinjutsuGrade grade)?grade:NinjutsuGrade.C);
        public static NinjutsuGrade MaximumGrade(NinjaRank rank)=>NinjutsuGrade.S;

        public static int RequiredProficiency(NinjutsuGrade grade)
        {
            switch(grade)
            {
                case NinjutsuGrade.C:return 4;
                case NinjutsuGrade.B:return 8;
                case NinjutsuGrade.A:return 12;
                case NinjutsuGrade.S:return 16;
                default:return 0;
            }
        }
        public static int RequiredKnowledge(NinjutsuGrade grade)
        {
            switch(grade)
            {
                case NinjutsuGrade.C:return 2;
                case NinjutsuGrade.B:return 4;
                case NinjutsuGrade.A:return 7;
                case NinjutsuGrade.S:return 10;
                default:return 0;
            }
        }
        public static bool MeetsSkillRequirement(Pawn pawn,NinjutsuGrade grade)=>
            pawn!=null&&NinjaAttributes.NinjutsuLevel(pawn)>=RequiredProficiency(grade)&&
            NinjaAttributes.Knowledge(pawn)>=RequiredKnowledge(grade);
        public static NinjutsuGrade MaximumGrade(Pawn pawn)
        {
            for(int grade=(int)NinjutsuGrade.S;grade>(int)NinjutsuGrade.D;grade--)
                if(MeetsSkillRequirement(pawn,(NinjutsuGrade)grade))return (NinjutsuGrade)grade;
            return NinjutsuGrade.D;
        }
        public static string SkillRequirement(Pawn pawn,NinjutsuGrade grade)=>
            NinjutsuSystem.NinjaLocalization.T("NAR_69AEE285D6F6", grade, RequiredProficiency(grade), RequiredKnowledge(grade))+
            NinjutsuSystem.NinjaLocalization.T("NAR_DF17D765DE01", NinjaAttributes.NinjutsuLevel(pawn), NinjaAttributes.Knowledge(pawn));
        public static string SkillRequirement(Pawn pawn, string ability)
        {
            if (ChakraAffinityUtility.IsTaijutsu(ability))
                return TaijutsuUtility.LearningRequirement(pawn, ability);

            int knowledge = NinjaRules214.RequiredKnowledge(pawn, ability);
            int skill = NinjaRules214.RequiredProficiency(pawn, ability);
            if (BasicGenjutsu.IsTechnique(ability))
                return NinjaLocalization.T("NUI_GenjutsuRequirement", knowledge, skill,
                    NinjaAttributes.Knowledge(pawn), NinjaAttributes.GenjutsuLevel(pawn));

            string requirement = NinjaLocalization.T("NUI_NinjutsuRequirement", knowledge, skill,
                NinjaAttributes.Knowledge(pawn), NinjaAttributes.NinjutsuLevel(pawn));
            if (NatureUtility.TryNatureOf(ability, out ChakraNature nature))
                requirement += "\n" + NinjaLocalization.T("NUI_NatureRequirement", NatureUtility.Label(nature));
            return requirement;
        }
        public static bool IsNinjutsu(string ability)=>!string.IsNullOrEmpty(ability)&&
            (ability.StartsWith("NS_")||ability.StartsWith("SC_"))&&
            !ChakraAffinityUtility.IsTaijutsu(ability);

        public static bool TryGetPromotionGoals(NinjaRank rank,out NinjaRank next,out float days,out float masteryThreshold,out int masteryCount)
        {
            next=rank;days=0f;masteryThreshold=0f;masteryCount=0;
            return false;
        }
        public static bool MeetsPromotion(HediffComp_Chakra comp)=>false;
        public static string PromotionRequirement(HediffComp_Chakra comp)=>NinjutsuSystem.NinjaLocalization.T("NAR_573D47F2F1AA");
        public static void TryPromote(Pawn pawn,HediffComp_Chakra comp){ }
        public static bool CanLearn(Pawn pawn,string ability,out string reason)
        {
            if(ability==RemovedSlashingDance.Id){reason=NinjaLocalization.T("NS_RemovedTechnique");return false;}
            if(string.IsNullOrEmpty(ability)){reason=NinjutsuSystem.NinjaLocalization.T("NAR_6E437B197013");return false;}
            if(ChakraAffinityUtility.IsTaijutsu(ability))
            {
                bool allowed=pawn?.RaceProps?.Humanlike==true&&pawn.RaceProps.IsMechanoid==false;
                if (allowed && !TaijutsuUtility.MeetsLearningRequirement(pawn, ability))
                {
                    reason = TaijutsuUtility.LearningRequirement(pawn, ability);
                    return false;
                }
                reason=allowed?null:NinjaLocalization.T("NAR_EA71E4F5E9C2");
                return allowed;
            }
            if(Mokuton.Art(ability)!=null&&!Mokuton.Eligible(pawn,out reason))return false;
            var affinity=ChakraAffinityUtility.Ensure(pawn);
            if(affinity==null||affinity.HasNoChakra){reason=NinjutsuSystem.NinjaLocalization.T("NAR_68DEDC2CF049");return false;}
            if (NatureUtility.TryNatureOf(ability, out ChakraNature element) && !affinity.Knows(element))
            {
                reason = NinjaLocalization.T("NAR_C7B8DF0899C8", NatureUtility.Label(element));
                return false;
            }
            if(ChakraUtility.Comp(pawn)==null){reason=NinjutsuSystem.NinjaLocalization.T("NAR_EA5613245976");return false;}
            int skill = BasicGenjutsu.IsTechnique(ability) ? NinjaAttributes.GenjutsuLevel(pawn) : NinjaAttributes.NinjutsuLevel(pawn);
            if (skill < NinjaRules214.RequiredProficiency(pawn, ability) ||
                NinjaAttributes.Knowledge(pawn) < NinjaRules214.RequiredKnowledge(pawn, ability))
            {
                reason = SkillRequirement(pawn, ability);
                return false;
            }
            reason=null;
            return true;
        }
    }
}
