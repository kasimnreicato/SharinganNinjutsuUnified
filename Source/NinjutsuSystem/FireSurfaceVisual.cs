using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Transient visual ownership, indexed by cell/layer rather than caster.
    // A surviving small hit does not inherit an expired large flight trail.
    internal sealed class FireSurfaceState
    {
        internal struct Patch
        {
            internal Vector3 position;
            internal float size, opacity;
            internal int until;
        }
        private readonly Dictionary<int, Patch> channels = new Dictionary<int, Patch>();
        private readonly List<int> expired = new List<int>();
        internal readonly Dictionary<int, Patch> visible = new Dictionary<int, Patch>();
        internal int Count => channels.Count;
        internal void Submit(int key, Vector3 position, float size, float opacity, int now)
        {
            if (!(size > 0f) || float.IsInfinity(size) || !(opacity > 0f)) return;
            channels[key] = new Patch { position = position, size = Math.Min(size, 24f),
                opacity = Math.Min(opacity, 1f), until = now + 18 };
        }
        internal void Snapshot(int now)
        {
            visible.Clear(); expired.Clear();
            foreach (var pair in channels)
            {
                Patch patch = pair.Value;
                if (patch.until <= now) { expired.Add(pair.Key); continue; }
                patch.opacity *= Math.Min(1f, (patch.until - now) / 12f);
                int cell = pair.Key / 6;
                if (!visible.TryGetValue(cell, out Patch other)) visible.Add(cell, patch);
                else
                {
                    // One surface per cell even when flight, sea and impact meet.
                    if (patch.size > other.size) { other.position = patch.position; other.size = patch.size; }
                    other.opacity = Math.Max(other.opacity, patch.opacity);
                    visible[cell] = other;
                }
            }
            foreach (int key in expired) channels.Remove(key);
        }
        internal void Remove(int cell)
        {
            for (int layer = 0; layer < 6; layer++) channels.Remove(cell * 6 + layer);
            visible.Remove(cell);
        }
        internal void Clear() { channels.Clear(); visible.Clear(); expired.Clear(); }
    }

    internal static class FireSurfaceGeometry
    {
        internal const int Segments = 24;
        internal const int CellsPerMesh = 256;
        internal static Vector3 Outline(int index, float phase)
        {
            float angle = index * Mathf.PI * 2f / Segments;
            float x = Mathf.Sin(angle), z = Mathf.Cos(angle);
            float ripple = 1f + .09f * Mathf.Sin(angle * 5f + phase)
                + .055f * Mathf.Sin(angle * 9f - phase * 1.3f);
            // Rounded base and several curled tips: no rectangular billboard edge.
            float tip = Mathf.Max(0f, z);
            return new Vector3(x * .5f * ripple + tip * tip * Mathf.Sin(phase) * .13f,
                0f, z * .5f * ripple * (1f + tip * .65f));
        }
    }

    // Explicit geometry and vertex alpha avoid dependence on the native BlastFlame
    // texture, particle budget and repeated per-cell quads. No damage lives here.
    internal sealed class FireSurfaceVisual
    {
        private sealed class Chunk
        {
            internal Mesh mesh;
            internal readonly List<Vector3> vertices = new List<Vector3>();
            internal readonly List<Vector2> uv = new List<Vector2>();
            internal readonly List<Color> colors = new List<Color>();
            internal readonly List<int> triangles = new List<int>();
            internal void Reset() { vertices.Clear(); uv.Clear(); colors.Clear(); triangles.Clear(); }
            internal void Upload()
            {
                if (mesh == null) mesh = new Mesh();
                mesh.Clear(); mesh.SetVertices(vertices); mesh.SetUVs(0, uv);
                mesh.SetColors(colors); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
            }
            internal void Vertex(Vector3 position, Color color)
            { vertices.Add(position); colors.Add(color); uv.Add(new Vector2(.5f, .5f)); }
        }
        internal readonly FireSurfaceState state = new FireSurfaceState();
        private readonly List<Chunk> chunks = new List<Chunk>();
        private Material material;
        private int builtAt = int.MinValue, activeChunks;
        private bool dirty;
        private CellRect lastView;
        private bool hasView;
        internal void Submit(int key, Vector3 position, float size, float opacity, int now)
        { state.Submit(key, position, size, opacity, now); dirty = true; }
        internal void Remove(int cell) { state.Remove(cell); dirty = true; builtAt = int.MinValue; }
        internal void Draw(int now)
        {
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(24);
            if (builtAt == int.MinValue || now < builtAt || now - builtAt >= 3 || !hasView || !lastView.Equals(view) || (dirty && activeChunks == 0)) Rebuild(now, view);
            if (activeChunks == 0) return;
            if (material == null) material = MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.Transparent, Color.white);
            for (int i = 0; i < activeChunks; i++)
                Graphics.DrawMesh(chunks[i].mesh, Matrix4x4.identity, material, 0);
        }
        private void Rebuild(int now, CellRect view)
        {
            state.Snapshot(now); builtAt = now; dirty = false; activeChunks = 0;
            lastView = view; hasView = true;
            foreach (Chunk chunk in chunks) chunk.Reset();
            int count = 0;
            foreach (var pair in state.visible)
            {
                if (!view.Contains(pair.Value.position.ToIntVec3())) continue;
                int index = count++ / FireSurfaceGeometry.CellsPerMesh;
                if (index >= chunks.Count) chunks.Add(new Chunk());
                activeChunks = index + 1;
                var patch = pair.Value;
                int hash = unchecked(pair.Key * 1103515245 + 12345);
                float phase = (hash & 1023) * .031f + now * .17f;
                Vector3 center = patch.position;
                center.x += (((hash >> 10) & 255) / 255f - .5f) * .42f;
                center.z += (((hash >> 18) & 255) / 255f - .5f) * .42f;
                float size = Mathf.Max(1.8f, patch.size) * (1f + .07f * Mathf.Sin(phase * 1.7f));
                center.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                // Soft orange border and a gold core, with no opaque white fill.
                AddFlame(chunks[index], center, size * 1.17f, phase,
                    Visuals215.PreviewLook.Fire(new Color(1f, .19f, .015f, .48f * patch.opacity)), .7f);
                center.y += .001f;
                AddFlame(chunks[index], center, size * .74f, phase + .45f,
                    Visuals215.PreviewLook.Fire(new Color(1f, .73f, .12f, .82f * patch.opacity)), .55f);
            }
            for (int i = 0; i < activeChunks; i++) chunks[i].Upload();
        }
        private static void AddFlame(Chunk chunk, Vector3 center, float size, float phase, Color color, float solid)
        {
            int first = chunk.vertices.Count;
            chunk.Vertex(center, color);
            for (int i = 0; i < FireSurfaceGeometry.Segments; i++)
                chunk.Vertex(center + FireSurfaceGeometry.Outline(i, phase) * (size * solid), color);
            Color edge = color; edge.a = 0f;
            for (int i = 0; i < FireSurfaceGeometry.Segments; i++)
                chunk.Vertex(center + FireSurfaceGeometry.Outline(i, phase) * size, edge);
            for (int i = 0; i < FireSurfaceGeometry.Segments; i++)
            {
                int a = first + 1 + i, b = first + 1 + (i + 1) % FireSurfaceGeometry.Segments;
                int c = a + FireSurfaceGeometry.Segments, d = b + FireSurfaceGeometry.Segments;
                // Clockwise outline on XZ gives upward-facing triangles.
                chunk.triangles.Add(first); chunk.triangles.Add(a); chunk.triangles.Add(b);
                chunk.triangles.Add(a); chunk.triangles.Add(c); chunk.triangles.Add(d);
                chunk.triangles.Add(a); chunk.triangles.Add(d); chunk.triangles.Add(b);
            }
        }
        internal void Clear()
        {
            state.Clear();
            foreach (Chunk chunk in chunks) if (chunk.mesh != null) UnityEngine.Object.Destroy(chunk.mesh);
            chunks.Clear(); activeChunks = 0; builtAt = int.MinValue; dirty = false; hasView = false;
        }
    }
}
