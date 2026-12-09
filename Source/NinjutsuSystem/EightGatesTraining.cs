using System;
using System.Text;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Training survives closing/removing the active gate and does not require a chakra reservoir.
    public class Hediff_EightGatesTraining : HediffWithComps
    {
        public override bool Visible => false;
        public override bool ShouldRemove => false;
    }

    public class HediffCompProperties_EightGatesTraining : HediffCompProperties
    {
        public HediffCompProperties_EightGatesTraining() => compClass = typeof(HediffComp_EightGatesTraining);
    }

    public class HediffComp_EightGatesTraining : HediffComp
    {
        private int highestUnlockedGate;
        private int asakujakuTrainingUses;
        private int hirudoraTrainingUses;
        private int asakujakuSessionUses;
        private int hirudoraSessionUses;
        private int restUntilTick;
        private bool sessionActive;
        private int lastObservedGate;
        private int learningStateVersion;

        internal void ReconcileLearning()
        {
            Pawn pawn = parent.pawn;
            if (learningStateVersion >= 1 || pawn?.abilities == null) return;
            // Old stamina initialization granted the selector without studying.
            var affinity = ChakraAffinityUtility.Get(pawn);
            float progress = affinity?.HasNoChakra == true ? affinity.taijutsuStudy :
                ChakraUtility.Comp(pawn)?.Progress("NS_EightGates") ?? 0f;
            bool completed = EightGatesTrainingUtility.CompletedStudy(progress);
            learningStateVersion = 1;
            AbilityDef selector = DefDatabase<AbilityDef>.GetNamedSilentFail("NS_EightGates");
            if (completed)
            {
                if (selector != null && pawn.abilities.GetAbility(selector) == null)
                    pawn.abilities.GainAbility(selector);
                return;
            }
            foreach (string id in new[] { "NS_EightGates", "SC_Asakujaku", "SC_Hirudora", "SC_Sekizo", "SC_NightGuy" })
            {
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(id);
                if (def != null && pawn.abilities.GetAbility(def) != null) pawn.abilities.RemoveAbility(def);
            }
        }

        public int HighestUnlockedGate => 8;
        public int AsakujakuTrainingUses => asakujakuTrainingUses;
        public int HirudoraTrainingUses => hirudoraTrainingUses;
        public int AsakujakuSessionUses => asakujakuSessionUses;
        public int HirudoraSessionUses => hirudoraSessionUses;
        public int RestUntilTick => restUntilTick;
        public bool SessionActive => sessionActive;
        public int RestTicksRemaining => 0;

        internal void RefreshUnlocks()
        {
            highestUnlockedGate = 8;
            restUntilTick = 0; asakujakuSessionUses = 0; hirudoraSessionUses = 0;
            asakujakuTrainingUses = 0; hirudoraTrainingUses = 0;
        }

        internal void ObserveGate(int gate)
        { RefreshUnlocks(); lastObservedGate = Mathf.Clamp(gate, 0, 8); sessionActive = false; }

        internal void EndHighGateSession()
        { RefreshUnlocks(); sessionActive = false; lastObservedGate = 0; }

        internal void RecordTechnique(string ability, int gate) { }

        internal void CopyFrom(HediffComp_EightGatesTraining source)
        {
            if (source == null || source == this) return;
            highestUnlockedGate = source.highestUnlockedGate;
            asakujakuTrainingUses = source.asakujakuTrainingUses;
            hirudoraTrainingUses = source.hirudoraTrainingUses;
            asakujakuSessionUses = source.asakujakuSessionUses;
            hirudoraSessionUses = source.hirudoraSessionUses;
            restUntilTick = source.restUntilTick;
            sessionActive = source.sessionActive;
            lastObservedGate = source.lastObservedGate;
            learningStateVersion = source.learningStateVersion;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref highestUnlockedGate, "eightGatesHighestUnlocked");
            Scribe_Values.Look(ref asakujakuTrainingUses, "eightGatesAsakujakuTrainingUses");
            Scribe_Values.Look(ref hirudoraTrainingUses, "eightGatesHirudoraTrainingUses");
            Scribe_Values.Look(ref asakujakuSessionUses, "eightGatesAsakujakuSessionUses");
            Scribe_Values.Look(ref hirudoraSessionUses, "eightGatesHirudoraSessionUses");
            Scribe_Values.Look(ref restUntilTick, "eightGatesRestUntilTick");
            Scribe_Values.Look(ref sessionActive, "eightGatesSessionActive");
            Scribe_Values.Look(ref lastObservedGate, "eightGatesLastObservedGate");
            Scribe_Values.Look(ref learningStateVersion, "eightGatesLearningStateVersion", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                highestUnlockedGate = Mathf.Clamp(highestUnlockedGate, 0, 8);
                asakujakuTrainingUses = Mathf.Clamp(asakujakuTrainingUses, 0, EightGatesTrainingUtility.TrainingUsesRequired);
                hirudoraTrainingUses = Mathf.Clamp(hirudoraTrainingUses, 0, EightGatesTrainingUtility.TrainingUsesRequired);
                asakujakuSessionUses = Mathf.Clamp(asakujakuSessionUses, 0, EightGatesTrainingUtility.SessionUseLimit);
                hirudoraSessionUses = Mathf.Clamp(hirudoraSessionUses, 0, EightGatesTrainingUtility.SessionUseLimit);
                lastObservedGate = Mathf.Clamp(lastObservedGate, 0, 8);
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (parent.pawn?.IsHashIntervalTick(60) != true) return;
            RefreshUnlocks();
            int gate = EightGatesTrainingUtility.CurrentGate(parent.pawn);
            // Once the death gate starts, being downed does not interrupt its fatal countdown.
            if (parent.pawn.Dead || (parent.pawn.Downed && gate != 8)) gate = 0;
            ObserveGate(gate);
        }
    }

    public static class EightGatesTrainingUtility
    {
        public const int TrainingUsesRequired = 20;
        public const int SessionUseLimit = 3;
        public const int RestDurationTicks = 120000;
        public const float LearningRequired = 12000f;
        public static bool CompletedStudy(float progress) => !float.IsNaN(progress) &&
            !float.IsInfinity(progress) && progress >= LearningRequired;
        private static readonly int[] MeleeThresholds = { 0, 2, 5, 9, 14, 18, 20 };
        internal static int Now => Find.TickManager?.TicksGame ?? 0;

        public static int MeleeThreshold(int gate) => gate >= 1 && gate <= 6 ? MeleeThresholds[gate] : 0;

        public static HediffComp_EightGatesTraining Get(Pawn pawn)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_EightGatesTraining");
            return def == null ? null : pawn?.health?.hediffSet?.GetFirstHediffOfDef(def)?.TryGetComp<HediffComp_EightGatesTraining>();
        }

        public static HediffComp_EightGatesTraining Ensure(Pawn pawn)
        {
            if (pawn?.RaceProps?.Humanlike != true || pawn.RaceProps.IsMechanoid || pawn.health?.hediffSet == null) return null;
            HediffComp_EightGatesTraining comp = Get(pawn);
            if (comp == null)
            {
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_EightGatesTraining");
                if (def == null) return null;
                comp = pawn.health.AddHediff(def).TryGetComp<HediffComp_EightGatesTraining>();
            }
            comp?.ReconcileLearning();
            comp?.RefreshUnlocks();
            return comp;
        }

        public static int CurrentGate(Pawn pawn)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_EightGatesActive");
            Hediff active = def == null ? null : pawn?.health?.hediffSet?.GetFirstHediffOfDef(def);
            return active == null ? 0 : Mathf.Clamp(Mathf.RoundToInt(active.Severity), 1, 8);
        }

        public static bool HasLearned(Pawn pawn)
        {
            Ensure(pawn);
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail("NS_EightGates");
            return def != null && pawn?.abilities?.GetAbility(def) != null;
        }

        // This is the single policy point for which gates are blocked during recovery.
        public static bool RestCanGate(Pawn pawn, int gate, out string reason)
        { reason = null; return true; }

        public static bool CanOpen(Pawn pawn, int gate, out string reason)
        {
            reason = null;
            if (pawn?.RaceProps?.Humanlike != true || pawn.RaceProps.IsMechanoid || pawn.health?.hediffSet == null || gate < 0 || gate > 8)
            { reason = NinjaLocalization.T("NAR_339A49B23E4C"); return false; }
            int current = CurrentGate(pawn);
            if (current == 8 && gate != 8)
            { reason = NinjaLocalization.T("NAR_C75A3D76C11E"); return false; }
            if (gate == 0) return true;
            if (!HasLearned(pawn))
            { reason = NinjaLocalization.T("NAR_GatesNeedLearning"); return false; }
            if (pawn.Dead || pawn.Downed)
            { reason = NinjaLocalization.T("NAR_CC9EAB2D873F"); return false; }
            return TaijutsuUtility.CanOpen(pawn, gate, out reason);
        }

        public static int RequiredTechniqueGate(string ability) =>
            ability == "SC_Asakujaku" ? 6 : ability == "SC_Hirudora" ? 7 :
            ability == "SC_Sekizo" || ability == "SC_NightGuy" ? 8 : 0;

        public static bool CanUseTechnique(Pawn pawn, string ability, out string reason)
        {
            reason = null;
            int required = RequiredTechniqueGate(ability);
            if (required == 0) return true;
            if (pawn?.RaceProps?.Humanlike != true || pawn.RaceProps.IsMechanoid || pawn.Dead || pawn.Downed)
            { reason = NinjaLocalization.T("NAR_894D8A46E901"); return false; }
            if (!HasLearned(pawn))
            { reason = NinjaLocalization.T("NAR_GatesNeedLearning"); return false; }
            int gate = CurrentGate(pawn);
            if (gate < required)
            { reason = NinjaLocalization.T("NAR_9C350DC833F8", required, gate); return false; }
            return true;
        }

        // Call exactly once after a complete technique has successfully begun, never per projectile/hit.
        public static void RecordTechniqueUse(Pawn pawn, string ability) { }

        public static void CopyProgress(Pawn source, Pawn clone)
        {
            if (source == null || clone == null || source == clone) return;
            HediffComp_EightGatesTraining origin = Ensure(source);
            HediffComp_EightGatesTraining copied = Ensure(clone);
            if (origin == null || copied == null) return;
            // An intentional inherited grant remains valid after migration.
            if (HasLearned(source))
            {
                AbilityDef selector = DefDatabase<AbilityDef>.GetNamedSilentFail("NS_EightGates");
                if (selector != null && clone.abilities?.GetAbility(selector) == null)
                    clone.abilities?.GainAbility(selector);
            }
            int gate = CurrentGate(source);
            origin.ObserveGate(gate);
            HediffDef activeDef = DefDatabase<HediffDef>.GetNamedSilentFail("NS_EightGatesActive");
            Hediff sourceActive = activeDef == null ? null : source.health.hediffSet.GetFirstHediffOfDef(activeDef);
            Hediff cloneActive = activeDef == null ? null : clone.health.hediffSet.GetFirstHediffOfDef(activeDef);
            if (sourceActive != null && HasLearned(clone) && CanOpen(source, gate, out _))
            {
                if (cloneActive == null)
                {
                    cloneActive = HediffMaker.MakeHediff(activeDef, clone);
                    cloneActive.Severity = gate;
                    clone.health.AddHediff(cloneActive);
                }
                else cloneActive.Severity = gate;
                cloneActive.TryGetComp<HediffComp_EightGates>()?.CopyRuntimeFrom(sourceActive.TryGetComp<HediffComp_EightGates>());
                EightGatesVisualUtility.Sync(clone, gate);
            }
            else if (cloneActive != null)
            {
                clone.health.RemoveHediff(cloneActive);
                EightGatesVisualUtility.Sync(clone, 0);
            }
            copied.CopyFrom(origin);
            clone.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        public static string GetTrainingSummary(Pawn pawn)
        { return NinjaLocalization.T("NAR_StaminaGatePolicy"); }

        internal static void NotifyGateChanged(Pawn pawn, int gate)
        {
            Ensure(pawn)?.ObserveGate(gate);
        }

        internal static void NotifyGateRemoved(Pawn pawn, int removedGate)
        { Get(pawn)?.EndHighGateSession(); }

        internal static bool SynchronizeActiveState(Pawn pawn, Hediff active)
        {
            int gate = Mathf.Clamp(Mathf.RoundToInt(active.Severity), 1, 8);
            if (pawn.Dead || (pawn.Downed && gate != 8) || !HasLearned(pawn) || TaijutsuUtility.Ensure(pawn) == null)
            { pawn.health.RemoveHediff(active); return false; }
            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned", new Type[] { typeof(DamageInfo?), typeof(Hediff) })]
    public static class EightGatesDownedCleanupPatch
    {
        public static void Postfix(Pawn ___pawn)
        {
            if (___pawn?.health?.hediffSet == null) return;
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_EightGatesActive");
            Hediff active = def == null ? null : ___pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (active != null && Mathf.RoundToInt(active.Severity) != 8) ___pawn.health.RemoveHediff(active);
        }
    }
}
