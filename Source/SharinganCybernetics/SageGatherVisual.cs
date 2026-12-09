using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class MapComponent_SageGatherVisual : MapComponent
    {
        private const int FadeTicks = 24;
        private const int Segments = 36;
        private sealed class Gather
        {
            public Pawn Pawn;
            public int BeginTick, LastTick;
            public float Energy;
        }

        private readonly List<Gather> gathers = new List<Gather>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();
        private Mesh mesh;
        private Material material;
        private int paintedAt = int.MinValue;
        private CellRect paintedView;

        public MapComponent_SageGatherVisual(Map map) : base(map) { }

        internal void Touch(Pawn pawn, float energy)
        {
            int now = Find.TickManager.TicksGame;
            Gather state = gathers.Find(entry => entry.Pawn == pawn);
            if (state == null)
            {
                state = new Gather { Pawn = pawn, BeginTick = now };
                gathers.Add(state);
            }
            else if (now - state.LastTick > 3) state.BeginTick = now;
            state.LastTick = now;
            state.Energy = Mathf.Clamp01(energy);
        }

        public override void MapComponentDraw()
        {
            if (Find.CurrentMap != map || gathers.Count == 0) return;
            int now = Find.TickManager.TicksGame;
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(2);
            if (now != paintedAt || !view.Equals(paintedView))
            {
                paintedAt = now;
                paintedView = view;
                RewriteMesh(now, view);
            }
            if (vertices.Count == 0) return;
            material ??= MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.Transparent, Color.white);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
        }

        private void RewriteMesh(int now, CellRect view)
        {
            vertices.Clear();
            colors.Clear();
            uv.Clear();
            triangles.Clear();
            for (int i = gathers.Count - 1; i >= 0; i--)
            {
                Gather state = gathers[i];
                int idle = now - state.LastTick;
                if (idle > FadeTicks || state.Pawn.Map != map || state.Pawn.Dead)
                {
                    gathers.RemoveAt(i);
                    continue;
                }
                float age = (now - state.BeginTick) / 60f;
                float startup = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(age / 2.1f));
                float strength = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(state.Energy * 1.18f));
                float opacity = startup * (1f - Mathf.Clamp01((idle - 1) / (float)FadeTicks));
                float reach = Mathf.Lerp(6f, 52f, Mathf.Max(startup * .14f, strength));
                Vector3 center = state.Pawn.DrawPos;
                center.y = AltitudeLayer.MoteLow.AltitudeFor();
                if (!view.ExpandedBy(Mathf.CeilToInt(reach)).Contains(center.ToIntVec3())) continue;
                AddInflow(state, center, reach, age, strength, opacity, view);
                if (view.ExpandedBy(3).Contains(center.ToIntVec3()))
                    AddCore(center, age, strength, opacity);
            }
            if (vertices.Count == 0) return;
            if (mesh == null)
            {
                mesh = new Mesh { name = "SageEnergyGather" };
                mesh.MarkDynamic();
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
        }
        private void AddInflow(Gather state, Vector3 center, float reach, float age, float strength, float opacity, CellRect view)
        {
            int count = Mathf.RoundToInt(Mathf.Lerp(65, 980, strength));
            uint seed = unchecked((uint)state.Pawn.thingIDNumber * 2713u);
            for (int i = 0; i < count && vertices.Count < 62000; i++)
            {
                uint id = seed + (uint)i * 11;
                float period = Mathf.Lerp(1.45f, 3.8f, Noise(id + 1));
                float cycle = age / period + Noise(id + 2);
                float along = cycle - Mathf.Floor(cycle);
                float fade = Mathf.Clamp01(along * 10f) * Mathf.Clamp01((1f - along) * 5f);
                float angle = Noise(id + 3) * (2f * Mathf.PI) + along * Mathf.Lerp(-.32f, .32f, Noise(id + 4));
                float radius = Mathf.Lerp(reach * (.19f + .81f * Mathf.Sqrt(Noise(id + 5))), .55f, along * (.68f + .32f * along));
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector3 point = center + outward * radius;
                IntVec3 cell = point.ToIntVec3();
                if (!view.Contains(cell) || !cell.InBounds(map)) continue;

                float length = Mathf.Lerp(.2f, .95f, Noise(id + 6)) * Mathf.Lerp(.72f, 1.2f, strength);
                float width = Mathf.Lerp(.027f, .076f, Noise(id + 7));
                Color light = Color.Lerp(new Color(.31f, .68f, .91f), new Color(.77f, .92f, 1f), Noise(id + 8));
                light.a = fade * opacity * Mathf.Lerp(.33f, .84f, Noise(id + 9));
                AddStreak(point, outward, length, width, light);
            }
        }

        private void AddStreak(Vector3 point, Vector3 outward, float length, float width, Color light)
        {
            Vector3 cross = new Vector3(-outward.z, 0f, outward.x) * width;
            int start = vertices.Count;
            Color transparent = light; transparent.a = 0f;
            Vertex(point + outward * length, transparent);
            Vertex(point + cross, transparent);
            Vertex(point - outward * length * .17f, transparent);
            Vertex(point - cross, transparent);
            Vertex(point, light);
            for (int edge = 0; edge < 4; edge++)
                Triangle(start + 4, start + (edge + 1) % 4, start + edge);
        }

        private void AddCore(Vector3 center, float age, float strength, float opacity)
        {
            float radius = Mathf.Lerp(.94f, 2.2f, strength);
            for (int ring = 0; ring < 4; ring++)
                for (int i = 0; i < Segments; i++)
                {
                    float angle = i * (2f * Mathf.PI / Segments);
                    Vector3 outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    float ripple = 1f + .08f * Mathf.Sin(angle * 5f - age * 3f);
                    float distance = radius * ring / 3f * ripple;
                    var color = new Color(.33f + strength * .14f, .65f + strength * .1f, 1f,
                        opacity * (ring == 3 ? 0f : ring == 2 ? .13f : .36f));
                    Vertex(center + outward * distance, color);
                }
            int start = vertices.Count - Segments * 4;
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < Segments; i++)
                {
                    int a = start + ring * Segments + i;
                    int b = start + ring * Segments + (i + 1) % Segments;
                    Triangle(a, b + Segments, a + Segments);
                    Triangle(a, b, b + Segments);
                }
        }

        private void Vertex(Vector3 position, Color color)
        {
            vertices.Add(position);
            colors.Add(color);
            uv.Add(new Vector2(.5f, .5f));
        }

        private void Triangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        private static float Noise(uint id)
        {
            id = unchecked((id ^ (id >> 16)) * 0x7feb352d);
            id = unchecked((id ^ (id >> 15)) * 0x846ca68b);
            return (id & 0x00ffffffu) * (1f / 0x01000000);
        }

        public override void MapRemoved()
        {
            gathers.Clear();
            if (mesh != null) Object.Destroy(mesh);
        }
    }
}