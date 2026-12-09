using UnityEngine;
using Verse;
namespace SharinganCybernetics
{
    // Raw PNG layout. Preserve aspect without resampling the generated artwork.
    internal static class SusanooArtLayout
    {
        private static readonly float[,] ratios={
            {1.000000000f,1.000000000f,1.000000000f,1.000000000f},
            {1.000000000f,1.000000000f,1.000000000f,1.000000000f},
            {1.000000000f,1.000000000f,1.000000000f,1.000000000f},
            {1.000000000f,1.000000000f,1.000000000f,1.000000000f},
            {0.913871951f,0.913871951f,0.913871951f,0.913871951f},
            {1.000000000f,1.000000000f,1.000000000f,1.000000000f}
        };
        internal static float Aspect(int stage,Rot4 facing)=>ratios[stage,facing.AsInt];
        private static readonly float[] down={-.75f,-.85f,-.75f,-.70f,0,0};
        internal static float Down(int stage)=>down[stage];
        private static readonly float[] handX={.78f,.80f,.81f,.83f,.75f,.70f};
        private static readonly float[] handY={.84f,.88f,.88f,.88f,.60f,.60f};
        internal static Vector3 Hand(int stage,Rot4 facing)
        {
            float u=handX[stage],v=handY[stage];
            if(facing==Rot4.North)u=1-u;
            if(facing==Rot4.East)u=stage>=4?.46f:.47f;
            if(facing==Rot4.West)u=stage>=4?.56f:.55f;
            float size=SusanooForms.Sizes[stage];
            return new Vector3((u-.5f)*size*Aspect(stage,facing),0,(1-v-.13f)*size+Down(stage));
        }
        internal static Vector2 Pilot(int stage,Rot4 facing)
        {
            if(stage==4)return facing==Rot4.East?new Vector2(.610f,.185f):
                facing==Rot4.West?new Vector2(.400f,.185f):
                facing==Rot4.South?new Vector2(.500f,.185f):new Vector2(.500f,.170f);
            return facing==Rot4.East?new Vector2(.696f,.225f):
                facing==Rot4.West?new Vector2(.331f,.222f):
                facing==Rot4.South?new Vector2(.500f,.275f):new Vector2(.500f,.235f);
        }
    }
}
