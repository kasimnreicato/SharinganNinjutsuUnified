using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Only marked ninjutsu enters this path. Ordinary weapon damage and
    // self-sacrifice costs keep their native workers.
    public static class NinjutsuNonlethal
    {
        [ThreadStatic] private static int depth;
        [ThreadStatic] internal static Pawn applying;
        public static bool Enabled=>NinjutsuMod.Settings?.nonlethalNinjutsu??false;
        public static bool ShouldSpare(Pawn pawn)=>Enabled&&pawn?.RaceProps?.IsFlesh==true&&
            !pawn.RaceProps.IsMechanoid&&!BountyOperations.LethalTarget(pawn);
        public static bool Active=>depth>0||ShadowCloneNinjutsuSafety.ExplicitDamage;
        private sealed class Scope:IDisposable
        { public Scope(){depth++;}public void Dispose(){depth--;} }
        public static IDisposable Begin()=>new Scope();
        public static bool Art(ThingDef d)=>d!=null&&!d.IsWeapon&&
            (d.defName.StartsWith("NS_",StringComparison.Ordinal)||d.defName.StartsWith("SC_",StringComparison.Ordinal));
        public static bool Marked(Thing source,int hop=0)
        {
            if(source==null||hop>6)return false;
            if((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjaNonlethalSources>(source.MapHeld))?.Contains(source)==true)return true;
            if(source is Fire f)return NinjutsuAsh.Tracked(f,f.MapHeld);
            if(source is Projectile p)return Art(p.def)||Marked(p.Launcher,hop+1);
            return false;
        }
        public static bool IsArtDamage(DamageInfo info)=>Active||Art(info.Weapon)||Marked(info.Instigator);
        public static float Threshold(float bodySize)=>90f*Mathf.Max(.1f,bodySize);
        public static float Accumulate(float severity,float damage,float bodySize)=>
            Promote(Mathf.Max(0f,severity)+Mathf.Max(0f,damage)/Threshold(bodySize));
        private static float Promote(float force)=>force>=1f?2f:force;
        public static void KnockOut(Pawn target,Pawn caster)
        {
            if(target==null||target.Dead||target.Destroyed||ShadowCloneNinjutsuSafety.Protects(caster,target))return;
            if(!ShouldSpare(target)){target.Kill(new DamageInfo(DamageDefOf.Blunt,9999f,1f,-1f,caster));return;}
            using(Begin())ShadowCloneNinjutsuSafety.Hit(target,new DamageInfo(DamageDefOf.Blunt,Threshold(target.BodySize)*2,999f,-1f,caster));
        }
        public static void Convert(Pawn pawn,ref DamageInfo info)
        {
            if(pawn==null||!ShouldSpare(pawn)||pawn.Dead||info.Amount<=0||!info.Def.harmsHealth||!IsArtDamage(info))return;
            string suffix=info.Def.armorCategory==DamageArmorCategoryDefOf.Sharp?"Sharp":
                info.Def.armorCategory?.defName=="Heat"?"Heat":"Blunt";
            var d=DefDatabase<DamageDef>.GetNamedSilentFail("NS_NinjaImpact"+suffix);
            if(d!=null)info.Def=d;
        }
        public static void MarkSource(Thing source,bool marked)
        {if(marked&&source!=null)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjaNonlethalSources>(source.MapHeld))?.Mark(source);}
    }
    public sealed class DamageWorker_NinjaImpact:DamageWorker
    {
        private static readonly System.Reflection.MethodInfo Down=AccessTools.Method(typeof(Pawn_HealthTracker),"MakeDowned");
        public override DamageResult Apply(DamageInfo dinfo,Thing victim)
        {
            var result=new DamageResult{hitThing=victim};
            if(!(victim is Pawn p))return base.Apply(dinfo,victim);
            if(p.Dead)return result;
            // Old projectiles may already carry an impact def after reload.
            if(!NinjutsuNonlethal.ShouldSpare(p))
            {
                dinfo.Def=dinfo.Def.armorCategory==DamageArmorCategoryDefOf.Sharp?DamageDefOf.Cut:
                    dinfo.Def.armorCategory?.defName=="Heat"?DamageDefOf.Burn:DamageDefOf.Blunt;
                return dinfo.Def.Worker.Apply(dinfo,p);
            }
            // A defeated target cannot accumulate lethal follow-up wounds.
            if(p.Downed)return result;
            float amount=dinfo.Amount;
            if(!dinfo.IgnoreArmor)
            {
                var part=dinfo.HitPart??p.health.hediffSet.GetNotMissingParts().Where(x=>x.depth==BodyPartDepth.Outside)
                    .RandomElementByWeightWithFallback(x=>x.coverageAbs,null);
                if(part!=null)
                {
                    var damage=dinfo.Def;
                    amount=ArmorUtility.GetPostArmorDamage(p,amount,dinfo.ArmorPenetrationInt,part,ref damage,
                        out bool deflected,out bool diminished);
                    result.deflected=deflected;result.diminished=diminished;
                }
            }
            if(amount<=0)return result;
            var def=DefDatabase<HediffDef>.GetNamed("NS_NinjaImpact");
            var trauma=p.health.hediffSet.GetFirstHediffOfDef(def);
            float before=trauma?.Severity??0f,next=NinjutsuNonlethal.Accumulate(before,amount,p.BodySize);
            bool force=p.health.forceDowned;Pawn prior=NinjutsuNonlethal.applying;
            NinjutsuNonlethal.applying=p;p.health.forceDowned=true;
            try
            {
                if(trauma==null){trauma=HediffMaker.MakeHediff(def,p);trauma.Severity=next;p.health.AddHediff(trauma,null,dinfo,result);}
                else{trauma.Severity=next;p.health.Notify_HediffChanged(trauma);}
                // Some pawn kinds force death on downing. This damage still
                // retains the original pawn, without brain removal or corpses.
                if(next>=.999f&&!p.Dead&&!p.Downed)Down.Invoke(p.health,new object[]{dinfo,trauma});
            }
            finally{p.health.forceDowned=force;NinjutsuNonlethal.applying=prior;}
            result.totalDamageDealt=Mathf.Min(amount,Mathf.Max(0f,1f-before)*NinjutsuNonlethal.Threshold(p.BodySize));
            result.AddHediff(trauma);return result;
        }
    }
    public sealed class Hediff_NinjaImpact:HediffWithComps
    {
        public override bool ShouldRemove=>Severity<=0f;
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.PreApplyDamage))]
    public static class NinjaImpactDamagePatch
    {
        public static void Postfix(Pawn __instance,ref DamageInfo dinfo,bool absorbed)
        {if(!absorbed)NinjutsuNonlethal.Convert(__instance,ref dinfo);}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]
    public static class NinjaImpactKillPatch
    {
        public static bool Prefix(Pawn __instance)=>NinjutsuNonlethal.applying!=__instance;
    }
    public sealed class MapComponent_NinjaNonlethalSources:MapComponent
    {
        private HashSet<int> ids=new HashSet<int>();
        public MapComponent_NinjaNonlethalSources(Map map):base(map){}
        public bool Contains(Thing t)=>ids.Contains(t.thingIDNumber);
        public void Mark(Thing t){if(t!=null)ids.Add(t.thingIDNumber);}
        public override void MapComponentTick()
        {
            if(Find.TickManager.TicksGame%6000!=0||ids.Count==0)return;
            var alive=new HashSet<int>(map.listerThings.AllThings.Select(t=>t.thingIDNumber));
            foreach(var p in map.mapPawns.AllPawnsSpawned)
                if(p.GetAttachment(ThingDefOf.Fire)is Fire fire)alive.Add(fire.thingIDNumber);
            ids.IntersectWith(alive);
        }
        public override void ExposeData()
        {
            base.ExposeData();Scribe_Collections.Look(ref ids,"ninjaNonlethalSources",LookMode.Value);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)ids=ids??new HashSet<int>();
        }
    }
    [HarmonyPatch(typeof(Explosion),nameof(Explosion.StartExplosion))]
    public static class NinjaImpactExplosionStart
    {
        public static void Prefix(Explosion __instance)=>NinjutsuNonlethal.MarkSource(__instance,
            NinjutsuNonlethal.Active||NinjutsuNonlethal.Art(__instance.weapon)||NinjutsuNonlethal.Art(__instance.projectile));
    }
    [HarmonyPatch(typeof(Explosion),"AffectCell")]
    public static class NinjaImpactExplosionCell
    {
        public static void Prefix(Explosion __instance,out IDisposable __state)
        {__state=NinjutsuNonlethal.Marked(__instance)?NinjutsuNonlethal.Begin():null;}
        public static Exception Finalizer(Exception __exception,IDisposable __state){__state?.Dispose();return __exception;}
    }
    [HarmonyPatch(typeof(FireUtility),nameof(FireUtility.TryStartFireIn))]
    public static class NinjaImpactStartFire
    {
        public static void Postfix(IntVec3 c,Map map,Thing instigator,bool __result)
        {
            if(__result&&map!=null&&c.InBounds(map))NinjutsuNonlethal.MarkSource(c.GetFirstThing<Fire>(map),
                NinjutsuNonlethal.Active||NinjutsuAsh.Active||NinjutsuNonlethal.Marked(instigator));
        }
    }
    [HarmonyPatch(typeof(FireUtility),nameof(FireUtility.TryAttachFire))]
    public static class NinjaImpactAttachFire
    {
        public static void Postfix(Thing t,Thing instigator)=>NinjutsuNonlethal.MarkSource(t?.GetAttachment(ThingDefOf.Fire),
            NinjutsuNonlethal.Active||NinjutsuAsh.Active||NinjutsuNonlethal.Marked(instigator));
    }
    [HarmonyPatch(typeof(Fire),"TrySpread")]
    public static class NinjaImpactSpread
    {
        public static void Prefix(Fire __instance,out IDisposable __state){__state=NinjutsuNonlethal.Marked(__instance)?NinjutsuNonlethal.Begin():null;}
        public static Exception Finalizer(Exception __exception,IDisposable __state){__state?.Dispose();return __exception;}
    }
}
