#if RIMWORLD_1_7
using System;
using System.Collections.Generic;
using NinjutsuSystem.Visuals215;
using UnityEngine;
using System.Runtime.InteropServices;

internal sealed class NightGuyDragonHead
{
    // These open curves steer the moving steam. Pixels come from the
    // local concentration and temperature of live particles.
    private sealed class Stream(float start,float rate,float travel,float radius,float heat,params P2[] points)
    {
        internal readonly float Start=start, Rate=rate, Travel=travel, Radius=radius, Heat=heat;

        internal P2 At(float progress)
        {
            float u=Math.Clamp(progress,0,1)*(points.Length-1);
            int i=Math.Min((int)u,points.Length-2);
            float t=u-i, t2=t*t, t3=t2*t;
            P2 a=points[Math.Max(0,i-1)], b=points[i], c=points[i+1], d=points[Math.Min(i+2,points.Length-1)];
            return (b*2+(c-a)*t+(a*2-b*5+c*4-d)*t2+(b*3-a-c*3+d)*t3)*.5f;
        }
    }

    private static readonly Stream[] Streams=
    [
        // Cheek and brow.
        new(.24f,165,.90f,.126f,.48f,new(-.55f,.07f),new(-.48f,.01f),new(-.40f,-.13f),
            new(-.19f,-.23f),new(.12f,-.13f),new(.39f,-.10f)),
        new(.42f,157,.92f,.084f,.70f,new(-.54f,.06f),new(-.38f,-.16f),new(-.22f,-.47f),
            new(.07f,-.53f),new(.39f,-.39f),new(.67f,-.35f),new(1.03f,-.46f),new(1.28f,-.32f)),
        // Upper muzzle and the open lower jaw.
        new(.55f,151,.91f,.115f,.45f,new(-.55f,.12f),new(-.26f,.13f),new(-.01f,.066f),
            new(.32f,-.11f),new(.67f,-.20f),new(1.10f,-.24f),new(1.30f,-.31f)),
        new(.80f,164,.88f,.087f,.51f,new(-.56f,.14f),new(-.42f,.40f),new(-.12f,.60f),
            new(.28f,.66f),new(.63f,.56f),new(.91f,.40f),new(1.14f,.23f)),
        // Two horns with wisps peeling back from their tips.
        new(.96f,117,.96f,.068f,.55f,new(-.56f,.07f),new(-.39f,-.22f),new(-.36f,-.52f),
            new(-.46f,-.71f),new(-.74f,-.91f),new(-1.04f,-1.30f)),
        new(1.13f,84,.94f,.050f,.57f,new(-.53f,.08f),new(-.23f,-.19f),new(.045f,-.49f),
            new(.09f,-.68f),new(-.03f,-.86f),new(-.24f,-1.12f)),
        // Hot steam caught briefly under the brow and near the jaw.
        new(1.32f,112,.76f,.052f,1.78f,new(-.52f,.08f),new(-.32f,-.16f),new(-.13f,-.35f),
            new(.01f,-.36f),new(.21f,-.295f),new(.33f,-.272f)),
        new(1.48f,62,.77f,.036f,.88f,new(-.55f,.11f),new(-.09f,.13f),new(.27f,-.08f),
            new(.55f,-.15f),new(.72f,-.135f),new(.69f,.16f)),
        new(.42f,117,.85f,.115f,.42f,new(-.56f,.15f),new(-.48f,.08f),
            new(-.34f,-.04f),new(-.31f,-.19f),new(-.22f,-.31f),new(-.13f,-.40f)),
        // Two more plumes fill the jaw between its lower sweep and the open mouth.
        new(.84f,198,.91f,.113f,.49f,new(-.55f,.12f),new(-.44f,.34f),new(-.15f,.47f),
            new(.22f,.52f),new(.57f,.48f),new(.88f,.36f),new(1.11f,.23f)),
        new(.94f,143,.89f,.086f,.64f,new(-.52f,.12f),new(-.37f,.25f),new(-.08f,.34f),
            new(.28f,.36f),new(.62f,.33f),new(.90f,.29f),new(1.17f,.19f))
    ];

    private struct Parcel
    {
        internal P2 Position,Velocity,Axis;
        internal int Stream;
        internal float Age,Speed,Phase,Width,Strength,Release,LooseAge;
        internal bool Loose,Shocked;
    }

    private readonly List<Parcel> parcels=new(2200);
    private readonly float[] emission=new float[Streams.Length];
    private readonly float[] density,warmth;
    private readonly FlowSolver air;
    private readonly int seed;
    private int serial;

    internal NightGuyDragonHead(FlowSolver air,int seed)
    {
        this.air=air;
        this.seed=seed;
        density=new float[air.n];
        warmth=new float[air.n];
    }

    internal void Step(float time,float dt,P2 caster,P2 front,P2 carry,float size,float sinceImpact,bool struck)
    {
        bool impacting=sinceImpact>=0;
        if(!impacting)Emit(time,dt,caster,carry,size);
        Array.Clear(density);
        Array.Clear(warmth);
        var live=CollectionsMarshal.AsSpan(parcels);
        for(int i=live.Length-1;i>=0;i--)
        {
            ref Parcel p=ref live[i];
            Stream stream=Streams[p.Stream];
            p.Age+=dt;
            float progress=p.Age*p.Speed/stream.Travel;
            float leaveScale=WMath.Smooth(.94f,1,progress);
            if(!p.Loose)
            {
                if(impacting)
                    Release(ref p,front,sinceImpact,struck);
                else if(progress>=1+p.Release*.58f)
                    p.Loose=true;
            }

            P2 previous=p.Position;
            if(p.Loose)Drift(ref p,dt,time);
            else if(!impacting)Follow(ref p,stream,front,carry,size,progress,dt,time);
            else
            {
                // The shock reaches the trailing steam after the leading spray.
                p.Position+=p.Velocity*(dt*.26f)+new P2(13*dt,0);
                p.Velocity*=MathF.Exp(-5*dt);
            }

            float mass=p.Strength*WMath.Smooth(0,.085f,p.Age)*MathF.Exp(-(p.Shocked?1.47f:2.06f)*p.LooseAge);
            if(p.LooseAge>=1.9f || p.Position.x< -6 || p.Position.x>air.w+6 ||
                p.Position.y< -6 || p.Position.y>air.h+6)
            {
                parcels[i]=parcels[^1];
                parcels.RemoveAt(parcels.Count-1);
                continue;
            }

            float tip=1-.38f*leaveScale;
            float coreRadius=Math.Max(.70f,stream.Radius*size*p.Width*tip);
            float radius=coreRadius+p.LooseAge*(3.9f+1.3f*p.Width);
            mass*=MathF.Pow(coreRadius/radius,p.Shocked?.79f:1.32f);
            mass*=1-.34f*leaveScale;
            float heat=(.22f+stream.Heat*WMath.Smooth(.45f,.93f,progress))*MathF.Exp(-4.4f*p.LooseAge);
            if(p.Stream is 6 or 7)heat*=WMath.Smooth(.61f,.92f,progress);
            P2 motion=p.Position-previous-carry;
            P2 axis=motion.Length>.11f?motion.Unit:p.Axis;
            Deposit(p.Position,axis,radius,p.Loose?1.24f:1.36f,mass,heat);
        }
    }

    private void Emit(float time,float dt,P2 caster,P2 carry,float size)
    {
        for(int i=0;i<Streams.Length;i++)
        {
            Stream stream=Streams[i];
            emission[i]+=stream.Rate*WMath.Smooth(stream.Start,stream.Start+.16f,time)*dt;
            while(emission[i]>=1)
            {
                emission[i]--;
                int key=unchecked(seed+serial++*7);
                float phase=M.Hash(key)*MathF.Tau;
                float toss=.35f+M.Hash(key+1)*size*.068f;
                parcels.Add(new Parcel{
                    Stream=i,Position=caster+M.Polar(phase,toss),Velocity=carry*(1/dt),
                    Axis=new(1,0),Phase=phase,Speed=.86f+.28f*M.Hash(key+2),
                    Width=.70f+.59f*M.Hash(key+3),Strength=.086f+.101f*M.Hash(key+4),
                    Release=.05f+.25f*M.Hash(key+5)
                });
            }
        }
    }

    private void Follow(ref Parcel p,Stream stream,P2 front,P2 carry,float size,float progress,float dt,float time)
    {
        P2 sample=stream.At(progress), next=stream.At(progress+.015f);
        if(progress>=.985f)
        {
            P2 driftOut=(stream.At(1)-stream.At(.96f)).Unit;
            float exit=Math.Max(0,progress-.985f);
            P2 turnOut=new(-driftOut.y,driftOut.x);
            float curve=.24f+.30f*M.Cos(p.Phase);
            sample+=driftOut*exit*.78f+turnOut*exit*exit*curve*5;
            next=sample+driftOut*.012f;
        }
        P2 tangent=(next-sample).Unit, normal=new(-tangent.y,tangent.x);
        float shear=M.Sin(p.Phase+time*5.1f+progress*9.5f)*(.82f+.32f*M.Sin(time*3+progress*3));
        float swirl=M.Sin(p.Phase*1.9f-time*4.4f+progress*14.1f);
        P2 aim=front+sample*size+normal*(size*stream.Radius*(.59f*shear+.48f*swirl));
        float turn=M.Lerp(22,29,WMath.Smooth(.1f,.4f,progress));
        P2 drift=(next-sample)*size*(p.Speed/(stream.Travel*.015f));
        P2 follow=(aim-(p.Position+carry))*turn;
        air.SamplePair(air.u,air.v,p.Position.x,p.Position.y,out float u,out float v);
        P2 step=(follow+drift+new P2(u,v)*.13f)*dt;
        p.Position+=carry+step;
        p.Velocity=(carry+step)*(1/dt);
        p.Axis=tangent;
    }

    private static void Release(ref Parcel p,P2 front,float time,bool struck)
    {
        float rear=1-WMath.Smooth(-24,6,p.Position.x-front.x);
        if(time<rear*.20f+p.Release*.25f)return;
        P2 offset=p.Position-front+new P2(9,0);
        P2 turbulence=M.Polar(p.Phase,10+19*p.Release);
        float forward=Math.Clamp(p.Velocity.x*.24f,4,38);
        p.Velocity=struck ? new P2(forward+13,p.Velocity.y*.18f)+offset.Unit*(23+15*p.Width)+turbulence
            : p.Velocity*.20f+turbulence*.28f;
        p.Loose=true;
        p.Shocked=struck;
    }

    private void Drift(ref Parcel p,float dt,float time)
    {
        p.LooseAge+=dt;
        air.SamplePair(air.u,air.v,p.Position.x,p.Position.y,out float u,out float v);
        P2 curl=M.Polar(p.Phase+time*2.9f+p.LooseAge,6+4*p.Width);
        p.Velocity+=(new P2(u,v)*.52f+curl-p.Velocity)*(1-MathF.Exp(-2.3f*dt));
        p.Position+=p.Velocity*dt;
    }

    private void Deposit(P2 p,P2 axis,float radius,float stretch,float mass,float heat)
    {
        float bound=radius*stretch, invCross=1/(radius*radius), invAlong=invCross/(stretch*stretch);
        int y0=Math.Max(0,(int)MathF.Floor(p.y-bound)), y1=Math.Min(air.h-1,(int)MathF.Ceiling(p.y+bound));
        int x0=Math.Max(0,(int)MathF.Floor(p.x-bound)), x1=Math.Min(air.w-1,(int)MathF.Ceiling(p.x+bound));
        for(int y=y0;y<=y1;y++)
        for(int x=x0;x<=x1;x++)
        {
            float dx=x-p.x, dy=y-p.y;
            float along=dx*axis.x+dy*axis.y, across=dy*axis.x-dx*axis.y;
            float kernel=1-along*along*invAlong-across*across*invCross;
            if(kernel<=0)continue;
            int i=y*air.w+x;
            float weight=mass*kernel*kernel;
            density[i]+=weight;
            warmth[i]+=weight*heat;
        }
    }

    internal Color Shade(int i,float ambient,float opacity)
    {
        float parcel=density[i];
        // The surrounding grid carries the looser steam; bright filaments
        // come from hotter parcels and lose that heat as they fan out.
        float mist=ambient*.73f;
        float optical=parcel+mist;
        if(optical<.009f)return Color.clear;
        float alpha=.88f*(1-MathF.Exp(-1.63f*optical));
        float hot=WMath.Smooth(.46f,1.02f,warmth[i]/(optical+.13f))*WMath.Smooth(.12f,.79f,parcel);
        float core=WMath.Smooth(.04f,1.74f,optical);
        return new(.50f+.46f*core,.054f+.132f*core+.54f*hot,.093f+.124f*core+.26f*hot,alpha*opacity);
    }
}
#endif
