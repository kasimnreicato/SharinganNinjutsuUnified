using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Verse;

namespace NinjutsuSystem
{
    public sealed class MapComponent_NinjaPawnTickSchedule : MapComponent
    {
        private const int Interval = 30;
        private readonly List<Pawn>[] buckets = new List<Pawn>[Interval];
        private bool dirty = true;
        private int indexedAt;
        private long validBefore;

        public MapComponent_NinjaPawnTickSchedule(Map map) : base(map) { }

        internal void Invalidate() => dirty = true;

        public IReadOnlyList<Pawn> DueNow()
        {
            int now = Find.TickManager.TicksGame;
            if (dirty || now < indexedAt || now >= validBefore)
                Rebuild(now);
            return buckets[Phase(now)];
        }

        private static int Phase(int value)
        {
            int remainder = value % Interval;
            return remainder < 0 ? remainder + Interval : remainder;
        }

        private void Rebuild(int now)
        {
            int phase = Phase(now);
            for (int i = 0; i < buckets.Length; i++)
            {
                if (buckets[i] == null) buckets[i] = new List<Pawn>();
                else buckets[i].Clear();
            }
            indexedAt = now;
            validBefore = (long)int.MaxValue + 1;
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                int hashTick = pawn.HashOffsetTicks();
                int duePhase = (phase + Interval - Phase(hashTick)) % Interval;
                buckets[duePhase].Add(pawn);
                // The native hash tick uses a signed int. Its modulo phase can
                // change at overflow, so rebuild when the first pawn wraps.
                validBefore = Math.Min(validBefore, (long)now + int.MaxValue - hashTick + 1);
            }
            dirty = false;
        }
    }

    [HarmonyPatch]
    internal static class NinjaPawnTickScheduleRegistration
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(MapPawns), nameof(MapPawns.RegisterPawn));
            yield return AccessTools.Method(typeof(MapPawns), nameof(MapPawns.DeRegisterPawn));
        }

        private static void Postfix(Map ___map)
        {
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjaPawnTickSchedule>(___map))?.Invalidate();
        }
    }
}
