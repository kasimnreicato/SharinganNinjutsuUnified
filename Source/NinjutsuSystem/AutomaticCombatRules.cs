using System;

namespace NinjutsuSystem
{
    // Saved enum values must remain stable. This policy is also exercised without Unity.
    public enum AutomaticCombatStyle { Balanced, Melee, Ranged, Skirmish, Kite }
    public enum AutomaticAttackKind { Other, Enhancement, Taijutsu, Thrust, Ranged }

    public static class AutomaticCombatRules
    {
        public const int CastInterval = 180;
        public static AutomaticCombatStyle Effective(AutomaticCombatStyle selected, bool meleeFormation) =>
            meleeFormation ? AutomaticCombatStyle.Melee : selected;

        public static bool Allows(AutomaticCombatStyle style, AutomaticAttackKind kind)
        {
            if (kind == AutomaticAttackKind.Other) return true;
            if (style == AutomaticCombatStyle.Melee) return kind != AutomaticAttackKind.Ranged;
            if (style == AutomaticCombatStyle.Ranged || style == AutomaticCombatStyle.Skirmish || style == AutomaticCombatStyle.Kite)
                return kind == AutomaticAttackKind.Ranged;
            return true;
        }

        public static bool AllowsAt(AutomaticCombatStyle style, AutomaticAttackKind kind, float distance)
        {
            if (!Allows(style, kind) || distance < 0f) return false;
            if (kind == AutomaticAttackKind.Enhancement) return distance <= 10f;
            if (kind == AutomaticAttackKind.Thrust) return distance <= 4f;
            if (kind == AutomaticAttackKind.Taijutsu) return distance <= 8f;
            if (kind == AutomaticAttackKind.Ranged) return distance > 3f;
            return true;
        }

        public static float DesiredRange(float availableRange, float preferredRange)
        {
            if (availableRange <= 3f) return 1.5f;
            return Math.Min(Math.Max(4f, preferredRange), availableRange * .8f);
        }

        public static bool Retreat(AutomaticCombatStyle style, float distance, float desiredRange) =>
            style == AutomaticCombatStyle.Kite ? distance < desiredRange * .8f :
            style == AutomaticCombatStyle.Ranged || style == AutomaticCombatStyle.Skirmish ? distance < Math.Max(3f, desiredRange * .45f) :
            distance < 3f;

        public static bool CastReady(int now, int lastCast, bool followupPending) =>
            !followupPending && now - lastCast >= CastInterval;
    }
}
