using System.Collections.Generic;
using System.Linq;
using RimWorld;
using NinjutsuSystem;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    public sealed class RaijinPursuit207 : IExposable
    {
        public Pawn caster,target;
        public IntVec3 rally;
        public int retry;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster,"caster");Scribe_References.Look(ref target,"target");
            Scribe_Values.Look(ref rally,"rally");Scribe_Values.Look(ref retry,"retry");
        }
    }
    public sealed partial class MapComponent_RaijinCombat205
    {
        List<RaijinPursuit207> pursuits=new List<RaijinPursuit207>();
        public bool UnsafeDestination(Pawn p,IntVec3 cell)=>p.health.summaryHealth.SummaryHealthPercent<.45f||
            cell.GetThingList(map).Any(t=>t is Fire)||map.mapPawns.AllPawnsSpawned.Count(t=>Raijin205.Enemy(p,t)&&cell.DistanceToSquared(t.Position)<=20)>=3;
        public bool ShouldRetreat(Pawn p)
        {
            if(p?.Spawned!=true)return false;
            if(UnsafeDestination(p,p.Position))return true;
            int nearby=map.mapPawns.AllPawnsSpawned.Count(t=>Raijin205.Enemy(p,t)&&p.Position.DistanceToSquared(t.Position)<=20);
            return nearby>=3||nearby>0&&(FiveElementUtility.Restrained(p)||p.stances?.stunner?.Stunned==true);
        }
        public RaijinPursuit207 Pursuit(Pawn p)=>pursuits.FirstOrDefault(r=>r.caster==p);
        static bool PursuitHold(Pawn p)=>p?.CurJob?.def.defName=="NS_FlyingRaijinComboWait"&&p.CurJob.dutyTag=="SC_RaijinAutomatic205";
        void EndPursuitHold(Pawn p)
        {
            if(PursuitHold(p)&&!Busy(p))p.jobs.EndCurrentJob(JobCondition.Succeeded,true);
        }
        public RaijinPursuit207 CapturePursuit(Pawn p)
        {
            if(!Raijin205.Enabled(p)||!Raijin205.Fighter(p))return null;
            var state=State(p);var pending=Pursuit(p);
            var target=state?.target??pending?.target;
            if(!Raijin205.Enemy(p,target))target=(p.CurJob?.def==JobDefOf.AttackMelee||p.CurJob?.def==JobDefOf.AttackStatic)?p.CurJob.targetA.Pawn:null;
            if(!Raijin205.Enemy(p,target))previous.TryGetValue(p,out target);
            if(!Raijin205.Enemy(p,target))target=map.mapPawns.AllPawnsSpawned.Where(t=>Raijin205.Enemy(p,t)&&t.Position.DistanceToSquared(p.Position)<=32*32)
                .OrderBy(t=>t.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            if(!Raijin205.Enemy(p,target))return null;
            var rally=state?.home??pending?.rally??p.Position;
            // Reuse the actual combat-origin formula; a kunai recovered from a
            // victim is not turned into a free permanent mark on that victim.
            if(state==null&&pending==null)Raijin205.EnsureHome(p);
            return new RaijinPursuit207{caster=p,target=target,rally=rally,retry=GenTicks.TicksGame+1};
        }
        public void ResumeAfterEvasion(RaijinPursuit207 pursuit,bool defensive=false)
        {
            if(pursuit==null||!Raijin205.Enabled(pursuit.caster)||!Raijin205.Enemy(pursuit.caster,pursuit.target))return;
            if(defensive)pursuit.retry=System.Math.Max(pursuit.retry,GenTicks.TicksGame+RaijinEvasion208.ReengageDelay);
            pursuits.RemoveAll(r=>r.caster==pursuit.caster);pursuits.Add(pursuit);
            Hold(pursuit.caster);
        }
        bool CanThrowFrom(IntVec3 cell,Pawn target)=>cell.DistanceToSquared(target.Position)<=32*32&&GenSight.LineOfSight(cell,target.Position,map,true);
        IntVec3 RallyLanding(RaijinPursuit207 r)
        {
            var cells=new List<IntVec3>();
            foreach(var mark in AutoFlyingRaijin186.CoordinateCells(r.caster))
                if(FlyingRaijinUtility.TryFindLanding(r.caster,mark,map,out var cell)&&cell.DistanceToSquared(r.caster.Position)>2&&CanThrowFrom(cell,r.target))cells.Add(cell);
            return cells.Distinct().OrderBy(c=>c.DistanceToSquared(r.rally)).ThenBy(c=>c.DistanceToSquared(r.target.Position))
                .DefaultIfEmpty(IntVec3.Invalid).First();
        }
        void TickPursuits()
        {
            foreach(var r in pursuits.ToList())
            {
                var p=r.caster;
                if(p?.Map!=map||!Raijin205.Enabled(p)||!Raijin205.Fighter(p)||!Raijin205.Enemy(p,r.target)||!PursuitHold(p))
                {pursuits.Remove(r);EndPursuitHold(p);continue;}
                if(Blocked(p,r.target)){pursuits.Remove(r);EndPursuitHold(p);continue;}
                p.pather.StopDead();
                if(GenTicks.TicksGame<r.retry||!AutoFlyingRaijin186.CanAfford(p))continue;
                r.retry=GenTicks.TicksGame+6;
                if(!Raijin205.HasMark(p,r.target)&&!CanThrowFrom(p.Position,r.target))
                {
                    var cell=RallyLanding(r);
                    if(!cell.IsValid||!Raijin205.Blink(p,cell))continue;
                }
                pursuits.Remove(r);
                if(Start(p,r.target))continue;
                // Keep an owned hold while waiting for resources or a safe
                // landing, so a stale vanilla melee job cannot walk back.
                pursuits.Add(r);
            }
        }
    }
}
