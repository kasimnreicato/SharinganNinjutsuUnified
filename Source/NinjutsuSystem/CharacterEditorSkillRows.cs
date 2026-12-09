using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    // Character Editor draws the labels with SkillUI, but its button positions
    // use hard-coded vanilla indices (every custom skill receives index 12).
    // Read the same ordered list as SkillUI so all controls edit their own row.
    [HarmonyPatch]
    internal static class CharacterEditorSkillRowsPatch
    {
        private static readonly MethodInfo SkillIndexMethod = FindSkillIndexMethod();
        private static readonly FieldInfo DisplayedSkillsField =
            AccessTools.Field(typeof(SkillUI), "skillDefsInListOrderCached");

        private static MethodInfo FindSkillIndexMethod()
        {
            System.Type editorType = AccessTools.TypeByName("CharacterEditor.SkillTool");
            return editorType == null ? null :
                AccessTools.Method(editorType, "GetSkillIndex", new[] { typeof(SkillDef) });
        }

        private static bool Prepare() => SkillIndexMethod != null;
        private static MethodBase TargetMethod() => SkillIndexMethod;

        private static bool Prefix(SkillDef __0, ref int __result)
        {
            if (__0 == null) return true;
            var displayedSkills = DisplayedSkillsField?.GetValue(null) as List<SkillDef>;
            // SkillUI.Reset uses this exact stable ordering. The cache normally
            // already exists before Character Editor opens its skills panel.
            if (displayedSkills == null)
                displayedSkills = DefDatabase<SkillDef>.AllDefs
                    .OrderByDescending(def => def.listOrder).ToList();
            int index = FindDisplayedIndex(displayedSkills, __0);
            if (index < 0) return true;
            __result = index;
            return false;
        }

        internal static int FindDisplayedIndex(IList<SkillDef> displayedSkills, SkillDef skill)
        {
            if (displayedSkills == null || skill == null) return -1;
            for (int i = 0; i < displayedSkills.Count; i++)
                if (displayedSkills[i] == skill) return i;
            return -1;
        }
    }
}
