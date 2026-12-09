using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
    public enum CloneBattleTactic{Spread,Guard,Focus,Melee,Economy,Encircle,Advance,Teams}
    public class CloneBattlePlan:IExposable
    {
        public Pawn source,focus;public CloneBattleTactic tactic;
        public AutomaticCombatStyle pawnStyle=AutomaticCombatStyle.Balanced, cloneStyle=AutomaticCombatStyle.Balanced;
        public float pawnRange=16f, cloneRange=16f;
        public List<string> pawnPriorityIds=new List<string>(); public List<int> pawnPriorities=new List<int>();
        public float spacing=18f; public int teamSize=2; public int combination; public bool cooperative; public List<string> priorityIds=new List<string>(); public List<int> priorities=new List<int>();
        public int Priority(string id,bool self=false){var ids=self?pawnPriorityIds:priorityIds;var values=self?pawnPriorities:priorities;int i=ids.IndexOf(id);return i>=0&&i<values.Count?values[i]:1;}
        public void SetPriority(string id,int value,bool self=false){var ids=self?pawnPriorityIds:priorityIds;var values=self?pawnPriorities:priorities;int i=ids.IndexOf(id);if(i<0){ids.Add(id);values.Add(value);}else values[i]=value;}
        public void SelectStyle(AutomaticCombatStyle style,bool clones)
        {
            if(!clones){pawnStyle=style;return;}
            cloneStyle=style;
            // A direct style selection also resolves the conflicting melee formation.
            if(tactic==CloneBattleTactic.Melee&&style!=AutomaticCombatStyle.Melee)
                tactic=CloneBattleTactic.Spread;
        }
        public void ExposeData(){
            Scribe_Values.Look(ref pawnStyle,"pawnCombatStyle",AutomaticCombatStyle.Balanced);Scribe_Values.Look(ref cloneStyle,"cloneCombatStyle",AutomaticCombatStyle.Balanced);
            Scribe_Values.Look(ref pawnRange,"pawnCombatRange",16f);Scribe_Values.Look(ref cloneRange,"cloneCombatRange",16f);
            Scribe_Collections.Look(ref pawnPriorityIds,"pawnPriorityIds",LookMode.Value);Scribe_Collections.Look(ref pawnPriorities,"pawnPriorities",LookMode.Value);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){pawnPriorityIds=pawnPriorityIds??new List<string>();pawnPriorities=pawnPriorities??new List<int>();pawnRange=Mathf.Clamp(pawnRange,8f,28f);cloneRange=Mathf.Clamp(cloneRange,8f,28f);if(!Enum.IsDefined(typeof(AutomaticCombatStyle),pawnStyle))pawnStyle=AutomaticCombatStyle.Balanced;if(!Enum.IsDefined(typeof(AutomaticCombatStyle),cloneStyle))cloneStyle=AutomaticCombatStyle.Balanced;}
            Scribe_References.Look(ref source,"source");Scribe_References.Look(ref focus,"focus");Scribe_Values.Look(ref tactic,"tactic",CloneBattleTactic.Spread);Scribe_Values.Look(ref spacing,"spacing",18f);Scribe_Values.Look(ref teamSize,"teamSize",2);Scribe_Values.Look(ref combination,"combination",0);Scribe_Values.Look(ref cooperative,"cooperative",false);Scribe_Collections.Look(ref priorityIds,"priorityIds",LookMode.Value);Scribe_Collections.Look(ref priorities,"priorities",LookMode.Value);if(Scribe.mode==LoadSaveMode.PostLoadInit){priorityIds=priorityIds??new List<string>();priorities=priorities??new List<int>();teamSize=Mathf.Clamp(teamSize,2,4);spacing=Mathf.Clamp(spacing,10,36);}}
    }
    public class GameComponent_CloneBattlePlans:GameComponent
    {
        private List<CloneBattlePlan> plans=new List<CloneBattlePlan>();
        public GameComponent_CloneBattlePlans(Game game){}
        public CloneBattlePlan Get(Pawn source)
        {
            var plan=plans.FirstOrDefault(p=>p.source==source);
            if(plan==null){plan=new CloneBattlePlan{source=source};plans.Add(plan);}return plan;
        }
        public override void ExposeData(){Scribe_Collections.Look(ref plans,"cloneBattlePlans",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit)plans=plans??new List<CloneBattlePlan>();}
    }
    public static class CloneTacticsPolicy
    {
        public static Func<Pawn,Pawn> WoodSource;
        public static Pawn Source(Pawn pawn)=>ShadowCloneCombatUtility.Source(pawn)??WoodSource?.Invoke(pawn);
        public static bool IsClone(Pawn pawn)=>Source(pawn)!=null;
        public static CloneBattlePlan Plan(Pawn pawn)=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_CloneBattlePlans>(Current.Game)).Get(Source(pawn)??pawn);
        public static CloneBattleTactic Mode(Pawn pawn)=>IsClone(pawn)?Plan(pawn).tactic:CloneBattleTactic.Spread;
        public static bool Allows(Pawn pawn,Ability art)
        {
            if(art==null||!AutomaticCombatStrategy.Allows(pawn,art.def.defName))return false;
            if(Mode(pawn)!=CloneBattleTactic.Economy||!ShadowCloneCombatUtility.IsAttackAbility(art.def.defName))return true;
            float chakra=ChakraUtility.Comp(pawn)?.chakra??0f;
            return !ShadowCloneAreaCoordinator.IsArea(art.def.defName)&&MasteryUtility.ActualCost(pawn,art.def.defName)<=Mathf.Min(20f,chakra*.15f);
        }
        public static List<Pawn> Preferred(Pawn clone,IEnumerable<Pawn> enemies)
        {
            var list=enemies.Where(e=>ShadowCloneCombatUtility.ValidEnemy(clone,e)).ToList();
            var mode=Mode(clone);var plan=Plan(clone);
            if(mode==CloneBattleTactic.Focus&&list.Contains(plan.focus))return new List<Pawn>{plan.focus};
            if(mode==CloneBattleTactic.Guard&&plan.source?.Spawned==true&&plan.source.Map==clone.Map)
                return list.Where(e=>e.Position.DistanceTo(plan.source.Position)<=20f)
                    .OrderBy(e=>e.Position.DistanceToSquared(plan.source.Position)).ToList();
            return list.OrderByDescending(e=>AutomaticCombatStrategy.ThreatScore(clone,e))
                .ThenBy(e=>e.Position.DistanceToSquared(clone.Position)).ToList();
        }
        public static bool ReturnToGuard(Pawn clone)
        {
            if(Mode(clone)!=CloneBattleTactic.Guard||clone.CurJob?.playerForced==true)return false;
            var source=Plan(clone).source;
            if(source?.Spawned!=true||source.Map!=clone.Map||clone.Position.DistanceTo(source.Position)<=8f)return false;
            var cell=GenRadial.RadialCellsAround(source.Position,6f,false).Where(c=>c.InBounds(clone.Map)&&WaterCloneUtility.Standable(clone,c)&&c.GetFirstPawn(clone.Map)==null&&
                !c.GetThingList(clone.Map).Any(t=>t is Fire)&&clone.CanReach(c,PathEndMode.OnCell,Danger.None))
                .OrderBy(c=>c.DistanceToSquared(clone.Position)).DefaultIfEmpty(IntVec3.Invalid).First();
            if(!cell.IsValid)return false;
            if(ShadowCloneMovement.TryPreferredTeleport(clone,cell))return true;
            var job=JobMaker.MakeJob(JobDefOf.Goto,cell);job.dutyTag=ShadowCloneCombatUtility.AutomaticJobTag;job.expiryInterval=180;
            clone.jobs.StartJob(job,JobCondition.InterruptForced);return true;
        }
        public static bool TryMelee(Pawn clone,Pawn enemy)
        {
            if(AutomaticCombatStrategy.Style(clone)!=AutomaticCombatStyle.Melee||enemy==null||clone.Position.DistanceTo(enemy.Position)>40f||!clone.CanReach(enemy,PathEndMode.Touch,Danger.Deadly))return false;
            var job=JobMaker.MakeJob(JobDefOf.AttackMelee,enemy);job.maxNumMeleeAttacks=1;job.expiryInterval=240;
            job.dutyTag=ShadowCloneCombatUtility.AutomaticJobTag;clone.jobs.StartJob(job,JobCondition.InterruptForced);return true;
        }
        public static void SelectFocus(Pawn source)
        {
            source=Source(source)??source;
            foreach(var window in Find.WindowStack.Windows.OfType<Dialog_NinjaInformation>().ToList())window.Close();
            Find.Targeter.BeginTargeting(new TargetingParameters{canTargetPawns=true,canTargetHumans=true,canTargetAnimals=true,canTargetMechs=true,canTargetBuildings=false,canTargetLocations=false,validator=t=>t.Thing is Pawn enemy&&ShadowCloneCombatUtility.ValidEnemy(source,enemy)},t=>Set(source,CloneBattleTactic.Focus,t.Pawn));
        }
        public static void Open(Pawn source)
        {
            source=Source(source)??source;
            var options=new List<FloatMenuOption>();
            foreach(CloneBattleTactic mode in Enum.GetValues(typeof(CloneBattleTactic)))
            {
                var chosen=mode;
                options.Add(new FloatMenuOption(NinjaLocalization.T("NCT_"+mode),()=>
                {
                    if(chosen==CloneBattleTactic.Focus)
                    {
                        Find.Targeter.BeginTargeting(new TargetingParameters{canTargetPawns=true,canTargetHumans=true,canTargetAnimals=true,canTargetMechs=true,canTargetBuildings=false,canTargetLocations=false,
                            validator=t=>t.Thing is Pawn enemy&&ShadowCloneCombatUtility.ValidEnemy(source,enemy)},
                            t=>Set(source,chosen,t.Pawn));
                    }
                    else Set(source,chosen,null);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        public static void Set(Pawn source,CloneBattleTactic mode,Pawn focus)
        {
            var plan=Plan(source);plan.tactic=mode;plan.focus=focus;AutomaticCombatStrategy.Changed(source,true);
            if(source.Map==null)return;
            foreach(var clone in source.Map.mapPawns.AllPawnsSpawned.Where(p=>Source(p)==source))
            {
                var state=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(source.Map)).StateFor(clone);
                state.assignedTarget=null;state.nextDecisionTick=0;state.nextMoveTick=0;
                // New tactics apply to the next decision; explicit player orders finish normally.
            }
        }
    }
}
