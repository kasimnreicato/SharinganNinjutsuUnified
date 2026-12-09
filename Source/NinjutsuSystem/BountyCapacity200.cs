using System.Collections.Generic;
using System.Linq;
using Verse;

namespace NinjutsuSystem
{
    public static class BountyCapacity200
    {
        public static int Maximum => new[] { 3, 5, 7, 10 }[NinjaResearch156.Tier("CommissionCapacity", 3)];

        // A registered squad remains busy while walking to the map edge, away,
        // or waiting to return after cancellation. Use the ledger, not Spawned.
        public static HashSet<Pawn> Assigned(GameComponent_NinjaBounties ledger)
        {
            var assigned = new HashSet<Pawn>();
            if (ledger?.contracts == null) return assigned;
            foreach (var contract in ledger.contracts)
            {
                if (contract == null || (!contract.Open && !contract.HasAwayPawns)) continue;
                if (contract.squad != null)
                    foreach (var pawn in contract.squad.Where(p => p != null)) assigned.Add(pawn);
                if (contract.HasAwayPawns)
                    foreach (var pawn in contract.GetDirectlyHeldThings().OfType<Pawn>()) assigned.Add(pawn);
            }
            return assigned;
        }
    }
}
