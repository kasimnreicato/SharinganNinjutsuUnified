using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    public sealed class GameComponent_Raijin205 : GameComponent
    {
        List<Pawn> enabled=new List<Pawn>();
        public GameComponent_Raijin205(Game game){}
        public static GameComponent_Raijin205 Current=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_Raijin205>(Verse.Current.Game));
        public IEnumerable<Pawn> EnabledPawns=>enabled;
        internal bool HasEnabledPawns=>enabled.Count>0;
        public bool Enabled(Pawn p)=>p!=null&&enabled.Contains(p);
        public void Set(Pawn p,bool value)
        {
            if(p==null)return;
            if(value){if(!enabled.Contains(p))enabled.Add(p);GameComponent_RaijinEquipment178.Current?.Equip(p);}
            else{enabled.Remove(p);(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RaijinCombat205>(p.MapHeld))?.Cancel(p);}
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref enabled,"raijinCombat205",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){enabled??=new List<Pawn>();enabled.RemoveAll(p=>p==null||p.Destroyed);}
        }
    }

    public static class Raijin205
    {
        [ThreadStatic] static bool dodging;
        public static string T(string key,params object[] args)=>NinjaLocalization.T("NR205_"+key,args);
        public static bool Enabled(Pawn p)=>GameComponent_Raijin205.Current?.Enabled(p)==true;
        public static bool CanPlanEtch(Pawn p,LocalTargetInfo target)=>FlyingRaijinTools178.Usable(p)&&target.IsValid&&target.Cell.InBounds(p.Map)&&
            !target.Cell.Fogged(p.Map)&&target.Thing!=p&&(!target.HasThing||target.Thing.Spawned&&target.Thing.Map==p.Map)&&
            (target.Pawn!=null||target.Cell.Standable(p.Map))&&p.CanReach(target,PathEndMode.Touch,Danger.Deadly);
        public static bool Fighter(Pawn p)=>FlyingRaijinTools178.Usable(p)&&!CloneCreationRules.IsTemporaryClone(p)&&p.Drafted&&
            !p.WorkTagIsDisabled(WorkTags.Violent)&&p.kindDef.canMeleeAttack;
        public static bool Enemy(Pawn p,Pawn target)=>target?.Spawned==true&&target.Map==p.Map&&target!=p&&!target.Dead&&!target.Downed&&
            target.HostileTo(p)&&!target.Position.Fogged(p.Map)&&!ShadowCloneNinjutsuSafety.Protects(p,target);
        public static bool HasMark(Pawn p,Pawn target)
        {
            if(target?.Spawned!=true||target.Map!=p.Map)return false;
            var comp=target.health.hediffSet.GetFirstHediffOfDef(FlyingRaijinUtility.MarkHediffDef)?.TryGetComp<HediffComp_FlyingRaijinMark>();
            return FlyingRaijinUtility.SharedCoordinateNetwork(comp?.Caster,p)||AutoFlyingRaijin186.CoordinateCells(p).Any(c=>c.DistanceToSquared(target.Position)<=2);
        }
        public static void Lodge(Pawn owner,Pawn target)
        {
            if(owner==null||target?.Spawned!=true)return;
            // The consumed throwing tool becomes a real recoverable object on
            // the victim, rather than minting a second kunai or a fake marker.
            var item=ThingMaker.MakeThing(ThingDef.Named(FlyingRaijinTools178.Item));
            if(target.inventory?.innerContainer.TryAdd(item,false)!=true)
            {item.Destroy();FlyingRaijinTools178.Land(owner,target.Position,target.Map);return;}
            var h=target.health.hediffSet.GetFirstHediffOfDef(FlyingRaijinUtility.MarkHediffDef);
            bool created=h==null;h=h??target.health.AddHediff(FlyingRaijinUtility.MarkHediffDef);
            var comp=h.TryGetComp<HediffComp_FlyingRaijinMark>();
            comp.Caster=FlyingRaijinUtility.SharedOwner(owner);if(created)comp.kunaiOnly205=true;comp.lodgedKunai205++;
            FlyingRaijinUtility.PlayMarkSound(target.Position,target.Map);
        }
        public static int RecoverArrived(Pawn p)
        {
            if(!FlyingRaijinTools178.Usable(p))return 0;
            int recovered=0;
            foreach(var target in p.Map.mapPawns.AllPawnsSpawned.Where(t=>t!=p&&t.Position.AdjacentTo8WayOrInside(p.Position)&&p.CanReachImmediate(t,PathEndMode.Touch)).ToList())
            {
                var h=target.health.hediffSet.GetFirstHediffOfDef(FlyingRaijinUtility.MarkHediffDef);
                var comp=h?.TryGetComp<HediffComp_FlyingRaijinMark>();
                if(comp==null||comp.lodgedKunai205<=0||!FlyingRaijinUtility.SharedCoordinateNetwork(comp.Caster,p))continue;
                while(comp.lodgedKunai205>0)
                {
                    var item=target.inventory?.innerContainer.FirstOrDefault(t=>t.def.defName==FlyingRaijinTools178.Item);
                    if(item==null){comp.lodgedKunai205=0;break;}
                    var one=item.SplitOff(1);
                    if(p.inventory.innerContainer.TryAdd(one,false)){comp.lodgedKunai205--;recovered++;}
                    else{if(!target.inventory.innerContainer.TryAdd(one,false))GenPlace.TryPlaceThing(one,target.Position,target.Map,ThingPlaceMode.Near);break;}
                }
                if(comp.lodgedKunai205==0&&comp.kunaiOnly205)target.health.RemoveHediff(h);
            }
            foreach(var cell in GenRadial.RadialCellsAround(p.Position,1.5f,true).Where(c=>c.InBounds(p.Map)))
                foreach(var mark in cell.GetThingList(p.Map).Where(t=>t.def.defName==FlyingRaijinTools178.Lodged).ToList())
                    if(FlyingRaijinUtility.SharedCoordinateNetwork(mark.TryGetComp<CompFlyingRaijinMarkThing>()?.Caster,p)&&
                        p.CanReachImmediate(mark,PathEndMode.Touch)&&FlyingRaijinTools178.Recover(p,mark))recovered++;
            return recovered;
        }
        public static Thing EnsureHome(Pawn p)
        {
            var old=p.Position.GetThingList(p.Map).FirstOrDefault(t=>t.def==FlyingRaijinUtility.MarkThingDef&&
                FlyingRaijinUtility.SharedCoordinateNetwork(t.TryGetComp<CompFlyingRaijinMarkThing>()?.Caster,p));
            if(old!=null)return old;
            if(!FlyingRaijinUtility.SafeLanding(p,p.Position,p.Map))return null;
            var mark=GenSpawn.Spawn(FlyingRaijinUtility.MarkThingDef,p.Position,p.Map);
            mark.TryGetComp<CompFlyingRaijinMarkThing>().Caster=FlyingRaijinUtility.SharedOwner(p);
            FlyingRaijinUtility.PlayMarkSound(p.Position,p.Map);return mark;
        }
        public static bool Blink(Pawn p,IntVec3 cell)
        {
            if(cell==p.Position||!FlyingRaijinLearning.CanUse(p,out _)||!FlyingRaijinUtility.SafeLanding(p,cell,p.Map)||
                !ChakraUtility.TrySpendWithReserve(p,AutoFlyingRaijin186.Cost(p),.5f,5f))return false;
            return FlyingRaijinUtility.TryTeleportExact(p,cell,p.Map);
        }
        public static IntVec3 Landing(Pawn p,Pawn target)=>GenRadial.RadialCellsAround(target.Position,1.5f,false)
            .Where(c=>FlyingRaijinUtility.SafeLanding(p,c,p.Map)&&FlyingRaijinUtility.FindMarkCellNear(p,p.Map,c,2f)!=null&&ReachabilityImmediate.CanReachImmediate(c,target,p.Map,PathEndMode.Touch,p))
            .OrderBy(c=>c.DistanceToSquared(p.Position)).DefaultIfEmpty(IntVec3.Invalid).First();
        public static IntVec3 Retreat(Pawn p,Pawn target,IntVec3 home)
        {
            var threat=target?.Position??p.Position;
            if(!threat.InBounds(p.Map))threat=p.Position;
            var candidates=new List<IntVec3>();
            foreach(var mark in AutoFlyingRaijin186.CoordinateCells(p))
                if(FlyingRaijinUtility.TryFindLanding(p,mark,p.Map,out var cell)&&cell!=p.Position)candidates.Add(cell);
            return candidates.Distinct().OrderByDescending(c=>c.DistanceToSquared(threat)>=64)
                .ThenBy(c=>c.DistanceToSquared(home)).ThenByDescending(c=>c.DistanceToSquared(threat)).DefaultIfEmpty(IntVec3.Invalid).First();
        }
        public static bool Evade(Pawn p)
        {
            if(dodging||!FlyingRaijinTools178.Usable(p)||CloneCreationRules.IsTemporaryClone(p)||NinjaAttributes.NinjutsuLevel(p)<20||
                NinjaAttributes.Knowledge(p) < NinjaAttributes.MaxLevel||
                !AutoFlyingRaijin186.CanAfford(p))return false;
            var destinations=RaijinEvasion208.Destinations(p);
            foreach(var cell in destinations)
            {
                dodging=true;
                try
                {
                    var combat=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RaijinCombat205>(p.Map));
                    var pursuit=combat.CapturePursuit(p);
                    if(!RaijinEvasion208.TryBlink(p,cell))return false;
                    combat.Cancel(p);
                    combat.ResumeAfterEvasion(pursuit,true);
                    return true;
                }
                finally{dodging=false;}
            }
            return false;
        }
        public static IEnumerable<FloatMenuOption> Menu(Pawn p,string id)
        {
            if(id!=FlyingRaijinLearning.Blink||p?.Faction!=Faction.OfPlayer)yield break;
            yield return new FloatMenuOption(T(Enabled(p)?"Disable":"Enable"),()=>GameComponent_Raijin205.Current.Set(p,!Enabled(p)))
                {tooltip=NinjaTooltip167.Signal(T("Help"))};
        }
        public static bool Volley(Pawn p,IEnumerable<IntVec3> cells)
        {
            var chosen=cells.Distinct().ToList();
            if(chosen.Count==0||chosen.Count>FlyingRaijinTools178.Count(p)||chosen.Any(c=>!FlyingRaijinTools178.CanThrow(p,c)))return false;
            foreach(var cell in chosen)if(!FlyingRaijinTools178.Throw(p,cell))return false;
            return true;
        }
    }

    public sealed class RaijinCombatState205 : IExposable
    {
        public Pawn caster,target;
        public IntVec3 home;
        public string sphere;
        public int stage,ticks,total,deadline,nextAttack;
        public bool hit;
        internal bool feedback;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster,"caster");Scribe_References.Look(ref target,"target");Scribe_Values.Look(ref home,"home");
            Scribe_Values.Look(ref sphere,"sphere");Scribe_Values.Look(ref stage,"stage");Scribe_Values.Look(ref ticks,"ticks");
            Scribe_Values.Look(ref total,"total");Scribe_Values.Look(ref deadline,"deadline");Scribe_Values.Look(ref nextAttack,"nextAttack");Scribe_Values.Look(ref hit,"hit");
        }
    }
    public sealed partial class MapComponent_RaijinCombat205 : MapComponent
    {
        public List<RaijinCombatState205> states=new List<RaijinCombatState205>();
        readonly Dictionary<Pawn,Pawn> previous=new Dictionary<Pawn,Pawn>();
        readonly Dictionary<Pawn,int> retry=new Dictionary<Pawn,int>();
        readonly Dictionary<Pawn,Dictionary<Pawn,int>> blockedTargets=new Dictionary<Pawn,Dictionary<Pawn,int>>();
        public MapComponent_RaijinCombat205(Map map):base(map){}
        public bool Busy(Pawn p)=>states.Any(s=>s.caster==p)||Pursuit(p)!=null;
        public RaijinCombatState205 State(Pawn p)=>states.FirstOrDefault(s=>s.caster==p);
        public static Ability Art(Pawn p,string id)=>p.abilities?.AllAbilitiesForReading.FirstOrDefault(a=>a.def.defName==id);
        static bool Charged(Pawn p,string id)=>p.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed(id=="NS_OdamaRasengan"?"NS_OdamaRasenganBuff":"NS_RasenganBuff"));
        static string ChargedSphere(Pawn p)=>Charged(p,"NS_OdamaRasengan")?"NS_OdamaRasengan":Charged(p,"NS_Rasengan")?"NS_Rasengan":null;
        bool InTouch(Pawn p,Pawn target)=>p.Position.AdjacentTo8WayOrInside(target.Position)&&p.CanReachImmediate(target,PathEndMode.Touch);
        bool Blocked(Pawn p,Pawn target)=>blockedTargets.TryGetValue(p,out var targets)&&targets.TryGetValue(target,out int tick)&&GenTicks.TicksGame<tick;
        void Block(RaijinCombatState205 s)
        {
            if(!blockedTargets.TryGetValue(s.caster,out var targets))blockedTargets[s.caster]=targets=new Dictionary<Pawn,int>();
            targets[s.target]=GenTicks.TicksGame+300;
            Finish(s);
        }
        public static Ability Sphere(Pawn p)
        {
            if(FiveElementUtility.Restrained(p)||p.stances?.stunner?.Stunned==true||NinjutsuCastState.Interrupted(p))return null;
            foreach(var id in new[]{"NS_OdamaRasengan","NS_Rasengan"})
            {
                var a=Art(p,id);
                if(a!=null&&a.CanCast&&!a.GizmoDisabled(out _)&&a.CanApplyOn(new LocalTargetInfo(p))&&
                    ChakraUtility.PaymentComp(p) is HediffComp_Chakra pool && pool.chakra-MasteryUtility.ActualCost(p,id)-2*AutoFlyingRaijin186.ActualCost(p)>=pool.Maximum*.5f-.001f)return a;
            }
            return null;
        }
        bool Free(Pawn p)
        {
            var j=p.CurJob;
            return p.jobs.jobQueue.Count==0&&!NinjutsuCastFeedback.TryGet(p,out _,out _)&&
                (j==null||j.ability==null&&(j.def==JobDefOf.AttackMelee||j.def==JobDefOf.AttackStatic||
                    j.def==JobDefOf.Wait_Combat||PursuitHold(p)||!j.playerForced&&(j.def==JobDefOf.Wait||j.def.isIdle)));
        }
        public bool Start(Pawn p,Pawn target)
        {
            if(!Raijin205.Enabled(p)||!Raijin205.Fighter(p)||Busy(p)||!Free(p)||!Raijin205.Enemy(p,target)||UnsafeDestination(p,target.Position)||
                p.Position.DistanceToSquared(target.Position)>32*32&&!Raijin205.HasMark(p,target)||
                retry.TryGetValue(p,out int next)&&GenTicks.TicksGame<next||Blocked(p,target)||!AutoFlyingRaijin186.CanAfford(p))return false;
            if(Raijin205.HasMark(p,target)&&!InTouch(p,target)&&!Raijin205.Landing(p,target).IsValid)
            {
                if(!blockedTargets.TryGetValue(p,out var targets))blockedTargets[p]=targets=new Dictionary<Pawn,int>();
                targets[target]=GenTicks.TicksGame+300;return false;
            }
            if(!Raijin205.HasMark(p,target)&&FlyingRaijinTools178.Count(p)<=0)return false;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(p.Map)).CancelAutomatic(p);
            if(Raijin205.EnsureHome(p)==null)return false;
            GameComponent_RaijinEquipment178.Current?.Equip(p);
            var state=new RaijinCombatState205{caster=p,target=target,home=p.Position};states.Add(state);previous[p]=target;
            Hold(p);Stage(state,Raijin205.HasMark(p,target)?2:0);return true;
        }
        void Hold(Pawn p)
        {
            var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_FlyingRaijinComboWait"));
            // This explicitly enabled mode is independent of the global automatic
            // ninjutsu switch, whose cleanup owns the generic clone-combat tag.
            job.expiryInterval=3000;job.checkOverrideOnExpire=false;job.dutyTag="SC_RaijinAutomatic205";
            // Movement is independent of weapon recovery and crowd control;
            // do not erase the native melee cooldown to accelerate attacks.
            if(p.stances.curStance is Stance_Warmup)p.stances.CancelBusyStanceHard();
            p.jobs.StartJob(job,JobCondition.InterruptForced,cancelBusyStances:false);
        }
        void Stage(RaijinCombatState205 s,int stage)
        {
            NinjutsuCastFeedback.EndCustom(s.caster,false);s.feedback=false;s.stage=stage;
            if(stage==2)s.sphere=ChargedSphere(s.caster)??Sphere(s.caster)?.def.defName;
            s.total=s.ticks=stage==0?20:stage==1?180:stage==2&&s.sphere!=null&&!Charged(s.caster,s.sphere)?Mathf.Max(1,Mathf.RoundToInt(Art(s.caster,s.sphere).verb.WarmupTime*s.caster.GetStatValue(StatDefOf.AimingDelayFactor)*60f)):0;
            if(stage==4)s.deadline=GenTicks.TicksGame+300;
        }
        public void Cancel(Pawn p)
        {
            pursuits.RemoveAll(r=>r.caster==p);
            foreach(var s in states.Where(s=>s.caster==p).ToList())Finish(s);
            EndPursuitHold(p);
        }
        void Finish(RaijinCombatState205 s)
        {
            states.Remove(s);NinjutsuCastFeedback.EndCustom(s.caster,false);
            if(s.caster==null)return;
            retry[s.caster]=GenTicks.TicksGame+1;
            if(s.caster.CurJob?.def.defName=="NS_FlyingRaijinComboWait"&&!(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(s.caster.Map)).Busy(s.caster))
                s.caster.jobs.EndCurrentJob(JobCondition.Succeeded,true);
        }
        public override void MapComponentTick()
        {
            if(pursuits.Count>0)TickPursuits();
            if(GenTicks.TicksGame%6==0&&GameComponent_Raijin205.Current is GameComponent_Raijin205 controller&&controller.HasEnabledPawns)
                foreach(var p in controller.EnabledPawns.ToList())
                {
                    if(p?.Map!=map||!Raijin205.Fighter(p)||Busy(p))continue;
                    previous.TryGetValue(p,out var last);
                    var ordered=p.CurJob?.def==JobDefOf.AttackMelee||p.CurJob?.def==JobDefOf.AttackStatic?p.CurJob.targetA.Pawn:null;
                    foreach(var enemy in map.mapPawns.AllPawnsSpawned.Where(e=>Raijin205.Enemy(p,e)&&(p.Position.DistanceToSquared(e.Position)<=32*32||Raijin205.HasMark(p,e)))
                        .OrderByDescending(e=>e==ordered).ThenBy(e=>e==last).ThenBy(e=>e.Position.DistanceToSquared(p.Position)))if(Start(p,enemy))break;
                }
            if(states.Count==0)return;
            foreach(var s in states.ToList())
            {
                Pawn p=s.caster;
                if(!Raijin205.Enabled(p)||!Raijin205.Fighter(p)||p.Map!=map||p.CurJob?.def.defName!="NS_FlyingRaijinComboWait"){Finish(s);continue;}
                if(s.stage<5&&!Raijin205.Enemy(p,s.target))
                {
                    // Once we have blinked in, a defeated/despawned victim must
                    // not strand the caster at the enemy position.
                    if(s.stage>=3&&ShouldRetreat(p))Stage(s,5);else Finish(s);
                    continue;
                }
                p.pather.StopDead();
                if(s.stage==0)
                {
                    if(--s.ticks>0)continue;
                    if(!FlyingRaijinTools178.Throw(p,new LocalTargetInfo(s.target))){Finish(s);continue;}
                    Stage(s,1);continue;
                }
                if(s.stage==1)
                {
                    if(Raijin205.HasMark(p,s.target)){Stage(s,2);continue;}
                    if(--s.ticks<=0)Finish(s);continue;
                }
                if(s.stage==2)
                {
                    // Decide whether entry is possible before charging/spending.
                    // A moving mark or a ring of fire must not cause repeated
                    // stationary charges against the same unreachable target.
                    bool touching=InTouch(p,s.target);
                    var landing=Raijin205.HasMark(p,s.target)?Raijin205.Landing(p,s.target):IntVec3.Invalid;
                    if(!touching&&!landing.IsValid){Block(s);continue;}
                    var art=Art(p,s.sphere);
                    if(s.sphere!=null&&Charged(p,s.sphere))
                    {NinjutsuCastFeedback.EndCustom(p,false);s.feedback=false;}
                    else if(art!=null&&Sphere(p)?.def.defName==s.sphere)
                    {
                        if(!s.feedback){NinjutsuCastFeedback.BeginCustom(p,s.sphere);s.feedback=true;}
                        NinjutsuCastFeedback.UpdateCustom(p,1f-s.ticks/(float)Mathf.Max(1,s.total));
                        if(--s.ticks>0)continue;
                        NinjutsuCastFeedback.EndCustom(p,false);s.feedback=false;
                        if(!art.Activate(p,LocalTargetInfo.Invalid)||!Charged(p,s.sphere))s.sphere=null;
                    }
                    else{s.sphere=null;NinjutsuCastFeedback.EndCustom(p,false);s.feedback=false;}
                    if(touching)
                    {Stage(s,4);continue;}
                    if(UnsafeDestination(p,s.target.Position)){if(ShouldRetreat(p))Stage(s,5);else Finish(s);continue;}
                    if(!Raijin205.Blink(p,landing)){Block(s);continue;}
                    Stage(s,4);continue;
                }
                if(s.stage==3){if(--s.ticks<=0)Stage(s,4);continue;}
                if(s.stage==4)
                {
                    if(ShouldRetreat(p)){Stage(s,5);continue;}
                    if(s.hit){s.hit=false;s.deadline=GenTicks.TicksGame+300;}
                    s.sphere=ChargedSphere(p);
                    if(GenTicks.TicksGame>=s.deadline){Finish(s);continue;}
                    if(!InTouch(p,s.target))
                    {var pursuit=CapturePursuit(p);Cancel(p);ResumeAfterEvasion(pursuit);continue;}
                    if(GenTicks.TicksGame<s.nextAttack||p.stances.FullBodyBusy)continue;
                    if(s.sphere==null&&Sphere(p)!=null){Stage(s,2);continue;}
                    var verb=p.meleeVerbs.TryGetMeleeVerb(s.target);
                    if(verb==null||!verb.CanHitTarget(s.target))
                    {
                        var pursuit=CapturePursuit(p);Cancel(p);ResumeAfterEvasion(pursuit);continue;
                    }
                    bool attempted=p.meleeVerbs.TryMeleeAttack(s.target,verb);s.nextAttack=GenTicks.TicksGame+1;
                    if(attempted&&s.sphere!=null&&!Charged(p,s.sphere))s.hit=true;continue;
                }
                if(s.stage==5)
                {
                    if(--s.ticks>0)continue;
                    var retreat=Raijin205.Retreat(p,s.target,s.home);
                    if(retreat.IsValid)Raijin205.Blink(p,retreat);
                    Finish(s);
                }
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref states,"raijinCombat205Sequences",LookMode.Deep);
            Scribe_Collections.Look(ref pursuits,"raijinPursuits207",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){pursuits??=new List<RaijinPursuit207>();pursuits.RemoveAll(r=>r?.caster==null||r.target==null);}
            if(Scribe.mode==LoadSaveMode.PostLoadInit){states??=new List<RaijinCombatState205>();states.RemoveAll(s=>s?.caster==null||s.target==null);}
        }
        public override void MapComponentDraw()
        {
            foreach(var w in Find.WindowStack.Windows.OfType<Window_RaijinVolley205>())if(w.Pawn?.Map==map)foreach(var c in w.Cells)GenDraw.DrawTargetHighlight(c);
        }
    }

    [StaticConstructorOnStartup]
    static class Raijin205Setup
    {
        static Raijin205Setup()
        {
            foreach(var id in new[]{FlyingRaijinLearning.Record,FlyingRaijinLearning.Blink})
            {var d=DefDatabase<AbilityDef>.GetNamedSilentFail(id);if(d!=null){d.displayGizmoWhileUndrafted=true;d.disableGizmoWhileUndrafted=false;}}
            NinjaCommandDeck163.SkillOptions186+=Raijin205.Menu;
            NinjutsuAvoidance205.BeforeDamage=Raijin205.Evade;
        }
    }
    [HarmonyPatch(typeof(MapComponent_FlyingRaijinCombo),nameof(MapComponent_FlyingRaijinCombo.Busy))]
    static class Raijin205Busy
    {static void Postfix(Pawn pawn,ref bool __result){if(pawn?.Map!=null)__result|=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RaijinCombat205>(pawn.Map)).Busy(pawn);}}
    [HarmonyPatch(typeof(MapComponent_FlyingRaijinCombo),nameof(MapComponent_FlyingRaijinCombo.SphereProgress))]
    static class Raijin205SphereVisual
    {
        static void Postfix(Pawn pawn,ref string id,ref float progress,ref bool __result)
        {var s=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RaijinCombat205>(pawn?.Map))?.State(pawn);if(!__result&&s?.stage==2){id=s.sphere;progress=1f-s.ticks/(float)Mathf.Max(1,s.total);__result=true;}}
    }
    [HarmonyPatch(typeof(FlyingRaijinCombo),"TryAutomatic")]
    static class Raijin205Automatic
    {
        static bool Prefix(Pawn pawn,Pawn enemy,ref bool __result)
        {if(!Raijin205.Enabled(pawn))return true;__result=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RaijinCombat205>(pawn.Map)).Start(pawn,enemy);return false;}
    }
    // An explicit Flying Raijin mode owns its decision loop. Otherwise the
    // general strategy can spend the same sphere or blink between two cycles.
    // Vanilla weapon attacks and direct player orders remain available.
    [HarmonyPatch(typeof(AutomaticCombatStrategy),nameof(AutomaticCombatStrategy.Tick))]
    static class Raijin205Strategy
    {static bool Prefix(Pawn pawn)=>!Raijin205.Enabled(pawn)||!Raijin205.Fighter(pawn);}
    [HarmonyPatch]
    static class Raijin205AbilityMenu
    {
        static MethodBase TargetMethod()=>AccessTools.PropertyGetter(typeof(Command_Ability),nameof(Gizmo.RightClickFloatMenuOptions));
        static void Postfix(Gizmo __instance,ref IEnumerable<FloatMenuOption> __result)
        {if(__instance is Command_Ability command)__result=(__result??Enumerable.Empty<FloatMenuOption>()).Concat(Raijin205.Menu(command.Ability.pawn,command.Ability.def.defName));}
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    static class Raijin205PreDamage
    {
        [HarmonyPriority(Priority.First+100)]
        static bool Prefix(Thing __instance,ref DamageInfo dinfo,ref DamageWorker.DamageResult __result)
        {
            if(dinfo.Amount<=0||!(__instance is Pawn p)||!Raijin205.Evade(p))return true;
            dinfo.SetAmount(0);__result=new DamageWorker.DamageResult{deflected=true};return false;
        }
    }
    [HarmonyPatch(typeof(FlyingRaijinUtility),"TeleportUnchecked")]
    static class Raijin205AutomaticRecovery
    {static void Postfix(Pawn caster,bool __result){if(__result)Raijin205.RecoverArrived(caster);}}
    [HarmonyPatch(typeof(Projectile),"CheckForFreeInterceptBetween")]
    static class Raijin205KunaiWalls
    {
        static void Postfix(Projectile __instance,Vector3 __0,Vector3 __1,ref bool __result)
        {
            if(__result||!(__instance is Projectile_RaijinKunai178)||!__instance.Spawned||__instance.Destroyed)return;
            var cells=GenSight.PointsOnLineOfSight(__0.ToIntVec3(),__1.ToIntVec3()).ToList();cells.Add(__1.ToIntVec3());
            foreach(var c in cells.Distinct())if(c.InBounds(__instance.Map)&&c!=__instance.Launcher?.Position&&NinjutsuWalls204.Blocks(c.GetEdifice(__instance.Map)))
            {__instance.Position=c;AccessTools.Method(__instance.GetType(),"Impact").Invoke(__instance,new object[]{c.GetEdifice(__instance.Map),false});__result=true;return;}
        }
    }
}
