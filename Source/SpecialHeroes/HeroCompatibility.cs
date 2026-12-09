using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using NinjutsuSystem;
using RimWorld;
using SharinganCybernetics;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjaSpecialHeroes
{
    [StaticConstructorOnStartup]
    public static class HeroBootstrap
    {
        static HeroBootstrap()=>PatchStartup193.Apply(new Harmony("KasiNotFound.SpecialHeroes"),typeof(HeroBootstrap).Assembly);
    }
    public static class HeroRules
    {
        private static readonly Type EyeUtility=typeof(CompAbilityEffect_Tsukuyomi).Assembly.GetType("SharinganCybernetics.MangekyoTechniqueUtility",true);
        private static readonly Func<Pawn,bool,HediffComp_MangekyoTechnique> SelectEye=AccessTools.MethodDelegate<Func<Pawn,bool,HediffComp_MangekyoTechnique>>(AccessTools.Method(EyeUtility,"SelectEye"));
        private static readonly MethodInfo SelectRinnegan=AccessTools.Method(EyeUtility,"SelectRinneganEye");
        private static readonly MethodInfo ReadyKoto=AccessTools.Method(typeof(CompAbilityEffect_Kotoamatsukami),"ReadyEye");
        private static readonly int KotoTicks=(int)AccessTools.Field(typeof(CompAbilityEffect_Kotoamatsukami),"RecoveryTicks").GetRawConstantValue();
        private static readonly Func<Pawn,bool> CommitTransport=AccessTools.MethodDelegate<Func<Pawn,bool>>(
            AccessTools.Method(typeof(CompAbilityEffect_KamuiTransport).Assembly.GetType("SharinganCybernetics.KamuiTransportPayment",true),"Commit"));
        public static bool CommitSpecialHit(CompAbilityEffect effect,HeroArtRole role)
        {
            Pawn caster=effect.parent.pawn;
            if(role==HeroArtRole.Kotoamatsukami&&effect is CompAbilityEffect_Kotoamatsukami)
            {
                var eye=ReadyKoto.Invoke(effect,null) as HediffComp;if(eye==null)return false;
                if(eye is HediffComp_MangekyoTechnique mangekyo){mangekyo.StartCooldown(KotoTicks);mangekyo.AddStrain(3);}
                else AccessTools.Method(eye.GetType(),"SetKotoCooldown").Invoke(eye,new object[]{KotoTicks});
            }
            else if(role==HeroArtRole.Tsukuyomi||role==HeroArtRole.Kamui)
            {
                var eye=effect is CompAbilityEffect_KamuiTransport
                    ?caster.health.hediffSet.hediffs.Select(h=>h.TryGetComp<HediffComp_MangekyoTechnique>()).FirstOrDefault(c=>c!=null&&c.HasTechnique(MangekyoTechnique.Kamui))
                    :SelectEye(caster,false);
                var technique=role==HeroArtRole.Tsukuyomi?MangekyoTechnique.Tsukuyomi:MangekyoTechnique.Kamui;
                if(eye==null&&SelectRinnegan.Invoke(null,new object[]{caster,technique})==null)return false;
                if(effect is CompAbilityEffect_KamuiTransport)
                {if(!CommitTransport(caster))return false;eye?.AddStrain(1);}
                else eye?.AddStrain(2);
            }
            return true;
        }
        public static HeroArtRole Role(AbilityDef def)
        {
            if(def==null)return HeroArtRole.None;
            var extension=def.GetModExtension<HeroArtExtension>();if(extension!=null)return extension.role;
            foreach(var props in def.comps??new List<AbilityCompProperties>())
            {
                Type type=props.compClass;
                if(typeof(CompAbilityEffect_Tsukuyomi).IsAssignableFrom(type))return HeroArtRole.Tsukuyomi;
                if(typeof(CompAbilityEffect_KamuiWarp).IsAssignableFrom(type)||typeof(CompAbilityEffect_KamuiTransport).IsAssignableFrom(type))return HeroArtRole.Kamui;
                if(typeof(CompAbilityEffect_Kotoamatsukami).IsAssignableFrom(type))return HeroArtRole.Kotoamatsukami;
                if(typeof(CompAbilityEffect_GrowingGenjutsu).IsAssignableFrom(type)||typeof(CompAbilityEffect_SharinganHypnosis).IsAssignableFrom(type))return HeroArtRole.Genjutsu;
            }
            return BasicGenjutsu.IsTechnique(def.defName)&&def.defName!=BasicGenjutsu.Release||NinjutsuGrowth.Mental(def.defName)?HeroArtRole.Genjutsu:HeroArtRole.None;
        }
        public static bool HostilePlayer(Thing actor)=>actor?.Faction==Faction.OfPlayer;
        public static bool ScoutAttack(Pawn_SpecialHero victim,Thing attacker)
        {
            if(victim==null||victim.Destroyed||victim.heroRole!=HeroRole.Scout||!HostilePlayer(attacker))return false;
            victim.Controller?.Hostility(victim);victim.Dissipate();return true;
        }
        public static bool Technique(Pawn caster,Pawn_SpecialHero victim,HeroArtRole role)
        {
            if(victim==null||victim.Destroyed||role==HeroArtRole.None)return false;
            if(victim.heroRole==HeroRole.Scout)
            {
                if(role!=HeroArtRole.Genjutsu||HostilePlayer(caster)){victim.Controller?.Hostility(victim);victim.Dissipate(role==HeroArtRole.Kamui);return true;}
            }
            if(role==HeroArtRole.Tsukuyomi||role==HeroArtRole.Kamui||role==HeroArtRole.Kotoamatsukami)victim.Dissipate(role==HeroArtRole.Kamui);
            else {victim.mindState?.mentalStateHandler?.Reset();HeroVisuals.Counter(victim);}
            return true;
        }
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class HeroDamage
    {
        [HarmonyPriority(Priority.First+200)]
        private static bool Prefix(Thing __instance,ref DamageInfo dinfo,ref DamageWorker.DamageResult __result)
        {
            if(!(__instance is Pawn_SpecialHero hero)||hero.Profile==null||dinfo.Amount<=0||!dinfo.Def.harmsHealth)return true;
            var other=dinfo.Instigator as Pawn_SpecialHero??(dinfo.Instigator as Projectile)?.Launcher as Pawn_SpecialHero;
            if(other!=null&&other.encounterId==hero.encounterId){dinfo.SetAmount(0);__result=new DamageWorker.DamageResult {deflected=true};return false;}
            if(HeroRules.ScoutAttack(hero,dinfo.Instigator)){__result=new DamageWorker.DamageResult {deflected=true};return false;}
            bool remote=dinfo.Def.isRanged||(dinfo.Instigator?.Spawned==true&&hero.Spawned&&dinfo.Instigator.Map==hero.Map&&dinfo.Instigator.Position.DistanceToSquared(hero.Position)>5);
            if(remote&&Rand.Chance(hero.Profile.projectileDodge)) {HeroVisuals.Counter(hero);__result=new DamageWorker.DamageResult {deflected=true};return false;}
            dinfo.SetAmount(dinfo.Amount*hero.Profile.damageTaken);return true;
        }
    }
    [HarmonyPatch(typeof(ShadowCloneNinjutsuSafety),nameof(ShadowCloneNinjutsuSafety.Protects))]
    internal static class HeroCohortSafety
    {
        private static void Postfix(Pawn caster,Thing target,ref bool __result)
        {if(caster is Pawn_SpecialHero actor&&target is Pawn_SpecialHero other&&actor.encounterId==other.encounterId)__result=true;}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.HealthScale),MethodType.Getter)]
    internal static class HeroHealthScale
    {private static void Postfix(Pawn __instance,ref float __result){if(__instance is Pawn_SpecialHero hero&&hero.Profile!=null)__result*=hero.Profile.healthScale;}}
    [HarmonyPatch(typeof(Pawn_HealthTracker),"MakeDowned")]
    internal static class HeroDowned
    {private static bool Prefix(Pawn ___pawn){if(!(___pawn is Pawn_SpecialHero hero))return true;hero.Dissipate();return false;}}
    [HarmonyPatch(typeof(CloneCreationRules),nameof(CloneCreationRules.IsTemporaryClone))]
    internal static class HeroTemporaryClone
    {private static void Postfix(Pawn pawn,ref bool __result){if(pawn is Pawn_SpecialHero)__result=true;}}
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.SetFaction))]
    internal static class HeroCannotRecruit
    {
        private static bool Prefix(Pawn __instance,Faction newFaction)
        {if(!(__instance is Pawn_SpecialHero hero)||hero.heroDef==null||newFaction!=Faction.OfPlayer)return true;hero.Controller?.Hostility(hero);hero.Dissipate();return false;}
    }
    [HarmonyPatch(typeof(Pawn_GuestTracker),nameof(Pawn_GuestTracker.SetGuestStatus))]
    internal static class HeroCannotCapture
    {
        private static bool Prefix(Pawn ___pawn,object[] __args)
        {if(!(___pawn is Pawn_SpecialHero hero)||hero.heroDef==null||!__args.OfType<Faction>().Any())return true;if(__args.OfType<Faction>().Any(f=>f==Faction.OfPlayer))hero.Controller?.Hostility(hero);hero.Dissipate();return false;}
    }
    [HarmonyPatch]
    internal static class HeroCannotResurrect
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(ResurrectionUtility).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static)
            .Where(m=>(m.Name=="TryResurrect"||m.Name=="Resurrect")&&m.GetParameters().Any(p=>p.ParameterType==typeof(Pawn)));
        private static bool Prefix(object[] __args)=>!__args.OfType<Pawn_SpecialHero>().Any();
    }
    [HarmonyPatch(typeof(Pawn_MeleeVerbs),nameof(Pawn_MeleeVerbs.TryMeleeAttack))]
    internal static class HeroScoutMeleeIntent
    {
        private static bool Prefix(Pawn_MeleeVerbs __instance,Thing target,ref bool __result)
        {if(!(target is Pawn_SpecialHero hero)||!HeroRules.ScoutAttack(hero,__instance.Pawn))return true;__result=false;return false;}
    }
    [HarmonyPatch]
    internal static class HeroScoutProjectileIntent
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(Projectile).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(m=>m.Name=="Launch"&&m.GetParameters().Any(p=>p.Name=="intendedTarget"));
        private static void Postfix(MethodBase __originalMethod,object[] __args)
        {
            var parameters=__originalMethod.GetParameters();Thing launcher=null;LocalTargetInfo target=LocalTargetInfo.Invalid;
            for(int i=0;i<parameters.Length;i++) {if(parameters[i].Name=="launcher")launcher=__args[i] as Thing;if(parameters[i].Name=="intendedTarget")target=(LocalTargetInfo)__args[i];}
            if(target.Pawn is Pawn_SpecialHero hero)HeroRules.ScoutAttack(hero,launcher);
        }
    }
    [HarmonyPatch]
    internal static class HeroScoutHostileAbility
    {
        private static IEnumerable<MethodBase> TargetMethods()=>new[]{
            AccessTools.Method(typeof(Ability),nameof(Ability.Activate),new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)}),
            AccessTools.Method(typeof(Psycast),nameof(Psycast.Activate),new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)})}.Distinct();
        private static void Postfix(Ability __instance,LocalTargetInfo target,bool __result)
        {if(__result&&__instance.def.hostile&&target.Pawn is Pawn_SpecialHero hero)HeroRules.ScoutAttack(hero,__instance.pawn);}
    }
    [HarmonyPatch]
    internal static class HeroTechniqueInterception
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            var types=new HashSet<Type> {typeof(CompAbilityEffect_GrowingGenjutsu),typeof(CompAbilityEffect_SharinganHypnosis),typeof(CompAbilityEffect_Tsukuyomi),typeof(CompAbilityEffect_KamuiWarp),typeof(CompAbilityEffect_KamuiTransport),typeof(CompAbilityEffect_Kotoamatsukami)};
            foreach(var def in DefDatabase<AbilityDef>.AllDefsListForReading)
                if(def.GetModExtension<HeroArtExtension>()?.effectClass is Type extra)types.Add(extra);
            foreach(var type in types)
            {
                if(!typeof(CompAbilityEffect).IsAssignableFrom(type)||type.IsAbstract)continue;
                var method=AccessTools.DeclaredMethod(type,"Apply",new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)});
                if(method!=null)yield return method;
            }
        }
        [HarmonyPriority(Priority.First+150)]
        private static bool Prefix(CompAbilityEffect __instance,LocalTargetInfo target)
        {
            if(!(target.Pawn is Pawn_SpecialHero hero))return true;
            if(hero.Destroyed)return false;
            var role=HeroRules.Role(__instance.parent.def);
            if(role!=HeroArtRole.None&&!HeroRules.CommitSpecialHit(__instance,role))return false;
            return !HeroRules.Technique(__instance.parent.pawn,hero,role);
        }
    }
    [HarmonyPatch(typeof(BasicGenjutsu),nameof(BasicGenjutsu.Cast))]
    internal static class HeroBasicGenjutsu
    {private static bool Prefix(Pawn caster,string id,Pawn target)=>!BasicGenjutsu.IsTechnique(id)||id==BasicGenjutsu.Release||!(target is Pawn_SpecialHero hero)||!HeroRules.Technique(caster,hero,HeroArtRole.Genjutsu);}
    [HarmonyPatch(typeof(BasicGenjutsu),nameof(BasicGenjutsu.CanTarget))]
    internal static class HeroScoutGenjutsuTarget
    {
        private static void Postfix(Pawn caster,string id,Pawn target,ref bool __result)
        {
            if(!__result&&id!=BasicGenjutsu.Release&&target is Pawn_SpecialHero hero&&hero.heroRole==HeroRole.Scout&&caster?.Faction==Faction.OfPlayer&&
                caster.Spawned&&hero.Spawned&&caster.Map==hero.Map&&!hero.Dead&&GenSight.LineOfSight(caster.Position,hero.Position,caster.Map,true))__result=true;
        }
    }
    [HarmonyPatch(typeof(GameComponent_KamuiDimension),"TransferTarget")]
    internal static class HeroKamuiStorageGuard
    {
        private static bool Prefix(Pawn caster,Thing target,ref bool __result)
        {
            if(!(target is Pawn_SpecialHero hero))return true;
            HeroRules.Technique(caster,hero,HeroArtRole.Kamui);__result=true;return false;
        }
    }
    [HarmonyPatch]
    internal static class HeroMentalResistance
    {
        private static MethodBase TargetMethod()=>AccessTools.Method(typeof(MentalStateHandler),"TryStartMentalState");
        private static bool Prefix(Pawn ___pawn)=>!(___pawn is Pawn_SpecialHero);
    }
    [HarmonyPatch(typeof(EnemyBattleAI161),nameof(EnemyBattleAI161.Ready))]
    internal static class HeroOwnsAI
    {private static bool Prefix(Pawn p,ref bool __result){if(!(p is Pawn_SpecialHero)&&!(p is Pawn_NarutoOriginal))return true;__result=false;return false;}}
    [HarmonyPatch]
    internal static class HeroCloakVisualBridge
    {
        private static MethodBase TargetMethod()=>AccessTools.Method(typeof(ChakraUtility).Assembly.GetType("NinjutsuSystem.BeastCloakAppearance",true),"Record");
        private static void Postfix(Pawn pawn,ref TailedBeastRecord __result){if(pawn is Pawn_SpecialHero hero&&hero.heroRole==HeroRole.Cloak)__result=hero.CloakAppearance;}
    }
    [HarmonyPatch]
    internal static class HeroCERasenganBridge
    {
        private static readonly Type CE=AccessTools.TypeByName("CombatExtended.Verb_MeleeAttackCE");
        private static readonly Action<Verb_MeleeAttack,bool> Impact=AccessTools.MethodDelegate<Action<Verb_MeleeAttack,bool>>(
            AccessTools.Method(typeof(ChakraUtility).Assembly.GetType("NinjutsuSystem.RasenganSingleAttackPatch",true),"Postfix"));
        private static bool Prepare()=>CE!=null;
        private static MethodBase TargetMethod()=>AccessTools.DeclaredMethod(CE,"TryCastShot");
        private static void Postfix(Verb_MeleeAttack __instance,bool __result){if(__instance.CasterPawn is Pawn_SpecialHero||__instance.CasterPawn is Pawn_NarutoOriginal)Impact(__instance,__result);}
    }
    [HarmonyPatch]
    internal static class HeroCECombatContext
    {
        [ThreadStatic] internal static Pawn Current;
        private static readonly Type CE=AccessTools.TypeByName("CombatExtended.Verb_MeleeAttackCE");
        private static bool Prepare()=>CE!=null;
        private static MethodBase TargetMethod()=>AccessTools.DeclaredMethod(CE,"TryCastShot");
        [HarmonyPriority(Priority.First+200)]
        private static void Prefix(Verb __instance,out Pawn __state){__state=Current;Current=__instance.CasterPawn is Pawn_SpecialHero||__instance.CasterPawn is Pawn_NarutoOriginal?__instance.CasterPawn:null;}
        private static void Finalizer(Pawn __state){Current=__state;}
    }
    [HarmonyPatch]
    internal static class HeroCEBuildingCritical
    {
        private static readonly Type Existing=typeof(CompAbilityEffect_Tsukuyomi).Assembly.GetType("SharinganCybernetics.SusanooCECriticalTargetPatch");
        private static bool Prepare()=>AccessTools.TypeByName("CombatExtended.Verb_MeleeAttackCE")!=null&&Existing!=null;
        // Extend the installed compatibility helpers. Do not replace their CE transpilers,
        // otherwise the existing Susanoo critical-hit correction would be lost.
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(Existing,"IsColonyMech");yield return AccessTools.Method(Existing,"IsFlesh");
        }
        private static bool Prefix(object[] __args,ref bool __result)
        {if(HeroCECombatContext.Current==null||__args[0]!=null)return true;__result=false;return false;}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    internal static class HeroScoutTradeCommand
    {
        [HarmonyPriority(Priority.Last-100)]
        private static void Postfix(Pawn __instance,ref IEnumerable<Gizmo> __result)
        {
            if(!(__instance is Pawn_SpecialHero hero))return;
            __result=TradeCommands(hero);
        }
        private static IEnumerable<Gizmo> TradeCommands(Pawn_SpecialHero hero)
        {
            if(hero.heroRole!=HeroRole.Scout||hero.trader?.CanTradeNow!=true)yield break;
            yield return new Command_Action {defaultLabel="交易",defaultDesc="派遣殖民者与"+hero.LabelShort+"交易忍术卷轴。",icon=ContentFinder<Texture2D>.Get("UI/Commands/Trade",false)??BaseContent.BadTex,action=()=>
            {
                var buyer=hero.Map.mapPawns.FreeColonistsSpawned.Where(p=>!p.Downed&&p.CanReach(hero,PathEndMode.Touch,Danger.Some)).OrderByDescending(p=>p.skills?.GetSkill(SkillDefOf.Social).Level??0).FirstOrDefault();
                if(buyer!=null)buyer.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.TradeWithPawn,hero));
                else Messages.Message("没有能前往交易的殖民者。",MessageTypeDefOf.RejectInput,false);
            }};
        }
    }
    public static class HeroDebug
    {
        [DebugAction("Ninjutsu","特殊英雄：鸣人遭遇",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Spawn()=>Find.CurrentMap?.GetComponent<MapComponent_HeroEncounters>().Begin(DefDatabase<SpecialHeroDef>.GetNamed("NH_NarutoPostwar"));
        [DebugAction("Ninjutsu","特殊英雄：解除选中单位",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Dissipate(){if(Find.Selector.SingleSelectedThing is Pawn_SpecialHero hero)hero.Dissipate();}
        [DebugAction("Ninjutsu","特殊英雄：记录战斗状态",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void State(){foreach(var e in Find.CurrentMap.GetComponent<MapComponent_HeroEncounters>().encounters)Log.Message("[SpecialHero] "+e.id+" "+e.stage+" normal="+e.Remaining(HeroRole.Battle)+" cloak="+e.Remaining(HeroRole.Cloak)+" shots="+e.squads.Sum(s=>s.shots));}
    }
}
