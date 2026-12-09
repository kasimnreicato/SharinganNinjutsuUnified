using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
namespace NinjutsuSystem
{
 public sealed class LordJob_BeastHunt158:LordJob{
  public int operation;
  public override StateGraph CreateGraph()=>new LordJob_AssaultColony(Faction.OfAncientsHostile,canKidnap:false,canSteal:false).CreateGraph();
  public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref operation,"operation158");}
 }
 public sealed class LordToil_BeastHunt158:LordToil{
  public override void UpdateAllDuties(){
   foreach(var p in lord.ownedPawns)if(p.Spawned&&!p.Dead)p.mindState.duty=new PawnDuty(DutyDefOf.Defend,p.Position,2f);
  }
 }
 public static partial class JinchurikiHunt158{
  public static void Control(Pawn actor,Pawn victim){} // Retired elite-only binding.
  public static bool Exit(Pawn p,out IntVec3 cell)=>CellFinder.TryFindRandomEdgeCellWith(c=>c.Standable(p.Map)&&p.CanReach(c,PathEndMode.OnCell,Danger.Deadly),p.Map,CellFinder.EdgeRoadChance_Neutral,out cell);
  static void Retreat(Pawn p){
   if(p?.Spawned!=true||p.Dead||p.Downed||p.IsPrisoner||p.CurJob?.exitMapOnArrival==true)return;
   if(Exit(p,out var cell)){var job=JobMaker.MakeJob(JobDefOf.Goto,cell);job.exitMapOnArrival=true;job.locomotionUrgency=LocomotionUrgency.Jog;p.jobs.StartJob(job,JobCondition.InterruptForced);}
  }
 }
 public sealed class CompProperties_HunterBinding158:CompProperties_AbilityEffect{public CompProperties_HunterBinding158(){compClass=typeof(CompAbilityEffect_HunterBinding158);}}
 public sealed class CompAbilityEffect_HunterBinding158:CompAbilityEffect{
  public override bool Valid(LocalTargetInfo target,bool throwMessages=false)=>false;
  public override void Apply(LocalTargetInfo target,LocalTargetInfo dest){}

 }
 public sealed class JobDriver_HunterCarryExit158:JobDriver{
  public override bool TryMakePreToilReservations(bool errorOnFailed)=>false;
  void DropCarried(){
   if(pawn.Spawned&&pawn.carryTracker?.CarriedThing!=null)
    pawn.carryTracker.TryDropCarriedThing(pawn.Position,ThingPlaceMode.Near,out _);
  }
  void CancelLegacyCarry(){DropCarried();EndJobWith(JobCondition.Incompletable);}
  protected override IEnumerable<Toil> MakeNewToils(){
   AddFinishAction(_=>DropCarried());
   // Old saves store an index into four toils. Keep all four readable during
   // post-load reconstruction, and cancel safely from any resumed position.
   for(int i=0;i<4;i++){
    var stop=ToilMaker.MakeToil("CancelLegacyCarry162");
    stop.defaultCompleteMode=ToilCompleteMode.Delay;stop.defaultDuration=1;
    stop.initAction=CancelLegacyCarry;stop.tickAction=CancelLegacyCarry;
    yield return stop;
   }
  }

 }
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.ExitMap))]
 public static class HunterWorldRetention158{
  static void Postfix(Pawn __instance){
   if(__instance!=null&&!__instance.Dead&&!__instance.Spawned&&GameComponent_BeastHunts158.Current?.operations.Any(o=>o.Active&&o.hunters.Contains(__instance)||o.enemyHost==__instance&&JinchurikiHunt158.BoundBeast(o,__instance)!=null)==true){
    if(!Find.WorldPawns.Contains(__instance))Find.WorldPawns.PassToWorld(__instance,PawnDiscardDecideMode.KeepForever);
    Find.WorldPawns.ForcefullyKeptPawns.Add(__instance);
   }
  }
 }
 [HarmonyPatch(typeof(WorldPawns),nameof(WorldPawns.PassToWorld),new[]{typeof(Pawn),typeof(PawnDiscardDecideMode)})]
 public static class HunterVesselKeep158{
  static void Prefix(Pawn pawn,ref PawnDiscardDecideMode discardMode){
   if(pawn!=null&&!pawn.Dead&&GameComponent_BeastHunts158.Current?.operations.Any(o=>o.enemyHost==pawn&&JinchurikiHunt158.BoundBeast(o,pawn)!=null)==true){
    discardMode=PawnDiscardDecideMode.KeepForever;Find.WorldPawns.ForcefullyKeptPawns.Add(pawn);
   }
  }
 }
}
