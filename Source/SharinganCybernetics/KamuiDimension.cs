using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace SharinganCybernetics
{
    // A real pocket map, saved by the game's map/world infrastructure. There is no portal.
    public sealed class KamuiMapParent : PocketMapParent
    {
        public override AcceptanceReport CanBeSettled => false;
        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
        { alsoRemoveWorldObject = false; return false; }
        public override void Abandon(bool wasGravshipLaunch) { }
    }

    public sealed class GenStep_KamuiDimension : GenStep
    {
        public override int SeedPart => 47380113;
        public override void Generate(Map map, GenStepParams parms)
        {
            TerrainDef floor = DefDatabase<TerrainDef>.GetNamed("TileSlate");
            foreach (IntVec3 cell in map.AllCells)
            {
                map.terrainGrid.SetTerrain(cell, floor);
                map.fogGrid.Unfog(cell);
            }
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiEnvironment>(map)).EnsureMarkers();
            MapGenerator.PlayerStartSpot = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiEnvironment>(map)).Arrival(true);
            // Stone blocks around the perimeter leave the central chamber open.
            foreach (IntVec3 cell in map.AllCells)
            {
                if (cell.x > 1 && cell.z > 1 && cell.x < map.Size.x - 2 && cell.z < map.Size.z - 2) continue;
                GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite), cell, map);
            }
        }
    }

    public sealed class KamuiReturnPoint : IExposable
    {
        public Pawn pawn;
        public Map map;
        public IntVec3 cell = IntVec3.Invalid;
        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_References.Look(ref map, "map");
            Scribe_Values.Look(ref cell, "cell", IntVec3.Invalid);
        }
    }

    public sealed class GameComponent_KamuiDimension : GameComponent
    {
        private List<Thing> captured = new List<Thing>();
        private List<KamuiReturnPoint> returns = new List<KamuiReturnPoint>();
        public GameComponent_KamuiDimension(Game game) { }
        internal Map Dimension => Find.Maps.FirstOrDefault(KamuiDimensionUtility.IsDimension);
        internal bool HasContents => captured.Any(t => ResolveCargo(t)?.MapHeld == Dimension && Dimension != null);
        private static Thing ResolveCargo(Thing thing) => thing is Pawn p && p.Dead ? (Thing)p.Corpse : thing;

        internal Map GetOrCreate(Map source)
        {
            Map existing = Dimension;
            if (existing != null) return existing;
            if (source == null || KamuiDimensionUtility.IsDimension(source)) return null;
            var parent = (KamuiMapParent)WorldObjectMaker.MakeWorldObject(DefDatabase<WorldObjectDef>.GetNamed("SC_KamuiDimension"));
            parent.sourceMap = source;
            parent.mapGenerator = DefDatabase<MapGeneratorDef>.GetNamed("SC_KamuiDimensionGenerator");
            // Register first: even if generation fails, an already-created map remains discoverable/saved.
            Find.World.pocketMaps.Add(parent);
            try
            {
                Map map = MapGenerator.GenerateMap(new IntVec3(60, 1, 60), parent, parent.mapGenerator, isPocketMap: true);
                return map;
            }
            catch
            {
                if (!parent.HasMap) Find.World.pocketMaps.Remove(parent);
                throw;
            }
        }

        internal void Remember(Pawn pawn, Map map, IntVec3 cell)
        {
            if (pawn == null || map == null || KamuiDimensionUtility.IsDimension(map)) return;
            var point = returns.FirstOrDefault(p => p.pawn == pawn);
            if (point == null) { point = new KamuiReturnPoint { pawn = pawn }; returns.Add(point); }
            point.map = map; point.cell = cell;
        }

        internal bool Destination(Pawn pawn, out Map map, out IntVec3 cell)
        {
            KamuiReturnPoint point = returns.FirstOrDefault(p => p.pawn == pawn);
            map = point?.map;
            cell = point?.cell ?? IntVec3.Invalid;
            if (map != null && Find.Maps.Contains(map) && !KamuiDimensionUtility.IsDimension(map)) return true;
            map = Find.Maps.FirstOrDefault(m => !KamuiDimensionUtility.IsDimension(m) && !m.IsPocketMap && m.IsPlayerHome)
                ?? Find.Maps.FirstOrDefault(m => !KamuiDimensionUtility.IsDimension(m) && !m.IsPocketMap);
            cell = map?.Center ?? IntVec3.Invalid;
            return map != null;
        }

        internal bool Absorb(Pawn caster, Thing thing)
        {
            if (caster?.Spawned != true || !KamuiDimensionUtility.HasKamui(caster) || thing == null || thing.Destroyed ||
                thing == caster || (thing.Spawned && thing.Map != caster.Map) || KamuiDimensionUtility.IsDimension(caster.Map) ||
                (!(thing is Pawn) && thing.def.category != ThingCategory.Item&&NinjutsuSystem.MokutonInteractions.Construct(thing)==null)) return false;
            if(NinjutsuSystem.MokutonInteractions.Construct(thing)!=null){KamuiCastVisuals.Warp(caster,thing);return NinjutsuSystem.MokutonInteractions.Dispel(thing);}
            Map source = caster.Map;
            Map dimension;
            try { dimension = GetOrCreate(source); }
            catch (Exception error) { Log.Error("[Kamui] Map generation failed: " + error); return false; }
            IntVec3 origin = thing.Spawned ? thing.Position : caster.Position;
            var visualOrigin = KamuiCastVisuals.CaptureCenter(thing.Spawned ? thing : caster);
            if (!KamuiDimensionUtility.TryMove(thing, dimension, KamuiDimensionUtility.Arrival(dimension, KamuiDimensionUtility.Friendly(caster, thing)))) return false;
            KamuiCastVisuals.Transfer(thing,source,visualOrigin);
            if (thing is Pawn pawn) Remember(pawn, source, origin);
            if (!captured.Contains(thing)) captured.Add(thing);
            return true;
        }

        internal bool CanSendOut(Pawn caster, Thing target)
        {
            Thing cargo = ResolveCargo(target);
            return caster?.Spawned == true && KamuiDimensionUtility.IsDimension(caster.Map) &&
                KamuiDimensionUtility.HasKamui(caster) && cargo != caster &&
                KamuiDimensionUtility.GroundCargo(cargo, caster.Map) && Destination(caster, out _, out _);
        }

        // The same command absorbs outside and sends one grounded target back from inside.
        // It also works for cargo created in the dimension, without a captured-list entry.
        internal bool TransferTarget(Pawn caster, Thing target)
        {
            if (!KamuiDimensionUtility.IsDimension(caster?.Map)) return Absorb(caster, target);
            if (!CanSendOut(caster, target) || !Destination(caster, out Map destination, out IntVec3 cell)) return false;
            Thing cargo = ResolveCargo(target);
            Map source = cargo.Map;
            var visualOrigin = KamuiCastVisuals.CaptureCenter(cargo);
            if (!KamuiDimensionUtility.TryMove(cargo, destination, cell)) return false;
            // Update ownership records only after the original object is safely outside.
            captured.RemoveAll(stored => stored == cargo || ResolveCargo(stored) == cargo);
            Pawn pawn = cargo is Corpse corpse ? corpse.InnerPawn : cargo as Pawn;
            if (pawn != null) returns.RemoveAll(point => point.pawn == pawn);
            KamuiCastVisuals.Transfer(cargo, source, visualOrigin);
            return true;
        }

        internal void Migrate(Pawn caster, List<Thing> legacy)
        {
            if (legacy == null || legacy.Count == 0 || caster?.Spawned != true) return;
            foreach (Thing thing in legacy.ToList())
            {
                if (thing == null || thing.Destroyed) { legacy.Remove(thing); continue; }
                if (Absorb(caster, thing)) legacy.Remove(thing);
            }
        }

        internal bool Release(Pawn caster, Map map, IntVec3 cell)
        {
            if (caster?.Spawned != true || caster.Map != map || !cell.InBounds(map) || !KamuiDimensionUtility.HasKamui(caster) || KamuiDimensionUtility.IsDimension(map)) return false;
            bool moved = false;
            foreach (Thing stored in captured.ToList())
            {
                Thing thing = ResolveCargo(stored);
                if (thing == null || thing.Destroyed) { captured.Remove(stored); continue; }
                // A carried/contained item remains owned by its holder until dropped. Never duplicate it.
                if (!thing.Spawned || thing.Map != Dimension) continue;
                Map source = thing.Map; var visualOrigin = KamuiCastVisuals.CaptureCenter(thing);
                if (KamuiDimensionUtility.TryMove(thing, map, cell))
                {
                    KamuiCastVisuals.Transfer(thing,source,visualOrigin);
                    captured.Remove(stored); moved = true;
                    if (stored is Pawn p) returns.RemoveAll(v => v.pawn == p);
                }
            }
            return moved;
        }

        internal bool Travel(Pawn pawn)
        {
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed || pawn.InMentalState || !KamuiDimensionUtility.HasKamui(pawn)) return false;
            Map source = pawn.Map, destination;
            IntVec3 origin = pawn.Position, cell;
            if (KamuiDimensionUtility.IsDimension(source))
            {
                if (!Destination(pawn, out destination, out cell)) return false;
            }
            else
            {
                try { destination = GetOrCreate(source); }
                catch (Exception error) { Log.Error("[Kamui] Map generation failed: " + error); return false; }
                cell = KamuiDimensionUtility.Arrival(destination, true);
            }
            var visualOrigin = KamuiCastVisuals.CaptureCenter(pawn);
            if (!KamuiDimensionUtility.TryMove(pawn, destination, cell)) return false;
            KamuiCastVisuals.Transfer(pawn,source,visualOrigin); KamuiCastVisuals.Eye(pawn);
            if (!KamuiDimensionUtility.IsDimension(source)) Remember(pawn, source, origin);
            else { captured.Remove(pawn); returns.RemoveAll(p => p.pawn == pawn); }
            if (pawn.Faction == Faction.OfPlayer)
            {
                Current.Game.CurrentMap = destination;
                Find.Selector.ClearSelection();
                Find.Selector.Select(pawn);
                CameraJumper.TryJump(pawn);
            }
            return true;
        }

        internal void PortalTransit(Pawn pawn, Map source, IntVec3 origin)
        {
            if (!KamuiDimensionUtility.IsDimension(source)) Remember(pawn, source, origin);
            else { captured.Remove(pawn); returns.RemoveAll(p => p.pawn == pawn); }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref captured, "kamuiMapCaptives", LookMode.Reference);
            Scribe_Collections.Look(ref returns, "kamuiReturnPoints", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                captured = (captured ?? new List<Thing>()).Where(t => t != null).Distinct().ToList();
                returns = (returns ?? new List<KamuiReturnPoint>()).Where(p => p?.pawn != null).ToList();
            }
        }
    }

    internal static class KamuiDimensionUtility
    {
        internal static GameComponent_KamuiDimension Registry => (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_KamuiDimension>(Current.Game));
        internal static bool IsDimension(Map map) => map?.Parent is KamuiMapParent;
        internal static bool HasKamui(Pawn pawn) => MangekyoTechniqueUtility.TechniqueComps(pawn).Any(c => c.HasTechnique(MangekyoTechnique.Kamui)) ||
            MangekyoTechniqueUtility.SelectRinneganEye(pawn, MangekyoTechnique.Kamui) != null;
        internal static bool GroundCargo(Thing thing, Map map) => thing != null && !thing.Destroyed && thing.Spawned &&
            thing.Map == map && ((!(thing is Building) && (thing is Pawn || thing.def.category == ThingCategory.Item))||NinjutsuSystem.MokutonInteractions.Construct(thing)!=null);
        internal static bool Friendly(Pawn caster, Thing thing) => thing == caster || caster?.Faction != null && thing?.Faction == caster.Faction;
        internal static IntVec3 Arrival(Map map, bool friendly) => (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiEnvironment>(map))?.Arrival(friendly) ?? map?.Center ?? IntVec3.Invalid;
        internal static bool CanArrive(Thing thing, Map map, IntVec3 cell)
        {
            if (map == null || !cell.InBounds(map) || cell.x < 2 || cell.z < 2 || cell.x >= map.Size.x - 2 || cell.z >= map.Size.z - 2 ||
                !cell.Standable(map) || cell.GetFirstPawn(map) != null || cell.GetEdifice(map) != null || cell.GetThingList(map).Any(t => t is Thing_KamuiPortal)) return false;
            return !(thing is Pawn p) || (!NinjutsuSystem.WaterCloneUtility.IsWater(p) || NinjutsuSystem.WaterCloneUtility.WaterCell(map, cell));
        }
        internal static bool FindCell(Thing thing, Map map, IntVec3 near, out IntVec3 cell)
        {
            cell = IntVec3.Invalid;
            if (map == null) return false;
            if (!near.InBounds(map)) near = map.Center;
            if (CanArrive(thing, map, near)) { cell = near; return true; }
            // Never use WipeMode to make room: people, walls and loot already in the dimension survive.
            foreach (IntVec3 candidate in map.AllCells.OrderBy(c => c.DistanceToSquared(near)))
                if (CanArrive(thing, map, candidate)) { cell = candidate; return true; }
            return false;
        }
        internal static bool TryMove(Thing thing, Map destination, IntVec3 near)
        {
            if(NinjutsuSystem.MokutonInteractions.Construct(thing)!=null)return destination!=null&&thing.Spawned&&NinjutsuSystem.MokutonInteractions.Dispel(thing);
            if (thing == null || thing.Destroyed || (thing.ParentHolder != null && !thing.Spawned) ||
                !FindCell(thing, destination, near, out IntVec3 cell)) return false;
            Map source = thing.Map;
            IntVec3 previous = thing.Position;
            Rot4 rotation = thing.Rotation;
            try
            {
                if (thing is Pawn pawn)
                {
                    pawn.GetLord()?.Notify_PawnLost(pawn, PawnLostCondition.ExitedMap);
                    pawn.jobs?.StopAll();
                }
                if (thing.Spawned) thing.DeSpawn();
                GenSpawn.Spawn(thing, cell, destination, rotation, WipeMode.Vanish);
                return thing.Spawned && thing.Map == destination;
            }
            catch (Exception error)
            {
                Log.Error("[Kamui] Transfer failed; restoring original location: " + error);
                if (thing.Spawned && thing.Map == destination) return true;
                if (!thing.Spawned && source != null) GenSpawn.Spawn(thing, previous, source, rotation, WipeMode.Vanish);
                return false;
            }
        }
    }

    public class CompProperties_KamuiTravel : CompProperties_AbilityEffect
    { public CompProperties_KamuiTravel() => compClass = typeof(CompAbilityEffect_KamuiTravel); }
    public class CompAbilityEffect_KamuiTravel : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            Pawn pawn = parent.pawn;
            if (!KamuiDimensionUtility.HasKamui(pawn)) { reason = NinjutsuSystem.NinjaLocalization.T("SC_KamuiRequiresEye"); return true; }
            if (KamuiDimensionUtility.IsDimension(pawn.Map) &&
                KamuiDimensionUtility.Registry?.Destination(pawn, out _, out _) != true)
            { reason = NinjutsuSystem.NinjaLocalization.T("SC_KamuiNoReturn"); return true; }
            reason = null; return false;
        }
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            if (KamuiDimensionUtility.Registry?.Travel(parent.pawn) == true)
                MangekyoTechniqueUtility.TechniqueComps(parent.pawn).FirstOrDefault(c => c.HasTechnique(MangekyoTechnique.Kamui))?.AddStrain(1);
            else Messages.Message(NinjutsuSystem.NinjaLocalization.T("SC_KamuiTransferFailed"), MessageTypeDefOf.RejectInput, false);
        }
    }

    // Pocket maps already disable edge routes. Also guard direct escape/caravan calls.
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ExitMap))]
    internal static class KamuiBlockExitPatch
    { internal static bool Prefix(Pawn __instance) => !KamuiDimensionUtility.IsDimension(__instance.MapHeld); }

    [HarmonyPatch]
    internal static class KamuiBlockCaravanPatch
    {
        static IEnumerable<MethodBase> TargetMethods() => typeof(CaravanExitMapUtility).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.Name == "ExitMapAndCreateCaravan" || m.Name == "ExitMapAndJoinOrCreateCaravan");
        static bool Prefix(object[] __args) => !__args.Any(a => a is Pawn p ? KamuiDimensionUtility.IsDimension(p.MapHeld) :
            a is IEnumerable<Pawn> ps && ps.Any(v => KamuiDimensionUtility.IsDimension(v.MapHeld)));
    }

    [HarmonyPatch(typeof(CompLaunchable), nameof(CompLaunchable.CanLaunch))]
    internal static class KamuiBlockLaunchPatch
    {
        static bool Prefix(CompLaunchable __instance, ref AcceptanceReport __result)
        {
            if (!KamuiDimensionUtility.IsDimension(__instance.parent.MapHeld)) return true;
            __result = NinjutsuSystem.NinjaLocalization.T("SC_KamuiCannotLeave"); return false;
        }
    }
}
