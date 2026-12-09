using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public sealed class WoodCandidate
 {
  public ThingDef def;public float wood;public string category;
  public ThingDef Stuff=>def.MadeFromStuff?ThingDefOf.WoodLog:null;
 }
 public static class WoodCreationCatalog
 {
  private static List<WoodCandidate> cache;
  public static IReadOnlyList<WoodCandidate> All=>cache??(cache=Build());
  public static bool WoodStuff(ThingDef def)=>def?.stuffProps?.categories?.Any(c=>ThingDefOf.WoodLog.stuffProps.categories.Contains(c))==true;
  private static bool Complex(ThingDef def)=>def.comps?.Any(c=>typeof(CompPower).IsAssignableFrom(c.compClass))==true;
  public static bool Forbidden(ThingDef def)=>def==null||def.defName=="Chemfuel"||def.GetModExtension<PuppetVesselProperties227>()!=null||typeof(Thing_PuppetVessel227).IsAssignableFrom(def.thingClass);
  public static bool Candidate(ThingDef def,out float wood)
  {
   wood=0;if(Forbidden(def)||def.race!=null||def.IsBlueprint||def.IsFrame||def.category!=ThingCategory.Item&&def.category!=ThingCategory.Building||Complex(def))return false;
   if(def==ThingDefOf.WoodLog){wood=1;return true;}
   if(def.IsStuff&&!WoodStuff(def))return false;
   if(def.MadeFromStuff&&!GenStuff.AllowedStuffsFor(def).Contains(ThingDefOf.WoodLog))return false;
   if(def.category==ThingCategory.Building&&def.designationCategory==null)return false;
   if(def.costList?.Any(c=>c.thingDef!=ThingDefOf.WoodLog&&c.count>0)==true)return false;
   wood=(def.MadeFromStuff?def.costStuffCount:0)+(def.costList?.Where(c=>c.thingDef==ThingDefOf.WoodLog).Sum(c=>c.count)??0);
   return wood>0&&MokutonCosts.Finite(wood);
  }
  private static List<WoodCandidate> Build()
  {
   var found=new Dictionary<ThingDef,float>();
   foreach(var def in DefDatabase<ThingDef>.AllDefsListForReading)if(Candidate(def,out float wood))found[def]=wood;
   // Recipe-only mod products must be low-tech and every ingredient slot must
   // genuinely permit ordinary wood. A mixed material recipe never qualifies.
   foreach(var recipe in DefDatabase<RecipeDef>.AllDefsListForReading)
   {
    if(recipe.products?.Count!=1||recipe.ingredients==null||recipe.ingredients.Count==0)continue;
    var def=recipe.products[0].thingDef;
    if(Forbidden(def)||found.ContainsKey(def)||def.MadeFromStuff||def.race!=null||def.techLevel>TechLevel.Medieval||def.category!=ThingCategory.Item||Complex(def)||def.IsStuff&&!WoodStuff(def))continue;
    if(def.costList?.Any(c=>c.thingDef!=ThingDefOf.WoodLog&&c.count>0)==true)continue;
    if(recipe.fixedIngredientFilter!=null&&!recipe.fixedIngredientFilter.Allows(ThingDefOf.WoodLog))continue;
    if(recipe.ingredients.Any(i=>!i.filter.Allows(ThingDefOf.WoodLog)))continue;
    float wood=recipe.ingredients.Sum(i=>i.CountRequiredOfFor(ThingDefOf.WoodLog,recipe))/Math.Max(1,recipe.products[0].count);
    if(wood>0&&MokutonCosts.Finite(wood))found[def]=wood;
   }
   return found.Select(pair=>new WoodCandidate{def=pair.Key,wood=pair.Value,category=Category(pair.Key)}).OrderBy(c=>c.def.label).ToList();
  }
  private static string Category(ThingDef d)
  {
   if(d==ThingDefOf.WoodLog||d.IsStuff)return "Materials";
   if(d.IsApparel)return "Equipment";
   if(d.IsWeapon)return d.weaponTags?.Any(t=>t.IndexOf("tool",StringComparison.OrdinalIgnoreCase)>=0)==true?"Tools":"Weapons";
   if(d.category==ThingCategory.Building)return d.designationCategory?.defName=="Furniture"?"Furniture":"Buildings";
   return "Other";
  }
  public static float Fraction(WoodCandidate candidate,int count)=>Mathf.Max(.1f,candidate.wood*count*Mokuton.Config.CreationCoefficient);
  public static bool Ready(Pawn pawn,WoodCandidate candidate,int count,out float quote,out string reason)
  {
   quote=0;reason="MW_NotWoodProduct".Translate();if(candidate==null||Forbidden(candidate.def)||!All.Any(c=>c.def==candidate.def))return false;
   candidate=All.First(c=>c.def==candidate.def);
   reason="MW_CreationQuantity".Translate();if(count<1||count>Mokuton.Config.MaxCreationCount)return false;
   quote=MokutonCosts.Quote(pawn,"NS_WoodCreation",Fraction(candidate,count));
   if(!MokutonCosts.Finite(quote)||quote>ChakraUtility.Comp(pawn).Maximum*.9f+.0001f){reason="MW_CreationLimitCost".Translate();return false;}
   return MokutonCosts.Ready(pawn,"NS_WoodCreation",out reason,Fraction(candidate,count));
  }
  public static bool Create(Ability ability,WoodCandidate candidate,int count,out string reason)
  {
   if(ability==null||ability.CooldownTicksRemaining>0){reason="MW_CreationCooldown".Translate();return false;}
   if(candidate?.def.category==ThingCategory.Building){reason="MW_UsePlacement".Translate();return false;}
   if(!Ready(ability.pawn,candidate,count,out _,out reason))return false;
   candidate=All.First(c=>c.def==candidate.def);
   var transaction=new WoodSpawnTransaction(ability.pawn.Map,Mokuton.Level(ability.pawn,"NS_WoodCreation"));
   bool ok=MokutonCosts.Commit(ability.pawn,"NS_WoodCreation",()=>transaction.Items(ability.pawn,candidate,count),transaction.Rollback,out reason,Fraction(candidate,count));
   if(ok)
   {
    ability.StartCooldown(ability.def.cooldownTicksRange.RandomInRange);
    WoodVisuals.At(ability.pawn.Map,WoodMotion.Weave,ability.pawn.Position,1.25f);
   }
   return ok;
  }
 }
}
