using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
namespace NinjutsuSystem{
 public static class DefeatedHunterVessel158{
  public static bool Release(BeastHunt158 op){
   if(op?.phase!=BeastHuntPhase158.Failed||op.enemyHost?.Dead!=true)return false;
   var registry=TailedBeasts.Registry;
   var r=JinchurikiHunt158.BoundBeast(op,op.enemyHost);if(r==null||r.beast==null||r.beast.Dead)return false;
   var corpse=op.enemyHost.Corpse;var map=corpse?.MapHeld;if(map==null)return false;
   if(!CellFinder.TryFindRandomCellNear(corpse.PositionHeld,map,6,c=>c.Standable(map)&&c.GetFirstPawn(map)==null,out var cell))return false;
   if(registry?.ReleaseRegistered(op.enemyHost,r,map,cell)!=true)return false;
   if(!registry.RecordsForHost(op.enemyHost).Any())Find.WorldPawns.ForcefullyKeptPawns.Remove(op.enemyHost);
   return true;
  }
 }
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]
 public static class EnemyVesselDeath158{
  static void Postfix(Pawn __instance){
   if(__instance?.Dead!=true)return;
   var operations=GameComponent_BeastHunts158.Current?.operations;
   if(operations!=null)foreach(var op in operations.Where(o=>o.enemyHost==__instance).ToArray())DefeatedHunterVessel158.Release(op);
  }
 }
}
