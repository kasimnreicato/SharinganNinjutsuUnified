using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class BuddhaMarch
    {
        private const int StepTicks = 20;
        public static bool Handles(CompWoodConstruct source) => source?.Art?.art == WoodArt.Buddha;

        public static bool Order(CompWoodConstruct source, IntVec3 cell)
        {
            if (!Handles(source) || !source.Valid || !cell.InBounds(source.parent.Map)) return false;
            source.marchGoal = cell;
            source.combatTarget = null;
            source.manualOrder = false;
            source.marchLineEnd = IntVec3.Invalid;
            (source.parent as Pawn)?.jobs?.StopAll();
            return true;
        }

        internal static bool IsStepping(CompWoodConstruct source, int tick) =>
            source.marchPrevious.IsValid && tick >= source.marchTick && tick < source.marchTick + StepTicks;

        internal static Vector3 DrawPosition(CompWoodConstruct source, int tick)
        {
            if (!IsStepping(source, tick)) return source.parent.DrawPos;
            return Vector3.Lerp(source.marchPrevious.ToVector3Shifted(), source.parent.Position.ToVector3Shifted(),
                WoodMeshFrame.Smooth((tick - source.marchTick) / (float)StepTicks));
        }

        internal static void Advance(CompWoodConstruct source, int tick)
        {
            if (!Handles(source) || !(source.parent is Pawn pawn) || !source.Valid || pawn.Downed || source.salvo > 0 ||
                tick < source.bornTick + 30 || IsStepping(source, tick)) return;
            Map map = pawn.Map;
            if (source.marchGoal == pawn.Position) source.marchGoal = IntVec3.Invalid;
            bool explicitMove = source.marchGoal.InBounds(map);
            var enemy = source.combatTarget;
            if (!explicitMove && (enemy?.Spawned != true || enemy.Map != map || pawn.Position.DistanceToSquared(enemy.Position) <= 4)) return;
            IntVec3 goal = explicitMove ? source.marchGoal : enemy.Position;
            if (source.marchLineEnd != goal || source.marchLineStep >= LineLength(source.marchLineStart, goal))
            {
                source.marchLineStart = pawn.Position;
                source.marchLineEnd = goal;
                source.marchLineStep = 0;
            }

            int length = LineLength(source.marchLineStart, goal);
            if (length == 0) return;
            IntVec3 before = pawn.Position;
            int index = ++source.marchLineStep;
            IntVec3 next = LineCell(source.marchLineStart, goal, index, length);
            if ((next - before).LengthHorizontalSquared > 2)
            {
                // Recenter if an outside game effect moved the summon between steps.
                source.marchLineEnd = IntVec3.Invalid;
                return;
            }
            if (!next.InBounds(map) || next == before) return;

            // Clear diagonal corners that the foot crosses. Never touch items,
            // corpses or pawns, regardless of the size of the drawn statue.
            if (next.x != before.x && next.z != before.z)
            {
                LevelCell(map, new IntVec3(next.x, 0, before.z), false);
                LevelCell(map, new IntVec3(before.x, 0, next.z), false);
            }
            LevelCell(map, next, true);
            pawn.pather.StopDead();
            pawn.Position = next;
            pawn.Notify_Teleported(false, false);
            source.marchPrevious = before;
            source.marchTick = tick;
            WoodVisuals.At(map, WoodMotion.Erupt, next, 1.26f);
        }

        private static int LineLength(IntVec3 start, IntVec3 end) =>
            Math.Max(Math.Abs(end.x - start.x), Math.Abs(end.z - start.z));

        private static IntVec3 LineCell(IntVec3 start, IntVec3 end, int index, int length) => new IntVec3(
            Mathf.RoundToInt(Mathf.Lerp(start.x, end.x, index / (float)length)), 0,
            Mathf.RoundToInt(Mathf.Lerp(start.z, end.z, index / (float)length)));

        private static void LevelCell(Map map, IntVec3 cell, bool entered)
        {
            if (!cell.InBounds(map)) return;
            Building obstacle = cell.GetEdifice(map);
            if (obstacle != null && obstacle.def.destroyable && NinjutsuDestruction.Allows(obstacle) &&
                (obstacle.def.passability == Traversability.Impassable || obstacle is Building_Door))
            {
                if (obstacle.def.holdsRoof || obstacle.def.building?.isNaturalRock == true)
                    foreach (var occupied in obstacle.OccupiedRect())
                        if (occupied.InBounds(map) && occupied.Roofed(map)) map.roofGrid.SetRoof(occupied, null);
                obstacle.Destroy(DestroyMode.Vanish);
                WoodVisuals.At(map, WoodMotion.Break, cell, 1.30f);
            }
            if (entered && cell.Fogged(map)) map.fogGrid.Unfog(cell);
        }
    }
}
