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
    public enum HeroStage { NeutralScout, HostilityDetected, CloneArmySpawn, CloneFormation, RasenshurikenAttack, GiantRasenganAssault, NormalClonesDefeated, ChakraCloakCloneSpawn, ChakraCloakCloneCombat, EncounterFinished, OriginalArrival, OriginalCombat }
    public enum HeroRole { Scout, Battle, Cloak }
    public enum HeroSquadState { Forming, Charging, Released, Interrupted }
    public enum HeroArtRole { None, Genjutsu, Tsukuyomi, Kamui, Kotoamatsukami }
    public sealed class HeroArtExtension : DefModExtension { public HeroArtRole role; public Type effectClass; }
    public sealed class Hediff_HeroConstitution : HediffWithComps { public override bool Visible=>false; }
    public sealed class HeroProfile
    {
        public float chakra=6000, recoveryPerSecond=80, healthScale=3, damageTaken=.40f, projectileDodge=.25f;
        public float strength=450, agility=500, endurance=500, ninjutsu=18, knowledge=18;
        public HediffDef constitution;
    }
    public sealed class HeroOutfit { public ThingDef apparel; public Color color=Color.white; }
    public sealed class SpecialHeroDef : Def
    {
        public Type brainClass=typeof(NarutoBrain);
        public PawnKindDef pawnKind;
        public float age=17;
        public HairDef hair;
        public Color hairColor=new Color(1f,.78f,.12f);
        public string heritage;
        public int cloakTails=9;
        public TraderKindDef traderKind;
        public List<ThingDef> merchantStock=new List<ThingDef>();
        public List<HeroOutfit> outfit=new List<HeroOutfit>();
        public HeroProfile ordinary=new HeroProfile(), empowered=new HeroProfile();
        public int battleCount=30, empoweredCount=10, squadSize=3, chargeTicks=180;
        public NarutoOriginalProfile original;
        public List<string> abilities=new List<string>();
        public override IEnumerable<string> ConfigErrors()
        {
            foreach(string e in base.ConfigErrors())yield return e;
            if(pawnKind==null)yield return "Special hero has no pawn kind";
            if(brainClass==null||!typeof(HeroBrain).IsAssignableFrom(brainClass))yield return "Invalid special hero brain";
            if(battleCount<1||squadSize<1||battleCount%squadSize!=0||empoweredCount<1)yield return "Invalid hero batch/squad counts";
            if(original!=null)foreach(var error in original.ConfigErrors())yield return error;
        }
    }
    public sealed class HeroMember : IExposable
    {
        public int slot, squad=-1, nextThink, nextCast, nextPath, lastAttack=-99999;
        public HeroRole role;
        public bool created, released;
        public Pawn_SpecialHero pawn;
        public Thing target;
        public IntVec3 destination=IntVec3.Invalid;
        public string lastArt;
        public int prepareStarted=-1;
        public string preparing;
        public void ExposeData()
        {
            Scribe_Values.Look(ref slot,"slot");Scribe_Values.Look(ref squad,"squad",-1);Scribe_Values.Look(ref role,"role");
            Scribe_Values.Look(ref created,"created");Scribe_Values.Look(ref released,"released");
            Scribe_References.Look(ref pawn,"pawn");Scribe_References.Look(ref target,"target");
            Scribe_Values.Look(ref destination,"destination",IntVec3.Invalid);Scribe_Values.Look(ref nextThink,"nextThink");
            Scribe_Values.Look(ref nextCast,"nextCast");Scribe_Values.Look(ref nextPath,"nextPath");
            Scribe_Values.Look(ref lastAttack,"lastAttack",-99999);Scribe_Values.Look(ref lastArt,"lastArt");
            Scribe_Values.Look(ref prepareStarted,"prepareStarted",-1);Scribe_Values.Look(ref preparing,"preparing");
        }
    }
    public sealed class HeroSquad : IExposable
    {
        public int index, chargeStarted=-1, shots;
        public HeroSquadState state;
        public Thing target;
        public List<IntVec3> cells=new List<IntVec3>();
        public string interruption;
        public void ExposeData()
        {
            Scribe_Values.Look(ref index,"index");Scribe_Values.Look(ref state,"state");Scribe_Values.Look(ref chargeStarted,"chargeStarted",-1);
            Scribe_Values.Look(ref shots,"shots");Scribe_References.Look(ref target,"target");
            Scribe_Collections.Look(ref cells,"cells",LookMode.Value);Scribe_Values.Look(ref interruption,"interruption");
            if(Scribe.mode==LoadSaveMode.PostLoadInit)cells=cells??new List<IntVec3>();
        }
    }
    public sealed class HeroEncounter : IExposable
    {
        // A virtual identity controls the clone waves. Only the final phase creates a permanent original Pawn.
        public string id;
        public SpecialHeroDef hero;
        public HeroStage stage;
        public bool hostile, battleOrdered, cloakOrdered, finishedLetter;
        public int started, completed=-1;
        public bool originalOrdered, originalArrived;
        public int nextOriginalAttempt;
        public Pawn_NarutoOriginal original;
        public List<HeroMember> members=new List<HeroMember>();
        public List<HeroSquad> squads=new List<HeroSquad>();
        public int Remaining(HeroRole role)=>members.Count(m=>m.role==role&&m.created&&!m.released);
        public bool BatchFinished(HeroRole role)=>members.Any(m=>m.role==role)&&members.Where(m=>m.role==role).All(m=>m.created&&m.released);
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"id");Scribe_Defs.Look(ref hero,"hero");Scribe_Values.Look(ref stage,"stage");
            Scribe_Values.Look(ref hostile,"hostile");Scribe_Values.Look(ref battleOrdered,"battleOrdered");Scribe_Values.Look(ref cloakOrdered,"cloakOrdered");
            Scribe_Values.Look(ref started,"started");Scribe_Values.Look(ref completed,"completed",-1);Scribe_Values.Look(ref finishedLetter,"finishedLetter");
            Scribe_Values.Look(ref originalOrdered,"originalOrdered");Scribe_Values.Look(ref originalArrived,"originalArrived");
            Scribe_Values.Look(ref nextOriginalAttempt,"nextOriginalAttempt");
            Scribe_References.Look(ref original,"originalPawn");
            Scribe_Collections.Look(ref members,"members",LookMode.Deep);Scribe_Collections.Look(ref squads,"squads",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){members=members??new List<HeroMember>();squads=squads??new List<HeroSquad>();}
        }
    }
    public abstract class HeroBrain
    {
        protected readonly MapComponent_HeroEncounters manager;
        protected HeroBrain(MapComponent_HeroEncounters owner){manager=owner;}
        public abstract void Tick(HeroEncounter encounter);
        public abstract void Think(HeroEncounter encounter,HeroMember member);
    }
    public sealed class Pawn_SpecialHero : Pawn, ITemporaryNinjaClone
    {
        public string encounterId;
        public int heroSlot=-1, homeMap=-1;
        public HeroRole heroRole;
        public SpecialHeroDef heroDef;
        private bool dissipating;
        private TailedBeastRecord appearance;
        public HeroProfile Profile=>heroRole==HeroRole.Cloak?heroDef?.empowered:heroDef?.ordinary;
        public MapComponent_HeroEncounters Controller=>Find.Maps.FirstOrDefault(m=>m.uniqueID==homeMap)?.GetComponent<MapComponent_HeroEncounters>();
        public TailedBeastRecord CloakAppearance=>heroRole!=HeroRole.Cloak||heroDef?.cloakTails<=0||WoodAdvanced.Suppressed(this)?null:appearance??(appearance=new TailedBeastRecord {
            tails=heroDef.cloakTails,reservoir=new TailedBeastReservoir {bond=new BeastBondState {mode=BeastChakraMode.Chakra}}});
        public override void ExposeData()
        {
            // Load identity before Pawn loads health: HealthScale must already have the correct profile.
            Scribe_Values.Look(ref encounterId,"heroEncounter");Scribe_Values.Look(ref heroSlot,"heroSlot",-1);
            Scribe_Values.Look(ref homeMap,"heroHomeMap",-1);Scribe_Values.Look(ref heroRole,"heroRole");Scribe_Defs.Look(ref heroDef,"heroDefinition");
            base.ExposeData();
        }
        public void Dissipate(bool spatial=false)
        {
            if(Destroyed||dissipating)return;
            dissipating=true;
            if(Spawned)HeroVisuals.Dissolve(this,spatial);
            Destroy(DestroyMode.Vanish);
        }
        public override void Kill(DamageInfo? dinfo=null,Hediff exactCulprit=null)=>Dissipate();
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {
            if(Destroyed)return;
            if(!dissipating&&Spawned)HeroVisuals.Dissolve(this,false);
            dissipating=true;
            Controller?.Released(this);
            HeroBindings.CancelCharge(this);
            // These actors never haul or loot. Their generated gear and remaining shop stock are ephemeral.
            equipment?.DestroyAllEquipment();apparel?.DestroyAll();inventory?.innerContainer.ClearAndDestroyContents();
            carryTracker?.innerContainer.ClearAndDestroyContents();
            base.Destroy(DestroyMode.Vanish);
        }
    }
    public sealed class MapComponent_HeroEncounters : MapComponent
    {
        public List<HeroEncounter> encounters=new List<HeroEncounter>();
        private readonly Dictionary<string,HeroBrain> brains=new Dictionary<string,HeroBrain>();
        private readonly Dictionary<Pawn,HeroMember> index=new Dictionary<Pawn,HeroMember>();
        private int nextSpawn;
        public Map Arena=>map;
        public static int Now=>Find.TickManager.TicksGame;
        public MapComponent_HeroEncounters(Map map):base(map){}
        public HeroEncounter Encounter(Pawn_SpecialHero pawn)=>encounters.FirstOrDefault(e=>e.id==pawn.encounterId);
        public HeroMember Member(Pawn pawn)
        {if(index.TryGetValue(pawn,out var m))return m;m=encounters.SelectMany(e=>e.members).FirstOrDefault(x=>x.pawn==pawn);if(m!=null)index[pawn]=m;return m;}
        private HeroBrain Brain(HeroEncounter e)
        {if(!brains.TryGetValue(e.id,out var brain)){brain=(HeroBrain)Activator.CreateInstance(e.hero.brainClass,this);brains[e.id]=brain;}return brain;}
        public HeroEncounter Begin(SpecialHeroDef hero)
        {
            if(hero==null||encounters.Any(e=>e.stage!=HeroStage.EncounterFinished))return null;
            var encounter=new HeroEncounter {id="Hero_"+map.uniqueID+"_"+Now+"_"+encounters.Count,hero=hero,started=Now};
            encounter.members.Add(new HeroMember {slot=0,role=HeroRole.Scout});encounters.Add(encounter);
            SpawnPending(encounter);return encounter;
        }
        public void Hostility(Pawn_SpecialHero actor)
        {
            var e=Encounter(actor);if(e==null||e.hostile||e.stage==HeroStage.EncounterFinished)return;
            e.hostile=true;e.stage=HeroStage.HostilityDetected;
            Find.LetterStack.ReceiveLetter(e.hero.label+"的回应","那个身影化作烟雾消散。更多一模一样的身影正从地图边缘逼近。",LetterDefOf.ThreatBig);
        }
        public void Released(Pawn_SpecialHero actor)
        {
            var m=Member(actor);if(m==null||m.released)return;
            m.released=true;m.pawn=null;index.Remove(actor);
            var e=Encounter(actor);
            if(e!=null&&m.squad>=0&&m.squad<e.squads.Count)
            {
                var squad=e.squads[m.squad];
                if(squad.state==HeroSquadState.Forming||squad.state==HeroSquadState.Charging)
                {squad.state=HeroSquadState.Interrupted;squad.interruption="Member dissipated";squad.chargeStarted=-1;}
            }
        }
        public void OrderBatch(HeroEncounter e,HeroRole role,int count)
        {
            if(e.members.Any(m=>m.role==role))return;
            int start=e.members.Count;
            for(int i=0;i<count;i++)e.members.Add(new HeroMember {slot=start+i,role=role,squad=role==HeroRole.Battle?i/e.hero.squadSize:-1});
            if(role==HeroRole.Battle)for(int i=0;i<count/e.hero.squadSize;i++)e.squads.Add(new HeroSquad {index=i});
        }
        private void SpawnPending(HeroEncounter e)
        {
            if(Now<nextSpawn)return;
            var pending=e.members.FirstOrDefault(m=>!m.created);if(pending==null)return;
            if(!HeroFactory.TryCreate(this,e,pending)){nextSpawn=Now+120;return;}
            nextSpawn=Now+3;
        }
        public override void MapComponentTick()
        {
            for(int i=0;i<encounters.Count;i++)
            {
                var e=encounters[i];if(e.hero==null||e.stage==HeroStage.EncounterFinished)continue;
                SpawnPending(e);
                if(Now%6==0)Brain(e).Tick(e);
                for(int j=0;j<e.members.Count;j++)
                {
                    var member=e.members[j];var actor=member.pawn;
                    // Unspawned references are suspended, never counted as defeated.
                    if(!member.created||member.released||actor==null||actor.Destroyed||!actor.Spawned||actor.Map!=map)continue;
                    if(actor.Dead||actor.Downed){actor.Dissipate();continue;}
                    if(Now%60==actor.thingIDNumber%60)
                    {
                        var chakra=ChakraUtility.Comp(actor);if(chakra!=null){chakra.chakra=Mathf.Min(chakra.Maximum,chakra.chakra+actor.Profile.recoveryPerSecond);chakra.naturalEnergy=Mathf.Min(chakra.NaturalEnergyMaximum,chakra.naturalEnergy+40);}
                    }
                    if(Now<member.nextThink)continue;
                    member.nextThink=Now+24+(member.slot%7);
                    Brain(e).Think(e,member);
                }
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref encounters,"specialHeroEncounters",LookMode.Deep);Scribe_Values.Look(ref nextSpawn,"heroNextSpawn");
            if(Scribe.mode==LoadSaveMode.PostLoadInit){encounters=encounters??new List<HeroEncounter>();index.Clear();brains.Clear();}
        }
    }
}
