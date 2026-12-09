using NinjutsuSystem.Visuals215;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal sealed partial class BeastSignatureFlow
    {
        private static readonly Color LavaRim = new Color(.125f, .065f, .050f);
        private static readonly Color LavaCrust = new Color(.213f, .093f, .062f);
        private static readonly Color LavaBedWarm = new Color(.63f, .14f, .041f);
        private static readonly Color LavaLip = new Color(.91f, .245f, .042f);
        private static readonly Color LavaRiver = new Color(1f, .61f, .084f);
        private static readonly Color LavaCore = new Color(1f, .85f, .284f);

        private void EmitLavaCastMaterial(int age, int density)
        {
            // The opening starts as a scorched crack. Magma only leaves the
            // ground when the actual delayed eruption calls Impact.
            if (age < 30 || age >= 48 || age % 6 != 0) return;
            Vector3 vent = target + WoodMeshFrame.Dir(Range(0f, Circle)) * Range(.17f, 1.41f);
            Emit(vent, Vector3.zero, 0f, .085f, .25f, .48f, 2f, density, GrainShape.Ember);
        }

        private void EmitLavaAreaMaterial(int age, int density)
        {
            if (age % 4 != 0) return;
            float radius = LavaRadius(age);
            int outlets = 1 + density;
            for (int i = 0; i < outlets; ++i)
            {
                float angle = i * 2.39996f + (age / 24) * 1.57f;
                Vector3 radial = WoodMeshFrame.Dir(angle);
                float reach = radius * Range(.13f, .68f);
                Vector3 vent = target + radial * reach;
                Emit(vent, radial, 1.22f, .29f, .46f, .89f, 5.4f, 1, GrainShape.LavaDrop);
                if (i % 2 == 0)
                    Emit(vent, (radial * .51f + Vector3.forward).normalized, 2.55f,
                        .092f, .44f, 1.32f, 7f, 1, GrainShape.Ember);
            }
        }

        private void EmitLavaMantleMaterial(Vector3 center, int age, int density)
        {
            float spread = .41f + .28f * Ease((age + 2) / 14f);
            int lobes = 3 * density;
            for (int i = 0; i < lobes; ++i)
            {
                float angle = i * Circle / lobes + age * .073f;
                Vector3 radial = WoodMeshFrame.Dir(angle);
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                float fold = spread * (.85f + .15f * Mathf.Sin(angle * 3f - age * .19f));
                Vector3 surface = center + radial * fold;
                Emit(surface, (tangent - radial * .55f).normalized, 1.28f, .31f,
                    .39f, .94f, 5f, 1, GrainShape.LavaDrop);
                if ((age + i) % 4 == 0)
                    Emit(surface, (radial + Vector3.forward * .39f).normalized, 2.7f,
                        .083f, .36f, 1.33f, 7f, 1, GrainShape.Ember);
            }
        }

        private void EmitLavaImpactMaterial(int age, int density)
        {
            if (age > (transformed ? 21 : 13)) return;
            int outlets = transformed ? 4 : 2;
            float pressure = 1f - Ease(age / 24f);
            for (int i = 0; i < outlets; ++i)
            {
                float angle = i * Circle / outlets + Range(-.25f, .25f);
                Vector3 radial = WoodMeshFrame.Dir(angle);
                Vector3 place = target + radial * Range(.12f, transformed ? 1.18f : .39f);
                Vector3 climb = (radial * .53f + Vector3.forward).normalized;
                Vector3 splash = transformed ? climb : radial;
                Emit(place, splash, (transformed ? 7.6f : 4.6f) * (.45f + .55f * pressure),
                    (transformed ? .44f : .37f) * scale, .48f, 1.16f, 9.3f, density, GrainShape.LavaDrop);
                Emit(place, (splash + radial * .60f).normalized, (transformed ? 11.2f : 6.4f) * (.55f + pressure * .45f),
                    .098f, .58f, 1.37f, 11f, density, GrainShape.Ember);
            }
        }

        private float LavaRadius(int age) => scale * (.35f + .65f * Ease((age + 2) / 19f));

        private void DrawLavaMaterial(WoodMeshFrame mesh, VfxQuality quality)
        {
            if (tail != 4 || !transformed) return;
            int age = Find.TickManager.TicksGame - Born;
            if (age < 0) return;
            if (motion == BeastSignatureMotion.Cast)
            {
                DrawLavaFissures(mesh, age);
                return;
            }
            if (motion != BeastSignatureMotion.Area) return;
            float fade = 1f - Ease((age - lifespan + 16) / 36f);
            if (fade < .02f) return;
            float radius = LavaRadius(age);
            float settling = Ease(age / 208f);
            DrawLavaBed(mesh, quality, radius, age, fade, settling);
            DrawLavaCrust(mesh, quality, radius, age, fade, settling);
            DrawLavaRivers(mesh, quality, radius, age, fade, settling);
        }

        private Vector3 LavaFloor => Flat(target, AltitudeLayer.FloorEmplacement.AltitudeFor() + .005f);

        private float LavaBoundary(float angle, float t)
        {
            // Smooth asymmetric lobes are always bounded by the true hit radius.
            return .87f + .065f * Mathf.Sin(angle * 3f + seed * .79f + t * .6f) +
                .043f * Mathf.Cos(angle * 5f - seed * .38f - t * .29f);
        }

        private void DrawLavaBed(WoodMeshFrame mesh, VfxQuality quality, float radius, int age,
            float fade, float settling)
        {
            const int bands = 4;
            int sectors = quality == VfxQuality.High ? 36 : quality == VfxQuality.Low ? 24 : 30;
            float time = age / 60f;
            Vector3 center = LavaFloor;
            for (int j = 0; j < sectors; ++j)
            {
                float a = j * Circle / sectors, b = (j + 1) * Circle / sectors;
                Vector3 va = WoodMeshFrame.Dir(a) * (radius * LavaBoundary(a, time));
                Vector3 vb = WoodMeshFrame.Dir(b) * (radius * LavaBoundary(b, time));
                for (int k = 0; k < bands; ++k)
                {
                    float u = k / (float)bands, v = (k + 1) / (float)bands;
                    mesh.Quad(center + va * u, center + va * v, center + vb * v, center + vb * u,
                        LavaBedColor(u, a, time, fade, settling), LavaBedColor(v, a, time, fade, settling),
                        LavaBedColor(v, b, time, fade, settling), LavaBedColor(u, b, time, fade, settling));
                }
            }
        }

        private Color LavaBedColor(float rad, float angle, float time, float fade, float settling)
        {
            float ripple = .56f + .22f * Mathf.Sin(angle * 4f - rad * 10.4f + time * 2.25f) +
                .15f * Mathf.Cos(angle * 7f + rad * 7.5f - time * 1.72f);
            float hot = (1f - rad * .57f) * ripple * (1f - settling * .46f) * (1f - Ease((rad - .68f) / .30f));
            Color surface = Color.Lerp(LavaCrust, LavaBedWarm, hot);
            if (rad < .25f) surface = Color.Lerp(surface, LavaLip, (1f - rad * 4f) * (.45f - settling * .20f));
            surface = Color.Lerp(surface, LavaRim, Ease((rad - .75f) / .23f));
            return WoodMeshFrame.Alpha(surface, fade * (1f - Ease((rad - .89f) / .11f)) * .96f);
        }

        private void DrawLavaCrust(WoodMeshFrame mesh, VfxQuality quality, float radius, int age,
            float fade, float settling)
        {
            int count = quality == VfxQuality.Low ? 11 : 17;
            int sides = quality == VfxQuality.High ? 7 : 5;
            Vector3 center = LavaFloor + new Vector3(0f, .003f, 0f);
            for (int i = 0; i < count; ++i)
            {
                float angle = i * 2.399963f + .26f * WoodMeshFrame.Noise(seed, i);
                float advect = (WoodMeshFrame.Noise(seed, i + 35) + age * .00156f) % 1f;
                float distance = (.25f + advect * .54f) * radius;
                Vector3 at = center + WoodMeshFrame.Dir(angle) * distance;
                float extent = radius * (.12f + i % 3 * .025f) * (.58f + .42f * settling);
                float alive = Mathf.Sin(advect * Mathf.PI);
                Color centerColor = Color.Lerp(LavaRim, LavaCrust, .31f + .56f * WoodMeshFrame.Noise(seed, i + 71));
                Color rimColor = Color.Lerp(LavaCrust, LavaBedWarm, .20f + alive * .15f);
                Vector3 previous = CrustVertex(at, angle, extent, i, 0, sides);
                for (int k = 1; k <= sides; ++k)
                {
                    Vector3 next = CrustVertex(at, angle, extent, i, k % sides, sides);
                    mesh.Quad(at, previous, next, at, WoodMeshFrame.Alpha(centerColor, fade * alive),
                        WoodMeshFrame.Alpha(rimColor, fade * alive * .68f),
                        WoodMeshFrame.Alpha(rimColor, fade * alive * .68f),
                        WoodMeshFrame.Alpha(centerColor, fade * alive));
                    previous = next;
                }
            }
        }

        private Vector3 CrustVertex(Vector3 at, float angle, float extent, int plate, int edge, int count)
        {
            float spin = edge * Circle / count + .21f * Mathf.Sin(plate + seed);
            float rough = .70f + .43f * WoodMeshFrame.Noise(seed + plate * 49, edge);
            Vector3 forward = WoodMeshFrame.Dir(angle);
            Vector3 cross = new Vector3(-forward.z, 0f, forward.x);
            return at + (forward * Mathf.Cos(spin) + cross * (Mathf.Sin(spin) * .82f)) * (extent * rough);
        }

        private void DrawLavaRivers(WoodMeshFrame mesh, VfxQuality quality, float radius, int age,
            float fade, float settling)
        {
            int count = quality == VfxQuality.Low ? 5 : 7;
            int steps = quality == VfxQuality.High ? 12 : 9;
            float time = age / 60f;
            Vector3 center = LavaFloor + new Vector3(0f, .009f, 0f);
            for (int j = 0; j < count; ++j)
            {
                float angle = j * Circle / count + (WoodMeshFrame.Noise(seed, j * 11) - .5f) * .51f;
                float reach = (.77f + .18f * WoodMeshFrame.Noise(seed, 241 + j)) * radius * LavaBoundary(angle, time);
                Vector3 previous = center + WoodMeshFrame.Dir(angle) * (.08f * radius);
                float lastWidth = .11f * radius;
                float lastAlpha = fade;
                Color lastColor = WoodMeshFrame.Alpha(LavaCore, fade);
                for (int k = 1; k <= steps; ++k)
                {
                    float u = k / (float)steps;
                    float meander = (.21f * Mathf.Sin(u * 8.5f - time * 1.7f + j) +
                        .08f * Mathf.Cos(u * 15f + time * 1.31f)) * u;
                    Vector3 end = center + WoodMeshFrame.Dir(angle + meander) * (reach * u);
                    float pulse = .7f + .30f * Mathf.Sin(u * 17f - time * 6.7f + j);
                    float width = radius * (.034f + .059f * (1f - u)) * (.84f + .21f * pulse) * (1f - .33f * settling);
                    float alpha = (1f - Ease((u - .68f) / .32f)) * fade;
                    Color shade = WoodMeshFrame.Alpha(Color.Lerp(LavaRiver, LavaCore, pulse * (1f - u)), alpha);
                    mesh.Line(previous, end, lastWidth * 1.4f, width * 1.4f,
                        WoodMeshFrame.Alpha(LavaLip, lastAlpha * .72f), WoodMeshFrame.Alpha(LavaLip, alpha * .72f));
                    mesh.Line(previous, end, lastWidth * .56f, width * .56f, lastColor, shade);
                    previous = end;
                    lastWidth = width;
                    lastAlpha = alpha;
                    lastColor = shade;
                }
            }
        }

        private void DrawLavaFissures(WoodMeshFrame mesh, int age)
        {
            if (age >= 48) return;
            float crawl = Ease((age + 2f) / 38f);
            float heat = Ease((age - 15f) / 26f);
            Vector3 center = LavaFloor;
            for (int j = 0; j < 6; ++j)
            {
                float angle = j * Circle / 6f + .31f * WoodMeshFrame.Noise(seed, j + 249);
                float length = (2.7f + 1.12f * WoodMeshFrame.Noise(seed, j + 286)) * crawl;
                Vector3 lastPoint = center;
                for (int k = 1; k <= 6; ++k)
                {
                    float u = k / 6f;
                    float tooth = (.43f * WoodMeshFrame.Noise(seed + j * 89, k) - .22f) * u;
                    Vector3 split = center + WoodMeshFrame.Dir(angle + tooth) * (length * u);
                    float width = .13f * (1f - u * .75f);
                    float intensity = (1f - u * .74f) * heat;
                    mesh.Line(lastPoint, split, width, width * .58f,
                        WoodMeshFrame.Alpha(LavaRim, crawl * .91f), WoodMeshFrame.Alpha(LavaRim, crawl * .82f));
                    mesh.Line(lastPoint, split, width * .34f, width * .16f,
                        WoodMeshFrame.Alpha(LavaLip, intensity * .86f), WoodMeshFrame.Alpha(LavaBedWarm, intensity));
                    lastPoint = split;
                }
            }
        }
    }
}
