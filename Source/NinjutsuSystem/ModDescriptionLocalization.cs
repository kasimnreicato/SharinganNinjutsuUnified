using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using Verse;

namespace NinjutsuSystem
{
    internal static class ModDescriptionLocalization
    {
        internal const string ChineseName="重生，到了边缘世界当上最强忍者";
        internal const string EnglishName="Reborn in RimWorld: Rise of the Strongest Shinobi";
        private static readonly Dictionary<string, string> Descriptions = new Dictionary<string, string>();
        internal static bool IsThisMod(ModMetaData mod) => string.Equals(mod.PackageId, "KasiNotFound.SharinganNinjutsuUnified", StringComparison.OrdinalIgnoreCase);
        internal static bool English => string.Equals(LanguageDatabase.activeLanguage?.folderName, "English", StringComparison.OrdinalIgnoreCase);
        internal static string Description(ModMetaData mod, string fallback)
        {
            string path = Path.Combine(mod.RootDir.FullName, "About", English ? "Description_English.txt" : "Description_ChineseSimplified.txt");
            if (Descriptions.TryGetValue(path, out string text)) return text;
            if (!File.Exists(path)) return fallback;
            text = File.ReadAllText(path);
            Descriptions[path] = text;
            return text;
        }
    }

    [HarmonyPatch(typeof(ModMetaData), "get_Name")]
    internal static class ModNameLocalizationPatch
    {
        static void Postfix(ModMetaData __instance, ref string __result)
        {
            if (ModDescriptionLocalization.IsThisMod(__instance))
                __result = ModDescriptionLocalization.English?ModDescriptionLocalization.EnglishName:ModDescriptionLocalization.ChineseName;
        }
    }

    [HarmonyPatch(typeof(ModMetaData), "get_Description")]
    internal static class ModDescriptionLocalizationPatch
    {
        static void Postfix(ModMetaData __instance, ref string __result)
        {
            if (ModDescriptionLocalization.IsThisMod(__instance))
                __result = ModDescriptionLocalization.Description(__instance, __result);
        }
    }
}
