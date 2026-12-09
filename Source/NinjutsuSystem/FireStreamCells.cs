using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class FireStreamCells
    {
        internal static float HalfWidth(float forward,float length,float width)
        {
            return .28f+width*(forward/Mathf.Max(1f,length));
        }
        // A clipped bounding rectangle for the moving strip. The caller keeps
        // its exact cone and line-of-sight tests, so this does not widen damage.
        internal static IEnumerable<IntVec3> Band(Map map, IntVec3 origin, Vector3 direction,
            float start, float end, float halfWidth)
        {
            if (map == null || end < start || halfWidth < 0f) yield break;
            Vector3 normal = new Vector3(-direction.z, 0f, direction.x);
            Vector3 first = origin.ToVector3() + direction * start;
            Vector3 last = origin.ToVector3() + direction * end;
            Vector3 side = normal * halfWidth;
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(first.x, last.x) - Mathf.Abs(side.x)));
            int maxX = Mathf.Min(map.Size.x - 1, Mathf.CeilToInt(Mathf.Max(first.x, last.x) + Mathf.Abs(side.x)));
            int minZ = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(first.z, last.z) - Mathf.Abs(side.z)));
            int maxZ = Mathf.Min(map.Size.z - 1, Mathf.CeilToInt(Mathf.Max(first.z, last.z) + Mathf.Abs(side.z)));
            for (int z = minZ; z <= maxZ; z++)
                for (int x = minX; x <= maxX; x++)
                    yield return new IntVec3(x, 0, z);
        }
    }
}
