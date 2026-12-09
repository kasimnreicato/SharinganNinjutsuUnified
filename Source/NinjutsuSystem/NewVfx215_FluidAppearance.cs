using System;
using UnityEngine;

namespace NinjutsuSystem.Visuals215
{
    // Map the simulated fields to the body, foam and dust used in the web preview.
    // These buffers are presentation only; the contact solvers keep their own fields.
    internal sealed class FluidAppearance
    {
        private readonly float[] density;
        private readonly float[] filtered;
        private readonly float[] wetness;

        internal FluidAppearance(int cells)
        {
            density = new float[cells];
            filtered = new float[cells];
            wetness = new float[cells];
        }

        internal void Water(WaterScene scene)
        {
            var jet = scene.jet;
            for (int i = 0; i < jet.n; ++i)
            {
                if (jet.solid[i])
                {
                    density[i] = wetness[i] = 0f;
                    continue;
                }
                int ground = (i / jet.w / 2) * scene.pool.w + (i % jet.w / 2);
                float film = jet.wallBoundary == null ? (scene.pool.solid[ground] ? 0f : scene.pool.depth[ground])
                    : Math.Max(0, scene.surface[i] - jet.depth[i]);

                wetness[i] = Mathf.Clamp01(film * 1.45f);
                // The jet is the moving water body. A grounded film stays
                // translucent even when the pool still has appreciable depth.
                float runningFilm = film * WMath.Smooth(2f, 16f * scene.scale, WMath.Len(scene.surfaceU[i], scene.surfaceV[i]));
                density[i] = Mathf.Clamp01((jet.depth[i] + runningFilm * .78f) / 1.14f);
            }
            Smooth(density, filtered, jet.w, jet.h, jet.solid);
            if (jet.wallBoundary != null)
            {
                // The face pressure concentrates the surface in a narrow
                // strip. Filter the wet cells together to hide the grid.
                Smooth(filtered, density, jet.w, jet.h, jet.solid);
            }
            else
            {
                for (int i = 0; i < jet.n; ++i)
                    density[i] = Mathf.Max(density[i] * .79f, filtered[i]);
            }
        }

        internal void Wind(WindScene scene)
        {
            var grid = scene.grid;
            for (int i = 0; i < grid.n; ++i)
                density[i] = grid.solid[i] ? 0f : Mathf.Clamp01(grid.fuel[i] / 1.20f);

            // Feather the dust along connected air cells. The solid mask
            // participates in every pass, so nothing diffuses through a tile.
            Smooth(density, filtered, grid.w, grid.h, grid.solid);
            Smooth(filtered, density, grid.w, grid.h, grid.solid);
            Smooth(density, filtered, grid.w, grid.h, grid.solid);
            Smooth(filtered, density, grid.w, grid.h, grid.solid);
        }

        private static void Smooth(float[] input, float[] output, int width, int height, bool[] solid)
        {
            for (int y = 0; y < height; ++y)
            for (int x = 0; x < width; ++x)
            {
                int i = y * width + x;
                if (solid[i]) { output[i] = 0f; continue; }
                float sum = input[i] * 4f;
                int weight = 4;
                Add(input, solid, i - 1, x > 0, ref sum, ref weight);
                Add(input, solid, i + 1, x + 1 < width, ref sum, ref weight);
                Add(input, solid, i - width, y > 0, ref sum, ref weight);
                Add(input, solid, i + width, y + 1 < height, ref sum, ref weight);
                output[i] = sum / weight;
            }
        }

        private static void Add(float[] input, bool[] solid, int index, bool inBounds, ref float sum, ref int weight)
        {
            if (!inBounds || solid[index]) return;
            sum += input[index];
            ++weight;
        }

        private P2 Gradient(int i, int x, int y, int width, int height, bool[] solid)
        {
            float here = density[i];
            float left = x > 0 && !solid[i - 1] ? density[i - 1] : here;
            float right = x + 1 < width && !solid[i + 1] ? density[i + 1] : here;
            float down = y > 0 && !solid[i - width] ? density[i - width] : here;
            float up = y + 1 < height && !solid[i + width] ? density[i + width] : here;
            return new P2(right - left, up - down);
        }

        internal Color WaterColor(WaterScene scene, int i, float fade, float cutoff) =>
            WaterColor(scene, i, fade, cutoff, null);

        internal Color WaterColor(WaterScene scene, int i, float fade, float cutoff, string ability)
        {
            var grid = scene.jet;
            float d = density[i], residual = wetness[i];
            if (grid.solid[i] || (d < .002f && residual < .009f)) return Color.clear;
            int x = i % grid.w, y = i / grid.w;
            P2 gradient = Gradient(i, x, y, grid.w, grid.h, grid.solid);
            P2 wind = new P2(scene.surfaceU[i], scene.surfaceV[i]);
            Texture(x, y, wind, grid.w, scene.time, out P2 forward, out float speed, out float along, out float churn, out float ripples);
            bool waterfall = ability == "NS_GreatWaterfall";
            bool jetArt = ability == "NS_WaterCuttingWave" || scene.kind == WaterKind.Jet;
            bool ringArt = scene.kind == WaterKind.Ring;

            // Directional slope lighting + dual-frequency animated caustics.
            float crest = WMath.Smooth(.009f, .14f, -(gradient.x * forward.x + gradient.y * forward.y))
                * WMath.Smooth(.028f, .44f, speed);
            float clashBoil = WMath.Smooth(.08f, .95f, scene.impact[i]);
            float foam = Mathf.Clamp01(Mathf.Max(
                scene.frontFoam[i] * (waterfall ? .88f : ringArt ? .92f : .76f),
                scene.surfaceFoam[i] * (waterfall ? .66f : .56f) + scene.impact[i] * .62f));
            float wave = .5f + .5f * Mathf.Sin(along * 2.9f + churn * 6.8f);
            float fold = wave * wave * wave * wave * .62f;

            // Shimmering translucent caustics inside moving water.
            float causticA = Mathf.Sin(along * 3.8f - scene.time * 5.2f + churn * 5.4f);
            float causticB = Mathf.Sin((along * 1.9f + ripples * 4.6f) + scene.time * 3.7f);
            float caustic = Mathf.Pow(Mathf.Clamp01(.5f + .5f * causticA * causticB), 3.4f)
                * WMath.Smooth(.015f, .24f, d) * (.32f + .58f * WMath.Smooth(.02f, .38f, speed));

            // Pressurized core highlight for Water Cutting Wave.
            float jetCore = jetArt
                ? WMath.Smooth(.22f, .82f, d) * WMath.Smooth(.16f, .62f, speed) * (.55f + .45f * ripples)
                : 0f;

            float depthShade = WMath.Smooth(.025f, waterfall ? .42f : .52f, d);
            float white = Mathf.Clamp01(
                (Mathf.Max(crest * (waterfall ? 1.15f : 1.05f), foam) * (.62f + .42f * ripples)
                    + fold * foam * .44f
                    + jetCore * .48f
                    + clashBoil * (.42f + .32f * churn))
                * WMath.Smooth(.022f, .165f, d));

            float body = Mathf.Pow(WMath.Smooth(.008f, .165f, d), .70f) * (.74f + .16f * ripples);
            float film = WMath.Smooth(.012f, .30f, residual) * (.18f + .11f * churn);

            // Rich ocean-cobalt -> cerulean -> crystal-aqua -> luminous white foam.
            Color deepColor = waterfall
                ? new Color(.026f, .175f, .385f)
                : jetArt
                    ? new Color(.045f, .275f, .520f)
                    : new Color(.035f, .225f, .455f);
            Color midColor = waterfall
                ? new Color(.085f, .465f, .745f)
                : jetArt
                    ? new Color(.145f, .615f, .875f)
                    : new Color(.105f, .525f, .795f);
            Color shallowColor = new Color(.34f, .785f, .945f);

            float bodyMix = Mathf.Clamp01(.22f + churn * .52f + ripples * .22f + fold * .22f + (1f - depthShade) * .26f);
            Color color = Color.Lerp(deepColor, midColor, bodyMix);
            color = Color.Lerp(color, shallowColor, Mathf.Clamp01(caustic * .75f + (1f - depthShade) * .32f + jetCore * .45f));
            color = Color.Lerp(color, new Color(.91f, .98f, 1.0f), Mathf.Clamp01(white * .93f + caustic * .24f));

            float alpha = Mathf.Min(.94f, Mathf.Max(body, film) + white * .24f + caustic * .08f)
                * Edge(x, y, grid.w, grid.h) * fade * cutoff;
            color.a = alpha;
            return color;
        }

        internal Color WindColor(WindScene scene, int i, float fade)
        {
            var grid = scene.grid;
            float d = density[i];
            if (grid.solid[i] || d < .002f) return Color.clear;
            int x = i % grid.w, y = i / grid.w;
            P2 gradient = Gradient(i, x, y, grid.w, grid.h, grid.solid);
            Texture(x, y, new P2(grid.u[i], grid.v[i]), grid.w, scene.time, out _, out _, out _, out float churn, out float strands);
            float lip = WMath.Smooth(.008f, .09f, gradient.Length) * WMath.Smooth(.008f, .12f, d);
            float inner = WMath.Smooth(.004f, .135f, d);
            float streak = WMath.Smooth(.48f, .90f, strands) * WMath.Smooth(.015f, .14f, d);
            float brightness = Mathf.Clamp01(.2f + lip * .4f + churn * .3f + streak * .25f);
            Color color = Color.Lerp(new Color(.68f, .67f, .57f), new Color(.93f, .95f, .88f), brightness);
            color.a = Mathf.Min(.72f, inner * (.22f + .16f * churn) + lip * .26f + streak * .11f)
                * Edge(x, y, grid.w, grid.h) * fade;
            return color;
        }

        private static float Edge(int x, int y, int width, int height)
        {
            return WMath.Smooth(0f, 6f, Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y)));
        }

        private static void Texture(int x, int y, P2 velocity, int width, float time, out P2 direction,
            out float speed, out float along, out float churn, out float strands)
        {
            P2 motion = velocity * (1f / 172f);
            speed = motion.Length;
            direction = speed < .025f ? new P2(1f, 0f) : motion * (1f / speed);
            float pixelsPerCell = 1080f / width;
            float px = x * pixelsPerCell - motion.x * 53f * time;
            float py = y * pixelsPerCell - motion.y * 53f * time;
            along = (px * direction.x + py * direction.y) * .060f;
            float across = (-px * direction.y + py * direction.x) * .172f;
            churn = Ridges(px * .043f, py * .064f);
            strands = Ridges(along + churn * 1.2f, across + time * .8f);
        }

        private static float Ridges(float x, float y) =>
            .56f * Noise(x, y) + .29f * Noise(x * 2.05f + 6.1f, y * 2.05f + 2.4f)
            + .15f * Noise(x * 4.14f - 3.2f, y * 4.14f - 3.2f);

        private static float Noise(float x, float y)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float sx = M.Smooth(x - ix), sy = M.Smooth(y - iy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), sx),
                Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), sx), sy);
        }

        private static float Hash(int x, int y) => M.Hash(unchecked(x * 374761393 + y * 668265263));
    }
}