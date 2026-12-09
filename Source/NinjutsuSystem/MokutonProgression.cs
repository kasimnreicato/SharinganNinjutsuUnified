using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
 public static class MokutonProgression
 {
  public static float Range(Pawn pawn,WoodArtDef art)=>art.range*art.At(art.radiusLevels,Mokuton.Level(pawn,art.defName));
  public static float Radius(Pawn pawn,WoodArtDef art)=>art.radius*art.At(art.radiusLevels,Mokuton.Level(pawn,art.defName));
  public static float Duration(Pawn pawn,WoodArtDef art)=>art.duration*art.At(art.durationLevels,Mokuton.Level(pawn,art.defName))*Mokuton.Config.duration*(art.art==WoodArt.FlowerForest?Mokuton.Config.pollenDuration:1f);
  public static float Warmup(Pawn pawn,WoodArtDef art){var def=DefDatabase<AbilityDef>.GetNamedSilentFail(art.defName);return pawn.abilities?.GetAbility(def)?.verb?.WarmupTime??(def?.verbProperties?.warmupTime??0)*art.At(art.chargeLevels,Mokuton.Level(pawn,art.defName));}
  public static string Detail(Pawn pawn,WoodArtDef art)=>"MW_WoodDetail".Translate(Mokuton.Level(pawn,art.defName),(ChakraUtility.Comp(pawn)?.Mastery(art.art==WoodArt.BuddhaAssault?"NS_WoodBuddha":art.defName)??0)*100,
   MokutonCosts.Quote(pawn,art.defName),Range(pawn,art),Radius(pawn,art),Duration(pawn,art)/60f,MasteryUtility.ActualCooldownSeconds(pawn,art.defName),Warmup(pawn,art));
 }
 [HarmonyPatch(typeof(Verb),"get_EffectiveRange")]
 public static class MokutonCastRange
 {
  static void Postfix(Verb __instance,ref float __result)
  {if(!(__instance is Verb_CastAbility cast)||__result<=0)return;var art=Mokuton.Art(cast.Ability.def.defName);if(art!=null)__result*=art.At(art.radiusLevels,Mokuton.Level(cast.Ability.pawn,art.defName));}
 }
 [HarmonyPatch(typeof(Verb),"get_WarmupTime")]
 public static class MokutonCastWarmup
 {
  static void Postfix(Verb __instance,ref float __result)
  {if(!(__instance is Verb_CastAbility cast))return;var art=Mokuton.Art(cast.Ability.def.defName);if(art!=null)__result*=art.At(art.chargeLevels,Mokuton.Level(cast.Ability.pawn,art.defName));}
 }
}
