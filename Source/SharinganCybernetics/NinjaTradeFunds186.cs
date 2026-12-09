using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace SharinganCybernetics
{
    // Saved inside the original trader tracker. A one-time compatibility repair
    // supplies missing exchange cash, never a balance that refills on reopening.
    public static class NinjaTradeFunds186
    {
        private sealed class State { public bool initialized; public bool busy; }
        private static readonly ConditionalWeakTable<Pawn_TraderTracker,State> states =
            new ConditionalWeakTable<Pawn_TraderTracker,State>();
        private static State For(Pawn_TraderTracker tracker) => states.GetValue(tracker, _ => new State());
        public static bool Initialized(Pawn trader) => trader?.trader != null && For(trader.trader).initialized;

        public static void Expose(Pawn_TraderTracker tracker)
        {
            State state=For(tracker);
            Scribe_Values.Look(ref state.initialized,"ninjaExchangeFunds186",false);
        }

        public static bool Ensure(Pawn trader)
        {
            if(trader?.trader?.traderKind==null || !trader.Spawned || trader.Dead || trader.IsPrisoner ||
                trader.Faction==Faction.OfPlayer || !NinjaClanRules.IsClanFaction(trader.Faction) ||
                trader.HostileTo(Faction.OfPlayer)) return false;
            State state=For(trader.trader);
            if(state.initialized) return true;
            if(state.busy) return false;
            ThingDef ryo=RyoEconomy.Currency;
            if(ryo==null) return false;
            var goods=trader.trader.Goods.Where(t=>t!=null&&!t.Destroyed&&t.stackCount>0).ToList();
            int coins=goods.Any(t=>t.def==ryo)?0:Rand.RangeInclusive(1500,5000);
            int silver=goods.Any(t=>t.def==ThingDefOf.Silver)?0:Rand.RangeInclusive(1500,3000);
            if(coins==0&&silver==0) {state.initialized=true;return true;}

            Lord lord=trader.GetLord();
            // Native caravan Goods ignores the merchant's own inventory when a
            // trading lord exists, so use a real carrier in that case.
            Pawn recipient=lord?.LordJob is LordJob_TradeWithColony
                ?lord.ownedPawns.FirstOrDefault(p=>p!=null&&!p.Dead&&p.inventory!=null&&
                    p.GetTraderCaravanRole()==TraderCaravanRole.Carrier)
                :trader;
            if(recipient?.inventory?.innerContainer==null) return false;
            var created=new List<Thing>();
            state.busy=true;
            try
            {
                Add(ryo,coins,recipient.inventory.innerContainer,created);
                Add(ThingDefOf.Silver,silver,recipient.inventory.innerContainer,created);
                var visible=trader.trader.Goods.ToList();
                if(!created.All(visible.Contains)) throw new InvalidOperationException("Exchange cash is not in native caravan goods");
                state.initialized=true;
                return true;
            }
            catch(Exception error)
            {
                // No merging during insertion: rollback can remove precisely
                // these new stacks without touching existing caravan goods.
                foreach(Thing item in created)
                {
                    if(item.Destroyed) continue;
                    item.holdingOwner?.Remove(item);
                    item.Destroy(DestroyMode.Vanish);
                }
                Log.Warning("[SharinganCybernetics] Exchange cash repair rolled back: "+error.Message);
                return false;
            }
            finally {state.busy=false;}
        }

        private static void Add(ThingDef def,int count,ThingOwner owner,List<Thing> created)
        {
            while(count>0)
            {
                Thing item=ThingMaker.MakeThing(def);
                item.stackCount=Math.Min(count,Math.Max(1,def.stackLimit));
                int amount=item.stackCount;
                created.Add(item);
                if(!owner.TryAdd(item,false)) throw new InvalidOperationException("Cannot insert exchange cash into carrier inventory");
                count-=amount;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn_TraderTracker),nameof(Pawn_TraderTracker.ExposeData))]
    internal static class NinjaTradeFundsSave186
    {
        private static void Postfix(Pawn_TraderTracker __instance) => NinjaTradeFunds186.Expose(__instance);
    }

    [HarmonyPatch(typeof(TradeSession),nameof(TradeSession.SetupWith))]
    internal static class NinjaTradeFundsSetup186
    {
        private static void Prefix(ITrader __0)
        {
            if(__0 is Pawn pawn) NinjaTradeFunds186.Ensure(pawn);
        }
    }
}
