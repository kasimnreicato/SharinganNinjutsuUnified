using System.Collections.Generic;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    internal static class WaterFrontGeometry
    {
        internal static IEnumerable<IntVec3> Band(Map map,IntVec3 origin,Vector3 forward,float previous,float current)
        {
            if(map==null||current<previous)yield break;
            float inner=Mathf.Max(0f,previous-.75f),outer=current+.001f;
            int minX=Mathf.Max(0,origin.x-Mathf.CeilToInt(outer)),maxX=Mathf.Min(map.Size.x-1,origin.x+Mathf.CeilToInt(outer));
            int minZ=Mathf.Max(0,origin.z-Mathf.CeilToInt(outer)),maxZ=Mathf.Min(map.Size.z-1,origin.z+Mathf.CeilToInt(outer));
            // Iterate an outer disk minus the inner disk by row, not the full travelled disk.
            for(int z=minZ;z<=maxZ;z++)
            {
                float dz=z-origin.z;float outerSq=outer*outer-dz*dz;if(outerSq<0f)continue;
                int span=Mathf.FloorToInt(Mathf.Sqrt(outerSq));
                int gap=inner*inner>dz*dz?Mathf.CeilToInt(Mathf.Sqrt(inner*inner-dz*dz)):0;
                for(int x=Mathf.Max(minX,origin.x-span);x<=Mathf.Min(maxX,origin.x+span);x++)
                {
                    int dx=x-origin.x;if(gap>0&&Mathf.Abs(dx)<gap){x=origin.x+gap-1;continue;}
                    Vector3 offset=new Vector3(dx,0,dz);float length=offset.magnitude;
                    if(length<inner||length>outer||Vector3.Dot(offset,forward)<length*.7071067f)continue;
                    yield return new IntVec3(x,0,z);
                }
            }
        }
    }
}
