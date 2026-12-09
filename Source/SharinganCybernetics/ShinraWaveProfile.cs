using UnityEngine;

namespace SharinganCybernetics
{
    internal static class ShinraWaveProfile
    {
        public const float AttackDistance = 48f;
        public const int AttackTicks = 60;
        public const int FadeTicks = 90;
        public const int Lifetime = AttackTicks + FadeTicks;
        public static bool DealsDamage(int age) => age > 0 && age <= AttackTicks;
        public static float Distance(int age)
        {
            if (age <= AttackTicks) return Mathf.Max(0f, age * .8f);
            float t = Mathf.Clamp01((age - AttackTicks) / (float)FadeTicks);
            return AttackDistance + 24f * (2f * t - t * t);
        }
        public static float Width(float distance) => 2.8f + Mathf.Max(0f, distance) * .18f;
        public static float Opacity(int age)
        {
            float t = Mathf.Clamp01((age - AttackTicks) / (float)FadeTicks);
            return 1f - t * t * (3f - 2f * t);
        }
    }
}
