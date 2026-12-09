using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using Verse;

namespace NinjaSpecialHeroes
{
    // The native bloodline normally comes from Biotech's gene. Keep the same native
    // effects available with the mod's required DLC only, without doubling the gene.
    [HarmonyPatch]
    internal static class NarutoUzumakiFallbackStats
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(NinjaBloodlines),nameof(NinjaBloodlines.CapacityBonus));
            yield return AccessTools.Method(typeof(NinjaBloodlines),nameof(NinjaBloodlines.RecoveryFactor));
            yield return AccessTools.Method(typeof(NinjaBloodlines),nameof(NinjaBloodlines.Vitality));
        }
        private static void Postfix(Pawn p,MethodBase __originalMethod,ref float __result)
        {
            if(Verse.ModsConfig.BiotechActive)return;
            bool vitality=__originalMethod.Name==nameof(NinjaBloodlines.Vitality);
            var source=vitality?p:CloneTacticsPolicy.Source(p)??p;
            if(!(source is Pawn_NarutoOriginal))return;
            __result=vitality?NinjaBloodlineRules.Vitality(true,false):
                __originalMethod.Name==nameof(NinjaBloodlines.CapacityBonus)?NinjaBloodlineRules.Bonus(true,false):NinjaBloodlineRules.Recovery(true,false);
        }
    }
    [HarmonyPatch(typeof(NinjaBloodlines),nameof(NinjaBloodlines.ProvidesChakra))]
    internal static class NarutoUzumakiFallbackChakra
    {private static void Postfix(Pawn p,ref bool __result){if(!Verse.ModsConfig.BiotechActive&&(CloneTacticsPolicy.Source(p)??p) is Pawn_NarutoOriginal)__result=true;}}
    [HarmonyPatch(typeof(NinjaBloodlines),nameof(NinjaBloodlines.Has))]
    internal static class NarutoUzumakiFallbackIdentity
    {
        private static void Postfix(Pawn pawn,string name,bool inheritClone,ref bool __result)
        {if(!Verse.ModsConfig.BiotechActive&&name==NinjaBloodlineRules.Uzumaki&&(inheritClone?CloneTacticsPolicy.Source(pawn)??pawn:pawn) is Pawn_NarutoOriginal)__result=true;}
    }
}
