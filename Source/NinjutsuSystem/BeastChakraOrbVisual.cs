using System;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class BeastChakraSphereGeometry
    {
        public const int Segments=48, Rings=12;
        public static Vector3[] Vertices(int frame)
        {
            var points=new Vector3[1+Segments*Rings];
            for(int ring=1;ring<=Rings;ring++)for(int i=0;i<Segments;i++)
            {
                float angle=i*Mathf.PI*2/Segments,r=ring/(float)Rings*.5f;
                float ripple=frame<0?1f:1f+.014f*Mathf.Sin(angle*7+frame*Mathf.PI/4)+.009f*Mathf.Cos(angle*11-frame*Mathf.PI/4);
                points[1+(ring-1)*Segments+i]=new Vector3(Mathf.Sin(angle)*r*ripple,0,Mathf.Cos(angle)*r*ripple);
            }
            return points;
        }
        public static int[] Triangles()
        {
            var triangles=new int[Segments*3+(Rings-1)*Segments*6];int t=0;
            for(int i=0;i<Segments;i++)
            { triangles[t++]=0;triangles[t++]=1+i;triangles[t++]=1+(i+1)%Segments; }
            for(int ring=1;ring<Rings;ring++)for(int i=0;i<Segments;i++)
            {
                int a=1+(ring-1)*Segments+i,b=1+(ring-1)*Segments+(i+1)%Segments,c=a+Segments,d=b+Segments;
                triangles[t++]=a;triangles[t++]=c;triangles[t++]=d;
                triangles[t++]=a;triangles[t++]=d;triangles[t++]=b;
            }
            return triangles;
        }
        public static Color[] Colors(int kind,int frame)
        {
            Vector3[] points=Vertices(frame);var colors=new Color[points.Length];
            for(int i=0;i<colors.Length;i++)
            {
                float x=points[i].x*2,z=points[i].z*2,r=Mathf.Sqrt(x*x+z*z);
                float depth=Mathf.Sqrt(Mathf.Max(0,1-r*r));
                float light=Mathf.Clamp01(-x*.48f+z*.48f+depth*.4f);
                float shine=Mathf.Pow(Mathf.Clamp01(1f-((x+.34f)*(x+.34f)+(z-.38f)*(z-.38f))*6f),5);
                Color color;
                if(kind==0)
                {
                    float cloud=.5f+.5f*Mathf.Sin(x*17+frame*.8f)*Mathf.Sin(z*14-frame*.7f);
                    color=Color.Lerp(new Color(.015f,.012f,.03f,1),new Color(.2f,.18f,.28f,1),light*.62f+cloud*.19f);
                    color=Color.Lerp(color,new Color(.32f,.29f,.43f,1),shine*.7f);
                }
                else if(kind==1)
                {
                    float rim=Mathf.Pow(Mathf.Clamp01(r),5);
                    color=Color.Lerp(new Color(.035f,.26f,.69f,.45f),new Color(.16f,.74f,1,.94f),rim);
                    color=Color.Lerp(color,new Color(.68f,.96f,1,1),shine*.9f);
                }
                else
                {
                    color=Color.Lerp(new Color(.09f,.002f,.009f,.9f),new Color(.63f,.035f,.055f,1),light);
                    color=Color.Lerp(color,new Color(.98f,.28f,.21f,1),shine*.8f);
                }
                float edgeRadius=i==0?0:((i-1)/Segments+1)/(float)Rings;
                color.a*=Mathf.Clamp01((1f-edgeRadius)/.09f);colors[i]=color;
            }
            return colors;
        }
    }
    [StaticConstructorOnStartup]
    public static class BeastChakraOrbVisual
    {
        private static readonly Mesh[] balls=new Mesh[8];
        private static readonly Mesh blue,red;
        private static readonly Material material;
        static BeastChakraOrbVisual()
        {
            for(int i=0;i<balls.Length;i++)balls[i]=Sphere(0,i);
            blue=Sphere(1,-1);red=Sphere(2,-1);
            material=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
        }
        private static Mesh Sphere(int kind,int frame)
        {
            var vertices=BeastChakraSphereGeometry.Vertices(frame);var uv=new Vector2[vertices.Length];
            for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(.5f,.5f);
            var mesh=new Mesh { vertices=vertices,triangles=BeastChakraSphereGeometry.Triangles(),
                colors=BeastChakraSphereGeometry.Colors(kind,frame),uv=uv };
            mesh.RecalculateBounds();return mesh;
        }
        private static void Draw(Mesh mesh,Vector3 center,float size,float layer)
        {
            center.y=AltitudeLayer.MoteOverhead.AltitudeFor()+layer;
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(center,Quaternion.identity,new Vector3(size,1,size)),material,0);
        }
        public static void DrawBall(Vector3 center,float diameter,int tick)=>
            Draw(balls[(tick/5)%balls.Length],center,diameter*(1f+.012f*Mathf.Sin(tick*.18f)),.02f);
        public static void DrawCharge(Vector3 center,float diameter,float maximum,int tick)
        {
            for(int pass=0;pass<2;pass++)
            {
                for(int i=0;i<BeastBombTuning.Bubbles;i++)
                {
                    if(i%2!=pass)continue;
                    float progress=BeastBombTuning.BubbleProgress(i,tick);
                    Vector3 at=center+BeastBombTuning.BubbleOffset(i,progress,maximum);
                    float size=BeastBombTuning.BubbleSize(i,progress,maximum);
                    if(size>.015f)Draw(BeastBombTuning.RedBubble(i)?red:blue,at,size,pass==0?.01f:.03f);
                }
                if(pass==0)DrawBall(center,diameter,tick);
            }
        }
    }
}
