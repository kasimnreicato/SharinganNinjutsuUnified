using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [StaticConstructorOnStartup]
    internal static class WaterWallVisual
    {
        private static readonly Material[,] Mats=new Material[16,2];
        static WaterWallVisual()
        {
            for(int fade=0;fade<16;fade++)
            {
                float opacity=(fade+1f)/16f;
                // Same native textures and tint as the water surge / waterfall.
                Mats[fade,0]=MaterialPool.MatFrom("Things/Mote/GroundSplash/GroundSplashA",ShaderDatabase.Transparent,Visuals215.PreviewLook.Water(new Color(.11f,.54f,.82f,.72f*opacity)));
                Mats[fade,1]=MaterialPool.MatFrom("Things/Mote/WaterRipple",ShaderDatabase.Transparent,Visuals215.PreviewLook.Water(new Color(.52f,.88f,.98f,.86f*opacity)));
            }
        }
        internal static void Draw(WaterMeshBatch batch,Map map,Vector3 origin,float envelope,float phase,float yaw=0f,float width=1f)
        {
            int fade=Mathf.Clamp(Mathf.CeilToInt(envelope*16)-1,0,15);
            Quaternion direction=Quaternion.Euler(0f,yaw,0f);
            // Soft overlapping native spray forms a deep bank of water, readable
            // from the game's overhead camera at every casting angle.
            for(int layer=0;layer<3;layer++)
            {
                Vector3 p=origin+direction*new Vector3(.12f*Mathf.Sin(phase+layer),0f,(layer-1)*.65f+.12f*Mathf.Sin(phase*.7f));
                p.y=AltitudeLayer.MoteLow.AltitudeFor()+layer*.004f;
                Quaternion turn=Quaternion.Euler(0f,yaw+phase*18f+layer*53f,0f);
                batch.Add(map,layer*2,new Vector2(2.4f*envelope,2.6f*envelope),p,turn,Mats[fade,0]);
            }
            Vector3 crest=origin+direction*new Vector3(0f,0f,.95f+.12f*Mathf.Sin(phase));
            crest.y=AltitudeLayer.MoteLow.AltitudeFor()+.016f;
            batch.Add(map,1,new Vector2(1.8f*envelope,1.5f*envelope),crest,direction,Mats[fade,1]);
        }
    }
}
