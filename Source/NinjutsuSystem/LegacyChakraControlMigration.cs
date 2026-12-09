using System.Globalization;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    [HarmonyPatch(typeof(Pawn_SkillTracker), nameof(Pawn_SkillTracker.ExposeData))]
    internal static class LegacyChakraControlMigration
    {
        private sealed class SavedSkill
        {
            public int Level;
            public float Experience;
        }

        private static readonly ConditionalWeakTable<Pawn, SavedSkill> Pending =
            new ConditionalWeakTable<Pawn, SavedSkill>();

        private static void Prefix(Pawn ___pawn)
        {
            if (Scribe.mode != LoadSaveMode.LoadingVars || ___pawn == null) return;
            var skills = Scribe.loader.curXmlParent?["skills"];
            var old = skills?.SelectSingleNode("li[def='NS_ChakraControl']");
            if (old == null) return;

            int.TryParse(old["level"]?.InnerText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int level);
            float.TryParse(old["xpSinceLastLevel"]?.InnerText, NumberStyles.Float, CultureInfo.InvariantCulture, out float xp);
            Pending.Remove(___pawn);
            Pending.Add(___pawn, new SavedSkill { Level = level, Experience = xp });
            skills.RemoveChild(old);
        }

        internal static void Apply(HediffComp_Chakra chakra)
        {
            Pawn pawn = chakra.parent.pawn;
            if (Scribe.mode == LoadSaveMode.LoadingVars || pawn == null ||
                !Pending.TryGetValue(pawn, out var old)) return;
            Pending.Remove(pawn);
            chakra.ImportLegacyControl(old.Level, old.Experience);
        }
    }
}
