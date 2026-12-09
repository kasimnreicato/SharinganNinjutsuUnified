using HarmonyLib;
using NinjutsuSystem;
using Verse;

namespace NinjaSpecialHeroes
{
    [HarmonyPatch(typeof(JinchurikiHost), nameof(JinchurikiHost.PersonalRecord))]
    internal static class NarutoPersonalKuramaHost
    {
        // This record remains deep-owned by Naruto. The world registry alone
        // provides records to the sealing, extraction and transfer operations.
        private static void Postfix(Pawn pawn, ref TailedBeastRecord __result)
        {
            if (pawn is Pawn_NarutoOriginal original) __result = original.SealedRecord;
        }
    }
}
