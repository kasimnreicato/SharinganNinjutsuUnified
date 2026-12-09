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
using Verse.AI.Group;

namespace NinjaSpecialHeroes
{
    public static class HeroBindings
    {
        private static readonly Type Advanced=typeof(ChakraUtility).Assembly.GetType("NinjutsuSystem.AdvancedProjectileUtility",true);
        private static readonly Action<Pawn,LocalTargetInfo,string> Fire=AccessTools.MethodDelegate<Action<Pawn,LocalTargetInfo,string>>(AccessTools.Method(Advanced,"Launch"));
        private static readonly MethodInfo Learn=AccessTools.Method(typeof(HediffComp_Chakra),"DebugLearn");
        private static readonly MethodInfo Master=AccessTools.Method(typeof(HediffComp_Chakra),"DebugMaster");
        public static Ability Art(Pawn pawn,string id)=>pawn.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(id));
        public static void Train(Pawn pawn,SpecialHeroDef hero,HeroProfile profile)
        {
            ChakraUtility.Ensure(pawn);
            NinjaDebugCommands.SetParameters(pawn,profile.chakra,profile.chakra,profile.chakra*.5f,profile.strength,profile.agility,profile.endurance,profile.ninjutsu,profile.knowledge);
            var affinity=ChakraAffinityUtility.Get(pawn);affinity.noChakra=false;affinity.Unlock(ChakraNature.Wind,false);affinity.primary=(int)ChakraNature.Wind;
            var chakra=ChakraUtility.Comp(pawn);
            foreach(string id in hero.abilities)
            {
                var def=DefDatabase<AbilityDef>.GetNamed(id);
                Learn.Invoke(chakra,new object[]{id});Master.Invoke(chakra,new object[]{id});pawn.abilities.GainAbility(def);
                NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game).Set(pawn,id,profile.ninjutsu>=20?4:3);
            }
            if(profile.constitution!=null)pawn.health.AddHediff(profile.constitution);
            if(pawn.skills!=null)foreach(var skill in pawn.skills.skills)skill.Level=skill.def==SkillDefOf.Melee||skill.def==SkillDefOf.Shooting?20:14;
            chakra.chakra=chakra.Maximum;chakra.naturalEnergy=chakra.NaturalEnergyMaximum;
        }
        public static bool CanAct(Pawn pawn)=>pawn?.Spawned==true&&!pawn.Dead&&!pawn.Downed&&!pawn.InMentalState&&
            pawn.stances?.stunner?.Stunned!=true&&!FiveElementUtility.Restrained(pawn)&&!WoodBindings.BlocksAttack(pawn)&&!WoodBindings.BlocksChakra(pawn)&&pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness)>=.5f;
        public static bool CanThrow(Pawn pawn,Thing target)
        {
            var art=Art(pawn,"NS_Rasenshuriken");
            return art!=null&&CanAct(pawn)&&target?.Spawned==true&&target.Map==pawn.Map&&!art.OnCooldown&&ChakraUtility.CanPay(pawn,Cost(pawn,art))&&
                pawn.Position.DistanceTo(target.Position)<=Mathf.Max(12,art.verb.EffectiveRange)&&GenSight.LineOfSight(pawn.Position,target.Position,pawn.Map,true);
        }
        public static bool Throw(Pawn pawn,Thing target)
        {
            if(!CanThrow(pawn,target))return false;
            var art=Art(pawn,"NS_Rasenshuriken");
            if(!ElementalPressure.Spend(pawn,art.def.defName,Cost(pawn,art)))return false;
            // The cooperative windup is owned/saved by the hero squad. Reuse the real projectile and its multi-hit wind field.
            Fire(pawn,new LocalTargetInfo(target),"NS_RasenshurikenProjectile");
            art.StartCooldown(Mathf.Max(180,art.def.cooldownTicksRange.RandomInRange));ChakraUtility.Comp(pawn)?.RecordUse(art.def.defName);
            NinjutsuStageAudio.Release(pawn,"NS_Rasenshuriken");return true;
        }
        public static bool SphereReady(Pawn pawn)=>pawn.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("NS_OdamaRasenganBuff"));
        private static float Cost(Pawn pawn,Ability art)=>NatureUtility.Cost(pawn,art.def.defName,art.EffectComps.OfType<CompAbilityEffect_AdvancedNinjutsu>().First().Props.chakraCost);
        public static bool Charging(Pawn pawn)=>NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(pawn.Map)?.Busy(pawn)==true;
        public static bool StartSphere(Pawn pawn)
        {
            var art=Art(pawn,"NS_OdamaRasengan");
            return art!=null&&!art.OnCooldown&&CanAct(pawn)&&!SphereReady(pawn)&&!Charging(pawn)&&NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(pawn.Map).Start(art);
        }
        public static void CancelCharge(Pawn pawn)
        {if(pawn.Map!=null)NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(pawn.Map)?.Cancel(pawn);}
    }
    public static class HeroFactory
    {
        public static Faction FactionFor(bool hostile)
        {
            string id=hostile?"NH_HeroAdversary":"NH_HeroVisitor";
            var def=DefDatabase<FactionDef>.GetNamed(id);
            var faction=Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f=>f.def==def);
            if(faction!=null)return faction;
            // Do not call FactionGenerator: it can generate an off-map leader Pawn.
            faction=new Faction {def=def,loadID=Find.UniqueIDsManager.GetNextFactionID(),Name=hostile?"远方的忍者":"旅行中的忍者",hidden=true};
            faction.ideos=new FactionIdeosTracker(faction);
            if(ModsConfig.IdeologyActive&&Faction.OfPlayer.ideos?.PrimaryIdeo!=null)faction.ideos.SetPrimary(Faction.OfPlayer.ideos.PrimaryIdeo);
            Find.FactionManager.Add(faction);
            foreach(var other in Find.FactionManager.AllFactionsListForReading)
            {
                if(other==faction)continue;
                faction.TryMakeInitialRelationsWith(other);
                if(other==Faction.OfPlayer)faction.SetRelationDirect(other,hostile?FactionRelationKind.Hostile:FactionRelationKind.Neutral,false);
            }
            return faction;
        }
        public static bool TryCreate(MapComponent_HeroEncounters manager,HeroEncounter encounter,HeroMember member)
        {
            var map=manager.Arena;
            if(!CellFinder.TryFindRandomEdgeCellWith(c=>c.Standable(map)&&c.GetFirstPawn(map)==null&&map.reachability.CanReachColony(c),map,CellFinder.EdgeRoadChance_Neutral,out var cell))return false;
            var request=new PawnGenerationRequest(encounter.hero.pawnKind,FactionFor(member.role!=HeroRole.Scout),PawnGenerationContext.NonPlayer,map.Tile,
                forceGenerateNewPawn:true,canGeneratePawnRelations:false,fixedBiologicalAge:encounter.hero.age,fixedChronologicalAge:encounter.hero.age,fixedGender:Gender.Male,
                forcedXenotype:ModsConfig.BiotechActive?XenotypeDefOf.Baseliner:null);
            var pawn=PawnGenerator.GeneratePawn(request) as Pawn_SpecialHero;
            if(pawn==null)throw new InvalidOperationException("Hero pawn kind must use Pawn_SpecialHero");
            pawn.encounterId=encounter.id;pawn.heroSlot=member.slot;pawn.homeMap=map.uniqueID;pawn.heroRole=member.role;pawn.heroDef=encounter.hero;
            pawn.Name=new NameSingle(encounter.hero.label);pawn.story.bodyType=BodyTypeDefOf.Male;
            pawn.story.hairDef=encounter.hero.hair??DefDatabase<HairDef>.GetNamedSilentFail("Messy")??DefDatabase<HairDef>.AllDefsListForReading.First();
            pawn.story.HairColor=encounter.hero.hairColor;
            if(pawn.style!=null)pawn.style.beardDef=DefDatabase<BeardDef>.GetNamed("NoBeard");
            pawn.equipment.DestroyAllEquipment();pawn.apparel.DestroyAll();pawn.inventory.innerContainer.ClearAndDestroyContents();
            foreach(var outfit in encounter.hero.outfit)Wear(pawn,outfit.apparel.defName,outfit.color);
            if(ModsConfig.BiotechActive&&pawn.genes!=null&&!string.IsNullOrEmpty(encounter.hero.heritage))
            {var gene=DefDatabase<GeneDef>.GetNamedSilentFail(encounter.hero.heritage);if(gene!=null)pawn.genes.AddGene(gene,false);}
            HeroBindings.Train(pawn,encounter.hero,pawn.Profile);
            member.pawn=pawn;member.created=true;member.nextThink=MapComponent_HeroEncounters.Now+member.slot%12;
            GenSpawn.Spawn(pawn,cell,map);HeroVisuals.Arrive(pawn);
            if(member.role==HeroRole.Scout)
            {
                pawn.trader=new Pawn_TraderTracker(pawn) {traderKind=encounter.hero.traderKind};
                pawn.mindState.wantsToTradeWithColony=true;
                foreach(var item in encounter.hero.merchantStock)pawn.inventory.innerContainer.TryAdd(ThingMaker.MakeThing(item));
                var silver=ThingMaker.MakeThing(ThingDefOf.Silver);silver.stackCount=5000;pawn.inventory.innerContainer.TryAdd(silver);
                LordMaker.MakeNewLord(pawn.Faction,new LordJob_HeroVisit(cell),map,new[]{pawn});
            }
            return true;
        }
        private static void Wear(Pawn pawn,string def,Color color)
        {
            var apparel=(Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(def),ThingDefOf.Cloth);
            apparel.SetColor(color,false);pawn.apparel.Wear(apparel,false,false);
        }
    }
    public sealed class LordJob_HeroVisit : LordJob
    {
        private IntVec3 point;
        public LordJob_HeroVisit(){}
        public LordJob_HeroVisit(IntVec3 point){this.point=point;}
        public override StateGraph CreateGraph(){var graph=new StateGraph();graph.AddToil(new LordToil_DefendPoint(point));return graph;}
        public override void ExposeData(){Scribe_Values.Look(ref point,"point");}
    }
    public sealed class IncidentWorker_HeroVisit : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms)=>parms.target is Map m&&m.IsPlayerHome&&
            !m.GetComponent<MapComponent_HeroEncounters>().encounters.Any(e=>e.stage!=HeroStage.EncounterFinished);
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            var map=parms.target as Map;if(map==null||!CanFireNowSub(parms))return false;
            var encounter=map.GetComponent<MapComponent_HeroEncounters>().Begin(DefDatabase<SpecialHeroDef>.GetNamed("NH_NarutoPostwar"));
            if(encounter==null)return false;
            Find.LetterStack.ReceiveLetter("漩涡鸣人到访","一位自称漩涡鸣人的忍者来到了附近。他没有表现出敌意，似乎愿意与你交换忍术卷轴。",LetterDefOf.NeutralEvent);
            return true;
        }
    }
}
