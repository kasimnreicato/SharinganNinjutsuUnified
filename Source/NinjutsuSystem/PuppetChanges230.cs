using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
    public static class PuppetChanges230
    {
        public static bool Retired(string name)=>name=="NS_MakePuppetManual227"||name=="NS_MakePuppetPart227"||name=="NS_MakePuppetAdvancedPart227";
        /// <summary>每次离开控制半径仅尝试一次；只处理已激活、主人仍能操控的同图傀儡，不越图、不移动封存物品。</summary>
        public static bool TryPull(Pawn p)
        {
            var d=Puppets227.Profile(p);var owner=d?.master;
            if(d==null||d.pullAttempted230||!d.wanted||d.pendingBreak||!p.Spawned||!Puppets227.Ready(owner)||p.Map!=owner.Map)return false;
            d.pullAttempted230=true;
            foreach(var offset in GenRadial.RadialPattern.Take(GenRadial.NumCellsInRadius(4)))
            {
                var cell=owner.Position+offset;
                if(offset.LengthHorizontalSquared<2||!cell.InBounds(p.Map)||!cell.Standable(p.Map)||cell.GetThingList(p.Map).OfType<Pawn>().Any()||!owner.CanReach(cell,PathEndMode.OnCell,Danger.Some))continue;
                p.jobs.StopAll();p.pather.StopDead();p.Position=cell;p.Notify_Teleported(false,true);
                d.lastMasterPosition=owner.Position;d.nextFollow=Find.TickManager.TicksGame+15;return true;
            }
            return false;
        }
        public static Color Tint(Pawn p)
        {
            var d=Puppets227.Profile(p);
            return d?.tier switch
            {
                PuppetTier227.Basic => new Color(.82f,.57f,.32f),
                PuppetTier227.Intermediate => new Color(.65f,.69f,.73f),
                PuppetTier227.Human => ThingDefOf.Plasteel.stuffProps.color,
                _ => Color.white
            };
        }
        /// <summary>仅在打开清单时枚举实际容器实例；不把背包物资虚挂到地图列表，也不在Tick扫描地图。</summary>
        public static IEnumerable<Thing_PuppetVessel227> Vessels(Map map,PuppetRecipe227 recipe)
        {
            if(map==null)yield break;
            var seen=new HashSet<Thing_PuppetVessel227>();
            var manager=GameComponent_Puppets227.Current;
            foreach(var v in (map.listerThings.AllThings.OfType<Thing_PuppetVessel227>()).Concat(manager?.puppets.Select(PuppetStorage227.Vessel).Where(v=>v!=null)??Enumerable.Empty<Thing_PuppetVessel227>()))
                if(v.MapHeld==map&&seen.Add(v)&&PuppetProduction227.ValidVessel(v,recipe))yield return v;
        }
        public static string Location(Thing_PuppetVessel227 v)=>v.Spawned?v.Position.ToString():v.ParentHolder is Pawn_InventoryTracker inventory?"背包："+inventory.pawn.LabelShort:"储存容器";
        public static bool SelectVessel(Bill_Puppet227 bill,Thing_PuppetVessel227 v,out string reason)
        {
            reason="指定傀儡已不可用";var map=(bill.billStack?.billGiver as Thing)?.Map;
            if(v==null||v.MapHeld!=map||!PuppetProduction227.ValidVessel(v,bill.recipe.GetModExtension<PuppetRecipe227>()))return false;
            if(!v.Spawned)
            {
                // 选定的是原实例。先按原版背包丢下流程放在携带者脚边，再由制作工作搬取，保留半径/禁用/预约校验。
                if(v.ParentHolder is not Pawn_InventoryTracker inventory||inventory.pawn.Faction!=Faction.OfPlayer||!inventory.pawn.Spawned){reason="请先将卷轴从储存容器取出";return false;}
                if(!inventory.innerContainer.TryDrop(v,inventory.pawn.Position,map,ThingPlaceMode.Near,out var dropped)||dropped!=v){reason="附近没有可放下卷轴的位置";return false;}
            }
            bill.vessel=v;bill.nextTickToSearchForIngredients=0;reason=null;return true;
        }
    }
    // 染色在渲染参数层完成，头发、耳尾、服装等沿用原种族渲染树；不改原角色肤色、染发或共享材质。
    [HarmonyPatch(typeof(PawnRenderer),"GetDrawParms")]
    public static class PuppetTint230
    {static void Postfix(Pawn ___pawn,ref PawnDrawParms __result){if(Puppets227.Profile(___pawn)!=null&&!__result.Statue)__result.tint*=PuppetChanges230.Tint(___pawn);}}
    // 机关材质覆盖每层角色染色，包括种族的头发和耳尾。
    // 使用单次绘制的属性块，绝不修改所有同种族共用的Material；缓存贴图也走同一渲染树。
    [HarmonyPatch(typeof(PawnRenderNodeWorker),nameof(PawnRenderNodeWorker.GetMaterialPropertyBlock))]
    public static class PuppetMaterialTint230
    {
        static void Postfix(PawnDrawParms parms,ref MaterialPropertyBlock __result)
        {
            var d=Puppets227.Profile(parms.pawn);if(__result==null||parms.Statue||d==null||d.tier==PuppetTier227.SixPaths)return;
            __result.SetColor(ShaderPropertyIDs.Color,parms.tint);
        }
    }
    [HarmonyPatch(typeof(PawnTable),"RecachePawns")]
    public static class PuppetManagementLists230
    {static void Postfix(List<Pawn> ___cachedPawns){___cachedPawns.RemoveAll(p=>Puppets227.Profile(p)!=null);}}
    /// <summary>可选兼容，不引用RimTalk DLL。资格、生成、排队显示和最终取文本都排除傀儡，覆盖更新前已排队的台词。</summary>
    [StaticConstructorOnStartup]
    public static class PuppetRimTalk230
    {
        static readonly System.Reflection.PropertyInfo initiator,recipient,participants;
        public static int Installed;
        static PuppetRimTalk230()
        {
            var type=AccessTools.TypeByName("RimTalk.Util.PawnUtil");if(type==null)return;
            var harmony=new Harmony("ninjutsu.puppet230.rimtalk");
            void Patch(string name,string method,string hook)
            {var target=AccessTools.Method(AccessTools.TypeByName(name),method);if(target!=null){harmony.Patch(target,prefix:new HarmonyMethod(typeof(PuppetRimTalk230),hook));Installed++;}}
            Patch("RimTalk.Util.PawnUtil","IsTalkEligible",nameof(Eligible));
            Patch("RimTalk.Data.PawnState","CanGenerateTalk",nameof(State));
            Patch("RimTalk.Data.PawnState","CanDisplayTalk",nameof(State));
            Patch("RimTalk.Service.TalkService","GetTalk",nameof(Text));
            var nearby=AccessTools.Method(AccessTools.TypeByName("RimTalk.Service.PawnSelector"),"GetNearbyPawnsInternal");
            if(nearby!=null){harmony.Patch(nearby,postfix:new HarmonyMethod(typeof(PuppetRimTalk230),nameof(Nearby)));Installed++;}
            var request=AccessTools.TypeByName("RimTalk.Data.TalkRequest");
            initiator=AccessTools.Property(request,"Initiator");recipient=AccessTools.Property(request,"Recipient");participants=AccessTools.Property(request,"Participants");
            if(initiator!=null&&recipient!=null)Patch("RimTalk.Service.TalkService","GenerateTalk",nameof(Request));
        }
        static bool Eligible(Pawn __0,ref bool __result){if(Puppets227.Profile(__0)==null)return true;__result=false;return false;}
        static bool State(Pawn ___Pawn,ref bool __result){if(Puppets227.Profile(___Pawn)==null)return true;__result=false;return false;}
        static bool Text(Pawn __0,ref string __result){if(Puppets227.Profile(__0)==null)return true;__result=null;return false;}
        static void Nearby(List<Pawn> __result){__result?.RemoveAll(p=>Puppets227.Profile(p)!=null);}
        static bool Request(object __0,ref bool __result)
        {
            if(__0==null)return true;
            if(Puppets227.Profile(initiator.GetValue(__0) as Pawn)!=null||Puppets227.Profile(recipient.GetValue(__0) as Pawn)!=null){__result=false;return false;}
            if(participants?.GetValue(__0) is List<Pawn> list)list.RemoveAll(p=>Puppets227.Profile(p)!=null);
            return true;
        }
    }
}
