using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class MapComponent_KamuiEnvironment : MapComponent
    {
        private IntVec3 friendly = IntVec3.Invalid, target = IntVec3.Invalid;
        internal const float Temperature = 21f;
        internal static readonly Color FriendlyColor = new Color(.2f, 1f, .65f);
        internal static readonly Color TargetColor = new Color(1f, .38f, .18f);
        public MapComponent_KamuiEnvironment(Map map) : base(map) { }
        internal void EnsureMarkers()
        {
            // Fresh maps have no pre-placed marks. Saved custom coordinates remain compatible.
            if (!friendly.InBounds(map)) friendly = IntVec3.Invalid;
            if (!target.InBounds(map) || target == friendly) target = IntVec3.Invalid;
        }
        internal bool HasMarker(bool ownSide) => (ownSide ? friendly : target).InBounds(map);
        internal IntVec3 Arrival(bool ownSide)
        {
            EnsureMarkers();
            if (HasMarker(ownSide)) return ownSide ? friendly : target;
            // A safe invisible fallback still lets the first Kamui user enter and place marks.
            int offset = Math.Min(12, Math.Max(3, map.Size.x / 4));
            IntVec3 cell = map.Center + new IntVec3(ownSide ? -offset : offset, 0, 0);
            if (HasMarker(!ownSide) && cell == (ownSide ? target : friendly)) cell += new IntVec3(0,0,3);
            return cell;
        }
        internal bool CanMark(IntVec3 cell, bool ownSide) => KamuiDimensionUtility.IsDimension(map) && cell.InBounds(map) &&
            cell.x >= 2 && cell.z >= 2 && cell.x < map.Size.x - 2 && cell.z < map.Size.z - 2 && cell.Standable(map) &&
            cell.GetEdifice(map) == null && (!HasMarker(!ownSide) || cell != (ownSide ? target : friendly));
        private Thing_KamuiArrivalMark GroundMark(IntVec3 cell, bool ownSide) => cell.InBounds(map)
            ? cell.GetThingList(map).OfType<Thing_KamuiArrivalMark>().FirstOrDefault(m => m.friendly == ownSide) : null;
        private Thing_KamuiArrivalMark PlaceGroundMark(IntVec3 cell, bool ownSide)
        {
            var existing = GroundMark(cell,ownSide);
            if (existing != null) return existing;
            var def = DefDatabase<ThingDef>.GetNamed("SC_KamuiArrivalMark");
            var mark = (Thing_KamuiArrivalMark)ThingMaker.MakeThing(def);
            mark.friendly = ownSide;
            return (Thing_KamuiArrivalMark)GenSpawn.Spawn(mark,cell,map);
        }
        internal bool SetMarker(IntVec3 cell, bool ownSide)
        {
            if (!CanMark(cell, ownSide)) return false;
            IntVec3 old = ownSide ? friendly : target;
            try { if (PlaceGroundMark(cell,ownSide)?.Spawned != true) return false; }
            catch (Exception error) { Log.Error("[Kamui] Arrival mark failed: " + error); return false; }
            if (ownSide) friendly = cell; else target = cell;
            if (old != cell) GroundMark(old,ownSide)?.Destroy(DestroyMode.Vanish);
            if (ownSide) (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_KamuiPortals>(Current.Game))?.MoveInsideEndpoints(map, cell);
            return true;
        }
        internal void ClearMarker(bool ownSide)
        {
            IntVec3 old = ownSide ? friendly : target;
            if (ownSide) friendly = IntVec3.Invalid; else target = IntVec3.Invalid;
            GroundMark(old,ownSide)?.Destroy(DestroyMode.Vanish);
        }
        internal void RemovedGroundMark(IntVec3 cell, bool ownSide)
        {
            if (cell != (ownSide ? friendly : target)) return;
            if (ownSide) friendly = IntVec3.Invalid; else target = IntVec3.Invalid;
        }
        public override void FinalizeInit()
        {
            base.FinalizeInit(); EnsureMarkers();
            if (!KamuiDimensionUtility.IsDimension(map)) return;
            foreach (bool own in new[] { true, false })
                if (HasMarker(own)) PlaceGroundMark(own ? friendly : target,own);
            var def = DefDatabase<ThingDef>.GetNamedSilentFail("SC_KamuiArrivalMark");
            if (def != null && map.listerThings != null)
                foreach (var mark in map.listerThings.ThingsOfDef(def).OfType<Thing_KamuiArrivalMark>().ToList())
                    if (!HasMarker(mark.friendly) || mark.Position != (mark.friendly ? friendly : target))
                        mark.Destroy(DestroyMode.Vanish);
        }
        public override void MapComponentDraw() { } // Physical one-tile sigils replace the permanent rings.
        public override void MapComponentOnGUI() { } // Labels appear on selection, as with other marked objects.
        public override void ExposeData()
        {
            Scribe_Values.Look(ref friendly, "kamuiFriendlyArrival", IntVec3.Invalid);
            Scribe_Values.Look(ref target, "kamuiTargetArrival", IntVec3.Invalid);
        }
        public override void MapRemoved() { (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_KamuiPortals>(Current.Game))?.CloseForMap(map); }
        internal IEnumerable<Gizmo> MarkerCommands(Pawn caster)
        {
            foreach (bool ownSide in new[] { true, false })
            {
                bool own = ownSide;
                yield return new Command_KamuiArrivalMark
                {
                    defaultLabel = NinjutsuSystem.NinjaLocalization.T(own ? "SC_KamuiSetFriendly" : "SC_KamuiSetTarget"),
                    defaultDesc = NinjutsuSystem.NinjaLocalization.T("SC_KamuiSetArrivalDesc"),
                    icon = ContentFinder<Texture2D>.Get("UI/Abilities/Mangekyo"),
                    action = () => Find.Targeter.BeginTargeting(new TargetingParameters { canTargetLocations = true }, info =>
                    {
                        if (caster?.Spawned != true || caster.Map != map || Find.CurrentMap != map || !KamuiDimensionUtility.HasKamui(caster)) return;
                        if (!SetMarker(info.Cell, own)) Messages.Message(NinjutsuSystem.NinjaLocalization.T("SC_KamuiInvalidMarker"), MessageTypeDefOf.RejectInput, false);
                    }, null, info => Find.CurrentMap == map && CanMark(info.Cell, own), caster)
                };
            }
        }
    }

    internal sealed class Command_KamuiArrivalMark : Command_Action { }

    // A real, selectable ground sigil, saved by the map like a Flying Raijin mark.
    public sealed class Thing_KamuiArrivalMark : Building
    {
        public bool friendly;
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        { if (Spawned && !Destroyed) KamuiArrivalSigilVisual.Draw(drawLoc,friendly); }
        public override string Label => NinjutsuSystem.NinjaLocalization.T(friendly ? "SC_KamuiFriendlyArrival" : "SC_KamuiTargetArrival");
        public override void ExposeData() { base.ExposeData(); Scribe_Values.Look(ref friendly,"kamuiFriendly",false); }
        public override string GetInspectString() => NinjutsuSystem.NinjaLocalization.T("SC_KamuiMarkInspect",Position.x,Position.z);
        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            Map current = Map; IntVec3 cell = Position;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiEnvironment>(current))?.RemovedGroundMark(cell,friendly);
            base.Destroy(mode);
        }
        public override IEnumerable<Gizmo> GetGizmos()
        {
            yield return new Command_Action
            {
                defaultLabel = NinjutsuSystem.NinjaLocalization.T("SC_KamuiRemoveMark"),
                defaultDesc = NinjutsuSystem.NinjaLocalization.T("SC_KamuiRemoveMarkDesc"),
                icon = ContentFinder<Texture2D>.Get("UI/Designators/Cancel"),
                action = () => { if (!Destroyed) Destroy(DestroyMode.Vanish); }
            };
        }
    }

    [HarmonyPatch]
    internal static class KamuiOutsideTemperaturePatch
    {
        static IEnumerable<MethodBase> TargetMethods() => new[] { AccessTools.PropertyGetter(typeof(MapTemperature), "OutdoorTemp"), AccessTools.PropertyGetter(typeof(MapTemperature), "SeasonalTemp") };
        static bool Prefix(Map ___map, ref float __result)
        { if (!KamuiDimensionUtility.IsDimension(___map)) return true; __result = 21f; return false; }
    }
    [HarmonyPatch(typeof(RoomTempTracker), "get_Temperature")]
    internal static class KamuiRoomTemperatureReadPatch
    {
        static bool Prefix(Room ___room, ref float __result)
        { if (!KamuiDimensionUtility.IsDimension(___room?.Map)) return true; __result = 21f; return false; }
    }
    [HarmonyPatch(typeof(RoomTempTracker), "set_Temperature")]
    internal static class KamuiRoomTemperatureWritePatch
    {
        static void Prefix(Room ___room, ref float value)
        { if (KamuiDimensionUtility.IsDimension(___room?.Map)) value = 21f; }
    }
    [HarmonyPatch]
    internal static class KamuiCellTemperaturePatch
    {
        static IEnumerable<MethodBase> TargetMethods() => new[] { AccessTools.Method(typeof(GenTemperature), "TryGetTemperatureForCell"), AccessTools.Method(typeof(GenTemperature), "TryGetDirectAirTemperatureForCell") };
        // Both native methods have the same positional arguments but different out parameter names.
        static bool Prefix(IntVec3 __0, Map __1, ref float __2, ref bool __result)
        { if (!KamuiDimensionUtility.IsDimension(__1) || !__0.InBounds(__1)) return true; __2 = 21f; __result = true; return false; }
    }
}
