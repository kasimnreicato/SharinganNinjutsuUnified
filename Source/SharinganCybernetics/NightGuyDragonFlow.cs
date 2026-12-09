#if RIMWORLD_1_7
using System;
using NinjutsuSystem.Visuals215;
using UnityEngine;

internal sealed class NightGuyDragonFlow
{
    internal const float SourceX=58f, SourceY=64f;
    private const int ForwardPadding=88;
    internal readonly FlowSolver Grid;
    private readonly NightGuyDragonHead head;
    private const float Size=18.5f, BodyLength=46f, BodyBend=6.8f;
    private readonly int seed;
    private P2 previousCaster=new P2(SourceX,SourceY);
    private float time,fade;

    internal NightGuyDragonFlow(int seed,int travelUnits)
    {
        this.seed=seed;
        // Reserve space for the route and the dispersing steam without stretching the dragon.
        int width=Math.Max(214,(int)SourceX+travelUnits+ForwardPadding);
        Grid=new FlowSolver(width,128){airOnly=true,emitter=previousCaster};
        head=new NightGuyDragonHead(Grid,seed);
    }

    internal void Step(float seconds,float dt,P2 caster,float dash,float sinceImpact,bool struck)
    {
        time=seconds;
        P2 front=caster+new P2(-3,-2*(1-dash));
        P2 carry=caster-previousCaster;
        previousCaster=caster;

        Grid.sources.Clear();
        if(sinceImpact>=0)
        {
            if(struck)PushImpact(caster,dt,sinceImpact);
        }
        else if(dash==0)
        {
            ChargeSteam(caster);
            float gathered=WMath.Smooth(.55f,1.56f,time);
            DragonBody(front,.76f*gathered,16,time*2.9f);
        }
        else
        {
            DragonBody(front,.76f,62,time*8);
        }
        Grid.Step(dt,time,seed);
        head.Step(time,dt,caster,front,carry,Size,sinceImpact,struck);
        fade=sinceImpact<0 ? 1f : 1-WMath.Smooth(1.42f,2.3f,sinceImpact);
    }

    private void ChargeSteam(P2 origin)
    {
        float buildup=WMath.Smooth(0,.48f,time);
        float gather=WMath.Smooth(.30f,1.18f,time);
        float aura=buildup*(1-.69f*gather);

        for(int i=0;i<7;i++)
        {
            float a=i*MathF.Tau/7+time*2.8f;
            P2 radial=M.Polar(a,1), tangent=new(-radial.y,radial.x);
            float orbit=2+6*buildup-3*gather;
            Add(origin+radial*orbit,2.2f+1.15f*buildup,aura*(.49f+.15f*M.Sin(a*3-time*6)),
                tangent*15+radial*(5-15*gather)+new P2(8*gather,0),16);
        }
    }

    private void DragonBody(P2 front,float power,float drift,float phase)
    {
        const int segments=(int)(BodyLength/2);
        for(int i=0;i<=segments;i++)
        {
            float along=i/(float)segments;
            float wave=along*10.2f;
            float neckBlend=WMath.Smooth(0,.29f,along);
            float curl=neckBlend*BodyBend*(.74f*M.Sin(wave-.66f)+.24f*M.Sin(wave-phase));
            float x=front.x-Size*.43f-BodyLength*along;
            float edge=WMath.Smooth(1,8,x);

            // The neck joins the cheek. The steam broadens behind it,
            // then thins and curls away into the last part of the tail.
            float shoulder=WMath.Smooth(.02f,.25f,along)*(1-WMath.Smooth(.43f,.87f,along));
            float tail=WMath.Smooth(.65f,1,along);
            float radius=Size*(.30f+.11f*shoulder-.19f*tail);
            float fold=.90f+.10f*M.Sin(phase-wave*1.5f);
            float density=power*(3.85f+.8f*shoulder)*(1-tail)*edge*fold;
            P2 center=new(x,front.y+curl);
            P2 velocity=new(drift*(1-along*.66f),M.Cos(wave-.66f)*BodyBend*.87f*neckBlend);
            Add(center,radius,density,velocity,19);
            Add(center,radius*.62f,density*1.34f,velocity,19,scalarOnly:true);
        }
    }

    private void PushImpact(P2 center,float dt,float age)
    {
        // Push the steam already on the grid. The blast injects momentum,
        // so the steam that was moving towards the target keeps travelling.
        float impulse=(1-WMath.Smooth(.055f,.34f,age))*dt*360;
        if(impulse<=0)return;
        float radius=24+age*53;
        int left=Math.Max(1,(int)(center.x-radius)),right=Math.Min(Grid.w-2,(int)(center.x+radius));
        int top=Math.Max(1,(int)(center.y-radius)),bottom=Math.Min(Grid.h-2,(int)(center.y+radius));
        for(int y=top;y<=bottom;y++)
        for(int x=left;x<=right;x++)
        {
            P2 delta=new(x-center.x,y-center.y);
            float length=delta.Length;
            float pulse=impulse*(1-WMath.Smooth(radius*.25f,radius,length))*(.85f+.15f*M.Sin(y*.38f+x*.51f));
            P2 velocity=delta.Unit*pulse+new P2(pulse*.34f,0);
            int i=y*Grid.w+x;
            Grid.u[i]+=velocity.x;
            Grid.v[i]+=velocity.y;
        }
    }

    private void Add(P2 point,float radius,float fuel,P2 velocity,float strength,bool scalarOnly=false)
    {
        if(fuel<.002f)return;
        Grid.sources.Add(new FlowSource{
            x=point.x,y=point.y,r=radius,fuel=fuel,heat=.7f,u=velocity.x,v=velocity.y,
            strength=strength,detail=1.05f,still=scalarOnly
        });
    }

    internal Color Shade(int i)
    {
        int x=i%Grid.w,y=i/Grid.w;
        int edge=Math.Min(Math.Min(x,Grid.w-1-x),Math.Min(y,Grid.h-1-y));
        Color steam=head.Shade(i,Grid.fuel[i],fade*WMath.Smooth(0,9,edge));
        if(steam.a<=0f)return Color.clear;
        const float opacity=.95f, highlight=.99f, dye=.46f;
        Color swatch=new Color(235f/255f,30f/255f,30f/255f);
        float peak=Mathf.Max(steam.r,Mathf.Max(steam.g,steam.b));
        float lift=1f+(highlight-1f)*peak;
        Color color=Color.Lerp(steam,swatch,dye);
        return new Color(color.r*lift,color.g*lift,color.b*lift,steam.a*opacity);
    }
}
#endif
