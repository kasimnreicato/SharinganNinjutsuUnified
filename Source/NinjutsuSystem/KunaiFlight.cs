using UnityEngine;
using Verse;
using RimWorld;
namespace NinjutsuSystem
{
    public sealed class Projectile_Kunai : Bullet
    {
        // The item texture points diagonally. Correct its drawing angle only;
        // keep the native projectile trajectory and impact direction unchanged.
        public static Quaternion VisualRotation(Quaternion trajectory) =>
            trajectory * Quaternion.AngleAxis(-45f,Vector3.up);
        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
        {
            Graphics.DrawMesh(MeshPool.GridPlane(def.graphicData.drawSize),drawLoc,
                VisualRotation(ExactRotation),DrawMat,0);
            Comps_PostDraw();
        }
    }
}
