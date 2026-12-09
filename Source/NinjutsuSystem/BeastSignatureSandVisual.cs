using UnityEngine;

namespace NinjutsuSystem
{
    internal sealed partial class BeastSignatureFlow
    {
        private void EmitSandMaterial(int age, int density)
        {
            if (age > 36) return;
            float reach = Ease((age + 2) / 24f);
            float falloff = 1f - Ease((age - 23) / 14f);
            float length = Mathf.Max(1f, Vector3.Distance(start, target));
            float ribbonLength = Mathf.Min(.57f, 5.4f / length);
            int samples = density + 1;

            // The centre leads and two slower crests rake in along either side.
            for (int lane = -1; lane <= 1; ++lane)
            {
                float crest = Mathf.Max(0f, reach - Mathf.Abs(lane) * .12f * (1f - reach));
                for (int i = 0; i < samples; ++i)
                {
                    float along = Mathf.Max(0f, crest - ribbonLength * (i + Range(.03f, .66f)) / samples);
                    float curve = lane * Mathf.Lerp(.32f, 1.25f, along) +
                        Mathf.Sin(along * 7.2f + lane * 1.9f) * .48f * Mathf.Sin(along * Mathf.PI);
                    Vector3 at = Vector3.Lerp(start, target, along) + side * (curve + Range(-.18f, .18f));
                    Vector3 forward = (direction + side * (lane * .11f + Mathf.Cos(along * 7.2f) * .17f)).normalized;
                    Emit(at, forward, Mathf.Lerp(1.5f, 5.35f, falloff), Range(.09f, .20f),
                        .27f, .22f, 3.2f, 1, GrainShape.SandGrain);
                    if (i == samples - 1 && falloff > .2f)
                        Emit(at - forward * .19f, forward - side * lane * .2f, 1.42f, Range(.28f, .42f),
                            .46f, .16f, 2.3f, 1, GrainShape.SandDust);
                }
            }
        }

        private void EmitSandBindingMaterial(int age, int density)
        {
            Vector3 center = Flat(anchor.DrawPos, start.y);
            last = center;
            float gather = Ease((age + 2) / 13f);
            float settle = Ease((age - 6) / 29f);
            float turn = Mathf.Min(age, 36) * .19f + Mathf.Max(0, age - 36) * .073f;
            int samples = 3 * density + 1;

            // A broad base spreads around the feet before the upper grit cinches in.
            for (int i = 0; i < samples; ++i)
            {
                float angle = turn + i * Circle / samples;
                Vector3 radial = WoodMeshFrame.Dir(angle);
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                Vector3 foot = center - Vector3.forward * .23f + radial * scale * (.72f + gather * .48f);
                Vector3 upper = center + radial * scale * (.91f - gather * .35f) + Vector3.forward * (.18f * gather);
                Emit(foot, tangent - radial * .16f, Mathf.Lerp(1.7f, .63f, settle), Range(.11f, .18f),
                    .30f, .20f, 2.4f, 1, GrainShape.SandGrain);
                if (gather > .35f && (i + age / 2) % 2 == 0)
                    Emit(upper, tangent - radial * .31f, .76f, Range(.09f, .14f),
                        .29f, .24f, 2.1f, 1, GrainShape.SandGrain);
                if (i == 0 && (settle < .92f || age % 8 == 0))
                    Emit(foot, tangent + radial * .27f, 1.25f, .30f, .47f, .13f, 2.2f, 1, GrainShape.SandDust);
            }
        }

        private void EmitSandArmorMaterial(Vector3 center, int age, int density)
        {
            float gather = Ease((age + 2) / 16f);
            float settle = Ease((age - 7) / 35f);
            float turn = Mathf.Min(age, 42) * .15f + Mathf.Max(0, age - 42) * .043f;
            float radius = scale * Mathf.Lerp(1.18f, .85f, gather);
            int samples = 4 * density + 1;
            for (int i = 0; i < samples; ++i)
            {
                float angle = turn + i * Circle / samples;
                Vector3 radial = WoodMeshFrame.Dir(angle);
                Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
                float ridge = (.91f + .13f * Mathf.Sin(angle * 3f)) * radius;
                Vector3 outer = center + radial * ridge * Range(.93f, 1.1f);
                Emit(outer, tangent * .72f - radial * .34f, Mathf.Lerp(1.76f, .59f, settle), Range(.13f, .23f),
                    .34f, .20f, 2.6f, 1, GrainShape.SandGrain);
                if ((i + age / 2) % 3 == 0)
                    Emit(center + radial * ridge * .73f, tangent - radial * .14f, .66f, Range(.09f, .15f),
                        .29f, .25f, 2f, 1, GrainShape.SandGrain);
                if (i == 0 && (gather < .99f || age % 10 == 0))
                    Emit(outer - Vector3.forward * .19f, tangent + radial * .38f, 1.14f,
                        Mathf.Lerp(.42f, .28f, settle), .48f, .14f, 2.35f, 1, GrainShape.SandDust);
            }
        }

        private void EmitSandImpactMaterial(int age, int density)
        {
            if (age > 16) return;
            float power = Mathf.Clamp(scale, .7f, 2.1f);
            float settle = Ease(age / 16f);
            float rim = power * Mathf.Lerp(.09f, .67f, settle);
            int samples = (age < 8 ? 4 : 2) * density;
            for (int i = 0; i < samples; ++i)
            {
                Vector3 ray = WoodMeshFrame.Dir(i * 2.39996f + age * .19f + Range(-.25f, .25f));
                ray.z *= .63f;
                Vector3 at = target + ray * rim * Range(.55f, 1.16f);
                Emit(at, ray, Mathf.Lerp(4.7f, 1.05f, settle) * power, Range(.085f, .21f),
                    .30f, .21f, 2.35f, 1, GrainShape.SandGrain);
                if (i < density)
                    Emit(at, ray, Mathf.Lerp(2.4f, .82f, settle), Range(.25f, .46f) * Mathf.Sqrt(power),
                        .49f, .14f, 2.75f, 1, GrainShape.SandDust);
            }
        }
    }
}
