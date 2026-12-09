using System;

namespace NinjutsuSystem.Visuals215
{
    public sealed class WindLedger
    {public int fireContacts,waterContacts,absorbedCells;public double extinguished,movedWater,removedWind;public void Clear(){fireContacts=waterContacts=absorbedCells=0;extinguished=movedWater=removedWind=0;}}
    public static class WindExchange
    {
        static bool In(FlowSolver g,P2 p)=>p.x>=1&&p.y>=1&&p.x<g.w-2&&p.y<g.h-2&&!g.Blocked(p.x,p.y);
        static bool In(WaterLayer g,P2 p)=>p.x>=.5f&&p.y>=.5f&&p.x<g.w-.5f&&p.y<g.h-.5f&&!g.Blocked(p.x,p.y);
        static float Ratio(float a,float b)=>Math.Max(.05f,Math.Min(12,a/Math.Max(.001f,b)));
        public static void FireResistance(WindScene wind,FluidPose pose,FlowSolver fire,FluidPose fp,float windStrength,float fireStrength)
        {
            var g=wind.grid;
            for(int y=1;y<g.h-1;y++)for(int x=1;x<g.w-1;x++)
            {int i=y*g.w+x;if(g.solid[i])continue;P2 p=fp.Local(pose.World(x,y));if(!In(fire,p))continue;float d=fire.Sample(fire.fuel,p.x,p.y),heat=fire.Sample(fire.heat,p.x,p.y);if(d<.018f||heat<.025f)continue;float opposing=fireStrength*Math.Min(1.5f,d*heat);if(opposing>windStrength){g.waterOpacity[i]=Math.Max(g.waterOpacity[i],Math.Min(8,Ratio(opposing,windStrength))*.7f);g.hasWaterCooling=true;}}
        }
        public static void WaterResistance(WindScene wind,FluidPose pose,WaterScene water,FluidPose wp,float windStrength,float waterStrength)
        {
            var g=wind.grid;
            for(int y=1;y<g.h-1;y++)for(int x=1;x<g.w-1;x++)
            {int i=y*g.w+x;if(g.solid[i])continue;P2 p=wp.Local(pose.World(x,y));if(!In(water.jet,p))continue;float d=water.jet.Sample(water.jet.depth,p.x,p.y)+water.pool.Sample(water.pool.depth,p.x*.5f,p.y*.5f);if(d<.025f)continue;float opposing=waterStrength*Math.Min(1.5f,WMath.Sqrt(d));if(opposing>windStrength){g.waterOpacity[i]=Math.Max(g.waterOpacity[i],Math.Min(8,Ratio(opposing,windStrength))*.8f);g.hasWaterCooling=true;}}
        }
        static void Absorb(FlowSolver g,int i,float fraction,WindLedger ledger)
        {fraction=M.Clamp(fraction);float loss=g.fuel[i]*fraction;ledger.removedWind+=loss;ledger.absorbedCells++;g.fuel[i]-=loss;g.heat[i]*=1-fraction;g.u[i]*=1-fraction;g.v[i]*=1-fraction;}
        static float CoolCell(FlowSolver g,int i,float fraction)
        {if(g.solid[i])return 0;float loss=g.fuel[i]*fraction;g.fuel[i]-=loss;g.heat[i]*=1-fraction;return loss;}
        static float Cool(FlowSolver g,P2 p,float f)
        {int x=(int)p.x,y=(int)p.y,i=y*g.w+x;float fx=p.x-x,fy=p.y-y;return CoolCell(g,i,f*(1-fx)*(1-fy))+CoolCell(g,i+1,f*fx*(1-fy))+CoolCell(g,i+g.w,f*(1-fx)*fy)+CoolCell(g,i+g.w+1,f*fx*fy);}
        public static void Fire(WindScene wind,FluidPose pose,FlowSolver fire,FluidPose fp,float dt,float windStrength,float fireStrength,WindLedger ledger)
        {
            var g=wind.grid;float area=Math.Min(2,pose.unit*pose.unit/(fp.unit*fp.unit));
            for(int y=1;y<g.h-1;y++)for(int x=1;x<g.w-1;x++)
            {
                int i=y*g.w+x;float d=g.fuel[i];if(g.solid[i]||d<.018f)continue;P2 p=fp.Local(pose.World(x,y));if(!In(fire,p))continue;float f=fire.Sample(fire.fuel,p.x,p.y),h=fire.Sample(fire.heat,p.x,p.y);if(f<.018f||h<.025f)continue;
                float a=windStrength*Math.Min(1.5f,.35f+d),b=fireStrength*Math.Min(1.5f,f*h),ratio=Ratio(a,b);ledger.fireContacts++;
                if(ratio>1.02f){float loss=(1-WMath.Exp(-dt*28*ratio))*Math.Min(1,area);ledger.extinguished+=Cool(fire,p,loss);g.fuel[i]*=WMath.Exp(-dt*.8f/ratio);}
                else if(ratio<.98f)Absorb(g,i,1-WMath.Exp(-dt*36/ratio),ledger);
                else{ledger.extinguished+=Cool(fire,p,(1-WMath.Exp(-dt*14))*Math.Min(1,area));Absorb(g,i,1-WMath.Exp(-dt*14),ledger);}
            }
        }
        // Move a fraction to a reachable neighbouring cell. Depth and all
        // carried momentum are transferred together; blocked destinations keep
        // the original water, and no terrain/ocean water is touched.
        static float MoveWater(WaterLayer layer,P2 p,P2 desired,float fraction)
        {
            if(!In(layer,p))return 0;int x=(int)p.x,y=(int)p.y,i=y*layer.w+x;float depth=layer.depth[i];if(depth<.0001f)return 0;
            float amount=depth*Math.Min(.25f,fraction),speed=desired.Length;if(speed<.01f)return 0;P2 destination=layer.Trace(new P2(x+.5f,y+.5f),new P2(x+.5f,y+.5f)+desired.Unit*1.45f);
            int xx=(int)destination.x,yy=(int)destination.y;if(xx<0||yy<0||xx>=layer.w||yy>=layer.h||xx==x&&yy==y||layer.solid[yy*layer.w+xx])return 0;int j=yy*layer.w+xx;
            float keep=(depth-amount)/depth,qx=layer.qx[i]*(1-keep),qy=layer.qy[i]*(1-keep);layer.depth[i]-=amount;layer.qx[i]*=keep;layer.qy[i]*=keep;
            layer.depth[j]+=amount;layer.qx[j]+=qx;layer.qy[j]+=qy;layer.foam[i]=Math.Min(1,layer.foam[i]+fraction*.3f);layer.foam[j]=Math.Max(layer.foam[j],layer.foam[i]);return amount;
        }
        static float Push(WaterLayer layer,P2 p,P2 worldVelocity,FluidPose wp,float cellScale,float dt,float dominance,float area)
        {
            if(!In(layer,p))return 0;int i=(int)p.y*layer.w+(int)p.x;float d=layer.depth[i];if(d<=0)return 0;
            P2 side=wp.Side;float unit=wp.unit*cellScale;P2 local=new P2((worldVelocity.x*wp.forward.x+worldVelocity.y*wp.forward.y)/unit,(worldVelocity.x*side.x+worldVelocity.y*side.y)/unit);
            float speed=local.Length;if(speed>layer.limit*.7f)local=local*(layer.limit*.7f/speed);
            float blend=(1-WMath.Exp(-dt*12*Math.Min(4,dominance)))*Math.Min(1,area);
            layer.qx[i]+=(local.x*d-layer.qx[i])*blend;layer.qy[i]+=(local.y*d-layer.qy[i])*blend;
            return MoveWater(layer,p,local,dt*6*Math.Min(4,dominance)*Math.Min(1,area))*unit*unit;
        }
        public static void Water(WindScene wind,FluidPose pose,WaterScene water,FluidPose wp,float dt,float windStrength,float waterStrength,WindLedger ledger)
        {
            var g=wind.grid;float area=Math.Min(2,pose.unit*pose.unit/(wp.unit*wp.unit));
            for(int y=1;y<g.h-1;y++)for(int x=1;x<g.w-1;x++)
            {
                int i=y*g.w+x;float d=g.fuel[i];if(g.solid[i]||d<.018f)continue;P2 world=pose.World(x,y),p=wp.Local(world);if(!In(water.jet,p))continue;float depth=water.jet.Sample(water.jet.depth,p.x,p.y)+water.pool.Sample(water.pool.depth,p.x*.5f,p.y*.5f);if(depth<.025f)continue;
                float a=windStrength*Math.Min(1.5f,.35f+d),b=waterStrength*Math.Min(1.5f,WMath.Sqrt(depth)),ratio=Ratio(a,b);ledger.waterContacts++;
                if(ratio>1.02f){P2 velocity=pose.Velocity(g.u[i],g.v[i]);ledger.movedWater+=Push(water.jet,p,velocity,wp,1,dt,ratio,area)+Push(water.pool,p*.5f,velocity,wp,2,dt,ratio,area*.25f);int wi=(int)p.y*water.jet.w+(int)p.x;water.impact[wi]=Math.Max(water.impact[wi],Math.Min(1.4f,dt*12*ratio));g.fuel[i]*=WMath.Exp(-dt*.8f/ratio);}
                else Absorb(g,i,1-WMath.Exp(-dt*(ratio<.98f?36/ratio:14)),ledger);
            }
            water.jet.Refresh();water.pool.Refresh();
        }
    }
}
