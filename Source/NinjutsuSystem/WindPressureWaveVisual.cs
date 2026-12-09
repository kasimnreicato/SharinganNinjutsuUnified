using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // An open, ground-plane half-ring. Like SuperShinraRingVisual, the pressure
    // front is a translucent uneven band, rather than a billboard or a dome.
    [StaticConstructorOnStartup]
    public static class WindPressureWaveVisual
    {
        private const int Segments = 64;
        private const int Phases = 24;
        private const int FadeSteps = 16;
        private const int Layers = 4;
        // Bounded, shared local-space geometry: no mesh allocation per frame or
        // per projectile, and no Unity objects need serializing into the save.
        private static readonly Mesh[,] Meshes = new Mesh[Phases, Layers];
        private static readonly Material[,] Materials = new Material[FadeSteps, Layers];
        private static readonly float[] Inner = { .64f, .76f, .98f, .75f };
        private static readonly float[] Outer = { 1.075f, 1.015f, 1.045f, .79f };
        private static readonly Color[] Colors =
        {
            new Color(.88f, .90f, .87f, .15f),
            new Color(.91f, .93f, .90f, .29f),
            new Color(1f, .99f, .92f, .64f),
            new Color(.47f, .57f, .58f, .17f)
        };

        static WindPressureWaveVisual()
        {
            for (int fade = 0; fade < FadeSteps; fade++)
                for (int layer = 0; layer < Layers; layer++)
                {
                    Color color = Colors[layer];
                    color.a *= (fade + 1f) / FadeSteps;
                    Materials[fade, layer] = MaterialPool.MatFrom(
                        BaseContent.WhiteTex, ShaderDatabase.Transparent, color);
                }
        }

        public static void Draw(Vector3 front, Vector3 forward, float radius,
            float opacity, int animationTick, bool trailingRipples = true)
        {
            if (radius <= .05f || opacity <= .01f) return;
            forward.y = 0f;
            if (forward.sqrMagnitude < .001f) forward = Vector3.right;
            else forward.Normalize();
            // The leading apex coincides with the actual projectile position.
            // The circle center sits behind it, so the animation cannot arrive
            // ahead of the collision/damage front.
            Vector3 center = front - forward * radius;
            float yaw = Mathf.Atan2(-forward.z, forward.x) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            DrawArc(center, rotation, radius, opacity, animationTick);
            if (!trailingRipples) return;
            DrawArc(center - forward * radius * .30f, rotation,
                radius * .83f, opacity * .55f, animationTick - 3);
            DrawArc(center - forward * radius * .58f, rotation,
                radius * .66f, opacity * .29f, animationTick - 6);
        }

        private static void DrawArc(Vector3 center, Quaternion rotation,
            float radius, float opacity, int animationTick)
        {
            int phase = ((animationTick / 2 % Phases) + Phases) % Phases;
            int fade = Mathf.Clamp(Mathf.CeilToInt(opacity * FadeSteps) - 1, 0, FadeSteps - 1);
            for (int layer = 0; layer < Layers; layer++)
            {
                if (Meshes[phase, layer] == null) Meshes[phase, layer] = Create(phase, layer);
                // All vertices are local XZ coordinates. Translation and heading
                // occur exactly once here; Y never scales with the arc radius.
                Vector3 position = center;
                position.y = .465f + layer * .005f;
                Graphics.DrawMesh(Meshes[phase, layer],
                    Matrix4x4.TRS(position, rotation, new Vector3(radius, 1f, radius)),
                    Materials[fade, layer], 0);
            }
        }

        private static Mesh Create(int phase, int layer)
        {
            Vector3[] vertices = new Vector3[(Segments + 1) * 2];
            Vector2[] uv = new Vector2[vertices.Length];
            int[] triangles = new int[Segments * 6];
            float time = phase * Mathf.PI * 2f / Phases;
            for (int i = 0; i <= Segments; i++)
            {
                float angle = -.5f * Mathf.PI + Mathf.PI * i / Segments;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // Broad rolling unevenness plus a fine pressure shimmer. Ends
                // remain open and gently narrow rather than joining a chord.
                float edgeTaper = .60f + .40f * Mathf.Sin(Mathf.PI * i / Segments);
                float uneven = .026f * Mathf.Sin(i * .47f + time)
                    + .013f * Mathf.Sin(i * 1.13f - time * 1.6f);
                float outer = Outer[layer] + uneven;
                float inner = outer - (Outer[layer] - Inner[layer]) * edgeTaper;
                vertices[i * 2] = radial * inner;
                vertices[i * 2 + 1] = radial * outer;
                uv[i * 2] = new Vector2((float)i / Segments, 0f);
                uv[i * 2 + 1] = new Vector2((float)i / Segments, 1f);
            }
            for (int i = 0; i < Segments; i++)
            {
                int k = i * 6;
                int inner = i * 2;
                int nextInner = (i + 1) * 2;
                triangles[k] = inner;
                triangles[k + 1] = nextInner;
                triangles[k + 2] = inner + 1;
                triangles[k + 3] = inner + 1;
                triangles[k + 4] = nextInner;
                triangles[k + 5] = nextInner + 1;
            }
            Mesh mesh = new Mesh
            {
                name = "Wind pressure half arc " + phase + "/" + layer,
                vertices = vertices, uv = uv, triangles = triangles
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // Brief impact and melee waves survive saving mid-animation. Live wind
    // projectile waves use the already serialized FireWindMissile position.
    public class WindPressurePulse : IExposable
    {
        public Vector3 front, direction;
        public float radius;
        public int startTick, duration;

        public void ExposeData()
        {
            Scribe_Values.Look(ref front, "front");
            Scribe_Values.Look(ref direction, "direction");
            Scribe_Values.Look(ref radius, "radius");
            Scribe_Values.Look(ref startTick, "startTick");
            Scribe_Values.Look(ref duration, "duration", 20);
        }
    }
}
