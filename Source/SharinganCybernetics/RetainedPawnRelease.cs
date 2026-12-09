using System;
using System.Collections.Generic;
using System.Linq;

namespace SharinganCybernetics
{
    // Keep ownership until the destination confirms acceptance. Native spawning
    // can re-enter PostDestroy when it wipes the core's occupied cell.
    internal sealed class RetainedPawnRelease<T> where T : class
    {
        private bool releasing;
        internal int Release(List<T> held, Func<T, bool> returnPawn, Action<T, Exception> failed)
        {
            if (releasing) return 0;
            releasing = true;
            int count = 0;
            try
            {
                foreach (T pawn in held.Where(p => p != null).Distinct().ToList())
                {
                    try
                    {
                        if (!returnPawn(pawn)) continue;
                        held.RemoveAll(p => ReferenceEquals(p, pawn));
                        count++;
                    }
                    catch (Exception ex) { failed?.Invoke(pawn, ex); }
                }
                held.RemoveAll(p => p == null);
            }
            finally { releasing = false; }
            return count;
        }
    }
}
