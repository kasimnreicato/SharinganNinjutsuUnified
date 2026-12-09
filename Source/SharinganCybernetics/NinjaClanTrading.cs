using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace SharinganCybernetics
{
    public static class NinjaClanTradeService
    {
        private static readonly HashSet<Pawn> buying = new HashSet<Pawn>();
        public static List<Thing> Stock(Pawn trader)
        {
            NinjaClanProfile clan = NinjaClanRules.ForFaction(trader?.Faction);
            if (clan == null || trader?.trader == null) return new List<Thing>();
            return trader.trader.Goods.Where(t => t != null && !t.Destroyed && t.stackCount > 0 &&
                NinjaClanRules.IsMerchandise(clan, t.def)).Distinct().OrderBy(t => t.def.label).ThenBy(t => t.thingIDNumber).ToList();
        }
        public static bool Available(Pawn trader, Map map) => NinjaClanRules.IsClanTrader(trader) && map != null &&
            trader.Spawned && trader.Map == map && !trader.Dead && !trader.Downed && !trader.HostileTo(Faction.OfPlayer) &&
            trader.trader.traderKind!=null&&trader.mindState?.wantsToTradeWithColony==true&&
            !trader.mindState.traderDismissed&&!trader.InMentalState&&trader.CanCasuallyInteractNow()&&Stock(trader).Count>0;

        public static Pawn ResolveTrader(Pawn clicked)
        {
            if(clicked?.Spawned!=true||!NinjaClanRules.IsClanFaction(clicked.Faction))return null;
            if(clicked.trader?.traderKind!=null)return clicked;
            var lord=clicked.GetLord();
            if(!(lord?.LordJob is LordJob_TradeWithColony))return null;
            return lord.ownedPawns.FirstOrDefault(p=>p?.trader?.traderKind!=null&&p.Faction==clicked.Faction&&p.Map==clicked.Map&&!p.Dead);
        }
        // Compatibility entry point retained for old callers; vanilla supplies the single trade command.
        public static FloatMenuOption TradeOption(Pawn buyer,Pawn clicked)=>null;

        public static bool TryBuy(Pawn trader, Map map, IntVec3 near, Thing stock, int quantity = 1)
        {
            if (trader == null || !buying.Add(trader)) return false;
            try { return Buy(trader, map, near, stock, quantity); }
            finally { buying.Remove(trader); }
        }
        private static bool Buy(Pawn trader, Map map, IntVec3 near, Thing stock, int quantity)
        {
            if (!Available(trader, map) || stock == null || stock.Destroyed || quantity <= 0 || quantity > stock.stackCount ||
                !Stock(trader).Contains(stock)) return false;
            ThingOwner owner = stock.holdingOwner;
            long total = (long)NinjaClanRules.Price(stock) * quantity;
            if (owner == null || !owner.Contains(stock) || total <= 0 || total > int.MaxValue ||
                RyoEconomy.CountAvailable(map) < total) return Reject("SC_ClanNotEnoughRyo", total.ToString());
            if (!TryDeliveryCell(map, near, stock.def, out IntVec3 cell)) return Reject("SC_ClanNoDeliveryCell");
            Thing bought = null;
            try
            {
                // Transfer the actual caravan goods. No regenerated stock, global silver conversion or
                // private inventory is involved; carrier inventory and native saves remain authoritative.
                bought = stock.SplitOff(quantity);
                GenSpawn.Spawn(bought, cell, map, WipeMode.Vanish);
                if (!bought.Spawned || bought.Destroyed || bought.Map != map) throw new InvalidOperationException("Clan goods placement failed");
                bought.SetForbidden(false, false);
                if (!RyoEconomy.TrySpend(map, (int)total))
                {
                    ReturnGoods(bought, owner);
                    return Reject("SC_ClanNotEnoughRyo", total.ToString());
                }
                return true;
            }
            catch (Exception error)
            {
                if (bought != null && !bought.Destroyed) ReturnGoods(bought, owner);
                Log.Warning("[SharinganCybernetics] Clan purchase rolled back: " + error.Message);
                return Reject("SC_ClanNoDeliveryCell");
            }
        }
        private static void ReturnGoods(Thing item, ThingOwner owner)
        {
            if (item.Spawned) item.DeSpawn();
            item.holdingOwner?.Remove(item);
            if (!owner.TryAdd(item, false))
                Log.Error("[SharinganCybernetics] Could not return uncharged clan goods to the original carrier.");
        }
        public static bool TryDeliveryCell(Map map, IntVec3 near, ThingDef def, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (map == null || def == null || !near.InBounds(map) || map.mapPawns == null) return false;
            List<Pawn> handlers = map.mapPawns.FreeColonistsSpawned.Where(p => !p.Dead && !p.Downed &&
                p.Faction == Faction.OfPlayer && !p.InMentalState).ToList();
            foreach (IntVec3 candidate in GenRadial.RadialCellsAround(near, 12f, true))
            {
                if (!candidate.InBounds(map) || !candidate.Standable(map) || candidate.Fogged(map) ||
                    candidate.GetEdifice(map) != null || candidate.GetFirstPawn(map) != null || candidate.GetItemCount(map) != 0 ||
                    candidate.GetFirstThing(map, ThingDefOf.Fire) != null || !GenSpawn.CanSpawnAt(def, candidate, map) ||
                    candidate.GetThingList(map).Any(t => t.def.preventDroppingThingsOn || GenSpawn.SpawningWipes(def, t.def)) ||
                    !handlers.Any(p => p.CanReach(candidate, PathEndMode.OnCell, Danger.Some))) continue;
                cell = candidate; return true;
            }
            return false;
        }
        private static bool Reject(string key, params NamedArgument[] args)
        {
            Messages.Message(key.Translate(args), MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }

    public sealed class Dialog_NinjaClanTrade : Window
    {
        private readonly Pawn trader;
        private readonly Map map;
        private readonly IntVec3 delivery;
        private Vector2 scroll;
        private sealed class Quantity { public int count=1;public string buffer="1"; }
        private readonly Dictionary<int,Quantity> amounts=new Dictionary<int,Quantity>();
        public override Vector2 InitialSize => new Vector2(760f, 630f);
        public Dialog_NinjaClanTrade(Pawn trader, Map map, IntVec3 delivery)
        {
            this.trader = trader; this.map = map; this.delivery = delivery;
            forcePause = true; absorbInputAroundWindow = true; doCloseX = true; doCloseButton = true;
        }
        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, inRect.width - 40, 38), "SC_ClanTradeTitle".Translate(trader?.LabelShortCap ?? ""));
            Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0, 42, inRect.width, 30), "SC_ClanRyoBalance".Translate(RyoEconomy.CountAvailable(map)));
            Widgets.Label(new Rect(0, 74, inRect.width, 52), "SC_ClanTradeHelp".Translate());
            if (!NinjaClanTradeService.Available(trader, map))
            { Widgets.Label(new Rect(0, 140, inRect.width, 60), "SC_ClanTraderUnavailable".Translate()); return; }
            List<Thing> stock = NinjaClanTradeService.Stock(trader);
            if (stock.Count == 0) { Widgets.Label(new Rect(0, 140, inRect.width, 50), "SC_ClanSoldOut".Translate()); return; }
            Rect outer = new Rect(0, 134, inRect.width, inRect.height - 185);
            Rect view = new Rect(0, 0, outer.width - 20, stock.Count * 58f);
            Widgets.BeginScrollView(outer, ref scroll, view);
            for (int i = 0; i < stock.Count; i++)
            {
                Thing item = stock[i];
                float y = i * 58f;
                if ((i & 1) == 0) Widgets.DrawHighlight(new Rect(0, y, view.width, 56));
                Widgets.ThingIcon(new Rect(4,y+5,44,44),item);
                NinjutsuSystem.NinjaTooltip167.Region(new Rect(4,y,view.width-245,56),item.DescriptionDetailed);
                Widgets.Label(new Rect(54, y + 5, view.width - 350, 48), item.LabelCap + "  ×" + item.stackCount);
                if(!amounts.TryGetValue(item.thingIDNumber,out Quantity amount))
                { amount=new Quantity();amounts[item.thingIDNumber]=amount; }
                amount.count=Math.Max(1,Math.Min(amount.count,item.stackCount));
                if(item.stackCount>1)
                    Widgets.TextFieldNumeric(new Rect(view.width-286,y+13,70,30),ref amount.count,ref amount.buffer,1,item.stackCount);
                else Widgets.Label(new Rect(view.width-275,y+14,60,30),"×1");
                long total=(long)NinjaClanRules.Price(item)*amount.count;
                Widgets.Label(new Rect(view.width - 207, y + 14, 105, 32), "SC_ClanPrice".Translate(total.ToString()));
                bool previous = GUI.enabled;
                GUI.enabled = previous && total<=int.MaxValue && RyoEconomy.CountAvailable(map) >= total;
                if (Widgets.ButtonText(new Rect(view.width - 98, y + 9, 90, 36), "SC_ClanBuy".Translate()))
                    NinjaClanTradeService.TryBuy(trader, map, delivery, item,amount.count);
                GUI.enabled = previous;
            }
            Widgets.EndScrollView();
        }
    }

    // Native Dialog_Trade now remains open and settles in clan currency.
    public static class NinjaClanNativeTradePatch
    {public static bool Prefix(WindowStack __instance,Window window)=>true;}
    public sealed class JobDriver_TradeWithNinjaClan:JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            this.FailOn(()=>!NinjaClanTradeService.Available(job.targetA.Pawn,pawn.Map)||!pawn.IsColonistPlayerControlled);
            yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
            yield return Toils_General.Do(()=>
            {
                var trader=job.targetA.Pawn;
                if(NinjaClanTradeService.Available(trader,pawn.Map))
                    NinjaNativeTrade.Open(pawn,trader);
            });
        }
    }
#if RIMWORLD_1_7
    public sealed class FloatMenuOptionProvider_NinjaClanTrade:FloatMenuOptionProvider
    {
        protected override bool Drafted=>true;
        protected override bool Undrafted=>true;
        protected override bool Multiselect=>false;
        public override IEnumerable<FloatMenuOption> GetOptionsFor(Pawn clickedPawn,FloatMenuContext context)
        {
            yield break;
        }
    }
#else
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetFloatMenuOptions))]
    public static class NinjaClanTradePawnMenu
    {
        public static void Postfix(Pawn __instance,Pawn selPawn,ref IEnumerable<FloatMenuOption> __result)
        {
            // Vanilla trade is the only menu entry.
        }
    }
#endif

}



