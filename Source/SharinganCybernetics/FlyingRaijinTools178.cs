using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace SharinganCybernetics
{
 public sealed class GameComponent_RaijinEquipment178:GameComponent
 {
  List<Pawn> equipped=new List<Pawn>();
  public GameComponent_RaijinEquipment178(Game game){}
  public static GameComponent_RaijinEquipment178 Current=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_RaijinEquipment178>(CurrentGame));
  static Game CurrentGame=>Verse.Current.Game;
  public bool Ready(Pawn p)=>equipped.Contains(p);
  public void Equip(Pawn p){if(!equipped.Contains(p))equipped.Add(p);}
  public override void ExposeData(){Scribe_Collections.Look(ref equipped,"raijinToolsEquipped178",LookMode.Reference);if(Scribe.mode==LoadSaveMode.PostLoadInit){equipped??=new List<Pawn>();equipped.RemoveAll(p=>p==null||p.Destroyed);}}
 }
 public static class FlyingRaijinTools178
 {
  public const string Item="SC_FlyingRaijinKunaiTool",Lodged="SC_FlyingRaijinKunaiLodged",Projectile="SC_FlyingRaijinKunaiProjectile";
  public static string T(string key,params object[] args)=>NinjaLocalization.T("NRT_"+key,args);
  public static IEnumerable<Thing> Held(Pawn p)=>NinjaInventoryTools.Held(p);
  public static int Count(Pawn p)=>Held(p).Where(t=>t.def.defName==Item&&!t.Destroyed).Sum(t=>t.stackCount);
  public static bool Usable(Pawn p)=>p?.Spawned==true&&!p.Dead&&!p.Downed&&!p.InMentalState&&p.IsColonistPlayerControlled&&FlyingRaijinLearning.CanUse(p,out _);
  public static bool CanEtch(Pawn p,LocalTargetInfo target)=>p?.Spawned==true&&target.IsValid&&target.Cell.InBounds(p.Map)&&p.Position.DistanceToSquared(target.Cell)<=2&&
   (target.Pawn!=null?target.Pawn.Spawned&&target.Pawn.Map==p.Map:target.Cell.Standable(p.Map))&&GenSight.LineOfSight(p.Position,target.Cell,p.Map);
  public static bool CanCraft(Pawn p,Thing ordinary)=>Usable(p)&&!CloneCreationRules.IsTemporaryClone(p)&&ordinary!=null&&!ordinary.Destroyed&&ordinary.def.defName=="NS_Kunai"&&
   (Held(p).Contains(ordinary)||ordinary.Spawned&&ordinary.Map==p.Map&&p.Position.AdjacentTo8WayOrInside(ordinary.Position));
  public static bool Craft(Pawn p,Thing ordinary)
  {
   if(!CanCraft(p,ordinary))return false;
   var made=ThingMaker.MakeThing(ThingDef.Named(Item));
   if(!p.inventory.innerContainer.TryAdd(made,false)){made.Destroy();return false;}
   NinjaInventoryTools.Consume(ordinary);return true;
  }
  public static bool CanThrow(Pawn p,IntVec3 cell)=>Usable(p)&&GameComponent_RaijinEquipment178.Current?.Ready(p)==true&&Count(p)>0&&cell.InBounds(p.Map)&&cell.Standable(p.Map)&&
   p.Position.DistanceToSquared(cell)<=32*32&&GenSight.LineOfSight(p.Position,cell,p.Map,true);
  public static bool Throw(Pawn p,IntVec3 cell)
   =>Throw(p,new LocalTargetInfo(cell));
  public static bool Throw(Pawn p,LocalTargetInfo target)
  {
   IntVec3 cell=target.Cell;
   if(!CanThrow(p,cell))return false;
   var item=Held(p).First(t=>t.def.defName==Item&&!t.Destroyed);
   var shot=(Projectile)ThingMaker.MakeThing(ThingDef.Named(Projectile));
   try{GenSpawn.Spawn(shot,p.Position,p.Map);shot.Launch(p,p.DrawPos,target,target,ProjectileHitFlags.All,false,item);}
   catch{if(!shot.Destroyed)shot.Destroy();throw;}
   NinjaInventoryTools.Consume(item);return true;
  }
  public static Thing Land(Pawn owner,IntVec3 cell,Map map)
  {
   if(owner==null||map==null||!cell.InBounds(map))return null;
   if(!cell.Standable(map)||cell.GetThingList(map).Any(t=>t.def.defName==Lodged))
   {var loose=ThingMaker.MakeThing(ThingDef.Named(Item));if(!GenPlace.TryPlaceThing(loose,cell,map,ThingPlaceMode.Near))loose.Destroy();return null;}
   var mark=GenSpawn.Spawn(ThingDef.Named(Lodged),cell,map);
   mark.TryGetComp<CompFlyingRaijinMarkThing>().Caster=FlyingRaijinUtility.SharedOwner(owner);
   FlyingRaijinUtility.PlayMarkSound(cell,map);return mark;
  }
  public static bool Recover(Pawn p,Thing mark)
  {
   if(p?.Spawned!=true||!p.IsColonistPlayerControlled||p.Downed||mark?.Spawned!=true||mark.Map!=p.Map||mark.def.defName!=Lodged||!p.Position.AdjacentTo8WayOrInside(mark.Position))return false;
   var item=ThingMaker.MakeThing(ThingDef.Named(Item));
   if(!p.inventory.innerContainer.TryAdd(item,false)){item.Destroy();return false;}
   mark.Destroy();return true;
  }
  public static void ChooseCraft(Pawn p)
  {
   var choices=Held(p).Where(t=>t.def.defName=="NS_Kunai"&&!t.Destroyed).Concat(p.Map.listerThings.ThingsOfDef(ThingDef.Named("NS_Kunai")).Where(t=>!t.IsForbidden(p)&&p.CanReserveAndReach(t,PathEndMode.Touch,Danger.Some))).Distinct()
    .Select(t=>new FloatMenuOption(t.LabelCap,()=>p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("SC_CraftRaijinKunai178"),t)))).ToList();
   if(choices.Count==0)choices.Add(new FloatMenuOption(T("NeedKunai"),null));Find.WindowStack.Add(new FloatMenu(choices));
  }
  public static IEnumerable<Gizmo> Commands(Pawn p)
  {
   if(!Usable(p))yield break;
   if(!CloneCreationRules.IsTemporaryClone(p))yield return new Command_RaijinCraft178{defaultLabel=T("Craft"),defaultDesc=T("CraftHelp"),icon=ThingDef.Named(Item).uiIcon,action=()=>ChooseCraft(p)};
   if(Count(p)<=0)yield break;
   bool ready=GameComponent_RaijinEquipment178.Current.Ready(p);
   yield return new Command_RaijinKunai178{countLabel=Count(p).ToString(),defaultLabel=T(ready?"Throw":"Equip"),defaultDesc=T("ToolHelp"),icon=ThingDef.Named(Item).uiIcon,action=()=>{
    if(!ready){GameComponent_RaijinEquipment178.Current.Equip(p);return;}
    Find.WindowStack.Add(new Window_RaijinVolley205(p));
   }};
  }
  public static IEnumerable<FloatMenuOption> Options(Pawn p,Thing t)
  {
   if(p?.Spawned!=true||!p.IsColonistPlayerControlled||p.Downed||t?.Spawned!=true||t.Map!=p.Map)yield break;
   if(t.def.defName==Item){var j=JobMaker.MakeJob(JobDefOf.TakeInventory,t);j.count=t.stackCount;yield return new FloatMenuOption(T("Carry"),()=>p.jobs.TryTakeOrderedJob(j));}
   if(t.def.defName==Lodged&&p.CanReserveAndReach(t,PathEndMode.Touch,Danger.Some))yield return new FloatMenuOption(T("Recover"),()=>p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("SC_RecoverRaijinKunai178"),t)));
  }
 }
 public sealed class Command_RaijinCraft178:Command_Action{}
 public sealed class Command_RaijinKunai178:Command_Action{public string countLabel;public override string TopRightLabel=>countLabel;}
 public sealed class Projectile_RaijinKunai178:Projectile
 {
  protected override void DrawAt(Vector3 drawLoc,bool flip=false)
  {Graphics.DrawMesh(MeshPool.GridPlane(def.graphicData.drawSize),drawLoc,ExactRotation*Quaternion.AngleAxis(180,Vector3.up),DrawMat,0);Comps_PostDraw();}
  protected override void Impact(Thing hitThing,bool blockedByShield=false)
  {
   var map=Map;var at=hitThing?.Spawned==true?hitThing.Position:Position;var p=Launcher as Pawn;
   if(!blockedByShield&&hitThing is Pawn target&&!target.Dead&&target.Map==map)Raijin205.Lodge(p,target);
   else FlyingRaijinTools178.Land(p,at,map);
   Destroy(DestroyMode.Vanish);
  }
 }
 public sealed class JobDriver_CraftRaijinKunai178:JobDriver
 {
  public override bool TryMakePreToilReservations(bool errorOnFailed)=>job.targetA.Thing?.Spawned!=true||pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
  protected override IEnumerable<Toil> MakeNewToils()
  {
   this.FailOn(()=>!FlyingRaijinTools178.Usable(pawn)||job.targetA.Thing==null||job.targetA.Thing.Destroyed);
   if(job.targetA.Thing.Spawned)yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
   yield return Toils_General.Wait(120);
   yield return Toils_General.Do(()=>FlyingRaijinTools178.Craft(pawn,job.targetA.Thing));
  }
 }
 public sealed class JobDriver_ThrowRaijinKunai178:JobDriver
 {
  public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
  protected override IEnumerable<Toil> MakeNewToils()
  {this.FailOn(()=>!FlyingRaijinTools178.CanThrow(pawn,job.targetA.Cell));yield return Toils_General.Wait(20);yield return Toils_General.Do(()=>FlyingRaijinTools178.Throw(pawn,job.targetA.Cell));}
 }
 public sealed class JobDriver_RecoverRaijinKunai178:JobDriver
 {
  public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
  protected override IEnumerable<Toil> MakeNewToils()
  {this.FailOnDespawnedOrNull(TargetIndex.A);yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);yield return Toils_General.Do(()=>FlyingRaijinTools178.Recover(pawn,job.targetA.Thing));}
 }
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
 public static class RaijinToolGizmos178
 {public static void Postfix(Pawn __instance,ref IEnumerable<Gizmo> __result)=>__result=__result.Concat(FlyingRaijinTools178.Commands(__instance));}
#if RIMWORLD_1_7
 public sealed class FloatMenuOptionProvider_RaijinTool178:FloatMenuOptionProvider
 {
  protected override bool Drafted=>true;protected override bool Undrafted=>true;protected override bool Multiselect=>false;
  public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing,FloatMenuContext context)=>FlyingRaijinTools178.Options(context.FirstSelectedPawn,clickedThing);
 }
#else
 [HarmonyPatch(typeof(Thing),nameof(Thing.GetFloatMenuOptions))]
 public static class RaijinToolMenus178
 {public static void Postfix(Thing __instance,Pawn selPawn,ref IEnumerable<FloatMenuOption> __result)=>__result=__result.Concat(FlyingRaijinTools178.Options(selPawn,__instance));}
#endif
}
