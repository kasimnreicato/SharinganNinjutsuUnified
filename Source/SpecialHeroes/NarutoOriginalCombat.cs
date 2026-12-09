using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjaSpecialHeroes
{
    public enum NarutoOriginalPhase { Searching, PoweringUp, WindCharge, Assault, BeastAssault, BombCharge, Defeated }

    public sealed class NarutoOriginalTactics : IExposable
    {
        public NarutoOriginalPhase phase;
        public Thing target;
        public IntVec3 destination=IntVec3.Invalid;
        public int nextThink, nextPath, nextCast, nextMode, chargeStarted=-1, lastAttack=-9999;
        private int intelTick=-9999;
        private readonly List<Thing> intel=new List<Thing>();
        private readonly Dictionary<Thing,int> density=new Dictionary<Thing,int>();
        private static int Now=>Find.TickManager.TicksGame;
        public static bool OwnsCombat(Pawn_NarutoOriginal pawn)=>pawn?.Spawned==true&&pawn.initialized&&
            !pawn.defeated&&!pawn.Dead&&!pawn.Downed&&!pawn.IsPrisoner&&pawn.Faction!=Faction.OfPlayer;
        private static bool Enemy(Pawn pawn,Thing thing)=>thing!=null&&thing!=pawn&&thing.Spawned&&
            thing.Map==pawn.Map&&!thing.Destroyed&&thing.HostileTo(pawn)&&
            (!(thing is Pawn other)||!other.Dead&&!other.Downed&&!InvisibilityUtility.IsPsychologicallyInvisible(other));
        public void Cancel(Pawn pawn)
        {
            if(chargeStarted>=0)NinjutsuStageAudio.EndCharge(pawn,true);
            chargeStarted=-1;target=null;destination=IntVec3.Invalid;phase=NarutoOriginalPhase.Defeated;
            pawn.pather?.StopDead();
        }
        private static float Threat(Thing target)
        {
            if(target is Pawn p)
                return 70+(p.equipment?.Primary?.def.IsRangedWeapon==true?40:10)+
                    (p.CurJob?.ability!=null?40:0)+p.GetStatValue(StatDefOf.ArmorRating_Sharp)*24+
                    (1-p.health.summaryHealth.SummaryHealthPercent)*12;
            return target is Building_Turret?125:target.def.IsDoor?20:target.def==ThingDefOf.Wall?8:15;
        }
        private void Refresh(Pawn pawn)
        {
            if(Now-intelTick<90)return;
            intelTick=Now;intel.Clear();density.Clear();
            foreach(var p in pawn.Map.mapPawns.AllPawnsSpawned)
                if(Enemy(pawn,p)&&pawn.Position.DistanceToSquared(p.Position)<=10000&&GenSight.LineOfSight(pawn.Position,p.Position,pawn.Map,true))intel.Add(p);
            foreach(var b in pawn.Map.listerBuildings.allBuildingsColonist)
                if(Enemy(pawn,b)&&pawn.Position.DistanceToSquared(b.Position)<=10000&&GenSight.LineOfSight(pawn.Position,b.Position,pawn.Map,true))intel.Add(b);
            intel.Sort((a,b)=>Threat(b).CompareTo(Threat(a)));
            if(intel.Count>64)intel.RemoveRange(64,intel.Count-64);
            foreach(var t in intel)density[t]=intel.Count(o=>o.Position.DistanceToSquared(t.Position)<=36);
        }
        private Thing Choose(Pawn pawn)
        {
            Refresh(pawn);
            Thing best=null;float score=float.MinValue;
            foreach(var t in intel)
            {
                if(!Enemy(pawn,t))continue;
                float value=Threat(t)-pawn.Position.DistanceTo(t.Position)*.85f+density[t]*12+(t==target?12:0);
                if(value>score){score=value;best=t;}
            }
            // Hold a reachable breach target instead of continually reselecting the inaccessible room occupant.
            if(best!=null&&Enemy(pawn,target)&&target is Building obstacle&&(obstacle.def==ThingDefOf.Wall||obstacle.def.IsDoor)&&
                pawn.CanReach(target,PathEndMode.Touch,Danger.Deadly)&&!pawn.CanReach(best,PathEndMode.Touch,Danger.Deadly))return target;
            return best;
        }
        public void Tick(Pawn_NarutoOriginal pawn)
        {
            if(!OwnsCombat(pawn))return;
            if(Now>=nextThink)
            {
                nextThink=Now+24+pawn.thingIDNumber%7;
                Think(pawn);
            }
            if(!HeroBindings.CanAct(pawn)||pawn.stances.FullBodyBusy)return;
            if(target?.Spawned==true)pawn.rotationTracker.FaceCell(target.Position);
            if(phase==NarutoOriginalPhase.WindCharge||phase==NarutoOriginalPhase.BombCharge||phase==NarutoOriginalPhase.PoweringUp)
            {pawn.pather.StopDead();return;}
            if(destination.IsValid&&destination.InBounds(pawn.Map)&&pawn.Position!=destination)
            {
                if(!pawn.pather.Moving||pawn.pather.Destination.Cell!=destination)
                    pawn.pather.StartPath(destination,PathEndMode.OnCell);
            }
            else if(pawn.pather.Moving)pawn.pather.StopDead();
        }
        private void Think(Pawn_NarutoOriginal pawn)
        {
            if(!HeroBindings.CanAct(pawn))
            {
                if(chargeStarted>=0)NinjutsuStageAudio.EndCharge(pawn,true);
                chargeStarted=-1;phase=NarutoOriginalPhase.Searching;return;
            }
            var record=JinchurikiHost.Record(pawn);var bond=record?.reservoir.bond;
            if(bond?.Transitioning==true){phase=NarutoOriginalPhase.PoweringUp;destination=IntVec3.Invalid;return;}
            if(record?.reservoir.queuedBombs>0){phase=NarutoOriginalPhase.BombCharge;destination=IntVec3.Invalid;return;}
            if(chargeStarted>=0)
            {
                if(!Enemy(pawn,target)||!HeroBindings.CanThrow(pawn,target))
                {NinjutsuStageAudio.EndCharge(pawn,true);chargeStarted=-1;}
                else if(Now-chargeStarted<120)return;
                else
                {
                    HeroBindings.Throw(pawn,target);NinjutsuStageAudio.EndCharge(pawn,true);
                    chargeStarted=-1;nextCast=Now+180;
                }
            }
            target=Choose(pawn);
            if(target==null)
            {
                phase=NarutoOriginalPhase.Searching;
                if(!destination.IsValid||pawn.Position==destination)
                    destination=CellFinder.RandomClosewalkCellNear(pawn.Map.Center,pawn.Map,12);
                return;
            }
            float distance=pawn.Position.DistanceTo(target.Position);
            int crowd=density.TryGetValue(target,out var d)?d:1;
            bool heavy=crowd>=4||target is Building_Turret||
                target is Pawn armored&&armored.GetStatValue(StatDefOf.ArmorRating_Sharp)>=.7f||
                pawn.health.summaryHealth.SummaryHealthPercent<.6f;
            var chakra=ChakraUtility.Comp(pawn);
            if(bond!=null&&Now>=nextMode&&JinchurikiChakraPool.Spendable(pawn)>250&&chakra?.chakra>100)
            {
                var wanted=heavy?BeastChakraMode.Beast:BeastChakraMode.Chakra;
                if((bond.mode==BeastChakraMode.Off||heavy&&bond.mode!=BeastChakraMode.Beast)&&BeastBondGameplay.Start(pawn,wanted))
                {nextMode=Now+600;phase=NarutoOriginalPhase.PoweringUp;destination=IntVec3.Invalid;return;}
                if(heavy&&bond.mode==BeastChakraMode.Beast&&!bond.transformed&&BeastBondGameplay.Transform(pawn))
                {nextMode=Now+600;phase=NarutoOriginalPhase.PoweringUp;destination=IntVec3.Invalid;return;}
            }
            if(bond?.mode==BeastChakraMode.Beast&&heavy&&Now>=nextCast&&
                JinchurikiHost.CanTargetBomb(pawn,target)&&GenSight.LineOfSight(pawn.Position,target.Position,pawn.Map,true)&&
                JinchurikiHost.BeginBombShots(pawn,target,crowd>=5?3:1))
            {phase=NarutoOriginalPhase.BombCharge;destination=IntVec3.Invalid;nextCast=Now+240;return;}
            if(bond?.transformed!=true&&Now>=nextCast&&distance>6&&HeroBindings.CanThrow(pawn,target)&&
                (crowd>=3||heavy||distance>18))
            {
                var sage=HeroBindings.Art(pawn,"NS_SageMode");
                if(!SageModeUtility.Active(pawn)&&sage!=null&&!sage.OnCooldown)sage.Activate(pawn,LocalTargetInfo.Invalid);
                HeroBindings.CancelCharge(pawn);
                chargeStarted=Now;phase=NarutoOriginalPhase.WindCharge;destination=IntVec3.Invalid;
                NinjutsuStageAudio.BeginCharge(pawn,"NS_Rasenshuriken");return;
            }
            phase=bond?.transformed==true?NarutoOriginalPhase.BeastAssault:NarutoOriginalPhase.Assault;
            if(bond?.transformed!=true&&Now>=nextCast&&!HeroBindings.SphereReady(pawn)&&!HeroBindings.Charging(pawn))
            {
                if(HeroBindings.StartSphere(pawn))nextCast=Now+120;
                else nextCast=Now+90;
            }
            if(GenAdj.AdjacentTo8WayOrInside(pawn.Position,new LocalTargetInfo(target)))
            {
                destination=IntVec3.Invalid;pawn.pather.StopDead();
                if(Now-lastAttack>=18&&!pawn.stances.FullBodyBusy&&pawn.meleeVerbs.TryMeleeAttack(target))lastAttack=Now;
            }
            else if(Now>=nextPath)
            {nextPath=Now+90;destination=Approach(pawn,target);}
        }
        private IntVec3 Approach(Pawn pawn,Thing victim)
        {
            bool Safe(IntVec3 cell)=>cell.InBounds(pawn.Map)&&cell.Standable(pawn.Map)&&!cell.ContainsStaticFire(pawn.Map)&&
                (cell.GetFirstPawn(pawn.Map)==null||cell.GetFirstPawn(pawn.Map)==pawn);
            foreach(var cell in GenAdj.CellsAdjacent8Way(victim).Where(Safe).OrderBy(c=>c.DistanceToSquared(pawn.Position)))
                if(pawn.CanReach(cell,PathEndMode.OnCell,Danger.Deadly))return cell;
            var obstacle=pawn.Map.listerBuildings.allBuildingsColonist.Where(b=>Enemy(pawn,b)&&
                (b.def==ThingDefOf.Wall||b.def.IsDoor)&&pawn.Position.DistanceToSquared(b.Position)<900&&
                pawn.CanReach(b,PathEndMode.Touch,Danger.Deadly)).OrderBy(b=>b.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
            if(obstacle!=null)
            {
                target=obstacle;
                foreach(var cell in GenAdj.CellsAdjacent8Way(obstacle).Where(Safe).OrderBy(c=>c.DistanceToSquared(pawn.Position)))
                    if(pawn.CanReach(cell,PathEndMode.OnCell,Danger.Deadly))return cell;
            }
            return IntVec3.Invalid;
        }
        public void PathFailed()
        {destination=IntVec3.Invalid;nextPath=Now+120;intelTick=-9999;}
        public void ExposeData()
        {
            Scribe_Values.Look(ref phase,"phase");Scribe_References.Look(ref target,"target");
            Scribe_Values.Look(ref destination,"destination",IntVec3.Invalid);
            Scribe_Values.Look(ref nextThink,"nextThink");Scribe_Values.Look(ref nextPath,"nextPath");
            Scribe_Values.Look(ref nextCast,"nextCast");Scribe_Values.Look(ref nextMode,"nextMode");
            Scribe_Values.Look(ref chargeStarted,"chargeStarted",-1);Scribe_Values.Look(ref lastAttack,"lastAttack",-9999);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){intelTick=-9999;intel.Clear();density.Clear();}
        }
    }
    [HarmonyPatch(typeof(Pawn_Thinker), nameof(Pawn_Thinker.MainThinkTree), MethodType.Getter)]
    internal static class NarutoOriginalCombatThinkTree
    {
        private static void Postfix(Pawn ___pawn, ref ThinkTreeDef __result)
        {
            if (___pawn is Pawn_NarutoOriginal original && NarutoOriginalTactics.OwnsCombat(original))
                __result = DefDatabase<ThinkTreeDef>.GetNamed("NH_NarutoOriginalThink");
        }
    }

    public sealed class JobGiver_NarutoOriginal : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            if(!(pawn is Pawn_NarutoOriginal original)||!NarutoOriginalTactics.OwnsCombat(original))return null;
            return JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NH_NarutoOriginalTactic"));
        }
    }
    public sealed class JobDriver_NarutoOriginal : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
        public override void Notify_PatherFailed()
        {if(pawn is Pawn_NarutoOriginal original)original.tactics.PathFailed();base.Notify_PatherFailed();}
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(()=>!(pawn is Pawn_NarutoOriginal original)||!NarutoOriginalTactics.OwnsCombat(original));
            var toil=new Toil {defaultCompleteMode=ToilCompleteMode.Never};
            Action step=()=>{if(pawn is Pawn_NarutoOriginal original)original.tactics.Tick(original);};
#if RIMWORLD_1_7
            toil.tickIntervalAction=delta=>step();
#else
            toil.tickAction=step;
#endif
            yield return toil;
        }
    }
    [HarmonyPatch(typeof(PawnRenderer),nameof(PawnRenderer.RenderPawnAt),new[]{typeof(Vector3),typeof(Rot4?),typeof(bool)})]
    internal static class NarutoOriginalWindVisual
    {
        private static void Postfix(Pawn ___pawn)
        {
            if(___pawn is Pawn_NarutoOriginal p&&p.Spawned&&!p.Position.Fogged(p.Map)&&
                p.tactics.phase==NarutoOriginalPhase.WindCharge&&p.tactics.chargeStarted>=0)
                HeroVisuals.Charge(p,Mathf.Clamp01((Find.TickManager.TicksGame-p.tactics.chargeStarted)/120f),true);
        }
    }
}
