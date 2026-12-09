using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Each blocked angular lane remains blocked for this wave, including its
    // trailing particles. It cannot reappear on the far side of the collision.
    public sealed class ElementalWaveClip : IExposable
    {
        private Dictionary<int, float> stops = new Dictionary<int, float>();
        private static float Angle(Vector3 offset, Vector3 direction) => Mathf.Atan2(
            Vector3.Dot(offset, new Vector3(-direction.z, 0f, direction.x)),
            Vector3.Dot(offset, direction)) * Mathf.Rad2Deg;
        public bool Allows(Vector3 offset, Vector3 direction)
        {
            offset.y = 0f;
            return !stops.TryGetValue(Mathf.RoundToInt(Angle(offset, direction)), out float stop) || offset.magnitude < stop;
        }
        public void Block(Vector3 offset, Vector3 direction)
        {
            offset.y = 0f;
            float distance = offset.magnitude;
            float angle = Angle(offset, direction);
            float half = Mathf.Asin(Mathf.Min(1f, .85f / Mathf.Max(.85f, distance))) * Mathf.Rad2Deg;
            float stop = Mathf.Max(0f, distance - .45f);
            for (int lane = Mathf.FloorToInt(angle - half); lane <= Mathf.CeilToInt(angle + half); lane++)
                if (!stops.TryGetValue(lane, out float prior) || stop < prior) stops[lane] = stop;
        }
        public void ExposeData()
        {
            Scribe_Collections.Look(ref stops, "elementalWaveStops", LookMode.Value, LookMode.Value);
            if (stops == null) stops = new Dictionary<int, float>();
        }
        public void Release(Vector3 offset,Vector3 direction)
        {
            offset.y=0f;float distance=offset.magnitude;
            float angle=Angle(offset,direction);
            float half=Mathf.Asin(Mathf.Min(1f,.85f/Mathf.Max(.85f,distance)))*Mathf.Rad2Deg;
            float stop=Mathf.Max(0f,distance-.45f);
            for(int lane=Mathf.FloorToInt(angle-half);lane<=Mathf.CeilToInt(angle+half);lane++)
                if(stops.TryGetValue(lane,out float prior)&&Mathf.Abs(prior-stop)<.01f)stops.Remove(lane);
        }
    }
}
