using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // Keep only the old type names needed to read saves made before Dust Release
    // was removed. None of these classes grants, casts, ticks or draws an ability.
    public class MapComponent_DustBarriers : MapComponent
    {
        public MapComponent_DustBarriers(Map map) : base(map) { }
    }

    public class Mote_DustCube : Mote
    {
        protected override void DrawAt(Vector3 drawLoc, bool flip = false) { }
    }

    internal static class RemovedDustAbilities
    {
        private const string Genkai = "SC_DustReleaseGenkai";
        private const string Kengai = "SC_DustReleaseKengai";

        public static bool IsRemoved(AbilityDef def) =>
            def != null && (def.defName == Genkai || def.defName == Kengai);

        public static void RemoveFrom(Pawn_AbilityTracker tracker)
        {
            if (tracker?.abilities == null) return;
            Remove(tracker, Genkai);
            Remove(tracker, Kengai);
        }

        private static void Remove(Pawn_AbilityTracker tracker, string defName)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(defName);
            if (def != null && tracker.GetAbility(def) != null)
                tracker.RemoveAbility(def);
        }
    }

    [HarmonyPatch(typeof(Pawn_AbilityTracker), nameof(Pawn_AbilityTracker.GainAbility))]
    internal static class RemovedDustGrantPatch
    {
        private static bool Prefix(AbilityDef def) => !RemovedDustAbilities.IsRemoved(def);
    }

    [HarmonyPatch(typeof(Pawn_AbilityTracker), nameof(Pawn_AbilityTracker.ExposeData))]
    internal static class RemovedDustSaveCleanupPatch
    {
        private static void Postfix(Pawn_AbilityTracker __instance)
        {
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                RemovedDustAbilities.RemoveFrom(__instance);
        }
    }
}
