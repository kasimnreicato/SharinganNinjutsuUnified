using System;
using System.Collections.Generic;

namespace NinjutsuSystem.Visuals215
{
    public enum WindKind { Blast, Blades, Bullets, Orb, Burst, Gust }
    public sealed class WindPulse
    {
        public P2 p,v;public float radius,age;public int id;public bool active=true;
        internal object repelledBy;
    }
    public sealed class WindTrail
    {
        public P2 p;public float age,life,alpha;public int id,count;public readonly P2[] history=new P2[7];
        public void Add(P2 q){if(count==7){Array.Copy(history,1,history,0,6);count--;}history[count++]=q;}
    }
    public sealed class WindScene
    {
        public readonly FlowSolver grid;public readonly WindKind kind;public readonly int level,seed;public readonly float sx,sy,tx,scale;
        public readonly List<WindPulse> pulses=new List<WindPulse>(6);public readonly List<WindTrail> trails=new List<WindTrail>(1300);
        public float time,burstRadius=28;public int spawned,wallHits,absorbedPulses;float particleBudget;int serial;uint rng;
        private readonly bool extendedOutlet;

        public WindScene(WindKind kind,int level,int seed,int w=160,int h=96)
            : this(kind,level,seed,w,h,0) { }
        internal WindScene(WindKind kind,int level,int seed,int w,int h,int outletPadding)
        {
            this.kind=kind;
            this.level=Math.Max(1,Math.Min(5,level));
            this.seed=seed;
            rng=(uint)seed;
            scale=.65f+this.level*.13f;
            extendedOutlet=outletPadding>0;
            grid=new FlowSolver(w+outletPadding,h){airOnly=true};
            sx=kind==WindKind.Burst?w*.5f:18;
            sy=h*.5f;
            tx=w*.86f;
            grid.emitter=new P2(sx,sy);
        }
        float Random(){unchecked{rng=rng*1664525u+1013904223u;return rng/4294967296f;}}
        public float End=>kind==WindKind.Gust?.90f:kind==WindKind.Burst?5:kind==WindKind.Blast?3.5f:kind==WindKind.Orb?1.4f:2;
        public float Emission=>kind==WindKind.Gust?WMath.Smooth(.60f,.69f,time)*(1-WMath.Smooth(.76f,.9f,time)):WMath.Smooth(.6f,.88f,time)*(1-WMath.Smooth(End-.22f,End,time));
        public float Activity(P2 p)=>grid.Sample(grid.fuel,p.x,p.y);
        // The broad breakthrough is air movement. The other arts compress it
        // into cutting pressure; both can displace loose targets.
        public bool CuttingPressure=>kind!=WindKind.Blast;
        public P2 Velocity(P2 p)=>new P2(grid.Sample(grid.u,p.x,p.y),grid.Sample(grid.v,p.x,p.y));
        void Source(P2 p,float r,float power,P2 velocity,float strength=85)
        {
            r*=1.12f;P2 origin=new P2(sx,sy);if(grid.Blocked(p.x,p.y)||!grid.Clear(origin,p))return;
            // Distributed pressure may not seed behind a stronger opposing
            // fluid. Trace resistance as well as solid obstacles.
            if(grid.hasWaterCooling){float distance=(p-origin).Length,optical=0;int samples=Math.Max(1,(int)Math.Ceiling(distance*2));for(int k=0;k<=samples;k++){P2 q=origin+(p-origin)*(k/(float)samples);optical+=grid.Sample(grid.waterOpacity,q.x,q.y)*distance/samples;if(optical>.45f)return;}}
            grid.sources.Add(new FlowSource{x=p.x,y=p.y,r=r,fuel=power*1.3f,heat=1,u=velocity.x,v=velocity.y,strength=strength});
        }
        public void Step(float dt)
        {
            time+=dt;grid.sources.Clear();float grow=WMath.Smooth(.7f,1.9f,time),phase=M.Hash(seed)*9;
            if(kind==WindKind.Blast&&Emission>0)
            {
                float r=.72f+grow*.72f*scale,a=.026f*M.Sin(time*9+phase)+.018f*M.Sin(time*21);
                Source(new P2(sx,sy),r,Emission,new P2(218,a*218),145);
                for(int j=-2;j<=2;j++){float angle=j*.16f*grow;Source(new P2(sx+3.2f,sy+j*.6f*grow),r*.85f,Emission*.72f,new P2(212*M.Cos(angle),212*M.Sin(angle)),90);}
            }
            if(kind==WindKind.Burst&&time<5)
            {
                // Rasenshuriken gathers pressure inward with a tangential
                // spiral. Its activation radius grows; its flow never repels.
                float reach=burstRadius*WMath.Smooth(0,.8f,time),fade=1-WMath.Smooth(4.6f,5,time);
                for(int a=0;a<16;a++)
                {float angle=a*M.TAU/16+M.Sin(time*2+phase)*.1f;P2 direction=M.Polar(angle,1),side=new P2(-direction.y,direction.x);
                    for(int j=0;j<4;j++){float r=reach*(j+.35f)/4;Source(new P2(sx,sy)+direction*r,.85f+scale*(.6f+r*.045f),fade*(.8f-j*.06f),direction*(-(78-j*7))+side*(24+M.Sin(time*5+j)*7),70);}}
            }
            if(kind==WindKind.Gust&&Emission>0)
            {
                for(int j=-2;j<=2;j++)
                    Source(new P2(sx,sy+j*.75f),1.5f,Emission*.85f,new P2(53,j*9),78);
            }
            if(kind!=WindKind.Blast&&kind!=WindKind.Burst&&kind!=WindKind.Gust)
            {
                int count=kind==WindKind.Orb?1:6;
                while(spawned<count&&time>=.82f+spawned*(kind==WindKind.Blades?.16f:.18f))
                {int i=spawned++;float angle=kind==WindKind.Blades?(i-2.5f)*.025f:(Random()-.5f)*.075f,speed=kind==WindKind.Orb?84:kind==WindKind.Blades?145:157;pulses.Add(new WindPulse{id=serial++,p=new P2(sx,sy),v=M.Polar(angle,speed),radius=(kind==WindKind.Orb?7.4f:kind==WindKind.Blades?5.1f:1.55f)*scale});}
                foreach(var p in pulses)
                {
                    p.age+=dt;
                    if(!p.active)continue;
                    P2 next=p.p+p.v*dt;
                    float power=extendedOutlet?1-WMath.Smooth(tx-1,tx+30+M.Hash(p.id+seed)*8,next.x):1;
                    if(power<.001f||p.age>2.7f||(!extendedOutlet&&next.x>tx+12))
                    {
                        p.active=false;
                        continue;
                    }
                    P2 wall=grid.Trace(p.p,next,kind==WindKind.Orb?p.radius*.7f:kind==WindKind.Bullets?p.radius*.45f:.25f);
                    if((wall-next).Length>.05f)
                    {
                        p.p=wall;
                        p.active=false;
                        wallHits++;
                        Source(wall,Math.Max(1.2f,p.radius*.6f),1.2f*power,p.v,100*power);
                        continue;
                    }
                    // Trace the whole move through resistance, so fast pulses
                    // cannot seed a fresh source on the rear side of a barrier.
                    float optical=0;int samples=Math.Max(1,(int)Math.Ceiling((next-p.p).Length*2));
                    for(int k=0;k<=samples;k++){P2 q=p.p+(next-p.p)*(k/(float)samples);optical+=grid.Sample(grid.waterOpacity,q.x,q.y)*(next-p.p).Length/samples;}
                    if(optical>.45f){p.active=false;absorbedPulses++;continue;}p.p=next;
                    Source(p.p,kind==WindKind.Blades?1.4f:p.radius*.6f,
                        (kind==WindKind.Orb?.95f:.65f)*power,p.v,100*power);
                    if(kind==WindKind.Blades)
                        for(int j=-2;j<=2;j++)
                            Source(p.p+new P2(-Math.Abs(j)*.5f,j*p.radius*.36f),.8f,.9f*power,p.v,90*power);
                    if(kind==WindKind.Orb)
                        for(int j=0;j<8;j++)
                        {
                            float angle=j*M.PI/4+time*7;
                            Source(p.p+M.Polar(angle,p.radius*.7f),1.3f,.7f*power,
                                p.v+M.Polar(angle+M.PI*.5f,27),40*power);
                        }
                }
            }
            grid.Step(dt,time,seed);
            if(extendedOutlet)DisperseOutlet(dt);
        }

        private void DisperseOutlet(float dt)
        {
            // Dust and pressure keep advecting beyond nominal range. A
            // broad, uneven band weakens the visible dust before the
            // open edge of the solver instead of drawing a plane at tx.
            int start=(int)tx+8;
            float phase=M.Hash(seed)*11;
            for(int y=1;y<grid.h-1;y++)
            {
                float eddies=M.Sin(y*.34f-time*2.1f+phase)*5+
                    M.Sin(y*.59f+time*1.45f-phase)*3;
                for(int x=start;x<grid.w-1;x++)
                {
                    int i=y*grid.w+x;
                    if(grid.fuel[i]<.001f)continue;
                    float runout=WMath.Smooth(tx+16+eddies,grid.w-9,x);
                    grid.fuel[i]*=WMath.Exp(-dt*runout*runout*38);
                }
            }
        }

        public void AdvanceTrails(float dt)
        {
            for(int i=trails.Count-1;i>=0;i--){var p=trails[i];p.age+=dt;P2 next=p.p+Velocity(p.p)*dt;
                if(p.age>=p.life||next.x<1||next.y<1||next.x>=grid.w-2||next.y>=grid.h-2||!grid.Clear(p.p,next)||Activity(next)<.008f){trails.RemoveAt(i);continue;}p.Add(p.p);p.p=next;}
            particleBudget+=1050*dt;
            while(particleBudget>=1){particleBudget--;P2 p;if(grid.sources.Count>0&&Random()<.6f){var s=grid.sources[(int)(Random()*grid.sources.Count)];p=new P2(s.x+(Random()-.5f)*s.r*2.5f,s.y+(Random()-.5f)*s.r*2.5f);}else p=new P2(2+Random()*(grid.w-4),2+Random()*(grid.h-4));if(Activity(p)<.022f||grid.Blocked(p.x,p.y))continue;trails.Add(new WindTrail{id=serial++,p=p,life=.65f+Random()*1.2f,alpha=.35f+Random()*.6f});}
            if(trails.Count>1300)trails.RemoveRange(0,trails.Count-1300);
        }
    }
}
