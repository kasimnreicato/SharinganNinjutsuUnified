using System;

namespace NinjutsuSystem
{
    public static class TeleportMovementRules
    {
        public static int Interval(int priority) => priority >= 3 ? 120 : priority == 2 ? 240 : 600;
        public static int PreparationPriority(int blinkPriority, int markPriority) =>
            blinkPriority <= 0 || markPriority <= 0 ? 0 : Math.Max(blinkPriority, markPriority);
        public static bool Ready(int priority, bool tactical, int now, int lastTeleport) => priority > 0 &&
            (priority >= 2 || tactical) && now - lastTeleport >= Interval(priority);
        public static bool Useful(float currentError, float landingError, float travel) =>
            travel >= 6f && currentError - landingError >= 3f;
        public static bool Better(int priority, float error, int kind, int previousPriority, float previousError, int previousKind)
        {
            if (priority != previousPriority) return priority > previousPriority;
            if (kind != previousKind) return kind < previousKind; // Existing mark, direct flicker, new mark preparation.
            return error < previousError;
        }
    }
}
