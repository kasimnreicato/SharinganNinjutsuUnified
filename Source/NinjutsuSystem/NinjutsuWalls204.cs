using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [StaticConstructorOnStartup]
    public static class NinjutsuWalls204
    {
        [ThreadStatic] static int depth, bypass;
        [ThreadStatic] static Thing origin;
        [ThreadStatic] static int cacheTick;
        [ThreadStatic] static Dictionary<string,float> contactCache;
        static Dictionary<string,float> contacts => contactCache??(contactCache=new Dictionary<string,float>());
        public static bool Active => depth > 0;
        public static bool Ours(AbilityDef def) => def?.modContentPack?.PackageIdPlayerFacing?.Equals("KasiNotFound.SharinganNinjutsuUnified",StringComparison.OrdinalIgnoreCase)==true;
        static NinjutsuWalls204()
        {
            foreach(var def in DefDatabase<AbilityDef>.AllDefsListForReading.Where(Ours))
            {
                if(def.verbProperties!=null) def.verbProperties.requireLineOfSight=false;
            }
        }
        internal readonly struct Scope : IDisposable
        {
            readonly Thing previous;
            readonly bool entered;
            public Scope(Thing source) {previous=origin;origin=source;depth++;entered=true;}
            public void Dispose() {if(entered){origin=previous;depth--;}}
        }
        internal static Scope Push(Thing source) => new Scope(source);
        public static IDisposable Enter(Thing source=null) => Push(source);
        sealed class DirectScope : IDisposable {public DirectScope(){bypass++;} public void Dispose(){bypass--;}}
        public static IDisposable Direct() => new DirectScope();
        public static bool Blocks(Thing thing) => thing is Building building && building.Spawned && !building.Destroyed
            && (!(building is Building_Door door) || !door.Open)
            && (building.def.passability==Traversability.Impassable || building.def.fillPercent>=.9f);
        static IntVec3 Start(Pawn caster,Map map) => origin?.Spawned==true && origin.Map==map &&
            (origin is Projectile || origin is Explosion || origin is RasenshurikenField) ? origin.Position : caster.Position;
        static string Key(Pawn caster,Map map,IntVec3 cell,DamageDef damage) => (origin?.thingIDNumber??caster.thingIDNumber)+":"+map.uniqueID+":"+cell.x+":"+cell.z+":"+damage.defName;
        static void PrepareCache()
        {int now=Find.TickManager?.TicksGame??0;if(now!=cacheTick){cacheTick=now;contacts.Clear();}}
        public static bool AllowsCell(Pawn caster,IntVec3 cell,Map map)
        {
            if(!Active||caster?.Spawned!=true||caster.Map!=map)return true;
            IntVec3 from=Start(caster,map);
            if(from!=cell&&from!=caster.Position&&Blocks(from.GetEdifice(map)))return false;
            return !GenSight.PointsOnLineOfSight(from,cell).Any(c=>c!=from&&c!=cell&&c.InBounds(map)&&Blocks(c.GetEdifice(map)));
        }
        static float Remaining(Thing wall,int hp,float amount,DamageWorker.DamageResult result)
        {
            if(Blocks(wall))return 0f;
            float delivered=Mathf.Max(hp,amount);
            return Mathf.Clamp01(1f-hp/Mathf.Max(1f,delivered));
        }
        // Route only our damage contexts. Ordinary bullets, melee and other mods
        // retain their original damage and collision rules.
        public static bool Route(Thing target, ref DamageInfo info)
        {
            if(bypass>0 || !Active || !(info.Instigator is Pawn caster) || !caster.Spawned
                || target?.Spawned!=true || target.Map!=caster.Map || info.Amount<=0)return true;
            Map map=target.Map;IntVec3 from=Start(caster,map);PrepareCache();
            var cells=GenSight.PointsOnLineOfSight(from,target.Position).ToList();
            if(!cells.Contains(target.Position))cells.Add(target.Position);
            if(from!=caster.Position)cells.Insert(0,from);
            var seen=new HashSet<IntVec3>();
            foreach(var cell in cells)
            {
                if(!cell.InBounds(map)||!seen.Add(cell)||cell==caster.Position)continue;
                Thing wall=cell.GetEdifice(map);
                if(wall==target)continue;
                string key=Key(caster,map,cell,info.Def);
                if(!contacts.TryGetValue(key,out float left))
                {
                    if(!Blocks(wall))continue;
                    int hp=wall.HitPoints;DamageWorker.DamageResult result;
                    bypass++;
                    try {result=wall.TakeDamage(info);} finally {bypass--;}
                    left=Remaining(wall,hp,info.Amount*NinjaRules214.DamageFactor(wall),result);contacts[key]=left;
                }
                info.SetAmount(info.Amount*left);
                if(info.Amount<=.001f)return false;
            }
            return true;
        }
        public sealed class WallHit {internal string key;internal Thing wall;internal int hp;internal float amount;}
        public static bool BeforeDamage(Thing target,ref DamageInfo info,out WallHit state)
        {
            state=null;
            if(bypass>0||!Active||info.Def==null||info.Amount<=0||!(info.Instigator is Pawn caster)||!caster.Spawned||target?.Spawned!=true||caster.Map!=target.Map)return true;
            if(origin is BeastNinjutsuProjectile projectile)info.SetAmount(info.Amount*projectile.wallDamageScale);
            if(!Route(target,ref info)){info.SetAmount(0);return false;}
            if(Blocks(target))
            {
                PrepareCache();string key=Key(caster,target.Map,target.Position,info.Def);
                if(contacts.ContainsKey(key)){info.SetAmount(0);return false;}
                state=new WallHit{key=key,wall=target,hp=target.HitPoints,amount=info.Amount*NinjaRules214.DamageFactor(target)};
            }
            return true;
        }
        public static void AfterDamage(WallHit state,DamageWorker.DamageResult result)
        {if(state!=null)contacts[state.key]=Remaining(state.wall,state.hp,state.amount,result);}
        // Native projectiles normally disappear on Impact even when the wall
        // breaks. A sufficient hit can leave the original projectile in flight.
        public static bool Pierce(BeastNinjutsuProjectile projectile,Thing wall,bool shield)
        {
            if(projectile is Projectile_EarthBullet||shield||!Blocks(wall)||!(projectile.Launcher is Pawn caster)||!caster.Spawned||projectile.wallDamageScale<=0)return false;
            string id=BeastNinjutsuProjectile.Ability(projectile.def.defName);
            float raw=id=="NS_GreatFireball"?32f:id=="NS_WaterBullet"?18f:id=="NS_PhoenixFire"?16f:id=="NS_EarthBullet"?Projectile_EarthBullet.ImpactDamage:projectile.DamageAmount;
            if(raw<=0)return false;
            float amount=raw*NinjutsuBalance.S.damage*MasteryUtility.PowerFactor(caster,id)*NatureUtility.Power(caster,NatureUtility.NatureOf(id))*projectile.wallDamageScale;
            float wallAmount=amount*NinjaRules214.DamageFactor(wall);
            if(wallAmount<wall.HitPoints)return false;
            IntVec3 wallCell=wall.Position;
            if(projectile.intendedTarget.Cell==wallCell)return false;
            int hp=wall.HitPoints;DamageWorker.DamageResult result;
            bypass++;
            try {using(Enter(projectile))result=wall.TakeDamage(new DamageInfo(projectile.DamageDef,amount,projectile.ArmorPenetration,-1f,caster));}
            finally {bypass--;}
            if(!Blocks(wall))
            {
                projectile.wallDamageScale*=Remaining(wall,hp,wallAmount,result);
                if(projectile.wallDamageScale>.001f){projectile.wallPierced=true;return true;}
            }
            // The pre-impact hit has already paid for this wall; its normal
            // impact still supplies visuals and splash without a second charge.
            using(Enter(projectile)) {PrepareCache();contacts[Key(caster,projectile.Map,wallCell,projectile.DamageDef)]=0;}
            return false;
        }
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    static class NinjutsuWallDamage
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix(Thing __instance,ref DamageInfo dinfo,ref DamageWorker.DamageResult __result,out NinjutsuWalls204.WallHit __state)
        {
            if(NinjutsuWalls204.BeforeDamage(__instance,ref dinfo,out __state))return true;
            __result=new DamageWorker.DamageResult();return false;
        }
        static void Postfix(NinjutsuWalls204.WallHit __state,DamageWorker.DamageResult __result)=>NinjutsuWalls204.AfterDamage(__state,__result);
    }
    [HarmonyPatch]
    static class NinjutsuWallScopes
    {
        static IEnumerable<MethodBase> TargetMethods() => AppDomain.CurrentDomain.GetAssemblies()
            .Where(a=>a.GetName().Name=="NinjutsuSystem"||a.GetName().Name=="SharinganCybernetics").SelectMany(a=>a.GetTypes())
            .Where(t=>!t.IsAbstract&&(!typeof(Projectile).IsAssignableFrom(t)||typeof(BeastNinjutsuProjectile).IsAssignableFrom(t)||t.Name.Contains("TailedBeast"))&&(typeof(CompAbilityEffect).IsAssignableFrom(t)||typeof(MapComponent).IsAssignableFrom(t)||typeof(Thing).IsAssignableFrom(t)||typeof(HediffComp).IsAssignableFrom(t)||typeof(Hediff).IsAssignableFrom(t)))
            .SelectMany(t=>t.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
            .Where(m=>!m.IsAbstract&&!m.ContainsGenericParameters&&(m.Name=="Apply"||m.Name=="Impact"||m.Name=="Tick"||m.Name=="TickInterval"||m.Name=="MapComponentTick"||m.Name=="CompPostTick"||m.Name=="CompPostTickInterval"));
        static void Prefix(object __instance,out NinjutsuWalls204.Scope __state)=>__state=NinjutsuWalls204.Push(__instance as Thing);
        static void Finalizer(NinjutsuWalls204.Scope __state)=>__state.Dispose();
    }
    [HarmonyPatch(typeof(Explosion),"AffectCell")]
    static class NinjutsuWallExplosion
    {
        static bool Art(ThingDef def)=>def?.defName.StartsWith("NS_")==true||def?.defName.StartsWith("SC_")==true;
        static void Prefix(Explosion __instance,out IDisposable __state)=>__state=Art(__instance.projectile)||Art(__instance.weapon)?NinjutsuWalls204.Enter(__instance):null;
        static void Finalizer(IDisposable __state)=>__state?.Dispose();
    }
    [HarmonyPatch]
    static class NinjutsuWallProjectile
    {
        static IEnumerable<MethodBase> TargetMethods()=>typeof(BeastNinjutsuProjectile).Assembly.GetTypes()
            .Where(t=>typeof(BeastNinjutsuProjectile).IsAssignableFrom(t))
            .Select(t=>AccessTools.DeclaredMethod(t,"Impact")).Where(m=>m!=null);
        [HarmonyPriority(Priority.First)]
        static bool Prefix(BeastNinjutsuProjectile __instance,Thing hitThing,bool blockedByShield)
        {
            // Free intercepts run before Projectile updates Position. Our custom
            // impact effects use Position, so anchor them at the actual obstacle.
            if(NinjutsuWalls204.Blocks(hitThing)&&hitThing.Map==__instance.Map)__instance.Position=hitThing.Position;
            return !NinjutsuWalls204.Pierce(__instance,hitThing,blockedByShield);
        }
    }
    // Native interception has a minimum-distance exemption and can omit near
    // cover, especially for off-screen interval updates. Run after native
    // interception so projectile interceptors retain their original priority.
    [HarmonyPatch(typeof(Projectile),"CheckForFreeInterceptBetween")]
    static class NinjutsuWallMissedIntercept
    {
        static void Postfix(Projectile __instance,Vector3 __0,Vector3 __1,ref bool __result)
        {
            if(!(__instance is BeastNinjutsuProjectile shot)||!shot.Spawned||shot.Destroyed)return;
            bool pierced=shot.wallPierced;shot.wallPierced=false;
            if(__result&&!pierced)return;
            if(pierced)__result=false;
            var cells=GenSight.PointsOnLineOfSight(__0.ToIntVec3(),__1.ToIntVec3()).ToList();
            if(!cells.Contains(__1.ToIntVec3()))cells.Add(__1.ToIntVec3());
            foreach(var cell in cells.Distinct())
            {
                if(!cell.InBounds(shot.Map)||cell==shot.Launcher?.Position)continue;
                var wall=cell.GetEdifice(shot.Map);
                if(!NinjutsuWalls204.Blocks(wall))continue;
                AccessTools.Method(shot.GetType(),"Impact").Invoke(shot,new object[]{wall,false});
                shot.wallPierced=false;
                if(shot.Destroyed||!shot.Spawned||NinjutsuWalls204.Blocks(wall)){__result=true;return;}
            }
        }
    }
}
