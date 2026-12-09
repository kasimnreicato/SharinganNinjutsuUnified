using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public static class NinjaShopRules
    {
        public static readonly Dictionary<string,int> Prices=new Dictionary<string,int>
        {
            {"NS_Kunai",210},{"NS_Shuriken",390},{"NS_FumaShuriken",670},{"NS_NinjaSword",590},
            {"NS_Tachi",1220},{"NS_ExecutionerBlade",4060},{"NS_Samehada",5120},{"NS_Kusanagi",8950},
            {"NS_SmokeBomb",35},{"NS_FlashBomb",55},{"NS_ExplosiveTag",85}
        };
        public static int FixedPrice(ThingDef def)=>def!=null&&Prices.TryGetValue(def.defName,out int price)?price:0;
        public static BountyFactionProgress Progress(Faction faction)=>faction==null?null:GameComponent_NinjaBounties.Current?.Progress(faction.def.defName);
        public static int CompletedRank(Faction faction)
        {
            var p=Progress(faction);
            int old=GameComponent_NinjaBounties.Current?.contracts.Where(c=>c?.state==BountyState.Claimed&&c.offer?.clan==faction?.def?.defName)
                .Select(c=>c.offer.rank).DefaultIfEmpty(-1).Max()??-1;
            return Math.Max(p?.highestCompletedRank??-1,old);
        }
        public static int Tier(Faction faction)
        {
            var p=Progress(faction);
            int goodwill=faction==null?0:faction.Hidden?0:faction.GoodwillWith(Faction.OfPlayer);
            int reputation=Math.Max(goodwill,(p?.trust??0)*3);
            int tier=reputation>=80?4:reputation>=60?3:reputation>=40?2:reputation>=20?1:0;
            return Math.Max(tier,CompletedRank(faction));
        }
        public static bool Unlocked(ThingDef def,Faction faction)
        {
            string id=def?.defName;
            if(id=="NS_SmokeBomb")return (Progress(faction)?.completed??0)>0||CompletedRank(faction)>=0;
            if(id=="NS_FlashBomb"||id=="NS_ExplosiveTag")return CompletedRank(faction)>=1;
            int required=id=="NS_FumaShuriken"?1:id=="NS_ExecutionerBlade"?2:id=="NS_Samehada"?3:id=="NS_Kusanagi"?4:0;
            return Tier(faction)>=required;
        }
        public static float StockChance(ThingDef def)=>def?.defName=="NS_Samehada"?.25f:def?.defName=="NS_Kusanagi"?.15f:1f;
        public static bool StockVisible(Thing thing,Faction faction)
        {
            if(thing==null)return false;
            if(!Unlocked(thing.def,faction))return false;
            var sealedItem=thing.TryGetComp<CompSummoningBook>()?.Item;
            return sealedItem==null||Unlocked(sealedItem.def,faction);
        }
    }
    public static class NinjaNativeTrade
    {
        private static readonly AccessTools.FieldRef<Pawn_TraderTracker,Pawn> Owner=AccessTools.FieldRefAccess<Pawn_TraderTracker,Pawn>("pawn");
        public static Faction TrackerFaction(Pawn_TraderTracker tracker)=>tracker==null?null:Owner(tracker)?.Faction;
        public static bool Active=>NinjaClanRules.IsClanFaction(TradeSession.trader?.Faction);
        public static ThingDef Currency()=>Active?RyoEconomy.Currency??ThingDefOf.Silver:ThingDefOf.Silver;
        public static float BuyPrice(Thing item,float nativeSilverPrice)
        {if(item?.def==ThingDefOf.Silver)return 1.8f;int fixedPrice=NinjaShopRules.FixedPrice(item?.def);return (fixedPrice>0?fixedPrice:nativeSilverPrice*1.8f)*NinjaResearch156.BuyFactor();}
        public static float SellPrice(Thing item,float nativeSilverPrice)
        {if(item?.def==ThingDefOf.Silver)return 1.8f;int fixedPrice=NinjaShopRules.FixedPrice(item?.def);return fixedPrice>0?Math.Min(nativeSilverPrice*1.8f,fixedPrice*.6f):nativeSilverPrice*1.8f;}
        public static void Open(Pawn buyer,Pawn trader)
        {if(buyer?.Spawned==true&&trader?.trader?.CanTradeNow==true)Find.WindowStack.Add(new Dialog_Trade(buyer,trader));}
    }
    // Only the current clan trade replaces the native silver identity; other trades keep silver.
    [HarmonyPatch]
    public static class NinjaNativeCurrencyPatch
    {
        public static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.PropertyGetter(typeof(TradeDeal),nameof(TradeDeal.CurrencyTradeable));
            yield return AccessTools.Method(typeof(TradeDeal),"AddAllTradeables");
        }
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var silver=AccessTools.Field(typeof(ThingDefOf),nameof(ThingDefOf.Silver));
            var currency=AccessTools.Method(typeof(NinjaNativeTrade),nameof(NinjaNativeTrade.Currency));
            foreach(var instruction in instructions)
            {
                if(instruction.LoadsField(silver)){instruction.opcode=OpCodes.Call;instruction.operand=currency;}
                yield return instruction;
            }
        }
    }
    [HarmonyPatch(typeof(Tradeable),nameof(Tradeable.IsCurrency),MethodType.Getter)]
    public static class NinjaNativeIsCurrency
    {
        public static bool Prefix(Tradeable __instance,ref bool __result)
        {if(!NinjaNativeTrade.Active)return true;__result=__instance.ThingDef==RyoEconomy.Currency;return false;}
    }
    [HarmonyPatch(typeof(Tradeable),nameof(Tradeable.GetPriceFor))]
    public static class NinjaNativePrice
    {
        public static bool Prefix(Tradeable __instance,TradeAction action,ref float __result)
        {
            if(!NinjaNativeTrade.Active)return true;
            if(__instance.ThingDef==RyoEconomy.Currency){__result=1;return false;}
            if(__instance.ThingDef==ThingDefOf.Silver){__result=1.8f;return false;}
            int price=NinjaShopRules.FixedPrice(__instance.ThingDef);
            if(action==TradeAction.PlayerBuys&&price>0){__result=price*NinjaResearch156.BuyFactor();return false;}
            return true;
        }
        public static void Postfix(Tradeable __instance,TradeAction action,ref float __result)
        {
            if(!NinjaNativeTrade.Active||__instance.ThingDef==RyoEconomy.Currency||__instance.ThingDef==ThingDefOf.Silver)return;
            if(action==TradeAction.PlayerBuys&&NinjaShopRules.FixedPrice(__instance.ThingDef)>0)return;
            __result=action==TradeAction.PlayerBuys?NinjaNativeTrade.BuyPrice(__instance.AnyThing,__result):NinjaNativeTrade.SellPrice(__instance.AnyThing,__result);
        }
    }
    [HarmonyPatch(typeof(Tradeable),nameof(Tradeable.GetPriceTooltip))]
    public static class NinjaNativePriceTooltip
    {
        public static void Postfix(Tradeable __instance,TradeAction action,ref string __result)
        {
            if(!NinjaNativeTrade.Active||__instance.IsCurrency)return;
            if(__instance.ThingDef==ThingDefOf.Silver){__result="NT_CurrencyExchange".Translate();return;}
            __result=(NinjaShopRules.FixedPrice(__instance.ThingDef)>0?"NT_FixedPrice":"NT_ConvertedPrice").Translate(__instance.GetPriceFor(action).ToString("0.##"));
        }
    }
    // Silver exchanges in exact 5:9 lots, including arrows, text edits and bulk transfers.
    public static class NinjaExchange
    {
        public static bool Applies(Transferable t)=>NinjaNativeTrade.Active&&t is Tradeable trade&&trade.ThingDef==ThingDefOf.Silver;
        public static int Lot(int value)=>value/5*5;
        public static int Step(int value)=>value==1?5:value==-1?-5:Lot(value);
    }
    [HarmonyPatch(typeof(Tradeable),nameof(Tradeable.CountToTransfer),MethodType.Setter)]
    public static class NinjaExchangeAmount
    {public static void Prefix(Tradeable __instance,ref int __0){if(NinjaExchange.Applies(__instance))__0=NinjaExchange.Lot(__0);}}
    [HarmonyPatch(typeof(Transferable),nameof(Transferable.AdjustBy))]
    public static class NinjaExchangeStep
    {public static void Prefix(Transferable __instance,ref int __0){if(NinjaExchange.Applies(__instance))__0=NinjaExchange.Step(__0);}}
    [HarmonyPatch(typeof(Transferable),nameof(Transferable.CanAdjustBy))]
    public static class NinjaExchangeCanStep
    {public static void Prefix(Transferable __instance,ref int __0){if(NinjaExchange.Applies(__instance))__0=NinjaExchange.Step(__0);}}
    [HarmonyPatch(typeof(TraderKindDef),nameof(TraderKindDef.WillTrade))]
    public static class NinjaNativeWillTrade
    {
        public static bool Prefix(TraderKindDef __instance,ThingDef __0,ref bool __result)
        {
            bool ninja=NinjaClanRules.All.Any(p=>p.TraderDef==__instance.defName);
            if(__0?.defName=="SC_Ryo"){__result=ninja;return false;}
            if(__0!=ThingDefOf.Silver||!ninja)return true;
            __result=true;return false;
        }
    }
    [HarmonyPatch(typeof(TradeUtility),nameof(TradeUtility.PlayerSellableNow))]
    public static class NinjaNativeSellableRyo
    {
        public static bool Prefix(Thing t,ITrader trader,ref bool __result)
        {
            if(t?.def?.defName!="SC_Ryo")return true;
            __result=NinjaClanRules.IsClanFaction(trader?.Faction)&&!t.Destroyed&&t.stackCount>0;return false;
        }
    }
    [HarmonyPatch(typeof(Pawn_TraderTracker),nameof(Pawn_TraderTracker.ColonyThingsWillingToBuy))]
    public static class NinjaNativeColonyCoins
    {
        public static void Postfix(Pawn_TraderTracker __instance,Pawn playerNegotiator,ref IEnumerable<Thing> __result)
        {
            if(!NinjaClanRules.IsClanFaction(NinjaNativeTrade.TrackerFaction(__instance))||playerNegotiator?.Map==null)return;
            var coins=RyoEconomy.AvailableItems(playerNegotiator.Map,RyoEconomy.Currency);
            // Both exchange currencies must be offered under the same physical
            // availability rules. Vanilla only lists home/storage-cell silver;
            // the old extra collection applied to coins alone.
            var silver=RyoEconomy.AvailableItems(playerNegotiator.Map,ThingDefOf.Silver);
            __result=__result.Where(t=>t!=null&&
                (t.def!=RyoEconomy.Currency||coins.Contains(t))&&
                (t.def!=ThingDefOf.Silver||!t.Spawned||silver.Contains(t)))
                .Concat(coins).Concat(silver).Distinct();
        }
    }
    [HarmonyPatch(typeof(Pawn_TraderTracker),nameof(Pawn_TraderTracker.Goods),MethodType.Getter)]
    public static class NinjaNativeStockGate
    {
        public static void Postfix(Pawn_TraderTracker __instance,ref IEnumerable<Thing> __result)
        {if(NinjaClanRules.IsClanFaction(NinjaNativeTrade.TrackerFaction(__instance)))__result=__result.Where(t=>NinjaShopRules.StockVisible(t,NinjaNativeTrade.TrackerFaction(__instance)));}
    }
}
