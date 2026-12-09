using System;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal sealed class HiddenMistVisual : IDisposable
    {
        private const int Resolution = 96;
        private readonly Color32[] pixels = new Color32[Resolution * Resolution];
        private readonly Texture2D texture = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false)
        {
            name = "HiddenMist", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
        };
        private readonly Material material;
        private int lastTick = -100, lastCleared;

        internal HiddenMistVisual()
        {
            material = new Material(ShaderDatabase.Transparent) { mainTexture = texture };
        }

        internal void Draw(HiddenMistCloud cloud, int now)
        {
            if (Mathf.Abs(now - lastTick) >= 5 || cloud.cleared.Count != lastCleared)
            {
                UpdateTexture(cloud, now);
                lastTick = now;
                lastCleared = cloud.cleared.Count;
            }
            Vector3 center = cloud.center.ToVector3Shifted();
            center.y = AltitudeLayer.Pawn.AltitudeFor() - .005f;
            float diameter = cloud.radius * 2.24f;
            var size = new Vector3(diameter, 1f, diameter);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(center, Quaternion.identity, size), material, 0);
        }

        private void UpdateTexture(HiddenMistCloud cloud, int now)
        {
            float reach = cloud.Reach(now);
            float opacity = cloud.Opacity(now);
            float age = (now - cloud.born) / 60f;
            float span = 2.24f * cloud.radius / Resolution;
            float drift = age * .16f + (cloud.born % 231) * .084f + cloud.center.x * .073f;
            bool hasWind = cloud.cleared.Count != 0;
            for (int row = 0; row < Resolution; row++)
            {
                float z = (row + .5f - Resolution * .5f) * span;
                for (int column = 0; column < Resolution; column++)
                {
                    float x = (column + .5f - Resolution * .5f) * span;
                    int index = row * Resolution + column;
                    float r = Mathf.Sqrt(x * x + z * z) / reach;
                    if (r > 1.12f)
                    {
                        pixels[index] = default;
                        continue;
                    }
                    float windKeep = 1f;
                    if (hasWind)
                    {
                        int gx = Mathf.FloorToInt(x + .5f), gz = Mathf.FloorToInt(z + .5f);
                        IntVec3 cell = cloud.center + new IntVec3(gx, 0, gz);
                        if (cloud.cleared.Contains(cell))
                        {
                            pixels[index] = default;
                            continue;
                        }
                        // Softly feather edges next to wind-cleared pockets instead of hard square cutouts.
                        int clearedAdj = 0;
                        if (cloud.cleared.Contains(cell + IntVec3.North)) clearedAdj++;
                        if (cloud.cleared.Contains(cell + IntVec3.South)) clearedAdj++;
                        if (cloud.cleared.Contains(cell + IntVec3.East)) clearedAdj++;
                        if (cloud.cleared.Contains(cell + IntVec3.West)) clearedAdj++;
                        if (clearedAdj > 0) windKeep = Mathf.Clamp01(1f - clearedAdj * .22f);
                    }

                    float u = x / cloud.radius;
                    float v = z / cloud.radius;
                    float warp = Noise(u * 2.45f - drift * .38f + 13f, v * 2.55f + drift * .16f + 22f);
                    float bank = Layers((u + warp * .36f) * 3.25f - drift * .92f + 17f, v * 5.0f + drift * .28f + 13f);
                    float threads = Layers(u * 4.6f - drift * 1.68f + 28f, (v + warp * .22f) * 8.1f + drift * .21f + 19f);
                    float shimmer = Noise(u * 6.5f + drift * 1.15f + 5f, v * 6.5f - drift * .75f + 9f);
                    float edge = 1f - Smooth(.62f, 1.08f, r + (warp - .5f) * .26f);
                    float rimWall = Smooth(.32f, .76f, r) * (1f - Smooth(.76f, 1.05f, r));
                    float core = Mathf.Pow(Mathf.Max(0f, 1f - r), .75f);
                    float alpha = edge * opacity * windKeep * (
                        .16f + .44f * Smooth(.22f, .76f, bank) +
                        .18f * Smooth(.34f, .78f, threads) +
                        .12f * core + .12f * rimWall);
                    float light = Mathf.Clamp01(.28f + .44f * bank + .32f * threads + .14f * shimmer);
                    // Cool pearl-white & translucent ice-aqua mist instead of dark teal water tint.
                    Color mist = Color.Lerp(
                        new Color(.62f, .80f, .89f, alpha),
                        new Color(.93f, .98f, 1.0f, alpha),
                        light);
                    pixels[index] = mist;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
        }

        private static float Smooth(float min, float max, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(min, max, value));

        private static float Layers(float x, float y) =>
            .57f * Noise(x, y) + .29f * Noise(x * 1.81f - y * .81f + 7f, y * 1.81f + x * .81f + 8f) +
            .14f * Noise(x * 3.9f + y * 1.3f - 10f, y * 3.9f - x * 1.3f + 11f);

        private static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float u = x - ix, v = y - iy;
            u = u * u * (3f - 2f * u);
            v = v * v * (3f - 2f * v);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), u),
                Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), u), v);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint hash = (uint)(x * 15823 + y * 9737333);
                hash ^= hash >> 15;
                hash *= 0x85ebca6bu;
                hash ^= hash >> 13;
                return (hash & 0xffffu) / 65535f;
            }
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(material);
            UnityEngine.Object.Destroy(texture);
        }
    }
}