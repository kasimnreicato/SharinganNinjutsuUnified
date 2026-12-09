using System;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
 public partial class HediffComp_WoodClone
 {
  public string woodLeaseId;public int woodLevel=1,woodBorn,woodExpires;internal bool leaseRegistered;private bool leaseDismissed;
  private bool colonistWorkInitialized;
  public Thing Entity=>Pawn;public Pawn Owner=>original;public string ArtId=>"SC_WoodClone";public string UniqueId=>woodLeaseId;
  public int SkillLevel=>woodLevel;public int ExpiresAt=>woodExpires;public bool Alive=>Pawn?.Spawned==true&&!Pawn.Destroyed&&!Pawn.Dead;
  private void InitializeWoodLease()
  {
   if(string.IsNullOrEmpty(woodLeaseId)){woodLeaseId=Guid.NewGuid().ToString("N");woodBorn=Find.TickManager.TicksGame;woodLevel=Mokuton.Level(original,ArtId);woodExpires=woodBorn+Mathf.RoundToInt(Mokuton.Art(ArtId).duration*Mokuton.Art(ArtId).At(Mokuton.Art(ArtId).durationLevels,woodLevel)*Mokuton.Config.duration);}
   RegisterWoodLease();
   InitializeColonistWork(preserveExisting: false);
  }
  private void InitializeColonistWork(bool preserveExisting)
  {
   if(colonistWorkInitialized||!Mokuton.Config.cloneWork||!Pawn.IsColonist||Pawn.workSettings==null)return;
   if(original?.workSettings==null)return;
   Pawn.workSettings.EnableAndInitialize();
   foreach(var work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
   {
    if(Pawn.WorkTypeIsDisabled(work)||original.WorkTypeIsDisabled(work))continue;
    if(preserveExisting&&FormerlyAllowedWork(work))continue;
    Pawn.workSettings.SetPriority(work,original.workSettings.GetPriority(work));
   }
   colonistWorkInitialized=true;
  }
  private static bool FormerlyAllowedWork(WorkTypeDef work)=>
   work.defName=="Hauling"||work.defName=="Cleaning"||work.defName=="Construction"||
   work.defName=="Growing"||work.defName=="PlantCutting"||work.defName=="Doctor";
  private void RegisterWoodLease()
  {if(Pawn?.Map==null)return;if(string.IsNullOrEmpty(woodLeaseId)){InitializeWoodLease();return;}NinjaMapComponents225.Get<MapComponent_Mokuton>(Pawn.Map).Register(this);leaseRegistered=true;}
  public void TickLifetime(int now)
  {if(!Alive||now>=woodExpires||original==null||original.Dead||!original.Spawned||original.Map!=Pawn.Map)Dismiss();}
  public void AbortWoodLease(){leaseDismissed=true;if(Pawn?.Map!=null)NinjaMapComponents225.Get<MapComponent_Mokuton>(Pawn.Map).Deregister(this);}
  public void Dismiss(){if(Pawn==null||Pawn.Destroyed)return;WoodCloneUtility.Dissipate(Pawn);}
  public void BeforeWoodDismiss()
  {
   if(leaseDismissed)return;
   leaseDismissed=true;
   SealingArts.PrepareCloneDismiss?.Invoke(Pawn);
   Pawn.relations?.ClearAllRelations();
   var map=Pawn.Map;
   if(map!=null)
   {
    NinjaMapComponents225.Get<MapComponent_Mokuton>(map).Deregister(this);
    if(original!=null){var debris=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_WoodCloneDebris"));var lease=debris.TryGetComp<CompWoodConstruct>();lease.Initialize(original,ArtId,woodLevel,lifespan:600);lease.sustainCaster=false;GenSpawn.Spawn(debris,Pawn.Position,map);}
    if(original?.Spawned==true&&original.Map==map)
    {
     foreach(var cell in GenRadial.RadialCellsAround(Pawn.Position,2.5f,true).Where(c=>c.InBounds(map)))
      foreach(var enemy in cell.GetThingList(map).OfType<Pawn>().Where(p=>p!=Pawn&&!p.Dead&&p.HostileTo(original)).ToArray())
      {var rootCell=WoodCombat.RootCell(enemy.Position,map);if(rootCell.IsValid)MokutonEntities.Spawn(original,ArtId,"NS_WoodRoot",rootCell,enemy,WoodBindFlags.Movement,duration:120);}
    }
   }
  }
  private void ExposeWoodLease()
  {Scribe_Values.Look(ref woodLeaseId,"woodLeaseId");Scribe_Values.Look(ref woodLevel,"woodLeaseLevel",1);Scribe_Values.Look(ref woodBorn,"woodLeaseBorn");Scribe_Values.Look(ref woodExpires,"woodLeaseExpires");Scribe_Values.Look(ref colonistWorkInitialized,"woodCloneColonistWorkInitialized",false);if(Scribe.mode==LoadSaveMode.PostLoadInit){leaseRegistered=leaseDismissed=false;}}
 }
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.Destroy))]
 internal static class WoodCloneExternalDismiss
 {static void Prefix(Pawn __instance){__instance.health?.hediffSet?.hediffs.FirstOrDefault(h=>h.def.defName=="SC_WoodCloneHediff")?.TryGetComp<HediffComp_WoodClone>()?.BeforeWoodDismiss();}}
 [HarmonyPatch(typeof(Pawn),"get_HealthScale")]
 internal static class WoodCloneLevelDurability
 {static void Postfix(Pawn __instance,ref float __result){var lease=__instance.health?.hediffSet?.hediffs.FirstOrDefault(h=>h.def.defName=="SC_WoodCloneHediff")?.TryGetComp<HediffComp_WoodClone>();if(lease!=null)__result*=1f+.15f*(lease.woodLevel-1);}}
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.WorkTypeIsDisabled))]
 internal static class WoodCloneWorkScope
 {
  static void Postfix(Pawn __instance,WorkTypeDef __0,ref bool __result)
  {if(!Mokuton.Config.cloneWork&&CloneCreationRules.IsWoodClone(__instance))__result=true;}
 }
}
