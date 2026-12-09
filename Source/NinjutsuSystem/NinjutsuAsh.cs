using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;
namespace NinjutsuSystem
{
    public class MapComponent_NinjutsuAsh:MapComponent
    {
        private List<Fire> fires=new List<Fire>();private HashSet<Fire> index=new HashSet<Fire>();
        public MapComponent_NinjutsuAsh(Map map):base(map){}
        public void Mark(Fire fire){if(fire!=null&&index.Add(fire))fires.Add(fire);}
        public bool Contains(Fire fire)=>fire!=null&&index.Contains(fire);
        public override void MapComponentTick()
        {
            int now=Find.TickManager.TicksGame;
            if(now%6000!=0)return;
            fires.RemoveAll(f=>f==null||f.Destroyed);index=new HashSet<Fire>(fires);
        }
        public override void ExposeData(){base.ExposeData();Scribe_Collections.Look(ref fires,"ninjutsuAshFires",LookMode.Reference);if(Scribe.mode==LoadSaveMode.PostLoadInit){fires=fires??new List<Fire>();fires.RemoveAll(f=>f==null);index=new HashSet<Fire>(fires);}}
    }
    public static class NinjutsuAsh
    {
        private static int depth;
        public static bool Active=>depth>0;
        private sealed class Scope:IDisposable{public Scope(){depth++;}public void Dispose(){depth--;}}
        public static IDisposable Begin()=>new Scope();
        public static bool Tracked(Fire fire,Map map)=>(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuAsh>(map))?.Contains(fire)==true;
        public static void Mark(Fire fire,Map map){(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuAsh>(map))?.Mark(fire);}
        public static void Leave(IntVec3 cell,Map map,int amount=2)
        {
            if(map==null||!cell.InBounds(map)||cell.GetTerrain(map)?.IsWater==true)return;
            var ash=DefDatabase<ThingDef>.GetNamedSilentFail("Filth_Ash");if(ash==null)return;
            for(int i=0;i<amount;i++)FilthMaker.TryMakeFilth(cell,map,ash);
        }
    }
    [HarmonyPatch(typeof(Fire),nameof(Fire.SpawnSetup))]
    public static class NinjutsuAshFireSpawn
    {
        public static void Postfix(Fire __instance,Map map){if(NinjutsuAsh.Active)NinjutsuAsh.Mark(__instance,map);}
    }
    [HarmonyPatch(typeof(Fire),"TrySpread")]
    public static class NinjutsuAshSpread
    {
        public static void Prefix(Fire __instance,out IDisposable __state){__state=NinjutsuAsh.Tracked(__instance,__instance.Map)?NinjutsuAsh.Begin():null;}
        public static Exception Finalizer(Exception __exception,IDisposable __state){__state?.Dispose();return __exception;}
    }
    [HarmonyPatch(typeof(Spark),"Impact")]
    public static class NinjutsuAshSpark
    {
        public static void Prefix(Spark __instance,out IDisposable __state){__state=__instance.Launcher is Fire fire&&NinjutsuAsh.Tracked(fire,__instance.Map)?NinjutsuAsh.Begin():null;}
        public static Exception Finalizer(Exception __exception,IDisposable __state){__state?.Dispose();return __exception;}
    }
    [HarmonyPatch(typeof(Fire),"TryBurnFloor")]
    public static class NinjutsuAshBurnFloor
    {
        public static bool Prefix(Fire __instance)
        {
            var map=__instance.Map;if(!__instance.Spawned||!NinjutsuAsh.Tracked(__instance,map))return true;
            if(__instance.parent!=null||!__instance.Position.TerrainFlammableNow(map))return false;
            var cell=__instance.Position;var foundation=map.terrainGrid.FoundationAt(cell);
            if(foundation!=null&&foundation.Flammable())map.terrainGrid.Notify_FoundationDestroyed(cell);
            else map.terrainGrid.Notify_TerrainDestroyed(cell);
            NinjutsuAsh.Leave(cell,map);return false;
        }
    }
    [HarmonyPatch(typeof(Explosion),"AffectCell")]
    public static class NinjutsuAshExplosion
    {
        private static bool Ours(ThingDef def)=>def!=null&&(def.defName.StartsWith("NS_")||def.defName.StartsWith("SC_"));
        public static void Prefix(Explosion __instance,out IDisposable __state){__state=Ours(__instance.projectile)||Ours(__instance.weapon)?NinjutsuAsh.Begin():null;}
        public static Exception Finalizer(Exception __exception,IDisposable __state){__state?.Dispose();return __exception;}
    }

}
