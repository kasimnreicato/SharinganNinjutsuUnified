using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // Copy the same permanent eyes and their independent progression used by wood clones.
    [HarmonyPatch]
    internal static class EdoOcularInheritancePatch
    {
        private static MethodBase TargetMethod()=>AccessTools.DeclaredMethod(
            typeof(NinjutsuSystem.ChakraUtility).Assembly.GetType("NinjutsuSystem.EdoTenseiUtility"),
            "Inherit",new[]{typeof(Pawn),typeof(Pawn)});
        private static void Postfix(Pawn dead,Pawn reanimated)
        {
            WoodCloneUtility.CopyPermanentHediffs(dead,reanimated);
            foreach(Hediff eye in reanimated.health.hediffSet.hediffs)
            {
                eye.TryGetComp<HediffComp_MangekyoTechnique>()?.RebindEdoIdentity(dead,reanimated);
                eye.TryGetComp<HediffComp_Rinnegan>()?.RebindEdoIdentity(dead,reanimated);
            }
            SharinganAbilityUtility.Sync(reanimated);
            OcularPowerUtility.Comp(reanimated)?.CopyForWoodClone(OcularPowerUtility.Comp(dead));
        }
    }
}
