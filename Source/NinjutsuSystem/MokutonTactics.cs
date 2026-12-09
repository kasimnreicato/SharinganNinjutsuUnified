using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
 public sealed class WoodBattleSnapshot
 {
  public int tick=-10000;public readonly List<Pawn> foes=new List<Pawn>(),bystanders=new List<Pawn>();
  public readonly Dictionary<Pawn,int> density=new Dictionary<Pawn,int>();
  public readonly Dictionary<Pawn,float> threat=new Dictionary<Pawn,float>();
  public void Refresh(Pawn caster)
  {
   int now=Find.TickManager.TicksGame;if(now-tick<120)return;tick=now;foes.Clear();bystanders.Clear();density.Clear();threat.Clear();
   foreach(var p in caster.Map.mapPawns.AllPawnsSpawned)
   {
    if(p==caster||p.Dead||!p.Position.InHorDistOf(caster.Position,60))continue;
    if(WoodTactics.Enemy(caster,p))foes.Add(p);else if(!p.HostileTo(caster))bystanders.Add(p);
   }
   foreach(var p in foes){density[p]=foes.Count(q=>q.Position.InHorDistOf(p.Position,5));threat[p]=WoodTactics.Threat(caster,p);}
   foes.Sort((a,b)=>threat[b].CompareTo(threat[a]));
  }
 }
 public sealed class MapComponent_WoodTactics:MapComponent
 {
  private readonly Dictionary<Pawn,WoodBattleSnapshot> snapshots=new Dictionary<Pawn,WoodBattleSnapshot>();
  private readonly Dictionary<Pawn,int> decisions=new Dictionary<Pawn,int>();
  public MapComponent_WoodTactics(Map map):base(map){}
  public WoodBattleSnapshot Snapshot(Pawn p){if(!snapshots.TryGetValue(p,out var s))snapshots[p]=s=new WoodBattleSnapshot();s.Refresh(p);return s;}
  public bool Decision(Pawn p)
  {int now=Find.TickManager.TicksGame;if(decisions.TryGetValue(p,out int at)&&now<at)return false;decisions[p]=now+120+(p.thingIDNumber%4)*15;return true;}
  public override void MapComponentTick()
  {
   int now=Find.TickManager.TicksGame;if(now%60!=0)return;
   if(now%600==0)foreach(var p in snapshots.Keys.Where(p=>p.Destroyed||!p.Spawned||p.Map!=map).ToArray()){snapshots.Remove(p);decisions.Remove(p);}
   if(!Mokuton.Config.npcAI)return;
   foreach(var p in map.mapPawns.AllPawnsSpawned.ToArray())
    if(p.Faction!=Faction.OfPlayer&&p.thingIDNumber%3==now/60%3&&p.abilities?.AllAbilitiesForReading.Any(a=>Mokuton.Art(a.def.defName)!=null)==true)WoodTactics.TryNPC(p);
  }
 }
 // Selection is separate from native job execution so future heroes can reuse
 // the evaluator without replacing their own combat state machines.
 public static class WoodTactics
 {
  public static bool Enemy(Pawn caster,Pawn enemy)=>enemy!=null&&enemy!=caster&&enemy.Spawned&&enemy.Map==caster.Map&&!enemy.Dead&&!enemy.Downed&&enemy.HostileTo(caster)&&
   (!InvisibilityUtility.IsPsychologicallyInvisible(enemy)||WoodSenses.Detected(caster,enemy))&&GenSight.LineOfSight(caster.Position,enemy.Position,caster.Map,true);
  public static bool Susanoo(Pawn p)=>p?.health?.hediffSet?.hediffs.Any(h=>h.def.defName.StartsWith("SC_Susanoo",StringComparison.Ordinal)&&!h.ShouldRemove)==true;
  public static bool Large(Pawn p)=>p!=null&&(p.BodySize>=5||WoodAdvanced.HasBeast(p)||Susanoo(p));
  public static float Threat(Pawn caster,Pawn enemy)=>40+(enemy.equipment?.Primary?.def.IsRangedWeapon==true?18:0)+(enemy.CurJob?.ability!=null?25:0)+
   Mathf.Min(35,enemy.BodySize*4)+enemy.GetStatValue(StatDefOf.ArmorRating_Sharp)*12+(1-enemy.health.summaryHealth.SummaryHealthPercent)*8-caster.Position.DistanceTo(enemy.Position)*.5f;
  private static bool Area(WoodArt art)=>art==WoodArt.Forest||art==WoodArt.FlowerForest||art==WoodArt.GreatForest||art==WoodArt.BuddhaAssault||art==WoodArt.Buddha;
  private static bool Usable(Pawn caster,Ability ability)
  {
   var art=Mokuton.Art(ability.def.defName);if(art==null||art.lifeArt||!MokutonCosts.Ready(caster,art.defName,out _)||!ability.CanCast||!ability.CanQueueCast)return false;
   if(caster.Faction==Faction.OfPlayer)return DraftedAutoCasting.Allows(caster,art.defName)&&CloneTacticsPolicy.Allows(caster,ability)&&!ability.GizmoDisabled(out _)&&
    (CloneTacticsPolicy.Mode(caster)!=CloneBattleTactic.Economy||!Area(art.art)&&MokutonCosts.Quote(caster,art.defName)<=Mathf.Min(20,ChakraUtility.Comp(caster).chakra*.15f));
   return Mokuton.Config.npcAI&&EnemyBattleAI161.AttackAllowed(art.defName)&&(!Area(art.art)||(NinjutsuMod.Settings?.enemyAreaJutsu??true))&&EnemyCastPacing155.CanUse(caster,ability.def)&&EnemyBattleAI161.Usable(ability);
  }
  public static float Score(Pawn caster,Ability ability,Pawn enemy,WoodBattleSnapshot intel)
  {
   var art=Mokuton.Art(ability?.def.defName);if(art==null||art.lifeArt||!Enemy(caster,enemy))return -10000;
   var pool=ChakraUtility.Comp(caster);float cost=MokutonCosts.Quote(caster,art.defName);if(pool==null||!MokutonCosts.Finite(cost)||cost>pool.chakra+.001f)return -10000;
   int crowd=intel.density.TryGetValue(enemy,out int n)?n:1;float radius=art.radius*art.At(art.radiusLevels,Mokuton.Level(caster,art.defName));
   float distance=caster.Position.DistanceTo(enemy.Position),health=caster.health.summaryHealth.SummaryHealthPercent;bool large=Large(enemy);
   float score=(intel.threat.TryGetValue(enemy,out float threat)?threat:Threat(caster,enemy))*.2f;
   if(art.art!=WoodArt.Buddha&&(pool.chakra-cost)/Mathf.Max(1,pool.Maximum)<.2f)return -10000;
   int ranged=intel.foes.Count(p=>p.equipment?.Primary?.def.IsRangedWeapon==true&&p.Position.InHorDistOf(caster.Position,25));
   switch(art.art)
   {
    case WoodArt.Buddha:if(!large||crowd<3&&health>.6f)return -10000;score+=105+crowd*4;break;
    case WoodArt.BuddhaAssault:score+=70+crowd*15+(large?50:0);break;
    case WoodArt.Golem:if(!large&&intel.foes.Count<3)return -10000;score+=large?100:35;break;
    case WoodArt.Dragon:if(WoodBindings.BlocksChakra(enemy))return -10000;score+=WoodAdvanced.HasBeast(enemy)?130:ChakraUtility.Comp(enemy)?.Maximum>=Mathf.Max(180,pool.Maximum*.5f)?72:4;break;
    case WoodArt.BeastSuppress:if(!WoodAdvanced.HasBeast(enemy)||WoodAdvanced.Suppressed(enemy))return -10000;score+=150;break;
    case WoodArt.Hands:if(!large||WoodBindings.BlocksMovement(enemy))return -10000;score+=100;break;
    case WoodArt.FlowerForest:if(crowd<3||intel.bystanders.Any(p=>p.Position.InHorDistOf(enemy.Position,radius)))return -10000;score+=crowd*25;break;
    case WoodArt.Forest:if(crowd<3)return -10000;score+=crowd*16;break;
    case WoodArt.GreatForest:if(distance>art.range*art.At(art.radiusLevels,Mokuton.Level(caster,art.defName)))return -10000;score+=crowd*18+(distance<9?15:0);break;
    case WoodArt.MaskShield:case WoodArt.DomeWall:if(ranged<2&&!(ranged>0&&health<.65f))return -10000;score+=ranged*20+(1-health)*45;break;
    case WoodArt.Clone:if(CloneCreationRules.IsTemporaryClone(caster)||intel.foes.Count<2)return -10000;score+=20;break;
    case WoodArt.Burial:if(WoodBindings.BlocksChakra(enemy))return -10000;score+=enemy.CurJob?.ability!=null?85:40;break;
    case WoodArt.Cage:case WoodArt.SilentBind:if(WoodBindings.BlocksMovement(enemy))return -10000;score+=enemy.equipment?.Primary?.def.IsRangedWeapon==true?22:35;break;
    case WoodArt.Cutting:score+=large?45:30;break;
    default:return -10000;
   }
   var active=NinjaMapComponents225.Get<MapComponent_Mokuton>(caster.Map).Active;
   if(active.Any(c=>c.Owner==caster&&c.ArtId==art.defName&&c.Alive&&(art.art==WoodArt.Buddha||art.art==WoodArt.Golem||art.art==WoodArt.Dragon||c.Entity.Position.InHorDistOf(enemy.Position,Mathf.Max(2,radius)))))return -10000;
   var state=EnemyBattleAI161.State(caster);if(state?.lastArt==art.defName)score-=25;
   int claims=NinjaMapComponents225.Get<MapComponent_EnemyBattle161>(caster.Map).states.Count(s=>s.actor!=caster&&s.actor?.Spawned==true&&s.actor.Faction==caster.Faction&&s.target==enemy&&s.claimUntil>Find.TickManager.TicksGame);
   return score-cost/Mathf.Max(1,pool.Maximum)*20-claims*12;
  }
  private static bool Aim(Pawn caster,Ability ability,Pawn enemy,out LocalTargetInfo aim)
  {
   var art=Mokuton.Art(ability.def.defName);aim=enemy;
   if(art.art==WoodArt.Clone)aim=caster;
   else if(art.art==WoodArt.Buddha||art.art==WoodArt.Golem)
   {
    int clear=art.art==WoodArt.Buddha?3:2;
    var cell=GenRadial.RadialCellsAround(caster.Position,8,false).Where(c=>c.DistanceTo(caster.Position)>=clear+1&&GenRadial.RadialCellsAround(c,clear,true).All(x=>WoodCombat.Free(x,caster.Map))).OrderBy(c=>c.DistanceToSquared(enemy.Position)).DefaultIfEmpty(IntVec3.Invalid).First();
    if(!cell.IsValid)return false;aim=cell;
   }
   else if(art.art==WoodArt.DomeWall||art.art==WoodArt.MaskShield||art.art==WoodArt.Cage)
   {var plan=WoodCombat.Plan(caster,art,aim);if(!plan.All(c=>WoodCombat.Free(c,caster.Map)))return false;}
   if(!ability.verb.ValidateTarget(aim,false)&&ability.verb.targetParams.canTargetLocations)aim=aim.Cell;
   var target=aim;
   return ability.verb.ValidateTarget(aim,false)&&ability.verb.CanHitTarget(aim)&&ability.CanApplyOn(aim)&&ability.EffectComps?.Any(c=>!c.Valid(target,false)||!c.AICanTargetNow(target))!=true&&ability.ConfirmationDialog(aim,()=>{})==null;
  }
  public static bool TryChoose(Pawn caster,IEnumerable<Pawn> preferred,out Ability ability,out LocalTargetInfo aim)
  {
   ability=null;aim=LocalTargetInfo.Invalid;if(caster?.Spawned!=true||!Mokuton.Eligible(caster,out _))return false;
   var intel=NinjaMapComponents225.Get<MapComponent_WoodTactics>(caster.Map).Snapshot(caster);var targets=(preferred??intel.foes).Where(p=>Enemy(caster,p)).Take(12).ToArray();
   var candidates=new List<Tuple<float,Ability,Pawn>>();
   foreach(var art in caster.abilities?.AllAbilitiesForReading??new List<Ability>())if(Usable(caster,art))foreach(var target in targets){float score=Score(caster,art,target,intel);if(score>0)candidates.Add(Tuple.Create(score,art,target));}
   foreach(var candidate in candidates.OrderByDescending(c=>c.Item1).ThenBy(c=>c.Item3.thingIDNumber))if(Aim(caster,candidate.Item2,candidate.Item3,out aim)){ability=candidate.Item2;return true;}return false;
  }
  public static bool TryNPC(Pawn pawn)
  {
   if(!Mokuton.Config.npcAI||pawn?.Spawned!=true||pawn.Faction==Faction.OfPlayer||pawn.Dead||pawn.Downed||pawn.IsPrisoner||pawn.InMentalState||pawn.jobs==null||pawn.stances?.FullBodyBusy==true||pawn.stances?.stunner?.Stunned==true||pawn.CurJob?.ability!=null||pawn.CurJob?.playerForced==true||pawn.CurJob?.exitMapOnArrival==true||WoodBindings.BlocksAttack(pawn)||!Mokuton.Eligible(pawn,out _))return false;
   string job=pawn.CurJobDef?.defName;if(job!=null&&(job.StartsWith("Flee")||job.StartsWith("ExitMap")))return false;
   if(!NinjaMapComponents225.Get<MapComponent_WoodTactics>(pawn.Map).Decision(pawn)||!TryChoose(pawn,null,out var ability,out var aim))return false;
   var cast=ability.GetJob(aim,LocalTargetInfo.Invalid);if(cast==null)return false;cast.expiryInterval=900;cast.checkOverrideOnExpire=true;cast.playerForced=false;pawn.jobs.StartJob(cast,JobCondition.InterruptForced);
   EnemyCastPacing155.Queued(pawn,ability.def);EnemyBattleAI161.Queued(pawn,ability,aim.Pawn??NinjaMapComponents225.Get<MapComponent_WoodTactics>(pawn.Map).Snapshot(pawn).foes.FirstOrDefault());return true;
  }
 }
}
