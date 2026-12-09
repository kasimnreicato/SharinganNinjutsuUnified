using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
    public class CloneTeamWave:IExposable
    {
        public Pawn source;public List<Pawn> members=new List<Pawn>();public int tick;
        public void ExposeData(){Scribe_References.Look(ref source,"source");Scribe_Collections.Look(ref members,"members",LookMode.Reference);Scribe_Values.Look(ref tick,"tick");}
    }
    public class CloneFollowup:IExposable
    {
        public Pawn pawn,waterCaster,target;public string art;public int tick,expires;
        public void ExposeData(){Scribe_References.Look(ref pawn,"pawn");Scribe_References.Look(ref waterCaster,"waterCaster");Scribe_References.Look(ref target,"target");Scribe_Values.Look(ref art,"art");Scribe_Values.Look(ref tick,"tick");Scribe_Values.Look(ref expires,"expires");}
    }
    public class MapComponent_CloneTeamBattle:MapComponent
    {
        private List<CloneTeamWave> waves=new List<CloneTeamWave>();
        private List<CloneFollowup> followups=new List<CloneFollowup>();
        private readonly Dictionary<Pawn,int> attempts=new Dictionary<Pawn,int>();
        public MapComponent_CloneTeamBattle(Map map):base(map){}
        public bool Busy(Pawn source)
        {
            int now=Find.TickManager.TicksGame;
            waves.RemoveAll(w=>w.source==null||now-w.tick>3600||now-w.tick>30&&!followups.Any(f=>w.members.Contains(f.pawn))&&!w.members.Any(p=>p?.Spawned==true&&(p.CurJob?.ability!=null||ShadowCloneExhaustion.InFlight(p))));
            return waves.Any(w=>w.source==source);
        }
        public bool TryVolley(Pawn clone)
        {
            var plan=CloneTacticsPolicy.Plan(clone);
            if(AutomaticCombatStrategy.Style(clone)==AutomaticCombatStyle.Melee||!CloneTacticsPolicy.IsClone(clone)||!(plan.cooperative||plan.tactic==CloneBattleTactic.Teams)||plan.tactic==CloneBattleTactic.Economy||Busy(plan.source))return false;
            if(!ShadowCloneAreaCoordinator.CanUseArea(clone))return false;
            var team=CloneTeamPolicy.Team(clone);
            if(team.Count<2)return false;
            Pawn leader=team[0];int now=Find.TickManager.TicksGame;
            if(attempts.TryGetValue(leader,out int last)&&now-last<90)return false;
            attempts[leader]=now;
            // Never cancel a manual order or an existing cast to assemble a volley.
            var ready=team.Where(p=>CloneTeamPolicy.AutomaticReady(p)&&!p.stances.FullBodyBusy&&p.jobs.jobQueue.Count==0&&
                (p.CurJob==null||p.CurJob.def==JobDefOf.Wait_Combat||p.CurJob.def==JobDefOf.Wait||p.CurJob.def.isIdle)&&
                p.CurJob?.playerForced!=true&&AutomaticCombatRules.CastReady(now,(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(map)).StateFor(p).lastAutomaticCastTick,false)&&!ShadowCloneExhaustion.InFlight(p)&&p.Position.DistanceTo(leader.Position)<=6f).ToList();
            if(ready.Count<2||!ready.Contains(clone))return false;
            var enemies=CloneTacticsPolicy.Preferred(clone,map.mapPawns.AllPawnsSpawned);
            foreach(var enemy in enemies.Take(12))
            {
                var arts=ready[0].abilities?.AllAbilitiesForReading.Where(a=>ShadowCloneCombatUtility.IsAttackAbility(a.def.defName)&&NatureUtility.TryNatureOf(a.def.defName,out _)&&CloneTacticsPolicy.Allows(ready[0],a))
                    .OrderByDescending(a=>plan.Priority(a.def.defName)).ThenBy(a=>plan.combination==1&&NatureUtility.NatureOf(a.def.defName)==ChakraNature.Fire||plan.combination==2&&NatureUtility.NatureOf(a.def.defName)==ChakraNature.Water?0:1).ThenBy(a=>MasteryUtility.ActualCost(ready[0],a.def.defName)).ToList();
                if(arts==null)continue;
                foreach(var art in arts)
                {
                    var casts=new List<Tuple<Pawn,Ability,LocalTargetInfo>>();
                    foreach(var member in ready)
                    {
                        var matching=member.abilities?.AllAbilitiesForReading.FirstOrDefault(a=>a.def==art.def&&ShadowCloneCombatUtility.AttackReady(a)&&CloneTacticsPolicy.Allows(member,a));
                        if(ready.IndexOf(member)%2==1&&(plan.combination==1&&NatureUtility.NatureOf(art.def.defName)==ChakraNature.Fire||plan.combination==2&&NatureUtility.NatureOf(art.def.defName)==ChakraNature.Water))
                        {
                            var complement=plan.combination==1?ChakraNature.Wind:ChakraNature.Lightning;
                            matching=member.abilities?.AllAbilitiesForReading.Where(a=>ShadowCloneCombatUtility.IsAttackAbility(a.def.defName)&&NatureUtility.NatureOf(a.def.defName)==complement&&ShadowCloneCombatUtility.AttackReady(a)&&CloneTacticsPolicy.Allows(member,a))
                                .OrderByDescending(a=>plan.Priority(a.def.defName)).ThenBy(a=>MasteryUtility.ActualCost(member,a.def.defName)).FirstOrDefault()??matching;
                        }
                        if(matching==null)continue;
                        string id=matching.def.defName;
                        // A combined broad attack still needs a crowd; single targets use narrow attacks.
                        if(ShadowCloneAreaCoordinator.IsArea(id)&&!ShadowCloneAreaCoordinator.CanUseArea(member))continue;
                        if(ShadowCloneAreaCoordinator.IsArea(id)&&enemies.Count(e=>e.Position.DistanceTo(enemy.Position)<=6f)<3)continue;
                        if(NinjutsuCastLevel.Applies(id))(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game)).Set(member,id,
                            Mathf.Clamp(Mathf.CeilToInt(member.Position.DistanceTo(enemy.Position)/12f),1,NinjutsuGrowth.Stage(MasteryUtility.Value(member,id))+1));
                        if(ShadowCloneCombatUtility.CanAim(member,enemy,matching,out var aim))casts.Add(Tuple.Create(member,matching,aim));
                    }
                    if(casts.Count<2)continue;
                    var queued=new List<Pawn>();
                    foreach(var cast in casts)
                    {
                        Pawn water=casts.FirstOrDefault(c=>NatureUtility.NatureOf(c.Item2.def.defName)==ChakraNature.Water)?.Item1;
                        if(plan.combination==2&&water!=null&&NatureUtility.NatureOf(cast.Item2.def.defName)==ChakraNature.Lightning)
                        {followups.Add(new CloneFollowup{pawn=cast.Item1,waterCaster=water,target=enemy,art=cast.Item2.def.defName,tick=now+30,expires=now+600});queued.Add(cast.Item1);continue;}
                        if(ShadowCloneCombatUtility.QueueAutomaticAbility(cast.Item1,cast.Item2,cast.Item3))
                        {
                            queued.Add(cast.Item1);var state=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(map)).StateFor(cast.Item1);
                            state.pendingAutomaticAbility=cast.Item2.def.defName;state.lastAutomaticCastTick=now;state.nextDecisionTick=now+90;state.castsSinceMove++;
                            ShadowCloneTargetCoordinator.Assign(cast.Item1,enemy);
                        }
                    }
                    if(queued.Count==0)continue;
                    waves.Add(new CloneTeamWave{source=plan.source,members=queued,tick=now});
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneAreaCoordinator>(map)).RecordWave(plan.source,queued);
                    return queued.Contains(clone);
                }
            }
            return false;
        }
        public void CancelFor(Pawn source)
        {
            followups.RemoveAll(f=>CloneTacticsPolicy.Source(f.pawn)==source);
            waves.RemoveAll(w=>w.source==source);
        }
        public bool Waiting(Pawn pawn)=>followups.Any(f=>f.pawn==pawn);
        public override void MapComponentTick()
        {
            base.MapComponentTick();int now=Find.TickManager.TicksGame;
            for(int i=followups.Count-1;i>=0;i--)
            {
                var f=followups[i];
                if(f.waterCaster?.Spawned!=true||f.waterCaster.Map!=map||f.pawn?.Spawned!=true||f.pawn.Map!=map||f.pawn.Dead||f.pawn.Downed||!CloneTeamPolicy.AutomaticReady(f.pawn)||f.pawn.CurJob?.playerForced==true||now>f.expires||!ShadowCloneCombatUtility.ValidEnemy(f.pawn,f.target)){followups.RemoveAt(i);continue;}
                if(now<f.tick||f.waterCaster?.CurJob?.ability!=null||f.waterCaster!=null&&(ShadowCloneExhaustion.InFlight(f.waterCaster)||map.listerThings.AllThings.OfType<Projectile>().Any(p=>p.Launcher==f.waterCaster)))continue;
                if(f.pawn.stances.FullBodyBusy||f.pawn.jobs.jobQueue.Count>0||f.pawn.CurJob!=null&&f.pawn.CurJob.def!=JobDefOf.Wait_Combat&&f.pawn.CurJob.def!=JobDefOf.Wait&&!f.pawn.CurJob.def.isIdle){followups.RemoveAt(i);continue;}
                var ability=f.pawn.abilities?.AllAbilitiesForReading.FirstOrDefault(a=>a.def.defName==f.art);
                if(ability!=null&&ShadowCloneCombatUtility.AttackReady(ability)&&CloneTacticsPolicy.Allows(f.pawn,ability)&&ShadowCloneCombatUtility.CanAim(f.pawn,f.target,ability,out var aim))
                    ShadowCloneCombatUtility.QueueAutomaticAbility(f.pawn,ability,aim);
                followups.RemoveAt(i);
            }
        }
        public override void ExposeData(){base.ExposeData();Scribe_Collections.Look(ref followups,"cloneFollowups",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit)followups=followups??new List<CloneFollowup>();Scribe_Collections.Look(ref waves,"cloneTeamWaves",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit){waves=waves??new List<CloneTeamWave>();waves.RemoveAll(w=>w==null||w.members==null);}}
    }
    public static class CloneTeamPolicy
    {
        public static bool AutomaticReady(Pawn clone) => CloneTacticsPolicy.IsClone(clone) && AutomaticCombatStrategy.AutomaticReady(clone);
        public static List<Pawn> Squad(Pawn clone)=>clone.Map.mapPawns.AllPawnsSpawned.Where(p=>!p.Dead&&!p.Downed&&CloneTacticsPolicy.Source(p)==CloneTacticsPolicy.Source(clone)).OrderBy(p=>p.thingIDNumber).ToList();
        public static List<Pawn> Team(Pawn clone){var all=Squad(clone);int size=CloneTacticsPolicy.Plan(clone).teamSize;int i=all.IndexOf(clone);return all.Skip(Mathf.Max(0,i)/size*size).Take(size).ToList();}
        public static Pawn Enemy(Pawn clone){var plan=CloneTacticsPolicy.Plan(clone);Pawn selector=plan.cooperative||plan.tactic==CloneBattleTactic.Teams?Team(clone).FirstOrDefault()??clone:clone;return CloneTacticsPolicy.Preferred(selector,clone.Map.mapPawns.AllPawnsSpawned).FirstOrDefault();}
        public static Vector3 Goal(Pawn clone,Pawn enemy)
        {
            var plan=CloneTacticsPolicy.Plan(clone);var squad=Squad(clone);int slot=Mathf.Max(0,squad.IndexOf(clone));bool grouped=plan.cooperative||plan.tactic==CloneBattleTactic.Teams;
            if(grouped)enemy=Enemy(clone)??enemy;
            int index=grouped?slot/plan.teamSize:slot;int count=grouped?Mathf.CeilToInt(squad.Count/(float)plan.teamSize):squad.Count;
            Vector3 source=plan.source?.Position.ToVector3()??clone.Position.ToVector3();Vector3 target=enemy?.Position.ToVector3()??source;
            Vector3 back=(source-target).normalized;if(back.sqrMagnitude<.1f)back=Vector3.back;
            Vector3 side=new Vector3(-back.z,0,back.x);
            Vector3 goal;
            if(AutomaticCombatStrategy.Style(clone)==AutomaticCombatStyle.Melee&&enemy!=null)goal=target+ShadowCloneMovementPolicy.Heading(index)*2.5f;
            else if(plan.tactic==CloneBattleTactic.Advance)goal=target+back*plan.spacing+side*((index-(count-1)*.5f)*plan.spacing);
            else if(plan.tactic==CloneBattleTactic.Guard)goal=source+ShadowCloneMovementPolicy.Heading(index)*5f;
            else {float arc=plan.tactic==CloneBattleTactic.Encircle?360f:150f;float angle=count<=1?0:(index/(float)Mathf.Max(1,count-1)-.5f)*arc;
                if(arc==360)angle=index*360f/Mathf.Max(1,count);
                float radius=Mathf.Max(plan.spacing,Mathf.Min(40f,count*4f));
                goal=target+Quaternion.AngleAxis(angle,Vector3.up)*back*radius;}
            if(grouped)goal+=side*((slot%plan.teamSize-(plan.teamSize-1)*.5f)*1.5f);
            return goal;
        }
        public static bool TryPosition(Pawn clone)=>CloneCombatMovement.TryMove(clone);
    }
}
