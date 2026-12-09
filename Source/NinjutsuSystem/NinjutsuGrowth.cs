using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjutsuGrowth
    {
        private static readonly string[] Stages = { "NAR_9F4D8636B824", "NAR_F6D43C7F33B8", "NAR_F525B18AD3E8", "NAR_D19E25133FAB", "NAR_6E3AC3851FA0" };
        private static readonly float[] Powers = { 1f, 1.3f, 1.65f, 2.1f, 2.65f, 3.2f, 3.75f, 4.3f };
        private static readonly float[] Ranges = { .55f, .75f, 1f, 1.3f, 1.65f, 2f, 2.35f, 2.7f };
        public static int Stage(float mastery) => Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(mastery) * 4f + .00001f), 0, 4);
        public static int EffectStage(float mastery) => Mathf.Clamp(Mathf.FloorToInt(mastery*4f+.00001f),0,7);
        public static string Rank(float mastery) => NinjaLocalization.T(Stages[Stage(mastery)]);
        public static bool Taijutsu(string id) => TaijutsuUtility.IsSkill(id) || id == "SC_Asakujaku" || id == "SC_Hirudora";
        public static bool ChargeOnly(string id) => id == "NS_WaterClone" || id == "NS_ShadowClone" || id == "NS_MultiShadowClone" || id == "NS_Transformation" || id == "SC_WoodClone";
        public static bool Mental(string id) => id == "SC_SharinganGenjutsu" || id == "SC_SharinganGenjutsuDual" || id == "SC_HypnosisEye" || id == "SC_HypnosisEyeDual";
        public static bool Attack(string id) => Taijutsu(id) || (id == "NS_Rasengan" || id == "NS_OdamaRasengan") ||
            (NatureUtility.TryNatureOf(id, out _) && !ChargeOnly(id) && id != "NS_LightningChakraMode");
        public static bool Included(string id) => Attack(id) || ChargeOnly(id) || Mental(id) || SealingRules.IsSeal(id) ||
            id == "NS_BodyFlicker" || id == "NS_MysticalPalm" || id == "NS_SageMode" || Mokuton.Art(id)!=null;

        // Capacity is the permanent maximum, never the energy left after paying.
        // Beyond 1000 the square root gives slow, continuing growth.
        public static float CapacityProgress(float maximum) => float.IsNaN(maximum) || float.IsInfinity(maximum)
            ? 0f : maximum <= 1000f ? Mathf.Clamp01((maximum - 100f) / 900f)
            : 1f + .2f * Mathf.Sqrt((maximum - 1000f) / 1000f);
        public static float Capacity(Pawn pawn) => CapacityProgress(ChakraUtility.Comp(pawn)?.Maximum ?? 100f);
        public static float Power(float mastery, float capacity) => Powers[EffectStage(mastery)] * (1f + .6f * capacity);
        public static float Range(float mastery, float capacity) => Ranges[EffectStage(mastery)] * (1f + .6f * capacity);
        public static float Power(Pawn pawn, string id) => Attack(id)
            ? Power(NatureUtility.TryNatureOf(id,out var nature)&&nature==ChakraNature.Lightning
                ? NinjutsuCastLevel.Mastery(pawn,id) : BeastNinjutsuBoost.Mastery(pawn,id),
                Taijutsu(id) ? 0f : Capacity(pawn))*EdoBodyRules.DamageFactor(pawn,id)*
                (id=="SC_Asakujaku"||id=="SC_Hirudora"?BeastBondGameplay.Physical(pawn):1f) : 1f;
        public static float RangeMastery(Pawn pawn, string id) => NinjutsuCastLevel.Restricted(pawn,id) ? NinjutsuCastLevel.Mastery(pawn,id) : MasteryUtility.Value(pawn,id);
        public static float RangeCapacity(Pawn pawn, string id) => NinjutsuCastLevel.Restricted(pawn,id) ? NinjutsuCastLevel.Capacity(pawn,id) : Capacity(pawn);
        public static float Range(Pawn pawn, string id) => Attack(id) || id == "NS_BodyFlicker"
            ? (Taijutsu(id) ? 1f + .2f * Stage(RangeMastery(pawn,id)) : Range(RangeMastery(pawn, id), RangeCapacity(pawn,id))) : 1f;
        public static float Charge(Pawn pawn, string id) => Included(id) && !Taijutsu(id)
            ? 1f - .12f * EffectStage(BeastNinjutsuBoost.Mastery(pawn, id)) : 1f;
        public static int Wounds(Pawn pawn) => 1 + EffectStage(BeastNinjutsuBoost.Mastery(pawn, "NS_MysticalPalm"));
        public static float Duration(Pawn pawn, string id) => Mental(id) ? 1f + .4f * Stage(MasteryUtility.Value(pawn, id)) : 1f;
        public static float SageIntake(Pawn pawn) => (1f + .5f * EffectStage(BeastNinjutsuBoost.Mastery(pawn, "NS_SageMode"))) * NinjaBloodlines.SageIntakeFactor(pawn);
        public static float FireballProgress(float mastery, float capacity) => .7f * EffectStage(mastery) / 4f + .3f * capacity;
        public static float FireballRange(float mastery, float capacity) => 10f + 45f * FireballProgress(mastery, capacity);
        public static float FireballRadius(float mastery, float capacity) => 2.5f + 7.5f * FireballProgress(mastery, capacity);
        public static float FireballRange(Pawn pawn) => FireballRange(RangeMastery(pawn, "NS_GreatFireball"), RangeCapacity(pawn,"NS_GreatFireball"))*ChakraTrainingRules.RangeFactor(pawn,"NS_GreatFireball");
        public static float FireballRadius(Pawn pawn) => Mathf.Min(GenRadial.MaxRadialPatternRadius - 1f,
            FireballRadius(RangeMastery(pawn, "NS_GreatFireball"), RangeCapacity(pawn,"NS_GreatFireball"))*ChakraTrainingRules.RangeFactor(pawn,"NS_GreatFireball"));
        public static float FireballSize(Pawn pawn) => 1.5f + 5.9f * FireballProgress(RangeMastery(pawn, "NS_GreatFireball"), RangeCapacity(pawn,"NS_GreatFireball"));
        public static float EffectRadius(Pawn pawn, string id, float original) =>
            Mathf.Min(GenRadial.MaxRadialPatternRadius - 1f, original * MasteryUtility.RangeFactor(pawn, id));
        public static string Rule(Pawn pawn, string id)
        {
            if(id=="NS_EarthWall")
            {
                int level=NinjutsuCastLevel.Level(pawn,id);
                return NinjaLocalization.T("NE221_WallSize",EarthWallGeometry.Width(level),EarthWallGeometry.Thickness(level));
            }
            if (id == HiddenMist.Ability)
                return NinjaLocalization.T("NS_HiddenMistRule", HiddenMist.Radius(pawn), HiddenMist.DurationTicks / 60);
            if (ChargeOnly(id)) return NinjutsuSystem.NinjaLocalization.T("NAR_7A7DE99027AA");
            if (id == "NS_MysticalPalm") return ResearchHealing156.Description(pawn);
            if (Mental(id)) return NinjutsuSystem.NinjaLocalization.T("NAR_CBB16CBFAEA1", Duration(pawn,id));
            if (id == "NS_SageMode") return NinjutsuSystem.NinjaLocalization.T("NAR_AC696ABD2B60", SageIntake(pawn));
            if (id == "NS_GreatFireball") return NinjutsuSystem.NinjaLocalization.T("NAR_CBE8CCEC2FD1", FireballSize(pawn), FireballRadius(pawn)*2);
            if ((id == "NS_Rasengan" || id == "NS_OdamaRasengan") || id == "NS_EarthFist" || id == "NS_WindHandBlade") return NinjutsuSystem.NinjaLocalization.T("NAR_414B048DEBB2");
            if (Attack(id) || id == "NS_BodyFlicker") return Taijutsu(id)
                ? NinjutsuSystem.NinjaLocalization.T("NAR_03B8E0D4026F")
                : NinjutsuSystem.NinjaLocalization.T("NAR_0B5A614A36B9", ChakraUtility.Comp(pawn)?.Maximum ?? 0f);
            return NinjutsuSystem.NinjaLocalization.T("NAR_457371FC1BCE");
        }
    }

    // Pure taijutsu pawns have no chakra hediff. Keep their practice separately.
    public class GameComponent_NinjutsuPractice : GameComponent
    {
        private List<NinjutsuPracticeRecord> records = new List<NinjutsuPracticeRecord>();
        public GameComponent_NinjutsuPractice(Game game) { }
        public float Value(Pawn pawn, string id) => NinjutsuPractice.FromUses(records.FirstOrDefault(r => r.pawn == pawn && r.ability == id)?.uses ?? 0,NinjutsuBalance.S.masterySpeed);
        internal void DebugMaster(Pawn pawn,string id)
        {
            var record=records.FirstOrDefault(r=>r.pawn==pawn&&r.ability==id);
            if(record==null){record=new NinjutsuPracticeRecord{pawn=pawn,ability=id};records.Add(record);}record.uses=int.MaxValue;
        }
        public void Record(Pawn pawn, string id)
        {
            var record = records.FirstOrDefault(r => r.pawn == pawn && r.ability == id);
            if (record == null) { record = new NinjutsuPracticeRecord { pawn = pawn, ability = id }; records.Add(record); }
            record.uses=NinjutsuPractice.Increment(record.uses);
        }
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_Collections.Look(ref records, "ninjutsuPracticeWithoutChakra", LookMode.Deep);
            if (records == null) records = new List<NinjutsuPracticeRecord>();
        }
    }
    public class NinjutsuPracticeRecord : IExposable
    {
        public Pawn pawn; public string ability; public int uses;
        public void ExposeData()
        { Scribe_References.Look(ref pawn,"pawn"); Scribe_Values.Look(ref ability,"ability"); Scribe_Values.Look(ref uses,"uses"); }
    }
    public static class NinjutsuPractice
    {
        public static int Increment(int value)=>value==int.MaxValue?value:System.Math.Max(0,value)+1;
        public static float FromUses(int uses,float speed)=>uses==int.MaxValue?1:Mathf.Clamp01(uses*speed/50f);
        public static float Value(Pawn pawn, string id) => ChakraUtility.Comp(pawn)?.Mastery(id == "NS_OdamaRasengan" ? "NS_Rasengan" : id)
            ?? (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuPractice>(Current.Game))?.Value(pawn,id) ?? 0f;
        public static void Record(Pawn pawn, string id)
        {
            if (!NinjutsuGrowth.Included(id) || pawn == null) return;
            var chakra = ChakraUtility.Comp(pawn);
            if (chakra != null) chakra.RecordUse(id);
            else (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuPractice>(Current.Game))?.Record(pawn,id);
        }
    }

    [HarmonyPatch(typeof(Verb), "get_EffectiveRange")]
    public static class GrowingTaijutsuRangePatch
    {
        public static void Postfix(Verb __instance, ref float __result)
        {
            if (__instance is Verb_CastAbility cast && NinjutsuGrowth.Taijutsu(cast.Ability?.def?.defName))
                __result *= NinjutsuGrowth.Range(cast.Ability.pawn,cast.Ability.def.defName);
        }
    }
    [HarmonyPatch(typeof(Verb), "get_WarmupTime")]
    public static class GrowingWoodCloneWarmupPatch
    {
        public static void Postfix(Verb __instance, ref float __result)
        {
            if (__instance is Verb_CastAbility cast && cast.Ability?.def?.defName == "SC_WoodClone"&&Mokuton.Art(cast.Ability.def.defName)==null)
                __result *= NinjutsuGrowth.Charge(cast.Ability.pawn,"SC_WoodClone");
        }
    }
}
