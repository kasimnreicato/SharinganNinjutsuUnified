using System;
using System.Collections.Generic;

namespace NinjutsuSystem.Visuals215
{
    public enum JutsuKind { Rasengan, MajesticFlame, Raikiri }
    public enum VfxPhase { Charge, Release, Travel, Impact, Fade, Finished }
    public enum VfxQuality { Low, Medium, High }
    public struct P2
    {
        public float x,y; public P2(float x,float y){this.x=x;this.y=y;}
        public static P2 operator+(P2 a,P2 b)=>new P2(a.x+b.x,a.y+b.y);
        public static P2 operator-(P2 a,P2 b)=>new P2(a.x-b.x,a.y-b.y);
        public static P2 operator*(P2 a,float b)=>new P2(a.x*b,a.y*b);
        public float Length=>(float)Math.Sqrt(x*x+y*y);
        public P2 Unit=>Length>.001f?this*(1/Length):new P2(1,0);
    }
    public struct Tint
    {
        public float r,g,b,a;public Tint(float r,float g,float b,float a=1){this.r=r;this.g=g;this.b=b;this.a=M.Clamp(a);}
        public Tint Alpha(float f)=>new Tint(r,g,b,a*f);
        public static Tint Lerp(Tint a,Tint b,float t)=>new Tint(M.Lerp(a.r,b.r,t),M.Lerp(a.g,b.g,t),M.Lerp(a.b,b.b,t),M.Lerp(a.a,b.a,t));
    }
    public struct Point { public P2 p; public Tint c; public Point(P2 p,Tint c){this.p=p;this.c=c;} }
    public static class M
    {
        public const float PI=(float)Math.PI,TAU=PI*2;
        public static float Sin(float f)=>(float)Math.Sin(f);public static float Cos(float f)=>(float)Math.Cos(f);
        public static float Clamp(float f)=>Math.Max(0,Math.Min(1,f));public static float Lerp(float a,float b,float t)=>a+(b-a)*Clamp(t);
        public static float Smooth(float t){t=Clamp(t);return t*t*(3-2*t);}
        public static float Hash(int n){unchecked{uint v=(uint)n*747796405u+2891336453u;v=((v>>((int)(v>>28)+4))^v)*277803737u;v=(v>>22)^v;return(v&65535)/65535f;}}
        public static P2 Polar(float a,float r)=>new P2(Cos(a)*r,Sin(a)*r);
    }
    // Only color vertices and triangles: no pixel generation, Unity objects,
    // random global state, gameplay damage, or per-frame texture uploads.
    public sealed class Frame
    {
        public const int VertexLimit=24000;
        public readonly List<Point> vertices=new List<Point>(8192);
        public readonly List<int> indices=new List<int>(16000);
        public void Clear(){vertices.Clear();indices.Clear();}
        public void Tri(Point a,Point b,Point c)
        {
            if(vertices.Count+3>VertexLimit)return;int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);indices.Add(n);indices.Add(n+1);indices.Add(n+2);
        }
        public void Quad(P2 a,P2 b,P2 c,P2 d,Tint ca,Tint cb,Tint cc,Tint cd)
        {
            if(vertices.Count+4>VertexLimit)return;int n=vertices.Count;
            vertices.Add(new Point(a,ca));vertices.Add(new Point(b,cb));vertices.Add(new Point(c,cc));vertices.Add(new Point(d,cd));
            indices.Add(n);indices.Add(n+1);indices.Add(n+2);indices.Add(n);indices.Add(n+2);indices.Add(n+3);
        }
        public void Line(P2 a,P2 b,float width,Tint ca,Tint cb)
        {
            P2 v=(b-a).Unit;P2 n=new P2(-v.y,v.x)*width*.5f;
            Quad(a+n,a-n,b-n,b+n,ca,ca,cb,cb);
        }
        public void Disc(P2 at,float radius,Tint center,Tint edge,int segments=40,float stretch=1)
        {
            for(int i=0;i<segments;i++)
            {P2 a=M.Polar(i*M.TAU/segments,radius),b=M.Polar((i+1)*M.TAU/segments,radius);a.y*=stretch;b.y*=stretch;Tri(new Point(at,center),new Point(at+a,edge),new Point(at+b,edge));}
        }
        public void Ring(P2 at,float radius,float width,Tint tint,float start=0,float span=M.TAU,int segments=40)
        {
            for(int i=0;i<segments;i++)Line(at+M.Polar(start+i*span/segments,radius),at+M.Polar(start+(i+1)*span/segments,radius),width,tint,tint);
        }
    }
    public struct Sample
    {
        public JutsuKind kind;public VfxPhase phase;public VfxQuality quality;
        public P2 anchor,target;public float seconds,progress,size;public int seed;
    }
    public static class Demo
    {
        public const float Duration=4.8f;
        public static readonly float[] Ends={1.4f,1.65f,2.8f,3.55f,4.8f};
        public static Sample At(JutsuKind kind,float t,VfxQuality quality,P2 origin,P2 target,int seed=19)
        {
            t=Math.Max(0,t);int phase=0;while(phase<5&&t>=Ends[phase])phase++;
            float from=phase==0?0:Ends[Math.Min(4,phase-1)];float to=phase<5?Ends[phase]:from+1;
            var anchor=origin;float progress=M.Clamp((t-from)/(to-from));
            // Melee arts travel in the hand, rather than being thrown as bullets.
            if(kind!=JutsuKind.MajesticFlame)
            {if(phase==2)anchor=origin+(target-origin)*M.Smooth(progress);else if(phase>=3)anchor=target;}
            return new Sample{kind=kind,phase=(VfxPhase)phase,seconds=t,progress=progress,anchor=anchor,target=target,quality=quality,size=1,seed=seed};
        }
    }
    public static class Geometry
    {
        static readonly Tint White=new Tint(.94f,1,1),Cyan=new Tint(.18f,.78f,1),Blue=new Tint(.06f,.38f,.82f);
        public static void Build(Frame b,Sample s)
        {
            b.Clear();if(s.phase==VfxPhase.Finished)return;
            if(s.size<=0)s.size=1;
            switch(s.kind){case JutsuKind.Rasengan:Orb(b,s);break;case JutsuKind.MajesticFlame:Fire(b,s);break;default:Lightning(b,s);break;}
        }
        static int Detail(Sample s,int low,int medium,int high)=>s.quality==VfxQuality.Low?low:s.quality==VfxQuality.Medium?medium:high;
        static float Fade(Sample s)=>s.phase==VfxPhase.Fade?1-M.Smooth(s.progress):1;
        static void Orb(Frame b,Sample s)
        {
            float grow=s.phase==VfxPhase.Charge?.08f+.92f*M.Smooth(s.progress):1;
            float fade=Fade(s),r=.72f*s.size*grow;P2 center=s.anchor+new P2(.48f,.30f);
            if(s.phase>=VfxPhase.Impact)center=s.target+new P2(.22f,.30f);
            if(s.phase==VfxPhase.Impact)r*=1+.50f*M.Sin(s.progress*M.PI);
            b.Disc(center,r*1.28f,new Tint(.12f,.65f,1,.12f*fade),new Tint(.05f,.45f,1,0),48);
            // An opaque blue volume beneath all wind threads; a shaded edge
            // and off-center highlight keep it from looking like a white disc.
            b.Disc(center,r,new Tint(.49f,.90f,1,.99f*fade),new Tint(.10f,.46f,.79f,.98f*fade),64);
            b.Disc(center+new P2(-r*.21f,r*.21f),r*.75f,new Tint(.67f,.97f,1,.8f*fade),new Tint(.27f,.8f,1,0),48);
            int strands=Detail(s,8,13,19),segments=Detail(s,15,22,30);
            for(int i=0;i<strands;i++)
            {
                float spin=s.seconds*(2.8f+(i%3)*.6f),tilt=i*2.39996f+s.seconds*.23f;
                float a=M.Cos(tilt),c=M.Sin(tilt),incline=.16f+.78f*M.Hash(i*71+s.seed);
                float span=1.8f+(i%4)*.7f,innerRadius=.40f+.56f*M.Hash(i*41+13);
                P2 last=default;float lastAlpha=0;
                for(int k=0;k<=segments;k++)
                {
                    float along=k/(float)segments,t=along*span+spin+i*.57f;
                    float x=M.Cos(t),y=M.Sin(t)*incline,z=M.Sin(t)*(float)Math.Sqrt(1-incline*incline);
                    P2 p=center+new P2(x*a-y*c,x*c+y*a)*r*innerRadius;
                    float alpha=(.25f+.65f*M.Clamp((z+1)*.5f))*M.Sin(along*M.PI)*fade;
                    if(k>0)b.Line(last,p,r*(i%4==0?.022f:.010f),White.Alpha(lastAlpha),White.Alpha(alpha));
                    last=p;lastAlpha=alpha;
                }
            }
            for(int i=0;i<Detail(s,3,5,7);i++)
            {
                P2 last=default;int count=Detail(s,18,24,30);
                for(int k=0;k<=count;k++)
                {
                    float p=k/(float)count,a=p*M.TAU*.9f-s.seconds*(3.1f+i*.23f)+i*1.37f;
                    P2 v=M.Polar(a,r*(.10f+.85f*p));v.y*=.60f+.30f*M.Hash(i+7);
                    if(k>0)b.Line(last,center+v,r*.015f,White.Alpha(M.Sin(p*M.PI)*.65f*fade),White.Alpha(M.Sin(p*M.PI)*.65f*fade));last=center+v;
                }
            }
            b.Ring(center,r*.99f,r*.024f,White.Alpha(.80f*fade),s.seconds*.7f,M.TAU,64);
            b.Ring(center,r*1.04f,r*.013f,Cyan.Alpha(.65f*fade),-s.seconds*2.2f,4.1f,38);
            if(s.phase==VfxPhase.Travel)
            {
                P2 dir=(s.target-s.anchor).Unit;
                for(int i=0;i<6;i++){P2 end=center-dir*(.8f+i*.19f)+new P2(0,(i-2.5f)*.14f);b.Line(end-dir*.7f,end,.022f,Cyan.Alpha(0),White.Alpha(.7f));}
            }
            if(s.phase==VfxPhase.Impact||s.phase==VfxPhase.Fade)
            {
                float p=s.phase==VfxPhase.Impact?s.progress:1+s.progress*.3f;
                b.Ring(center,1.1f+p*2.4f,.075f*(1-M.Clamp(p*.6f)),White.Alpha((1-M.Clamp(p*.70f))*fade),0,M.TAU,56);
                for(int i=0;i<Detail(s,8,14,22);i++)
                {
                    float a=i*2.39996f-s.seconds*.5f,len=1.1f+M.Hash(i+3)*1.9f;
                    P2 start=center+M.Polar(a,r*.75f),end=center+M.Polar(a+.3f,len+p*2);
                    b.Line(start,end,.025f*s.size,White.Alpha(.8f*fade*(1-M.Clamp(p*.6f))),Cyan.Alpha(0));
                }
            }
        }
        static void Fire(Frame b,Sample s)
        {
            float fade=Fade(s);P2 dir=(s.target-s.anchor).Unit;P2 side=new P2(-dir.y,dir.x);
            if(s.phase==VfxPhase.Charge)
            {
                P2 mouth=s.anchor+dir*.45f;
                float r=.08f+s.progress*.22f;b.Disc(mouth,r,new Tint(1,.75f,.28f,.9f),new Tint(.95f,.12f,.015f,0),24);
                for(int i=0;i<5;i++){float a=i*M.TAU/5-s.seconds*2;b.Line(mouth+M.Polar(a,.4f*(1-s.progress)+.1f),mouth,.018f,new Tint(1,.55f,.08f,0),new Tint(1,.9f,.4f,.6f));}
                return;
            }
            float advance=s.phase==VfxPhase.Release?.10f+.18f*s.progress:s.phase==VfxPhase.Travel?.28f+.72f*M.Smooth(s.progress):1;
            float length=Math.Max(2,(s.target-s.anchor).Length)*advance,width=length*.37f;
            float motion=s.seconds*6;int lobes=Detail(s,20,32,45);
            // Smoke stays behind the flame front, rather than covering the
            // white-hot central stream with transparent gray circles.
            for(int i=0;i<lobes;i++)
            {
                float q=i/(float)(lobes-1)*2-1,hash=M.Hash(i*47+s.seed);
                P2 at=s.anchor+dir*(length*(.68f+.28f*hash))+side*q*width;
                float radius=(.55f+.8f*hash)*advance*s.size;
                b.Disc(at+new P2(0,.38f),radius*1.45f,new Tint(.12f,.075f,.06f,.65f*fade),new Tint(.06f,.04f,.035f,0),18,1.2f);
            }
            // Overlapping fire volumes fill the stream. The silhouette is made
            // by the actual tongues, not by an opaque attack-range triangle.
            int rows=Detail(s,8,12,16);
            P2 rise=(dir*.42f+new P2(0,.9f)).Unit,across=new P2(-rise.y,rise.x);
            for(int row=0;row<rows;row++)
            {
                float reach=(row+1)/(float)rows;
                int columns=2+(int)(reach*Detail(s,8,11,14));
                for(int j=0;j<columns;j++)
                {
                    int key=row*37+j*97+s.seed;float hash=M.Hash(key);
                    float q=columns==1?0:1-j/(float)(columns-1)*2;
                    q+=(hash-.5f)*1.2f/columns;
                    float sway=M.Sin(motion*.8f+key)*.08f;
                    P2 at=s.anchor+dir*(length*(reach*.91f+(hash-.5f)*.55f/rows))+side*(q*width*reach+sway);
                    float volume=Math.Max((.40f+.52f*reach)*advance,length/rows*.9f)*s.size;
                    b.Disc(at,volume,new Tint(1,.64f,.025f,.98f*fade),new Tint(.92f,.10f,.002f,.35f*fade),20,1.1f);
                    float len=(.74f+hash*.65f)*advance*s.size,half=(.38f+hash*.24f)*advance*s.size;
                    FlameLobe(b,at,rise,across,len,half,motion+key*.8f,new Tint(1,.94f,.36f,.97f*fade),new Tint(1,.16f,.002f,.93f*fade));
                    if(j%3==0)
                    {
                        float a=hash*11-motion*.4f;P2 ember=at+rise*len+new P2(M.Cos(a)*.25f,M.Sin(a)*.2f);
                        b.Line(ember,ember+new P2(.12f,.23f),.025f,new Tint(1,.67f,.06f,.9f*fade),new Tint(1,.14f,0,0));
                    }
                }
            }
            if(s.phase==VfxPhase.Impact)b.Ring(s.target,1+s.progress*2.2f,.05f,new Tint(.95f,.41f,.08f,(1-s.progress)*.7f),0,M.TAU,40);
        }
        static void FlameLobe(Frame b,P2 at,P2 dir,P2 side,float length,float width,float phase,Tint core,Tint edge)
        {
            const int count=8;
            P2 Center(float t)=>at+dir*(length*t)+side*(width*(M.Sin(t*3.6f+phase*.35f)*.25f+t*t*M.Sin(phase*.4f)*.8f));
            float Width(float t)=>width*(.30f+.86f*M.Sin(t*M.PI*.88f))*(1-t);
            for(int i=0;i<count;i++)
            {
                float t0=i/(float)count,t1=(i+1)/(float)count;P2 c0=Center(t0),c1=Center(t1);float w0=Width(t0),w1=Width(t1);
                Tint hot0=Tint.Lerp(core,edge,t0*.45f),hot1=Tint.Lerp(core,edge,t1*.45f);
                b.Quad(c0-side*w0,c0,c1,c1-side*w1,edge,hot0,hot1,edge);
                b.Quad(c0,c0+side*w0,c1+side*w1,c1,hot0,edge,edge,hot1);
            }
        }
        static void Lightning(Frame b,Sample s)
        {
            float fade=Fade(s),charge=s.phase==VfxPhase.Charge?.1f+.9f*M.Smooth(s.progress):1;
            P2 center=s.anchor+new P2(.50f,.12f);if(s.phase>=VfxPhase.Impact)center=s.target+new P2(.30f,.12f);
            float r=.33f*s.size*charge;
            b.Disc(center,r*2.5f,new Tint(.12f,.46f,1,.18f*fade),new Tint(.06f,.15f,1,0),32);
            int forks=Detail(s,7,12,17),frame=(int)(s.seconds*16);
            for(int i=0;i<forks;i++)
            {
                float a=i*2.39996f+M.Hash(frame*47+i+s.seed)*.5f,length=(.45f+.9f*M.Hash(i*31+s.seed))*charge*s.size;
                P2 last=center;
                for(int j=1;j<=6;j++)
                {
                    float t=j/6f,offset=(M.Hash(frame*313+i*23+j*11+s.seed)-.5f)*.36f*charge;
                    P2 p=center+M.Polar(a,length*t)+M.Polar(a+M.PI*.5f,offset);
                    b.Line(last,p,.075f*charge,Cyan.Alpha(.30f*fade),Blue.Alpha(.1f*fade));
                    b.Line(last,p,.022f*charge,White.Alpha(fade),White.Alpha((1-t*.72f)*fade));
                    if(j==3||j==5)
                    {P2 branch=p+M.Polar(a+(j==3?.9f:-.7f),.26f*charge);b.Line(p,branch,.016f,White.Alpha(.85f*fade),Cyan.Alpha(0));}
                    last=p;
                }
            }
            b.Disc(center,r,new Tint(.98f,1,1,fade),new Tint(.65f,.9f,1,.9f*fade),32);
            if(s.phase==VfxPhase.Travel)
            {
                for(int i=0;i<9;i++)
                {P2 a=center+new P2(-.4f-i*.28f,(M.Hash(i+frame)*2-1)*.4f);b.Line(a-new P2(.9f,0),a,.025f,Cyan.Alpha(0),White.Alpha(.75f));}
            }
            if(s.phase==VfxPhase.Impact)
            {
                float p=s.progress;b.Disc(center,1.8f*(1-p),new Tint(.75f,.94f,1,.45f*(1-p)),new Tint(.15f,.43f,1,0),40);
                for(int i=0;i<12;i++){float a=i*2.39996f;P2 end=center+M.Polar(a,(1+p)*2.1f);b.Line(center,end,.03f,White.Alpha((1-p)*fade),Cyan.Alpha(0));}
            }
        }
    }
}

