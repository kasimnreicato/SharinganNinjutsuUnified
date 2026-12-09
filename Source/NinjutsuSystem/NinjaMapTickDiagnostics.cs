using HarmonyLib;
using Verse;

namespace NinjutsuSystem
{
    public interface INinjaMapTickDiagnostic { }

    [HarmonyPatch(typeof(Map), "FillComponents")]
    internal static class NinjaMapTickDiagnostics
    {
        // Most fixtures require quicktest. These older fixtures also accept
        // standalone flags when their isolated profile guard passes.
        private static readonly bool Requested =
            NinjaLaunchArguments216.Passed("quicktest") ||
            NinjaLaunchArguments216.Passed("fiveelementtest") ||
            NinjaLaunchArguments216.Passed("fiveelementpreview") ||
            NinjaLaunchArguments216.Passed("windpressurepreview") ||
            NinjaLaunchArguments216.Passed("lightningrangetest") ||
            NinjaLaunchArguments216.Passed("windvacuumtest");

        private static void Postfix(Map __instance)
        {
            if (!Requested)
                __instance.components.RemoveAll(component => component is INinjaMapTickDiagnostic);
        }
    }
}
