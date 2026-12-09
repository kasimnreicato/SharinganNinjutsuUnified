using System;
using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace SharinganCybernetics
{
    public static class NinjaMerchandise
    {
        private static readonly Dictionary<string,string[]> Goods=new Dictionary<string,string[]>
        {
            {"Uchiha",new[]{"NS_Shuriken","NS_Kunai","NS_NinjaSword","NS_ExplosiveTag","Steel","ComponentIndustrial"}},
            {"Uzumaki",new[]{"NS_Kunai","NS_SmokeBomb","NS_ChakraBlade","NS_ExplosiveTag"}},
            {"Senju",new[]{"NS_NinjaSword","NS_Kunai","MedicineHerbal","MedicineIndustrial"}},
            {"Hyuga",new[]{"NS_Kunai","MedicineIndustrial"}},
            {"Kamakura",new[]{"NS_Shuriken","NS_Kunai","NS_FumaShuriken","NS_ExplosiveTag","NS_SmokeBomb","NS_FlashBomb","Steel","WoodLog","Cloth","ComponentIndustrial","Chemfuel","MealSurvivalPack"}},
            {"Shiomi",new[]{"NS_Kunai","NS_NinjaSword","NS_Samehada","NS_SmokeBomb"}},
            {"Tsubaki",new[]{"MedicineHerbal","MedicineIndustrial","MedicineUltratech","Cloth","NS_SmokeBomb","Rice","Pemmican","MealSurvivalPack","WoodLog"}},
            {"Kazamaki",new[]{"NS_FumaShuriken","NS_Shuriken","NS_ExplosiveTag","NS_SmokeBomb","NS_FlashBomb"}},
            {"Toishi",new[]{"NS_Kunai","NS_NinjaSword","NS_NinjaTanto","NS_Tachi","NS_ExecutionerBlade","NS_ChakraBlade","NS_Kusanagi","Steel","Plasteel","Uranium","Gold","Silver","ComponentIndustrial","ComponentSpacer"}}
        };
        public static string[] ForClan(string id)
        {
            var goods=id!=null&&Goods.TryGetValue(id,out var own)?own:Array.Empty<string>();
            return goods.Concat(NinjaShopRules.Prices.Keys).Concat(FoodForClan(id)).Concat(EverydayGear192.Goods).Select(n=>n=="Rice"&&DefDatabase<ThingDef>.GetNamedSilentFail("Rice")==null&&DefDatabase<ThingDef>.GetNamedSilentFail("RawRice")!=null?"RawRice":n).Distinct().ToArray();
        }
        public static string[] FoodForClan(string id)
        {
            switch(id)
            {
                case "Uchiha":return new[]{"NS_RamenMiso","NS_Dango","NS_Onigiri"};
                case "Uzumaki":return new[]{"NS_RamenMiso","NS_RamenTonkotsu","NS_RamenShoyu","NS_Daifuku"};
                case "Senju":return new[]{"NS_RedBeanSoup","NS_RedBeanCake","NS_Onigiri"};
                case "Kamakura":return new[]{"NS_Onigiri","NS_Dango"};
                case "Shiomi":return new[]{"NS_RamenSeafood","NS_RamenShoyu","NS_Onigiri"};
                case "Tsubaki":return new[]{"NS_Dango","NS_Onigiri","NS_Daifuku","NS_RedBeanSoup","NS_RedBeanCake"};
                case "Kazamaki":return new[]{"NS_RamenMiso","NS_Onigiri"};
                case "Toishi":return new[]{"NS_RamenTonkotsu","NS_RamenShoyu","NS_Daifuku"};
                default:return Array.Empty<string>();
            }
        }
        public static bool EligibleSealedDef(ThingDef def)
        {
            if(def==null||def.category!=ThingCategory.Item||!def.PlayerAcquirable||!def.destroyable||def.destroyOnDrop||
                (!def.IsWeapon&&!def.IsApparel)||def.BaseMarketValue<=0||def.BaseMarketValue>20000||
                def.tradeability==Tradeability.None||def.thingClass==null||!typeof(ThingWithComps).IsAssignableFrom(def.thingClass))return false;
            return def.IsApparel||def.equipmentType==EquipmentType.Primary;
        }
        public static Thing MakeEquipment(ThingDef def)
        {
            if(def==null)return null;
            ThingDef stuff=def.MadeFromStuff?GenStuff.DefaultStuffFor(def):null;
            if(def.MadeFromStuff&&stuff==null)return null;
            Thing item=ThingMaker.MakeThing(def,stuff);
            item.TryGetComp<CompQuality>()?.SetQuality(NinjaShopRules.FixedPrice(def)>0?QualityCategory.Normal:(QualityCategory)Rand.RangeInclusive(1,4),ArtGenerationContext.Outsider);
            return item;
        }
        public static Thing MakeBook(ThingDef equipment)
        {
            ThingDef bookDef=DefDatabase<ThingDef>.GetNamedSilentFail("NS_SummoningBook");
            if(bookDef==null||!EligibleSealedDef(equipment))return null;
            Thing item=null,book=null;
            try
            {
                item=MakeEquipment(equipment);if(item==null)return null;
                book=ThingMaker.MakeThing(bookDef);
                if(book.TryGetComp<CompSummoningBook>()?.Seal(item)==true)return book;
            }
            catch(Exception e){Log.Warning("[SharinganCybernetics] Skipped incompatible sealed item "+equipment.defName+": "+e.Message);}
            if(item!=null&&!item.Destroyed)item.Destroy(DestroyMode.Vanish);
            if(book!=null&&!book.Destroyed)book.Destroy(DestroyMode.Vanish);
            return null;
        }
    }
    public sealed class StockGenerator_NinjaMerchandise : StockGenerator
    {
        public string clan;
        public override bool HandlesThingDef(ThingDef thingDef)=>thingDef!=null&&
            (thingDef==ThingDefOf.Silver||thingDef.defName=="SC_Ryo"||thingDef.defName=="NS_SummoningBook"||NinjaMerchandise.ForClan(clan).Contains(thingDef.defName));
        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile,Faction faction=null)
        {
            int coins=Rand.RangeInclusive(1500,5000);
            var currency=RyoEconomy.Currency;
            while(currency!=null&&coins>0){var cash=ThingMaker.MakeThing(currency);cash.stackCount=Math.Min(coins,currency.stackLimit);coins-=cash.stackCount;yield return cash;}
            int silver=Rand.RangeInclusive(1500,3000);
            while(silver>0){var cash=ThingMaker.MakeThing(ThingDefOf.Silver);cash.stackCount=Math.Min(silver,ThingDefOf.Silver.stackLimit);silver-=cash.stackCount;yield return cash;}
            foreach(string id in NinjaMerchandise.ForClan(clan).Distinct().Where(id=>id!="Silver"))
            {
                ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail(id);if(def==null||!NinjaShopRules.Unlocked(def,faction)||!Rand.Chance(NinjaShopRules.StockChance(def)))continue;
                int count=id=="NS_SmokeBomb"||id=="NS_FlashBomb"?Rand.RangeInclusive(3,8):def.IsApparel?Rand.RangeInclusive(1,2):EverydayGear192.Own(def)?Rand.RangeInclusive(3,7):def.IsWeapon?Rand.RangeInclusive(1,id=="NS_Samehada"||id=="NS_Kusanagi"?1:3):
                    id=="NS_ExplosiveTag"?Rand.RangeInclusive(4,9):
                    id.StartsWith("NS_Ramen")||new[]{"NS_Dango","NS_Onigiri","NS_Daifuku","NS_RedBeanSoup","NS_RedBeanCake"}.Contains(id)?Rand.RangeInclusive(4,12):
                    id=="Steel"||id=="WoodLog"||id=="Rice"||id=="RawRice"||id=="Cloth"||id=="Silver"?Rand.RangeInclusive(150,600):
                    id=="MedicineUltratech"||id=="ComponentSpacer"?Rand.RangeInclusive(3,8):Rand.RangeInclusive(15,70);
                while(count>0)
                {
                    Thing item=def.IsWeapon||def.IsApparel?NinjaMerchandise.MakeEquipment(def):ThingMaker.MakeThing(def);
                    if(item==null)break;item.stackCount=Math.Min(count,Math.Max(1,def.stackLimit));count-=item.stackCount;yield return item;
                }
            }
            // Every clan has at least one weapon seal and one apparel seal if available.
            // The pool comes from loaded defs, so compatible third-party equipment participates automatically.
            var pool=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>NinjaMerchandise.EligibleSealedDef(d)&&NinjaShopRules.Unlocked(d,faction)&&NinjaShopRules.StockChance(d)>=1f).ToList();
            foreach(bool apparel in new[]{false,true,false,true})
            {
                var candidates=pool.Where(d=>d.IsApparel==apparel).ToList();
                if(candidates.Count==0)continue;
                Thing book=NinjaMerchandise.MakeBook(candidates.RandomElement());if(book!=null)yield return book;
            }
        }
    }
}

