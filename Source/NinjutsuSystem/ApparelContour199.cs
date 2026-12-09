using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Fit independent armless garments. Native body/head meshes,
    // native apparel and hair/addons are never replaced or hidden.
    public static class ApparelContour199
    {
        static readonly Dictionary<string,Mesh> cache=new Dictionary<string,Mesh>();
        public static bool Applies(PawnRenderNode node)
        {
            var ext=node?.apparel?.def.GetModExtension<EverydayGearExtension192>();
            if(string.IsNullOrEmpty(ext?.fitRace))return false;
            return EverydayRules199.BodyClothing(node.apparel.def);
        }
        static float Edge(float[] data,float t,int side)
        {
            float index=Mathf.Clamp01(t)*64;int a=Mathf.Min(63,(int)index);
            return Mathf.Lerp(data[2+a*2+side],data[2+(a+1)*2+side],index-a);
        }
        public static Mesh Fitted(PawnRenderNode node,PawnDrawParms parms,Mesh original)
        {
            if(!Applies(node)||original==null||parms.pawn?.story?.bodyType==null)return original;
            var ext=node.apparel.def.GetModExtension<EverydayGearExtension192>();
            string type=parms.pawn.story.bodyType.defName,rot=parms.facing==Rot4.North?"north":parms.facing==Rot4.South?"south":"east";
            if(!ApparelOutlineData199.Data.TryGetValue(ext.fitRace+"/"+type+"/"+rot,out var body)||
               !ApparelOutlineData199.Data.TryGetValue(ext.baseApparel+"/"+type+"/"+rot,out var cloth))return original;
            string key=ext.fitRace+"/"+ext.baseApparel+"/"+type+"/"+parms.facing.AsInt+"/"+original.GetInstanceID();
            if(cache.TryGetValue(key,out var mesh))return mesh;
            const int rows=64;var vertices=new Vector3[(rows+1)*2];var uv=new Vector2[vertices.Length];var normals=new Vector3[vertices.Length];var triangles=new int[rows*6];
            var bounds=original.bounds;bool mirror=parms.facing==Rot4.West;
            for(int row=0;row<=rows;row++)
            {
                float t=(float)row/rows;
                float bodyT=ext.baseApparel=="NS_TacticalVest"?t*.68f:t;
                float imageY=Mathf.Lerp(cloth[0],cloth[1],t),bodyY=Mathf.Lerp(body[0]-.006f,body[1]+.006f,bodyT);
                for(int side=0;side<2;side++)
                {
                    float x=Edge(body,bodyT,side)+(side==0?-.008f:.008f);
                    float u=Edge(cloth,t,side)+(side==0?-.004f:.004f);
                    int i=row*2+side;
                    vertices[i]=new Vector3(bounds.center.x+(x-.5f)*bounds.size.x*(mirror?-1:1),bounds.center.y,bounds.center.z+(.5f-bodyY)*bounds.size.z);
                    uv[i]=new Vector2(u,1-imageY);normals[i]=Vector3.up;
                }
            }
            for(int row=0;row<rows;row++)
            {
                int i=row*2,k=row*6;
                triangles[k]=i;triangles[k+1]=i+1;triangles[k+2]=i+2;
                triangles[k+3]=i+1;triangles[k+4]=i+3;triangles[k+5]=i+2;
                if(mirror){int a=triangles[k];triangles[k]=triangles[k+1];triangles[k+1]=a;a=triangles[k+3];triangles[k+3]=triangles[k+4];triangles[k+4]=a;}
            }
            mesh=new Mesh{name="Ninja native-body contour 199 "+key,vertices=vertices,uv=uv,normals=normals,triangles=triangles};mesh.RecalculateBounds();cache.Add(key,mesh);return mesh;
        }
    }
    [HarmonyPatch(typeof(PawnRenderNode),nameof(PawnRenderNode.GetMesh))]
    public static class ApparelContourMesh199
    {
        [HarmonyPriority(Priority.Last)]
        static void Postfix(PawnRenderNode __instance,PawnDrawParms parms,ref Mesh __result)
        {__result=ApparelContour199.Fitted(__instance,parms,__result);}
    }
}
