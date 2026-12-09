using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace NinjutsuSystem
{
    public static class BountySquadEntry149
    {
        public static bool IsKillTask(BountyOffer o) => o != null && o.HasSite && !BountyAway.IsTask(o) &&
            (o.rules <= 0 ? o.kind == BountyKind.Combat :
                o.task == BountyTask.Ninja || o.task == BountyTask.Bandits || o.task == BountyTask.Beasts || o.task == BountyTask.Capture);

        public static string Names(IEnumerable<Pawn> pawns) => string.Join(", ", pawns.Select(p =>
            p?.LabelShortCap.ToString() ?? "NBC_UnknownMember149".Translate().ToString()));

        public static bool Participant(Pawn p) => p != null && !p.Dead && p.Faction?.IsPlayer == true &&
            !p.IsPrisoner && (p.RaceProps.Humanlike || p.RaceProps.IsMechanoid);

        public static bool Matches(BountyContract c, IEnumerable<Pawn> incoming, out string reason)
        {
            reason = null;
            if (!IsKillTask(c?.offer)) return true;
            // Pre-roster legacy contracts never offered a squad selection screen.
            if (c.offer.rules <= 0 && (c.squad == null || c.squad.Count == 0)) return true;
            if (c.squad == null || c.squad.Count == 0)
            { reason = "NBC_EntryNoRoster149".Translate(); return false; }
            var expected = c.squad.Distinct().ToList();
            var actual = (incoming ?? Enumerable.Empty<Pawn>()).Where(Participant).Distinct().ToList();
            var missing = expected.Where(p => p == null || !Participant(p) || CloneTacticsPolicy.IsClone(p) || !actual.Contains(p)).ToList();
            var extra = actual.Where(p => !expected.Contains(p)).ToList();
            if (missing.Count == 0 && extra.Count == 0) return true;
            reason = "NBC_EntryRoster149".Translate(Names(expected));
            if (missing.Count > 0) reason += "\n" + "NBC_EntryMissing149".Translate(Names(missing));
            if (extra.Count > 0) reason += "\n" + "NBC_EntryExtra149".Translate(Names(extra));
            return false;
        }

        public static bool Allows(Site site, IEnumerable<Pawn> incoming, out string reason)
        {
            reason = null;
            if (!(site is BountySite bounty)) return true;
            var contract = GameComponent_NinjaBounties.Current?.FindContract(bounty.contractId);
            if (contract == null || contract.offer == null)
            { reason = "NBC_EntryUnknown149".Translate(); return false; }
            return Matches(contract, incoming, out reason);
        }

        public static IEnumerable<Pawn> Passengers(IEnumerable<IThingHolder> pods) =>
            (pods ?? Enumerable.Empty<IThingHolder>()).Where(p => p != null)
                .SelectMany(p => p.GetDirectlyHeldThings().OfType<Pawn>());

        public static void Reject(string reason) =>
            Messages.Message(reason, MessageTypeDefOf.RejectInput, false);

        public static bool GuardCaravan(Caravan caravan, Site site)
        {
            if (Allows(site, caravan?.PawnsListForReading, out string reason)) return true;
            Reject(reason); return false;
        }

        public static bool GuardPods(List<ActiveTransporterInfo> pods, Site site)
        {
            if (Allows(site, Passengers(pods), out string reason)) return true;
            Reject(reason);
            // A late invalidation must not merely skip Arrived: the native travelling
            // world object would then discard its payload. Preserve all pawns, cargo
            // and shuttle with the native world-caravan arrival path instead.
            new TransportersArrivalAction_FormCaravan("NBC_EntryWorldFallback149").Arrived(pods, site.Tile);
            return false;
        }
    }

    [HarmonyPatch(typeof(CaravanArrivalAction_VisitSite), nameof(CaravanArrivalAction_VisitSite.CanVisit))]
    public static class BountyCaravanMenu149
    {
        public static bool Prefix(Caravan caravan, Site site, ref FloatMenuAcceptanceReport __result)
        {
            if (BountySquadEntry149.Allows(site, caravan?.PawnsListForReading, out string reason)) return true;
            __result = FloatMenuAcceptanceReport.WithFailReasonAndMessage(reason, reason); return false;
        }
    }

    [HarmonyPatch(typeof(CaravanArrivalAction_VisitSite), "DoEnter")]
    public static class BountyCaravanArrival149
    {
        public static bool Prefix(Caravan caravan, Site site) => BountySquadEntry149.GuardCaravan(caravan, site);
    }

    [HarmonyPatch]
    public static class BountyCaravanMapEntry149
    {
        public static IEnumerable<MethodBase> TargetMethods() => typeof(CaravanEnterMapUtility).GetMethods()
            .Where(m => m.Name == "Enter" && m.GetParameters().Length >= 2 &&
                m.GetParameters()[0].ParameterType == typeof(Caravan) && m.GetParameters()[1].ParameterType == typeof(Map));
        public static bool Prefix(Caravan caravan, Map map) => BountySquadEntry149.GuardCaravan(caravan, map?.Parent as Site);
    }

    [HarmonyPatch(typeof(TransportersArrivalAction_VisitSite), nameof(TransportersArrivalAction_VisitSite.CanVisit))]
    public static class BountyPodMenu149
    {
        public static bool Prefix(IEnumerable<IThingHolder> pods, Site site, ref FloatMenuAcceptanceReport __result)
        {
            if (BountySquadEntry149.Allows(site, BountySquadEntry149.Passengers(pods), out string reason)) return true;
            __result = FloatMenuAcceptanceReport.WithFailReasonAndMessage(reason, reason); return false;
        }
    }

    [HarmonyPatch(typeof(TransportersArrivalAction_VisitSite), nameof(TransportersArrivalAction_VisitSite.Arrived))]
    public static class BountyPodArrival149
    {
        public static bool Prefix(List<ActiveTransporterInfo> transporters, Site ___site) =>
            BountySquadEntry149.GuardPods(transporters, ___site);
    }

    [HarmonyPatch(typeof(TransportersArrivalAction_LandInSpecificCell), nameof(TransportersArrivalAction_LandInSpecificCell.CanLandInSpecificCell))]
    public static class BountyExistingMapPodMenu149
    {
        public static bool Prefix(IEnumerable<IThingHolder> pods, MapParent mapParent, ref bool __result)
        {
            if (BountySquadEntry149.Allows(mapParent as Site, BountySquadEntry149.Passengers(pods), out _)) return true;
            __result = false; return false;
        }
    }

    [HarmonyPatch(typeof(TransportersArrivalAction_LandInSpecificCell), nameof(TransportersArrivalAction_LandInSpecificCell.Arrived))]
    public static class BountyExistingMapPodArrival149
    {
        public static bool Prefix(List<ActiveTransporterInfo> transporters, MapParent ___mapParent) =>
            BountySquadEntry149.GuardPods(transporters, ___mapParent as Site);
    }

    // Odyssey departure is checked before the engine captures/removes the ship
    // from its source map, so a denied departure leaves the vessel intact.
    [HarmonyPatch(typeof(WorldComponent_GravshipController), nameof(WorldComponent_GravshipController.InitiateTakeoff))]
    public static class BountyGravshipLaunch149
    {
        public static bool Allows(Building_GravEngine engine, PlanetTile targetTile, out string reason)
        {
            reason = null;
            var site = GameComponent_NinjaBounties.Current?.contracts.Select(c => c?.site)
                .FirstOrDefault(s => s != null && !s.Destroyed && s.Tile == targetTile);
            if (site == null) return true;
            Map map = engine?.Map;
            var floors = engine?.ValidSubstructure;
            var passengers = map?.mapPawns.AllPawns.Where(p => floors != null && floors.Contains(p.PositionHeld));
            return BountySquadEntry149.Allows(site, passengers, out reason);
        }
        public static bool Prefix(Building_GravEngine engine, PlanetTile targetTile)
        {
            if (Allows(engine, targetTile, out string reason)) return true;
            BountySquadEntry149.Reject(reason); return false;
        }
    }
}
