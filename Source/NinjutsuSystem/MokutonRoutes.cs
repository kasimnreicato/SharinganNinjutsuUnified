using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public static class WoodRoutes
 {
  public static List<IntVec3> Shape(IEnumerable<IntVec3> selected,bool rectangle)
  {
   var cells=selected.Distinct().ToList();if(!rectangle||cells.Count==0)return cells;
   int minX=cells.Min(c=>c.x),maxX=cells.Max(c=>c.x),minZ=cells.Min(c=>c.z),maxZ=cells.Max(c=>c.z);
   return cells.Where(c=>c.x==minX||c.x==maxX||c.z==minZ||c.z==maxZ).ToList();
  }
  public static bool ValidateBridge(Pawn caster,IEnumerable<IntVec3> selected,out List<IntVec3> water,out string reason)
  {
   water=new List<IntVec3>();reason="MW_InvalidBridge".Translate();if(caster?.Spawned!=true)return false;var map=caster.Map;
   foreach(var c in selected)
   {
    if(!c.InBounds(map)||c.Fogged(map)||c.GetThingList(map).Any(t=>t.def.category==ThingCategory.Building||t.def.category==ThingCategory.Item||t is Plant))return false;
    var terrain=c.GetTerrain(map);if(terrain==TerrainDefOf.Bridge)continue;
    if(!terrain.IsWater&&c.Walkable(map))continue;
    if(!GenConstruct.CanBuildOnTerrain(TerrainDefOf.Bridge,c,map,Rot4.North,null,null))return false;water.Add(c);
   }
   return water.Count>0;
  }
  public static float Fraction(WoodArtDef art,int count)=>art.costFraction*Mathf.Max(1,count/(float)Math.Max(1,art.routeUnitLength));
  public static bool Bridge(Ability ability,List<IntVec3> selected,out string reason)
  {
   reason="MW_PlacementRange".Translate();if(ability?.pawn?.Spawned!=true||selected==null||selected.Count==0||selected.Any(c=>c.DistanceTo(ability.pawn.Position)>MokutonProgression.Range(ability.pawn,Mokuton.Art(ability.def.defName))))return false;
   if(ability.CooldownTicksRemaining>0||!ValidateBridge(ability.pawn,selected,out var water,out reason)){reason="MW_InvalidBridge".Translate();return false;}
   float fraction=Fraction(Mokuton.Art(ability.def.defName),water.Count);var transaction=new WoodSpawnTransaction(ability.pawn.Map,Mokuton.Level(ability.pawn,ability.def.defName));
   bool ok=MokutonCosts.Commit(ability.pawn,ability.def.defName,()=>ValidateBridge(ability.pawn,selected,out _,out _)&&transaction.Terrain(water,TerrainDefOf.Bridge),transaction.Rollback,out reason,fraction);
   if(ok)
   {
    ability.StartCooldown(ability.def.cooldownTicksRange.RandomInRange);
    WoodVisuals.Sites(ability.pawn.Map,water,WoodMotion.Weave,.85f);
   }
   return ok;
  }
  public static WoodPlan FencePlan(Ability ability,List<IntVec3> cells,bool fence)
  {
   var plan=new WoodPlan{origin=cells.FirstOrDefault(),qualityLevel=Mokuton.Level(ability.pawn,ability.def.defName),fraction=Fraction(Mokuton.Art(ability.def.defName),cells.Count)};
   foreach(var c in cells){plan.footprint.Add(c);plan.things.Add(new WoodPlacement{def=DefDatabase<ThingDef>.GetNamed(fence?"Fence":"Wall"),cell=c,rotation=Rot4.North});}return plan;
  }
 }
 public sealed class Designator_WoodRoute:Designator
 {
  private readonly WoodCreationSession session;private readonly bool bridge,fence,rectangle;
  public Designator_WoodRoute(WoodCreationSession session,bool bridge,bool fence,bool rectangle)
  {this.session=session;this.bridge=bridge;this.fence=fence;this.rectangle=rectangle;defaultLabel=session.ability.def.LabelCap;defaultDesc="MW_RouteHelp".Translate();icon=session.ability.def.uiIcon;useMouseIcon=false;}
  public override DrawStyleCategoryDef DrawStyleCategory=>DefDatabase<DrawStyleCategoryDef>.GetNamed(rectangle?"NS_WoodRectangle":"NS_WoodLine");
  public override bool DragDrawMeasurements=>true;
  public override AcceptanceReport CanDesignateCell(IntVec3 cell)
  {
   if(!session.Valid||session.map!=Map)return new AcceptanceReport("MW_CreationSessionEnded".Translate());
   if(!cell.InBounds(Map)||cell.Fogged(Map)||cell.DistanceTo(session.Caster.Position)>MokutonProgression.Range(session.Caster,Mokuton.Art(session.ability.def.defName)))return false;
   if(bridge)
   {if(cell.GetThingList(Map).Any(t=>t.def.category==ThingCategory.Building||t.def.category==ThingCategory.Item||t is Plant))return false;if(cell.GetTerrain(Map)==TerrainDefOf.Bridge||!cell.GetTerrain(Map).IsWater&&cell.Walkable(Map))return true;return GenConstruct.CanBuildOnTerrain(TerrainDefOf.Bridge,cell,Map,Rot4.North,null,null);}
   return WoodCombat.Free(cell,Map)&&GenConstruct.CanBuildOnTerrain(DefDatabase<ThingDef>.GetNamed(fence?"Fence":"Wall"),cell,Map,Rot4.North,null,ThingDefOf.WoodLog);
  }
  public override void DesignateSingleCell(IntVec3 cell)=>DesignateMultiCell(new[]{cell});
  public override void DesignateMultiCell(IEnumerable<IntVec3> selected)
  {
   var cells=WoodRoutes.Shape(selected,rectangle);if(!session.Valid||cells.Count==0||cells.Any(c=>!CanDesignateCell(c)))return;
   bool ok;string reason;
   if(bridge)ok=WoodRoutes.Bridge(session.ability,cells,out reason);
   else ok=WoodBuildingPlacement.Commit(session.ability,WoodRoutes.FencePlan(session.ability,cells,fence),out reason);
   if(ok){session.Complete();Find.DesignatorManager.Deselect();}else Messages.Message(reason,MessageTypeDefOf.RejectInput,false);
  }
  private List<IntVec3> CurrentCells()=>Find.DesignatorManager.Dragger.Dragging?WoodRoutes.Shape(Find.DesignatorManager.Dragger.DragCells,rectangle):new List<IntVec3>{UI.MouseCell()};
  public override void SelectedUpdate()
  {
   base.SelectedUpdate();if(!session.Valid)return;var cells=CurrentCells();int count=cells.Count;bool valid=cells.Count>0&&cells.All(c=>CanDesignateCell(c));
   if(bridge){valid=WoodRoutes.ValidateBridge(session.Caster,cells,out var water,out _)&&valid;count=water.Count;}
   valid=valid&&MokutonCosts.Ready(session.Caster,session.ability.def.defName,out _,WoodRoutes.Fraction(Mokuton.Art(session.ability.def.defName),count));GenDraw.DrawFieldEdges(cells,valid?Color.green:Color.red);
   if(!bridge)foreach(var cell in cells)if(cell.InBounds(Map))GhostDrawer.DrawGhostThing(cell,Rot4.North,DefDatabase<ThingDef>.GetNamed(fence?"Fence":"Wall"),null,valid?new Color(.3f,1f,.5f,.4f):new Color(1f,.2f,.2f,.4f),AltitudeLayer.Blueprint,null,true,ThingDefOf.WoodLog);
  }
  public override void DrawMouseAttachments()
  {
   var cells=CurrentCells();int count=cells.Count;if(bridge&&WoodRoutes.ValidateBridge(session.Caster,cells,out var water,out _))count=water.Count;
   var pos=Event.current.mousePosition;var box=new Rect(Mathf.Max(0,Mathf.Min(UI.screenWidth-350,pos.x+20)),Mathf.Max(0,Mathf.Min(UI.screenHeight-85,pos.y+20)),340,78);
   Widgets.DrawBoxSolid(box,new Color(.08f,.1f,.08f,.9f));Widgets.Label(box.ContractedBy(5),defaultLabel+"\n"+"MW_RouteQuote".Translate(count,MokutonCosts.Quote(session.Caster,session.ability.def.defName,WoodRoutes.Fraction(Mokuton.Art(session.ability.def.defName),count))));
  }
  public override bool CanRemainSelected()=>session.Valid&&session.map==Map;
  public override void Deselected(){base.Deselected();session.Cancel();}
 }
}
