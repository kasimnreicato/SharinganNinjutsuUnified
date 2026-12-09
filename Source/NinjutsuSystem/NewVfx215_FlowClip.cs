using System;

namespace NinjutsuSystem.Visuals215
{
    // Homogeneous colour coordinates: a wall vertex has zero support, not
    // zero-opacity air. Reconstruct AFTER clipping to the actual wall face.
    public struct FlowSurfaceVertex
    {
        public float x,z,r,g,b,a,support;
        public static FlowSurfaceVertex Lerp(FlowSurfaceVertex p,FlowSurfaceVertex q,float t)=>new FlowSurfaceVertex{
            x=p.x+(q.x-p.x)*t,z=p.z+(q.z-p.z)*t,
            r=p.r+(q.r-p.r)*t,g=p.g+(q.g-p.g)*t,b=p.b+(q.b-p.b)*t,a=p.a+(q.a-p.a)*t,
            support=p.support+(q.support-p.support)*t};
    }
    public static class FlowSurfaceClip
    {
        // Buffers require 12 entries. Returned vertices are in first after four
        // planes; there are no allocations, wall expansion or opacity blur.
        public static int Tile(FlowSurfaceVertex[] first,FlowSurfaceVertex[] second,int x,int z)
        {
            FlowSurfaceVertex fallback=new FlowSurfaceVertex();float total=0;
            for(int k=0;k<4;k++){fallback.r+=first[k].r;fallback.g+=first[k].g;fallback.b+=first[k].b;fallback.a+=first[k].a;total+=first[k].support;}
            if(total<=.00001f)return 0;fallback.r/=total;fallback.g/=total;fallback.b/=total;fallback.a/=total;
            int count=4;var input=first;var output=second;
            for(int plane=0;plane<4;plane++)
            {
                if(count<3)return 0;int used=0;float edge=plane==0?x:plane==1?x+1:plane==2?z:z+1;
                var previous=input[count-1];float pa=plane<2?previous.x:previous.z;bool pin=plane%2==0?pa>=edge:pa<=edge;
                for(int k=0;k<count;k++)
                {
                    var current=input[k];float ca=plane<2?current.x:current.z;bool cin=plane%2==0?ca>=edge:ca<=edge;
                    if(cin!=pin)output[used++]=FlowSurfaceVertex.Lerp(previous,current,(edge-pa)/(ca-pa));
                    if(cin)output[used++]=current;previous=current;pa=ca;pin=cin;
                }
                count=used;var swap=input;input=output;output=swap;
            }
            for(int k=0;k<count;k++)
            {
                var p=first[k];float weight=p.support;
                if(weight>.00001f){p.r/=weight;p.g/=weight;p.b/=weight;p.a/=weight;}
                else{p.r=fallback.r;p.g=fallback.g;p.b=fallback.b;p.a=fallback.a;}
                p.support=1;first[k]=p;
            }
            return count;
        }
    }
}
