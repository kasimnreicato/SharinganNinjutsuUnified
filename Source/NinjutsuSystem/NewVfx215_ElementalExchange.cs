using System;
using System.Collections.Generic;

namespace NinjutsuSystem.Visuals215
{
    public struct FluidPose
    {
        public P2 origin,forward;public float unit,sx,sy;
        public P2 Side=>new P2(-forward.y,forward.x);
        public P2 World(float x,float y)=>origin+forward*((x-sx)*unit)+Side*((y-sy)*unit);
        public P2 Local(P2 p){P2 d=p-origin;return new P2((d.x*forward.x+d.y*forward.y)/unit+sx,(d.x*Side.x+d.y*Side.y)/unit+sy);}
        public P2 Velocity(float u,float v)=>forward*(u*unit)+Side*(v*unit);
        public FluidBounds Bounds(int w,int h)
        {P2 a=World(0,0),b=World(w,0),c=World(0,h),d=World(w,h);return new FluidBounds{minX=Math.Min(Math.Min(a.x,b.x),Math.Min(c.x,d.x)),maxX=Math.Max(Math.Max(a.x,b.x),Math.Max(c.x,d.x)),minY=Math.Min(Math.Min(a.y,b.y),Math.Min(c.y,d.y)),maxY=Math.Max(Math.Max(a.y,b.y),Math.Max(c.y,d.y))};}
    }
    public struct FluidBounds{public float minX,maxX,minY,maxY;public bool Overlaps(FluidBounds b)=>minX<=b.maxX&&maxX>=b.minX&&minY<=b.maxY&&maxY>=b.minY;}
    public struct ThermalReaction
    {
        public P2 position,velocity;public float water,energy,intensity;
    }
    public sealed class ExchangeLedger
    {
        public double evaporatedWorld,removedHeat,steamEnergy;public int contacts;
    }
    public static class ElementalExchange
    {
        public const float LatentHeat=4;
        static bool Inside(WaterLayer l,P2 p)=>p.x>=.5f&&p.y>=.5f&&p.x<l.w-.5f&&p.y<l.h-.5f&&!l.Blocked(p.x,p.y);
        static float Sample(WaterLayer l,float[] field,P2 p)=>Inside(l,p)?l.Sample(field,p.x,p.y):0;
        static void Powers(float f,float w,out float fp,out float wp)
        {float normal=Math.Max(1,Math.Max(f,w));fp=Math.Max(.001f,f/normal);wp=Math.Max(.001f,w/normal)*1.5f;}
        public static void PrepareCooling(FlowSolver fire,FluidPose f,WaterScene water,FluidPose w,float fireStrength,float waterStrength)
        {
            Powers(fireStrength,waterStrength,out float fp,out float wp);
            float ratio=Math.Min(12,6*wp/fp);
            for(int y=0;y<fire.h;y++)for(int x=0;x<fire.w;x++)
            {
                int i=y*fire.w+x;if(fire.solid[i])continue;P2 p=w.Local(f.World(x,y));if(!Inside(water.jet,p))continue;
                float d=Sample(water.jet,water.jet.depth,p)+Sample(water.pool,water.pool.depth,p*.5f);
                if(d<.018f)continue;fire.waterOpacity[i]=Math.Max(fire.waterOpacity[i],d*ratio*f.unit);fire.hasWaterCooling=true;
            }
        }
        // Remove physical volume using bilinear scatter. The jet and bed have
        // different cell areas; their momentum leaves with the evaporated water.
        static float Take(WaterLayer layer,P2 p,float physical,float area)
        {
            if(!Inside(layer,p)||physical<=0)return 0;float px=p.x-.5f,py=p.y-.5f;int x=(int)px,y=(int)py,i=y*layer.w+x;float fx=px-x,fy=py-y;
            float sum=0;sum+=TakeCell(layer,i,physical*(1-fx)*(1-fy),area);sum+=TakeCell(layer,i+1,physical*fx*(1-fy),area);sum+=TakeCell(layer,i+layer.w,physical*(1-fx)*fy,area);sum+=TakeCell(layer,i+layer.w+1,physical*fx*fy,area);return sum;
        }
        static float TakeCell(WaterLayer l,int i,float volume,float area)
        {
            if(l.solid[i]||l.depth[i]<=0||volume<=0)return 0;float old=l.depth[i],loss=Math.Min(old,volume/area),keep=(old-loss)/old;
            l.depth[i]-=loss;l.qx[i]*=keep;l.qy[i]*=keep;l.foam[i]=Math.Min(1,l.foam[i]+loss/(old+.001f)*.8f);return loss*area;
        }
        static void Impulse(WaterLayer layer,P2 p,P2 impulse,FluidPose pose,float area,float cellScale)
        {
            if(!Inside(layer,p))return;float px=p.x-.5f,py=p.y-.5f;int x=(int)px,y=(int)py,i=y*layer.w+x;float fx=px-x,fy=py-y;
            P2 side=pose.Side;float jx=(impulse.x*pose.forward.x+impulse.y*pose.forward.y)/(area*pose.unit*cellScale),jy=(impulse.x*side.x+impulse.y*side.y)/(area*pose.unit*cellScale);
            Push(layer,i,jx,jy,(1-fx)*(1-fy));Push(layer,i+1,jx,jy,fx*(1-fy));Push(layer,i+layer.w,jx,jy,(1-fx)*fy);Push(layer,i+layer.w+1,jx,jy,fx*fy);
        }
        static void Push(WaterLayer l,int i,float x,float y,float weight){if(!l.solid[i]&&l.depth[i]>.002f){l.qx[i]+=x*weight;l.qy[i]+=y*weight;}}
        public static void Resolve(FlowSolver fire,FluidPose f,WaterScene water,FluidPose w,float dt,float fireStrength,float waterStrength,List<ThermalReaction> reactions,ExchangeLedger ledger)
        {
            Powers(fireStrength,waterStrength,out float fp,out float wp);float fa=f.unit*f.unit,wa=w.unit*w.unit,response=1-WMath.Exp(-100*dt);
            for(int y=1;y<fire.h-1;y++)for(int x=1;x<fire.w-1;x++)
            {
                int i=y*fire.w+x;float fuel=fire.fuel[i],heat=fire.heat[i];if(fire.solid[i]||fuel<.025f||heat<.04f)continue;
                P2 world=f.World(x,y),p=w.Local(world),bed=p*.5f;if(!Inside(water.jet,p))continue;
                float jet=Sample(water.jet,water.jet.depth,p),ground=Sample(water.pool,water.pool.depth,bed),depth=jet+ground;if(depth<.025f)continue;
                float energy=fuel*heat*fa*fp,available=depth*fa,exchange=Math.Min(energy,available*LatentHeat*wp)*response;
                float wanted=exchange/(LatentHeat*wp),jloss=Take(water.jet,p,wanted*jet/depth,wa),ploss=Take(water.pool,bed,wanted*ground/depth,wa*4),loss=jloss+ploss;
                if(loss<1e-9f)continue;float removed=Math.Min(energy,loss*LatentHeat*wp),keep=WMath.Sqrt(Math.Max(0,1-removed/energy));fire.fuel[i]*=keep;fire.heat[i]*=keep;
                water.evaporated+=loss/wa;ledger.evaporatedWorld+=loss;ledger.removedHeat+=removed;ledger.steamEnergy+=loss*LatentHeat*wp;ledger.contacts++;
                P2 vf=f.Velocity(fire.u[i],fire.v[i])*FireScene.PlaybackRate;
                float ju=Sample(water.jet,water.jet.qx,p),jv=Sample(water.jet,water.jet.qy,p),pu=Sample(water.pool,water.pool.qx,bed),pv=Sample(water.pool,water.pool.qy,bed);
                P2 vw=w.Velocity((ju+pu*2)/Math.Max(.001f,depth),(jv+pv*2)/Math.Max(.001f,depth));
                float gasMass=Math.Max(.00001f,fuel*fa*.08f),waterMass=Math.Max(.00001f,depth*fa),reduced=gasMass*waterMass/(gasMass+waterMass),drag=(1-WMath.Exp(-36*dt))*Math.Min(1,removed/(energy+.00001f)*2);
                P2 impulse=(vf-vw)*(reduced*drag),gasDelta=impulse*(-1/gasMass);P2 fs=f.Side;
                fire.u[i]+=(gasDelta.x*f.forward.x+gasDelta.y*f.forward.y)/(f.unit*FireScene.PlaybackRate);fire.v[i]+=(gasDelta.x*fs.x+gasDelta.y*fs.y)/(f.unit*FireScene.PlaybackRate);
                if(jet>0)Impulse(water.jet,p,impulse*(jet/depth),w,wa,1);if(ground>0)Impulse(water.pool,bed,impulse*(ground/depth),w,wa*4,2);
                int wi=(int)p.y*water.jet.w+(int)p.x;water.impact[wi]=Math.Max(water.impact[wi],Math.Min(1.7f,removed/(fa+.0001f)*3));
                // Reactions are aggregated in world space by the runtime. Every
                // puff is funded by removed water, never by a visual overlap alone.
                reactions.Add(new ThermalReaction{position=world,velocity=(vf*gasMass+vw*waterMass)*(1/(gasMass+waterMass)),water=loss,energy=removed,intensity=Math.Min(1,removed/(fa+.0001f))});
            }
            water.jet.Refresh();water.pool.Refresh();
        }
    }
}
