using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
    public class CloneMoveRecord:IExposable
    {
        public Pawn pawn,enemy;public IntVec3 enemyCell;public int tick;
        public void ExposeData(){Scribe_References.Look(ref pawn,"pawn");Scribe_References.Look(ref enemy,"enemy");Scribe_Values.Look(ref enemyCell,"enemyCell");Scribe_Values.Look(ref tick,"tick");}
    }
    public class MapComponent_CloneMobility:MapComponent
    {
        private List<CloneMoveRecord> records=new List<CloneMoveRecord>();
        public MapComponent_CloneMobility(Map map):base(map){}
        public void Record(Pawn pawn,Pawn enemy){records.RemoveAll(r=>r.pawn==pawn);records.Add(new CloneMoveRecord{pawn=pawn,enemy=enemy,enemyCell=enemy?.Position??IntVec3.Invalid,tick=Find.TickManager.TicksGame});}
        public override void MapComponentTick()
        {
            if(Find.TickManager.TicksGame%30!=0)return;
            foreach(var clone in map.mapPawns.AllPawnsSpawned.Where(CloneTacticsPolicy.IsClone).ToList())
            {
                if(AutomaticCombatStrategy.Style(clone)!=AutomaticCombatStyle.Balanced)continue;
                if(!CloneTeamPolicy.AutomaticReady(clone)||clone.InMentalState||clone.stances.stunner.Stunned||FiveElementUtility.Restrained(clone)||NinjutsuCastFeedback.TryGet(clone,out _,out _)||clone.CurJob?.playerForced==true||clone.stances.FullBodyBusy||clone.CurJob?.ability!=null||clone.jobs.jobQueue.Count>0)continue;
                var job=clone.CurJob;if(!ShadowCloneCombatUtility.IsAutomaticJob(job))continue;
                if(CloneCombatMovement.DangerAt(clone,clone.Position)>=12f)
                {clone.jobs.EndCurrentJob(JobCondition.InterruptForced,true);CloneCombatMovement.TryMove(clone,true);continue;}
                var r=records.FirstOrDefault(x=>x.pawn==clone);
                if(job.def==JobDefOf.Goto&&r!=null&&Find.TickManager.TicksGame-r.tick>=120&&
                    (r.enemy?.Spawned!=true||r.enemy.Dead||r.enemy.Position.DistanceTo(r.enemyCell)>6f))
                {clone.jobs.EndCurrentJob(JobCondition.InterruptForced,true);(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone).nextMoveTick=0;CloneCombatMovement.TryMove(clone);}
            }
            records.RemoveAll(r=>r.pawn==null||r.pawn.Destroyed);
        }
        public override void ExposeData(){base.ExposeData();Scribe_Collections.Look(ref records,"cloneMoveRecords",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit)records=records??new List<CloneMoveRecord>();}
    }
    public static class CloneCombatMovement
    {
        private static bool Safe(Pawn clone,IntVec3 cell)=>cell.InBounds(clone.Map)&&WaterCloneUtility.Standable(clone,cell)&&cell.GetFirstPawn(clone.Map)==null&&!cell.GetThingList(clone.Map).Any(t=>t is Fire);
        public static float DangerAt(Pawn clone,IntVec3 cell)
        {
            if(!cell.InBounds(clone.Map))return 100f;
            float danger=cell.GetThingList(clone.Map).Any(t=>t is Fire)?40f:0f;
            foreach(var enemy in clone.Map.mapPawns.AllPawnsSpawned.Where(p=>ShadowCloneCombatUtility.ValidEnemy(clone,p)))
            {
                float distance=cell.DistanceTo(enemy.Position);if(distance<2f)danger+=4f;
                var job=enemy.CurJob;var art=job?.ability;
                if(art==null||!ShadowCloneAreaCoordinator.IsArea(art.def.defName)||!job.targetA.IsValid)continue;
                float radius=NinjutsuGrowth.EffectRadius(enemy,art.def.defName,6f);
                if(cell.DistanceTo(job.targetA.Cell)<radius+1f)danger+=20f;
            }
            return danger;
        }
        public static bool TryMove(Pawn clone,bool emergency=false)
        {
            if(!CloneTeamPolicy.AutomaticReady(clone)||clone.InMentalState||clone.stances.stunner.Stunned||FiveElementUtility.Restrained(clone)||NinjutsuCastFeedback.TryGet(clone,out _,out _)||clone.CurJob?.playerForced==true||clone.jobs.jobQueue.Count>0||clone.stances.FullBodyBusy||clone.CurJob?.ability!=null)return false;
            var state=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone);int now=Find.TickManager.TicksGame;
            emergency=emergency||DangerAt(clone,clone.Position)>=12f;
            if(!emergency&&now<state.nextMoveTick)return false;
            var plan=CloneTacticsPolicy.Plan(clone);bool grouped=plan.cooperative||plan.tactic==CloneBattleTactic.Teams;
            Pawn enemy=grouped?CloneTeamPolicy.Enemy(clone):ShadowCloneTargetCoordinator.Preferred(clone,clone.Map.mapPawns.AllPawnsSpawned).FirstOrDefault();
            if(enemy==null&&!emergency)return false;
            Verb weapon=clone.TryGetAttackVerb(enemy,false,false);bool ranged=weapon!=null&&!weapon.IsMeleeAttack;
            bool melee=AutomaticCombatStrategy.WantsMelee(clone,enemy);
            float range=melee?1.5f:Mathf.Max(4f,AutomaticCombatStrategy.AvailableRange(clone,enemy));
            if(grouped&&!ranged&&!melee)
            {
                var arts=clone.abilities?.AllAbilitiesForReading.Where(a=>ShadowCloneCombatUtility.IsAttackAbility(a.def.defName)&&CloneTacticsPolicy.Allows(clone,a)&&ShadowCloneCombatUtility.AttackReady(a)).ToList();
                if(arts?.Count>0)range=arts.Max(ShadowCloneCombatUtility.AttackRange);else{melee=true;range=1.5f;}
            }
            float desired=melee?1.5f:Mathf.Clamp(range*.65f,4f,plan.spacing);
            float distance=enemy==null?100f:clone.Position.DistanceTo(enemy.Position);
            bool close=!melee&&distance<Mathf.Max(3f,desired*.45f);
            bool blocked=enemy!=null&&!GenSight.LineOfSight(clone.Position,enemy.Position,clone.Map);
            bool far=enemy!=null&&distance>Mathf.Max(2f,range*.9f);
            Vector3 formation=enemy==null?clone.Position.ToVector3():CloneTeamPolicy.Goal(clone,enemy);
            bool wrongSide=!melee&&plan.tactic!=CloneBattleTactic.Economy&&plan.tactic!=CloneBattleTactic.Guard&&Vector3.Distance(clone.Position.ToVector3(),formation)>6f;
            if(!emergency&&!far&&!close&&!blocked&&!wrongSide)return false;
            if(melee&&!emergency&&!blocked&&enemy!=null&&distance<=12f)return ShadowCloneCombatUtility.TryFallback(clone,enemy);
            Vector3 direction=enemy==null?Vector3.back:(clone.Position-enemy.Position).ToVector3().normalized;if(direction.sqrMagnitude<.1f)direction=Vector3.back;
            Vector3 goal=enemy==null?clone.Position.ToVector3()+direction*6f:enemy.Position.ToVector3()+direction*desired;
            if(enemy!=null&&!melee&&plan.tactic!=CloneBattleTactic.Economy&&plan.tactic!=CloneBattleTactic.Guard)
            {
                Vector3 bearing=(formation-enemy.Position.ToVector3()).normalized;goal=enemy.Position.ToVector3()+bearing*desired;
                if(grouped){int slot=CloneTeamPolicy.Team(clone).IndexOf(clone);Vector3 side=new Vector3(-bearing.z,0,bearing.x);goal+=side*((slot-(plan.teamSize-1)*.5f)*1.5f);}
            }
            if(plan.tactic==CloneBattleTactic.Guard&&plan.source?.Spawned==true&&Vector3.Distance(goal,plan.source.Position.ToVector3())>8f)goal=plan.source.Position.ToVector3()+direction*5f;
            var candidates=GenRadial.RadialCellsAround(clone.Position,emergency?10f:16f,false).Concat(GenRadial.RadialCellsAround(goal.ToIntVec3(),4f,true)).Distinct();
            IntVec3 best=IntVec3.Invalid;float score=float.MinValue;
            foreach(var cell in candidates)
            {
                if(!Safe(clone,cell)||!clone.CanReach(cell,PathEndMode.OnCell,Danger.None))continue;
                float risk=DangerAt(clone,cell);float value=-Vector3.Distance(cell.ToVector3(),goal)*2f-cell.DistanceTo(clone.Position)*.2f-risk*4f;
                if(enemy!=null&&GenSight.LineOfSight(cell,enemy.Position,clone.Map))value+=5f;
                if(enemy!=null&&ranged&&cell.DistanceTo(enemy.Position)<3f)value-=25f;
                if(plan.tactic!=CloneBattleTactic.Guard&&clone.Map.mapPawns.AllPawnsSpawned.Any(p=>p!=clone&&p.Faction==clone.Faction&&p.Position.DistanceTo(cell)<(grouped?1.2f:3f)))value-=8f;
                if(value>score){score=value;best=cell;}
            }
            if(!best.IsValid||best.DistanceTo(clone.Position)<2f)return false;
            // Movement priorities also apply to ordinary pursuit; normal priority reserves teleport for tactical moves.
            bool tactical=emergency||blocked||wrongSide&&best.DistanceTo(clone.Position)>12f;
            if(ShadowCloneMovement.TryPreferredTeleport(clone,best,tactical))
            {(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_CloneMobility>(clone.Map)).Record(clone,enemy);return true;}
            var move=JobMaker.MakeJob(JobDefOf.Goto,best);move.dutyTag=ShadowCloneCombatUtility.AutomaticJobTag;move.expiryInterval=360;move.checkOverrideOnExpire=true;
            clone.jobs.StartJob(move,JobCondition.InterruptForced);state.nextMoveTick=now+120;state.initialSpreadDone=true;
            ShadowCloneTargetCoordinator.Assign(clone,enemy);(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_CloneMobility>(clone.Map)).Record(clone,enemy);return true;
        }
    }
}
