using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class CommonCloneSelection
    {
        private static int frame = -1;
        private static readonly List<Pawn> members = new List<Pawn>();
        private static readonly HashSet<AbilityDef> shared = new HashSet<AbilityDef>();
        private static bool active;
        public static List<Pawn> Members { get { Refresh(); return members; } }
        public static bool Active { get { Refresh(); return active; } }
        public static bool Includes(AbilityDef def) { Refresh(); return !active || def != null && shared.Contains(def); }
        public static bool AppliesTo(Pawn pawn) { Refresh(); return active && members.Contains(pawn); }
        public static HashSet<T> Intersection<T>(IEnumerable<IEnumerable<T>> sets)
        {
            HashSet<T> result = null;
            foreach (IEnumerable<T> set in sets)
            { if (result == null) result = new HashSet<T>(set); else result.IntersectWith(set); }
            return result ?? new HashSet<T>();
        }
        public static bool UsesSharedCommands(List<Pawn> selected)=>selected.Count>1&&selected.Any(CloneTacticsPolicy.IsClone);
        public static HashSet<AbilityDef> CommonFor(List<Pawn> selected)=>Intersection(selected.Select(p=>
            p.abilities?.AllAbilitiesForReading.Where(a=>
                CloneCreationRules.Allowed(p,a.def.defName) && EightGatesTrainingUtility.RequiredTechniqueGate(a.def.defName)<=EightGatesTrainingUtility.CurrentGate(p))
                .Select(a=>a.def)??Enumerable.Empty<AbilityDef>()));
        private static void Refresh()
        {
            if (frame == Time.frameCount) return;
            frame = Time.frameCount; members.Clear(); shared.Clear(); active = false;
            if (!(Find.UIRoot is UIRoot_Play) || Find.Selector == null) return;
            members.AddRange(Find.Selector.SelectedObjects.OfType<Pawn>().Where(p => p.Spawned &&
                p.Faction == Faction.OfPlayer).Distinct());
            active = UsesSharedCommands(members);
            if (!active) return;
            shared.UnionWith(CommonFor(members));
        }
    }

    // Also group ocular/vanilla commands which are intentionally outside our
    // custom group-cast wrapper. Native Command_Ability owns their interaction.
    [HarmonyPatch(typeof(Command_Ability), nameof(Command_Ability.GroupsWith))]
    public static class CommonCloneAbilityGrouping
    {
        public static void Postfix(Command_Ability __instance, Gizmo other, ref bool __result)
        {
            if (other is Command_Ability command && CommonCloneSelection.AppliesTo(__instance.Ability?.pawn) &&
                CommonCloneSelection.AppliesTo(command.Ability?.pawn) &&
                __instance.Ability?.def == command.Ability?.def && CommonCloneSelection.Includes(command.Ability?.def))
                __result = true;
        }
    }
}
