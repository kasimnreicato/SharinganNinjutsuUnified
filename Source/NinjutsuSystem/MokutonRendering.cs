using HarmonyLib;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
 public sealed class PawnRenderNodeWorker_MokutonBody:PawnRenderNodeWorker_AnimalBody
 {
  public override Vector3 ScaleFor(PawnRenderNode node,PawnDrawParms parms)
  {
   parms.flags|=PawnRenderFlags.Portrait;var comp=parms.pawn?.TryGetComp<CompWoodConstruct>();
   return base.ScaleFor(node,parms)*(comp?.Art?.At(comp.Art.sizeLevels,comp.level)??1f);
  }
 }
 [HarmonyPatch(typeof(Pawn),"get_BodySize")]
 public static class MokutonBodySize
 {
  static void Postfix(Pawn __instance,ref float __result)
  {var comp=__instance.TryGetComp<CompWoodConstruct>();if(comp?.Art!=null)__result*=Mathf.Pow(comp.Art.At(comp.Art.sizeLevels,comp.level),2);}
 }
}
