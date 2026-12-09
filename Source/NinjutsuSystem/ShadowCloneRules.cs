using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class ShadowCloneRules
    {
        public static float SourceReserve => Mathf.Max(50f, NinjutsuBalance.S.cloneReserve);
        public static int Count(float currentChakra, bool multiple)
        {
            float threshold = multiple ? 20f : 30f;
            if (float.IsNaN(currentChakra) || float.IsInfinity(currentChakra) || currentChakra < threshold) return 0;
            currentChakra = Mathf.Max(0f, currentChakra - SourceReserve);
            int cap = multiple ? 15 : 5;
            return currentChakra >= threshold * cap ? cap : Mathf.FloorToInt(currentChakra / threshold);
        }

        public static bool IsCloneAbility(string ability) => ability == "NS_ShadowClone" || ability == "NS_MultiShadowClone";
        public static string AbilityName(bool multiple) => multiple ? "NS_MultiShadowClone" : "NS_ShadowClone";

        public static bool HasDismissible(Pawn pawn) => pawn?.Spawned == true &&
            !pawn.health.hediffSet.hediffs.Any(h => h.TryGetComp<HediffComp_ShadowClone>() != null) &&
            ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).Busy(pawn) && !(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).WaterBusy(pawn) ||
             Find.Maps.SelectMany(m => m.mapPawns.AllPawnsSpawned).Any(p => !WaterCloneUtility.IsWater(p) && p.health.hediffSet.hediffs.Any(h => h.TryGetComp<HediffComp_ShadowClone>()?.Source == pawn)));
        public static void Dismiss(Pawn pawn)
        {
            if (pawn?.Spawned != true) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).Cancel(pawn, false);
            foreach (Pawn clone in Find.Maps.SelectMany(m => m.mapPawns.AllPawnsSpawned).Where(p =>
                !WaterCloneUtility.IsWater(p) && p.health.hediffSet.hediffs.Any(h => h.TryGetComp<HediffComp_ShadowClone>()?.Source == pawn)).ToList())
                ShadowCloneUtility.Dissipate(clone, true);
            ClearFailedCooldown(pawn, false); ClearFailedCooldown(pawn, true);
        }

        public static bool CanRequest(Pawn pawn, bool multiple, out string reason)
        {
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed)
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_2BC92456920C"); return false; }
            if (CloneCreationRules.IsTemporaryClone(pawn)) { reason = NinjaLocalization.T("NCD_CloneCannotCreate"); return false; }
            if (SealingArts.Blocked(pawn, AbilityName(multiple), out reason)) return false;
            var chakra = ChakraUtility.PaymentComp(pawn);
            if (chakra == null)
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_EA5613245976"); return false; }
            if ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).Busy(pawn))
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_C9C306058D95"); return false; }
            if (Count(chakra.chakra, multiple) == 0)
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_A3C107E9100B", (multiple ? 20 : 30), chakra.chakra); return false; }
            reason = null;
            return true;
        }

        internal static bool GateActivation(Ability ability, ref bool result)
        {
            if (ability?.def?.defName == "NS_WaterClone")
            {
                if (WaterCloneUtility.HasDismissible(ability.pawn)) { WaterCloneUtility.Dismiss(ability.pawn); result = true; return false; }
                if (WaterCloneUtility.CanRequest(ability.pawn, out string waterReason)) return true;
                if (ability.pawn?.Spawned == true) Messages.Message(waterReason, ability.pawn, MessageTypeDefOf.RejectInput, false);
                result = false; return false;
            }
            if (!IsCloneAbility(ability?.def?.defName)) return true;
            if (HasDismissible(ability.pawn)) { Dismiss(ability.pawn); result = true; return false; }
            if (CanRequest(ability.pawn, ability.def.defName == "NS_MultiShadowClone", out string reason)) return true;
            if (ability.pawn?.Spawned == true)
                Messages.Message(reason, ability.pawn, MessageTypeDefOf.RejectInput, false);
            result = false;
            return false;
        }

        internal static void ClearFailedCooldown(Pawn pawn, bool multiple)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(AbilityName(multiple));
            if (def != null) pawn?.abilities?.GetAbility(def)?.ResetCooldown();
        }
    }

    // Ability.PreActivate starts cooldown before calling CompAbilityEffect.Apply.
    // Gate both ordinary and legacy Psycast instances before that point.
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class ShadowCloneActivationGate
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Ability __instance, ref bool __result) => ShadowCloneRules.GateActivation(__instance, ref __result);
    }

    [HarmonyPatch(typeof(Psycast), nameof(Psycast.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class ShadowClonePsycastActivationGate
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Psycast __instance, ref bool __result) => ShadowCloneRules.GateActivation(__instance, ref __result);
    }
}
