using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    /// <summary>Ninjutsu training contributes independently from each art's practice and affinity.</summary>
    public static class ChakraControlScaling
    {
        public const float PowerPerLevel = .025f;
        public const float RangePerLevel = .015f;

        public static bool Applies(Pawn pawn, string ability = null) =>
            pawn?.RaceProps?.Humanlike == true && !pawn.RaceProps.IsMechanoid &&
            ChakraAffinityUtility.Get(pawn)?.HasNoChakra == false &&
            !ChakraAffinityUtility.IsTaijutsu(ability);

        public static float PowerFactor(Pawn pawn, string ability = null) =>
            Applies(pawn, ability) ? 1f + NinjaAttributes.NinjutsuRating(pawn) * PowerPerLevel : 1f;

        public static float RangeFactor(Pawn pawn, string ability = null) =>
            Applies(pawn, ability) ? 1f + NinjaAttributes.NinjutsuRating(pawn) * RangePerLevel : 1f;
    }

    [HarmonyPatch(typeof(Verb), "get_EffectiveRange")]
    public static class LegacyNinjutsuRangePatch
    {
        public static void Postfix(Verb __instance, ref float __result)
        {
            if (!(__instance is Verb_CastAbility cast) || cast.Ability == null) return;
            string ability = cast.Ability.def.defName;
            Pawn pawn = cast.Ability.pawn;
            // Catalog arts already receive the complete multiplier in FiveElementRangePatch.
            if (!ability.StartsWith("NS_") || FiveElementCatalog.Get(ability) != null ||
                !ChakraControlScaling.Applies(pawn, ability)) return;
            __result = ability == "NS_GreatFireball"
                ? NinjutsuGrowth.FireballRange(pawn)
                : __result * MasteryUtility.RangeFactor(pawn, ability);
        }
    }
}
