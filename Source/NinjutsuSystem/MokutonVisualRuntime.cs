using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public enum WoodMotion { Erupt, Break, Pollen, Growth, Weave, Seal, Absorb, Palm, Fist, Sense }

    public static class WoodVisuals
    {
        public static void Emit(Map map, WoodMotion motion, Vector3 start, Vector3 end, float size, int delay = 0)
        {
            if (map == null || !end.ToIntVec3().InBounds(map) || !start.ToIntVec3().InBounds(map)) return;
            NinjaMapComponents225.Get<MapComponent_WoodMotion>(map).Emit(motion, start, end, size, delay);
        }

        public static void At(Map map, WoodMotion motion, IntVec3 cell, float size = 1f, int delay = 0) =>
            Emit(map, motion, cell.ToVector3Shifted(), cell.ToVector3Shifted(), size, delay);

        public static void Sites(Map map, IReadOnlyList<IntVec3> cells, WoodMotion motion, float size = 1f)
        {
            if (cells.Count == 0) return;
            int stride = Math.Max(1, (cells.Count + 23) / 24);
            for (int i = 0; i < cells.Count; i += stride)
                At(map, motion, cells[i], size, i * 25 / cells.Count);
        }
    }

    public sealed class MapComponent_WoodMotion : MapComponent
    {
        internal struct Cue
        {
            internal WoodMotion kind;
            internal Vector3 start, end;
            internal float size;
            internal int born, duration, seed;
        }

        private readonly List<Cue> cues = new List<Cue>(128);
        private readonly WoodMeshFrame frame = new WoodMeshFrame();
        private int serial;
        public int VisibleVertices { get; private set; }
        public MapComponent_WoodMotion(Map map) : base(map) { }

        internal void Emit(WoodMotion kind, Vector3 start, Vector3 end, float size, int delay)
        {
            int tick = Find.TickManager.TicksGame;
            if (cues.Count >= 160)
            {
                Prune(tick);
                if (cues.Count >= 160) cues.RemoveAt(0);
            }
            int lifetime = kind == WoodMotion.Pollen ? 92 : kind == WoodMotion.Palm ? 26 : 39;
            cues.Add(new Cue { kind = kind, start = start, end = end, born = tick + delay,
                duration = lifetime, size = Mathf.Clamp(size, .12f, 18f), seed = ++serial });
        }

        private void Prune(int tick) => cues.RemoveAll(c => c.born + c.duration <= tick);

        public override void MapComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            if (cues.Count > 0 && tick % 12 == 0) Prune(tick);
        }

        public override void MapRemoved() => frame.Dispose();

        public override void MapComponentDraw()
        {
            VisibleVertices = 0;
            if (Find.CurrentMap != map || Find.CameraDriver == null) return;
            int tick = Find.TickManager.TicksGame;
            int quality = Mokuton.Config.visualQuality;
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(12);
            frame.Reset();

            var manager = NinjaMapComponents225.Get<MapComponent_Mokuton>(map);
            foreach (var entry in manager.Active)
            {
                if (!(entry is CompWoodConstruct construct) || construct.Art == null || !construct.parent.Spawned) continue;
                Thing source = construct.parent;
                IntVec3 position = source.Position;
                if (!view.Contains(position) || position.Fogged(map)) continue;
                WoodMotionModels.Draw(frame, construct, tick, quality);
            }

            var splinter = DefDatabase<ThingDef>.GetNamedSilentFail("NS_WoodSplinterProjectile");
            if (splinter != null)
            {
                foreach (var shot in map.listerThings.ThingsOfDef(splinter))
                    if (view.Contains(shot.Position) && !shot.Position.Fogged(map) && shot is Projectile_WoodSplinter projectile)
                        projectile.DrawWood(frame, tick);
            }

            foreach (var cue in cues)
            {
                if (tick < cue.born || tick >= cue.born + cue.duration) continue;
                var origin = cue.start.ToIntVec3();
                var target = cue.end.ToIntVec3();
                if ((!view.Contains(origin) && !view.Contains(target)) || target.Fogged(map)) continue;
                WoodMotionParticles.Draw(frame, cue, (tick - cue.born) / (float)cue.duration, quality);
            }

            VisibleVertices = frame.VertexCount;
            frame.Draw();
        }
    }
}
