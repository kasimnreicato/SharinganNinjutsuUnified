using UnityEngine;

namespace NinjutsuSystem
{
    // Each material is transported by the same spatial flow field with its own
    // drag, turbulence and cooling. Nearby grains move together and then disperse.
    internal readonly struct BeastSignatureFluid
    {
        private readonly float drag, turbulence, rise;
        private readonly Color core;
        internal readonly Color Tint;
        internal readonly float Expansion, Opacity, Streak;

        private BeastSignatureFluid(Color tint, Color core, float drag, float turbulence, float rise,
            float expansion, float opacity, float streak)
        {
            Tint = tint;
            this.core = core;
            this.drag = drag;
            this.turbulence = turbulence;
            this.rise = rise;
            Expansion = expansion;
            Opacity = opacity;
            Streak = streak;
        }

        private static readonly BeastSignatureFluid[] Materials =
        {
            new BeastSignatureFluid(new Color(.91f,.62f,.28f), new Color(1f,.84f,.49f), .92f,.88f,0f,.65f,.78f,.7f),
            new BeastSignatureFluid(new Color(.10f,.42f,1f), new Color(.83f,.98f,1f), .95f,1.42f,.9f,1.3f,.76f,1.13f),
            new BeastSignatureFluid(new Color(.18f,.68f,.95f), new Color(.79f,.97f,1f), .96f,1.15f,.09f,.92f,.74f,1.35f),
            new BeastSignatureFluid(new Color(.95f,.26f,.06f), new Color(1f,.77f,.26f), .89f,.74f,.48f,.64f,.82f,.95f),
            new BeastSignatureFluid(new Color(.72f,.84f,.90f), new Color(.96f,.98f,1f), .92f,1.27f,1.43f,2.8f,.55f,.48f),
            new BeastSignatureFluid(new Color(.43f,.81f,.13f), new Color(.86f,1f,.57f), .91f,1.21f,.16f,1.68f,.72f,.64f),
            new BeastSignatureFluid(new Color(.65f,.81f,.23f), new Color(.93f,.96f,.54f), .95f,1.38f,.29f,2.19f,.49f,.62f),
            new BeastSignatureFluid(new Color(.42f,.16f,.57f), new Color(.99f,.52f,.76f), .92f,1.26f,.07f,1.27f,.79f,1.08f),
            new BeastSignatureFluid(new Color(1f,.855f,.329f), new Color(1f,.969f,.698f), .96f,1.12f,.11f,1.2f,.78f,1.09f)
        };

        private static readonly BeastSignatureFluid Ink = new BeastSignatureFluid(
            new Color(.15f,.079f,.25f), new Color(.58f,.34f,.74f), .88f,1.02f,.06f,1.58f,.88f,1.14f);

        internal static BeastSignatureFluid For(int tail, bool transformed) =>
            tail == 8 && transformed ? Ink : Materials[tail - 1];

        internal Vector3 Advance(Vector3 velocity, Vector3 point, float time, float phase, float curl, float step)
        {
            float x = point.x * 1.6f + time * 3.6f;
            float z = point.z * 1.6f - time * 2.9f;
            float strength = turbulence * (.58f + curl * .086f) * step;
            // Perpendicular derivatives give a continuous circulation field.
            // The smaller grain-dependent term separates strands along its edges.
            return velocity * drag + new Vector3(
                -Mathf.Cos(z) * strength,
                0f,
                Mathf.Sin(x) * strength + Mathf.Sin(x + z + phase) * strength * .32f - rise * step);
        }

        internal Color Light(float heat) => Color.Lerp(Tint, core, Mathf.Clamp01(heat * .83f));
    }
}
