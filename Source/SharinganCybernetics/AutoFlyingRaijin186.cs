using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    // Only the preference is saved. In-flight movement/job references are local
    // to the current game and are never substituted for vanilla jobs or toils.
    public sealed class GameComponent_AutoFlyingRaijin186 : GameComponent
    {
        private List<Pawn> enabled=new List<Pawn>();
        internal readonly Dictionary<Pawn,AutoFlyingRaijin186.TravelState> travel=
            new Dictionary<Pawn,AutoFlyingRaijin186.TravelState>();
        public GameComponent_AutoFlyingRaijin186(Game game) { }
        public static GameComponent_AutoFlyingRaijin186 Current=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_AutoFlyingRaijin186>(Verse.Current.Game));
        public bool Enabled(Pawn pawn)=>pawn!=null&&enabled?.Contains(pawn)==true;
        public void SetEnabled(Pawn pawn,bool value)
        {
            if(pawn==null)return;
            enabled??=new List<Pawn>();
            if(value){if(!enabled.Contains(pawn))enabled.Add(pawn);}
            else{enabled.Remove(pawn);travel.Remove(pawn);}
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref enabled,"autoFlyingRaijin186",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            { enabled??=new List<Pawn>();enabled.RemoveAll(p=>p==null||p.Destroyed);travel.Clear(); }
        }
        public override void GameComponentTick()
        {
            // StartPath is the main trigger. This handles enabling the switch
            // part-way through a journey without doing path searches every tick.
            if(enabled==null||GenTicks.TicksGame%60!=0)return;
            foreach(Pawn pawn in enabled.ToList())
                if(pawn?.Spawned==true&&pawn.pather?.Moving==true)
                    AutoFlyingRaijin186.TryStep(pawn,pawn.pather.Destination,AutoFlyingRaijin186.CurrentEndMode(pawn));
        }
    }

    public static class AutoFlyingRaijin186
    {
        public const int MaxRouteCandidates=6,RetryTicks=180,TeleportInterval=120;
        public const float MinimumSavedCells=20f,MaximumRemainingFraction=.75f;
        [ThreadStatic] private static bool restoring;
        private static readonly AccessTools.FieldRef<Pawn_PathFollower,PathEndMode> EndMode=
            AccessTools.FieldRefAccess<Pawn_PathFollower,PathEndMode>("peMode");
        internal sealed class TravelState
        {
            internal Job job;internal Map map;internal LocalTargetInfo target;
            internal PathEndMode mode;internal int retryAfter,lastTeleport=-999999;
            internal bool teleported;
        }
        public static bool Enabled(Pawn pawn)=>GameComponent_AutoFlyingRaijin186.Current?.Enabled(pawn)==true;
        public static void SetEnabled(Pawn pawn,bool value)=>GameComponent_AutoFlyingRaijin186.Current?.SetEnabled(pawn,value);
        public static int LearningControlFloor=>Math.Max(0,Math.Min(NinjaAttributes.MaxLevel,
            NinjaRankUtility.RequiredProficiency(NinjaRankUtility.Grade(FlyingRaijinLearning.Record))));
        // Start the discount at the actual scroll-learning threshold, rather
        // than giving newly eligible learners most of the discount already.
        public static float Cost(Pawn pawn)
        {
            int floor=LearningControlFloor,max=NinjaAttributes.MaxLevel;
            int progress=Math.Max(0,Math.Min(max-floor,NinjaAttributes.NinjutsuLevel(pawn)-floor));
            return Math.Max(5f,15f-10f*progress/Math.Max(1,max-floor));
        }
        public static float ActualCost(Pawn pawn)=>ChakraUtility.CostWithMinimum(Cost(pawn),5f);
        // Automatic convenience travel must never spend the optional overdraw
        // allowance or create exhaustion. Manual casting keeps its own policy.
        public static bool CanAfford(Pawn pawn)
        {
            return ChakraUtility.CanPayWithReserve(pawn,Cost(pawn),.2f,5f);
        }
        public static PathEndMode CurrentEndMode(Pawn pawn)=>pawn?.pather!=null?EndMode(pawn.pather):PathEndMode.None;
        public static IEnumerable<FloatMenuOption> MenuOptions(Pawn pawn,string abilityId)
        {
            if(abilityId!=FlyingRaijinLearning.Blink||pawn?.Faction!=Faction.OfPlayer)yield break;
            bool active=Enabled(pawn);
            var option=new FloatMenuOption((active?"NAR_AutoRaijinDisable186":"NAR_AutoRaijinEnable186").Translate(),
                ()=>SetEnabled(pawn,!active));
            option.tooltip=NinjaTooltip167.Signal("NAR_AutoRaijinHelp186".Translate(
                ActualCost(pawn).ToString("0.#"),NinjaAttributes.NinjutsuLevel(pawn)));
            yield return option;
        }
        public static bool EligibleMovement(Pawn pawn)
        {
            if(pawn?.Spawned!=true||!pawn.IsColonistPlayerControlled||pawn.Dead||pawn.Downed||pawn.InMentalState||
                CloneCreationRules.IsTemporaryClone(pawn)||!FlyingRaijinLearning.CanUse(pawn,out _))return false;
            Job job=pawn.CurJob;
            // Eligibility follows actual path movement, not a whitelist of job
            // names. This also supports new mod jobs without per-job patches.
            // The combat combo owns its own teleport sequencing while active.
            return job?.def != null && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RaijinCombat205>(pawn.Map)).State(pawn) == null;
        }
        public static IEnumerable<IntVec3> CoordinateCells(Pawn pawn)
        {
            Map map=pawn?.Map;if(map==null)yield break;
            var seen=new HashSet<IntVec3>();
            foreach(string id in new[]{"SC_FlyingRaijinMark",FlyingRaijinTools178.Lodged})
            {
                ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail(id);if(def==null)continue;
                foreach(Thing mark in map.listerThings.ThingsOfDef(def))
                    if(mark.Spawned&&!mark.Destroyed&&
                        FlyingRaijinUtility.SharedCoordinateNetwork(mark.TryGetComp<CompFlyingRaijinMarkThing>()?.Caster,pawn)&&
                        seen.Add(mark.Position))yield return mark.Position;
            }
        }
        private static float RouteCost(Pawn pawn,IntVec3 start,LocalTargetInfo target,PathEndMode mode)
        {
            PawnPath path=null;
            try
            {
#if RIMWORLD_1_7
                path=pawn.Map.pathFinder.FindPathNow(start,target,pawn,peMode:mode);
#else
                path=pawn.Map.pathFinder.FindPathNow(start,target,TraverseParms.For(pawn,Danger.Deadly),peMode:mode);
#endif
                return path?.Found==true?path.TotalCost:float.PositiveInfinity;
            }
            finally{if(path?.Found==true)path.ReleaseToPool();}
        }
        private static bool ValidTarget(Pawn pawn,LocalTargetInfo target,PathEndMode mode)
        {
            return target.IsValid&&target.Cell.InBounds(pawn.Map)&&mode!=PathEndMode.None&&
                (!target.HasThing||target.Thing.Spawned&&!target.Thing.Destroyed&&target.Thing.Map==pawn.Map)&&
                target.Cell.InAllowedArea(pawn);
        }
        // Returns an actual safe landing and measured route costs, not just the
        // geometrically closest marker (which might be behind a wall).
        public static bool TryPlan(Pawn pawn,LocalTargetInfo target,PathEndMode mode,
            out IntVec3 landing,out float beforeCost,out float afterCost)
        {
            landing=IntVec3.Invalid;beforeCost=afterCost=float.PositiveInfinity;
            if(!EligibleMovement(pawn)||!ValidTarget(pawn,target,mode)||
                !CanAfford(pawn))return false;
            var candidates=new List<IntVec3>();
            foreach(IntVec3 coordinate in CoordinateCells(pawn).OrderBy(c=>c.DistanceToSquared(target.Cell)))
            {
                if(FlyingRaijinUtility.TryFindLanding(pawn,coordinate,pawn.Map,out IntVec3 cell,true)&&
                    cell!=pawn.Position&&!candidates.Contains(cell))candidates.Add(cell);
                if(candidates.Count>=MaxRouteCandidates)break;
            }
            if(candidates.Count==0)return false;
            beforeCost=RouteCost(pawn,pawn.Position,target,mode);
            if(float.IsInfinity(beforeCost)||float.IsNaN(beforeCost))return false;
            float saving=MinimumSavedCells*Math.Max(1,pawn.TicksPerMoveCardinal);
            if(beforeCost<saving)return false;
            foreach(IntVec3 cell in candidates)
            {
                float cost=RouteCost(pawn,cell,target,mode);
                if(float.IsInfinity(cost)||float.IsNaN(cost)||beforeCost-cost<saving||
                    cost>beforeCost*MaximumRemainingFraction||cost>=afterCost)continue;
                landing=cell;afterCost=cost;
            }
            return landing.IsValid;
        }
        public static bool TryStep(Pawn pawn,LocalTargetInfo target,PathEndMode mode)
        {
            if(restoring||!Enabled(pawn)||!EligibleMovement(pawn)||pawn.pather?.Moving!=true||
                !ValidTarget(pawn,target,mode))return false;
            var component=GameComponent_AutoFlyingRaijin186.Current;
            if(component==null)return false;
            if(!component.travel.TryGetValue(pawn,out TravelState state))
                component.travel[pawn]=state=new TravelState();
            int now=GenTicks.TicksGame;Job job=pawn.CurJob;Map map=pawn.Map;
            if(state.job!=job||state.map!=map||state.target!=target||state.mode!=mode)
            {state.job=job;state.map=map;state.target=target;state.mode=mode;state.teleported=false;state.retryAfter=0;}
            if(state.teleported||now<state.retryAfter||now-state.lastTeleport<TeleportInterval)return false;
            state.retryAfter=now+RetryTicks;
            if(!TryPlan(pawn,target,mode,out IntVec3 landing,out _,out _)||
                !FlyingRaijinUtility.SafeLanding(pawn,landing,map,true)||!CanAfford(pawn))return false;
            restoring=true;
            try
            {
                if(!FlyingRaijinUtility.TryTeleportWithReserve(pawn,landing,map,Cost(pawn),.2f,5f))return false;
                state.teleported=true;state.lastTeleport=now;
                // Notify_Teleported preserves the job but clears its path.
                // Restart precisely the same movement; never replace its job,
                // carrying container, work targets, or reservations.
                if(pawn.CurJob==job&&pawn.Spawned&&pawn.Map==map&&ValidTarget(pawn,target,mode))
                    pawn.pather.StartPath(target,mode);
                return true;
            }
            finally{restoring=false;}
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower),nameof(Pawn_PathFollower.StartPath))]
    internal static class AutoFlyingRaijinMovement186
    {
        private static void Postfix(Pawn_PathFollower __instance,Pawn ___pawn)
        {
            if(__instance.Moving)
                AutoFlyingRaijin186.TryStep(___pawn,__instance.Destination,AutoFlyingRaijin186.CurrentEndMode(___pawn));
        }
    }
    [StaticConstructorOnStartup]
    internal static class AutoFlyingRaijinDeckMenu186
    {
        static AutoFlyingRaijinDeckMenu186(){NinjaCommandDeck163.SkillOptions186+=AutoFlyingRaijin186.MenuOptions;}
    }
    [HarmonyPatch]
    internal static class AutoFlyingRaijinAbilityMenu186
    {
        private static MethodBase TargetMethod()=>AccessTools.PropertyGetter(typeof(Command_Ability),nameof(Gizmo.RightClickFloatMenuOptions));
        private static void Postfix(Gizmo __instance,ref IEnumerable<FloatMenuOption> __result)
        {
            if(__instance is Command_Ability command&&command.Ability?.def?.defName==FlyingRaijinLearning.Blink)
                __result=(__result??Enumerable.Empty<FloatMenuOption>()).Concat(
                    AutoFlyingRaijin186.MenuOptions(command.Ability.pawn,command.Ability.def.defName));
        }
    }
}
