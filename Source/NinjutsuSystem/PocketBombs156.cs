using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
 public static class PocketBombs156
 {
  public static bool Bomb(Thing t)=>t?.def?.defName=="NS_SmokeBomb"||t?.def?.defName=="NS_FlashBomb";
  public static void MoveLegacy(Pawn p)
  {
   if(p?.Faction?.IsPlayer!=true||p.inventory==null||p.equipment==null)return;
   foreach(var item in p.equipment.AllEquipmentListForReading.Where(Bomb).ToList())
   {p.equipment.Remove(item);if(!p.inventory.innerContainer.TryAdd(item,false))p.equipment.AddEquipment(item);}
  }
 }
 [HarmonyPatch]
 public static class PocketBombOrder156
 {
  static IEnumerable<MethodBase> TargetMethods()=>typeof(Pawn_JobTracker).GetMethods().Where(m=>m.Name=="TryTakeOrderedJob"&&m.GetParameters().FirstOrDefault()?.ParameterType==typeof(Job));
  static void Prefix(ref Job __0)
  {
   if(__0?.def==JobDefOf.Equip&&PocketBombs156.Bomb(__0.targetA.Thing)){
    Thing item=__0.targetA.Thing;__0=JobMaker.MakeJob(JobDefOf.TakeInventory,item);__0.count=item.stackCount;}
  }
 }
#if RIMWORLD_1_7
 [HarmonyPatch(typeof(FloatMenuOptionProvider_Equip),"GetSingleOptionFor")]
 public static class PocketBombEquipMenu156
 {static bool Prefix(Thing clickedThing,ref FloatMenuOption __result){if(!PocketBombs156.Bomb(clickedThing))return true;__result=null;return false;}}
#endif
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.SpawnSetup),new[]{typeof(Map),typeof(bool)})]
 public static class PocketBombLoad156
 {static void Postfix(Pawn __instance)=>PocketBombs156.MoveLegacy(__instance);}
}
