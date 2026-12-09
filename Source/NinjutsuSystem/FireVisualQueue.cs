using System;
using System.Collections.Generic;

namespace NinjutsuSystem
{
    // Visuals only. Keys belong to map cells/layers, never casters or attacks.
    internal sealed class FireVisualQueue<T>
    {
        internal const int Interval = 6;
        private sealed class Entry
        {
            internal int requested, emitted;
            internal bool hasEmission, pending;
            internal float scale;
            internal T sample;
        }
        private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        private readonly List<int> expired = new List<int>();
        internal int Count => entries.Count;

        internal void Request(int key, float scale, T sample, int now)
        {
            if (!(scale > 0f) || float.IsInfinity(scale)) return;
            if (!entries.TryGetValue(key, out Entry entry))
            { entry = new Entry(); entries.Add(key, entry); }
            if (!entry.pending || scale > entry.scale)
            { entry.sample = sample; entry.scale = scale; }
            entry.pending = true;
            entry.requested = now;
        }

        internal void Flush(int now, Action<T> emit)
        {
            expired.Clear();
            foreach (KeyValuePair<int, Entry> pair in entries)
            {
                Entry entry = pair.Value;
                if (now < entry.requested || now - entry.requested > 30)
                { expired.Add(pair.Key); continue; }
                if (!entry.pending) continue;
                if (now - entry.requested > Interval + 2)
                { entry.pending = false; continue; }
                if (entry.hasEmission && now - entry.emitted < Interval) continue;
                emit(entry.sample);
                entry.emitted = now;
                entry.hasEmission = true;
                entry.pending = false;
            }
            foreach (int key in expired) entries.Remove(key);
        }

        internal void Remove(int key) => entries.Remove(key);
        internal void Clear() { entries.Clear(); expired.Clear(); }
    }
}
