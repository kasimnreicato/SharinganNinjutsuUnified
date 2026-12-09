using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjaAttributes
    {
        public const int MaxLevel = 20;
        public const float PointsPerLevel = 25f;

        public static float DisplayLevel(float points) => Mathf.Min(MaxLevel, Mathf.Floor(Mathf.Max(0f, points) * (100f / PointsPerLevel)) / 100f);
        public static float KnowledgePoints(Pawn pawn) => ChakraUtility.Comp(pawn)?.KnowledgeTraining ?? 0f;
        public static int Knowledge(Pawn pawn) => Mathf.FloorToInt(DisplayLevel(KnowledgePoints(pawn)));
        public static float GenjutsuPoints(Pawn pawn) => ChakraUtility.Comp(pawn)?.GenjutsuTraining ?? 0f;
        public static float NinjutsuRating(Pawn pawn)
        {
            var chakra = ChakraUtility.Comp(pawn);
            if (chakra == null) return 0f;
            LegacyChakraControlMigration.Apply(chakra);
            return DisplayLevel(chakra.natureMastery);
        }

        public static int NinjutsuLevel(Pawn pawn) => Mathf.FloorToInt(NinjutsuRating(pawn));

        public static int GenjutsuLevel(Pawn pawn) => Mathf.FloorToInt(DisplayLevel(GenjutsuPoints(pawn)));

        public static float GenjutsuStrength(Pawn caster, Pawn victim)
        {
            float offense = ChakraTrainingRules.Progress(GenjutsuPoints(caster));
            float resistance = ChakraTrainingRules.Progress(GenjutsuPoints(victim));
            return (1f + 0.75f * offense) / (1f + resistance);
        }

        public static float ReleaseTimeFactor(Pawn caster) =>
            1f - 0.65f * ChakraTrainingRules.Progress(GenjutsuPoints(caster));

        internal static float NinjutsuProgress(Pawn pawn) =>
            ChakraTrainingRules.Progress(ChakraUtility.Comp(pawn)?.natureMastery ?? 0f);

        internal static bool OrdinaryNinjutsu(string id) =>
            id != null && (id.StartsWith("NS_") || id == "SC_WoodClone" || id == "SC_WoodReleaseForest" ||
                id == "SC_FlyingRaijinMark" || id == "SC_FlyingRaijinBlink") &&
            !ChakraAffinityUtility.IsTaijutsu(id) && !BasicGenjutsu.IsTechnique(id);
    }
}
