using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class NinjaClanCallRecord : IExposable
    {
        public int mapId;
        public string clan;
        public int lastCallTick;
        public void ExposeData()
        {
            Scribe_Values.Look(ref mapId, "mapId", -1);
            Scribe_Values.Look(ref clan, "clan");
            Scribe_Values.Look(ref lastCallTick, "lastCallTick", -NinjaClanService.CallCooldownTicks);
        }
    }

    // Records prices paid for successful arrivals only. Stock lives in the native caravan inventory.
    public sealed class GameComponent_NinjaClans : GameComponent
    {
        public bool worldPrepared;
        public List<NinjaClanCallRecord> calls = new List<NinjaClanCallRecord>();
        private int migrationAttempts, factionRevision=3;
        private int nextMigrationTick;
        public GameComponent_NinjaClans(Game game) { }
        public override void StartedNewGame() { worldPrepared = false; nextMigrationTick=(Find.TickManager?.TicksGame??0)+60; }
        public override void LoadedGame() { nextMigrationTick = (Find.TickManager?.TicksGame ?? 0) + 60; }
        public override void GameComponentTick()
        {
            if (worldPrepared || migrationAttempts >= 3 || Find.World == null || Find.FactionManager == null ||
                Find.TickManager.TicksGame < nextMigrationTick) return;
            migrationAttempts++;
            nextMigrationTick = Find.TickManager.TicksGame + 2500;
            worldPrepared = NinjaClanService.EnsureMissingFactions();
        }
        public int Remaining(Map map, string clan, int now)
        {
            if (map == null) return 0;
            var record = calls?.FirstOrDefault(r => r != null && r.mapId == map.uniqueID && r.clan == clan);
            return record == null ? 0 : Math.Max(0, NinjaClanService.CallCooldownTicks - Math.Max(0, now - record.lastCallTick));
        }
        public void Record(Map map, string clan, int now)
        {
            calls ??= new List<NinjaClanCallRecord>();
                calls.RemoveAll(r => r == null || r.mapId == map.uniqueID && r.clan == clan);
            calls.Add(new NinjaClanCallRecord { mapId = map.uniqueID, clan = clan, lastCallTick = now });
        }
        public override void ExposeData()
        {
            Scribe_Values.Look(ref worldPrepared, "ninjaClansWorldPrepared");
            Scribe_Values.Look(ref factionRevision,"ninjaClanFactionRevision",0);
            Scribe_Collections.Look(ref calls, "ninjaClanCalls", LookMode.Deep);
            calls ??= new List<NinjaClanCallRecord>();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if(factionRevision<3){worldPrepared=false;factionRevision=3;}
                calls.RemoveAll(r => r == null || NinjaClanRules.ForDef(r.clan) == null || r.mapId < 0);
                calls = calls.GroupBy(r => r.mapId + ":" + r.clan).Select(g => g.OrderByDescending(r => r.lastCallTick).First()).ToList();
            }
        }
    }

    public static class NinjaClanService
    {
        public const int CallPrice = 50;
        public const int CallCooldownTicks = 180000;
        public static bool DefaultFaction(string id)=>id=="SC_UchihaFaction"||id=="SC_UzumakiFaction"||id=="SC_SenjuFaction"||id=="SC_HyugaFaction";
        public static bool HiddenFaction(string id)=>!DefaultFaction(id)&&NinjaClanRules.ForDef(id)!=null;
        public static IEnumerable<Faction> Factions => Find.FactionManager?.AllFactions
            .Where(f => NinjaClanRules.IsClanFaction(f) && !f.defeated) ?? Enumerable.Empty<Faction>();
        public static void PrepareCombatPawn(Pawn pawn, string clanDefName, int rank) => NinjaClanPawns.Prepare(pawn, clanDefName, Mathf.Clamp(rank, 0, 1));

        // Hidden background factions have no new settlements. Migration preserves existing faction and pawn identities.
        // Defeated factions deliberately count as existing, so loading cannot resurrect one.
        public static bool EnsureMissingFactions()
        {
            bool complete = true;
            foreach (FactionDef def in DefDatabase<FactionDef>.AllDefsListForReading.Where(d=>DefaultFaction(d.defName)||HiddenFaction(d.defName)))
            {
                if (def == null) { complete = false; continue; }
                var existing=Find.FactionManager.AllFactions.Where(f=>f.def==def).ToList();
                if(existing.Count>0)
                {
                    if(HiddenFaction(def.defName))foreach(var faction in existing)faction.hidden=true;
                    continue;
                }
                try
                {
                    Faction faction = FactionGenerator.NewGeneratedFaction(new FactionGeneratorParms(def));
                    if (faction == null) { complete = false; continue; }
                    if(HiddenFaction(def.defName))faction.hidden=true;
                    Find.FactionManager.Add(faction);
                }
                catch (Exception error)
                {
                    complete = false;
                    Log.Warning("[SharinganCybernetics] Could not add " + def.defName + ": " + error.Message);
                }
            }
            return complete;
        }

        public static bool CallTraders(Building board, Faction faction)
        {
            Map map = board?.Map;
            NinjaClanProfile clan = NinjaClanRules.ForFaction(faction);
            GameComponent_NinjaClans state = (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjaClans>(Current.Game));
            if (board == null || !board.Spawned || board.Faction != Faction.OfPlayer || map == null || clan == null ||
                state == null || faction.defeated || faction.HostileTo(Faction.OfPlayer) || KamuiDimensionUtility.IsDimension(map) || map.IsPocketMap || map.Biome.inVacuum)
                return Reject("SC_ClanCallUnavailable");
            int now = Find.TickManager.TicksGame;
            int remaining = state.Remaining(map, clan.Id, now);
            if (remaining > 0) return Reject("SC_ClanCallCooldown", (remaining / 60000f).ToString("0.0"));
            if (RyoEconomy.CountAvailable(map) < CallPrice) return Reject("SC_ClanNotEnoughRyo", CallPrice.ToString());
            IncidentWorker worker = IncidentDefOf.TraderCaravanArrival.Worker;
            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.Misc, map);
            parms.faction = faction;
            parms.traderKind = faction.def.caravanTraderKinds?.FirstOrDefault() ?? DefDatabase<TraderKindDef>.GetNamedSilentFail(clan.TraderDef);
            parms.forced = true;
            using(NinjaClanRequestedArrival.Begin(parms))
            {
            if (parms.traderKind == null || !(worker is IncidentWorker_PawnsArrive arrival) ||
                !arrival.FactionCanBeGroupSource(faction, parms) || !worker.CanFireNow(parms))
                return Reject("SC_ClanCallUnavailable");

            // Native arrival creates real carriers, inventory, guards and a trade lord. A late native
            // failure may already have spawned pawns; remove just this attempt before returning free.
            var before = new HashSet<Pawn>(map.mapPawns.AllPawnsSpawned);
            bool arrived;
            try { arrived = worker.TryExecute(parms); }
            catch (Exception error)
            {
                RollbackArrival(map, faction, before);
                Log.Warning("[SharinganCybernetics] Clan caravan arrival failed: " + error.Message);
                return Reject("SC_ClanCallUnavailable");
            }
            if (!arrived || !RyoEconomy.TrySpend(map, CallPrice))
            {
                RollbackArrival(map, faction, before);
                return Reject(arrived ? "SC_ClanNotEnoughRyo" : "SC_ClanCallUnavailable", CallPrice.ToString());
            }
            state.Record(map, clan.Id, now);
            Messages.Message("SC_ClanCallSuccess".Translate(clan.Label), board, MessageTypeDefOf.PositiveEvent);
            return true;
            }
        }
        private static void RollbackArrival(Map map, Faction faction, HashSet<Pawn> before)
        {
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.Where(p => p.Faction == faction && !before.Contains(p)).ToList())
                pawn.Destroy(DestroyMode.Vanish);
        }
        private static bool Reject(string key, params NamedArgument[] args)
        {
            Messages.Message(key.Translate(args), MessageTypeDefOf.RejectInput, false);
            return false;
        }
        public static void OpenTradeMenu(Building board)
        {
            if (board == null || !board.Spawned || board.Faction != Faction.OfPlayer) return;
            List<Pawn> traders = board.Map.mapPawns.AllPawnsSpawned.Where(p => NinjaClanRules.IsClanTrader(p) && p.trader.CanTradeNow).ToList();
            if (traders.Count == 0) { Reject("SC_ClanNoTraders"); return; }
            Find.WindowStack.Add(new FloatMenu(traders.Select(p => new FloatMenuOption(p.LabelShortCap + " (" +
                NinjaClanRules.ForFaction(p.Faction).Label + ")", () => {var buyer=board.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(BountyOperations.Available);if(buyer!=null)buyer.jobs.TryTakeOrderedJob(Verse.JobMaker.MakeJob(JobDefOf.TradeWithPawn,p));})).ToList()));
        }
    }
    public static class NinjaClanRequestedArrival
    {
        [ThreadStatic] private static IncidentParms active;
        private sealed class Scope:IDisposable
        {
            private readonly IncidentParms previous;
            public Scope(IncidentParms parms){previous=active;active=parms;}
            public void Dispose(){active=previous;}
        }
        public static IDisposable Begin(IncidentParms parms)=>new Scope(parms);
        public static bool HiddenBlocksArrival(Faction faction,IncidentParms parms)=>faction.Hidden&&
            !(ReferenceEquals(active,parms)&&parms?.forced==true&&parms.faction==faction&&NinjaClanRules.IsClanFaction(faction));
    }
    [HarmonyPatch(typeof(IncidentWorker_NeutralGroup),nameof(IncidentWorker_NeutralGroup.FactionCanBeGroupSource))]
    public static class NinjaClanHiddenArrivalPatch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var hidden=AccessTools.PropertyGetter(typeof(Faction),nameof(Faction.Hidden));
            var check=AccessTools.Method(typeof(NinjaClanRequestedArrival),nameof(NinjaClanRequestedArrival.HiddenBlocksArrival));
            foreach(var instruction in instructions)
            {
                if(instruction.Calls(hidden))
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_2).MoveLabelsFrom(instruction);
                    instruction.opcode=OpCodes.Call;instruction.operand=check;
                }
                yield return instruction;
            }
        }
    }

}


