using System;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // The ordinary saved chakra learning dictionary is the authoritative record.
    // Merely owning a formerly auto-granted Ability is never proof of learning.
    public static class FlyingRaijinLearning
    {
        public const string Record = "SC_FlyingRaijinMark", Blink = "SC_FlyingRaijinBlink";
        public const float Required = 12000f;
        private static readonly string[] Pair = { Record, Blink };
        public static bool IsAbility(string name) => name == Record || name == Blink;
        public static bool Learned(Pawn pawn)
        {
            Pawn source = CloneTacticsPolicy.Source(pawn);
            return (source != null && (ChakraUtility.Comp(source)?.Progress(Record) ?? 0f) >= Required) ||
                   (ChakraUtility.Comp(pawn)?.Progress(Record) ?? 0f) >= Required;
        }
        public static bool CanUse(Pawn pawn, out string reason)
        {
            if (pawn?.RaceProps?.Humanlike != true || ChakraAffinityUtility.Get(pawn)?.HasNoChakra != false || ChakraUtility.Comp(pawn) == null)
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_4766C12224BA"); return false; }
            if (!Learned(pawn))
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_FEEA088AFC1B"); return false; }
            reason = null; return true;
        }
        public static void Sync(Pawn pawn)
        {
            if (pawn?.abilities == null || pawn.Destroyed) return;
            bool learned = CanUse(pawn, out _);
            foreach (string id in Pair)
            {
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(id);
                if (def == null) continue;
                Ability existing = pawn.abilities.GetAbility(def);
                if(learned&&existing!=null&&(existing is Psycast||existing.verb is Verb_CastPsycast||id==Blink&&!(existing is Ability_RaijinInstant206)))
                {
                    int cooldown=existing.CooldownTicksRemaining;
                    pawn.abilities.RemoveAbility(def);pawn.abilities.GainAbility(def);
                    if(cooldown>0&&id!=Blink)NinjutsuMasteryCooldownPatch.CopyRemaining(pawn.abilities.GetAbility(def),cooldown);
                    existing=pawn.abilities.GetAbility(def);
                }
                if (learned && existing == null) pawn.abilities.GainAbility(def);
                else if (!learned && existing != null) pawn.abilities.RemoveAbility(def);
            }
            // Existing coordinate/pawn mark objects retain their source references.
            FlyingRaijinCombo.Sync(pawn);
        }
        internal static bool Gate(Ability ability, ref bool result)
        {
            if (!IsAbility(ability?.def?.defName) || CanUse(ability.pawn, out string reason)) return true;
            if (ability.pawn?.Spawned == true) Messages.Message(reason, ability.pawn, MessageTypeDefOf.RejectInput, false);
            result = false; return false;
        }
    }

    [HarmonyPatch(typeof(NinjutsuLearning), nameof(NinjutsuLearning.Sync))]
    internal static class FlyingRaijinLearnedAbilitiesSyncPatch
    { private static void Postfix(Pawn pawn) => FlyingRaijinLearning.Sync(pawn); }

    [HarmonyPatch(typeof(BookOutcomeDoer_LearnNinjutsu), nameof(BookOutcomeDoer_LearnNinjutsu.OnReadingTick))]
    internal static class FlyingRaijinScrollCompletionPatch
    {
        private static void Postfix(BookOutcomeDoer_LearnNinjutsu __instance, Pawn pawn)
        { if (NinjutsuManualScroll.IsManual(pawn,__instance.Book)&&__instance.Props.abilityDef == FlyingRaijinLearning.Record) FlyingRaijinLearning.Sync(pawn); }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class FlyingRaijinActivationLearningPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Ability __instance, ref bool __result) => FlyingRaijinLearning.Gate(__instance, ref __result);
    }
    [HarmonyPatch(typeof(Psycast), nameof(Psycast.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class FlyingRaijinPsycastLearningPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Psycast __instance, ref bool __result) => FlyingRaijinLearning.Gate(__instance, ref __result);
    }

    // Loaded world/caravan pawns may not pass SpawnSetup. Reconcile them once as
    // well, so old auto-granted abilities cannot survive as a free unlock.
    public sealed class GameComponent_FlyingRaijinLearningMigration : GameComponent
    {
        private bool checkedThisLoad;
        public GameComponent_FlyingRaijinLearningMigration(Game game) { }
        public override void FinalizeInit(){base.FinalizeInit();Reconcile();}
        private void Reconcile()
        {
            if (checkedThisLoad || Scribe.mode != LoadSaveMode.Inactive) return;
            checkedThisLoad = true;
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive) FlyingRaijinLearning.Sync(pawn);
        }
        public override void GameComponentTick()=>Reconcile();
    }
}
