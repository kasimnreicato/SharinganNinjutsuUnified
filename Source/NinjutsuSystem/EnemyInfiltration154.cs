using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
 public sealed class InfiltrationRecord154:IExposable
 {
  public Pawn actor,target;public int started,phase;
  public void ExposeData(){Scribe_References.Look(ref actor,"actor");Scribe_References.Look(ref target,"target");Scribe_Values.Look(ref started,"started");Scribe_Values.Look(ref phase,"phase");}
 }
 public static class EnemyInfiltration154
 {
  public const float CopyRange=40f,RevealRange=20f,StrikeRange=3f;
  static readonly MethodInfo ResetTurret=AccessTools.Method(typeof(Building_TurretGun),"ResetCurrentTarget");
  public static bool RealEnemy(Pawn p)=>p?.Spawned==true&&!p.Dead&&!p.Downed&&!p.IsPrisoner&&!p.InMentalState&&
   p.Faction!=null&&!p.Faction.IsPlayer&&p.Faction.HostileTo(Faction.OfPlayer);
  public static bool Masked(Pawn p)=>RealEnemy(p)&&TransformationUtility.Comp(p)?.Disguise?.Faction?.IsPlayer==true;
  public static bool Candidate(Pawn p)=>RealEnemy(p)&&p.RaceProps.Humanlike&&p.abilities!=null&&p.jobs!=null&&
   !CloneTacticsPolicy.IsClone(p)&&!FiveElementUtility.Restrained(p)&&p.stances?.stunner?.Stunned!=true;
  public static bool UsesTactic(Pawn p)=>p!=null&&(uint)p.thingIDNumber%3u==0;
  public static bool HasInsight(Pawn p)=>p?.Faction?.IsPlayer==true&&!p.Dead&&!p.Downed&&p.Awake()&&
   p.health.capacities.CapableOf(PawnCapacityDefOf.Sight)&&(NinjaBloodlines.CanPierceStealth(p)||p.health.hediffSet.hediffs.Any(h=>
    (h.def.defName=="SC_TripleTomoeHediff"||h.def.defName=="SC_MangekyoHediff"||
     h.def.defName=="SC_EternalMangekyoHediff"||h.def.defName=="SC_RinneganHediff")&&
    (h.Part==null||!p.health.hediffSet.PartIsMissing(h.Part))));
  public static Pawn Detector(Pawn actor)=>actor?.Map?.mapPawns.AllPawnsSpawned.FirstOrDefault(p=>HasInsight(p)&&
   p.Position.DistanceToSquared(actor.Position)<=RevealRange*RevealRange&&GenSight.LineOfSight(p.Position,actor.Position,actor.Map,true));
  public static void Refresh(Pawn p)
  {
   if(p?.Spawned!=true)return;
   p.Map.attackTargetsCache.UpdateTarget(p);
   foreach(var turret in p.Map.listerThings.AllThings.OfType<Building_TurretGun>())
    if(turret.CurrentTarget.Thing==p&&!turret.HostileTo(p)){turret.AttackVerb?.Reset();ResetTurret?.Invoke(turret,null);}
  }
  public static void Broken(Pawn p)
  {
   var record=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_Infiltration154>(p?.Map))?.Find(p);
   if(record!=null)record.phase=2;
   Refresh(p);
  }
  public static bool Handle(Pawn p)
  {
   if(!RealEnemy(p)||EliteRaid162.Member(p))return false;
   var manager=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_Infiltration154>(p.Map));
   if(manager==null)return false;
   if(manager.Find(p) is InfiltrationRecord154 old)return old.phase<2&&RealEnemy(p);
   if(!Candidate(p)||!UsesTactic(p)||p.stances.FullBodyBusy||p.CurJob?.ability!=null||
    NinjutsuCastFeedback.TryGet(p,out _,out _))return false;
   string job=p.CurJobDef?.defName;
   if(job!=null&&(job.StartsWith("Flee")||job.StartsWith("ExitMap")||job=="Kidnap"))return false;
   var ability=p.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail("NS_Transformation"));
   var effect=ability?.EffectComps?.OfType<CompAbilityEffect_Transformation>().FirstOrDefault();
   if(effect==null||!ability.CanCast||!ChakraUtility.CanPay(p,effect.Props.chakraCost))return false;
   Pawn target=p.Map.mapPawns.AllPawnsSpawned.Where(t=>t.Faction?.IsPlayer==true&&t.RaceProps.Humanlike&&
    !t.Dead&&!t.Downed&&p.Position.DistanceToSquared(t.Position)>64f&&
    p.Position.DistanceToSquared(t.Position)<=CopyRange*CopyRange&&
    GenSight.LineOfSight(p.Position,t.Position,p.Map,true)&&p.CanReach(t,PathEndMode.Touch,Danger.Deadly))
    .OrderBy(t=>p.Position.DistanceToSquared(t.Position)).FirstOrDefault();
   if(target==null)return false;
   manager.records.Add(new InfiltrationRecord154{actor=p,target=target,started=Find.TickManager.TicksGame});
   p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,300),JobCondition.InterruptForced);
   effect.Apply(target,target);
   ability.StartCooldown(300);
   return true;
  }
  public static void Expose(Pawn actor,Pawn detector=null)
  {
   TransformationUtility.Break(actor);
   Broken(actor);
   if(detector!=null)Messages.Message("NID_Revealed154".Translate(detector.LabelShort,actor.LabelShort),actor,MessageTypeDefOf.ThreatSmall,false);
  }
 }
 public sealed class MapComponent_Infiltration154:MapComponent
 {
  public List<InfiltrationRecord154> records=new List<InfiltrationRecord154>();bool primed;
  public MapComponent_Infiltration154(Map map):base(map){}
  public InfiltrationRecord154 Find(Pawn p)=>records.FirstOrDefault(r=>r.actor==p);
  public override void ExposeData(){Scribe_Collections.Look(ref records,"enemyInfiltration154",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit)records??=new List<InfiltrationRecord154>();}
  public override void MapComponentTick()
  {
   if(Verse.Find.TickManager.TicksGame%30!=0)return;
   var pawns=map.mapPawns.AllPawnsSpawned.ToList();
   if(!primed){primed=true;foreach(var p in pawns.Where(p=>TransformationUtility.Comp(p)!=null))EnemyInfiltration154.Refresh(p);}
   foreach(Pawn p in pawns.Where(EnemyInfiltration154.Masked))
    if(EnemyInfiltration154.Detector(p) is Pawn detector)EnemyInfiltration154.Expose(p,detector);
   foreach(var r in records.ToList())
   {
    Pawn p=r.actor;
    if(p?.Spawned!=true||p.Map!=map){records.Remove(r);continue;}
    if(r.phase>=2)continue;
    if(!EnemyInfiltration154.RealEnemy(p)||FiveElementUtility.Restrained(p)){EnemyInfiltration154.Expose(p);continue;}
    if(!EnemyInfiltration154.Masked(p)){
     if(Verse.Find.TickManager.TicksGame-r.started>240)r.phase=2;
     continue;
    }
    Pawn nearby=pawns.Where(t=>t.Faction?.IsPlayer==true&&t.RaceProps.Humanlike&&!t.Dead&&!t.Downed&&
     p.Position.DistanceToSquared(t.Position)<=EnemyInfiltration154.StrikeRange*EnemyInfiltration154.StrikeRange&&
     GenSight.LineOfSight(p.Position,t.Position,map,true)).OrderBy(t=>p.Position.DistanceToSquared(t.Position)).FirstOrDefault();
    if(nearby!=null){
     EnemyInfiltration154.Expose(p);
     p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.AttackMelee,nearby),JobCondition.InterruptForced);
     continue;
    }
    if(r.target?.Spawned!=true||r.target.Map!=map||r.target.Dead||r.target.Downed){EnemyInfiltration154.Expose(p);continue;}
    r.phase=1;
    if(p.CurJobDef?.defName!="NS_DisguiseApproach154")
     p.jobs.StartJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_DisguiseApproach154"),r.target),JobCondition.InterruptForced);
   }
  }
 }
 public sealed class JobDriver_DisguiseApproach154:JobDriver
 {
  public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
  protected override IEnumerable<Toil> MakeNewToils()
  {
   this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
   AddEndCondition(()=>EnemyInfiltration154.Masked(pawn)?JobCondition.Ongoing:JobCondition.Incompletable);
   yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
  }
 }
 [HarmonyPatch(typeof(GenHostility),nameof(GenHostility.HostileTo),new[]{typeof(Thing),typeof(Faction)})]
 internal static class DisguiseFactionRecognition154
 {
  static bool Prefix(Thing __0,Faction __1,ref bool __result)
  {if(__0 is Pawn pawn&&TransformationUtility.Comp(pawn)?.Disguise?.Faction is Faction mask&&mask==__1){__result=false;return false;}return true;}
 }
 [HarmonyPatch(typeof(PawnNameColorUtility),nameof(PawnNameColorUtility.PawnNameColorOf))]
 internal static class DisguiseNameColor154
 {static void Postfix(Pawn pawn,ref Color __result){if(EnemyInfiltration154.Masked(pawn))__result=Color.white;}}
 [HarmonyPatch(typeof(Pawn),"get_LabelShort")]
 internal static class DisguiseName154
 {static void Postfix(Pawn __instance,ref string __result){if(EnemyInfiltration154.Masked(__instance))__result=TransformationUtility.Comp(__instance).Disguise.LabelShort;}}
}
