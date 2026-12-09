using System;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using HarmonyLib;
using Verse;
namespace NinjutsuSystem
{
    [StaticConstructorOnStartup]
    public static class KunaiStacks230
    {
        [ThreadStatic]public static bool PreserveIdentity;
        [ThreadStatic]static bool compacting;
        public static bool AddSeparately(ThingOwner owner,Thing item)
        {bool previous=PreserveIdentity;PreserveIdentity=true;try{return owner.TryAdd(item,false);}finally{PreserveIdentity=previous;}}
        static KunaiStacks230(){var def=DefDatabase<ThingDef>.GetNamedSilentFail("NS_Kunai");if(def!=null)def.stackLimit=Math.Max(20,def.stackLimit);}
        public static bool IsKunai(Thing t)=>t?.def?.defName=="NS_Kunai"||t?.def?.defName=="SC_FlyingRaijinKunaiTool";
        public static void Compact(Pawn pawn)
        {
            var owner=pawn?.inventory?.innerContainer;if(owner==null||compacting)return;
            compacting=true;try{
                var items=owner.Where(t=>IsKunai(t)&&!t.Destroyed).ToArray();
                foreach(var item in items)if(item.def.defName=="NS_Kunai")item.def.stackLimit=Math.Max(20,item.def.stackLimit);
                for(int i=0;i<items.Length;i++)for(int j=i+1;j<items.Length;j++)
                    if(!items[i].Destroyed&&!items[j].Destroyed&&items[i].stackCount<items[i].def.stackLimit&&items[i].CanStackWith(items[j]))
                    {
                        var source=items[j];owner.Remove(source);
                        items[i].TryAbsorbStack(source,true);
                        if(!source.Destroyed&&source.stackCount>0&&!AddSeparately(owner,source))throw new InvalidOperationException("苦无剩余堆叠无法放回原背包");
                    }
            }finally{compacting=false;}
        }
    }
    // 部分投掷/回收入口为了保留唯一物品调用TryAdd(...,false)，苦无不含落点数据，可按原版品质/材质合并。
    [HarmonyPatch(typeof(ThingOwner),"NotifyAdded")]
    public static class KunaiAllowMerge230
    {
        static void Postfix(ThingOwner __instance,Thing item){if(!KunaiStacks230.PreserveIdentity&&KunaiStacks230.IsKunai(item)&&__instance.Owner is Pawn_InventoryTracker inventory)KunaiStacks230.Compact(inventory.pawn);}
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.CanStackWith))]
    public static class KunaiPreserveDurability230
    {static void Postfix(Thing __instance,Thing other,ref bool __result){if(__result&&KunaiStacks230.IsKunai(__instance)&&__instance.HitPoints!=other.HitPoints)__result=false;}}
    public sealed class GameComponent_KunaiStacks230:GameComponent
    {
        public GameComponent_KunaiStacks230(Game game){}
        public override void LoadedGame(){LongEventHandler.ExecuteWhenFinished(()=>{foreach(var map in Find.Maps)foreach(var pawn in map.mapPawns.AllPawnsSpawned)KunaiStacks230.Compact(pawn);});}
    }
}
