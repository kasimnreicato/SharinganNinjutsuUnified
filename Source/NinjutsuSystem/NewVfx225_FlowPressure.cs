#if RIMWORLD_1_7
using System;
using System.Collections.Generic;
using System.Numerics;

namespace NinjutsuSystem.Visuals215
{
    internal sealed class FlowPressure225
    {
        readonly int w,h;readonly int[][] masks;readonly List<int>[] boundary={new List<int>(),new List<int>()};
        internal FlowPressure225(int w,int h){this.w=w;this.h=h;masks=new[]{new int[w*h],new int[w*h]};}
        internal void Topology(bool[] solid,byte[] counts)
        {
            for(int c=0;c<2;c++){Array.Clear(masks[c],0,masks[c].Length);boundary[c].Clear();}
            for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++)
            {
                int i=y*w+x;if(solid[i]||counts[i]==0)continue;int color=1-((x+y)&1);
                if(counts[i]==4)masks[color][i]=-1;else boundary[color].Add(i);
            }
        }
        internal bool Solve(float[] p,float[] div,byte[] counts)
        {
            if(!Vector.IsHardwareAccelerated)return false;
            int size=Vector<float>.Count;var quarter=new Vector<float>(.25f);var relax=new Vector<float>(1.5f);
            for(int sweep=0;sweep<8;sweep++)for(int color=0;color<2;color++)
            {
                var mask=masks[color];
                for(int y=1;y<h-1;y++)
                {
                    int x=1;
                    for(;x+size<=w-1;x+=size)
                    {
                        int i=y*w+x;var old=new Vector<float>(p,i);
                        var rhs=new Vector<float>(div,i)+new Vector<float>(p,i-1)+new Vector<float>(p,i+1)+new Vector<float>(p,i+w)+new Vector<float>(p,i-w);
                        var next=old+(rhs*quarter-old)*relax;
                        Vector.ConditionalSelect(Vector.AsVectorSingle(new Vector<int>(mask,i)),next,old).CopyTo(p,i);
                    }
                    for(;x<w-1;x++){int i=y*w+x;if(mask[i]!=0){float rhs=div[i]+p[i-1]+p[i+1]+p[i+w]+p[i-w];p[i]+=(rhs*.25f-p[i])*1.5f;}}
                }
                // Same-color cells never neighbor one another, so their order
                // is independent. Retain scalar division at actual wall faces.
                foreach(int i in boundary[color])p[i]+=((div[i]+p[i-1]+p[i+1]+p[i+w]+p[i-w])/counts[i]-p[i])*1.5f;
            }
            return true;
        }
    }
}
#endif
