using System;
using System.Collections.Generic;

namespace NinjutsuSystem
{
    // Gameplay clock only: pausing, saving and changing game speed cannot reset tolerance.
    public sealed class SoldierPillDoseHistory
    {
        public const int DayTicks = 60000;
        public const int WindowTicks = 3 * DayTicks;
        public List<int> doseTicks = new List<int>();
        public int activeUntil;
        public int pendingPeak;

        public void Prune(int now) => doseTicks.RemoveAll(t => now - t >= WindowTicks);

        public float TakeDose(int now)
        {
            Prune(now);
            float multiplier = RecoveryMultiplier(doseTicks.Count);
            doseTicks.Add(now);
            activeUntil = now + DayTicks;
            // Remember the exposure peak even when old doses age out before the drug wears off.
            if (doseTicks.Count >= 3) pendingPeak = Math.Max(pendingPeak, doseTicks.Count);
            return multiplier;
        }

        public int FinishEffect(int now)
        {
            if (activeUntil == 0 || now < activeUntil) return 0;
            activeUntil = 0;
            int peak = pendingPeak;
            pendingPeak = 0;
            return peak;
        }

        public static float RecoveryMultiplier(int previousDoses) => (float)Math.Pow(0.4, Math.Max(0, previousDoses));
    }
}
