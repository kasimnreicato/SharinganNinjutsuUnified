using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using HarmonyLib;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class RyoStackRules
    {
        public const int StackLimit = 2000;
        public static int Stage(int count) => count <= 1 ? 0 : count < 200 ? 1 : count < 600 ? 2 : count < 1400 ? 3 : 4;
    }

    public sealed class Graphic_RyoStack : Graphic_StackCount
    {
        public override Material MatSingle => subGraphics != null && subGraphics.Length > 0 ? subGraphics[0].MatSingle : BaseContent.BadGraphic.MatSingle;
        public override Graphic GetColoredVersion(Shader shader, Color color, Color colorTwo) => GraphicDatabase.Get<Graphic_RyoStack>(path, shader, drawSize, color, colorTwo, data);
        public override Graphic SubGraphicFor(Thing thing)
        {
            if (subGraphics == null || subGraphics.Length == 0) return BaseContent.BadGraphic;
            return subGraphics[Math.Min(subGraphics.Length - 1, RyoStackRules.Stage(thing?.stackCount ?? 1))];
        }
    }

    // Native inventory icons extract the graphic before drawing without a Thing argument.
    [HarmonyPatch(typeof(GraphicUtility), nameof(GraphicUtility.ExtractInnerGraphicFor))]
    public static class RyoStackIconPatch
    {
        public static void Postfix(Graphic __0, Thing __1, ref Graphic __result)
        {
            if (__0 is Graphic_RyoStack stack && __1?.def?.defName == "SC_Ryo")
                __result = stack.SubGraphicFor(__1);
        }
    }
    // Counts and consumes reachable map goods plus items held in supported online digital networks.
    public static class RyoEconomy
    {
        public static ThingDef Currency => DefDatabase<ThingDef>.GetNamedSilentFail("SC_Ryo");
        public static List<Thing> AvailableItems(Map map, ThingDef def)
        {
            if (map == null || def == null) return new List<Thing>();
            var found = new HashSet<Thing>();
            List<Pawn> handlers = map.mapPawns?.FreeColonistsSpawned
                .Where(p => !p.Dead && !p.Downed && p.Faction == Faction.OfPlayer && !p.InMentalState).ToList() ?? new List<Pawn>();
            if (handlers.Count > 0)
                foreach (Thing thing in map.listerThings.ThingsOfDef(def).Where(t => t.Spawned && !t.Destroyed && t.stackCount > 0 &&
                    !t.IsForbidden(Faction.OfPlayer) && !t.Position.Fogged(map) && !t.IsBurning() &&
                    handlers.Any(p => p.CanReach(t, PathEndMode.Touch, Danger.Some)))) found.Add(thing);
            foreach (Thing thing in OptionalStorageBridge.AEItems(map, def)) found.Add(thing);
            foreach (object network in OptionalStorageBridge.MatterNetworks(map))
                foreach (Thing thing in OptionalStorageBridge.MatterItems(network, def)) found.Add(thing);
            return found.OrderBy(t => t.thingIDNumber).ToList();
        }
        public static int CountAvailable(Map map) => CountAvailable(map, Currency);
        public static int CountAvailable(Map map, ThingDef def)
        {
            long count = 0;
            foreach (Thing thing in AvailableItems(map, def)) count += thing.stackCount;
            return (int)Math.Min(int.MaxValue, count);
        }
        public static bool TrySpend(Map map, int amount) => TryConsume(map, Currency, amount);
        public static bool TryConsume(Map map, ThingDef def, int amount)
        {
            if (amount < 0 || map == null || def == null) return false;
            if (amount == 0) return true;
            if (!TryTakeAvailable(map, def, amount, out List<Thing> taken)) return false;
            foreach (Thing item in taken) if (item != null && !item.Destroyed) item.Destroy(DestroyMode.Vanish);
            return true;
        }

        private sealed class TakenSnapshot
        {
            public Thing item;
            public ThingOwner owner;
            public IntVec3 cell;
        }

        // Removes one combined quantity from the map and digital networks. Extraction is staged so callers
        // can commit by destroying/transferring the returned things, or roll back by placing them safely.
        public static bool TryTakeAvailable(Map map, ThingDef def, int amount, out List<Thing> taken)
        {
            taken = new List<Thing>();
            if (map == null || def == null || amount < 0 || amount > 1000000) return false;
            if (amount == 0) return true;
            if (CountAvailable(map, def) < amount) return false;
            var staged = new List<TakenSnapshot>();
            int left = amount;
            try
            {
                // Ordinary stock and AE-held stock are split directly from their owning container.
                var direct = new HashSet<Thing>();
                List<Pawn> handlers = map.mapPawns?.FreeColonistsSpawned
                    .Where(p => !p.Dead && !p.Downed && p.Faction == Faction.OfPlayer && !p.InMentalState).ToList() ?? new List<Pawn>();
                if (handlers.Count > 0)
                    foreach (Thing thing in map.listerThings.ThingsOfDef(def).Where(t => t.Spawned && !t.Destroyed && t.stackCount > 0 &&
                        !t.IsForbidden(Faction.OfPlayer) && !t.Position.Fogged(map) && !t.IsBurning() &&
                        handlers.Any(p => p.CanReach(t, PathEndMode.Touch, Danger.Some)))) direct.Add(thing);
                foreach (Thing thing in OptionalStorageBridge.AEItems(map, def)) direct.Add(thing);
                foreach (Thing source in direct.OrderBy(t => t.thingIDNumber))
                {
                    int take = Math.Min(left, source.stackCount);
                    if (take <= 0) continue;
                    Thing part = OptionalStorageBridge.SplitAndDetach(source, take, out ThingOwner owner, out IntVec3 cell);
                    if (part == null || part.Destroyed || part.stackCount != take) throw new InvalidOperationException("Inventory split failed.");
                    staged.Add(new TakenSnapshot { item = part, owner = owner, cell = cell });
                    left -= take;
                    if (left == 0) break;
                }
                // Matter Network exposes a supported extraction API; use it instead of mutating its owner directly.
                if (left > 0)
                {
                    foreach (object network in OptionalStorageBridge.MatterNetworks(map))
                    {
                        int available = OptionalStorageBridge.MatterItems(network, def).Sum(t => Math.Max(0, t.stackCount));
                        int take = Math.Min(left, available);
                        if (take <= 0) continue;
                        if (!OptionalStorageBridge.TryTakeMatter(map, network, def, take, out List<Thing> parts))
                            throw new InvalidOperationException("Digital network extraction was rejected.");
                        int actual = parts.Sum(t => t?.stackCount ?? 0);
                        if (actual != take)
                        {
                            foreach (Thing item in parts) staged.Add(new TakenSnapshot { item = item, cell = map.Center });
                            throw new InvalidOperationException("Digital network returned a partial extraction.");
                        }
                        foreach (Thing item in parts) staged.Add(new TakenSnapshot { item = item, cell = map.Center });
                        left -= take;
                        if (left == 0) break;
                    }
                }
                if (left != 0) throw new InvalidOperationException("Inventory changed during extraction.");
                taken = staged.Select(s => s.item).ToList();
                return true;
            }
            catch (Exception error)
            {
                Log.Warning("[NinjutsuSystem] Inventory extraction rolled back: " + error.GetBaseException().Message);
                foreach (TakenSnapshot snapshot in staged)
                    OptionalStorageBridge.RestoreToMap(snapshot.item, snapshot.owner, snapshot.cell, map);
                return false;
            }
        }

        private static void RestoreTaken(Map map, IEnumerable<Thing> things)
        {
            if (map == null || things == null) return;
            foreach (Thing item in things)
                OptionalStorageBridge.RestoreToMap(item, null, map.Center, map);
        }
        public static bool CanDeliver(Map map, IntVec3 near, ThingDef def, int amount) =>
            DeliveryCells(map, near, def, amount) != null;

        private static List<IntVec3> DeliveryCells(Map map, IntVec3 near, ThingDef def, int amount)
        {
            if (map == null || def == null || amount <= 0 || amount > 1000000 || !near.InBounds(map)) return null;
            int stacks = (int)(((long)amount + Math.Max(1, def.stackLimit) - 1) / Math.Max(1, def.stackLimit));
            List<Pawn> handlers = map.mapPawns.FreeColonistsSpawned.Where(p => !p.Dead && !p.Downed && !p.InMentalState).ToList();
            if (handlers.Count == 0) return null;
            var result = new List<IntVec3>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(near, 12f, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.Fogged(map) || cell.GetEdifice(map) != null ||
                    cell.GetFirstPawn(map) != null || cell.GetItemCount(map) > 0 || cell.GetFirstThing(map, ThingDefOf.Fire) != null ||
                    !GenSpawn.CanSpawnAt(def, cell, map) || cell.GetThingList(map).Any(t => t.def.preventDroppingThingsOn || GenSpawn.SpawningWipes(def, t.def)) ||
                    !handlers.Any(p => p.CanReach(cell, PathEndMode.OnCell, Danger.Some))) continue;
                result.Add(cell);
                if (result.Count == stacks) return result;
            }
            return null;
        }
        // Rewards remain separate stacks until payment commits, so a failed payment can remove only this delivery.
        public static bool TryExchange(Map map, IntVec3 near, ThingDef payment, int paymentCount, ThingDef reward, int rewardCount)
        {
            if (payment == null || payment == reward || paymentCount <= 0 || CountAvailable(map, payment) < paymentCount) return false;
            if (!TryDeliverTracked(map, near, reward, rewardCount, out List<Thing> created)) return false;
            if (TryConsume(map, payment, paymentCount)) return true;
            foreach (Thing thing in created) if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
            return false;
        }
        public static bool TryExchangeMany(Map map,IntVec3 near,IEnumerable<BountySupply> requirements,ThingDef reward,int rewardCount)
        {
            if(map==null||requirements==null||reward==null)return false;
            var basket=requirements.ToList();
            if(basket.Count==0||basket.Any(r=>r?.def==null||r.count<=0||r.def==reward))return false;
            var totals=basket.GroupBy(r=>r.def).Select(g=>new { def=g.Key,count=g.Sum(r=>(long)r.count) }).ToList();
            if(totals.Any(r=>r.count>int.MaxValue||CountAvailable(map,r.def)<r.count))return false;
            if(!TryDeliverTracked(map,near,reward,rewardCount,out List<Thing> created))return false;
            var taken=new List<Thing>();
            bool committed=false;
            try
            {
                foreach(var need in totals)
                {
                    if(!TryTakeAvailable(map,need.def,(int)need.count,out List<Thing> parts))throw new InvalidOperationException("Supplies became unavailable.");
                    taken.AddRange(parts);
                }
                committed=true;
            }
            catch(Exception e){Log.Warning("[NinjutsuSystem] Supply basket rolled back: "+e.Message);}
            if(committed){foreach(var item in taken)if(!item.Destroyed)item.Destroy(DestroyMode.Vanish);return true;}
            foreach(Thing item in created)if(!item.Destroyed)item.Destroy(DestroyMode.Vanish);
            RestoreTaken(map,taken);
            return false;
        }
        public static bool TryPackage(Map map,IntVec3 near,IEnumerable<BountySupply> payment,IEnumerable<BountySupply> reward)
        {
            if(map==null||payment==null||reward==null)return false;
            var pay=payment.ToList();var gifts=reward.ToList();
            if(pay.Concat(gifts).Any(x=>x?.def==null||x.count<=0)||gifts.Count==0)return false;
            var totals=pay.GroupBy(x=>x.def).Select(g=>new BountySupply(g.Key,(int)Math.Min(int.MaxValue,g.Sum(x=>(long)x.count)))).ToList();
            if(pay.GroupBy(x=>x.def).Any(g=>g.Sum(x=>(long)x.count)>int.MaxValue))return false;
            // Validate and remove payment before creating gifts, so a newly delivered item cannot pay for itself.
            if(totals.Any(x=>CountAvailable(map,x.def)<x.count))return false;
            var created=new List<Thing>();var taken=new List<Thing>();bool committed=false;
            try
            {
                foreach(var need in totals)
                {
                    if(!TryTakeAvailable(map,need.def,need.count,out List<Thing> parts))throw new InvalidOperationException("Payment unavailable.");
                    taken.AddRange(parts);
                }
                foreach(var gift in gifts.GroupBy(x=>x.def))
                {
                    long count=gift.Sum(x=>(long)x.count);if(count>1000000)throw new InvalidOperationException("Reward count invalid.");
                    if(!TryDeliverTracked(map,near,gift.Key,(int)count,out var batch))throw new InvalidOperationException("No reward delivery space.");
                    created.AddRange(batch);
                }
                committed=true;
            }
            catch(Exception e){Log.Warning("[NinjutsuSystem] Mixed reward rollback: "+e.Message);}
            if(committed){foreach(var item in taken)if(!item.Destroyed)item.Destroy(DestroyMode.Vanish);return true;}
            foreach(var t in created)if(!t.Destroyed)t.Destroy(DestroyMode.Vanish);
            RestoreTaken(map,taken);
            return false;
        }
        public static bool TryDeliver(Map map, IntVec3 near, ThingDef def, int amount) =>
            TryDeliverTracked(map, near, def, amount, out _);
        private static bool TryDeliverTracked(Map map, IntVec3 near, ThingDef def, int amount, out List<Thing> created)
        {
            created = new List<Thing>();
            List<IntVec3> cells = DeliveryCells(map, near, def, amount);
            if (cells == null) return false;
            try
            {
                int left = amount;
                foreach (IntVec3 cell in cells)
                {
                    Thing thing = ThingMaker.MakeThing(def);
                    created.Add(thing);
                    thing.stackCount = Math.Min(left, Math.Max(1, def.stackLimit));
                    left -= thing.stackCount;
                    GenSpawn.Spawn(thing, cell, map, WipeMode.Vanish);
                    if (!thing.Spawned || thing.Destroyed) throw new InvalidOperationException("Reward placement failed");
                    thing.SetForbidden(false, false);
                }
                return left == 0;
            }
            catch (Exception error)
            {
                foreach (Thing thing in created) if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
                Log.Warning("[NinjutsuSystem] Rolled back bounty delivery: " + error.Message);
                return false;
            }
        }
    }
}




