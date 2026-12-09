using UnityEngine;
using Verse;
namespace NinjutsuSystem {
    // Only used by our own UI. Empty optional descriptions must not create active tips.
    public static class NinjaTooltip167 {
        public static bool HasText(string text) => !string.IsNullOrWhiteSpace(text);
        public static TipSignal Signal(string text, string fallback = null) =>
            new TipSignal(HasText(text) ? text : HasText(fallback) ? fallback : string.Empty);
        public static void Region(Rect rect, string text) {
            if (HasText(text)) TooltipHandler.TipRegion(rect, Signal(text));
        }
    }
}
