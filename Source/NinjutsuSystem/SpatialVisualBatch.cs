using System;
using System.Collections.Generic;

namespace NinjutsuSystem
{
    internal sealed class SpatialVisualBatch<T>
    {
        private readonly Dictionary<int, int> slots = new Dictionary<int, int>();
        private readonly List<T> samples = new List<T>();
        private readonly List<float> strengths = new List<float>();
        internal int Count => samples.Count;
        internal void Add(int key, float strength, T sample)
        {
            if (!(strength > 0f) || float.IsInfinity(strength)) return;
            if (slots.TryGetValue(key, out int index))
            {
                if (strength > strengths[index]) { strengths[index] = strength; samples[index] = sample; }
                return;
            }
            slots[key] = samples.Count; samples.Add(sample); strengths.Add(strength);
        }
        internal void Draw(Action<T> draw) { foreach (T sample in samples) draw(sample); }
        internal void Clear() { slots.Clear(); samples.Clear(); strengths.Clear(); }
    }
}
