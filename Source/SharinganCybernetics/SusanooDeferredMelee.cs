using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // Keep native hit/dodge, experience and outer verb cooldown; only move the damage packets to the arrival frame.
    internal static class SusanooDeferredMelee
    {
        [ThreadStatic] internal static Scope Current;
        private static readonly MethodInfo NativePackets=AccessTools.Method(typeof(Verb_MeleeAttackDamage),"DamageInfosToApply",new[]{typeof(LocalTargetInfo)});
        internal static bool BlockImmediate(Verb_MeleeAttack verb,LocalTargetInfo target,ref DamageWorker.DamageResult result)
        {
            var scope=Current;if(scope?.strike==null||scope.verb!=verb)return true;
            if(!scope.strike.primaryDeferred)
            {
                // Invoke the patched iterator factory explicitly: the CLR can otherwise inline this tiny native method into Apply.
                var packets=SusanooMeleeCompatibility.IsCE(verb)?SusanooMeleeCompatibility.Packets(verb,target):
                    (IEnumerable<DamageInfo>)NativePackets.Invoke(verb,new object[]{target});
                if(!scope.strike.primaryDeferred)Capture(verb,packets,scope.strike.form,target.Thing is Building);
            }
            result=new DamageWorker.DamageResult();return false;
        }
        internal sealed class Scope:IDisposable
        {
            internal readonly Verb_MeleeAttack verb;internal readonly SusanooCleave.Strike strike;
            private readonly Scope previous;
            internal Scope(Verb_MeleeAttack value){verb=value;strike=SusanooCleave.Capture(value);previous=Current;Current=this;}
            public void Dispose(){Current=previous;}
        }
        internal sealed class Packet:IExposable
        {
            private DamageInfo? native;
            private DamageDef damage;private float amount,penetration,angle;
            private Thing instigator,intended;private ThingDef weapon;private BodyPartGroupDef group;private HediffDef linked;
            private bool guilty=true,spawnFilth=true,checkJob=true;private QualityCategory quality;private DamageInfo.SourceCategory category;
            private BodyPartHeight height;private BodyPartDepth depth;
            public Packet(){}
            internal Packet(DamageInfo info)
            {
                native=info;damage=info.Def;amount=info.Amount;penetration=info.ArmorPenetrationInt;angle=info.Angle;
                instigator=info.Instigator;intended=info.IntendedTarget;weapon=info.Weapon;group=info.WeaponBodyPartGroup;
                linked=info.WeaponLinkedHediff;guilty=info.InstigatorGuilty;spawnFilth=info.SpawnFilth;checkJob=info.CheckForJobOverride;
                quality=info.WeaponQuality;category=info.Category;height=info.Height;depth=info.Depth;
            }
            internal DamageInfo Info()
            {
                if(native.HasValue)return native.Value;
                var info=new DamageInfo(damage??DamageDefOf.Cut,amount,penetration,angle,instigator,null,weapon,category,intended,guilty,spawnFilth,quality,checkJob);
                info.SetWeaponBodyPartGroup(group);info.SetWeaponHediff(linked);info.SetBodyRegion(height,depth);return info;
            }
            public void ExposeData()
            {
                Scribe_Defs.Look(ref damage,"damage");Scribe_Defs.Look(ref weapon,"weapon");Scribe_Defs.Look(ref group,"bodyGroup");Scribe_Defs.Look(ref linked,"linkedHediff");
                Scribe_References.Look(ref instigator,"instigator");Scribe_References.Look(ref intended,"intendedTarget");
                Scribe_Values.Look(ref amount,"amount");Scribe_Values.Look(ref penetration,"penetration");Scribe_Values.Look(ref angle,"angle");
                Scribe_Values.Look(ref guilty,"guilty",true);Scribe_Values.Look(ref spawnFilth,"spawnFilth",true);Scribe_Values.Look(ref checkJob,"checkJob",true);
                Scribe_Values.Look(ref quality,"quality");Scribe_Values.Look(ref category,"category");Scribe_Values.Look(ref height,"height");Scribe_Values.Look(ref depth,"depth");
            }
        }
        internal static bool Capture(Verb_MeleeAttack verb,IEnumerable<DamageInfo> source,int form,bool building)
        {
            var scope=Current;
            if(scope?.strike==null||scope.verb!=verb)return false;
            scope.strike.primaryDeferred=true;
            scope.strike.packets=SusanooMeleePowerPatch.BoostFirst(source,form,building).Select(info=>new Packet(info)).ToList();
            return true;
        }
        internal static void Hit(SusanooCleave.Strike strike,Thing victim)
        {
            if(strike.primaryApplied||victim!=strike.primary)return;
            strike.primaryApplied=true;var result=new DamageWorker.DamageResult();
            using(SusanooMeleeCompatibility.DamageContext(strike.combatVerb))
            foreach(var packet in strike.packets??new List<Packet>())
            {
                if(victim.Destroyed)break;
                var applied=ShadowCloneNinjutsuSafety.Hit(victim,packet.Info());
                if(applied!=null){result.totalDamageDealt+=applied.totalDamageDealt;if(strike.log!=null)applied.AssociateWithLog(strike.log);}
            }
            if(result.totalDamageDealt<=0||victim.Destroyed||strike.caster?.Spawned!=true||strike.caster.Map!=strike.map)return;
            // Native on-hit procs are replayed once after actual delayed damage, never when the attack is launched.
            var verb=new Verb_MeleeAttackDamage{caster=strike.caster,verbProps=new VerbProperties()};
            var target=new LocalTargetInfo(victim);
            JinchurikiMeleePatch.Postfix(verb,target,result);EarthFistMeleePatch.Postfix(verb,target,result);LightningFangsMeleePatch.Postfix(verb,target,result);
        }
    }
    [HarmonyPatch(typeof(Verb_MeleeAttack),nameof(Verb_MeleeAttack.CreateCombatLog))]
    internal static class SusanooDeferredMeleeLog
    {
        private static void Postfix(Verb_MeleeAttack __instance,BattleLogEntry_MeleeCombat __result)
        {var scope=SusanooDeferredMelee.Current;if(scope?.strike!=null&&scope.verb==__instance)scope.strike.log=__result;}
    }

    [HarmonyPatch]
    internal static class SusanooDeferredMeleeApply
    {
        private static IEnumerable<MethodBase> TargetMethods()=>SusanooMeleeCompatibility.Methods(typeof(Verb_MeleeAttackDamage),"ApplyMeleeDamageToTarget",new[]{typeof(LocalTargetInfo)});
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Verb_MeleeAttack __instance,LocalTargetInfo target,ref DamageWorker.DamageResult __result)=>
            SusanooDeferredMelee.BlockImmediate(__instance,target,ref __result);
    }

}
