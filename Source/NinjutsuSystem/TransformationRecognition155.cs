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
 public static class TransformationRecognition155
 {
  // A disguise changes recognition, never the actor's real faction or control rights.
  public static bool Deceived(Thing attacker,Pawn target)
  {
   Faction faction=attacker?.Faction;
   return faction!=null&&!faction.IsPlayer&&target?.Spawned==true&&
    TransformationUtility.Comp(target)?.Disguise?.Faction==faction&&
    target.Faction!=null&&faction.HostileTo(target.Faction);
  }
  public static void Changed(Pawn target)
  {
   if(target?.Spawned!=true||TransformationUtility.Comp(target)?.Disguise==null)return;
   foreach(Pawn attacker in target.Map.mapPawns.AllPawnsSpawned.ToList())
   {
    if(!Deceived(attacker,target))continue;
    bool tracked=attacker.mindState?.enemyTarget==target;
    if(tracked)attacker.mindState.enemyTarget=null;
    Job job=attacker.CurJob;
    bool aims=job!=null&&(job.targetA.Thing==target||job.targetB.Thing==target||
     tracked&&!job.targetA.HasThing&&job.targetA.Cell==target.Position);
    bool offensive=job?.def==JobDefOf.AttackMelee||job?.def==JobDefOf.AttackStatic||
     job?.ability?.def?.hostile==true||job?.verbToUse?.verbProps?.IsMeleeAttack==true||
     job?.verbToUse?.verbProps?.defaultProjectile!=null;
    if(!aims||!offensive)continue;
    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(target.Map))?.CancelPendingOffense155(attacker);
    job.verbToUse?.Reset();job.ability?.verb?.Reset();
    attacker.stances?.CancelBusyStanceSoft();
    attacker.jobs.EndCurrentJob(JobCondition.InterruptForced,true);
   }
  }
 }
 public partial class MapComponent_NinjutsuEffects
 {
  public void CancelPendingOffense155(Pawn caster)
  {
   // Mark rather than remove: a disguise can finish inside the same delayed-cast loop.
   foreach(var cast in delayedCasts.Where(c=>c.caster==caster))
    if(DefDatabase<AbilityDef>.GetNamedSilentFail(cast.ability)?.hostile==true)cast.cancelled155=true;
  }
 }
 [HarmonyPatch]
 internal static class DisguiseIncomingAttack155
 {
  static IEnumerable<MethodBase> TargetMethods()=>typeof(Verb).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
   .Where(m=>m.Name==nameof(Verb.TryStartCastOn)&&m.GetParameters().FirstOrDefault()?.ParameterType==typeof(LocalTargetInfo));
  [HarmonyPriority(Priority.First)]
  static bool Prefix(Verb __instance,LocalTargetInfo __0,ref bool __result)
  {
   if(!TransformationRecognition155.Deceived(__instance?.Caster,__0.Pawn))return true;
   bool attack=__instance.verbProps?.IsMeleeAttack==true||__instance.verbProps?.defaultProjectile!=null||
    __instance is Verb_CastAbility a&&a.Ability?.def?.hostile==true;
   if(!attack)return true;
   __result=false;return false;
  }
 }
}
