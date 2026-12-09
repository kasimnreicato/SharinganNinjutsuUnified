using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // Pure water graph: diagonal movement may not cut through a dry corner.
    public sealed class WaterCloneGrid
    {
        private readonly bool[] water;
        private readonly int width, height;
        private readonly int[] regions;
        private readonly int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        private readonly int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };
        public WaterCloneGrid(int width, int height, bool[] water)
        {
            this.width = width; this.height = height; this.water = water; regions = new int[water.Length];
            int region = 0;
            for (int i = 0; i < water.Length; i++)
            {
                if (!water[i] || regions[i] != 0) continue;
                Queue<int> queue = new Queue<int>(); queue.Enqueue(i); regions[i] = ++region;
                while (queue.Count > 0) foreach (int n in Neighbors(queue.Dequeue()))
                    if (regions[n] == 0) { regions[n] = region; queue.Enqueue(n); }
            }
        }
        private IEnumerable<int> Neighbors(int i)
        {
            int x = i % width, z = i / width;
            for (int d = 0; d < 8; d++)
            {
                int nx = x + dx[d], nz = z + dz[d];
                if (nx < 0 || nz < 0 || nx >= width || nz >= height) continue;
                int n = nz * width + nx;
                if (!water[n] || (d >= 4 && (!water[z * width + nx] || !water[nz * width + x]))) continue;
                yield return n;
            }
        }
        public bool Connected(int a, int b) => a >= 0 && b >= 0 && a < water.Length && b < water.Length && regions[a] != 0 && regions[a] == regions[b];
        public List<int> Route(int start, IEnumerable<int> goals)
        {
            HashSet<int> targets = new HashSet<int>(goals.Where(g => Connected(start, g)));
            if (targets.Count == 0) return null;
            int[] previous = new int[water.Length]; for (int i = 0; i < previous.Length; i++) previous[i] = -1;
            Queue<int> queue = new Queue<int>(); queue.Enqueue(start); previous[start] = start;
            while (queue.Count > 0)
            {
                int here = queue.Dequeue();
                if (targets.Contains(here))
                {
                    List<int> route = new List<int>();
                    while (here != start) { route.Add(here); here = previous[here]; }
                    route.Add(start); return route; // PawnPath consumes nodes in reverse order.
                }
                foreach (int n in Neighbors(here)) if (previous[n] == -1) { previous[n] = here; queue.Enqueue(n); }
            }
            return null;
        }
    }

    public class MapComponent_WaterClonePaths : MapComponent
    {
        private WaterCloneGrid grid;
        private int builtAt = -1000, builtWaterRevision=-1;
        public MapComponent_WaterClonePaths(Map map) : base(map) { }
        private WaterCloneGrid Grid
        {
            get
            {
                int now = Find.TickManager.TicksGame;
                var water=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map));
                int waterRevision=water?.WaterRevision??0;
                if (grid == null || now - builtAt >= 60 || waterRevision!=builtWaterRevision)
                {
                    bool[] cells = new bool[map.cellIndices.NumGridCells];
                    for (int i = 0; i < cells.Length; i++) cells[i] = WaterCloneUtility.WaterCellWithSource(map,map.cellIndices.IndexToCell(i),water);
                    grid = new WaterCloneGrid(map.Size.x, map.Size.z, cells); builtAt = now;builtWaterRevision=waterRevision;
                }
                return grid;
            }
        }
        private IEnumerable<IntVec3> Goals(LocalTargetInfo target, PathEndMode mode)
        {
            if (!target.IsValid || !target.Cell.InBounds(map)) yield break;
            if (mode == PathEndMode.OnCell) { if (WaterCloneUtility.WaterCell(map, target.Cell)) yield return target.Cell; yield break; }
            // Native touch criteria preserve building footprints and legal melee corners.
            CellRect rect = target.HasThing ? target.Thing.OccupiedRect().ExpandedBy(1) : CellRect.SingleCell(target.Cell).ExpandedBy(1);
            foreach (IntVec3 c in rect)
                if (WaterCloneUtility.WaterCell(map, c) && ReachabilityImmediate.CanReachImmediate(c, target, map, mode, null)) yield return c;
        }
        public bool CanReach(IntVec3 start, LocalTargetInfo target, PathEndMode mode) => WaterCloneUtility.WaterCell(map, start) &&
            Goals(target, mode).Any(c => Grid.Connected(map.cellIndices.CellToIndex(start), map.cellIndices.CellToIndex(c)));
        public PawnPath FindPath(IntVec3 start, LocalTargetInfo target, PathEndMode mode)
        {
            if (!WaterCloneUtility.WaterCell(map, start)) return PawnPath.NotFound;
            List<int> route = Grid.Route(map.cellIndices.CellToIndex(start), Goals(target, mode).Select(c => map.cellIndices.CellToIndex(c)));
            if (route == null) return PawnPath.NotFound;
            PawnPath path = new PawnPath(); foreach (int i in route) path.AddNode(map.cellIndices.IndexToCell(i));
            AccessTools.Field(typeof(PawnPath), "curNodeIndex").SetValue(path, route.Count - 1);
            AccessTools.Field(typeof(PawnPath), "totalCostInt").SetValue(path, (float)((route.Count - 1) * 13));
            AccessTools.Field(typeof(PawnPath), "inUse").SetValue(path, true);
            return path;
        }
    }
    internal static class WaterClonePathScope { [ThreadStatic] internal static Pawn pawn; }
    [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.StartPath))]
    internal static class WaterCloneStartPathScope
    {
        private static void Prefix(Pawn ___pawn, out Pawn __state) { __state = WaterClonePathScope.pawn; WaterClonePathScope.pawn = ___pawn; }
        private static Exception Finalizer(Exception __exception, Pawn __state) { WaterClonePathScope.pawn = __state; return __exception; }
    }
    [HarmonyPatch(typeof(Reachability), nameof(Reachability.CanReach), new Type[] { typeof(IntVec3), typeof(LocalTargetInfo), typeof(PathEndMode), typeof(TraverseParms) })]
    internal static class WaterCloneReachability
    {
        private static bool Prefix(Map ___map, IntVec3 start, LocalTargetInfo dest, PathEndMode peMode, TraverseParms traverseParams, ref bool __result)
        {
            Pawn pawn = traverseParams.pawn ?? WaterClonePathScope.pawn;
            if (!WaterCloneUtility.IsWater(pawn) || pawn.Map != ___map) return true;
            __result = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_WaterClonePaths>(___map)).CanReach(start, dest, peMode); return false;
        }
    }
    [HarmonyPatch(typeof(GenGrid), nameof(GenGrid.WalkableBy))]
    internal static class WaterCloneWalkable
    {
        private static bool Prefix(IntVec3 c, Map map, Pawn pawn, ref bool __result)
        { if (!WaterCloneUtility.IsWater(pawn)) return true; __result = WaterCloneUtility.WaterCell(map, c); return false; }
    }
    [HarmonyPatch(typeof(PathFinder), nameof(PathFinder.PushRequest))]
    internal static class WaterClonePathRequest
    {
        private static bool Prefix(PathRequest request)
        {
            if (!WaterCloneUtility.IsWater(request.pawn)) return true;
            request.Resolve((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_WaterClonePaths>(request.map)).FindPath(request.Start, request.Target, request.EndMode)); return false;
        }
    }
    [HarmonyPatch]
    internal static class WaterCloneImmediatePath
    {
        private static MethodBase TargetMethod() => AccessTools.GetDeclaredMethods(typeof(PathFinder))
            .First(m => m.Name == "FindPathNow" && m.GetParameters().Any(p => p.ParameterType == typeof(TraverseParms)));
        private static bool Prefix(Map ___map, IntVec3 start, LocalTargetInfo target, TraverseParms traverseParms, PathEndMode peMode, ref PawnPath __result)
        {
            if (!WaterCloneUtility.IsWater(traverseParms.pawn)) return true;
            __result = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_WaterClonePaths>(___map)).FindPath(start, target, peMode); return false;
        }
    }
    [HarmonyPatch(typeof(Pawn_PathFollower), "CostToMoveIntoCell", new Type[] { typeof(Pawn), typeof(IntVec3) })]
    internal static class WaterCloneMoveCost
    {
        private static bool Prefix(Pawn pawn, IntVec3 c, ref float __result)
        {
            if (!WaterCloneUtility.IsWater(pawn)) return true;
            __result = (c.x != pawn.Position.x && c.z != pawn.Position.z ? pawn.TicksPerMoveDiagonal : pawn.TicksPerMoveCardinal) + 13;
            LocomotionUrgency urgency = pawn.CurJob?.locomotionUrgency ?? LocomotionUrgency.Jog;
            if (urgency == LocomotionUrgency.Amble) __result = Math.Max(60, __result * 3);
            if (urgency == LocomotionUrgency.Walk) __result = Math.Max(50, __result * 2);
            if (urgency == LocomotionUrgency.Sprint) __result *= .75f;
            return false;
        }
    }
}
