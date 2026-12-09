using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    internal static class OriginalCraftingStuff
    {
        internal static ThingDef For(ThingDef def)
        {
            if (def?.MadeFromStuff != true) return null;
            if (def.IsApparel && def.GetModExtension<EverydayGearExtension192>() != null) return ThingDefOf.Cloth;
            if (def.IsWeapon && def.defName.StartsWith("NS_", StringComparison.Ordinal)) return ThingDefOf.Steel;
            return null;
        }
    }

    [HarmonyPatch(typeof(ThingMaker), nameof(ThingMaker.MakeThing), typeof(ThingDef), typeof(ThingDef))]
    internal static class NinjaGearMadeWithoutStuff
    {
        private static void Prefix(ThingDef def, ref ThingDef stuff)
        {
            stuff ??= OriginalCraftingStuff.For(def);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.ExposeData))]
    internal static class NinjaGearLegacyStuff
    {
        private static void Postfix(Thing __instance)
        {
            if (Scribe.mode != LoadSaveMode.LoadingVars || __instance.Stuff != null) return;
            var original = OriginalCraftingStuff.For(__instance.def);
            if (original != null) __instance.SetStuffDirect(original);
        }
    }
}