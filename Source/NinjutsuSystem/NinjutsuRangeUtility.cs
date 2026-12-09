using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjutsuRangeUtility
    {
        // The actual verb includes weather and other mods' adjustments, as well
        // as our mastery/control/affinity patches. Never reconstruct that range
        // from a second catalog value after the player has chosen a target.
        public static float Current(Pawn pawn, string ability)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(ability);
            Verb verb = def == null ? null : pawn?.abilities?.GetAbility(def)?.verb;
            if (verb != null) return Mathf.Max(0f, verb.EffectiveRange);
            float range = def?.verbProperties?.range ?? FiveElementCatalog.Get(ability)?.Range ?? 0f;
            if (ability == "NS_GreatFireball") return NinjutsuGrowth.FireballRange(pawn);
            return Mathf.Max(0f, range * MasteryUtility.RangeFactor(pawn, ability));
        }
        public static bool Contains(Pawn pawn, string ability, LocalTargetInfo target)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(ability);
            Verb verb = def == null ? null : pawn?.abilities?.GetAbility(def)?.verb;
            float range = Current(pawn, ability);
            if (range <= 0f) return true;
            if (verb != null)
                return !verb.OutOfRange(pawn.Position, target,
                    target.HasThing ? target.Thing.OccupiedRect() : CellRect.SingleCell(target.Cell));
            return pawn != null && pawn.Position.DistanceTo(target.Cell) <= range + .001f;
        }
    }
}
