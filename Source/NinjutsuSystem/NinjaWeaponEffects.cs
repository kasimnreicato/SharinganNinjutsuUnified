using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class Hediff_NinjaLaceration:HediffWithComps
    {public override float BleedRate=>pawn?.RaceProps?.IsFlesh==true?.12f:0f;}
    public sealed class CompProperties_NinjaWeaponState:CompProperties
    {public CompProperties_NinjaWeaponState(){compClass=typeof(CompNinjaWeaponState);}}
    public sealed class CompNinjaWeaponState:ThingComp
    {
        public int guardStacks;public float absorbedDamage;
        public float Absorb(float incoming)
        {
            float absorbed=Math.Max(0,incoming)*.30f;
            if(absorbed>0){guardStacks=Math.Min(5,guardStacks+1);absorbedDamage+=absorbed;}
            return incoming-absorbed;
        }
        public bool BurstReady=>guardStacks>=5;
        public void Consume(){guardStacks=0;absorbedDamage=0;}
        public override void PostExposeData()
        {base.PostExposeData();Scribe_Values.Look(ref guardStacks,"samehadaGuardStacks");Scribe_Values.Look(ref absorbedDamage,"samehadaAbsorbedDamage");guardStacks=Math.Max(0,Math.Min(5,guardStacks));}
        public override string CompInspectStringExtra()=>parent.def.defName=="NS_Samehada"?"NT_SamehadaCharge".Translate(guardStacks,absorbedDamage.ToString("0.#")).ToString():null;
    }
    public sealed class NinjaMeleeScope:IDisposable
    {
        [ThreadStatic] public static NinjaMeleeScope Current;
        private readonly NinjaMeleeScope previous;
        public readonly Pawn caster,target;
        public readonly Thing weapon;
        public readonly bool wasAlive;
        public bool burstApplied;
        public NinjaMeleeScope(Verb verb,LocalTargetInfo targetInfo)
        {previous=Current;Current=this;caster=verb?.CasterPawn;target=targetInfo.Pawn;weapon=verb?.EquipmentSource;wasAlive=target!=null&&!target.Dead;}
        public void Dispose(){Current=previous;}
    }
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage),"ApplyMeleeDamageToTarget")]
    public static class NinjaEndgameMelee
    {
        public static void Prefix(Verb_MeleeAttackDamage __instance,LocalTargetInfo target,out NinjaMeleeScope __state)
        {__state=new NinjaMeleeScope(__instance,target);}
        public static void Postfix(NinjaMeleeScope __state,DamageWorker.DamageResult __result)
        {ApplyMeleeEffects(__state,__result);}
        internal static void ApplyMeleeEffects(NinjaMeleeScope s,DamageWorker.DamageResult result)
        {
            if(s==null||s.caster==null||s.target==null||s.weapon==null||result==null||result.totalDamageDealt<=0)return;
            if(s.weapon.def.defName=="NS_ExecutionerBlade"&&s.wasAlive&&s.target.Dead)Heal(s.caster,Rand.RangeInclusive(6,10));
            if(s.weapon.def.defName=="NS_Kusanagi"&&!s.target.Dead&&s.target.RaceProps.IsFlesh&&Rand.Chance(.25f))
            {
                var def=DefDatabase<HediffDef>.GetNamedSilentFail("NS_KusanagiLaceration");
                if(def!=null)
                {
                    var h=s.target.health.hediffSet.GetFirstHediffOfDef(def)??s.target.health.AddHediff(def);
                    var timer=h.TryGetComp<HediffComp_Disappears>();if(timer!=null)timer.ticksToDisappear=600;
                }
            }
        }
        public static float Heal(Pawn pawn,float total)
        {
            float healed=0;
            foreach(var h in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h=>!h.IsPermanent()).OrderByDescending(h=>h.Severity).ToList())
            {float amount=Math.Min(total-healed,h.Severity);if(amount<=0)break;h.Heal(amount);healed+=amount;}
            return healed;
        }
        public static Exception Finalizer(Exception __exception,NinjaMeleeScope __state){__state?.Dispose();return __exception;}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.PreApplyDamage))]
    public static class SamehadaDamage
    {
        private static readonly AccessTools.StructFieldRef<DamageInfo,float> Penetration=AccessTools.StructFieldRefAccess<DamageInfo,float>("armorPenetrationInt");
        public static void Postfix(Pawn __instance,ref DamageInfo dinfo,bool absorbed)
        {
            if(absorbed||dinfo.Amount<=0||!dinfo.Def.harmsHealth)return;
            var s=NinjaMeleeScope.Current;
            if(s!=null&&ReferenceEquals(s.target,__instance)&&ReferenceEquals(s.caster,dinfo.Instigator))
            {
                var state=s.weapon?.def.defName=="NS_Samehada"?s.weapon.TryGetComp<CompNinjaWeaponState>():null;
                if(!s.burstApplied&&state?.BurstReady==true)
                {
                    dinfo.SetAmount(dinfo.Amount+state.guardStacks*8);
                    Penetration(ref dinfo)=NinjaWeaponsCECompat.CEActive?Math.Max(dinfo.ArmorPenetrationInt,18f):.75f;
                    var chakra=ChakraUtility.Comp(s.caster);
                    if(chakra!=null)chakra.chakra=Mathf.Min(chakra.Maximum,chakra.chakra+25f);
                    state.Consume();s.burstApplied=true;
                }
                float penetration = TaijutsuUtility.Get(s.caster)?.ArmorPenetrationBonus ?? 0f;
                if (penetration > 0f && dinfo.Def.armorCategory != null)
                    Penetration(ref dinfo) = dinfo.ArmorPenetrationInt + (NinjaWeaponsCECompat.CEActive ? penetration * 12f : penetration);
            }
            var attacker=dinfo.Instigator as Pawn;
            bool melee=s!=null&&ReferenceEquals(s.target,__instance)&&ReferenceEquals(s.caster,attacker)||
                dinfo.Weapon?.IsMeleeWeapon==true&&attacker?.Spawned==true&&attacker.Position.DistanceToSquared(__instance.Position)<=4;
            var held=__instance.equipment?.Primary;
            if(!melee||attacker==null||!attacker.HostileTo(__instance)||held?.def.defName!="NS_Samehada")return;
            var guard=held.TryGetComp<CompNinjaWeaponState>();if(guard!=null)dinfo.SetAmount(guard.Absorb(dinfo.Amount));
        }
    }
    public sealed class Projectile_FumaShuriken:Bullet
    {
        public static bool SplashTouches(float centerDistance)=>Math.Max(0,centerDistance-.35f)<=1.0f;
        internal static void TriggerFumaSplash(Map map,IntVec3 center,Thing launcher,Thing hitThing,ThingDef equipmentDef,float armorPenetration)
        {
            if(map==null)return;
            var secondary=map.mapPawns.AllPawnsSpawned.Where(p=>!p.Dead&&!ReferenceEquals(p,hitThing)&&
                SplashTouches((p.DrawPos-center.ToVector3Shifted()).Yto0().magnitude)&&GenSight.LineOfSight(center,p.Position,map,true)).ToList();
            foreach(var p in secondary)if(!p.Dead&&!p.Destroyed)
                p.TakeDamage(new DamageInfo(DamageDefOf.Cut,14,armorPenetration,-1,launcher,null,equipmentDef));
        }
        protected override void Impact(Thing hitThing,bool blockedByShield=false)
        {
            Map map=Map;IntVec3 center=Position;
            base.Impact(hitThing,blockedByShield);
            if(blockedByShield)return;
            TriggerFumaSplash(map,center,launcher,hitThing,equipmentDef,.42f);
        }
    }
    [HarmonyPatch(typeof(VerbProperties),nameof(VerbProperties.GetHitChanceFactor))]
    public static class NinjaThrownAccuracy
    {
        public static float Factor(string id,float distance)
        {
            float range=id=="NS_Kunai"?12:id=="NS_Shuriken"?14:18;
            float near=id=="NS_Kunai"?.92f:id=="NS_Shuriken"?.90f:.85f;
            float mid=id=="NS_Kunai"?.65f:id=="NS_Shuriken"?.66f:.70f;
            float far=id=="NS_Kunai"?.30f:id=="NS_Shuriken"?.34f:.42f;
            float t=Mathf.Clamp01(distance/range);
            return t<=1f/3?near:t<=2f/3?Mathf.Lerp(near,mid,(t-1f/3)*3):Mathf.Lerp(mid,far,(t-2f/3)*3);
        }
        public static bool Prefix(Thing equipment,float dist,ref float __result)
        {
            string id=equipment?.def?.defName;
            if(id!="NS_Kunai"&&id!="NS_Shuriken"&&id!="NS_FumaShuriken")return true;
            __result=Factor(id,dist);return false;
        }
    }
}
