using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    [HarmonyPatch(typeof(Storyteller), "get_AllIncidentTargets")]
    internal static class KamuiStorytellerTargets
    {
        private static void Postfix(List<IIncidentTarget> __result) =>
            __result.RemoveAll(target => target is Map map && KamuiDimensionUtility.IsDimension(map));
    }

    [HarmonyPatch]
    internal static class KamuiMapIncidents
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(IncidentWorker), nameof(IncidentWorker.CanFireNow));
            yield return AccessTools.Method(typeof(IncidentWorker), nameof(IncidentWorker.TryExecute));
        }

        private static bool Prefix(IncidentParms __0, ref bool __result)
        {
            if (!KamuiDimensionUtility.IsDimension(__0?.target as Map)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(FactionDialogMaker), nameof(FactionDialogMaker.FactionDialogFor))]
    internal static class KamuiCommsDialog
    {
        private static bool Prefix(Pawn __0, ref DiaNode __result)
        {
            if (!KamuiDimensionUtility.IsDimension(__0?.Map)) return true;
            __result = new DiaNode(NinjutsuSystem.NinjaLocalization.T("SC_KamuiNoComms"));
            __result.options.Add(new DiaOption("Disconnect".Translate()) { resolveTree = true });
            return false;
        }
    }
}