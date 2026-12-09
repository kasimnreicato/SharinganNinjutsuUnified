using System.Collections.Generic;

namespace NinjutsuSystem
{
    // Save-wide identity, not a count of currently spawned map pawns.
    public sealed class TailedBeastLedger
    {
        private readonly Dictionary<int, int> identities = new Dictionary<int, int>();
        private readonly HashSet<int> pending = new HashSet<int>();
        public static bool Valid(int tails) => tails >= 1 && tails <= 9;
        public bool Occupied(int tails) => identities.ContainsKey(tails) || pending.Contains(tails);
        public bool Begin(int tails) => Valid(tails) && !identities.ContainsKey(tails) && pending.Add(tails);
        public void Cancel(int tails) => pending.Remove(tails);
        public bool Claim(int tails, int pawnId)
        {
            if (!Valid(tails) || pawnId <= 0) return false;
            if (identities.TryGetValue(tails, out int existing)) return existing == pawnId;
            identities.Add(tails, pawnId);
            return true;
        }
        public bool Matches(int tails, int pawnId) =>
            identities.TryGetValue(tails, out int existing) && existing == pawnId;
        public bool Release(int tails,int pawnId)
        {
            if(!Matches(tails,pawnId)||pending.Contains(tails))return false;
            return identities.Remove(tails);
        }
        public void Clear() { identities.Clear(); pending.Clear(); }
    }
}
