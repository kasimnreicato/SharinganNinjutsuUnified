using System;

namespace NinjutsuSystem
{
    // Pure rules: keep saved enum values and probability boundaries stable.
    public static class ChakraAffinityRules
    {
        public static int InnateCount(int roll)
        {
            if (roll < 0 || roll >= 100) throw new ArgumentOutOfRangeException(nameof(roll));
            return roll < 30 ? 0 : roll < 91 ? 1 : roll < 96 ? 2 : roll < 99 ? 3 : 5;
        }
        public static bool Beats(int attack, int defense) =>
            (attack == 0 && defense == 2) || (attack == 2 && defense == 4) ||
            (attack == 4 && defense == 3) || (attack == 3 && defense == 1) ||
            (attack == 1 && defense == 0);
        public static float Counter(int attack, int defense) =>
            Beats(attack, defense) ? 1.5f : Beats(defense, attack) ? .5f : 1f;
        public static int RequiredNinjutsu(int knownCount) => knownCount <= 1 ? 6 : knownCount == 2 ? 12 : knownCount == 3 ? 17 : 20;
        public static float RequiredStudy(int knownCount) => knownCount <= 1 ? 12500f : knownCount == 2 ? 30000f : knownCount == 3 ? 90000f : 240000f;
        public static float Cost(bool innate, int acquiredIndex, float practice) =>
            innate ? .7f : (acquiredIndex >= 2 ? 1.4f : 1.2f) - .2f * practice;
        public static float Power(bool innate, int acquiredIndex) => innate ? 1.25f : acquiredIndex >= 2 ? .85f : 1f;
        public static float InterruptChance(bool innate, int acquiredIndex, float practice) =>
            innate ? .35f : acquiredIndex >= 2 ? .9f - .4f * practice : .55f - .2f * practice;
    }
}
