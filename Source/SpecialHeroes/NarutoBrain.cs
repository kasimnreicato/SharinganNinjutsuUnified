using System;
using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjaSpecialHeroes
{
    public sealed class NarutoBrain : HeroBrain
    {
        private int intelTick=-9999;
        private readonly List<Thing> intel=new List<Thing>();
        private readonly Dictionary<Thing,int> density=new Dictionary<Thing,int>();
        public NarutoBrain(MapComponent_HeroEncounters manager):base(manager){}
        private Map Map=>manager.Arena;
        private int Now=>MapComponent_HeroEncounters.Now;
        private bool Enemy(Thing thing)=>thing?.Spawned==true&&thing.Map==Map&&!thing.Destroyed&&thing.Faction==Faction.OfPlayer&&
            (!(thing is Pawn p)||!p.Dead&&!p.Downed&&!InvisibilityUtility.IsPsychologicallyInvisible(p));
        private void Refresh(HeroEncounter encounter)
        {
            if(Now-intelTick<60)return;intelTick=Now;intel.Clear();density.Clear();
            var observers=encounter.members.Where(m=>!m.released&&m.pawn?.Spawned==true).Select(m=>m.pawn).ToArray();
            foreach(var pawn in Map.mapPawns.AllPawnsSpawned)
                if(Enemy(pawn)&&observers.Any(o=>o.Position.DistanceToSquared(pawn.Position)<8100&&GenSight.LineOfSight(o.Position,pawn.Position,Map,true)))intel.Add(pawn);
            foreach(var building in Map.listerBuildings.allBuildingsColonist)
                if(Enemy(building)&&observers.Any(o=>o.Position.DistanceToSquared(building.Position)<8100&&GenSight.LineOfSight(o.Position,building.Position,Map,true)))intel.Add(building);
            // Cache once per second, cap detailed scoring to 64 useful candidates.
            intel.Sort((a,b)=>BaseThreat(b).CompareTo(BaseThreat(a)));if(intel.Count>64)intel.RemoveRange(64,intel.Count-64);
            foreach(var target in intel)density[target]=intel.Count(t=>t.Position.DistanceToSquared(target.Position)<=25);
        }
        private float BaseThreat(Thing target)
        {
            if(target is Pawn p)
            {
                float score=60+(p.equipment?.Primary?.def.IsRangedWeapon==true?35:10)+(p.CurJob?.ability!=null?35:0);
                return score+p.GetStatValue(StatDefOf.ArmorRating_Sharp)*12+(1-p.health.summaryHealth.SummaryHealthPercent)*12;
            }
            return target is Building_Turret?105:target.def.IsDoor?18:target.def.building?.isNaturalRock==true?0:12;
        }
        public Thing Target(HeroEncounter encounter,HeroMember member,bool area)
        {
            Refresh(encounter);Thing best=null;float value=float.MinValue;
            foreach(var target in intel)
            {
                if(!Enemy(target))continue;
                float distance=member.pawn.Position.DistanceTo(target.Position);
                int claims=encounter.members.Count(m=>m!=member&&!m.released&&m.target==target);
                int squads=encounter.squads.Count(s=>s.index!=member.squad&&(s.state==HeroSquadState.Forming||s.state==HeroSquadState.Charging)&&s.target==target);
                float score=BaseThreat(target)-distance*.7f-claims*25-squads*38+(area?density[target]*28:0);
                if(member.target==target)score+=8;
                if(score>value){value=score;best=target;}
            }
            return best;
        }
        public override void Tick(HeroEncounter e)
        {
            switch(e.stage)
            {
                case HeroStage.NeutralScout:
                    if(e.BatchFinished(HeroRole.Scout)&&!e.hostile){e.stage=HeroStage.EncounterFinished;e.completed=Now;}
                    break;
                case HeroStage.HostilityDetected:e.stage=HeroStage.CloneArmySpawn;break;
                case HeroStage.CloneArmySpawn:
                    if(!e.battleOrdered){manager.OrderBatch(e,HeroRole.Battle,e.hero.battleCount);e.battleOrdered=true;}
                    if(e.members.Where(m=>m.role==HeroRole.Battle).All(m=>m.created))e.stage=HeroStage.CloneFormation;
                    break;
                case HeroStage.CloneFormation:
                case HeroStage.RasenshurikenAttack:
                    foreach(var squad in e.squads)TickSquad(e,squad);
                    if(e.squads.All(s=>s.state==HeroSquadState.Released||s.state==HeroSquadState.Interrupted))e.stage=HeroStage.GiantRasenganAssault;
                    break;
                case HeroStage.NormalClonesDefeated:e.stage=HeroStage.ChakraCloakCloneSpawn;break;
                case HeroStage.ChakraCloakCloneSpawn:
                    if(!e.cloakOrdered){manager.OrderBatch(e,HeroRole.Cloak,e.hero.empoweredCount);e.cloakOrdered=true;}
                    if(e.members.Where(m=>m.role==HeroRole.Cloak).All(m=>m.created))e.stage=HeroStage.ChakraCloakCloneCombat;
                    break;
            }
            if(e.battleOrdered&&!e.cloakOrdered&&(int)e.stage<(int)HeroStage.NormalClonesDefeated&&e.BatchFinished(HeroRole.Battle))e.stage=HeroStage.NormalClonesDefeated;
            if(e.stage==HeroStage.OriginalArrival)
            {
                if(NarutoOriginalFactory.TryEnter(manager,e))e.stage=HeroStage.OriginalCombat;
                return;
            }
            if(e.stage==HeroStage.OriginalCombat)
            {
                // Despawn/teleport/caravan changes do not count as defeat.
                if(e.original!=null&&(e.original.defeated||e.original.Downed))
                {
                    e.stage=HeroStage.EncounterFinished;e.completed=Now;
                    if(!e.finishedLetter)
                    {
                        e.finishedLetter=true;
                        Find.LetterStack.ReceiveLetter("鸣人被击倒", "鸣人的真身失去了继续战斗的能力。他仍然活着，本次遭遇战结束。", LetterDefOf.NeutralEvent);
                    }
                }
                return;
            }
            if(e.cloakOrdered&&e.BatchFinished(HeroRole.Cloak))
            {
                if(e.hero.original!=null)
                {e.stage=HeroStage.OriginalArrival;return;}
                e.stage=HeroStage.EncounterFinished;e.completed=Now;
                if(!e.finishedLetter)
                {
                    e.finishedLetter=true;Find.LetterStack.ReceiveLetter("分身军团退去","鸣人的影分身全部散去。你击退了这支分身军团；鸣人的本体从未进入这片战场。",LetterDefOf.NeutralEvent);
                }
            }
        }
        private List<HeroMember> Team(HeroEncounter e,HeroSquad squad)=>e.members.Where(m=>m.role==HeroRole.Battle&&m.squad==squad.index).OrderBy(m=>m.slot).ToList();
        private void TickSquad(HeroEncounter e,HeroSquad squad)
        {
            if(squad.state==HeroSquadState.Released||squad.state==HeroSquadState.Interrupted)return;
            var team=Team(e,squad);
            if(team.Any(m=>m.released)) {Interrupt(squad,"Squad member lost");return;}
            if(team.Count!=e.hero.squadSize||team.Any(m=>m.pawn?.Spawned!=true))return;
            if(squad.state==HeroSquadState.Forming)
            {
                if(squad.cells.Count==0)
                {
                    var leader=team[0];squad.target=Target(e,leader,true);
                    if(squad.target==null){foreach(var m in team)m.destination=SearchCell(m);return;}
                    if(!Formation(e,squad,team)){Interrupt(squad,"No reachable three-person formation");return;}
                }
                if(!Enemy(squad.target)){squad.cells.Clear();squad.target=null;return;}
                if(squad.cells.Any(c=>c.GetFirstPawn(Map)!=null&&!team.Any(m=>m.pawn==c.GetFirstPawn(Map)))){squad.cells.Clear();return;}
                for(int i=0;i<team.Count;i++){team[i].destination=squad.cells[i];team[i].target=squad.target;}
                if(team.Where((m,i)=>m.pawn.Position!=squad.cells[i]||!HeroBindings.CanAct(m.pawn)).Any())return;
                foreach(var member in team)member.pawn.pather.StopDead();
                EnsureSage(team[0].pawn);squad.chargeStarted=Now;squad.state=HeroSquadState.Charging;e.stage=HeroStage.RasenshurikenAttack;
                NinjutsuStageAudio.BeginCharge(team[0].pawn,"NS_Rasenshuriken");
            }
            else
            {
                var interrupted=team.Where((m,i)=>!HeroBindings.CanAct(m.pawn)||m.pawn.Position!=squad.cells[i]||i>0&&!ChakraUtility.CanPay(m.pawn,30)).ToList();
                if(interrupted.Count>0) {Interrupt(squad,"Formation interrupted: "+string.Join(";",interrupted.Select(m=>m.slot+" at "+m.pawn.Position+" expected "+squad.cells[team.IndexOf(m)]+" active="+HeroBindings.CanAct(m.pawn)+" job="+m.pawn.CurJobDef?.defName+" hediffs="+string.Join(",",m.pawn.health.hediffSet.hediffs.Select(h=>h.def.defName)))));return;}
                if(!Enemy(squad.target))squad.target=Target(e,team[0],true);
                if(Now-squad.chargeStarted<e.hero.chargeTicks)return;
                if(squad.target==null)return;
                if(!HeroBindings.CanThrow(team[0].pawn,squad.target)){squad.state=HeroSquadState.Forming;squad.cells.Clear();squad.chargeStarted=-1;return;}
                if(!HeroBindings.Throw(team[0].pawn,squad.target))return;
                for(int i=1;i<team.Count;i++)ChakraUtility.TrySpend(team[i].pawn,30);
                squad.shots++;squad.state=HeroSquadState.Released;
                foreach(var member in team){member.destination=IntVec3.Invalid;member.nextThink=Now;member.lastArt="NS_Rasenshuriken";}
            }
        }
        private static void Interrupt(HeroSquad s,string reason){s.state=HeroSquadState.Interrupted;s.chargeStarted=-1;s.interruption=reason;}
        private static void EnsureSage(Pawn pawn)
        {
            var comp=HeroBindings.Art(pawn,"NS_SageMode")?.EffectComps.OfType<CompAbilityEffect_SageMode>().FirstOrDefault();
            var def=comp?.Props.activeHediff;if(def!=null&&!pawn.health.hediffSet.HasHediff(def))pawn.health.AddHediff(def);
        }
        private bool Formation(HeroEncounter e,HeroSquad squad,List<HeroMember> team)
        {
            var leader=team[0].pawn;Vector3 forward=(squad.target.Position-leader.Position).ToVector3().normalized;
            float maximum=Mathf.Min(30,HeroBindings.Art(leader,"NS_Rasenshuriken").verb.EffectiveRange-2);
            var reserved=new HashSet<IntVec3>(e.squads.Where(s=>s!=squad&&s.state!=HeroSquadState.Interrupted&&s.state!=HeroSquadState.Released).SelectMany(s=>s.cells));
            foreach(float radius in new[]{maximum,maximum*.7f,maximum*.4f})
            foreach(float angle in new[]{0f,30f,-30f,60f,-60f,90f,-90f})
            {
                Vector3 direction=Quaternion.AngleAxis(angle,Vector3.up)*forward;
                IntVec3 front=(squad.target.Position.ToVector3Shifted()-direction*radius).ToIntVec3();
                Vector3 back=(front-squad.target.Position).ToVector3().normalized,side=new Vector3(back.z,0,-back.x);
                var cells=new List<IntVec3> {front,(front.ToVector3Shifted()+back*2+side*1.5f).ToIntVec3(),(front.ToVector3Shifted()+back*2-side*1.5f).ToIntVec3()};
                if(cells.Distinct().Count()!=3||cells.Any(c=>!Safe(c)||reserved.Contains(c)||c.GetFirstPawn(Map)!=null&&!team.Any(m=>m.pawn==c.GetFirstPawn(Map))))continue;
                if(!GenSight.LineOfSight(front,squad.target.Position,Map,true))continue;
                bool reachable=true;
                for(int i=0;i<3;i++)if(!team[i].pawn.CanReach(cells[i],PathEndMode.OnCell,Danger.Deadly)){reachable=false;break;}
                if(!reachable)continue;squad.cells=cells;return true;
            }
            return false;
        }
        private bool Safe(IntVec3 cell)=>cell.InBounds(Map)&&cell.Standable(Map)&&!cell.GetThingList(Map).Any(t=>t is Fire);
        public override void Think(HeroEncounter e,HeroMember member)
        {
            var pawn=member.pawn;
            if(member.role==HeroRole.Scout)
            {
                if(pawn.CurJob==null||pawn.CurJob.def==JobDefOf.Wait)
                {
                    var cell=CellFinder.RandomClosewalkCellNear(pawn.Position.DistanceTo(Map.Center)>30?Map.Center:pawn.Position,Map,12);
                    var job=JobMaker.MakeJob(JobDefOf.Goto,cell);job.expiryInterval=300;job.playerForced=true;pawn.jobs.StartJob(job,JobCondition.InterruptForced);
                }
                return;
            }
            if(!HeroBindings.CanAct(pawn))return;
            if(member.role==HeroRole.Battle&&(!e.battleOrdered||e.stage==HeroStage.CloneArmySpawn)) {EnsureJob(pawn);return;}
            var squad=member.squad>=0&&member.squad<e.squads.Count?e.squads[member.squad]:null;
            if(member.role==HeroRole.Battle&&squad!=null&&(squad.state==HeroSquadState.Forming||squad.state==HeroSquadState.Charging))
            {EnsureJob(pawn);return;}
            if(member.role==HeroRole.Battle&&squad?.state==HeroSquadState.Released&&e.stage!=HeroStage.GiantRasenganAssault)
            {EnsureJob(pawn);return;}
            Thing target=Target(e,member,member.role==HeroRole.Cloak);
            // Keep breaching a chosen obstacle until the route opens. Re-scoring must not
            // immediately replace it with the unreachable unit behind that same wall.
            if(target!=null&&member.target is Building barrier&&(barrier.def.IsDoor||barrier.def==ThingDefOf.Wall)&&Enemy(barrier)&&
                pawn.CanReach(barrier,PathEndMode.Touch,Danger.Deadly)&&!pawn.CanReach(target,PathEndMode.Touch,Danger.Deadly))target=barrier;
            member.target=target;
            if(target==null){member.destination=SearchCell(member);EnsureJob(pawn);return;}
            if(member.preparing!=null)
            {
                pawn.pather.StopDead();member.destination=IntVec3.Invalid;
                if(!HeroBindings.CanThrow(pawn,target)){member.preparing=null;member.prepareStarted=-1;}
                else if(Now-member.prepareStarted>=120)
                {if(HeroBindings.Throw(pawn,target)){member.nextCast=Now+120;member.lastArt=member.preparing;}member.preparing=null;member.prepareStarted=-1;}
                EnsureJob(pawn);return;
            }
            if(member.role==HeroRole.Cloak&&Now>=member.nextCast&&pawn.Position.DistanceTo(target.Position)>6&&HeroBindings.CanThrow(pawn,target)&&
                (density.TryGetValue(target,out int crowd)&&crowd>=3||target is Building_Turret||target is Pawn heavy&&heavy.GetStatValue(StatDefOf.ArmorRating_Sharp)>=.7f))
            {
                EnsureSage(pawn);member.preparing="NS_Rasenshuriken";member.prepareStarted=Now;member.destination=IntVec3.Invalid;pawn.pather.StopDead();EnsureJob(pawn);return;
            }
            if(Now>=member.nextCast&&!HeroBindings.SphereReady(pawn)&&!HeroBindings.Charging(pawn))
            {if(HeroBindings.StartSphere(pawn)){member.nextCast=Now+120;member.lastArt="NS_OdamaRasengan";}else member.nextCast=Now+90;}
            if(GenAdj.AdjacentTo8WayOrInside(pawn.Position,new LocalTargetInfo(target)))
            {
                member.destination=IntVec3.Invalid;pawn.pather.StopDead();
                if(Now-member.lastAttack>=18&&!pawn.stances.FullBodyBusy)
                {if(pawn.meleeVerbs.TryMeleeAttack(target))member.lastAttack=Now;}
            }
            else if(Now>=member.nextPath)
            {member.nextPath=Now+90;member.destination=Approach(e,member,target);}
            EnsureJob(pawn);
        }
        private IntVec3 Approach(HeroEncounter e,HeroMember member,Thing target)
        {
            var pawn=member.pawn;
            float offset=(member.slot*137.508f)%360;
            var claimed=new HashSet<IntVec3>(e.members.Where(m=>m!=member&&!m.released&&m.destination.IsValid).Select(m=>m.destination));
            for(int ring=1;ring<=3;ring++)for(int i=0;i<8;i++)
            {
                var cell=target.Position+(Quaternion.AngleAxis(offset+i*45,Vector3.up)*Vector3.forward*ring).ToIntVec3();
                if(!Safe(cell)||claimed.Contains(cell)||cell.GetFirstPawn(Map)!=null&&cell.GetFirstPawn(Map)!=pawn)continue;
                if(pawn.CanReach(cell,PathEndMode.OnCell,Danger.Deadly))return cell;
            }
            // A sealed room is a real obstacle. Breach its reachable player wall/door instead of teleporting or declaring defeat.
            var obstacle=Map.listerBuildings.allBuildingsColonist.Where(b=>(b.def.IsDoor||b.def==ThingDefOf.Wall)&&b.Position.DistanceToSquared(pawn.Position)<900&&
                pawn.CanReach(b,PathEndMode.Touch,Danger.Deadly)).OrderBy(b=>pawn.Position.DistanceToSquared(b.Position)).FirstOrDefault();
            if(obstacle!=null)
            {
                member.target=obstacle;
                foreach(var cell in GenAdj.CellsAdjacent8Way(obstacle).Where(Safe).OrderBy(c=>c.DistanceToSquared(pawn.Position)))
                    if((cell.GetFirstPawn(Map)==null||cell.GetFirstPawn(Map)==pawn)&&pawn.CanReach(cell,PathEndMode.OnCell,Danger.Deadly))return cell;
            }
            return IntVec3.Invalid;
        }
        private IntVec3 SearchCell(HeroMember member)
        {
            if(member.destination.IsValid&&member.pawn.Position!=member.destination)return member.destination;
            float angle=member.slot*137.508f;IntVec3 anchor=Map.Center+(Quaternion.AngleAxis(angle,Vector3.up)*Vector3.forward*18).ToIntVec3();
            if(!anchor.InBounds(Map))anchor=Map.Center;
            return CellFinder.RandomClosewalkCellNear(anchor,Map,4);
        }
        private static void EnsureJob(Pawn pawn)
        {
            if(pawn.CurJob?.def.defName=="NH_HeroTactic"||pawn.CurJob?.ability!=null)return;
            var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NH_HeroTactic"));job.playerForced=true;
            pawn.jobs.StartJob(job,JobCondition.InterruptForced);
        }
    }
    public sealed class JobGiver_HeroTactic : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if(!(pawn is Pawn_SpecialHero hero))return null;
            if(hero.heroRole==HeroRole.Scout){var wait=JobMaker.MakeJob(JobDefOf.Wait);wait.expiryInterval=120;return wait;}
            var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NH_HeroTactic"));job.playerForced=true;return job;
        }
    }
    public sealed class JobDriver_HeroTactic : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
        public override void Notify_PatherFailed()
        {
            if(pawn is Pawn_SpecialHero actor)
            {
                var owner=actor.Controller;var member=owner?.Member(actor);
                if(member!=null)
                {
                    member.destination=IntVec3.Invalid;member.nextPath=MapComponent_HeroEncounters.Now+120;
                    var encounter=owner.Encounter(actor);
                    if(member.squad>=0&&encounter!=null&&member.squad<encounter.squads.Count&&encounter.squads[member.squad].state==HeroSquadState.Forming)encounter.squads[member.squad].cells.Clear();
                }
            }
            base.Notify_PatherFailed();
        }
        protected override IEnumerable<Toil> MakeNewToils()
        {
            var toil=new Toil {defaultCompleteMode=ToilCompleteMode.Never};
            Action step=()=>
            {
                var actor=pawn as Pawn_SpecialHero;var member=actor?.Controller?.Member(actor);if(member==null)return;
                if(member.target?.Spawned==true)pawn.rotationTracker.FaceCell(member.target.Position);
                if(!HeroBindings.CanAct(pawn)||pawn.stances.FullBodyBusy)return;
                if(member.preparing!=null){pawn.pather.StopDead();return;}
                if(member.destination.IsValid&&member.destination.InBounds(pawn.Map)&&pawn.Position!=member.destination)
                {if(!pawn.pather.Moving||pawn.pather.Destination.Cell!=member.destination)pawn.pather.StartPath(member.destination,PathEndMode.OnCell);}
                else if(pawn.pather.Moving)pawn.pather.StopDead();
            };
#if RIMWORLD_1_7
            toil.tickIntervalAction=delta=>step();
#else
            toil.tickAction=step;
#endif
            yield return toil;
        }
    }
}
