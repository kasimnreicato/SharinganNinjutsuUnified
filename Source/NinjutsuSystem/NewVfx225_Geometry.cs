using System;
using System.Collections.Generic;
using UnityEngine;

namespace NinjutsuSystem.Visuals215
{
    // A cast's lattice is fixed in world space. Only opacity and actual walls
    // change; retain exact per-quad tile bounds instead of deriving them per frame.
    internal sealed class FlowGeometry225
    {
        internal struct Quad
        {
            internal int i,j,k,l,x0,x1,z0,z1;
            internal bool touches;
        }
        readonly IList<Vector3> vertices;
        readonly int width,height;
        readonly List<Quad> quads=new List<Quad>();
        int stride=-1,maskVersion=-1;
        internal FlowGeometry225(IList<Vector3> vertices,int width,int height)
        {this.vertices=vertices;this.width=width;this.height=height;}
        internal List<Quad> Get(int step,int version,Func<int,int,bool> blocked)
        {
            if(stride!=step)
            {
                stride=step;maskVersion=-1;quads.Clear();
                for(int y=0;y<height-1;y+=step)for(int x=0;x<width-1;x+=step)
                {
                    int nx=Math.Min(width-1,x+step),ny=Math.Min(height-1,y+step);
                    var q=new Quad{i=y*width+x,j=y*width+nx,k=ny*width+x,l=ny*width+nx};
                    Vector3 a=vertices[q.i],b=vertices[q.k],c=vertices[q.l],d=vertices[q.j];
                    q.x0=Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(c.x,d.x)));
                    q.x1=Mathf.FloorToInt(Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(c.x,d.x)));
                    q.z0=Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.z,b.z),Mathf.Min(c.z,d.z)));
                    q.z1=Mathf.FloorToInt(Mathf.Max(Mathf.Max(a.z,b.z),Mathf.Max(c.z,d.z)));
                    quads.Add(q);
                }
            }
            if(maskVersion!=version)
            {
                for(int n=0;n<quads.Count;n++)
                {
                    var q=quads[n];q.touches=false;
                    for(int z=q.z0;z<=q.z1&&!q.touches;z++)for(int x=q.x0;x<=q.x1;x++)
                        if(blocked(x,z)){q.touches=true;break;}
                    quads[n]=q;
                }
                maskVersion=version;
            }
            return quads;
        }
    }
}
