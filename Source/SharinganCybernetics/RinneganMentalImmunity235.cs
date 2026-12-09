using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    internal static class RinneganMentalImmunity235
    {
        internal static bool Active(Pawn pawn)
        {
            var set = pawn?.health?.hediffSet;
            if (set == null || pawn.Dead)
                return false;
            foreach (var hediff in set.hediffs)
                if (hediff is Hediff_AddedPart && hediff.def.defName == "SC_RinneganHediff" &&
                    (hediff.Part == null || !set.PartIsMissing(hediff.Part)))
                    return true;
            return false;
        }

        static bool PsychicName(string id) => id.IndexOf("Psychic", StringComparison.OrdinalIgnoreCase) >= 0;

        internal static bool HarmfulHediff(HediffDef def) => def != null && def.isBad &&
            (PsychicName(def.defName) || def.defName == "BrainwipeComa" || def.defName == "SC_HypnosisControlled" ||
             def.defName.StartsWith("SC_Tsukuyomi", StringComparison.Ordinal));

        internal static bool HarmfulDamage(DamageDef def) => def != null && PsychicName(def.defName);

        internal static bool PsychicThought(ThoughtDef def) => def != null &&
            (def.effectMultiplyingStat == StatDefOf.PsychicSensitivity || PsychicName(def.defName) ||
             def.workerClass == typeof(ThoughtWorker_PsychicDrone) || def.defName == "BioferriteGenerator");

        internal static bool HarmfulEffect(AbilityDef ability, CompAbilityEffect effect)
        {
            if (OcularControlRules.IsControl(ability.defName) || ability.defName == "PsychicSlaughter")
                return true;
            if (!effect.Props.psychic && !(effect is CompAbilityEffect_GiveHediffPsychic))
                return false;
            // 原版专注和隐身同样标记 psychic，按实际施加的状态判断增益。
            if (effect.Props is CompProperties_AbilityGiveHediff give && give.hediffDef != null)
                return give.hediffDef.isBad;
            return ability.hostile;
        }

        internal static void ClearExisting(Pawn pawn)
        {
            if (!Active(pawn))
                return;
            var state=pawn.mindState?.mentalStateHandler?.CurState;
            if(state?.def!=MentalStateDefOf.Berserk||JinchurikiHost.RampageTails(pawn)==0)
                state?.RecoverFromState();
            foreach (var hediff in pawn.health.hediffSet.hediffs.Where(h => HarmfulHediff(h.def)).ToArray())
                pawn.health.RemoveHediff(hediff);
        }
    }

    public sealed class GameComponent_RinneganMentalImmunity235 : GameComponent
    {
        public GameComponent_RinneganMentalImmunity235(Game game) { }

        public override void LoadedGame()
        {
            foreach (var pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
                RinneganMentalImmunity235.ClearExisting(pawn);
        }
    }

    [HarmonyPatch(typeof(MentalStateHandler), nameof(MentalStateHandler.TryStartMentalState))]
    internal static class RinneganMentalState235
    {
        static bool Prefix(Pawn ___pawn, MentalStateDef __0, ref bool __result)
        {
            if (!RinneganMentalImmunity235.Active(___pawn) ||
                (__0==MentalStateDefOf.Berserk&&JinchurikiHost.RampageTails(___pawn)>0))
                return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(MentalBreaker), "get_CanDoRandomMentalBreaks")]
    internal static class RinneganMentalBreak235
    {
        static void Postfix(Pawn ___pawn, ref bool __result)
        {
            if (__result && RinneganMentalImmunity235.Active(___pawn))
                __result = false;
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff),
        new[] { typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult) })]
    internal static class RinneganPsychicHediff235
    {
        static bool Prefix(Pawn ___pawn, Hediff __0) =>
            !RinneganMentalImmunity235.HarmfulHediff(__0?.def) || !RinneganMentalImmunity235.Active(___pawn);
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    internal static class RinneganPsychicDamage235
    {
        static bool Prefix(Pawn __instance, ref DamageInfo __0, ref bool __1)
        {
            if (!RinneganMentalImmunity235.HarmfulDamage(__0.Def) || !RinneganMentalImmunity235.Active(__instance))
                return true;
            __1 = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(ThoughtWorker), nameof(ThoughtWorker.CurrentState))]
    internal static class RinneganPsychicThought235
    {
        static void Postfix(ThoughtWorker __instance, Pawn p, ref ThoughtState __result)
        {
            var def = __instance.def;
            if (!__result.Active || !RinneganMentalImmunity235.PsychicThought(def))
                return;
            int stage = __result.StageIndexFor(def);
            if (stage >= 0 && stage < def.stages.Count && def.stages[stage]?.baseMoodEffect < 0 &&
                RinneganMentalImmunity235.Active(p))
                __result = ThoughtState.Inactive;
        }
    }

    [HarmonyPatch(typeof(Thought), nameof(Thought.MoodOffset))]
    internal static class RinneganPsychicMood235
    {
        static void Postfix(Thought __instance, ref float __result)
        {
            if (__result < 0 && RinneganMentalImmunity235.PsychicThought(__instance.def) &&
                RinneganMentalImmunity235.Active(__instance.pawn))
                __result = 0;
        }
    }

    [HarmonyPatch]
    internal static class RinneganPsychicAbility235
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            var signature = new[] { typeof(IEnumerable<CompAbilityEffect>), typeof(LocalTargetInfo), typeof(LocalTargetInfo) };
            yield return AccessTools.DeclaredMethod(typeof(Ability), "ApplyEffects", signature);
            yield return AccessTools.DeclaredMethod(typeof(Psycast), "ApplyEffects", signature);
        }

        static bool Prefix(Ability __instance, ref IEnumerable<CompAbilityEffect> __0, LocalTargetInfo __1)
        {
            if (!RinneganMentalImmunity235.Active(__1.Pawn) ||
                OcularControlRules.IsRampageControl(__1.Pawn,__instance.def.defName) ||
                !__0.Any(effect => RinneganMentalImmunity235.HarmfulEffect(__instance.def, effect)))
                return true;
            var remaining = __0.Where(effect => !RinneganMentalImmunity235.HarmfulEffect(__instance.def, effect)).ToArray();
            __0 = remaining;
            return remaining.Length != 0;
        }
    }

    [HarmonyPatch]
    internal static class RinneganLanceEffects235
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(CompTargetEffect_PsychicShock), nameof(CompTargetEffect.DoEffectOn));
            yield return AccessTools.DeclaredMethod(typeof(CompTargetEffect_Berserk), nameof(CompTargetEffect.DoEffectOn));
            yield return AccessTools.DeclaredMethod(typeof(CompTargetEffect_BrainDamageChance), nameof(CompTargetEffect.DoEffectOn));
        }

        static bool Prefix(CompTargetEffect __instance, Thing __1)
        {
            if (__instance is CompTargetEffect_BrainDamageChance &&
                !__instance.parent.AllComps.Any(c => c is CompTargetEffect_PsychicShock || c is CompTargetEffect_Berserk))
                return true;
            return !RinneganMentalImmunity235.Active(__1 as Pawn);
        }
    }

    [HarmonyPatch]
    internal static class RinneganLanceTarget235
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.DeclaredMethod(typeof(CompTargetEffect), nameof(CompTargetEffect.CanApplyOn));
            yield return AccessTools.DeclaredMethod(typeof(CompTargetEffect_PsychicShock), nameof(CompTargetEffect.CanApplyOn));
        }

        static void Postfix(CompTargetEffect __instance, Thing __0, ref bool __result)
        {
            if (__result && (__instance is CompTargetEffect_PsychicShock || __instance is CompTargetEffect_Berserk) &&
                RinneganMentalImmunity235.Active(__0 as Pawn))
                __result = false;
        }
    }

    [HarmonyPatch]
    internal static class RinneganPsychicRitual235
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var name in new[] { "Brainwipe", "Philophagy", "Chronophagy" })
            {
                var type = AccessTools.TypeByName("Verse.AI.Group.PsychicRitualToil_" + name);
                var method = type == null ? null : AccessTools.DeclaredMethod(type, "ApplyOutcome");
                if (method?.GetParameters().Any(p => p.Name == "target" && p.ParameterType == typeof(Pawn)) == true)
                    yield return method;
            }
        }

        static bool Prefix(Pawn target) => !RinneganMentalImmunity235.Active(target);
    }
}
