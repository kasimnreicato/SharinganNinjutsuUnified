using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    internal static class JinchurikiRampage
    {
        internal const string HediffName = "NS_TailedBeastRampage";
        internal const float StartThreshold = 40f;
        internal const int LowMoodDelay = 600;
        internal const int CalmTicks = 1200;

        internal static int TailsForRage(float rage, int sealedTails) =>
            Mathf.Clamp(1 + Mathf.FloorToInt((rage - StartThreshold) / 7.5f), 1, sealedTails);

        internal static float Speed(int tails) => 1.5f + .5f * tails;
        internal static float Physical(int tails) => 1.5f + .55f * tails;
        internal static float Ninjutsu(int tails) => 1.15f + .34f * tails;
        internal static float Incoming(int tails) => 1f - .09f * tails;
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage), new[] { typeof(DamageInfo), typeof(float) })]
    internal static class JinchurikiRampageDamagePatch
    {
        private static void Postfix(Pawn __instance, float __1)
        {
            if (__instance.Spawned && !__instance.Dead && !__instance.Downed && __1 > 0f)
                JinchurikiHost.NotifyRampageDamage(__instance, Mathf.Min(12f, __1 * .35f));
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned", new[] { typeof(DamageInfo?), typeof(Hediff) })]
    internal static class JinchurikiRampageDownedPatch
    {
        private static void Postfix(Pawn ___pawn)
        {
            if (___pawn?.Downed == true) JinchurikiHost.TryCalmRampage(___pawn);
        }
    }

    [HarmonyPatch(typeof(MentalState),nameof(MentalState.RecoverFromState))]
    internal static class JinchurikiRampageNaturalRecoveryPatch
    {
        private static bool Prefix(MentalState __instance)
        {
            Pawn pawn=__instance.pawn;
            return __instance.def!=MentalStateDefOf.Berserk||pawn==null||pawn.Downed||pawn.Dead||
                JinchurikiHost.RampageTails(pawn)==0;
        }
    }
}
