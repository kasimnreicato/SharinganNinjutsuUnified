using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    // Also recognizes old plain Book instances retaining a scroll ThingDef.
    public static class ScrollText214
    {
        static readonly FieldInfo Title=AccessTools.Field(typeof(Book),"title"),Flavor=AccessTools.Field(typeof(Book),"descriptionFlavor"),
            Description=AccessTools.Field(typeof(Book),"description"),Invalid=AccessTools.Field(typeof(Book),"descCanBeInvalidated");
        public static BookOutcomeProperties_LearnNinjutsu Learning(ThingDef def) => def?.comps?.OfType<CompProperties_Book>()
            .SelectMany(c=>c.doers?.OfType<BookOutcomeProperties_LearnNinjutsu>()??Enumerable.Empty<BookOutcomeProperties_LearnNinjutsu>()).FirstOrDefault();
        private static readonly Dictionary<ThingDef, string> RankedNames = new Dictionary<ThingDef, string>();

        public static string Name(ThingDef def)
        {
            if (def == null) return null;
            if (RankedNames.TryGetValue(def, out string name)) return name;
            string ability = Learning(def)?.abilityDef;
            if (ability == null) return null;

            string label = def.label?.Trim();
            string prefix = NinjaLocalization.T("NE214_ScrollName", string.Empty).TrimEnd();
            if (string.IsNullOrEmpty(label) || label == "忍术卷轴" ||
                string.Equals(label, "ninjutsu scroll", StringComparison.OrdinalIgnoreCase))
                label = DefDatabase<AbilityDef>.GetNamedSilentFail(ability)?.LabelCap.ToString() ?? ability;
            else if (prefix.Length > 0 && label.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                label = label.Substring(prefix.Length).TrimStart();
            else if (label.StartsWith("卷轴：", StringComparison.Ordinal))
                label = label.Substring("卷轴：".Length).TrimStart();
            return NinjaLocalization.T("NS_RankedScrollName", NinjaRankUtility.Grade(ability), label).CapitalizeFirst();
        }

        internal static void ApplyRankedNames()
        {
            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                string name = Name(def);
                if (name == null) continue;
                RankedNames[def] = name;
                def.label = name;
                def.ClearCachedData();
            }
        }
        public static string Requirements(string ability, Pawn reader = null)
        {
            var lines = new List<string> { NinjaLocalization.T("NS_ScrollLearningTitle", NinjaRankUtility.Grade(ability)) };
            if (ability == RemovedSlashingDance.Id)
            {
                lines.Add(NinjaLocalization.T("NS_RemovedTechnique"));
                return string.Join("\n", lines);
            }

            if (TaijutsuUtility.TryGetLearningRequirement(ability, out var bodyGate))
            {
                var body = TaijutsuUtility.Get(reader);
                lines.Add(Attribute("Tai", bodyGate.body, body?.endurance ?? 0f, reader));
                lines.Add(bodyGate.speed
                    ? Attribute("Soku", bodyGate.secondary, body?.agility ?? 0f, reader)
                    : Attribute("Riki", bodyGate.secondary, body?.strength ?? 0f, reader));
                if (reader != null && (reader.RaceProps.Humanlike != true || reader.RaceProps.IsMechanoid))
                    lines.Add(NinjaLocalization.T("NAR_EA71E4F5E9C2"));
            }
            else
            {
                bool genjutsu = BasicGenjutsu.IsTechnique(ability);
                var chakra = ChakraUtility.Comp(reader);
                if (chakra != null) LegacyChakraControlMigration.Apply(chakra);
                lines.Add(Attribute(genjutsu ? "Gen" : "Nin", NinjaRules214.RequiredProficiency(reader, ability),
                    genjutsu ? chakra?.GenjutsuTraining ?? 0f : chakra?.natureMastery ?? 0f, reader));
                lines.Add(Attribute("Ken", NinjaRules214.RequiredKnowledge(reader, ability), NinjaAttributes.KnowledgePoints(reader), reader));
                if (reader == null && SealingRules.IsSeal(ability))
                    lines.Add(NinjaLocalization.T("NS_ScrollUzumakiDiscount",
                        NinjaRules214.SealRequirement(NinjaRules214.RequiredProficiency(null, ability), true),
                        NinjaRules214.SealRequirement(NinjaRules214.RequiredKnowledge(null, ability), true)));
                var affinity = ChakraAffinityUtility.Get(reader);
                string chakraKey = reader == null ? "NS_ScrollChakraRequired" :
                    affinity?.HasNoChakra == true || chakra == null ? "NS_ScrollChakraMissing" : "NS_ScrollChakraMet";
                lines.Add(NinjaLocalization.T(chakraKey));
                if (NatureUtility.TryNatureOf(ability, out var nature))
                {
                    string natureKey = reader == null ? "NS_ScrollNatureRequired" :
                        affinity?.Knows(nature) == true ? "NS_ScrollNatureMet" : "NS_ScrollNatureMissing";
                    lines.Add(NinjaLocalization.T(natureKey, NatureUtility.Label(nature)));
                }
            }

            if (reader != null && reader.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(ability)) != null)
                lines.Add("NS_ScrollAlreadyLearned".Translate().ToString());
            return string.Join("\n", lines);
        }

        private static string Attribute(string label, int required, float training, Pawn reader)
        {
            string name = NinjaLocalization.T("NUI_Attribute" + label, "").TrimEnd();
            if (reader == null) return NinjaLocalization.T("NS_ScrollAttributeRequired", name, required);
            float current = NinjaAttributes.DisplayLevel(training);
            return current < required
                ? NinjaLocalization.T("NS_ScrollAttributeMissing", name, required, current, required - current)
                : NinjaLocalization.T("NS_ScrollAttributeMet", name, required, current);
        }

        public static void Ensure(Book book)
        {
            if(book==null)return;string name=Name(book.def);if(name==null)return;
            if (!string.Equals(Title?.GetValue(book) as string, name, StringComparison.Ordinal))
                Title?.SetValue(book, name);
            string description=string.IsNullOrWhiteSpace(book.def.description)?name:book.def.description;
            if(string.IsNullOrWhiteSpace(Flavor?.GetValue(book) as string))Flavor?.SetValue(book,description);
            if(string.IsNullOrWhiteSpace(Description?.GetValue(book) as string))Description?.SetValue(book,description);
            Invalid?.SetValue(book,false);
        }
    }
    [HarmonyPatch(typeof(Book), nameof(Book.DescriptionDetailed), MethodType.Getter)]
    static class ScrollDetailedDescription
    {
        static void Postfix(Book __instance, ref string __result)
        {
            var learning = ScrollText214.Learning(__instance.def);
            if (learning == null) return;
            string description = __instance.def.description;
            __result = string.IsNullOrWhiteSpace(description)
                ? ScrollText214.Requirements(learning.abilityDef)
                : description.TrimEnd() + "\n\n" + ScrollText214.Requirements(learning.abilityDef);
        }
    }

    [HarmonyPatch(typeof(StatsReportUtility), "DescriptionEntry", new[] { typeof(Def) })]
    static class ScrollDefDescription
    {
        static void Postfix(Def __0, StatDrawEntry __result)
        {
            if (__0 is ThingDef def && ScrollText214.Learning(def) is BookOutcomeProperties_LearnNinjutsu learning)
                __result.SetReportText((def.description ?? string.Empty).TrimEnd() + "\n\n" + ScrollText214.Requirements(learning.abilityDef));
        }
    }

    [HarmonyPatch(typeof(Book), nameof(Book.GenerateBook))]
    static class ScrollGeneratedText214 { static void Postfix(Book __instance)=>ScrollText214.Ensure(__instance); }
    [HarmonyPatch(typeof(Book),nameof(Book.ExposeData))]
    static class ScrollLoadedText214 { static void Postfix(Book __instance){if(Scribe.mode==LoadSaveMode.PostLoadInit)ScrollText214.Ensure(__instance);} }
    [HarmonyPatch]
    static class ScrollTitleRepair214
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(string name in new[]{"get_LabelNoCount","get_LabelNoParenthesis","get_Title"})
            {var method=AccessTools.Method(typeof(Book),name);if(method!=null)yield return method;}
        }
        static void Prefix(Book __instance)=>ScrollText214.Ensure(__instance);
    }
}
