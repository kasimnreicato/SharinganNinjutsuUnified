using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // The native tracker uses a negative sentinel before a pawn acquires psylink.
    // Ninja arts pay chakra and ocular reserve separately. During their native
    // eligibility checks, that sentinel means zero usable psyfocus. No tracker
    // field, vanilla ability, queued cost, cooldown or entropy limit is changed.
    [HarmonyPatch]
    internal static class NinjaPsyfocusEligibility
    {
        [System.ThreadStatic] internal static int Depth;
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Psycast), nameof(Psycast.GizmoDisabled), new[]{typeof(string).MakeByRefType()});
            yield return AccessTools.PropertyGetter(typeof(Psycast), nameof(Psycast.CanCast));
        }
        private static void Prefix(Psycast __instance, out bool __state)
        {
            string id=__instance?.def?.defName;
            __state=id!=null&&(id.StartsWith("SC_")||id.StartsWith("NS_"));
            if(__state)Depth++;
        }
        private static void Finalizer(bool __state) { if(__state)Depth--; }
    }
    [HarmonyPatch(typeof(Pawn_PsychicEntropyTracker),nameof(Pawn_PsychicEntropyTracker.CurrentPsyfocus),MethodType.Getter)]
    internal static class NinjaUninitializedPsyfocus
    {
        private static void Postfix(ref float __result)
        { if(NinjaPsyfocusEligibility.Depth>0&&__result<0f)__result=0f; }
    }
}
