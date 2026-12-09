using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public sealed class Designator_WoodCreation:Designator
 {
  private readonly WoodCreationSession session;private readonly WoodBuildingTemplateDef template;private readonly WoodCandidate candidate;
  private Rot4 rotation=Rot4.North;
  public Designator_WoodCreation(WoodCreationSession session,WoodBuildingTemplateDef template){this.session=session;this.template=template;Setup();}
  public Designator_WoodCreation(WoodCreationSession session,WoodCandidate candidate){this.session=session;this.candidate=candidate;Setup();}
  private void Setup(){defaultLabel=session.ability.def.LabelCap;defaultDesc="MW_PlaceHelp".Translate();icon=session.ability.def.uiIcon;useMouseIcon=false;}
  public WoodPlan Plan(IntVec3 cell)=>template!=null?WoodPlan.Template(template,cell,rotation,Mokuton.Level(session.Caster,session.ability.def.defName)):WoodPlan.Item(candidate.def,cell,rotation,Mokuton.Level(session.Caster,session.ability.def.defName),WoodCreationCatalog.Fraction(candidate,1));
  public override AcceptanceReport CanDesignateCell(IntVec3 cell)
  {
   if(!session.Valid||session.Caster.Map!=Map)return new AcceptanceReport("MW_CreationSessionEnded".Translate());
   var plan=Plan(cell);if(cell.DistanceTo(session.Caster.Position)>MokutonProgression.Range(session.Caster,Mokuton.Art(session.ability.def.defName)))return new AcceptanceReport("MW_PlacementRange".Translate());
   if(!WoodBuildingPlacement.Validate(session.Caster,plan,out string reason))return new AcceptanceReport(reason);
   if(!MokutonCosts.Ready(session.Caster,session.ability.def.defName,out reason,plan.fraction))return new AcceptanceReport(reason);
   if(candidate!=null&&!WoodCreationCatalog.Ready(session.Caster,candidate,1,out _,out reason))return new AcceptanceReport(reason);
   return AcceptanceReport.WasAccepted;
  }
  public override void DesignateSingleCell(IntVec3 cell)
  {
   if(!CanDesignateCell(cell))return;
   if(WoodBuildingPlacement.Commit(session.ability,Plan(cell),out string reason)){session.Complete();Find.DesignatorManager.Deselect();}
   else Messages.Message(reason,MessageTypeDefOf.RejectInput,false);
  }
  public override void SelectedUpdate()
  {
   base.SelectedUpdate();if(!session.Valid||session.Caster.Map!=Map)return;var cell=UI.MouseCell();if(!cell.InBounds(Map))return;
   var plan=Plan(cell);bool valid=CanDesignateCell(cell);var color=valid?new Color(.3f,1f,.5f,.45f):new Color(1f,.2f,.2f,.45f);
   foreach(var item in plan.things)GhostDrawer.DrawGhostThing(item.cell,item.rotation,item.def,null,color,AltitudeLayer.Blueprint,null,true,item.Stuff);
   GenDraw.DrawFieldEdges(new System.Collections.Generic.List<IntVec3>(plan.footprint),valid?Color.green:Color.red);
  }
  public override void DrawMouseAttachments()
  {
   var pos=Event.current.mousePosition;var box=new Rect(Mathf.Min(UI.screenWidth-380,pos.x+22),Mathf.Min(UI.screenHeight-100,pos.y+20),370,88);
   Widgets.DrawBoxSolid(box,new Color(.08f,.1f,.08f,.9f));
   var plan=Plan(UI.MouseCell());Widgets.Label(box.ContractedBy(6),defaultLabel+"\n"+"MW_PlacementQuote".Translate(MokutonCosts.Quote(session.Caster,session.ability.def.defName,plan.fraction),ChakraUtility.Comp(session.Caster)?.chakra??0f)+"\n"+"MW_PlaceHelp".Translate());
  }
  public override void SelectedProcessInput(Event ev)
  {
   if(KeyBindingDefOf.Designator_RotateRight.KeyDownEvent){rotation.Rotate(RotationDirection.Clockwise);ev.Use();}
   else if(KeyBindingDefOf.Designator_RotateLeft.KeyDownEvent){rotation.Rotate(RotationDirection.Counterclockwise);ev.Use();}
   else base.SelectedProcessInput(ev);
  }
  public override bool CanRemainSelected()=>session.Valid&&session.Caster.Map==Map;
  public override void Deselected(){base.Deselected();session.Cancel();}
 }
}
