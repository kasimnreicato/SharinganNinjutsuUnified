using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;
namespace SharinganCybernetics
{
 public static class EyeResearchGate156
 {
  public static bool CanRemove(Pawn pawn,BodyPartRecord part)=>pawn?.health?.hediffSet==null||!pawn.health.hediffSet.hediffs.Any(h=>
   h.Part==part&&NinjaResearch156.EyeResearch(h.def.defName)!=null&&!NinjaResearch156.CanHarvest(h.def.defName));
 }
 [HarmonyPatch(typeof(Recipe_RemoveBodyPart),nameof(Recipe_RemoveBodyPart.GetPartsToApplyOn))]
 public static class EyeRemovalParts156
 {
  static void Postfix(Pawn pawn,ref IEnumerable<BodyPartRecord> __result){__result=__result.Where(p=>EyeResearchGate156.CanRemove(pawn,p));}
 }
 [HarmonyPatch(typeof(Recipe_RemoveBodyPart),nameof(Recipe_RemoveBodyPart.ApplyOnPawn))]
 public static class EyeRemovalExecution156
 {
  static bool Prefix(Pawn pawn,BodyPartRecord part,Pawn billDoer)
  {
   if(billDoer?.Faction?.IsPlayer!=true||EyeResearchGate156.CanRemove(pawn,part))return true;
   Messages.Message("NR_EyeResearchMissing156".Translate(),pawn,MessageTypeDefOf.RejectInput,false);return false;
  }
 }
}
