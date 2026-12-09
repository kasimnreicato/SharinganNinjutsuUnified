using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using LudeonTK;
using NinjutsuSystem;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace NinjaSpecialHeroes
{
    public sealed class NarutoOriginalProfile
    {
        public PawnKindDef pawnKind, sealedBeast;
        // Canonical Naruto ratings are doubled to the mod's 20-level scale.
        // These are mod levels; each level is stored as 25 training points.
        public float ninjutsu=20, taijutsu=20, genjutsu=8, knowledge=14, strength=20, speed=20, spirit=20, seals=8;
        public float personalChakraBonus=10000, personalRecoveryFactor=10;
        public List<string> abilities=new List<string>();
        public IEnumerable<string> ConfigErrors()
        {
            if(pawnKind==null||pawnKind.race.thingClass!=typeof(Pawn_NarutoOriginal))yield return "Original hero requires a permanent original pawn kind";
            if(sealedBeast==null||TailedBeasts.Number(sealedBeast.race)!=0)yield return "Personal beast must not use a unique world-beast identity";
            if(new[]{ninjutsu,taijutsu,genjutsu,knowledge,strength,speed,spirit,seals}.Any(v=>float.IsNaN(v)||float.IsInfinity(v)||v<0||v>NinjaAttributes.MaxLevel))
                yield return "Original hero attribute levels must be finite and in the supported range";
            if(float.IsNaN(personalChakraBonus)||float.IsInfinity(personalChakraBonus)||personalChakraBonus<0||
                float.IsNaN(personalRecoveryFactor)||float.IsInfinity(personalRecoveryFactor)||personalRecoveryFactor<1)
                yield return "Original chakra bonus and recovery factor must be finite and nonnegative";
        }
    }

    // A permanent human, deliberately unrelated to Pawn_SpecialHero and its clone disposal hooks.
    public sealed class Pawn_NarutoOriginal : Pawn
    {
        public SpecialHeroDef heroDef;
        public string encounterId;
        public bool initialized, defeated;
        public int attributeRevision;
        public Pawn sealedKurama;
        public TailedBeastReservoir kuramaPool=new TailedBeastReservoir();
        public NarutoOriginalTactics tactics=new NarutoOriginalTactics();
        private TailedBeastRecord record;
        internal bool protectingHealth;
        internal bool captureRecoveryChecked;
        private bool debugRemoval;
        public TailedBeastRecord SealedRecord
        {
            get
            {
                if(sealedKurama==null)return null;
                if(record==null)record=new TailedBeastRecord();
                record.tails=9;record.pawnId=sealedKurama.thingIDNumber;record.beast=sealedKurama;
                record.host=this;record.reservoir=kuramaPool;
                return record;
            }
        }
        public override void ExposeData()
        {
            Scribe_Defs.Look(ref heroDef,"narutoOriginalDefinition");
            Scribe_Values.Look(ref encounterId,"narutoOriginalEncounter");
            Scribe_Values.Look(ref initialized,"narutoOriginalInitialized");
            Scribe_Values.Look(ref defeated,"narutoOriginalDefeated");
            Scribe_Values.Look(ref captureRecoveryChecked, "narutoOriginalCaptureRecoveryChecked");
            Scribe_Values.Look(ref attributeRevision,"narutoOriginalAttributeRevision",0);
            // The private Kurama is deep-owned here, not registered or also saved as a world pawn.
            Scribe_Deep.Look(ref sealedKurama,"narutoPersonalKurama");
            Scribe_Deep.Look(ref kuramaPool,"narutoPersonalKuramaReservoir");
            Scribe_Deep.Look(ref tactics,"narutoOriginalTactics");
            kuramaPool=kuramaPool??new TailedBeastReservoir();tactics=tactics??new NarutoOriginalTactics();
            base.ExposeData();
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {NarutoOriginalFactory.MigrateAttributes(this);NarutoPersonalChakra.EnsureMarker(this);}
        }
        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            if(!respawningAfterLoad&&!initialized)
                NarutoOriginalFactory.Initialize(this,heroDef??DefDatabase<SpecialHeroDef>.GetNamed("NH_NarutoPostwar"));
            base.SpawnSetup(map,respawningAfterLoad);
            NarutoOriginalFactory.MigrateAttributes(this);
            NarutoPersonalChakra.EnsureMarker(this);
            // Also migrate originals generated before recruitment was guaranteed.
            if(guest!=null)guest.Recruitable=true;
        }
        public override void Kill(DamageInfo? dinfo=null,Hediff exactCulprit=null)
            =>NarutoOriginalSurvival.KnockOut(this);
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {
            // Direct lethal removal must follow the same defeat path as Kill.
            // Deliberate developer cleanup has a separate, explicit entry point.
            if(!debugRemoval&&initialized&&Current.ProgramState==ProgramState.Playing)
            {NarutoOriginalSurvival.KnockOut(this);return;}
            base.Destroy(mode);
        }
        public void RemoveForDebug()
        {
            debugRemoval=true;
            try{MarkDefeated();base.Destroy(DestroyMode.Vanish);}
            finally{debugRemoval=false;}
        }
        public void MarkDefeated()
        {
            defeated=true;
            HeroBindings.CancelCharge(this);
            NinjutsuCastState.ForceInterrupt(this);
            foreach(var h in health.hediffSet.hediffs.Where(h=>h.def.defName=="SC_SageCharging"||h.def.defName=="NS_SageModeActive"||
                h.def.defName=="NS_OdamaRasenganBuff"||h.def.defName=="NS_RasenganBuff").ToArray())health.RemoveHediff(h);
            var active = JinchurikiHost.Record(this);
            if (active != null) BeastBondGameplay.Stop(this, active);
            tactics.Cancel(this);
        }
    }

    public static class NarutoOriginalFactory
    {
        private static readonly AccessTools.FieldRef<HediffComp_Chakra,float> Genjutsu=
            AccessTools.FieldRefAccess<HediffComp_Chakra,float>("genjutsuTraining");
        private static readonly AccessTools.FieldRef<HediffComp_Chakra,double> GenjutsuResidue=
            AccessTools.FieldRefAccess<HediffComp_Chakra,double>("genjutsuResidue");
        private static readonly AccessTools.FieldRef<HediffComp_Chakra,float> Knowledge=
            AccessTools.FieldRefAccess<HediffComp_Chakra,float>("knowledgeTraining");
        private static readonly Action<HediffComp_Chakra,float> Capacity=AccessTools.MethodDelegate<Action<HediffComp_Chakra,float>>(
            AccessTools.Method(typeof(HediffComp_Chakra),"DebugCapacity"));
        private static readonly Action<HediffComp_Chakra,string> Learn=AccessTools.MethodDelegate<Action<HediffComp_Chakra,string>>(
            AccessTools.Method(typeof(HediffComp_Chakra),"DebugLearn"));
        private static readonly Action<HediffComp_Chakra,string> Master=AccessTools.MethodDelegate<Action<HediffComp_Chakra,string>>(
            AccessTools.Method(typeof(HediffComp_Chakra),"DebugMaster"));

        public static Pawn_NarutoOriginal Create(SpecialHeroDef hero,Faction faction)
        {
            if(hero?.original?.pawnKind==null)throw new InvalidOperationException("Naruto original profile is missing");
            var request=new PawnGenerationRequest(hero.original.pawnKind,faction,PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn:true,canGeneratePawnRelations:false,fixedBiologicalAge:hero.age,
                fixedChronologicalAge:hero.age,fixedGender:Gender.Male,
                forcedXenotype:ModsConfig.BiotechActive?XenotypeDefOf.Baseliner:null);
            var pawn=PawnGenerator.GeneratePawn(request) as Pawn_NarutoOriginal;
            if(pawn==null)throw new InvalidOperationException("Original kind must use Pawn_NarutoOriginal");
            Initialize(pawn,hero);return pawn;
        }
        public static void Initialize(Pawn_NarutoOriginal pawn,SpecialHeroDef hero)
        {
            if(pawn.initialized)return;
            pawn.heroDef=hero;var p=hero.original;
            if(p?.sealedBeast==null)throw new InvalidOperationException("Personal Kurama kind is missing");
            pawn.Name=new NameSingle(hero.label);pawn.story.bodyType=BodyTypeDefOf.Male;
            pawn.story.hairDef=hero.hair??DefDatabase<HairDef>.GetNamed("Messy");pawn.story.HairColor=hero.hairColor;
            if(pawn.style!=null)pawn.style.beardDef=DefDatabase<BeardDef>.GetNamed("NoBeard");
            pawn.equipment.DestroyAllEquipment();pawn.apparel.DestroyAll();pawn.inventory.innerContainer.ClearAndDestroyContents();
            foreach(var outfit in hero.outfit)
            {
                var apparel=(Apparel)ThingMaker.MakeThing(outfit.apparel,ThingDefOf.Cloth);
                apparel.SetColor(outfit.color,false);pawn.apparel.Wear(apparel,false,false);
            }
            if(ModsConfig.BiotechActive&&pawn.genes!=null)
                pawn.genes.AddGene(DefDatabase<GeneDef>.GetNamed(NinjaBloodlineRules.Uzumaki),false);
            else pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NH_NarutoUzumaki"));
            ChakraUtility.Ensure(pawn);
            const float scale=NinjaAttributes.PointsPerLevel;
            NinjaDebugCommands.SetParameters(pawn,p.spirit*scale,0,0,p.strength*scale,p.speed*scale,
                p.taijutsu*scale,p.ninjutsu,p.knowledge);
            var chakra=ChakraUtility.Comp(pawn);
            Genjutsu(chakra)=p.genjutsu*scale;GenjutsuResidue(chakra)=0;
            chakra.sealControl=p.seals*scale;
            var affinity=ChakraAffinityUtility.Get(pawn);affinity.noChakra=false;
            affinity.primary=(int)ChakraNature.Wind;
            for(int nature=0;nature<5;nature++)
            {affinity.Unlock((ChakraNature)nature,false);affinity.practice[nature]=500f;}
            foreach(var id in p.abilities)
            {
                Learn(chakra,id);Master(chakra,id);pawn.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));
                NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game).Set(pawn,id,4);
            }
            if(pawn.skills!=null)
                foreach(var skill in pawn.skills.skills)skill.Level=skill.def==SkillDefOf.Melee||skill.def==SkillDefOf.Shooting?20:14;
            var body=TaijutsuUtility.Get(pawn);body.stamina=body.Maximum;
            chakra.chakra=chakra.Maximum;chakra.naturalEnergy=chakra.NaturalEnergyMaximum;
            // This race has no TailedBeastDefExtension and cannot claim a world-registry slot.
            pawn.sealedKurama=PawnGenerator.GeneratePawn(new PawnGenerationRequest(p.sealedBeast,null,
                PawnGenerationContext.NonPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,
                fixedBiologicalAge:100,fixedChronologicalAge:100));
            if(pawn.sealedKurama==null||TailedBeasts.IsUnique(pawn.sealedKurama))
                throw new InvalidOperationException("Personal Kurama must be independent from unique world beasts");
            pawn.sealedKurama.Name=new NameSingle("九喇嘛");
            var bond=pawn.kuramaPool.bond;bond.Bind(pawn);
            bond.sealedTicks=BeastBondState.BondDays*BeastBondState.Day;bond.trust=100;bond.conversations=30;
            bond.announcedStage=2;bond.autoTalk214=false;
            pawn.kuramaPool.Initialize(9);
            TailedBeastGameplay.AddHostStatus(pawn);
            pawn.captureRecoveryChecked = true;
            pawn.initialized=true;
            pawn.attributeRevision=1;
            NarutoPersonalChakra.EnsureMarker(pawn);
        }
        public static void MigrateAttributes(Pawn_NarutoOriginal pawn)
        {
            if(pawn==null||!pawn.initialized||pawn.attributeRevision>=1||pawn.health?.hediffSet==null)return;
            var chakra=ChakraUtility.Comp(pawn);var body=TaijutsuUtility.Get(pawn);
            if(chakra==null||body==null)return;
            // Add the missing baseline once. Keep earned progress, depleted resources,
            // injuries, recruitment state and the existing private Kurama identity.
            const float scale=NinjaAttributes.PointsPerLevel;
            chakra.natureMastery+=10*scale;body.endurance+=10*scale;
            Genjutsu(chakra)+=4*scale;Knowledge(chakra)+=7*scale;
            body.strength+=10*scale;body.agility+=10*scale;
            Capacity(chakra,chakra.TrainedCapacity+10*scale);chakra.sealControl+=4*scale;
            pawn.attributeRevision=1;
        }
        public static bool TryEnter(MapComponent_HeroEncounters manager,HeroEncounter encounter)
        {
            if(encounter.originalArrived)return true;
            int now=Find.TickManager.TicksGame;
            if(now<encounter.nextOriginalAttempt)return false;
            encounter.nextOriginalAttempt=now+120;
            var map=manager.Arena;
            if(!CellFinder.TryFindRandomEdgeCellWith(c=>c.Standable(map)&&c.GetFirstPawn(map)==null&&
                map.reachability.CanReachColony(c),map,CellFinder.EdgeRoadChance_Neutral,out var cell))return false;
            if(!encounter.originalOrdered)
            {
                var pawn=Create(encounter.hero,HeroFactory.FactionFor(true));
                pawn.encounterId=encounter.id;
                encounter.original=pawn;encounter.originalOrdered=true;
                // Keep a reference owned by the world if spawning must be retried after an exception.
                Find.WorldPawns.PassToWorld(pawn,PawnDiscardDecideMode.KeepForever);
            }
            if(encounter.original==null||encounter.original.Destroyed)return false;
            GenSpawn.Spawn(encounter.original,cell,map,Rot4.South,WipeMode.VanishOrMoveAside);
            encounter.originalArrived=encounter.original.Spawned;
            if(!encounter.originalArrived)return false;
            FleckMaker.ThrowDustPuff(encounter.original.DrawPos,map,1.3f);
            Find.LetterStack.ReceiveLetter("鸣人真身抵达", "十个尾兽战衣影分身已经全部解除。这一次，漩涡鸣人的真身来到了战场。他可以被击倒，但不会被杀死。",LetterDefOf.ThreatBig);
            return true;
        }
        [DebugAction("Ninjutsu","特殊英雄：真身鸣人（单独测试）",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void DebugSpawn()
        {
            var map=Find.CurrentMap;if(map==null)return;
            var pawn=Create(DefDatabase<SpecialHeroDef>.GetNamed("NH_NarutoPostwar"),Faction.OfPlayer);
            GenSpawn.Spawn(pawn,CellFinder.RandomClosewalkCellNear(map.Center,map,5),map);
            Find.Selector.ClearSelection();Find.Selector.Select(pawn);
        }
        [DebugAction("Ninjutsu","特殊英雄：移除选中真身（调试）",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void DebugRemove()
        {if(Find.Selector.SingleSelectedThing is Pawn_NarutoOriginal original)original.RemoveForDebug();}
    }
}
