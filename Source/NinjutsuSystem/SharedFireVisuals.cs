using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class SharedFireVisuals
    {
        internal static void Glow(Vector3 position, Map map, float scale) =>
            Emit("NS_SharedFireGlow", position, map, Vector3.one * FirePresentationRules.GlowSize(scale), true);

        internal static void Hold(Vector3 position, Map map, float scale, int until, bool impact = false)
        {
            if (map == null || !position.ToIntVec3().InBounds(map)) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SharedFireVisuals>(map)).Hold(position, scale, until, impact);
        }

        internal static void Impact(Vector3 position, Map map, float scale, int duration = 72) =>
            Hold(position, map, scale, Find.TickManager.TicksGame + duration, true);

        internal static void Emit(string defName, Vector3 position, Map map, Vector3 size,
            bool glow, float angle = 0f)
        {
            if (map == null || !position.ToIntVec3().InBounds(map)) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SharedFireVisuals>(map)).Request(
                defName, position, size, glow, angle);
        }
    }

    public sealed class MapComponent_SharedFireVisuals : MapComponent
    {
        private struct Sample
        {
            internal string defName;
            internal Vector3 position, size;
            internal float angle;
            internal float opacity;
            internal int key;
        }
        private struct AreaSample { internal Vector3 position; internal float size; internal bool impact; }
        private readonly FireVisualQueue<Sample> queue = new FireVisualQueue<Sample>();
        private readonly FireAreaVisuals<AreaSample> areas = new FireAreaVisuals<AreaSample>();
        private readonly FireSurfaceVisual surface = new FireSurfaceVisual();
        private MapComponent_ElementalPressure pressure;

        public MapComponent_SharedFireVisuals(Map map) : base(map) { }

        internal void Request(string defName, Vector3 position, Vector3 size, bool glow, float angle)
        {
            if (!glow) { size.x = Mathf.Max(1.45f, size.x); size.z = Mathf.Max(1.45f, size.z); }
            IntVec3 cell = position.ToIntVec3();
            int layer = defName == "NS_GreatFireballBurst" ? 4 : glow ? 0 : 1;
            int key = FirePresentationRules.Key(cell.z * map.Size.x + cell.x, layer);
            queue.Request(key, Mathf.Max(size.x, size.z), new Sample {
                defName = defName, position = position, size = size, angle = angle, opacity = 1f, key = key
            }, Find.TickManager.TicksGame);
        }

        internal void Hold(Vector3 position, float size, int until, bool impact)
        {
            IntVec3 cell = position.ToIntVec3();
            AreaSample sample = new AreaSample { position = position, size = size, impact = impact };
            areas.Hold((cell.z * map.Size.x + cell.x) * 2 + (impact ? 1 : 0), size,
                sample, Find.TickManager.TicksGame, until);
            RefreshArea(sample, Mathf.Clamp01((until - Find.TickManager.TicksGame) / (float)FirePresentationRules.FadeTicks));
        }

        internal void Extinguish(IntVec3 cell)
        {
            int key = cell.z * map.Size.x + cell.x;
            areas.Remove(key * 2); areas.Remove(key * 2 + 1);
            for (int layer = 0; layer < 6; layer++) queue.Remove(FirePresentationRules.Key(key, layer));
            surface.Remove(key);
        }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % FirePresentationRules.RefreshTicks == 0 && areas.Count > 0) areas.Refresh(now, RefreshArea);
            if (now % 2 == 0 && queue.Count > 0) queue.Flush(now, Emit);
        }

        private void RefreshArea(AreaSample area, float fade)
        {
            IntVec3 cell = area.position.ToIntVec3();
            pressure ??= (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map));
            if (pressure.HasWater(cell)) return;
            int cellKey = cell.z * map.Size.x + cell.x;
            int layer = area.impact ? 4 : 2;
            int now = Find.TickManager.TicksGame;
            float glowSize = FirePresentationRules.GlowSize(area.size);
            float flameSize = FirePresentationRules.FlameSize(area.size);
            queue.Request(FirePresentationRules.Key(cellKey, layer), glowSize, new Sample {
                defName = "NS_SharedFireGlow", position = area.position, size = new Vector3(glowSize, 1f, glowSize), opacity = fade,
                key = FirePresentationRules.Key(cellKey, layer)
            }, now);
            queue.Request(FirePresentationRules.Key(cellKey, layer + 1), flameSize, new Sample {
                defName = "NS_SharedFireFlame", position = area.position, size = new Vector3(flameSize, 1f, flameSize), opacity = fade,
                key = FirePresentationRules.Key(cellKey, layer + 1)
            }, now);
        }

        private void Emit(Sample sample)
        {
            float size = Mathf.Max(sample.size.x, sample.size.z);
            // The old glow multiplier belonged to its soft texture, not the
            // solid flame body. Retain the approved footprint when converting.
            if (sample.defName == "NS_SharedFireGlow") size /= 3.5f;
            surface.Submit(sample.key, sample.position, size, sample.opacity, Find.TickManager.TicksGame);
        }

        public override void MapComponentDraw() => surface.Draw(Find.TickManager.TicksGame);

        // Transient rendering data: never saved or shared between maps.
        public override void MapRemoved() { queue.Clear(); areas.Clear(); surface.Clear(); }
    }
}
