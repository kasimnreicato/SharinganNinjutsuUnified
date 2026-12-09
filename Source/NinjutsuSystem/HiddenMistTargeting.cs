using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ThreatDisabled))]
    internal static class HiddenMistThreat
    {
        private static void Postfix(Pawn __instance, IAttackTargetSearcher disabledFor, ref bool __result)
        {
            if (!__result && HiddenMist.Blocks(disabledFor?.Thing, __instance)) __result = true;
        }
    }

    [HarmonyPatch(typeof(AttackTargetFinder), nameof(AttackTargetFinder.BestAttackTarget))]
    internal static class HiddenMistAttackSearch
    {
        private static void Prefix(IAttackTargetSearcher searcher, ref Predicate<Thing> validator)
        {
            Thing actor = searcher?.Thing;
            if (actor?.Map?.GetComponent<MapComponent_HiddenMist>()?.HasClouds != true) return;
            Predicate<Thing> requested = validator;
            validator = candidate => !HiddenMist.Blocks(actor, candidate) && (requested == null || requested(candidate));
        }
    }

    [HarmonyPatch]
    internal static class HiddenMistDirectTarget
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type[] direct = { typeof(LocalTargetInfo) };
            Type[] validate = { typeof(LocalTargetInfo), typeof(bool) };
            Type[] start = { typeof(LocalTargetInfo), typeof(LocalTargetInfo), typeof(bool), typeof(bool), typeof(bool), typeof(bool) };
            foreach (Type type in new[] { typeof(Verb), typeof(Verb_CastAbility) })
            {
                yield return AccessTools.DeclaredMethod(type, nameof(Verb.CanHitTarget), direct);
                yield return AccessTools.DeclaredMethod(type, nameof(Verb.ValidateTarget), validate);
                yield return AccessTools.DeclaredMethod(type, nameof(Verb.TryStartCastOn), start);
            }
        }

        [HarmonyPriority(Priority.Last)]
        private static bool Prefix(Verb __instance, LocalTargetInfo __0, ref bool __result)
        {
            if (!HiddenMist.Blocks(__instance.Caster, __0.Thing)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Verb), nameof(Verb.CanHitTargetFrom))]
    internal static class HiddenMistAimFrom
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Verb __instance, LocalTargetInfo targ, ref bool __result)
        {
            if (__result && HiddenMist.Blocks(__instance.Caster, targ.Thing)) __result = false;
        }
    }

    [HarmonyPatch(typeof(Verb), "TryCastNextBurstShot")]
    internal static class HiddenMistBurst
    {
        private static bool Prefix(Verb __instance)
        {
            if (!HiddenMist.Blocks(__instance.Caster, __instance.CurrentTarget.Thing)) return true;
            __instance.Reset();
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.DynamicDrawPhaseAt))]
    internal static class HiddenMistPawnDraw
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Pawn __instance, DrawPhase phase) =>
            phase != DrawPhase.Draw || !HiddenMist.HiddenFromPlayer(__instance);
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.DrawGUIOverlay))]
    internal static class HiddenMistPawnOverlay
    {
        private static bool Prefix(Pawn __instance) => !HiddenMist.HiddenFromPlayer(__instance);
    }

    [HarmonyPatch(typeof(GenUI), nameof(GenUI.ThingsUnderMouse))]
    internal static class HiddenMistMouseTargets
    {
        private static void Postfix(List<Thing> __result)
        {
            if (Find.CurrentMap?.GetComponent<MapComponent_HiddenMist>()?.HasClouds == true)
                __result.RemoveAll(thing => thing is Pawn pawn && HiddenMist.HiddenFromPlayer(pawn));
        }
    }

    [HarmonyPatch(typeof(Selector), "SelectInternal")]
    internal static class HiddenMistSelection
    {
        private static bool Prefix(object obj) => !(obj is Pawn pawn) || !HiddenMist.HiddenFromPlayer(pawn);
    }
}