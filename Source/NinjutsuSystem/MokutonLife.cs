using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public static class WoodLife
 {
  public static bool LocationArt(WoodArt art)=>art==WoodArt.RegrowForest||art==WoodArt.Growth||art==WoodArt.Repair||art==WoodArt.Sense||art==WoodArt.Bridge||art==WoodArt.Fence;
  public static bool Special(Ability ability,WoodArtDef art,LocalTargetInfo target)
  {
   if(art.art==WoodArt.Bridge||art.art==WoodArt.Fence)
   {
    ability.ResetCooldown();var session=new WoodCreationSession(ability);session.transferred=true;
    if(art.art==WoodArt.Bridge)Find.DesignatorManager.Select(new Designator_WoodRoute(session,true,false,false));
    else Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>{
     new FloatMenuOption("MW_StraightWall".Translate(),()=>Find.DesignatorManager.Select(new Designator_WoodRoute(session,false,false,false))),
     new FloatMenuOption("MW_RectangleWall".Translate(),()=>Find.DesignatorManager.Select(new Designator_WoodRoute(session,false,false,true))),
     new FloatMenuOption("MW_WoodenFence".Translate(),()=>Find.DesignatorManager.Select(new Designator_WoodRoute(session,false,true,false))),
     new FloatMenuOption("MW_RectangleFence".Translate(),()=>Find.DesignatorManager.Select(new Designator_WoodRoute(session,false,true,true)))}));
    return true;
   }
   if(art.art==WoodArt.Repair){Repair(ability,art,target.Cell);return true;}
   if(art.art==WoodArt.Growth){Grow(ability,art,target.Cell);return true;}
   return false;
  }
  private static List<Thing> Area(Pawn caster,IntVec3 center,float radius)
  {
   var all=new HashSet<Thing>();foreach(var cell in GenRadial.RadialCellsAround(center,radius,true))if(cell.InBounds(caster.Map))foreach(var thing in cell.GetThingList(caster.Map))all.Add(thing);return all.ToList();
  }
  public static bool IsWood(Thing thing)=>thing!=null&&!(thing is Pawn)&&(thing.Stuff==ThingDefOf.WoodLog||WoodCreationCatalog.WoodStuff(thing.Stuff)||thing.TryGetComp<CompWoodConstruct>()!=null||!thing.def.MadeFromStuff&&WoodCreationCatalog.Candidate(thing.def,out _));
  public static Dictionary<Thing,int> RepairPlan(Pawn caster,WoodArtDef art,IntVec3 center,out float fraction)
  {
   int level=Mokuton.Level(caster,art.defName);float budget=art.repairHealth*art.At(art.repairLevels,level),remaining=budget;
   var result=new Dictionary<Thing,int>();
   foreach(var thing in Area(caster,center,art.radius*art.At(art.radiusLevels,level)).Where(t=>t.def.useHitPoints&&!t.Destroyed&&t.HitPoints<t.MaxHitPoints&&IsWood(t)).OrderBy(t=>t.HitPoints/(float)t.MaxHitPoints))
   {int heal=Math.Min(thing.MaxHitPoints-thing.HitPoints,Mathf.FloorToInt(remaining));if(heal<=0)break;result[thing]=heal;remaining-=heal;}
   fraction=Mathf.Lerp(art.costFraction,art.repairMaxFraction,Mathf.Clamp01((budget-remaining)/Mathf.Max(1,budget)));return result;
  }
  private static void Repair(Ability ability,WoodArtDef art,IntVec3 center)
  {
   var plan=RepairPlan(ability.pawn,art,center,out float fraction);var old=plan.ToDictionary(x=>x.Key,x=>x.Key.HitPoints);
   string reason="MW_NoWoodToRepair".Translate();
   bool ok=plan.Count>0&&MokutonCosts.Commit(ability.pawn,art.defName,()=>{if(plan.Any(p=>p.Key.Destroyed||!p.Key.Spawned||p.Key.Map!=ability.pawn.Map))return false;foreach(var pair in plan)pair.Key.HitPoints=Math.Min(pair.Key.MaxHitPoints,pair.Key.HitPoints+pair.Value);return true;},()=>{foreach(var pair in old)if(!pair.Key.Destroyed)pair.Key.HitPoints=pair.Value;},out reason,fraction);
   if(!ok){ability.ResetCooldown();Messages.Message(reason,MessageTypeDefOf.RejectInput,false);}
   else WoodVisuals.Sites(ability.pawn.Map,plan.Keys.Select(p=>p.Position).ToArray(),WoodMotion.Weave,.83f);
  }
  private static void Grow(Ability ability,WoodArtDef art,IntVec3 center)
  {
   int level=Mokuton.Level(ability.pawn,art.defName);var plants=Area(ability.pawn,center,art.radius*art.At(art.radiusLevels,level)).OfType<Plant>().Where(p=>p.def.plant?.growDays>0&&p.Growth<1f&&!p.Destroyed).ToArray();var old=plants.ToDictionary(p=>p,p=>p.Growth);
   string reason="MW_NoGrowingPlants".Translate();
   bool ok=plants.Length>0&&MokutonCosts.Commit(ability.pawn,art.defName,()=>{foreach(var plant in plants){if(!plant.Spawned||plant.Map!=ability.pawn.Map)return false;plant.Growth=Mathf.Clamp01(plant.Growth+art.At(art.plantGrowthLevels,level));plant.Map.mapDrawer.MapMeshDirty(plant.Position,MapMeshFlagDefOf.Things);}return true;},()=>{foreach(var pair in old)if(!pair.Key.Destroyed)pair.Key.Growth=pair.Value;},out reason);
   if(!ok){ability.ResetCooldown();Messages.Message(reason,MessageTypeDefOf.RejectInput,false);}
   else WoodVisuals.Sites(ability.pawn.Map,plants.Select(p=>p.Position).ToArray(),WoodMotion.Growth,.67f);
  }
  public static bool Cast(Pawn caster,WoodArtDef art,LocalTargetInfo target,List<Thing> made)
  {
   int level=Mokuton.Level(caster,art.defName);
   if(art.art==WoodArt.RegrowForest)
   {
    var def=DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");float radius=Mathf.Min(Mokuton.Config.ForestRadius,art.radius*art.At(art.radiusLevels,level));
    var cells=GenRadial.RadialCellsAround(target.Cell,radius,true).Where(c=>WoodCombat.Free(c,caster.Map)&&!c.Roofed(caster.Map)&&caster.Map.fertilityGrid.FertilityAt(c)>=def.plant.fertilityMin&&(c.x+c.z)%2==0).Take(Math.Min(Mokuton.Config.ForestTreeLimit,Mathf.RoundToInt(art.baseTreeCount*art.At(art.powerLevels,level)))).ToArray();
    if(cells.Length==0)return false;
    foreach(var cell in cells){var tree=(Plant)ThingMaker.MakeThing(def);tree.Growth=1f;GenSpawn.Spawn(tree,cell,caster.Map);made.Add(tree);MokutonTreeProperties.Mark(tree,art,level);}
    return true;
   }
   if(art.art==WoodArt.Sense)
   {
    var cell=WoodCombat.RootCell(target.Cell,caster.Map);if(!cell.IsValid)return false;
    var root=MokutonEntities.Spawn(caster,art.defName,"NS_WoodSenseRoot",cell);if(root==null)return false;root.TryGetComp<CompWoodConstruct>().aimCell=target.Cell;made.Add(root);return true;
   }
   return false;
  }
 }
}
