using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    [HarmonyPatch(typeof(PawnDiedOrDownedThoughtsUtility), nameof(PawnDiedOrDownedThoughtsUtility.TryGiveThoughts),
        new Type[] { typeof(Pawn), typeof(DamageInfo?), typeof(PawnDiedOrDownedThoughtsKind) })]
    internal static class ShadowCloneDeathThoughtPatch
    {
        private static bool Prefix(Pawn __0) => !CloneCreationRules.IsTemporaryClone(__0);
    }

    // Old saves can still contain death letters and memories from the former Kill postfix.
    // Run once after each load; never edit the saved file or match characters by display name.
    public class GameComponent_ShadowCloneDeathCleanup : GameComponent
    {
        private bool checkedThisLoad;
        public GameComponent_ShadowCloneDeathCleanup(Game game) { }
        public override void GameComponentTick()
        {
            if (checkedThisLoad) return;
            checkedThisLoad = true;
            int removedMemories = 0, removedLetters = 0;
            int now = Find.TickManager.TicksGame;
            var knownDeathTicks = new List<int>();
            if (Find.LetterStack != null)
            {
                foreach (Letter letter in Find.LetterStack.LettersListForReading.ToList())
                {
                    Thing target = letter.lookTargets?.PrimaryTarget.Thing;
                    Pawn pawn = target as Pawn ?? (target as Corpse)?.InnerPawn;
                    bool shadowClone = ShadowCloneBarEntriesPatch.IsShadowClone(pawn);
                    if (!shadowClone && (letter.def != LetterDefOf.Death || !CloneCreationRules.IsTemporaryClone(pawn)))
                        continue;
                    if (shadowClone && letter.def == LetterDefOf.Death) knownDeathTicks.Add(letter.arrivalTick);
                    Find.LetterStack.RemoveLetter(letter);
                    removedLetters++;
                }
            }
            var colonists = PawnsFinder.AllMapsWorldAndTemporary_Alive.ToList();
            // Gather event times before removing linked memories; witness memories omit otherPawn.
            foreach (Pawn pawn in colonists)
            {
                var memories = pawn.needs?.mood?.thoughts?.memories;
                if (memories == null) continue;
                foreach (Thought_Memory thought in memories.Memories)
                    if (IsDeathMemory(thought) && ShadowCloneBarEntriesPatch.IsShadowClone(thought.otherPawn))
                        knownDeathTicks.Add(now - thought.age);
            }
            foreach (Pawn pawn in colonists)
            {
                var handler = pawn.needs?.mood?.thoughts?.memories;
                if (handler == null) continue;
                var snapshot = handler.Memories.ToList();
                foreach (Thought_Memory thought in snapshot)
                {
                    if (!IsDeathMemory(thought)) continue;
                    bool linkedClone = CloneCreationRules.IsTemporaryClone(thought.otherPawn);
                    bool matchingWitness = thought.otherPawn == null && IsWitnessMemory(thought) &&
                        knownDeathTicks.Any(t => Math.Abs(t - (now - thought.age)) <= 150) &&
                        !snapshot.Any(t => t.otherPawn != null && !ShadowCloneBarEntriesPatch.IsShadowClone(t.otherPawn)
                            && IsDeathMemory(t) && Math.Abs(t.age - thought.age) <= 150);
                    if (!linkedClone && !matchingWitness) continue;
                    handler.RemoveMemory(thought);
                    removedMemories++;
                }
            }
            if (removedMemories > 0 || removedLetters > 0)
                Log.Message($"[NinjutsuSystem] Removed {removedMemories} shadow-clone death memories and {removedLetters} clone letters.");
        }

        private static bool IsWitnessMemory(Thought_Memory thought) =>
            thought.def == ThoughtDefOf.WitnessedDeathAlly || thought.def == ThoughtDefOf.WitnessedDeathNonAlly ||
            thought.def == ThoughtDefOf.WitnessedDeathFamily || thought.def == ThoughtDefOf.WitnessedDeathBloodlust;

        private static bool IsDeathMemory(Thought_Memory thought)
        {
            string name = thought.def.defName;
            return IsWitnessMemory(thought) || name.IndexOf("Died", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Death", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Killed", StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Dead", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
