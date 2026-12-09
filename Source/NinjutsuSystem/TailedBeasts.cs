using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace NinjutsuSystem
{
    public sealed class TailedBeastDefExtension : DefModExtension
    {
        public int tails;
        public override IEnumerable<string> ConfigErrors()
        {
            if (!TailedBeastLedger.Valid(tails)) yield return "Tailed beast number must be 1 through 9.";
        }
    }

    public static class TailedBeasts
    {
        [ThreadStatic] internal static int missionGeneration;
        public static int Number(ThingDef race) => race?.GetModExtension<TailedBeastDefExtension>()?.tails ?? 0;
        public static int Number(Pawn pawn) => Number(pawn?.def);
        public static GameComponent_TailedBeasts Registry => (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_TailedBeasts>(Current.Game));
        public static bool IsUnique(Pawn pawn) => TailedBeastLedger.Valid(Number(pawn));
        internal static void Reject(ThingDef race)
        {
            if (Current.ProgramState == ProgramState.Playing)
                Messages.Message(NinjaLocalization.T("NSTB_Duplicate", race?.LabelCap.ToString() ?? "?"),
                    MessageTypeDefOf.RejectInput, false);
        }
        public static bool CanGenerate(ThingDef race) =>
            !TailedBeastLedger.Valid(Number(race)) || Registry != null && !Registry.Occupied(Number(race));
        internal static Pawn CreateStartingBeast(int tails, Pawn host)
        {
            if (host?.Spawned != true || host.Dead || !TailedBeastLedger.Valid(tails) ||
                Registry == null || Registry.Occupied(tails) || Registry.Reforming(tails) || TailedBeastMissions.Reserved(tails)) return null;
            PawnKindDef kind = DefDatabase<PawnKindDef>.AllDefsListForReading.FirstOrDefault(k => Number(k.race) == tails);
            if (kind == null) return null;
            int previous = missionGeneration;
            try
            {
                missionGeneration = tails;
                return PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null,
                    PawnGenerationContext.NonPlayer, host.Map.Tile, forceGenerateNewPawn: true,
                    canGeneratePawnRelations: false, fixedBiologicalAge: 100f, fixedChronologicalAge: 100f));
            }
            finally { missionGeneration = previous; }
        }
        public static Pawn TrySpawn(PawnKindDef kind, IntVec3 cell, Map map)
        {
            if (map == null || kind == null || !cell.InBounds(map) || !cell.Walkable(map)) return null;
            if (!(map.Parent is TailedBeastSite site) || site.tails != Number(kind.race) ||
                site.mission?.State != QuestState.Ongoing || Registry?.CurrentIncarnation(site.tails,site.incarnation)!=true) return null;
            if (!CanGenerate(kind.race)) { Reject(kind.race); return null; }
            Pawn beast;
            int previous = missionGeneration;
            try
            {
                missionGeneration = site.tails;
                beast = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null,
                    PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true,
                    canGeneratePawnRelations: false, fixedBiologicalAge: 100f, fixedChronologicalAge: 100f));
            }
            finally { missionGeneration = previous; }
            if (beast == null) return null;
            GenSpawn.Spawn(beast, cell, map, Rot4.South, WipeMode.VanishOrMoveAside);
            return beast.Spawned ? beast : null;
        }
    }

    public sealed partial class TailedBeastRecord : IExposable
    {
        public int tails, pawnId;
        public Pawn beast, host;
        public Thing chibakuCore;
        public Map chibakuMap;
        public IntVec3 chibakuCell = IntVec3.Invalid;
        public bool chibakuHeld, chibakuReleasePending;
        public TailedBeastReservoir reservoir = new TailedBeastReservoir();
        public void ExposeData()
        {
            Scribe_Values.Look(ref tails, "tails");
            Scribe_Values.Look(ref pawnId, "identity");
            Scribe_References.Look(ref beast, "beast");
            Scribe_References.Look(ref host, "host");
            Scribe_References.Look(ref chibakuCore, "chibakuCore");
            Scribe_References.Look(ref chibakuMap, "chibakuMap");
            Scribe_Values.Look(ref chibakuCell, "chibakuCell", IntVec3.Invalid);
            Scribe_Values.Look(ref chibakuHeld, "chibakuHeld", false);
            Scribe_Values.Look(ref chibakuReleasePending, "chibakuReleasePending", false);
            Scribe_Deep.Look(ref reservoir, "reservoir");
            reservoir ??= new TailedBeastReservoir();ExposeRebirth();
        }
    }

    public sealed partial class GameComponent_TailedBeasts : GameComponent
    {
        private List<TailedBeastRecord> records = new List<TailedBeastRecord>();
        private readonly TailedBeastLedger ledger = new TailedBeastLedger();
        private int transferAftermathVersion=1;
        public GameComponent_TailedBeasts(Game game) { }
        public bool Occupied(int tails) => ledger.Occupied(tails);
        public bool Begin(int tails) => ledger.Begin(tails);
        public void Cancel(int tails) => ledger.Cancel(tails);
        public Pawn Existing(int tails) => records.FirstOrDefault(r => r.tails == tails)?.beast;
        // Compatibility entry point for consumers that expect the selected world beast.
        // Raw membership deliberately does not depend on the selected beast or the hediff.
        public TailedBeastRecord ForHost(Pawn host)
        {
            TailedBeastRecord selected = JinchurikiHost.Record(host);
            return selected != null && ReferenceEquals(Record(selected.tails), selected) ? selected : null;
        }
        public IEnumerable<TailedBeastRecord> RecordsForHost(Pawn host)
        {
            if (host == null) yield break;
            foreach (TailedBeastRecord record in records)
                if (ReferenceEquals(record?.host, host)) yield return record;
        }
        public TailedBeastRecord Record(int tails) => records.FirstOrDefault(r => r?.tails == tails);
        internal TailedBeastRecord RegisteredBinding(Pawn host, Pawn beast)
        {
            if (host == null || !TailedBeasts.IsUnique(beast)) return null;
            TailedBeastRecord record = Record(TailedBeasts.Number(beast));
            return record?.host == host && ReferenceEquals(record.beast, beast) && IsRegistered(beast) ? record : null;
        }
        public bool RetainInChibaku(Pawn beast, Thing core)
        {
            if (beast == null || beast.Destroyed || core == null || !Claim(beast)) return false;
            TailedBeastRecord record = Record(TailedBeasts.Number(beast));
            if (record.host != null || record.chibakuHeld && record.chibakuCore != null &&
                record.chibakuCore != core && !record.chibakuCore.Destroyed) return false;
            record.chibakuHeld = true; record.chibakuReleasePending = false; record.chibakuCore = core;
            if (core.Map != null) { record.chibakuMap = core.Map; record.chibakuCell = core.Position; }
            if (!beast.Spawned && Find.WorldPawns != null && !Find.WorldPawns.Contains(beast))
                Find.WorldPawns.PassToWorld(beast, PawnDiscardDecideMode.KeepForever);
            if (!beast.Spawned && Find.WorldPawns != null) Find.WorldPawns.ForcefullyKeptPawns.Add(beast);
            return true;
        }
        public bool ReleaseFromChibaku(Pawn beast, Thing core, Map map, IntVec3 cell)
        {
            if (!IsRegistered(beast)) return false;
            TailedBeastRecord record = Record(TailedBeasts.Number(beast));
            if (record.host != null || record.chibakuCore != null && record.chibakuCore != core) return false;
            record.chibakuHeld = true; record.chibakuReleasePending = true;
            if (map != null) { record.chibakuMap = map; record.chibakuCell = cell; }
            return TryReturnChibaku(record);
        }
        private bool TryReturnChibaku(TailedBeastRecord record)
        {
            Pawn beast = record.beast;
            if (beast == null || beast.Destroyed || record.host != null) return false;
            if (beast.Spawned || beast.Corpse?.Spawned == true)
            { ClearChibaku(record); return true; }
            Map map = record.chibakuMap;
            if (map == null || !Find.Maps.Contains(map)) return false;
            IntVec3 center = record.chibakuCell.InBounds(map) ? record.chibakuCell : map.Center;
            if (!CellFinder.TryFindRandomCellNear(center, map, 12,
                c => c.Standable(map) && c.GetFirstPawn(map) == null && c.GetEdifice(map) == null,
                out IntVec3 destination)) return false;
            try
            {
                GenSpawn.Spawn(beast, destination, map, Rot4.South, WipeMode.VanishOrMoveAside);
                if (!beast.Spawned && beast.Corpse?.Spawned != true) return false;
                if (beast.Spawned) beast.Notify_Teleported(false, false);
                ClearChibaku(record); return true;
            }
            catch (Exception ex)
            {
                Log.Warning("[NinjutsuSystem] Chibaku beast release deferred: " + ex.Message);
                return false;
            }
        }
        private static void ClearChibaku(TailedBeastRecord record)
        {
            record.chibakuHeld = record.chibakuReleasePending = false;
            record.chibakuCore = null; record.chibakuMap = null; record.chibakuCell = IntVec3.Invalid;
        }
        // Integration entry for the future jinchuriki system. Sealing retains
        // the original world pawn and its identity, never a replacement race.
        public bool TrySealInto(Pawn host, Pawn beast)
        {
            if (host?.Spawned != true || host.Dead || !host.RaceProps.Humanlike ||
                CloneTacticsPolicy.IsClone(host) ||
                beast?.Spawned != true || beast.Dead || beast.Map != host.Map ||
                !TailedBeasts.IsUnique(beast) || !Claim(beast)) return false;
            TailedBeastRecord record = records.First(r => r.tails == TailedBeasts.Number(beast));
            if (record.host != null || record.chibakuHeld || !PrepareRecipient(host)) return false;
            beast.jobs?.StopAll();
            beast.pather?.StopDead();
            beast.DeSpawn();
            Find.WorldPawns.PassToWorld(beast, PawnDiscardDecideMode.KeepForever);
            Attach(host, record);
            return true;
        }
        internal bool TrySealStartingPawn(Pawn host, Pawn beast)
        {
            if (host?.Spawned != true || host.Dead || !host.RaceProps.Humanlike || CloneTacticsPolicy.IsClone(host) ||
                beast == null || beast.Dead || beast.Destroyed || beast.Spawned || !IsRegistered(beast)) return false;
            TailedBeastRecord record = Record(TailedBeasts.Number(beast));
            if (record == null || record.chibakuHeld || record.host != null && record.host != host ||
                !PrepareRecipient(host)) return false;
            if (!Find.WorldPawns.Contains(beast)) Find.WorldPawns.PassToWorld(beast, PawnDiscardDecideMode.KeepForever);
            Attach(host, record);
            return true;
        }
        private static void Attach(Pawn host, TailedBeastRecord record)
        {
            record.host = host;
            record.reservoir.bond.Bind(host);
            record.reservoir.Initialize(record.tails);
            JinchurikiHost.Record(host);
        }
        private static bool PrepareRecipient(Pawn host)
        {
            if (!TailedBeastGameplay.HasHostMarkerDef) return false;
            // Persist the existing selection before its alternatives change, and
            // verify the receiving hediff before the donor link is touched.
            JinchurikiHost.Record(host);
            TailedBeastGameplay.AddHostStatus(host);
            return TailedBeastGameplay.HasHostStatus(host);
        }
        internal bool TransferRegistered(Pawn donor, Pawn vessel, TailedBeastRecord record)
        {
            if (donor == null || vessel?.health?.hediffSet == null || vessel.Dead || vessel.Destroyed ||
                !vessel.RaceProps.Humanlike || CloneTacticsPolicy.IsClone(vessel) || donor == vessel ||
                record == null || RegisteredBinding(donor, record.beast) != record || !JinchurikiHost.IsSealed(donor, record) ||
                !PrepareRecipient(vessel)) return false;
            JinchurikiHost.ClearHost(donor, record);
            Attach(vessel, record);
            return true;
        }
        internal bool ReleaseRegistered(Pawn host, TailedBeastRecord record, Map map, IntVec3 cell)
        {
            Pawn beast = record?.beast;
            if (beast == null || beast.Dead || beast.Destroyed || beast.Spawned || map == null || !cell.InBounds(map) ||
                RegisteredBinding(host, beast) != record) return false;
            try
            {
                GenSpawn.Spawn(beast, cell, map, Rot4.South, WipeMode.VanishOrMoveAside);
                if (!beast.Spawned) return false;
            }
            catch (Exception error)
            {
                if (beast.Spawned) beast.DeSpawn();
                if (!Find.WorldPawns.Contains(beast)) Find.WorldPawns.PassToWorld(beast, PawnDiscardDecideMode.KeepForever);
                Log.Warning("[NinjutsuSystem] Tailed beast release deferred: " + error.Message);
                return false;
            }
            JinchurikiHost.ClearHost(host, record);
            return true;
        }
        public bool Claim(Pawn beast)
        {
            int tails = TailedBeasts.Number(beast);
            if (!TailedBeastLedger.Valid(tails)) return true;
            if(RetiredIdentity(beast))return false;
            TailedBeastRecord record = records.FirstOrDefault(r => r.tails == tails);
            if (record?.beast != null && !ReferenceEquals(record.beast, beast)) return false;
            if (!ledger.Claim(tails, beast.thingIDNumber)) return false;
            if (record == null) records.Add(new TailedBeastRecord
                { tails = tails, pawnId = beast.thingIDNumber, beast = beast });
            else {record.beast=beast;record.pawnId=beast.thingIDNumber;}
            if(!beast.Dead&&!beast.Destroyed){var current=Record(tails);current.reformAt=-1;current.rebirthReady=false;}
            return true;
        }
        public bool IsRegistered(Pawn beast) => beast != null &&
            ledger.Matches(TailedBeasts.Number(beast), beast.thingIDNumber) &&
            ReferenceEquals(Existing(TailedBeasts.Number(beast)), beast);
        public bool HasIdentity(Pawn beast) => beast != null &&
            ledger.Matches(TailedBeasts.Number(beast), beast.thingIDNumber) &&
            (Existing(TailedBeasts.Number(beast)) == null ||
             ReferenceEquals(Existing(TailedBeasts.Number(beast)), beast));
        private void Rebuild()
        {
            ledger.Clear();
            records ??= new List<TailedBeastRecord>();
            foreach (TailedBeastRecord record in records)
                if (record != null) ledger.Claim(record.tails, record.pawnId);
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref records, "uniqueTailedBeasts", LookMode.Deep);
            Scribe_Values.Look(ref transferAftermathVersion,"gentleTransferAftermathVersion",0);
            // IDs must be ready before map SpawnSetup, before pawn references resolve.
            if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit) Rebuild();
        }
        public override void FinalizeInit()
        {
            ReconcileRebirth();
            // One reconciliation on load, never a scan each tick or draw.
            foreach (Map map in Find.Maps)
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
                    if (TailedBeasts.IsUnique(pawn) && !Claim(pawn))
                        Log.Warning("[NinjutsuSystem] Conflicting tailed beast identity: " + pawn.ThingID);
            foreach (TailedBeastRecord record in records)
                if(record.host!=null)
                {
                    if(!JinchurikiHost.IsSealed(record.host,record)||CloneTacticsPolicy.IsClone(record.host))
                        JinchurikiHost.ClearHost(record.host,record);
                    else { record.reservoir.Initialize(record.tails);TailedBeastGameplay.AddHostStatus(record.host);
                        if(transferAftermathVersion<1&&!record.host.Dead)GentleBeastTransfer.ClearSuccessfulShock(record.host); }
                }
            transferAftermathVersion=1;TickRebirth(false);
        }
        public override void GameComponentTick()
        {
            if(Find.TickManager.TicksGame%60!=0)return;
            foreach(var record in records)
            {
                if (record.chibakuHeld && (record.chibakuCore == null || record.chibakuCore.Destroyed))
                    record.chibakuReleasePending = true;
                if (record.chibakuReleasePending) TryReturnChibaku(record);
                if(record.host!=null&&!JinchurikiHost.IsSealed(record.host,record))
                    JinchurikiHost.ClearHost(record.host,record);
                else if(record.host!=null)BeastBondGameplay.Progress(record);
            }
            TickRebirth();
        }
    }

    public sealed class UniqueTailedBeastSealProvider : ITailedBeastSealProvider
    {
        private static readonly UniqueTailedBeastSealProvider instance = new UniqueTailedBeastSealProvider();
        internal static void Register() => TailedBeastSealBridge.Register(instance);
        internal static IEnumerable<TailedBeastRecord> ExtractableBindings(Pawn host)
        {
            var registry = TailedBeasts.Registry;
            if (registry == null || host?.Spawned != true || host.Dead || CloneTacticsPolicy.IsClone(host)) yield break;
            foreach (TailedBeastRecord record in registry.RecordsForHost(host))
                if (JinchurikiHost.IsSealed(host, record) && registry.IsRegistered(record.beast)) yield return record;
        }
        public bool CanExtract(Pawn host, out string reason)
        {
            bool valid = ExtractableBindings(host).Contains(TailedBeasts.Registry?.ForHost(host));
            reason = valid ? null : NinjaLocalization.T("NSTB_NoHost");
            return valid;
        }
        public bool TryExtract(Pawn caster, Pawn host, out Pawn releasedBeast, out string reason)
        {
            return TryExtractSelected(caster, host, TailedBeasts.Registry?.ForHost(host), out releasedBeast, out reason);
        }
        internal static bool TryExtractSelected(Pawn caster, Pawn host, TailedBeastRecord record,
            out Pawn releasedBeast, out string reason)
        {
            releasedBeast = null;
            if (!ExtractableBindings(host).Contains(record))
            { reason = NinjaLocalization.T("NSTB_NoHost"); return false; }
            if (!CellFinder.TryFindRandomCellNear(host.Position, host.Map, 4,
                c => c != host.Position && c.Standable(host.Map) && c.GetFirstPawn(host.Map) == null,
                out IntVec3 cell) || TailedBeasts.Registry?.ReleaseRegistered(host, record, host.Map, cell) != true)
            { reason = NinjaLocalization.T("NSTB_NoReleaseCell"); return false; }
            releasedBeast = record.beast;
            reason = null;
            return true;
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new[] { typeof(PawnGenerationRequest) })]
    public static class UniqueTailedBeastGenerationPatch
    {
        public static bool Prefix(PawnGenerationRequest request, ref Pawn __result, out int __state)
        {
            __state = 0;
            int tails = TailedBeasts.Number(request.KindDef?.race);
            if (!TailedBeastLedger.Valid(tails)) return true;
            if (TailedBeasts.missionGeneration != tails)
            { __result = null; return false; }
            GameComponent_TailedBeasts registry = TailedBeasts.Registry;
            if (registry == null || !registry.Begin(tails))
            { __result = null; TailedBeasts.Reject(request.KindDef.race); return false; }
            __state = tails;
            return true;
        }
        public static void Postfix(Pawn __result, int __state)
        {
            if (__state == 0 || __result == null) return;
            if (TailedBeasts.Registry?.Claim(__result) == true && !__result.Spawned && Find.WorldPawns != null)
                Find.WorldPawns.PassToWorld(__result, PawnDiscardDecideMode.KeepForever);
        }
        public static Exception Finalizer(Exception __exception, int __state)
        {
            if (__state != 0) TailedBeasts.Registry?.Cancel(__state);
            return __exception;
        }
    }

    [HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.Spawn),
        new[] { typeof(Thing), typeof(IntVec3), typeof(Map), typeof(Rot4), typeof(WipeMode), typeof(bool), typeof(bool) })]
    public static class UniqueTailedBeastSpawnPatch
    {
        public static bool Prefix(Thing newThing, ref Thing __result)
        {
            // Generation explicitly returns null on a duplicate. Native dev spawn
            // and external callers can safely pass this to the standard spawner.
            if (newThing == null) { __result = null; return false; }
            Pawn beast = newThing as Pawn ?? (newThing as Corpse)?.InnerPawn;
            if (!TailedBeasts.IsUnique(beast)) return true;
            if(newThing is Corpse&&TailedBeasts.Registry?.RetiredIdentity(beast)==true)return true;
            if (TailedBeasts.Registry?.HasIdentity(beast) != true &&
                TailedBeasts.missionGeneration != TailedBeasts.Number(beast))
            { __result = null; return false; }
            if (TailedBeasts.Registry?.Claim(beast) == true) return true;
            __result = null;
            TailedBeasts.Reject(beast.def);
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup), new[] { typeof(Map), typeof(bool) })]
    public static class UniqueTailedBeastDirectSpawnPatch
    {
        public static bool Prefix(Pawn __instance)
        {
            if (TailedBeasts.IsUnique(__instance) && TailedBeasts.Registry?.HasIdentity(__instance) != true &&
                TailedBeasts.missionGeneration != TailedBeasts.Number(__instance)) return false;
            if (!TailedBeasts.IsUnique(__instance) || TailedBeasts.Registry?.Claim(__instance) == true) return true;
            TailedBeasts.Reject(__instance.def);
            return false;
        }
    }

    [HarmonyPatch(typeof(WorldPawns), nameof(WorldPawns.PassToWorld),
        new[] { typeof(Pawn), typeof(PawnDiscardDecideMode) })]
    public static class TailedBeastWorldRetentionPatch
    {
        public static void Prefix(Pawn pawn, ref PawnDiscardDecideMode discardMode)
        {
            if (TailedBeasts.IsUnique(pawn) && !pawn.Destroyed && TailedBeasts.Registry?.IsRegistered(pawn) == true)
                discardMode = PawnDiscardDecideMode.KeepForever;
        }
    }

    // Replace only our nine native dev-spawn actions. Reject before GeneratePawn,
    // including the lifestage variant which dereferences its result immediately.
    [HarmonyPatch]
    public static class TailedBeastDebugSpawnPatch
    {
        public static IEnumerable<MethodBase> TargetMethods() =>
            typeof(DebugToolsSpawning).GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
                .Where(m => (m.Name == "SpawnPawn" || m.Name == "SpawnPawnWithLifestage") &&
                    m.GetParameters().Length == 0 && m.ReturnType == typeof(List<DebugActionNode>));
        public static void Postfix(List<DebugActionNode> __result)
        {
            if (__result == null) return;
            foreach (DebugActionNode node in __result)
            {
                PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(node.label);
                if (kind == null || !TailedBeastLedger.Valid(TailedBeasts.Number(kind.race))) continue;
                Action spawn = () => TailedBeasts.TrySpawn(kind, UI.MouseCell(), Find.CurrentMap);
                node.action = spawn;
                if (node.children != null)
                    foreach (DebugActionNode child in node.children) child.action = spawn;
            }
        }
    }

}
