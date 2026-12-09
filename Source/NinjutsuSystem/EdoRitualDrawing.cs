using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal sealed class EdoChannelVisual
    {
        internal Vector3 source,target;
        internal float progress;
        internal int updated,meshFrame=-1;
        internal Mesh papers;
        internal void Clear(){if(papers!=null)Object.Destroy(papers);papers=null;}
    }

    public sealed class EdoMeshData
    {
        public readonly List<Vector3> vertices=new List<Vector3>();
        public readonly List<int> triangles=new List<int>();
        public readonly List<Color> colors=new List<Color>();
        public void Polygon(Vector3[] points,Color color)
        {
            int start=vertices.Count;
            foreach(Vector3 point in points){vertices.Add(point);colors.Add(color);}
            for(int i=1;i<points.Length-1;i++){triangles.Add(start);triangles.Add(start+i);triangles.Add(start+i+1);}
        }
        public void Quad(float x,float z,float width,float height,float angle,Color color,float layer=0)
        {
            float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
            var p=new Vector3[4];int i=0;
            foreach(Vector2 q in new[]{new Vector2(-width,-height),new Vector2(-width,height),new Vector2(width,height),new Vector2(width,-height)})
                p[i++]=new Vector3(x+q.x*c-q.y*s,layer,z+q.x*s+q.y*c);
            Polygon(p,color);
        }
    }

    public static class EdoRitualGeometry
    {
        public static Vector3 SoulPosition(Vector3 source,Vector3 target,float progress)
        {
            float t=Mathf.Clamp01((progress-.12f)/.5f);
            return Vector3.Lerp(source,target,t)+new Vector3(Mathf.Sin(t*Mathf.PI*2)*.18f,0,Mathf.Sin(t*Mathf.PI)*.85f);
        }
        public static EdoMeshData Coffin()
        {
            var d=new EdoMeshData();
            Vector3[] outline={new Vector3(-.25f,0,-.54f),new Vector3(-.38f,0,.26f),new Vector3(-.28f,0,.55f),new Vector3(.28f,0,.55f),new Vector3(.38f,0,.26f),new Vector3(.25f,0,-.54f)};
            d.Polygon(outline,new Color(.055f,.035f,.025f));
            var inner=new Vector3[6];for(int i=0;i<6;i++)inner[i]=outline[i]*.9f+new Vector3(0,.001f,0);
            d.Polygon(inner,new Color(.48f,.29f,.13f));
            for(int i=-2;i<=2;i++)d.Quad(i*.1f,0,.044f,Mathf.Abs(i)==2?.36f:.44f,0,new Color(.28f+(i+2)*.023f,.16f+(i+2)*.012f,.075f),.002f);
            for(int i=-1;i<=1;i++)d.Quad(i*.105f+.052f,0,.007f,.46f,0,new Color(.12f,.075f,.035f),.003f);
            for(int i=0;i<18;i++)d.Quad(-.22f+(i%5)*.105f,-.38f+(i/5)*.2f,.0025f,.07f+(i%3)*.018f,.035f,new Color(.19f,.105f,.045f),.003f);
            foreach(float z in new[]{-.33f,.34f})
            {
                d.Quad(0,z,.29f,.022f,0,new Color(.13f,.12f,.105f),.004f);
                d.Quad(-.23f,z,.012f,.012f,0,new Color(.62f,.58f,.45f),.005f);
                d.Quad(.23f,z,.012f,.012f,0,new Color(.62f,.58f,.45f),.005f);
            }
            return d;
        }
        public static EdoMeshData Papers(float progress,int tick)
        {
            var d=new EdoMeshData();float cover=Mathf.Clamp01((progress-.35f)/.65f);
            if(cover<=0)return d;
            for(int row=0;row<9;row++)
            {
                float z=-.55f+row*.145f,width=row<2?.23f:row<6?.46f:.27f;
                for(int col=-3;col<=3;col++)
                {
                    float x=col*.13f+(row%2)*.045f;
                    if(Mathf.Abs(x)>width)continue;
                    int index=row*7+col+3;
                    float t=Mathf.Clamp01((cover-index*.003f)/.8f);
                    float angle=index*2.39996f+(tick*.025f)*(1f-t);
                    float px=Mathf.Lerp(Mathf.Cos(angle)*1.35f,x+Mathf.Sin(index*4.7f)*.024f,t),pz=Mathf.Lerp(-.65f+Mathf.Sin(angle)*.8f,z+Mathf.Sin(index*2.3f)*.026f,t);
                    float rot=(1f-t)*(angle*.4f)+Mathf.Sin(index*3.7f)*.15f*t;
                    float alpha=Mathf.Clamp01(t*4f);
                    float paperWidth=.07f+Mathf.Sin(index*1.9f)*.012f,height=.11f+Mathf.Sin(index*3.1f)*.02f;
                    d.Quad(px,pz,paperWidth,height,rot,new Color(.4f,.39f,.36f,alpha));
                    float shade=.76f+(index%4)*.035f;
                    d.Quad(px,pz,paperWidth-.006f,height-.007f,rot,new Color(shade,shade*.98f,shade*.93f,alpha),.001f);
                }
            }
            return d;
        }
        public static EdoMeshData Flame(int frame)
        {
            var d=new EdoMeshData();const int n=28;
            d.vertices.Add(new Vector3(0,0,-.08f));d.colors.Add(new Color(.72f,.98f,1,.98f));
            for(int ring=0;ring<2;ring++)for(int i=0;i<n;i++)
            {
                float a=-i*Mathf.PI*2/n,x=Mathf.Cos(a)*.27f,z=Mathf.Sin(a)*.48f;
                if(z>0){z*=1.75f;x+=Mathf.Sin(frame*.6f+z*5f)*z*.25f;}
                float wave=1f+.07f*Mathf.Sin(i*.7f+frame*.7f),scale=ring==0?.65f:1f;
                d.vertices.Add(new Vector3(x*wave*scale,0,z*wave*scale));
                d.colors.Add(ring==0?new Color(.07f,.65f,1f,.9f):new Color(.03f,.5f,1,0));
            }
            for(int i=0;i<n;i++)
            {
                int a=1+i,b=1+(i+1)%n,c=a+n,e=b+n;
                d.triangles.AddRange(new[]{0,a,b,a,c,e,a,e,b});
            }
            return d;
        }
    }

    [StaticConstructorOnStartup]
    internal static class EdoRitualDrawing
    {
        private static readonly Material material=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
        private static readonly Mesh coffin=Make(EdoRitualGeometry.Coffin());
        private static readonly Mesh[] flames=CreateFlames();
        private static Mesh[] CreateFlames(){var a=new Mesh[12];for(int i=0;i<a.Length;i++)a[i]=Make(EdoRitualGeometry.Flame(i));return a;}
        private static Mesh Make(EdoMeshData data)
        {
            var mesh=new Mesh();Set(mesh,data);return mesh;
        }
        private static void Set(Mesh mesh,EdoMeshData data)
        {
            mesh.Clear();mesh.vertices=data.vertices.ToArray();mesh.triangles=data.triangles.ToArray();mesh.colors=data.colors.ToArray();
            var uv=new Vector2[data.vertices.Count];for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(.5f,.5f);mesh.uv=uv;mesh.RecalculateBounds();
        }
        private static void Draw(Mesh mesh,Vector3 point,Vector3 size)
        {Graphics.DrawMesh(mesh,Matrix4x4.TRS(point,Quaternion.identity,size),material,0);}
        internal static void Coffin(Vector3 point,Vector3 size)=>Draw(coffin,point,size);
        internal static void Channel(EdoChannelVisual visual,int tick)
        {
            float p=visual.progress;Vector3 at=EdoRitualGeometry.SoulPosition(visual.source,visual.target,p);at.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            if(p<.72f)
            {
                Draw(flames[(tick/4)%12],at,new Vector3(.95f,1,1.15f));
                for(int i=1;i<=6;i++)
                {
                    Vector3 trail=EdoRitualGeometry.SoulPosition(visual.source,visual.target,Mathf.Max(0,p-i*.018f));trail.y=at.y-.001f;
                    Draw(flames[(tick/4+i)%12],trail,new Vector3(.3f,1,.4f)*(1f-i*.08f));
                }
            }
            if(p>.35f)
            {
                if(visual.papers==null)visual.papers=new Mesh();
                if(visual.meshFrame!=tick/4){Set(visual.papers,EdoRitualGeometry.Papers(p,tick));visual.meshFrame=tick/4;}
                Vector3 point=visual.target;point.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.01f;
                Draw(visual.papers,point,Vector3.one);
            }
        }
    }
}
