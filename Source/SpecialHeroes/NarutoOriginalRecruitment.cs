using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjaSpecialHeroes
{
    [HarmonyPatch(typeof(Pawn_GuestTracker),nameof(Pawn_GuestTracker.SetupRecruitable))]
    internal static class NarutoOriginalCanBeRecruited
    {
        private static void Postfix(Pawn_GuestTracker __instance,Pawn ___pawn)
        {if(___pawn is Pawn_NarutoOriginal)__instance.Recruitable=true;}
    }
    [HarmonyPatch(typeof(Pawn_GuestTracker),nameof(Pawn_GuestTracker.SetGuestStatus))]
    internal static class NarutoOriginalCaptured
    {
        private static void Postfix(Pawn_GuestTracker __instance,Pawn ___pawn)
        {
            if(!(___pawn is Pawn_NarutoOriginal original))return;
            __instance.Recruitable=true;
            if (original.IsPrisonerOfColony)
            {
                original.MarkDefeated();
                original.captureRecoveryChecked = false;
            }
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.SetFaction))]
    internal static class NarutoOriginalJoinedColony
    {
        private static void Postfix(Pawn __instance,Faction newFaction)
        {
            if(__instance is Pawn_NarutoOriginal original&&original.initialized&&newFaction==Faction.OfPlayer)
            {
                // Keep the encounter defeated. Normal Humanlike jobs and player orders
                // use the live Humanlike ThinkTree after recruitment.
                original.MarkDefeated();
                original.captureRecoveryChecked = false;
                if(original.guest!=null)original.guest.Recruitable=true;
            }
        }
    }
}
