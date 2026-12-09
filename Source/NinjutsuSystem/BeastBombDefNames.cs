using System;
using System.Collections.Generic;
using HarmonyLib;
using Verse;

namespace NinjutsuSystem
{
    // Keep projectile definitions legal while accepting the names in earlier saves.
    internal static class BeastBombDefNames
    {
        internal static string For(int tails, bool volley = false) =>
            (volley ? "NS_TailedBeastBombVolley" : "NS_TailedBeastBomb") + tails + "Projectile";
        internal static string Upgrade(string name)
        {
            if (name == null) return null;
            for (int tails = 1; tails <= 9; tails++)
                if (name == "NS_TailedBeastBomb" + tails) return For(tails);
            for (int tails = 8; tails <= 9; tails++)
                if (name == "NS_TailedBeastBombVolley" + tails) return For(tails, true);
            return name;
        }
        internal static string UpgradeThingID(string id)
        {
            if (string.IsNullOrEmpty(id)) return id;
            string prefix = id.StartsWith("Thing_", StringComparison.Ordinal) ? "Thing_" : "";
            string value = id.Substring(prefix.Length);
            foreach (bool volley in new[] { false, true })
                for (int tails = volley ? 8 : 1; tails <= 9; tails++)
                {
                    string oldName = (volley ? "NS_TailedBeastBombVolley" : "NS_TailedBeastBomb") + tails;
                    if (!value.StartsWith(oldName, StringComparison.Ordinal)) continue;
                    string number = value.Substring(oldName.Length);
                    if (number.Length == 0) continue;
                    bool digits = true;
                    foreach (char c in number) if (c < '0' || c > '9') { digits = false; break; }
                    int parsed;
                    if (digits && int.TryParse(number, out parsed) && parsed >= 0)
                        return prefix + For(tails, volley) + number;
                }
            return id;
        }
    }

    [HarmonyPatch(typeof(BackCompatibility), nameof(BackCompatibility.BackCompatibleDefName))]
    internal static class BeastBombLegacyDefPatch
    {
        static void Prefix(Type defType, ref string defName)
        { if (defType == typeof(ThingDef)) defName = BeastBombDefNames.Upgrade(defName); }
    }
    [HarmonyPatch(typeof(Thing), "set_ThingID")]
    internal static class BeastBombLegacyThingIDPatch
    {
        static void Prefix(Thing __instance, ref string value)
        {
            if (Scribe.mode == LoadSaveMode.LoadingVars &&
                __instance.def?.thingClass == typeof(Projectile_TailedBeastBomb))
                value = BeastBombDefNames.UpgradeThingID(value);
        }
    }
    [HarmonyPatch(typeof(LoadIDsWantedBank), nameof(LoadIDsWantedBank.RegisterLoadIDReadFromXml),
        new[] { typeof(string), typeof(Type), typeof(string), typeof(IExposable) })]
    internal static class BeastBombLegacyReferencePatch
    {
        static void Prefix(ref string targetLoadID, Type targetType)
        {
            if (targetType != null && typeof(Thing).IsAssignableFrom(targetType))
                targetLoadID = BeastBombDefNames.UpgradeThingID(targetLoadID);
        }
    }
    [HarmonyPatch(typeof(LoadIDsWantedBank), nameof(LoadIDsWantedBank.RegisterLoadIDListReadFromXml),
        new[] { typeof(List<string>), typeof(string), typeof(IExposable) })]
    internal static class BeastBombLegacyReferenceListPatch
    {
        static void Prefix(ref List<string> targetLoadIDList)
        {
            if (targetLoadIDList == null) return;
            // Do not mutate another caller's list or touch unrelated references.
            var converted = new List<string>(targetLoadIDList);
            for (int i = 0; i < converted.Count; i++) converted[i] = BeastBombDefNames.UpgradeThingID(converted[i]);
            targetLoadIDList = converted;
        }
    }
}
