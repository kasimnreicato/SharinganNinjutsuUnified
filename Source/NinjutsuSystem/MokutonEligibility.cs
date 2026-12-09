using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    [HarmonyPatch]
    internal static class MokutonHealthChanges
    {
        static IEnumerable<MethodBase> TargetMethods()=>typeof(Pawn_HealthTracker).GetMethods().Where(m=>
            (m.Name=="AddHediff"||m.Name=="RemoveHediff")&&m.GetParameters().Length>0&&m.GetParameters()[0].ParameterType==typeof(Hediff));
        static bool Prefix(Hediff __0,MethodBase __originalMethod,Pawn ___pawn)=>__originalMethod.Name!="AddHediff"||__0?.def?.defName!=Mokuton.Cells||!Mokuton.HasCells(___pawn);
        static void Postfix(Hediff __0)
        {if(__0?.def?.defName==Mokuton.Cells||__0?.def?.defName==Mokuton.Native)Mokuton.Refresh(__0.pawn);}
    }
    [HarmonyPatch(typeof(StatWorker),nameof(StatWorker.GetValueUnfinalized))]
    internal static class MokutonNaturalHealing
    {
        static void Postfix(StatDef ___stat,StatRequest req,ref float __result)
        {if(___stat?.defName=="InjuryHealingFactor"&&req.Thing is Pawn pawn&&Mokuton.HasCells(pawn))__result*=Mokuton.Config.CellsHealing;}
    }
    [StaticConstructorOnStartup]
    internal static class MokutonCatalogRegistration
    {
        static MokutonCatalogRegistration()
        {LongEventHandler.ExecuteWhenFinished(()=>{foreach(var art in DefDatabase<WoodArtDef>.AllDefsListForReading.Where(a=>a.art!=WoodArt.BuddhaAssault))NinjutsuLearning.All.Add(art.defName);});}
    }
    [HarmonyPatch(typeof(HediffComp_Chakra),"get_Maximum")]
    internal static class MokutonCellsCapacity
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(HediffComp_Chakra __instance,ref float __result)
        {if(EdoTenseiUtility.Comp(__instance.parent.pawn)?.OriginalCapacity>=0)return;__result*=Mokuton.CapacityFactor(__instance.parent.pawn);}
    }
}
