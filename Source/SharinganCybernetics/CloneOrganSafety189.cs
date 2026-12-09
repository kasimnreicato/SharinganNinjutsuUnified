using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // A clone's copied anatomy provides effects, never a second physical organ.
    // Gate the native output paths per pawn; do not mutate shared HediffDefs.
    public static class CloneOrganSafety189
    {
        public static bool IsClone(Pawn pawn) => pawn != null &&
            (WoodReleaseUtility.IsWoodClone(pawn) || CloneTacticsPolicy.IsClone(pawn));
        public static ThingDef DroppableImplant(ThingDef item, Pawn pawn) => IsClone(pawn) ? null : item;
    }

    [HarmonyPatch(typeof(MedicalRecipesUtility), nameof(MedicalRecipesUtility.SpawnThingsFromHediffs))]
    internal static class CloneImplantHarvest189
    {
        private static bool Prefix(Pawn pawn, BodyPartRecord part, out SurgeryImplantOutput242.FallbackScope __state)
        {
            __state = null;
            if (CloneOrganSafety189.IsClone(pawn)) return false;
            if (SurgeryImplantOutput242.UseSpawnFromHediffsFallback)
                __state = SurgeryImplantOutput242.EnterFallback(pawn, part, includeDescendants: true);
            return true;
        }

        private static void Finalizer(SurgeryImplantOutput242.FallbackScope __state) =>
            SurgeryImplantOutput242.ExitFallback(__state);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            SurgeryImplantOutput242.AttachSource(instructions, choosePart: false);
    }

    [HarmonyPatch(typeof(MedicalRecipesUtility), nameof(MedicalRecipesUtility.SpawnNaturalPartIfClean))]
    internal static class CloneNaturalOrganHarvest189
    {
        private static bool Prefix(Pawn pawn, ref Thing __result)
        {
            if (!CloneOrganSafety189.IsClone(pawn)) return true;
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(Recipe_RemoveImplant), nameof(Recipe_RemoveImplant.ApplyOnPawn))]
    internal static class CloneRemoveImplant189
    {
        private static void Prefix(Pawn pawn, BodyPartRecord part, out SurgeryImplantOutput242.FallbackScope __state)
        {
            __state = SurgeryImplantOutput242.UseRemoveImplantFallback
                ? SurgeryImplantOutput242.EnterFallback(pawn, part, includeDescendants: false)
                : null;
        }

        private static void Finalizer(SurgeryImplantOutput242.FallbackScope __state) =>
            SurgeryImplantOutput242.ExitFallback(__state);

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
            SurgeryImplantOutput242.AttachSource(instructions, choosePart: true);
    }

    [HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.Spawn),
        new[] { typeof(ThingDef), typeof(IntVec3), typeof(Map), typeof(WipeMode) })]
    internal static class SurgeryImplantFallbackSpawn242
    {
        private static bool Prefix(ThingDef def, IntVec3 loc, Map map, WipeMode wipeMode, ref Thing __result) =>
            SurgeryImplantOutput242.TryInterceptFallbackSpawn(def, loc, map, wipeMode, ref __result);
    }

    internal static class SurgeryImplantOutput242
    {
        internal static bool UseRemoveImplantFallback;
        internal static bool UseSpawnFromHediffsFallback;
        [ThreadStatic] private static FallbackScope activeFallback;
        [ThreadStatic] private static bool reentrantSpawn;

        internal sealed class FallbackScope
        {
            internal readonly FallbackScope Previous;
            internal readonly Pawn Pawn;
            internal readonly BodyPartRecord Part;
            internal readonly List<Hediff> Candidates;

            internal FallbackScope(FallbackScope previous, Pawn pawn, BodyPartRecord part, List<Hediff> candidates)
            {
                Previous = previous;
                Pawn = pawn;
                Part = part;
                Candidates = candidates;
            }
        }

        internal static FallbackScope EnterFallback(Pawn pawn, BodyPartRecord part, bool includeDescendants)
        {
            var candidates = new List<Hediff>();
            if (pawn?.health?.hediffSet?.hediffs != null)
            {
                HashSet<BodyPartRecord> parts = null;
                if (includeDescendants && part != null)
                {
                    parts = new HashSet<BodyPartRecord> { part };
                    foreach (BodyPartRecord child in part.GetPartAndAllChildParts()) parts.Add(child);
                }
                foreach (Hediff h in pawn.health.hediffSet.hediffs)
                {
                    if (h?.def?.spawnThingOnRemoved == null) continue;
                    if (part == null || h.Part == part || (parts != null && h.Part != null && parts.Contains(h.Part)))
                        candidates.Add(h);
                }
            }
            var scope = new FallbackScope(activeFallback, pawn, part, candidates);
            activeFallback = scope;
            return scope;
        }

        internal static void ExitFallback(FallbackScope scope)
        {
            if (scope != null && ReferenceEquals(activeFallback, scope))
                activeFallback = scope.Previous;
        }

        internal static bool TryInterceptFallbackSpawn(ThingDef itemDef, IntVec3 pos, Map map, WipeMode mode, ref Thing result)
        {
            FallbackScope scope = activeFallback;
            if (scope == null || reentrantSpawn || itemDef == null || scope.Pawn == null) return true;
            Hediff source = MatchRemovedCandidate(scope, itemDef);
            if (source == null)
            {
                if (CloneOrganSafety189.IsClone(scope.Pawn))
                {
                    result = null;
                    return false;
                }
                return true;
            }
            scope.Candidates.Remove(source);
            reentrantSpawn = true;
            try
            {
                result = Spawn(source, itemDef, pos, map, mode);
                return false;
            }
            finally { reentrantSpawn = false; }
        }

        private static Hediff MatchRemovedCandidate(FallbackScope scope, ThingDef itemDef)
        {
            var remaining = scope.Pawn?.health?.hediffSet?.hediffs;
            Hediff fallback = null;
            for (int i = 0; i < scope.Candidates.Count; i++)
            {
                Hediff h = scope.Candidates[i];
                if (h?.def?.spawnThingOnRemoved != itemDef) continue;
                bool removed = remaining == null || !remaining.Contains(h);
                if (removed && h.Part == scope.Part) return h;
                if (removed && fallback == null) fallback = h;
                else if (fallback == null && h.Part == scope.Part) fallback = h;
            }
            return fallback;
        }

        internal static IEnumerable<CodeInstruction> AttachSource(IEnumerable<CodeInstruction> instructions, bool choosePart)
        {
            var original = instructions.ToList();
            var code = original.Select(i => new CodeInstruction(i)).ToList();
            MethodInfo spawn = AccessTools.Method(typeof(GenSpawn), nameof(GenSpawn.Spawn),
                new[] { typeof(ThingDef), typeof(IntVec3), typeof(Map), typeof(WipeMode) });
            int spawnIndex = code.FindIndex(instruction => instruction.Calls(spawn));
            FieldInfo drop = AccessTools.Field(typeof(HediffDef), nameof(HediffDef.spawnThingOnRemoved));
            FieldInfo hediffDef = AccessTools.Field(typeof(Hediff), nameof(Hediff.def));
            int dropIndex = spawnIndex > 0 ? code.FindLastIndex(spawnIndex - 1, instruction => instruction.LoadsField(drop)) : -1;
            if (dropIndex < 1 || !code[dropIndex - 1].LoadsField(hediffDef))
            {
                EnableFallback(choosePart, "Could not locate the original implant in the surgery output.");
                return original;
            }

            // The removed Hediff is already on the stack. Pass it to the exact spawn call.
            code[spawnIndex].operand = AccessTools.Method(typeof(SurgeryImplantOutput242), nameof(Spawn));
            InsertBefore(code, dropIndex - 1, new CodeInstruction(OpCodes.Dup));
            if (choosePart)
            {
                int selectIndex = code.FindIndex(instruction => instruction.operand is MethodInfo method &&
                    (method.DeclaringType == typeof(Enumerable) || method.DeclaringType == typeof(GenCollection)) &&
                    method.Name == nameof(Enumerable.FirstOrDefault) &&
                    method.IsGenericMethod && method.GetGenericArguments()[0] == typeof(Hediff) &&
                    method.GetParameters().Length == 2);
                if (selectIndex < 0)
                {
                    EnableFallback(true, "Could not locate the implant selected for surgery.");
                    return original;
                }
                var nativeSearch = (MethodInfo)code[selectIndex].operand;
                string replacement = nativeSearch.GetParameters()[1].ParameterType == typeof(Predicate<Hediff>)
                    ? nameof(FindListImplant) : nameof(FindImplant);
                code[selectIndex].operand = AccessTools.Method(typeof(SurgeryImplantOutput242), replacement);
                InsertBefore(code, selectIndex, new CodeInstruction(OpCodes.Ldarg_2));
            }
            return code;
        }

        private static void EnableFallback(bool removeImplant, string reason)
        {
            if (removeImplant) UseRemoveImplantFallback = true;
            else UseSpawnFromHediffsFallback = true;
            Log.Message("[SharinganCybernetics] Surgery implant output compatibility fallback enabled (" +
                (removeImplant ? "Recipe_RemoveImplant.ApplyOnPawn" : "MedicalRecipesUtility.SpawnThingsFromHediffs") +
                "): " + reason);
        }

        private static void InsertBefore(List<CodeInstruction> code, int index, CodeInstruction instruction)
        {
            instruction.labels.AddRange(code[index].labels);
            code[index].labels.Clear();
            code.Insert(index, instruction);
        }

        private static Hediff FindImplant(IEnumerable<Hediff> hediffs, Func<Hediff, bool> matches, BodyPartRecord part) =>
            hediffs.FirstOrDefault(hediff => matches(hediff) &&
                (hediff.Part == part ||
                    (hediff.def.defName != GameComponent_IzanagiAwakening.TripleEye &&
                     hediff.TryGetComp<HediffComp_MangekyoTechnique>() == null && hediff.TryGetComp<HediffComp_Rinnegan>() == null)));

        private static Hediff FindListImplant(List<Hediff> hediffs, Predicate<Hediff> matches, BodyPartRecord part) =>
            FindImplant(hediffs, matches.Invoke, part);

        private static Thing Spawn(Hediff source, ThingDef itemDef, IntVec3 pos, Map map, WipeMode mode)
        {
            if (CloneOrganSafety189.DroppableImplant(itemDef, source.pawn) == null ||
                (itemDef.defName == Byakugan.Item &&
                 (!NinjaResearch156.CanHarvest(Byakugan.Eye) || !Byakugan.CanHarvest(source)))) return null;
            if (source.def.defName != GameComponent_IzanagiAwakening.TripleEye &&
                source.TryGetComp<HediffComp_MangekyoTechnique>() == null && source.TryGetComp<HediffComp_Rinnegan>() == null)
                return GenSpawn.Spawn(itemDef, pos, map, mode);
            Thing eye = ThingMaker.MakeThing(itemDef);
            EyeItemProvenance242.Capture(eye, source);
            return GenSpawn.Spawn(eye, pos, map, mode);
        }
    }
}
