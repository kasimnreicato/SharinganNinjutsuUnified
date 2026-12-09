using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public static class EverydayRules199
    {
        public static string BaseId(ThingDef d)=>d?.GetModExtension<EverydayGearExtension192>()?.baseApparel??d?.defName;
        public static bool BodyClothing(ThingDef d)=>d?.IsApparel==true&&EverydayGear192.Own(d)&&BaseId(d)!="NS_NinjaHeadband";
        static bool BodyLayer(ThingDef d,bool includeLegs)
        {
            if(d?.IsApparel!=true)return false;
            var layers=d.apparel.layers;
            if(layers.Count>0&&layers.All(l=>l.defName=="Belt"||l.defName=="Utility"||l.defName=="Overhead"||l.defName=="EyeCover"))return false;
            return d.apparel.bodyPartGroups.Any(g=>g==BodyPartGroupDefOf.Torso||g.defName.IndexOf("Torso",StringComparison.OrdinalIgnoreCase)>=0||
                (includeLegs&&(g==BodyPartGroupDefOf.Legs||g.defName.IndexOf("Legs",StringComparison.OrdinalIgnoreCase)>=0)));
        }
        public static bool Conflicts(ThingDef a,ThingDef b)=>
            BodyClothing(a)&&(BodyClothing(b)||BodyLayer(b,BaseId(a)!="NS_TacticalVest"))||
            BodyClothing(b)&&BodyLayer(a,BaseId(b)!="NS_TacticalVest");
        public static int Reconcile(Pawn p)
        {
            if(p?.apparel==null||p.inventory==null||PuppetGear235.Locked(p))return 0;
            var clothes=p.apparel.WornApparel.Where(a=>BodyClothing(a.def)).ToList();int moved=0;
            if(clothes.Count==0)return 0;var keep=clothes.Last();
            // Retain the most recently worn main garment; preserve extras as real items.
            foreach(var a in p.apparel.WornApparel.Where(a=>a!=keep&&Conflicts(keep.def,a.def)).ToArray()){
                p.apparel.Remove(a);
                if(p.inventory.innerContainer.TryAdd(a)){moved++;continue;}
                if(p.Spawned&&GenPlace.TryPlaceThing(a,p.Position,p.Map,ThingPlaceMode.Near)){moved++;continue;}
                p.apparel.Wear(a,false); // Never destroy an item if both safe destinations fail.
            }
            return moved;
        }
    }
    [HarmonyPatch(typeof(ApparelUtility),nameof(ApparelUtility.CanWearTogether),new[]{typeof(ThingDef),typeof(ThingDef),typeof(BodyDef)})]
    public static class EverydayClothingConflict199
    {
        static void Postfix([HarmonyArgument(0)]ThingDef a,[HarmonyArgument(1)]ThingDef b,ref bool __result)
        {if(EverydayRules199.Conflicts(a,b))__result=false;}
    }
    public sealed class GameComponent_ApparelConflict199:GameComponent
    {
        bool checkedClothes;
        public GameComponent_ApparelConflict199(Game game){}
        public override void GameComponentUpdate()
        {
            if(checkedClothes||Current.ProgramState!=ProgramState.Playing||Find.Maps.Count==0)return;checkedClothes=true;
            int moved=0;foreach(var p in Find.Maps.SelectMany(m=>m.mapPawns.AllPawnsSpawned).Where(p=>p.RaceProps.Humanlike).ToArray())moved+=EverydayRules199.Reconcile(p);
            if(moved>0)Log.Message("[NinjaApparel199] Preserved "+moved+" previously overlapping ninja garments in pawn inventories.");
        }
    }
    public sealed class CompProperties_ApparelBenefits199:CompProperties
    {public CompProperties_ApparelBenefits199(){compClass=typeof(CompApparelBenefits199);}}
    public sealed class CompApparelBenefits199:ThingComp
    {
        public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
        {
            bool zh=NinjaUpdates194.Zh;string id=EverydayRules199.BaseId(parent.def);
            if(EverydayRules199.BodyClothing(parent.def))yield return new StatDrawEntry(StatCategoryDefOf.Apparel,zh?"忍者服装互斥":"Ninja clothing exclusivity",zh?"同一时间一件":"One at a time",zh?"与本模组其他服装及其他模组躯干服装互斥；整套服装也排斥裙裤。护额、腰带及工具配件可搭配。":"Exclusive with other ninja garments and torso clothing, including other mods. Full outfits also replace skirts/pants. Headwear, belts and utility accessories remain compatible.",2100);
            if(id=="NS_TrainingWear")yield return new StatDrawEntry(StatCategoryDefOf.EquippedStatOffsets,zh?"六项修炼速度":"Six-attribute training speed","+15%",zh?"实际修炼速度乘以1.15，每日修炼上限保持不变。":"Actual training speed is multiplied by 1.15. Daily limits are unchanged.",2200);
            if(id=="NS_WeightedWear"){
                yield return new StatDrawEntry(StatCategoryDefOf.EquippedStatOffsets,zh?"力量与耐力修炼速度":"Strength and endurance training speed","+35%",zh?"力量及耐力修炼的实际增量乘以1.35；敏捷不受此加成。":"Strength and endurance training gains are multiplied by 1.35. Agility is unchanged.",2200);
                yield return new StatDrawEntry(StatCategoryDefOf.EquippedStatOffsets,zh?"修炼时饮食消耗":"Food consumption while training","+20%",zh?"仅在实际修炼时额外乘以1.2。":"An additional 1.2 multiplier applies only while training.",2190);
            }
            if(id=="NS_TacticalVest")yield return new StatDrawEntry(StatCategoryDefOf.EquippedStatOffsets,zh?"背包及远行队负重容量":"Inventory and caravan capacity","+10 kg",zh?"穿戴时实际可负重上限增加10千克；同时保留原有搬运容量加成。":"Adds 10 kg to actual inventory/caravan capacity, in addition to the hauling-capacity offset.",2200);
        }
    }
    [HarmonyPatch(typeof(MassUtility),nameof(MassUtility.Capacity),new[]{typeof(Pawn),typeof(StringBuilder)})]
    public static class EverydayInventoryCapacity199
    {
        static void Postfix([HarmonyArgument(0)]Pawn pawn,[HarmonyArgument(1)]StringBuilder explanation,ref float __result)
        {if(EverydayGear192.Wearing(pawn,"NS_TacticalVest")){__result+=10f;explanation?.AppendLine(NinjaUpdates194.Zh?"忍者战术马甲：+10 kg":"Ninja tactical vest: +10 kg");}}
    }
}
