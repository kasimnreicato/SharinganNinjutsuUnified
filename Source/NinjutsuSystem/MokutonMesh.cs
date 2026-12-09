using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Shared vertex-colour pipeline, as with the elemental flow meshes.
    // The white material supplies colour only; silhouettes are geometry.
    internal sealed class WoodMeshFrame
    {
        private const int VertexLimit = 28000;
        private readonly List<Vector3> vertices = new List<Vector3>(4096);
        private readonly List<Vector2> uvs = new List<Vector2>(4096);
        private readonly List<Color> colors = new List<Color>(4096);
        private readonly List<int> triangles = new List<int>(6144);
        private Mesh mesh;
        private Material material;
        internal int VertexCount => vertices.Count;

        internal static readonly Color Bark = new Color(.31f, .15f, .067f);
        internal static readonly Color Oak = new Color(.58f, .30f, .12f);
        internal static readonly Color Cut = new Color(.94f, .62f, .29f);
        internal static readonly Color LeafGreen = new Color(.47f, .70f, .19f);
        internal static readonly Color Sap = new Color(.69f, .94f, .37f);

        internal void Reset()
        {
            vertices.Clear(); uvs.Clear(); colors.Clear(); triangles.Clear();
        }

        internal void Dispose()
        {
            if (mesh != null) Object.Destroy(mesh);
            mesh = null;
        }

        internal void Draw()
        {
            if (vertices.Count == 0) return;
            mesh ??= new Mesh();
            material ??= MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.Transparent, Color.white);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
        }

        private void Vertex(Vector3 point, Color color)
        {
            vertices.Add(point); colors.Add(color); uvs.Add(new Vector2(.5f, .5f));
        }

        private void Face(int a, int b, int c)
        {
            var first = vertices[b] - vertices[a];
            var second = vertices[c] - vertices[a];
            bool clockwise = first.z * second.x - first.x * second.z >= 0;
            triangles.Add(a); triangles.Add(clockwise ? b : c); triangles.Add(clockwise ? c : b);
        }

        internal void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ca, Color cb, Color cc, Color cd)
        {
            if (vertices.Count + 4 > VertexLimit) return;
            int i = vertices.Count;
            Vertex(a, ca); Vertex(b, cb); Vertex(c, cc); Vertex(d, cd);
            Face(i, i + 1, i + 2); Face(i, i + 2, i + 3);
        }

        internal void Line(Vector3 a, Vector3 b, float start, float end, Color first, Color last)
        {
            Vector3 side = Side(a, b);
            if (side.sqrMagnitude < .001f) return;
            Quad(a - side * start, a + side * start, b + side * end, b - side * end, first, first, last, last);
        }

        internal void Timber(Vector3 a, Vector3 b, float start, float end, float opacity, float tint = .5f)
        {
            if (start <= .001f || opacity <= .005f) return;
            var side = Side(a, b);
            if (side.sqrMagnitude < .001f) return;
            Color dark = Alpha(Bark, opacity);
            Color wood = Alpha(Color.Lerp(Bark, Oak, .45f + tint * .55f), opacity);
            Color bright = Alpha(Color.Lerp(Oak, Cut, .35f + tint * .35f), opacity);
            Color shade = Alpha(Color.Lerp(Bark, Oak, .30f), opacity);
            Quad(a - side * start, a - side * start * .23f, b - side * end * .23f, b - side * end, dark, wood, wood, dark);
            Quad(a - side * start * .23f, a + side * start * .55f, b + side * end * .55f, b - side * end * .23f, wood, bright, bright, wood);
            Quad(a + side * start * .55f, a + side * start, b + side * end, b + side * end * .55f, bright, shade, shade, bright);
        }

        internal void Disc(Vector3 center, float width, float length, Color inner, Color edge, int sides = 12)
        {
            if (vertices.Count + sides + 1 > VertexLimit || width <= .001f || length <= .001f) return;
            int first = vertices.Count;
            Vertex(center, inner);
            for (int i = 0; i < sides; i++)
            {
                float angle = i * (Mathf.PI * 2 / sides);
                Vertex(center + new Vector3(Mathf.Cos(angle) * width, 0, Mathf.Sin(angle) * length), edge);
            }
            for (int i = 0; i < sides; i++) Face(first, first + 1 + i, first + 1 + (i + 1) % sides);
        }

        internal void Leaf(Vector3 root, Vector3 end, float width, Color color)
        {
            var side = Side(root, end);
            var middle = Vector3.Lerp(root, end, .48f);
            var bright = Color.Lerp(color, Cut, .24f); bright.a = color.a;
            Quad(root, middle + side * width, end, middle - side * width, color, bright, color, color);
        }

        internal static Vector3 Side(Vector3 a, Vector3 b) => new Vector3(b.z - a.z, 0, a.x - b.x).normalized;
        internal static Vector3 Dir(float angle) => new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
        internal static Color Alpha(Color color, float value) { color.a = value; return color; }
        internal static float Smooth(float fraction)
        {
            fraction = Mathf.Clamp01(fraction);
            return fraction * fraction * (3f - 2f * fraction);
        }
        internal static float Noise(int seed, int index)
        {
            // Draw-time variation never advances RimWorld's simulation RNG.
            uint value = unchecked((uint)seed * 0x9e3779b9u + (uint)index * 0x85ebca6bu + 1u);
            value ^= value >> 16; value *= 0x7feb352du; value ^= value >> 15;
            return (value & 65535u) / 65535f;
        }
    }
}
