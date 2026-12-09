using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class SharedWaterVisuals
    {
        internal static void Static(string defName, Vector3 position, Map map, float scale) =>
            Request(defName, position, map, scale, Vector3.zero, false, 0f);
        internal static void Ripple(Vector3 position, Map map, float scale, float speed) =>
            Request(null, position, map, scale, Vector3.zero, true, speed);
        internal static void Spray(Vector3 position, Map map, float scale, Vector3 velocity, bool foam) =>
            Request(foam ? "NS_WaterArtFoam" : "NS_WaterArtFlow", position, map, scale, velocity, false, foam ? 35f : -20f);
        private static void Request(string name, Vector3 position, Map map, float scale, Vector3 velocity, bool ripple, float rate)
        {
            if (map == null || !position.ToIntVec3().InBounds(map)) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SharedWaterVisuals>(map)).Request(name, position, scale, velocity, ripple, rate);
        }
    }

    // One accumulated frame for water meshes: keep the largest/most visible
    // sample at each cell and visual layer, preserving the original rotation.
    internal sealed class WaterMeshBatch
    {
        private struct Sample
        {
            internal Vector2 size;
            internal Vector3 position;
            internal Quaternion rotation;
            internal Material material;
            internal float opacity;
        }
        private readonly SpatialVisualBatch<Sample> batch = new SpatialVisualBatch<Sample>();
        private MaterialPropertyBlock tint;
        internal void Clear() => batch.Clear();
        internal void Add(Map map, int layer, Vector2 size, Vector3 position, Quaternion rotation, Material material, float opacity = 1f)
        {
            IntVec3 cell = position.ToIntVec3();
            if (!cell.InBounds(map) || material == null) return;
            int key = (cell.z * map.Size.x + cell.x) * 64 + layer;
            batch.Add(key, size.x * size.y * opacity, new Sample {
                size = size, position = position, rotation = rotation, material = material, opacity = opacity
            });
        }
        internal void Draw() => batch.Draw(DrawSample);
        private void DrawSample(Sample sample)
        {
            if (sample.opacity >= .999f)
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(sample.position, sample.rotation,
                    new Vector3(sample.size.x, 1f, sample.size.y)), sample.material, 0);
            else
            {
                Color color = sample.material.color; color.a *= sample.opacity;
                tint ??= new MaterialPropertyBlock();
                tint.SetColor("_Color", color);
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(sample.position, sample.rotation,
                    new Vector3(sample.size.x, 1f, sample.size.y)), sample.material, 0, null, 0, tint);
            }
        }
    }

    public sealed class MapComponent_SharedWaterVisuals : MapComponent
    {
        private struct Sample
        {
            internal string name;
            internal Vector3 position, velocity;
            internal float scale, rate;
            internal bool ripple;
        }
        private readonly FireVisualQueue<Sample> queue = new FireVisualQueue<Sample>();
        private readonly Dictionary<string, FleckDef> definitions = new Dictionary<string, FleckDef>();
        private readonly HashSet<Building_WaterWall> walls = new HashSet<Building_WaterWall>();
        private readonly WaterMeshBatch wallMeshes = new WaterMeshBatch();
        private readonly WaterArtMeshDrawer wallDrawer = new WaterArtMeshDrawer();
        public MapComponent_SharedWaterVisuals(Map map) : base(map) { }
        internal void Register(Building_WaterWall wall) => walls.Add(wall);
        internal void Unregister(Building_WaterWall wall) => walls.Remove(wall);
        internal void Request(string name, Vector3 position, float scale, Vector3 velocity, bool ripple, float rate)
        {
            IntVec3 cell = position.ToIntVec3();
            int layer = ripple || name == "WaterSplash" ? 0 : name == "GroundWaterSplash" ? 1 : name == "NS_WaterArtFoam" ? 3 : 2;
            queue.Request((cell.z * map.Size.x + cell.x) * 4 + layer, scale,
                new Sample { name = name, position = position, scale = scale, velocity = velocity, ripple = ripple, rate = rate },
                Find.TickManager.TicksGame);
        }
        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 2 == 0 && queue.Count > 0) queue.Flush(now, Emit);
        }
        private void Emit(Sample sample)
        {
            if (sample.ripple) { FleckMaker.WaterSplash(sample.position, map, sample.scale, sample.rate); return; }
            if (!definitions.TryGetValue(sample.name, out FleckDef def))
            { def = DefDatabase<FleckDef>.GetNamedSilentFail(sample.name); definitions[sample.name] = def; }
            if (def == null) return;
            FleckCreationData data = FleckMaker.GetDataStatic(sample.position, map, def, sample.scale);
            data.velocity = sample.velocity;
            data.rotation = sample.velocity.sqrMagnitude > .001f ? Mathf.Atan2(sample.velocity.x, sample.velocity.z) * Mathf.Rad2Deg : 0f;
            data.rotationRate = sample.rate;
            map.flecks.CreateFleck(data);
        }
        public override void MapComponentDraw()
        {
            wallMeshes.Clear();
            wallDrawer.Clear();
            foreach (Building_WaterWall wall in walls)
                if (wall.Spawned && wall.Map == map) wall.QueueVisual(wallDrawer);
            wallDrawer.Draw();
            wallMeshes.Draw();
        }
        public override void MapRemoved() { queue.Clear(); definitions.Clear(); walls.Clear(); wallMeshes.Clear(); wallDrawer.Dispose(); }
    }
}
