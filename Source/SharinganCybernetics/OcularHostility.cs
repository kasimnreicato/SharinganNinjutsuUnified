using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    internal static class OcularHostility
    {
        private sealed class CommonEffect : CompAbilityEffect { }
        // Call the native common ability effect exactly once, before temporary
        // or permanent control replaces Faction/HomeFaction. The stun subclass
        // cannot call its own base Apply: that would also apply an unscaled stun.
        internal static void Apply(CompAbilityEffect effect,LocalTargetInfo target,LocalTargetInfo dest)
        {
            new CommonEffect {parent=effect.parent,props=effect.props}.Apply(target,dest);
        }
    }
}
