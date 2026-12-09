using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    internal static class RasenganImpactFeedback
    {
        internal static void Show(Vector3 center,Map map)
        {
            if(map==null)return;
            FleckDef ring=DefDatabase<FleckDef>.GetNamedSilentFail("PsycastAreaEffect");
            if(ring!=null)FleckMaker.Static(center,map,ring,.75f);
            FleckDef air=DefDatabase<FleckDef>.GetNamedSilentFail("NS_RasenganImpactAir");
            if(air==null)return;
            for(int i=0;i<16;i++)
            {
                float angle=i*22.5f;
                Vector3 pos=center+Vector3Utility.HorizontalVectorFromAngle(angle)*.3f;
                if(!pos.ToIntVec3().InBounds(map))continue;
                var data=FleckMaker.GetDataStatic(pos,map,air,.5f);
                data.instanceColor=new Color(1f,1f,1f,.45f);
                data.velocityAngle=angle;data.velocitySpeed=5f;
                map.flecks.CreateFleck(data);
            }
        }
    }
}
