using System.Collections.Generic;
using UnityEngine;
using Verse;
namespace SharinganCybernetics
{
    // Dedicated ground seal: no rectangular sprite, weapon image or ability-icon quad.
    internal static class KamuiArrivalSigilVisual
    {
        private static Mesh mesh;
        private static Material shadow, friendlyInk, targetInk;
        private static readonly List<Vector3> vertices = new List<Vector3>();
        private static readonly List<int> triangles = new List<int>();
        private static Vector3 P(float r,float a) => new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
        private static void Line(Vector3 a,Vector3 b,float width)
        {
            Vector3 side = Vector3.Cross(Vector3.up,b-a).normalized*width*.5f;
            int n=vertices.Count;
            vertices.Add(a-side);vertices.Add(a+side);vertices.Add(b+side);vertices.Add(b-side);
            if(Vector3.Cross(vertices[n+1]-vertices[n],vertices[n+2]-vertices[n]).y<0)
            {triangles.Add(n);triangles.Add(n+2);triangles.Add(n+1);triangles.Add(n);triangles.Add(n+3);triangles.Add(n+2);}
            else {triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);}
        }
        internal static Mesh Build()
        {
            if(mesh!=null)return mesh;
            vertices.Clear();triangles.Clear();
            // Two broken, fine ink rings form the seal perimeter.
            for(int ring=0;ring<2;ring++)for(int i=0;i<144;i++)
            {
                if(i%24==0)continue;
                float r=ring==0?.315f:.415f;
                Line(P(r,i*Mathf.PI/72f),P(r,(i+1)*Mathf.PI/72f),ring==0?.009f:.012f);
            }
            // Three inward hooks identify the spatial vortex.
            for(int arm=0;arm<3;arm++)for(int i=0;i<60;i++)
            {
                float t=i/60f,u=(i+1)/60f;
                Line(P(.025f+.25f*t,arm*Mathf.PI*2f/3f+(1f-t)*5.7f),
                     P(.025f+.25f*u,arm*Mathf.PI*2f/3f+(1f-u)*5.7f),.012f+.008f*t);
            }
            // Distinct angular seal glyphs in the annulus, not borrowed text or art.
            for(int i=0;i<12;i++)
            {
                float a=i*Mathf.PI/6f;
                Vector3 radial=P(1,a),tangent=P(1,a+Mathf.PI*.5f),c=radial*.362f;
                Line(c-radial*.028f,c+radial*.028f,.009f);
                Line(c+radial*.018f-tangent*.016f,c+radial*.018f+tangent*.016f,.008f);
                Line(c-radial*.014f,c-radial*.014f+tangent*.019f,.008f);
                if(i%2==0)Line(c+tangent*.019f-radial*.014f,c+tangent*.019f+radial*.005f,.008f);
            }
            mesh=new Mesh();mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
            return mesh;
        }
        internal static Color Ink(bool friendly) => friendly ? new Color(.08f,.48f,.36f,.94f) : new Color(.64f,.12f,.10f,.94f);
        internal static void Draw(Vector3 position,bool friendly)
        {
            Build();
            if(shadow==null)shadow=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,new Color(.008f,.006f,.014f,.85f));
            if(friendlyInk==null)friendlyInk=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Ink(true));
            if(targetInk==null)targetInk=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Ink(false));
            position.y=AltitudeLayer.FloorEmplacement.AltitudeFor();
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(position,Quaternion.identity,new Vector3(1.025f,1,1.025f)),shadow,0);
            position.y+=.002f;
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(position,Quaternion.identity,Vector3.one),friendly?friendlyInk:targetInk,0);
        }
    }
}
