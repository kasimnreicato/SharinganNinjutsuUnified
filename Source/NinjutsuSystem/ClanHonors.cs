using System;

using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    internal static class ClanHonors
    {
        private static readonly int[] HonorByRank = { 1, 2, 3, 5, 8 };

        internal static bool IsAwardingClan(Faction faction) =>
            ModsConfig.RoyaltyActive && (faction?.def?.defName == "SC_UchihaFaction" ||
                faction?.def?.defName == "SC_UzumakiFaction" || faction?.def?.defName == "SC_SenjuFaction" ||
                faction?.def?.defName == "SC_HyugaFaction");

        internal static int Reward(BountyOffer offer) =>
            offer != null && IsAwardingClan(BountyOperations.Issuer(offer))
                ? HonorByRank[Math.Max(0, Math.Min(HonorByRank.Length - 1, offer.rank))]
                : 0;

        internal static string RewardText(BountyOffer offer)
        {
            int honor = Reward(offer);
            return honor > 0 ? "NS_ClanHonorReward".Translate(honor).ToString() : null;
        }

        internal static void Award(Pawn pawn, Faction issuer, int honor)
        {
            var royalty = pawn.royalty;
            if (honor <= 0 || pawn.Faction != Faction.OfPlayer || royalty == null) return;

            // At the highest rank the tracker still records newly earned honor.
            int old = royalty.GetFavor(issuer);
            int earned = Math.Min(int.MaxValue - old, honor);
            if (earned > 0) royalty.GainFavor(issuer, earned);
        }
    }

    [HarmonyPatch(typeof(Pawn_RoyaltyTracker), nameof(Pawn_RoyaltyTracker.GetTitleAwardedWhenUpdating))]
    internal static class ClanTitleStep
    {
        private static bool Prepare() => ModsConfig.RoyaltyActive;

        private static bool Prefix(Pawn_RoyaltyTracker __instance, Faction faction, int favor, ref RoyalTitleDef __result)
        {
            if (!ClanHonors.IsAwardingClan(faction)) return true;
            var next = __instance.GetCurrentTitle(faction).GetNextTitle(faction);
            __result = next != null && favor >= next.favorCost ? next : null;
            return false;
        }
    }
}