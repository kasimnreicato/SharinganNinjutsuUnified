using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
namespace NinjutsuSystem
{
 public static class WoodSafety
 {
  public static bool Temporary(Pawn p)=>p is Pawn_WoodSummon||p?.health?.hediffSet?.hediffs.Any(h=>h.def.defName=="SC_WoodCloneHediff")==true;
  public static void Dismiss(Pawn p)
  {var manager=p?.Map==null?null:NinjaMapComponents225.Get<MapComponent_Mokuton>(p.Map);var lease=manager?.Active.FirstOrDefault(c=>c.Entity==p);if(lease!=null)lease.Dismiss();else if(p!=null&&!p.Destroyed)p.Destroy(DestroyMode.Vanish);}
 }
 [HarmonyPatch(typeof(Pawn_GuestTracker),nameof(Pawn_GuestTracker.SetGuestStatus))]
 internal static class WoodCannotCapture
 {static bool Prefix(Pawn ___pawn,object[] __args){if(!WoodSafety.Temporary(___pawn)||!__args.OfType<GuestStatus>().Any(s=>s==GuestStatus.Prisoner||s==GuestStatus.Slave))return true;WoodSafety.Dismiss(___pawn);return false;}}
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.SetFaction))]
 internal static class WoodCannotRecruit
 {static bool Prefix(Pawn __instance,Faction newFaction){if(!WoodSafety.Temporary(__instance)||__instance.Faction==newFaction||!__instance.Spawned&&__instance.TryGetComp<CompWoodConstruct>()?.caster==null)return true;var lease=__instance.Map==null?null:NinjaMapComponents225.Get<MapComponent_Mokuton>(__instance.Map).Active.FirstOrDefault(c=>c.Entity==__instance);if(lease?.Owner?.Faction==newFaction)return true;WoodSafety.Dismiss(__instance);return false;}}
 [HarmonyPatch(typeof(Recipe_Surgery),nameof(Recipe_Surgery.AvailableOnNow))]
 internal static class WoodNoSurgery
 {static bool Prefix(Thing __0,ref bool __result){if(!(__0 is Pawn p)||!WoodSafety.Temporary(p))return true;__result=false;return false;}}
 [HarmonyPatch(typeof(BillStack),nameof(BillStack.AddBill))]
 internal static class WoodNoSurgeryBill
 {static bool Prefix(IBillGiver ___billGiver)=>!(___billGiver is Pawn p)||!WoodSafety.Temporary(p);}
 [HarmonyPatch]
 internal static class WoodNoResurrection
 {
  static IEnumerable<MethodBase> TargetMethods()=>typeof(ResurrectionUtility).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static).Where(m=>m.Name.StartsWith("TryResurrect",StringComparison.Ordinal)&&m.ReturnType==typeof(bool)&&m.GetParameters().Any(p=>p.ParameterType==typeof(Pawn)));
  static bool Prefix(object[] __args,ref bool __result){if(!__args.OfType<Pawn>().Any(WoodSafety.Temporary))return true;__result=false;return false;}
 }
}
