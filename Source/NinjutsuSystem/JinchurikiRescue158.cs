using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
namespace NinjutsuSystem{
 public sealed class QuestNode_Root_Hostage158:RimWorld.QuestGen.QuestNode{
  protected override bool TestRunInt(RimWorld.QuestGen.Slate slate)=>false;
  protected override void RunInt(){}
 }

 public static partial class JinchurikiHunt158{
  public static BeastHunt158 Get(int id)=>GameComponent_BeastHunts158.Current?.operations.FirstOrDefault(o=>o.id==id);
  public static string Description(BeastHunt158 op)=>"NH_RescueDescription158".Translate(op.target?.LabelShortCap??"?",Mathf.Max(0,(op.deadline-Now)/60000f).ToString("0.0"));
  public static bool CreateRescue(BeastHunt158 op)=>false;
  public static bool Release(BeastHunt158 op){
   if(op?.phase!=BeastHuntPhase158.Captive||op.target?.Spawned!=true||op.target.Dead||Now>=op.deadline)return false;
   Bound(op.target,false);
   var bind=op.target.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_HunterBindingHediff158"));if(bind!=null)op.target.health.RemoveHediff(bind);
   op.target.guest?.SetGuestStatus(null);if(op.target.Faction!=Faction.OfPlayer)op.target.SetFaction(Faction.OfPlayer);op.target.jobs?.StopAll();
   End(op,BeastHuntPhase158.Rescued);
   foreach(var p in op.hunters.Where(p=>p!=null&&!p.Spawned))Find.WorldPawns.ForcefullyKeptPawns.Remove(p);
   Find.ColonistBar.MarkColonistsDirty();
   Find.LetterStack.ReceiveLetter("NH_RescuedTitle158".Translate(),"NH_RescuedText158".Translate(op.target.LabelShortCap),LetterDefOf.PositiveEvent,op.target);return true;
  }
  public static FloatMenuOption ReleaseOption(Pawn rescuer,Thing clicked){
   var target=clicked as Pawn;var op=Captivity(target);
   if(op==null||rescuer?.Faction?.IsPlayer!=true||!rescuer.Spawned||target?.Spawned!=true||target.Map!=rescuer.Map||rescuer==target)return null;
   string label="NH_Release158".Translate(target.LabelShortCap);
   if(!rescuer.CanReserveAndReach(target,PathEndMode.Touch,Danger.Deadly))return new FloatMenuOption(label+" ("+"NoPath".Translate()+")",null);
   return new FloatMenuOption(label,()=>rescuer.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_ReleaseHostage158"),target)));
  }
 }
 public sealed class BeastRescueSite158:Site{
  public int operation;
  public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref operation,"operation158");}
  public override void PostMapGenerate(){
   base.PostMapGenerate();var op=JinchurikiHunt158.Get(operation);if(op?.phase!=BeastHuntPhase158.Captive||op.target==null||op.target.Dead)return;
   var p=op.target;if(p.Spawned)return;
   if(p.holdingOwner!=op.custody)return;
   var cell=BountyFieldOperations.Cell(Map,Map.Center,12);op.custody.Remove(p);
   try{GenSpawn.Spawn(p,cell,Map);}catch{if(p.Spawned)p.DeSpawn();op.custody.TryAdd(p,false);throw;}
   p.guest?.SetGuestStatus(JinchurikiHunt158.EnemyFaction(),GuestStatus.Prisoner);JinchurikiHunt158.Bound(p,true);
   var guards=new List<Pawn>();
   foreach(var hunter in op.hunters.Where(h=>h!=null&&!h.Dead&&!h.IsPrisoner&&!h.Spawned&&h.Faction?.HostileTo(Faction.OfPlayer)==true).ToList()){
    Find.WorldPawns.ForcefullyKeptPawns.Remove(hunter);
    if(hunter.holdingOwner!=null)hunter.holdingOwner.Remove(hunter);
    GenSpawn.Spawn(hunter,BountyFieldOperations.Cell(Map,cell,10),Map);guards.Add(hunter);
   }
   if(guards.Count>0)LordMaker.MakeNewLord(guards[0].Faction,new LordJob_DefendPoint(cell),Map,guards);
  }
  public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject){
   if(JinchurikiHunt158.Get(operation)?.phase==BeastHuntPhase158.Captive){alsoRemoveWorldObject=false;return false;}
   return base.ShouldRemoveMapNow(out alsoRemoveWorldObject);
  }
  public override string GetInspectString(){
   var op=JinchurikiHunt158.Get(operation);return base.GetInspectString()+(op?.phase==BeastHuntPhase158.Captive?"\n"+"NH_Deadline158".Translate(Mathf.Max(0,(op.deadline-JinchurikiHunt158.Now)/60000f).ToString("0.0")):"");
  }
 }
 public sealed class QuestPart_HostageRescue158:QuestPartActivable{
  public int operation;
  public override IEnumerable<GlobalTargetInfo> QuestLookTargets{
   get{var site=JinchurikiHunt158.Get(operation)?.site;if(site!=null&&!site.Destroyed)yield return site;}
  }
  public override IEnumerable<Gizmo> ExtraGizmos(ISelectable questSelect){
   var site=JinchurikiHunt158.Get(operation)?.site;if(site!=null&&!site.Destroyed)yield return new Command_Action{
    defaultLabel="NH_Jump158".Translate(),defaultDesc="NH_Jump158".Translate(),icon=TexButton.ShowExpandingIcons,
    action=()=>CameraJumper.TryJumpAndSelect(site)};
  }
  public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref operation,"operation158");}
 }
 public sealed class JobDriver_ReleaseHostage158:JobDriver{
  public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
  protected override IEnumerable<Toil> MakeNewToils(){
   this.FailOn(()=>job.targetA.Pawn==null||job.targetA.Pawn.Dead||JinchurikiHunt158.Captivity(job.targetA.Pawn)==null);
   yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
   var toil=ToilMaker.MakeToil("FreeJinchuriki158");toil.defaultCompleteMode=ToilCompleteMode.Delay;toil.defaultDuration=180;
   yield return toil;yield return Toils_General.Do(()=>JinchurikiHunt158.Release(JinchurikiHunt158.Captivity(job.targetA.Pawn)));
  }
 }
#if RIMWORLD_1_7
 public sealed class FloatMenuOptionProvider_Hostage158:FloatMenuOptionProvider{
  protected override bool Drafted=>true;protected override bool Undrafted=>true;protected override bool Multiselect=>false;
  public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing,FloatMenuContext context){var o=JinchurikiHunt158.ReleaseOption(context.FirstSelectedPawn,clickedThing);if(o!=null)yield return o;}
 }
#else
 [HarmonyPatch(typeof(Thing),nameof(Thing.GetFloatMenuOptions))]
 public static class HostageMenu158{
  static void Postfix(Thing __instance,Pawn selPawn,ref IEnumerable<FloatMenuOption> __result){var o=JinchurikiHunt158.ReleaseOption(selPawn,__instance);if(o!=null)__result=__result.Concat(new[]{o});}
 }
#endif
}
