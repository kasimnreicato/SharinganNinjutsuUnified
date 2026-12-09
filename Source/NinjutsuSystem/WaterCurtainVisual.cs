using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    // Filled accepted water cells, batched into meshes; never a sparse ring of ripples.
    internal sealed class WaterCurtainVisual
    {
        private sealed class Chunk
        {
            internal Mesh mesh;
            internal readonly List<Vector3> vertices=new List<Vector3>();
            internal readonly List<Color> colors=new List<Color>();
            internal readonly List<int> triangles=new List<int>();
            internal void Reset(){vertices.Clear();colors.Clear();triangles.Clear();}
            internal void Upload(){if(mesh==null)mesh=new Mesh();mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();}
        }
        private readonly List<Chunk> chunks=new List<Chunk>();
        private Material material;
        private MaterialPropertyBlock tint;
        private int builtAt=int.MinValue,active;
        private CellRect lastView;
        private bool hasView;
        internal void Draw(List<IntVec3> cells,Map map,Vector3 direction,float opacity,int now,Func<Vector3,bool> allowed)
        {
            CellRect view=Find.CameraDriver.CurrentViewRect.ExpandedBy(3);
            if(builtAt==int.MinValue||now<builtAt||now-builtAt>=6||!hasView||!lastView.Equals(view))
            {
                builtAt=now;lastView=view;hasView=true;active=0;foreach(Chunk chunk in chunks)chunk.Reset();
                int count=0;
                foreach(IntVec3 cell in cells)
                {
                    if(!view.Contains(cell)||!allowed(cell.ToVector3Shifted()))continue;
                    int index=count++/4096;if(index>=chunks.Count)chunks.Add(new Chunk());active=index+1;
                    Chunk chunk=chunks[index];Vector3 center=cell.ToVector3Shifted();center.y=AltitudeLayer.MoteLow.AltitudeFor();
                    float flow=Vector3.Dot(center,direction),wave=.5f+.5f*Mathf.Sin(flow*2.4f-now*.22f);
                    float crest=wave*wave*wave;
                    Color baseCol=Color.Lerp(new Color(.055f,.31f,.58f,.54f),new Color(.24f,.72f,.92f,.68f),wave);
                    Color color=Color.Lerp(baseCol,new Color(.90f,.98f,1.0f,.78f),crest*.42f);
                    int start=chunk.vertices.Count;
                    chunk.vertices.Add(center+new Vector3(-.55f,0,-.55f));chunk.vertices.Add(center+new Vector3(-.55f,0,.55f));
                    chunk.vertices.Add(center+new Vector3(.55f,0,.55f));chunk.vertices.Add(center+new Vector3(.55f,0,-.55f));
                    for(int i=0;i<4;i++)chunk.colors.Add(color);
                    chunk.triangles.Add(start);chunk.triangles.Add(start+1);chunk.triangles.Add(start+2);
                    chunk.triangles.Add(start);chunk.triangles.Add(start+2);chunk.triangles.Add(start+3);
                }
                for(int i=0;i<active;i++)chunks[i].Upload();
            }
            if(active==0)return;
            if(material==null)material=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
            if(tint==null)tint=new MaterialPropertyBlock();tint.SetColor("_Color",new Color(1,1,1,Mathf.Clamp01(opacity)));
            for(int i=0;i<active;i++)Graphics.DrawMesh(chunks[i].mesh,Matrix4x4.identity,material,0,null,0,tint);
        }
        internal void Clear(){foreach(Chunk chunk in chunks)if(chunk.mesh!=null)UnityEngine.Object.Destroy(chunk.mesh);chunks.Clear();active=0;builtAt=int.MinValue;}
    }
}
