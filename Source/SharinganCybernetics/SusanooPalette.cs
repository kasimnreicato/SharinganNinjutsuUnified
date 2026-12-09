using System;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    internal sealed class SusanooPalette
    {
        internal static readonly SusanooPalette Purple = new SusanooPalette(0,
            Color.white, new Color(.32f,.035f,.69f), new Color(.61f,.16f,1f), new Color(.91f,.65f,1f));
        internal static readonly SusanooPalette Emerald = new SusanooPalette(1,
            new Color(.25f,1f,.59f), new Color(.045f,.56f,.22f), new Color(.11f,.94f,.45f), new Color(.65f,1f,.82f));
        internal static readonly SusanooPalette WaterBlue = new SusanooPalette(2,
            new Color(.28f,.78f,1f), new Color(.05f,.35f,.69f), new Color(.15f,.69f,1f), new Color(.65f,.90f,1f));
        internal static readonly SusanooPalette Vermilion = new SusanooPalette(3,
            new Color(1f,.38f,.26f), new Color(.69f,.11f,.045f), new Color(1f,.25f,.12f), new Color(1f,.69f,.54f));
        internal const int Count = 4;
        internal readonly int Index;
        internal readonly Color Tint, Fill, Energy, Highlight;
        internal bool IsPurple => Index == 0;
        private Material formation;

        private SusanooPalette(int index, Color tint, Color fill, Color energy, Color highlight)
        {
            Index = index;
            Tint = tint;
            Fill = fill;
            Energy = energy;
            Highlight = highlight;
        }

        internal static SusanooPalette ForTechnique(MangekyoTechnique? technique)
        {
            switch (technique)
            {
                case MangekyoTechnique.Kotoamatsukami: return Emerald;
                case MangekyoTechnique.Kamui: return WaterBlue;
                case MangekyoTechnique.Amaterasu:
                case MangekyoTechnique.Tsukuyomi: return Vermilion;
                default: return Purple;
            }
        }

        internal static SusanooPalette ForPawn(Pawn pawn)
        {
            var set = pawn?.health?.hediffSet;
            if (set == null) return Purple;
            MangekyoTechnique? fallback = null;
            foreach (var hediff in set.hediffs)
            {
                var eye = hediff.TryGetComp<HediffComp_MangekyoTechnique>();
                var inherited = hediff.TryGetComp<HediffComp_Rinnegan>()?.PrimaryInheritedTechnique;
                var technique = eye?.Technique ?? inherited;
                if (!technique.HasValue || (int)technique.Value < 0) continue;
                var part = hediff.Part;
                if (part != null && set.PartIsMissing(part)) continue;
                // Use anatomical labels, independent of UI language or portrait facing.
                string side = part?.woundAnchorTag ?? part?.untranslatedCustomLabel;
                if (side?.IndexOf("Left", StringComparison.OrdinalIgnoreCase) >= 0)
                    return ForTechnique(technique);
                if (fallback == null) fallback = technique;
            }
            return ForTechnique(fallback);
        }

        internal static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        internal Material Art(string original) => IsPurple
            ? MaterialPool.MatFrom(original, ShaderDatabase.Transparent)
            : MaterialPool.MatFrom(original + "_palette", ShaderDatabase.Transparent, Tint);

        internal Material Formation => formation ??= Art("Things/Pawn/Susanoo/SusanooFlameWisp");
        internal Color FormationColor(float alpha) => WithAlpha(IsPurple ? new Color(.90f,.78f,1f) : Color.white, alpha);
    }
}
