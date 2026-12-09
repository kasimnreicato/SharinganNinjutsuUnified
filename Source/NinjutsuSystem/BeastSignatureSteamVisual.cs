using UnityEngine;

namespace NinjutsuSystem
{
    internal sealed partial class BeastSignatureFlow
    {
        private void EmitSteamDashMaterial(int age, int density)
        {
            const int exhaustTicks = 12;
            if (age >= exhaustTicks) return;

            float current = Ease((age + 2f) / exhaustTicks);
            float previous = Ease(age / (float)exhaustTicks);
            Vector3 from = Vector3.Lerp(start, target, previous);
            Vector3 to = Vector3.Lerp(start, target, current);
            EmitSteamExhaust(from, to, direction, density, 1.17f);
        }

        private void EmitSteamTrailMaterial(int age, int density)
        {
            Vector3 now = Flat(anchor.Position.ToVector3Shifted(), start.y);
            Vector3 delta = now - last;
            if (delta.sqrMagnitude > .008f && delta.sqrMagnitude < 30f)
            {
                EmitSteamExhaust(last, now, delta.normalized, density, transformed ? 1.12f : .84f);
                if (age % 6 == 0)
                    BeastSignatureVfx.SteamWisps(anchor.Map, Vector3.Lerp(last, now, .54f), -delta.normalized, 1.03f, false);
            }
            last = now;
        }

        private void EmitSteamStepMaterial(int age, int density)
        {
            // A native dash commits one grid step at a time. Fill that exact
            // segment, even when the pawn's rendered position is still tweening.
            if (age == 0) EmitSteamExhaust(start, target, direction, density, .94f);
        }

        private void EmitSteamExhaust(Vector3 from, Vector3 to, Vector3 facing, int density, float width)
        {
            // Fill the actual movement segment so discrete pawn steps read as one pressure jet.
            Vector3 cross = new Vector3(-facing.z, 0f, facing.x);
            float length = Vector3.Distance(from, to);
            int vents = Mathf.Clamp(Mathf.CeilToInt(length / .38f), 1, 5);
            for (int vent = 0; vent < vents; vent++)
            {
                float travel = (vent + .54f) / vents;
                Vector3 release = Vector3.Lerp(from, to, travel) - facing * .18f;
                Emit(release, -facing, 6.8f, .53f * width, .38f, .54f, 4.4f, 1, GrainShape.Steam);

                // The wake separates along its edges while its denser core travels straight back.
                for (int flank = -1; flank <= 1; flank += 2)
                {
                    Vector3 edge = cross * flank;
                    Emit(release + edge * (.19f * width), (-facing + edge * .38f).normalized,
                        3.5f, .58f * width, .52f, .46f, 10.5f, 1, GrainShape.Steam);
                }

                if (density > 1 && vent % 2 == 0)
                {
                    float flank = Range(-.31f, .31f);
                    Emit(release - facing * .29f + cross * flank, -facing + cross * flank,
                        2.1f, .73f * width, .64f, .36f, 12.5f, density - 1, GrainShape.Steam);
                }
            }
        }

        private void EmitSteamImpactMaterial(int age, int density)
        {
            if (age > 17) return;

            float width = Mathf.Sqrt(scale);
            float release = 1f - Ease(age / 18f);
            int lobes = Mathf.Max(2, Mathf.RoundToInt((3 + density * 2) * release));
            for (int lobe = 0; lobe < lobes; lobe++)
            {
                float angle = lobe * Circle / lobes + age * .11f + Range(-.22f, .22f);
                Vector3 outward = WoodMeshFrame.Dir(angle);
                Vector3 roll = new Vector3(-outward.z, 0f, outward.x);
                Vector3 at = target + outward * Range(.06f, .35f + age * .024f) * width;
                Vector3 heading = (outward * (.8f + .32f * release) + roll * .47f).normalized;
                Emit(at, heading, (.95f + 3.65f * release) * width,
                    (.54f + .20f * (1f - release)) * width, .56f, .42f + .12f * release,
                    10.2f, 1, GrainShape.Steam);
            }
        }
    }
}
