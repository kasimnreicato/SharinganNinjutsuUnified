using System;

namespace NinjutsuSystem
{
    public static class FlyingRaijinComboRules
    {
        public const string AbilityId = "NS_FlyingRaijinSecondStep";
        public const float BlinkCost = 15f;
        public const int ArrivalTicks = 6;
        public const int ImpactTicks = 12;
        public static bool Sphere(string id) => id == "NS_Rasengan" || id == "NS_OdamaRasengan";
        public static bool MobileStage(int stage) => stage == 2;
        // Entry and hit must happen on different ticks so the landing and
        // existing Rasengan impact visuals have a chance to be rendered.
        public static bool AdvanceVisible(FlyingRaijinComboState state, Action strike)
        {
            if (state.stage < 3 || --state.ticks > 0) return false;
            if (state.stage == 3)
            {
                state.stage = 4; state.totalTicks = state.ticks = ImpactTicks;
                strike(); return false;
            }
            return true;
        }
        public static bool AutomaticStyle(AutomaticCombatStyle style) =>
            style == AutomaticCombatStyle.Balanced || style == AutomaticCombatStyle.Melee;
        public static bool Budget(float available, float sphereCost, float costMultiplier) =>
            available + .001f >= sphereCost + BlinkCost * costMultiplier;
        public static bool LinkedPriorities(int combo, int mark, int blink, int sphere) =>
            combo > 0 && mark > 0 && blink > 0 && sphere > 0;
        public static bool PreferLarge(bool normalReady, bool largeReady, int normalPriority, int largePriority) =>
            largeReady && (!normalReady || largePriority >= normalPriority);
    }
}
