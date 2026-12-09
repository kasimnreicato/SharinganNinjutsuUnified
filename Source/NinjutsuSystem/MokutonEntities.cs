using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public enum WoodEntityState { Growing, Moving, Binding, Attacking, Fading }
    [Flags] public enum WoodBindFlags { None=0, Movement=1, Attacks=2, Chakra=4 }
    // Components and existing clone hediff adapters share one lifetime manager.
    // Their own native Thing/Pawn serialization stores the actual record.
    public interface IWoodConstruct
    {
        Thing Entity { get; }
        Pawn Owner { get; }
        string ArtId { get; }
        string UniqueId { get; }
        int SkillLevel { get; }
        int ExpiresAt { get; }
        bool Alive { get; }
        void TickLifetime(int now);
        void Dismiss();
    }
    public sealed class CompProperties_WoodConstruct : CompProperties
    {
        public bool temporary=true;
        public CompProperties_WoodConstruct(){compClass=typeof(CompWoodConstruct);}
    }
    public sealed class CompWoodConstruct : ThingComp,IWoodConstruct
    {
        public Pawn caster,target;
        public Thing combatTarget;
        public List<WoodSenseContact> contacts=new List<WoodSenseContact>();
        public int salvo,nextAttackTick;public bool manualOrder;public List<Pawn> notified=new List<Pawn>();
        public string abilityId,uid,castId;
        public int level=1,bornTick,expiresAt,nextEffectTick,charges=3;
        public float maxHealth,maintenance,radius;
        public bool sustainCaster=true;
        public WoodBindFlags binding;
        public WoodEntityState state;
        public IntVec3 aimCell=IntVec3.Invalid;
        internal IntVec3 marchGoal=IntVec3.Invalid,marchLineStart=IntVec3.Invalid,marchLineEnd=IntVec3.Invalid,marchPrevious=IntVec3.Invalid;
        internal int marchLineStep,marchTick=-1000;
        public Thing groupRoot;
        public List<Thing> children=new List<Thing>();
        private bool released,dismissing;
        private int savedHitPoints=-1;
        private List<Pawn> affected=new List<Pawn>();
        public WoodArtDef Art=>Mokuton.Art(abilityId);
        public Thing Entity=>parent;
        public Pawn Owner=>caster;
        public string ArtId=>abilityId;
        public string UniqueId=>uid;
        public int SkillLevel=>level;
        public int ExpiresAt=>expiresAt;
        public bool Alive=>Valid;
        public void TickLifetime(int now)=>Update(now);
        public bool Valid=>parent?.Spawned==true&&!parent.Destroyed&&caster!=null&&
            (!sustainCaster||!caster.Dead&&caster.Spawned&&caster.Map==parent.Map)&&
            (target==null||!target.Dead&&target.Spawned&&target.Map==parent.Map);
        public float CurrentHealth=>parent is Pawn p?p.health.summaryHealth.SummaryHealthPercent*maxHealth:parent.HitPoints;
        public void Initialize(Pawn owner,string ability,int skill,Pawn boundTarget=null,WoodBindFlags flags=WoodBindFlags.None,int? lifespan=null)
        {
            caster=owner;abilityId=ability;level=Mathf.Clamp(skill,1,5);target=boundTarget;binding=flags;
            var art=Art;charges=art?.attackCharges??3;bornTick=Find.TickManager.TicksGame;uid=Guid.NewGuid().ToString("N");castId=uid;state=flags!=WoodBindFlags.None?WoodEntityState.Binding:WoodEntityState.Growing;
            expiresAt=bornTick+(lifespan??Mathf.Max(60,Mathf.RoundToInt((art?.duration??1200)*
                (art?.At(art.durationLevels,level)??1f)*Mokuton.Config.duration*(art?.art==WoodArt.FlowerForest?Mokuton.Config.pollenDuration:1f))));
            maxHealth=Mathf.Max(1,(art?.health??300)*(art?.At(art.powerLevels,level)??1f)*Mokuton.Config.health*(SageModeUtility.Active(owner)?art?.sageHealth??1.2f:1f));
            sustainCaster=art?.sustainCaster??true;radius=(art?.radius??1)*(art?.At(art.radiusLevels,level)??1f)*(SageModeUtility.Active(owner)?art?.sageRadius??1.15f:1f);
            maintenance=Mathf.Max(1,MokutonCosts.Quote(owner,ability));
            if(!(parent is Pawn))
            {
                // ThingMaker has already queried this immutable native stat.
                // Recompute after assigning this cast's level, then retain the
                // native rounding policy as the entity's displayed durability.
                StatDefOf.MaxHitPoints.Worker.ClearCacheForThing(parent);
                maxHealth=parent.MaxHitPoints;parent.HitPoints=parent.MaxHitPoints;
            }
            if(parent.Spawned)BindTarget();
        }
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            released=false;dismissing=false;
            NinjaMapComponents225.Get<MapComponent_Mokuton>(parent.Map).Register(this);
            if(respawningAfterLoad)return;
            BindTarget();
            if(parent.def.defName!="NS_WoodAttackPulse"&&parent.def.defName!="NS_WoodCloneDebris")
                WoodVisuals.At(parent.Map,WoodMotion.Erupt,parent.Position,parent is Pawn?(Art?.art==WoodArt.Buddha?3.3f:1.8f):.74f);
        }
        private void BindTarget(){if(target!=null&&binding!=WoodBindFlags.None&&target.Spawned&&target.Map==parent.Map)Bind(target,binding);}
        public void Bind(Pawn pawn,WoodBindFlags flags)
        {
            if(pawn==null||pawn.Dead||!pawn.Spawned||pawn.Map!=parent.Map)return;
            if(!affected.Contains(pawn))affected.Add(pawn);WoodBindings.Attach(pawn,parent,flags);
        }
        internal void Update(int now)
        {
            if(!Valid||expiresAt<=now||groupRoot!=null&&(!groupRoot.Spawned||groupRoot.Destroyed)){Dismiss();return;}
            if(target!=null&&binding!=WoodBindFlags.None)
            {if(Art?.art==WoodArt.Dragon&&parent.Position.DistanceTo(target.Position)>3.2f){binding=WoodBindFlags.None;WoodBindings.Detach(target,parent);}else BindTarget();}
            if(now>=nextEffectTick)
            {nextEffectTick=now+Mathf.Max(15,Mathf.RoundToInt((Art?.effectInterval??30)*(Art?.art==WoodArt.Sense?Art.At(Art.senseIntervalLevels,level):1f)));MokutonEntityEffects.Tick(this);}
        }
        public void Dismiss()
        {
            if(parent.Destroyed||dismissing)return;dismissing=true;
            ReleaseLinks();
            parent.Destroy(DestroyMode.Vanish);
        }
        private void ReleaseLinks()
        {
            if(released)return;released=true;
            foreach(var pawn in affected)WoodBindings.Detach(pawn,parent);
            affected.Clear();
            foreach(var child in children.ToArray())if(child!=null&&!child.Destroyed)child.TryGetComp<CompWoodConstruct>()?.Dismiss();
            children.Clear();
            if(groupRoot!=null&&!groupRoot.Destroyed)groupRoot.TryGetComp<CompWoodConstruct>()?.Dismiss();
        }
        public void AddChild(Thing child){if(child==null||child==parent||children.Contains(child))return;children.Add(child);child.TryGetComp<CompWoodConstruct>().groupRoot=parent;}
        public override void PostDeSpawn(Map map,DestroyMode mode=DestroyMode.Vanish)
        {
            if(parent.def.defName!="NS_WoodAttackPulse")
                WoodVisuals.At(map,WoodMotion.Break,parent.Position,parent is Pawn?2.1f:.62f);
            dismissing=true;ReleaseLinks();NinjaMapComponents225.Get<MapComponent_Mokuton>(map)?.Deregister(this);if(Art?.art==WoodArt.Buddha)WoodSummons.SyncAssault(caster);base.PostDeSpawn(map,mode);
        }
        public override void PostDestroy(DestroyMode mode,Map previousMap)
        {ReleaseLinks();base.PostDestroy(mode,previousMap);}
        public override void PostExposeData()
        {
            base.PostExposeData();Scribe_Collections.Look(ref contacts,"woodSenseContacts",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit)contacts??=new List<WoodSenseContact>();
            Scribe_References.Look(ref caster,"woodCaster");Scribe_References.Look(ref target,"woodTarget");Scribe_References.Look(ref combatTarget,"woodCombatTarget");
            Scribe_Values.Look(ref salvo,"woodSalvo");Scribe_Values.Look(ref nextAttackTick,"woodNextAttack");Scribe_Values.Look(ref manualOrder,"woodManualOrder");Scribe_Collections.Look(ref notified,"woodNotified",LookMode.Reference);if(Scribe.mode==LoadSaveMode.PostLoadInit)notified??=new List<Pawn>();
            Scribe_Values.Look(ref abilityId,"woodArt");Scribe_Values.Look(ref uid,"woodUid");Scribe_Values.Look(ref castId,"woodCastId");Scribe_Values.Look(ref level,"woodLevel",1);
            Scribe_Values.Look(ref bornTick,"woodBorn");Scribe_Values.Look(ref expiresAt,"woodExpires");Scribe_Values.Look(ref nextEffectTick,"woodNextEffect");
            Scribe_Values.Look(ref charges,"woodCharges",3);Scribe_Values.Look(ref maxHealth,"woodHealth");Scribe_Values.Look(ref maintenance,"woodMaintenance");
            Scribe_Values.Look(ref radius,"woodRadius");Scribe_Values.Look(ref sustainCaster,"woodSustain",true);Scribe_Values.Look(ref binding,"woodBinding");Scribe_Values.Look(ref state,"woodState");
            Scribe_Values.Look(ref aimCell,"woodAim");
            if(Art?.art==WoodArt.Buddha)
            {
                Scribe_Values.Look(ref marchGoal,"woodMarchGoal",IntVec3.Invalid);
                Scribe_Values.Look(ref marchLineStart,"woodMarchStart",IntVec3.Invalid);
                Scribe_Values.Look(ref marchLineEnd,"woodMarchEnd",IntVec3.Invalid);
                Scribe_Values.Look(ref marchPrevious,"woodMarchPrevious",IntVec3.Invalid);
                Scribe_Values.Look(ref marchLineStep,"woodMarchStep");
                Scribe_Values.Look(ref marchTick,"woodMarchTick",-1000);
            }
            Scribe_Collections.Look(ref affected,"woodAffected",LookMode.Reference);if(Scribe.mode==LoadSaveMode.PostLoadInit)affected??=new List<Pawn>();
            Scribe_References.Look(ref groupRoot,"woodGroupRoot");Scribe_Collections.Look(ref children,"woodChildren",LookMode.Reference);if(Scribe.mode==LoadSaveMode.PostLoadInit)children??=new List<Thing>();
            if(Scribe.mode==LoadSaveMode.Saving)savedHitPoints=parent.HitPoints;
            Scribe_Values.Look(ref savedHitPoints,"woodCurrentHitPoints",-1);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&!(parent is Pawn))
            {StatDefOf.MaxHitPoints.Worker.ClearCacheForThing(parent);if(savedHitPoints>=0)parent.HitPoints=savedHitPoints;}
        }
        public override string CompInspectStringExtra()=>"MW_ConstructStatus".Translate(Art?.LabelCap.ToString()??abilityId,level,Mathf.CeilToInt(Mathf.Max(0,expiresAt-Find.TickManager.TicksGame)/60f),CurrentHealth,maxHealth);
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if(parent is Pawn wood&&caster?.Faction==Faction.OfPlayer)foreach(var command in WoodSummons.Commands(this))yield return command;
            if(caster?.Faction==Faction.OfPlayer)yield return new Command_Action{defaultLabel="MW_Dismiss".Translate(),defaultDesc="MW_DismissHelp".Translate(),icon=ContentFinder<Texture2D>.Get(Art?.iconPath??"Things/Items/HashiramaCells"),action=Dismiss};
        }
        public override void PostDrawExtraSelectionOverlays(){if(radius>1&&parent.Spawned)GenDraw.DrawRadiusRing(parent.Position,radius);}
    }
    public static class MokutonEntityEffects
    {
        private static readonly Dictionary<WoodArt,Action<CompWoodConstruct>> Handlers=new Dictionary<WoodArt,Action<CompWoodConstruct>>();
        public static void Register(WoodArt art,Action<CompWoodConstruct> action)=>Handlers[art]=action;
        public static void Tick(CompWoodConstruct comp){if(comp.Art!=null&&Handlers.TryGetValue(comp.Art.art,out var handler))handler(comp);}
    }
    public sealed class MapComponent_Mokuton : MapComponent
    {
        private readonly List<IWoodConstruct> active=new List<IWoodConstruct>();
        private readonly Dictionary<Pawn,List<CompWoodConstruct>> shields=new Dictionary<Pawn,List<CompWoodConstruct>>();
        public MapComponent_Mokuton(Map map):base(map){}
        public IReadOnlyList<IWoodConstruct> Active=>active;
        public void Register(IWoodConstruct comp)
        {
            if(!active.Any(item=>item.Entity==comp.Entity))active.Add(comp);
            if(comp is CompWoodConstruct shield&&shield.Art?.art==WoodArt.MaskShield&&shield.target!=null)
            {if(!shields.TryGetValue(shield.target,out var list))shields[shield.target]=list=new List<CompWoodConstruct>();if(!list.Contains(shield))list.Add(shield);}
        }
        public void Deregister(IWoodConstruct comp)
        {active.Remove(comp);if(comp is CompWoodConstruct shield&&shield.target!=null&&shields.TryGetValue(shield.target,out var list)){list.Remove(shield);if(list.Count==0)shields.Remove(shield.target);}}
        public CompWoodConstruct Shield(Pawn pawn)=>pawn!=null&&shields.TryGetValue(pawn,out var list)?list.FirstOrDefault(s=>s.Valid&&!s.parent.Destroyed):null;
        public override void MapComponentTick()
        {
            int now=Find.TickManager.TicksGame;
            if(now%5==0)
                for(int i=active.Count-1;i>=0;i--)
                    if(active[i] is CompWoodConstruct construct && BuddhaMarch.Handles(construct))BuddhaMarch.Advance(construct,now);
            if(now%15!=0)return;
            for(int i=active.Count-1;i>=0;i--)
            {if(i>=active.Count)continue;var comp=active[i];if(comp.Entity==null||comp.Entity.Destroyed||!comp.Entity.Spawned){active.RemoveAt(i);continue;}comp.TickLifetime(now);}
        }
    }
    public class Building_MokutonConstruct : Building
    {
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)=>base.Destroy(DestroyMode.Vanish);
        protected override void DrawAt(Vector3 drawLoc,bool flip=false) { }
        public override void Print(SectionLayer layer) { }
    }
    public sealed class Thing_MokutonPulse : ThingWithComps
    {
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)=>base.Destroy(DestroyMode.Vanish);
        protected override void DrawAt(Vector3 drawLoc,bool flip=false) { }
    }
    public static class MokutonEntities
    {
        public static Thing Spawn(Pawn caster,string artId,string thingId,IntVec3 cell,Pawn target=null,WoodBindFlags flags=WoodBindFlags.None,Rot4? rotation=null,int? duration=null)
        {
            if(caster?.Spawned!=true||!cell.InBounds(caster.Map))return null;
            var def=DefDatabase<ThingDef>.GetNamed(thingId);if(def.category!=ThingCategory.Ethereal&&cell.GetEdifice(caster.Map)!=null)return null;
            foreach(var occupied in GenAdj.OccupiedRect(cell,rotation??Rot4.North,def.size).Where(c=>def.category!=ThingCategory.Ethereal))
                if(!occupied.InBounds(caster.Map)||occupied.GetThingList(caster.Map).Any(t=>t.def.category==ThingCategory.Building||t.def.category==ThingCategory.Item||t is Plant||t is Pawn&&def.passability!=Traversability.Standable))return null;
            var thing=ThingMaker.MakeThing(def,def.MadeFromStuff?ThingDefOf.WoodLog:null);
            if(def.CanHaveFaction)thing.SetFaction(caster.Faction);var comp=thing.TryGetComp<CompWoodConstruct>();
            if(comp==null){thing.Destroy();return null;}
            comp.Initialize(caster,artId,Mokuton.Level(caster,artId),target,flags,duration);
            try{GenSpawn.Spawn(thing,cell,caster.Map,rotation??Rot4.North);return thing;}
            catch{if(!thing.Destroyed)thing.Destroy();throw;}
        }
    }
}
