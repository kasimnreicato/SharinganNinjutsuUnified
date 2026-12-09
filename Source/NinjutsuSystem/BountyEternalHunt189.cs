using System.Collections.Generic;
using System.Linq;
using Verse;

namespace NinjutsuSystem
{
    public sealed partial class BountyOffer
    {
        public bool eternalHunt189;
        private void ExposeHunt189() => Scribe_Values.Look(ref eternalHunt189, "eternalHunt189");
    }

    public static class BountyEternalHunt189
    {
        public static bool AvailableDay(int day) => BountyIntel156.Hash(day.ToString(), 189) % 10000 < 1000;

        // Stable 10% daily chance, shared by all boards. Reopening never rerolls it.
        public static void Append(List<BountyOffer> offers, int day)
        {
            string id = day + "_eternal_hunt189";
            if (offers == null || !AvailableDay(day) || offers.Any(o => o?.id == id) ||
                GameComponent_NinjaBounties.Current?.Used(id) == true) return;
            string[] issuers = BountyCatalog.Clans.Where(clan => BountyIntel156.RankUnlocked(clan, 4)).ToArray();
            if (issuers.Length == 0) return;
            var offer = new BountyOffer
            {
                id = id, day = day, rank = 4, rules = 1, task = BountyTask.Ninja,
                kind = BountyKind.Combat, eternalHunt189 = true,
                clan = issuers[(int)(BountyIntel156.Hash(id, 190) % (uint)issuers.Length)],
                enemies = 3, reward = 8000, deposit = 1200, durationDays = 10,
                requiredScore = 220
            };
            BountyIntel156.Ensure(offer);
            offers.Add(offer);
        }
    }
}
