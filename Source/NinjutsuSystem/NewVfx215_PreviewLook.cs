using UnityEngine;

namespace NinjutsuSystem.Visuals215
{
    internal static class PreviewLook
    {
        private static readonly Color WindTint = new Color(245f / 255, 244f / 255, 240f / 255);

        internal static Color Wind(Color color) => Apply(color, WindTint, 1f, 1.06f, .37f);
        internal static Color Fire(Color color) => Apply(color, Color.clear, 1.70f, 1.80f, 0f);
        internal static Color Water(Color color) => Apply(color, Color.clear, 1.06f, 1.80f, 0f);

        private static Color Apply(Color color, Color tint, float opacity, float highlight, float tintAmount)
        {
            if (color.a <= 0) return color;
            float peak = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            float lift = 1 + (highlight - 1) * peak;
            Color dyed = Color.Lerp(color, tint, tintAmount);
            return new Color(Mathf.Clamp01(dyed.r * lift), Mathf.Clamp01(dyed.g * lift),
                Mathf.Clamp01(dyed.b * lift), Mathf.Clamp01(color.a * opacity));
        }
    }
}