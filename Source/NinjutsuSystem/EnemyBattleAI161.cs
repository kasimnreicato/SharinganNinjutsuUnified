using System;
using System.Reflection;
using HarmonyLib;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
 public sealed class EnemyBattleState161:IExposable
 {
  public Pawn actor,target;public int nextMove,nextSupport,lastCast=-10000,claimUntil;
  public string lastArt,previousArt;
  public void ExposeData(){
   Scribe_References.Look(ref actor,"actor");Scribe_References.Look(ref target,"target");
   Scribe_Values.Look(ref nextMove,"nextMove");Scribe_Values.Look(ref nextSupport,"nextSupport");
   Scribe_Values.Look(ref lastCast,"lastCast",-10000);Scribe_Values.Look(ref claimUntil,"claimUntil");
   Scribe_Values.Look(ref lastArt,"lastArt");Scribe_Values.Look(ref previousArt,"previousArt");
  }
 }
 public sealed class MapComponent_EnemyBattle161:MapComponent
 {
  public List<EnemyBattleState161> states=new List<EnemyBattleState161>();
  int crowdTick=-1;readonly Dictionary<long,int> crowds=new Dictionary<long,int>();
  public MapComponent_EnemyBattle161(Map m):base(m){}
  public int Crowd(Pawn p,Pawn t){
   int now=Find.TickManager.TicksGame;if(crowdTick!=now){crowdTick=now;crowds.Clear();}
   long key=((long)p.thingIDNumber<<32)|(uint)t.thingIDNumber;if(crowds.TryGetValue(key,out int n))return n;
   n=map.mapPawns.AllPawnsSpawned.Count(e=>!e.Dead&&!e.Downed&&e.HostileTo(p)&&e.Position.InHorDistOf(t.Position,4.5f)&&GenSight.LineOfSight(t.Position,e.Position,map,true));
   crowds[key]=n;return n;
  }
  public EnemyBattleState161 For(Pawn p){var s=states.FirstOrDefault(x=>x.actor==p);if(s==null){s=new EnemyBattleState161{actor=p};states.Add(s);}return s;}
  public override void ExposeData(){Scribe_Collections.Look(ref states,"enemyBattle161",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit)states??=new List<EnemyBattleState161>();}
  public override void MapComponentTick(){if(Find.TickManager.TicksGame%600==0)states.RemoveAll(s=>s.actor?.Spawned!=true||s.actor.Map!=map||s.actor.Dead);}
 }
 public static class EnemyBattleAI161
 {
  static readonly FieldInfo EyeCosts=AccessTools.Field(AccessTools.TypeByName("SharinganCybernetics.SharinganAbilitySoundPatch"),"PsyfocusCosts");
  static readonly MethodInfo EyeCanPay=AccessTools.Method(AccessTools.TypeByName("SharinganCybernetics.OcularPowerUtility"),"CanPay");
  static bool Resources(Ability a){
   if(!a.def.defName.StartsWith("SC_"))return true;
   var costs=EyeCosts?.GetValue(null) as IDictionary<string,float>;
   if(costs==null||!costs.TryGetValue(a.def.defName,out float focus)||focus<=0)return true;
   return EyeCanPay!=null&&(bool)EyeCanPay.Invoke(null,new object[]{a.pawn,focus,false});
  }
  static int Now=>Find.TickManager.TicksGame;
  static MapComponent_EnemyBattle161 Manager(Pawn p)=>(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EnemyBattle161>(p?.Map));
  public static EnemyBattleState161 State(Pawn p)=>Manager(p)?.For(p);
  public static bool Ready(Pawn p)=>EnemyInfiltration154.RealEnemy(p)&&p.jobs!=null&&p.abilities!=null&&
   !CloneTacticsPolicy.IsClone(p)&&!EnemyInfiltration154.Masked(p)&&!FiveElementUtility.Restrained(p)&&
   p.stances?.FullBodyBusy!=true&&p.stances?.stunner?.Stunned!=true&&p.CurJob?.ability==null&&p.CurJob?.playerForced!=true&&
   !NinjutsuCastFeedback.TryGet(p,out _,out _)&&(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(p.Map)).Busy(p)!=true&&
   (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(p.Map)).Busy(p)!=true&&(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(p.Map)).Busy(p)!=true&&
   (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(p.Map)).Busy(p)!=true&&!Leaving(p);
  static bool Leaving(Pawn p){string id=p.CurJobDef?.defName;return p.CurJob?.exitMapOnArrival==true||id=="NS_HunterCarryExit158"||id=="Kidnap"||id!=null&&(id.StartsWith("Flee")||id.StartsWith("ExitMap"));}
  public static bool Enemy(Pawn p,Pawn t)=>t!=null&&t!=p&&t.Spawned&&t.Map==p.Map&&!t.Dead&&!t.Downed&&t.HostileTo(p)&&
   !t.ThreatDisabled(p)&&!InvisibilityUtility.IsPsychologicallyInvisible(t)&&GenSight.LineOfSight(p.Position,t.Position,p.Map,true);
  public static bool Controlled(Pawn t)=>t?.stances?.stunner?.Stunned==true||FiveElementUtility.Restrained(t);
  public static List<Pawn> Targets(Pawn p,IEnumerable<Pawn> targets)=>targets.Where(t=>Enemy(p,t))
   .OrderByDescending(t=>TargetScore(p,t)).ThenBy(t=>t.thingIDNumber).Take(8).ToList();
  static float TargetScore(Pawn p,Pawn t){
   float score=40-p.Position.DistanceTo(t.Position);if(t.CurJob?.ability!=null)score+=14;
   if(t.equipment?.Primary?.def.IsRangedWeapon==true)score+=8;if(Controlled(t))score-=45;
   int claims=Manager(p)?.states.Count(s=>s.actor!=p&&s.actor?.Spawned==true&&s.actor.Faction==p.Faction&&s.target==t&&s.claimUntil>Now)??0;
   return score-claims*14;
  }
  public static bool AttackAllowed(string id)=>(NinjutsuMod.Settings?.enemyAttackJutsu??true)&&
   ((NinjutsuMod.Settings?.enemyAreaJutsu??true)||!EnemyCastPacing155.Heavy(id));
  static bool Forbidden(string id)=>string.IsNullOrEmpty(id)||id=="NS_HunterBinding158"||id.IndexOf("Kamui",StringComparison.OrdinalIgnoreCase)>=0||
   id.IndexOf("Kotoamatsukami",StringComparison.OrdinalIgnoreCase)>=0||id.IndexOf("Izanagi",StringComparison.OrdinalIgnoreCase)>=0||
   id.IndexOf("Izanami",StringComparison.OrdinalIgnoreCase)>=0||id.Contains("NightGuy");
  public static bool CaptureArt(string id)=>id=="SC_SharinganGenjutsu"||id=="SC_SharinganGenjutsuDual";
  public static bool LargeArea(string id)=>id=="NS_GreatFireDestruction"||id=="NS_GreatFireAnnihilation"||id=="NS_GreatWaterfall"||id=="NS_Kirin"||id=="NS_FireDragonFlame"||id=="NS_GreatVacuumBullet";
  static int Crowd(Pawn p,Pawn t)=>Manager(p).Crowd(p,t);
  public static float Score(Pawn p,Ability ability,Pawn enemy){
   if(ability==null||enemy==null||!AttackAllowed(ability.def.defName)||Forbidden(ability.def.defName))return -10000;
   string id=ability.def.defName;float distance=p.Position.DistanceTo(enemy.Position),score=30;
   bool area=EnemyCastPacing155.Heavy(id),control=CaptureArt(id)||id=="NS_FourPillarBind";
   if(area){int crowd=Crowd(p,enemy);if(crowd<2&&LargeArea(id))return -10000;score+=crowd>1?crowd*16:-8;}
   if(control){if(Controlled(enemy))return -10000;score+=enemy.CurJob?.ability!=null?30:10;}
   if(id=="NS_Chidori"||id=="NS_Raikiri"||TaijutsuUtility.IsSkill(id))score+=distance<5?28:-30;
   else if(distance>=6)score+=10;
   var state=State(p);if(state?.lastArt==id)score-=45;if(state?.previousArt==id)score-=18;
   if(id.StartsWith("NS_")){
    float cost=MasteryUtility.ActualCost(p,id),available=ChakraUtility.AvailableChakra(p);
    if(cost>available+.001f)return -10000;score-=cost*.045f;
    if(available-cost<(ChakraUtility.Comp(p)?.Maximum??100)*.15f)score-=35;
   }
   return score;
  }
  public static void Queued(Pawn p,Ability ability,Pawn target){
   var s=State(p);if(s==null)return;s.previousArt=s.lastArt;s.lastArt=ability.def.defName;s.lastCast=Now;s.target=target;s.claimUntil=Now+300;
  }
  // NPCs have no player draft toggle. Ignore only that native UI-only refusal;
  // the native subclass, component, resource, charge and lord checks still run.
  public static bool Usable(Ability ability){
   if(ability==null||!ability.CanCast||!ability.CanQueueCast||!Resources(ability))return false;
   if(!ability.GizmoDisabled(out string reason))return true;
   var p=ability.pawn;string id=ability.def.defName;
   return EnemyInfiltration154.RealEnemy(p)&&(id.StartsWith("NS_")||id.StartsWith("SC_"))&&BlockedOnlyByUndraftedGizmo(ability,reason);
  }
  internal static bool BlockedOnlyByUndraftedGizmo(Ability ability,string reason){
   var p=ability.pawn;
   return ability.def.disableGizmoWhileUndrafted&&!p.Drafted&&reason=="AbilityDisabledUndrafted".Translate().ToString()&&
    !p.DevelopmentalStage.Baby()&&!p.Deathresting&&
    (!ability.def.casterMustBeCapableOfViolence||!p.WorkTagIsDisabled(WorkTags.Violent))&&
    ability.EffectComps?.Any(c=>c.GizmoDisabled(out _))!=true;
  }
  static bool CanAim(Ability ability,LocalTargetInfo aim)=>Usable(ability)&&
   ability.verb.ValidateTarget(aim,false)&&ability.verb.CanHitTarget(aim)&&ability.CanApplyOn(aim)&&
   ability.EffectComps?.Any(c=>!c.Valid(aim,false)||!c.AICanTargetNow(aim))!=true&&ability.ConfirmationDialog(aim,()=>{})==null;
  static bool Queue(Pawn p,string id,LocalTargetInfo aim,Pawn target){
   if(!Ready(p)||Forbidden(id))return false;var ability=p.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(id));
   if(!CanAim(ability,aim))return false;var job=ability.GetJob(aim,LocalTargetInfo.Invalid);if(job==null)return false;
   job.expiryInterval=900;job.checkOverrideOnExpire=true;job.playerForced=false;p.jobs.StartJob(job,JobCondition.InterruptForced);Queued(p,ability,target);return true;
  }
  public static bool TryConceal(Pawn pawn, Pawn threat)
  {
   return Enemy(pawn, threat) && pawn.Position.InHorDistOf(threat.Position, 16f) &&
    AttackAllowed(HiddenMist.Ability) && (NinjutsuMod.Settings?.enemyAreaJutsu ?? true) &&
    NinjaMapComponents225.Get<MapComponent_HiddenMist>(pawn.Map)?.InFriendlyMist(pawn) != true &&
    Queue(pawn, HiddenMist.Ability, pawn, threat);
  }
  public static bool Support(Pawn p){
   if(!(NinjutsuMod.Settings?.enemyHealing??true)||!Ready(p))return false;var s=State(p);if(Now<s.nextSupport||Now-s.lastCast<120||ChakraUtility.AvailableChakra(p)<60)return false;
   var heal=p.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail("NS_MysticalPalm"));if(heal==null)return false;
   bool safe=!p.Map.mapPawns.AllPawnsSpawned.Any(t=>Enemy(p,t)&&p.Position.InHorDistOf(t.Position,7));
   if(!safe)return false;
   var patient=p.Map.mapPawns.AllPawnsSpawned.Where(t=>t.Faction==p.Faction&&!t.Dead&&!t.Downed&&t.Position.InHorDistOf(p.Position,1.9f)&&
    t.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h=>!h.IsPermanent()).Sum(h=>h.Severity)>=10)
    .OrderBy(t=>t.health.summaryHealth.SummaryHealthPercent).FirstOrDefault();
   if(patient==null||!Queue(p,"NS_MysticalPalm",patient,patient))return false;s.nextSupport=Now+900;return true;
  }
  static float Cover(Map m,IntVec3 c)=>new[]{IntVec3.North,IntVec3.East,IntVec3.South,IntVec3.West}.Count(d=>(c+d).InBounds(m)&&
   (c+d).GetThingList(m).Any(t=>t is Building&&t.def.fillPercent>=.3f))*.4f;
  static bool SafeCell(Pawn p,IntVec3 c)=>c.InBounds(p.Map)&&c.Standable(p.Map)&&!c.GetThingList(p.Map).Any(t=>t is Fire)&&
   !p.Map.mapPawns.AllPawnsSpawned.Any(t=>t!=p&&t.Position==c)&&p.CanReserve(c);
  public static bool Reposition(Pawn p,Pawn enemy,bool flank=false,bool approach=false){
   if(!(NinjutsuMod.Settings?.enemyReposition??true)||!Ready(p)||enemy?.Spawned!=true||p.Map!=enemy.Map)return false;var s=State(p);if(Now<s.nextMove)return false;
   float distance=p.Position.DistanceTo(enemy.Position);
   bool retreat=distance<4f;if(!retreat&&!flank&&!(approach&&distance>12))return false;
   // Visible, walk-reachable cells only: no blink through walls, doors or into fire.
   float ideal=retreat?8:approach?7:10;
   var options=GenRadial.RadialCellsAround(p.Position,approach?12f:5f,true).Where(c=>c!=p.Position&&c.InBounds(p.Map)&&
    (retreat?c.DistanceTo(enemy.Position)>=distance+2:c.DistanceTo(enemy.Position)>=4&&c.DistanceTo(enemy.Position)<=16)&&
    GenSight.LineOfSight(c,enemy.Position,p.Map,true)&&GenSight.LineOfSight(p.Position,c,p.Map,true)&&SafeCell(p,c))
    .Select(c=>new{cell=c,value=-Mathf.Abs(c.DistanceTo(enemy.Position)-ideal)+Cover(p.Map,c)-p.Position.DistanceTo(c)*.08f+
     (flank?Mathf.Abs(c.x-enemy.Position.x)*.04f:0)}).OrderByDescending(x=>x.value).Take(12).Where(x=>p.CanReach(x.cell,PathEndMode.OnCell,Danger.Some)).Take(1).ToList();
   if(options.Count==0)return false;var cell=options[0].cell;
   float old=-Mathf.Abs(distance-ideal)+Cover(p.Map,p.Position);if(options[0].value<old+.5f)return false;
   if((retreat||approach)&&ChakraUtility.AvailableChakra(p)>=50&&Queue(p,"NS_BodyFlicker",cell,enemy)){s.nextMove=Now+600;return true;}
   if(p.CurJobDef==JobDefOf.Goto&&p.CurJob.targetA.Cell==cell)return false;
   var walk=JobMaker.MakeJob(JobDefOf.Goto,cell);walk.expiryInterval=180;walk.checkOverrideOnExpire=true;walk.locomotionUrgency=LocomotionUrgency.Jog;
   p.jobs.StartJob(walk,JobCondition.InterruptForced);s.nextMove=Now+240;return true;
  }
 }
}
