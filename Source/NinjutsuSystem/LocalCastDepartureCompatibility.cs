using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    internal static class LocalCastDepartureCompatibility
    {
        [ThreadStatic]
        private static List<Verb_CastAbility> resolving;

        internal static bool HasMap(Pawn pawn) => pawn?.Spawned == true && pawn.Map != null;

        internal static void Begin(Verb_CastAbility cast)
        {
            resolving ??= new List<Verb_CastAbility>(2);
            resolving.Add(cast);
        }

        internal static void End() => resolving.RemoveAt(resolving.Count - 1);

        internal static void Cancel(Pawn pawn, Verb_CastAbility cast)
        {
            if (cast == null || resolving?.Contains(cast) == true) return;
            if (pawn?.stances?.curStance is Stance_Busy busy && ReferenceEquals(busy.verb, cast))
                pawn.stances.CancelBusyStanceSoft();
            cast.Reset();
        }
    }

    // This vanilla verb dispatches the local-target Activate overload.
    [HarmonyPatch(typeof(Verb_CastAbility), "TryCastShot")]
    internal static class LocalCastMapGuard
    {
        [HarmonyPriority(Priority.First)]
        static bool Prefix(Verb_CastAbility __instance, ref bool __result, out bool __state)
        {
            Pawn pawn = __instance.CasterPawn;
            __state = LocalCastDepartureCompatibility.HasMap(pawn);
            if (!__state)
            {
                LocalCastDepartureCompatibility.Cancel(pawn, __instance);
                __result = false;
                return false;
            }

            LocalCastDepartureCompatibility.Begin(__instance);
            return true;
        }

        static void Finalizer(bool __state)
        {
            if (__state) LocalCastDepartureCompatibility.End();
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.DeSpawn))]
    internal static class LocalCastDepartureReset
    {
        static void Prefix(Pawn __instance, out Verb_CastAbility __state) =>
            __state = (__instance.stances?.curStance as Stance_Warmup)?.verb as Verb_CastAbility;

        static void Postfix(Pawn __instance, Verb_CastAbility __state)
        {
            if (LocalCastDepartureCompatibility.HasMap(__instance)) return;
            LocalCastDepartureCompatibility.Cancel(__instance, __state);
            var abilities = __instance.abilities?.AllAbilitiesForReading;
            if (abilities == null) return;
            // A self-teleport may briefly despawn while its current effect is resolving.
            foreach (Ability ability in abilities)
                if (ability?.verb is Verb_CastAbility cast && cast.Bursting)
                    LocalCastDepartureCompatibility.Cancel(__instance, cast);
        }
    }
}
