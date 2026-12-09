using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace SharinganCybernetics
{
 public static class SusanooStride158
 {
  public static bool Active(Pawn p)=>p?.Spawned==true&&!p.Dead&&SusanooForms.Active(p)!=null;
  public static float Cost(Pawn p,IntVec3 c){
   float cost=c.x!=p.Position.x&&c.z!=p.Position.z?p.TicksPerMoveDiagonal:p.TicksPerMoveCardinal;
   var building=c.GetEdifice(p.Map);if(building!=null)cost+=(int)building.PathWalkCostFor(p);
   switch(p.CurJob?.locomotionUrgency??LocomotionUrgency.Jog){
    case LocomotionUrgency.Amble:cost=Mathf.Max(60,cost*3);break;
    case LocomotionUrgency.Walk:cost=Mathf.Max(50,cost*2);break;
    case LocomotionUrgency.Sprint:cost=Mathf.RoundToInt(cost*.75f);break;
   }
   return Mathf.Max(1,cost);
  }
 }
 [HarmonyPatch(typeof(Pawn_PathFollower),"CostToMoveIntoCell",new[]{typeof(Pawn),typeof(IntVec3)})]
 public static class SusanooGroundStride158{
  [HarmonyPriority(Priority.Last)]
  static void Postfix(Pawn pawn,IntVec3 c,ref float __result){
   if(SusanooStride158.Active(pawn)&&c.InBounds(pawn.Map)&&c.Standable(pawn.Map))__result=SusanooStride158.Cost(pawn,c);
  }
 }
 [HarmonyPatch(typeof(StaggerHandler),nameof(StaggerHandler.StaggerMoveSpeedFactor),MethodType.Getter)]
 public static class SusanooNoStagger158{
  static void Postfix(StaggerHandler __instance,ref float __result){if(SusanooStride158.Active(__instance.parent))__result=1;}
 }
 [HarmonyPatch(typeof(NinjaClanPawns),nameof(NinjaClanPawns.TryAutomaticCast))]
 public static class HunterNormalAi158{
  static bool Prefix(Pawn pawn,ref bool __result){if(!NinjutsuSystem.EliteRaid162.WaitingForEntry(pawn))return true;__result=false;return false;}
 }
 public static class JinchurikiHunterBridge158{
  public static void Prepare(Pawn p){
   NinjaClanPawns.Prepare(p,"SC_UchihaFaction",1);NinjaClanPawns.SetBountyEyes156(p,2);
   // The saved eye technique remains limited to Amaterasu/Tsukuyomi.
   OcularPowerUtility.Ensure(p);
  }
  public static void Open(Pawn p){
   if(p?.Spawned!=true||p.Dead||p.Downed||p.IsPrisoner||p.Faction?.HostileTo(Faction.OfPlayer)!=true||
    !p.health.hediffSet.hediffs.Any(h=>h.def.defName=="SC_MangekyoHediff"||h.def.defName=="SC_EternalMangekyoHediff"||h.def.defName=="SC_RinneganHediff"))return;
   var active=SusanooForms.Active(p);if(active==null||active.Form<4)SusanooForms.Activate(p,4);
  }
 }
}
