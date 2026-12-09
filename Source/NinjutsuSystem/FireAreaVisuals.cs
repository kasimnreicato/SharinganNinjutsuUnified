using System;
using System.Collections.Generic;

namespace NinjutsuSystem
{
    internal static class FirePresentationRules
    {
        internal const int RefreshTicks = 6, FadeTicks = 18;
        internal static float GlowSize(float size) => size * 3.5f;
        internal static float FlameSize(float size) => Math.Max(1.65f, size * 1.5f);
        internal static int StreamEnd(int now, float length, float tail, float speed) =>
            now + (int)Math.Ceiling((Math.Max(0f, length) + Math.Max(0f, tail)) / Math.Max(.01f, speed));
        internal static int Key(int cell, int layer) => cell * 6 + layer;
    }

    // Holds the union of accepted flame cells. Adding more casters never adds
    // another copy of a cell. This ledger has no damage or ignition callbacks.
    internal sealed class FireAreaVisuals<T>
    {
        private sealed class Entry
        {
            internal int until;
            internal float size;
            internal T sample;
        }
        private readonly Dictionary<int, Entry> cells = new Dictionary<int, Entry>();
        private readonly List<int> expired = new List<int>();
        internal int Count => cells.Count;
        internal void Hold(int key, float size, T sample, int now, int until)
        {
            if (!(size > 0f) || float.IsInfinity(size) || until <= now) return;
            if (!cells.TryGetValue(key, out Entry entry))
            { entry = new Entry(); cells.Add(key, entry); }
            if (entry.until <= now || size >= entry.size)
            { entry.size = size; entry.sample = sample; }
            entry.until = Math.Max(entry.until, until);
        }
        internal void Refresh(int now, Action<T, float> emit)
        {
            expired.Clear();
            foreach (var pair in cells)
            {
                Entry entry = pair.Value;
                if (entry.until <= now) { expired.Add(pair.Key); continue; }
                emit(entry.sample, Math.Min(1f, (entry.until - now) / (float)FirePresentationRules.FadeTicks));
            }
            foreach (int key in expired) cells.Remove(key);
        }
        internal void Remove(int key) => cells.Remove(key);
        internal void Clear() { cells.Clear(); expired.Clear(); }
    }
}
