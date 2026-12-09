using NinjutsuSystem.Visuals215;
using UnityEngine;

namespace NinjutsuSystem
{
    internal sealed partial class BeastSignatureFlow
    {
        private static readonly Color SandShade = new Color(.53f, .38f, .22f);
        private static readonly Color SandLight = new Color(.88f, .73f, .48f);
        private static readonly Color Dust = new Color(.73f, .61f, .44f);
        private static readonly Color VaporShade = new Color(.66f, .70f, .71f);
        private static readonly Color VaporWhite = new Color(.93f, .93f, .90f);
        private static readonly Color LavaDark = new Color(.26f, .09f, .052f);
        private static readonly Color LavaHot = new Color(1f, .44f, .075f);

        private static void PaintGrain(WoodMeshFrame mesh, Grain grain, float u, VfxQuality quality)
        {
            switch (grain.shape)
            {
                case GrainShape.SandGrain:
                    PaintSandGrain(mesh, grain, u);
                    break;
                case GrainShape.SandDust:
                    float dustSize = grain.size * (1.05f + 1.46f * u);
                    mesh.Disc(grain.point, dustSize * 1.36f, dustSize * .73f,
                        WoodMeshFrame.Alpha(Dust, (.41f + grain.heat) * (1f - Ease(u))),
                        WoodMeshFrame.Alpha(Dust, 0f), 6);
                    break;
                case GrainShape.Steam:
                    PaintVapor(mesh, grain, u, quality);
                    break;
                case GrainShape.LavaDrop:
                    PaintLavaDrop(mesh, grain, u);
                    break;
                case GrainShape.Ember:
                    PaintEmber(mesh, grain, u);
                    break;
            }
        }

        private static void PaintSandGrain(WoodMeshFrame mesh, Grain grain, float u)
        {
            float fade = 1f - Ease((u - .57f) / .43f);
            float tint = .45f + .42f * Mathf.Sin(grain.phase * 2.7f);
            Color face = Color.Lerp(SandShade, SandLight, tint);
            Color high = WoodMeshFrame.Alpha(Color.Lerp(face, SandLight, .35f), fade * .91f);
            Color low = WoodMeshFrame.Alpha(Color.Lerp(face, SandShade, .49f), fade * .84f);
            Vector3 along = WoodMeshFrame.Dir(grain.phase + u * .62f) * grain.size;
            Vector3 across = new Vector3(-along.z, 0f, along.x) * (.52f + .24f * tint);
            Vector3 p = grain.point;
            // Four uneven edges give grains a matte face without an additive halo.
            mesh.Quad(p - along * .91f + across * .27f, p + along * .17f + across,
                p + along * 1.14f - across * .33f, p - along * .29f - across * .72f, low, high, high, low);
        }

        private static void PaintVapor(WoodMeshFrame mesh, Grain grain, float u, VfxQuality quality)
        {
            float alpha = Mathf.Min(.94f, .63f + grain.heat * .42f) * (1f - Ease(u));
            float width = grain.size * (1.05f + 2.25f * Ease(u));
            var curl = WoodMeshFrame.Dir(grain.phase + u * 2.4f);
            Color core = Color.Lerp(VaporWhite, VaporShade, .12f + u * .56f);
            Color clear = WoodMeshFrame.Alpha(core, 0f);
            int sides = quality == VfxQuality.High ? 8 : 6;
            mesh.Disc(grain.point, width, width * .79f, WoodMeshFrame.Alpha(core, alpha), clear, sides);
            if (quality == VfxQuality.Low) return;
            // The secondary lobe rolls across the first as the hot vapor expands and dilutes.
            Vector3 p = grain.point + curl * (width * .38f);
            mesh.Disc(p, width * .61f, width * .67f,
                WoodMeshFrame.Alpha(VaporWhite, alpha * .49f), WoodMeshFrame.Alpha(VaporWhite, 0f), sides);
        }

        private static void PaintLavaDrop(WoodMeshFrame mesh, Grain grain, float u)
        {
            float fade = 1f - Ease((u - .46f) / .54f);
            float heat = Mathf.Clamp01(grain.heat * (1.05f - u));
            float radius = grain.size * (.89f + u * .69f);
            Color molten = Color.Lerp(LavaDark, LavaHot, heat);
            mesh.Disc(grain.point, radius * 1.22f, radius * .86f, WoodMeshFrame.Alpha(molten, fade * .93f),
                WoodMeshFrame.Alpha(LavaDark, fade * .54f), 7);
            if (heat > .42f)
                mesh.Disc(grain.point, radius * .62f, radius * .45f,
                    WoodMeshFrame.Alpha(new Color(1f, .73f, .19f), fade * heat * .84f),
                    WoodMeshFrame.Alpha(molten, 0f), 6);
        }

        private static void PaintEmber(WoodMeshFrame mesh, Grain grain, float u)
        {
            float alpha = (1f - Ease(u)) * .96f;
            float width = grain.size * (1.15f - .53f * u);
            Color hot = Color.Lerp(LavaHot, new Color(1f, .81f, .34f), 1f - u);
            mesh.Line(grain.point - grain.velocity * .055f, grain.point, width * .16f, width,
                WoodMeshFrame.Alpha(LavaDark, 0f), WoodMeshFrame.Alpha(hot, alpha));
            mesh.Disc(grain.point, width, width * .77f, WoodMeshFrame.Alpha(hot, alpha), WoodMeshFrame.Alpha(hot, 0f), 5);
        }
    }
}
