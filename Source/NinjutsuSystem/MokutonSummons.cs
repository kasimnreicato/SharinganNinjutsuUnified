using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
 public sealed class Pawn_WoodSummon:Pawn
 {
  public override void DynamicDrawPhaseAt(DrawPhase phase,Vector3 drawLoc,bool flip=false) { }
  public override void Kill(DamageInfo? dinfo,Hediff exactCulprit=null)
  {var c=this.TryGetComp<CompWoodConstruct>();if(c!=null)c.Dismiss();else Destroy(DestroyMode.Vanish);}
  public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
  {base.Destroy(DestroyMode.Vanish);if(Find.WorldPawns?.Contains(this)==true)Find.WorldPawns.RemovePawn(this);}
 }
 [StaticConstructorOnStartup]
 public static class WoodSummons
 {
  static WoodSummons()
  {
   MokutonEntityEffects.Register(WoodArt.Dragon,Dragon);
   MokutonEntityEffects.Register(WoodArt.Golem,Combat);
   MokutonEntityEffects.Register(WoodArt.Buddha,Combat);
  }
  public static Pawn Spawn(Pawn owner,WoodArtDef art,IntVec3 cell,Pawn target=null)
  {
   if(!WoodCombat.Free(cell,owner.Map))return null;
   int clearance=art.art==WoodArt.Buddha?3:art.art==WoodArt.Golem?2:0;
   if(GenRadial.RadialCellsAround(cell,clearance,true).Any(c=>!WoodCombat.Free(c,owner.Map)))return null;
   string kind=art.art==WoodArt.Buddha?"NS_WoodBuddhaEntity":art.art==WoodArt.Golem?"NS_WoodGolemEntity":"NS_WoodDragonPawn";
   var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed(kind),owner.Faction,forceGenerateNewPawn:true,forceNoGear:true,canGeneratePawnRelations:false,fixedBiologicalAge:1,fixedChronologicalAge:1));
   if(p==null)return null;var comp=p.TryGetComp<CompWoodConstruct>();
   if(comp==null){p.Destroy();return null;}
   comp.Initialize(owner,art.defName,Mokuton.Level(owner,art.defName),art.art==WoodArt.Dragon?target:null);
   if(art.art==WoodArt.Dragon)comp.combatTarget=target;
   GenSpawn.Spawn(p,cell,owner.Map,owner.Rotation);
   if(art.art==WoodArt.Buddha)SyncAssault(owner);
   return p;
  }
  public static void SyncAssault(Pawn owner)
  {
   var def=DefDatabase<AbilityDef>.GetNamedSilentFail("NS_WoodBuddhaAssault");if(def==null||owner.abilities==null)return;
   if(WoodAdvanced.Buddha(owner)!=null){if(owner.abilities.GetAbility(def)==null)owner.abilities.GainAbility(def);}
   else if(owner.abilities.GetAbility(def)!=null)owner.abilities.RemoveAbility(def);
  }
  private static void Pick(CompWoodConstruct comp)
  {
   var pawn=comp.parent as Pawn;if(pawn==null||pawn.Downed){comp.Dismiss();return;}
   if(BuddhaMarch.Handles(comp)&&comp.marchGoal.IsValid)return;
   if(comp.combatTarget?.Spawned==true&&!comp.combatTarget.Destroyed&&comp.combatTarget.Map==pawn.Map&&!(comp.combatTarget is Pawn p&&p.Dead)&&comp.manualOrder)return;
   if(comp.combatTarget?.Spawned==true&&comp.combatTarget.Map==pawn.Map&&!(comp.combatTarget is Pawn old&&old.Dead))return;
   comp.manualOrder=false;
   var foes=pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>p!=pawn&&!p.Dead&&!p.Downed&&p.HostileTo(comp.caster)).Cast<Thing>()
    .Concat(pawn.Map.listerBuildings.allBuildingsNonColonist.Where(b=>b.HostileTo(comp.caster))).OrderBy(t=>t.Position.DistanceToSquared(pawn.Position)).Take(12);
   comp.combatTarget=foes.FirstOrDefault(t=>BuddhaMarch.Handles(comp)||pawn.CanReach(t,PathEndMode.Touch,Danger.Deadly));
  }
  private static void Combat(CompWoodConstruct comp)
  {
   Pick(comp);if(!comp.Valid)return;
   if(comp.Art.art!=WoodArt.Buddha)return;
   SyncAssault(comp.caster);
   if(comp.salvo<=0)return;
   if(!comp.aimCell.InBounds(comp.parent.Map)){comp.salvo=0;return;}
   comp.salvo--;var map=comp.parent.Map;var hit=new HashSet<Thing>();
   foreach(var cell in GenRadial.RadialCellsAround(comp.aimCell,comp.radius,true))
   {
    if(!cell.InBounds(map))continue;
    foreach(var t in cell.GetThingList(map).ToArray())
    {
     if(!hit.Add(t)||t==comp.caster||t==comp.parent||!t.def.useHitPoints&&!(t is Pawn)||t.TryGetComp<CompWoodConstruct>()?.caster==comp.caster)continue;
     var assault=Mokuton.Art("NS_WoodBuddhaAssault");WoodCombat.Hit(comp.caster,t,assault,comp.level,assault.damage);
     if(t is Pawn p&&!p.Dead&&p.Spawned)
     {var delta=p.Position-comp.aimCell;var next=p.Position+new IntVec3(Math.Sign(delta.x),0,Math.Sign(delta.z));if(next!=p.Position&&next.InBounds(map)&&next.Walkable(map)&&next.GetFirstPawn(map)==null)NinjaKnockbackMovement.Move(p,next);}
    }
   }
   WoodCombatPresentation.Palms(comp);
   if(Mokuton.Config.visualQuality>0&&Find.CurrentMap==map)Find.CameraDriver?.shaker.DoShake(Mokuton.Art("NS_WoodBuddhaAssault").assaultShake);
   if(comp.salvo==0)comp.state=WoodEntityState.Growing;
  }
  private static void Dragon(CompWoodConstruct comp)
  {
   if(!(comp.parent is Pawn pawn)||pawn.Downed){comp.Dismiss();return;}
   if(comp.target?.Spawned!=true||comp.target.Dead){comp.Dismiss();return;}
   comp.combatTarget=comp.target;
   if(pawn.Position.DistanceTo(comp.target.Position)>3.2f){comp.state=WoodEntityState.Moving;return;}
   comp.state=WoodEntityState.Binding;comp.binding=WoodBindFlags.Movement|WoodBindFlags.Chakra;
   if(WoodAdvanced.HasBeast(comp.target)){comp.binding|=WoodBindFlags.Attacks;WoodAdvanced.Seal(comp.target,90);}
   comp.Bind(comp.target,comp.binding);
   var pool=ChakraUtility.Comp(comp.target);float amount=(pool?.Maximum??0)*Mokuton.Config.DragonDrain*comp.Art.effectInterval/60f*comp.Art.At(comp.Art.powerLevels,comp.level);
   float drained=ChakraUtility.SpendChakra(comp.target,amount);
   if(drained>0f)WoodVisuals.Emit(pawn.Map,WoodMotion.Absorb,comp.target.DrawPos,pawn.DrawPos,1.2f);
   // Absorption maintains the dragon, never credits the caster. Extension has a hard 2x lifetime cap.
   if(drained>0)comp.expiresAt=Math.Min(comp.bornTick+Mathf.RoundToInt(comp.Art.duration*comp.Art.At(comp.Art.durationLevels,comp.level)*Mokuton.Config.duration*2),comp.expiresAt+Mathf.RoundToInt(comp.Art.effectInterval*Mathf.Clamp01(drained/Mathf.Max(1,amount))));
  }
  public static IEnumerable<Gizmo> Commands(CompWoodConstruct comp)
  {
   yield return new Command_Target{defaultLabel="MW_SummonAttack".Translate(),defaultDesc="MW_SummonAttackHelp".Translate(),icon=ContentFinder<Texture2D>.Get(comp.Art.iconPath),targetingParams=TargetingParameters.ForAttackAny(),action=target=>{
    if(target.Thing?.Spawned!=true||target.Thing.Map!=comp.parent.Map)return;
    comp.combatTarget=target.Thing;comp.manualOrder=true;comp.marchGoal=IntVec3.Invalid;comp.marchLineEnd=IntVec3.Invalid;if(comp.Art.art==WoodArt.Dragon&&target.Pawn!=null){if(comp.target!=null)WoodBindings.Detach(comp.target,comp.parent);comp.target=target.Pawn;comp.binding=0;}
    (comp.parent as Pawn)?.jobs?.StopAll();}};
   if(comp.Art.art==WoodArt.Buddha)
   {
    yield return new Command_Target{defaultLabel="MW_BuddhaMarch".Translate(),defaultDesc="MW_BuddhaMarchHelp".Translate(),icon=ContentFinder<Texture2D>.Get(comp.Art.iconPath),targetingParams=new TargetingParameters{canTargetLocations=true,canTargetPawns=false,canTargetBuildings=true},action=target=>BuddhaMarch.Order(comp,target.Cell)};
    yield return new Command_Target{defaultLabel="MW_BuddhaAssault".Translate(),defaultDesc="MW_BuddhaAssaultHelp".Translate(comp.charges),icon=ContentFinder<Texture2D>.Get(comp.Art.iconPath),targetingParams=new TargetingParameters{canTargetLocations=true,canTargetPawns=true,canTargetBuildings=true},action=target=>{
    SyncAssault(comp.caster);var a=comp.caster.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_WoodBuddhaAssault"));if(a?.CanCast==true)a.QueueCastingJob(target,LocalTargetInfo.Invalid);}};
   }
  }
 }
 public sealed class JobGiver_WoodSummon:ThinkNode_JobGiver
 {
  protected override Job TryGiveJob(Pawn pawn)
  {
   var c=pawn.TryGetComp<CompWoodConstruct>();if(c==null||!c.Valid)return JobMaker.MakeJob(JobDefOf.Wait,60);
   if(c.combatTarget?.Spawned!=true||c.combatTarget.Map!=pawn.Map)return JobMaker.MakeJob(JobDefOf.Wait,60);
   if(BuddhaMarch.Handles(c)&&pawn.Position.DistanceToSquared(c.combatTarget.Position)>4)return JobMaker.MakeJob(JobDefOf.Wait,15);
   if(c.Art.art==WoodArt.Dragon)
   {if(pawn.Position.DistanceTo(c.combatTarget.Position)<=3)return JobMaker.MakeJob(JobDefOf.Wait,30);var go=JobMaker.MakeJob(JobDefOf.Goto,c.combatTarget);go.expiryInterval=120;go.locomotionUrgency=LocomotionUrgency.Sprint;return go;}
   var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_WoodSummonStrike"),c.combatTarget);job.expiryInterval=240;job.checkOverrideOnExpire=true;return job;
  }
 }
 public sealed class JobDriver_WoodSummonStrike:JobDriver
 {
  public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
  protected override IEnumerable<Toil> MakeNewToils()
  {
   this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
   if(!BuddhaMarch.Handles(pawn.TryGetComp<CompWoodConstruct>()))
    yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
   var hit=ToilMaker.MakeToil();hit.defaultCompleteMode=ToilCompleteMode.Delay;hit.defaultDuration=180;
   hit.tickAction=()=>{
    var c=pawn.TryGetComp<CompWoodConstruct>();if(c==null||!c.Valid){EndJobWith(JobCondition.Incompletable);return;}
    if(Find.TickManager.TicksGame<c.nextAttackTick)return;
    if(pawn.Position.DistanceTo(TargetA.Cell)>3){EndJobWith(JobCondition.Succeeded);return;}
    c.nextAttackTick=Find.TickManager.TicksGame+Mathf.Max(15,c.Art.meleeInterval);
    var center=TargetA.Cell;var seen=new HashSet<Thing>();
    foreach(var cell in GenRadial.RadialCellsAround(center,Mathf.Min(c.Art.meleeRadius,c.radius),true))
    {if(!cell.InBounds(pawn.Map))continue;foreach(var t in cell.GetThingList(pawn.Map).ToArray())if(t!=pawn&&t!=c.caster&&seen.Add(t)&&(t is Pawn||t.def.useHitPoints)&&(t==TargetA.Thing||t.HostileTo(c.caster)))WoodCombat.Hit(c.caster,t,c.Art,c.level,c.Art.damage);}
    WoodVisuals.Emit(pawn.Map,WoodMotion.Fist,pawn.DrawPos+new Vector3(0,0,.9f),center.ToVector3Shifted(),1.25f);
   };yield return hit;
  }
 }
}
