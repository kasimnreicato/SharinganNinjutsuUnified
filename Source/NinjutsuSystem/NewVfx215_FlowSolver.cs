using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
#if RIMWORLD_1_7
using System.Threading.Tasks;
#endif

namespace NinjutsuSystem.Visuals215
{
    public enum FireKind { Ball, Phoenix, Sea, Destruction, Dragon, Jet }
    public struct FlowSource
    {
        public float x,y,r,fuel,heat,u,v,strength,detail;
        public bool orb,still;
    }
    // CPU local fluid field. All arrays and source buffers belong to one cast;
    // no global Rand state, Unity objects, map scanning, or gameplay damage here.
    public sealed class FlowSolver
    {
        public readonly int w,h,n;
        public float[] fuel,heat,u,v;
        float[] nf,nh,nu,nv,pressure,div,curl;readonly int[] distance;
        readonly float[] scalarFolds,rowPulse,rowWind,columnWind;readonly byte[] pressureCount,stencil225;readonly List<int> boundaryCells=new List<int>();readonly byte[] edgeBand;readonly float[] borderKeep=new float[11];bool anySolids;
        public readonly bool[] solid;
        public readonly float[] waterOpacity;public bool hasWaterCooling,airOnly;public P2 emitter;
        public readonly List<FlowSource> sources=new List<FlowSource>(160);
#if RIMWORLD_1_7
        readonly FlowPressure225 pressure225;
        readonly float[] columns225;
        readonly int workers225;readonly ParallelOptions options225;readonly Action<int> advectBlock225;bool scalarPhase225;float dt225,fuelDecay225,heatDecay225;
#endif
        public FlowSolver(int width,int height)
        {
            w=width;h=height;n=w*h;pressureCount=new byte[n];stencil225=new byte[n];
            fuel=new float[n];heat=new float[n];u=new float[n];v=new float[n];
            nf=new float[n];nh=new float[n];nu=new float[n];nv=new float[n];pressure=new float[n];div=new float[n];curl=new float[n];solid=new bool[n];waterOpacity=new float[n];distance=new int[n];scalarFolds=new float[n];rowPulse=new float[h];rowWind=new float[h];columnWind=new float[w];edgeBand=new byte[n];
#if RIMWORLD_1_7
            pressure225=new FlowPressure225(w,h);
            columns225=new float[w];for(int x=0;x<w;x++)columns225[x]=x;
            workers225=Math.Min(4,Math.Max(1,Environment.ProcessorCount/2));options225=new ParallelOptions{MaxDegreeOfParallelism=workers225,TaskScheduler=TaskScheduler.Default};advectBlock225=AdvectionBlock225;
#endif
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)edgeBand[y*w+x]=(byte)Math.Min(10,Math.Min(Math.Min(x,w-1-x),Math.Min(y,h-1-y)));SolidsChanged();
        }
        public void SolidsChanged()
        {
            anySolids=false;boundaryCells.Clear();for(int i=0;i<n;i++){distance[i]=solid[i]?0:10000;anySolids|=solid[i];}
            for(int y=0;y<h-1;y++)for(int x=0;x<w-1;x++){int i=y*w+x;stencil225[i]=(byte)((solid[i]?0:1)|(solid[i+1]?0:2)|(solid[i+w]?0:4)|(solid[i+w+1]?0:8));}
            for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++)
            {
                int i=y*w+x;pressureCount[i]=(byte)((solid[i-1]?0:1)+(solid[i+1]?0:1)+(solid[i-w]?0:1)+(solid[i+w]?0:1));
                if(solid[i]||solid[i-1]||solid[i+1]||solid[i-w]||solid[i+w])boundaryCells.Add(i);
            }
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){int i=y*w+x;if(x>0)distance[i]=Math.Min(distance[i],distance[i-1]+1);if(y>0)distance[i]=Math.Min(distance[i],distance[i-w]+1);}
            for(int y=h-1;y>=0;y--)for(int x=w-1;x>=0;x--){int i=y*w+x;if(x<w-1)distance[i]=Math.Min(distance[i],distance[i+1]+1);if(y<h-1)distance[i]=Math.Min(distance[i],distance[i+w]+1);}
#if RIMWORLD_1_7
            pressure225.Topology(solid,pressureCount);
#endif
        }
        public float Sample(float[] a,float x,float y)
        {
            // Outside a local field is open air, never a repeated/clamped edge.
            if(x<0||y<0||x>w-1||y>h-1)return 0;
            x=Math.Max(.001f,Math.Min(w-1.001f,x));y=Math.Max(.001f,Math.Min(h-1.001f,y));
            int ix=(int)x,iy=(int)y,i=iy*w+ix;float fx=x-ix,fy=y-iy;
            float a0=(1-fx)*(1-fy)*(solid[i]?0:1),a1=fx*(1-fy)*(solid[i+1]?0:1),a2=(1-fx)*fy*(solid[i+w]?0:1),a3=fx*fy*(solid[i+w+1]?0:1),sum=a0+a1+a2+a3;
            return sum>.0001f?(a0*a[i]+a1*a[i+1]+a2*a[i+w]+a3*a[i+w+1])/sum:0;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SamplePair(float[] a,float[] b,float x,float y,out float av,out float bv)
        {
            if(x<0||y<0||x>w-1||y>h-1){av=bv=0;return;}
            x=Math.Max(.001f,Math.Min(w-1.001f,x));y=Math.Max(.001f,Math.Min(h-1.001f,y));
            int ix=(int)x,iy=(int)y,i=iy*w+ix;float fx=x-ix,fy=y-iy;
            int mask=stencil225[i];
            float a0=(mask&1)!=0?(1-fx)*(1-fy):0,a1=(mask&2)!=0?fx*(1-fy):0,a2=(mask&4)!=0?(1-fx)*fy:0,a3=(mask&8)!=0?fx*fy:0,sum=a0+a1+a2+a3;
            if(sum<=.0001f){av=bv=0;return;}
            av=(a0*a[i]+a1*a[i+1]+a2*a[i+w]+a3*a[i+w+1])/sum;
            bv=(a0*b[i]+a1*b[i+1]+a2*b[i+w]+a3*b[i+w+1])/sum;
        }
        public bool Blocked(float x,float y)
        {
            if(!anySolids)return false;
            int xx=(int)Math.Floor(x+.5f),yy=(int)Math.Floor(y+.5f);
            return xx>=0&&yy>=0&&xx<w&&yy<h&&solid[yy*w+xx];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public P2 Trace(P2 a,P2 b,float radius=0)
        {
            if(!anySolids)return b;
            return TraceSolids225(a,b,radius);
        }
        P2 TraceSolids225(P2 a,P2 b,float radius)
        {
            P2 delta=b-a;float length=delta.Length;
            int ix=(int)Math.Floor(a.x+.5f),iy=(int)Math.Floor(a.y+.5f);
            if(ix>=0&&iy>=0&&ix<w&&iy<h&&b.x>radius+.5f&&b.y>radius+.5f&&b.x<w-1.5f-radius&&b.y<h-1.5f-radius&&distance[iy*w+ix]>(length+radius)*1.5f+2)return b;
            int count=Math.Max(1,(int)Math.Ceiling(length*2));P2 last=a;
            for(int k=1;k<=count;k++)
            {
                P2 p=a+delta*(k/(float)count);
                bool hit=Blocked(p.x,p.y);
                if(radius>0)for(int j=0;j<8&&!hit;j++){P2 q=p+M.Polar(j*M.TAU/8,radius);hit=Blocked(q.x,q.y);}
                if(hit)return last;last=p;
            }
            return b;
        }
        public bool Clear(P2 a,P2 b)=> (Trace(a,b)-b).Length<.01f;
        internal bool HasSolids=>anySolids;
        public void ResetCooling(){if(hasWaterCooling)Array.Clear(waterOpacity,0,n);hasWaterCooling=false;}
        public float Transmission(P2 target)
        {
            if(!hasWaterCooling)return 1;P2 d=target-emitter;float length=d.Length;if(length<.1f)return 1;int steps=Math.Max(1,(int)Math.Ceiling(length*1.4f));float optical=0,ds=length/steps;
            for(int k=0;k<steps;k++){P2 p=emitter+d*((k+.5f)/steps);optical+=Sample(waterOpacity,p.x,p.y)*ds;if(optical>10)return 0;}return (float)Math.Exp(-optical);
        }
        void Boundaries()
        {
            foreach(int i in boundaryCells)
            {
                if(solid[i]){u[i]=v[i]=fuel[i]=heat[i]=0;continue;}
                if((solid[i-1]&&u[i]<0)||(solid[i+1]&&u[i]>0))u[i]=0;
                if((solid[i-w]&&v[i]<0)||(solid[i+w]&&v[i]>0))v[i]=0;
            }
            // Open pressure boundaries: keep outward momentum in ghost cells.
            // Only actual solid cells enforce zero normal velocity.
            for(int y=1;y<h-1;y++)
            {
                int l=y*w,r=l+w-1;u[l]=Math.Min(0,u[l+1]);v[l]=v[l+1];u[r]=Math.Max(0,u[r-1]);v[r]=v[r-1];
                if(solid[l])u[l]=v[l]=0;if(solid[r])u[r]=v[r]=0;
            }
            for(int x=0;x<w;x++)
            {
                int b=(h-1)*w+x;u[x]=u[x+w];v[x]=Math.Min(0,v[x+w]);u[b]=u[b-w];v[b]=Math.Max(0,v[b-w]);
                if(solid[x])u[x]=v[x]=0;if(solid[b])u[b]=v[b]=0;
            }
        }
        public void Step(float dt,float time,int seed)
        {
            // These terms depend only on the cell/row and this substep, not on
            // the dozens of overlapping mouth-fed sources covering each cell.
            float phase=M.Hash(seed)*12,decayFuel=(float)Math.Exp(-dt*(airOnly?.82f:.35f)),decayHeat=(float)Math.Exp(-dt*.38f);bool details=false;
            foreach(var source in sources)if(source.detail!=0){details=true;break;}
            for(int e=0;e<=10;e++)borderKeep[e]=(float)Math.Exp(-dt*7*Math.Pow(Math.Max(0,1-e/10f),2));
            for(int x=0;x<w;x++)columnWind[x]=M.Sin(x*.095f-time*.8f+phase)*dt;
            bool foldsReady225=false;
#if RIMWORLD_1_7
            if(details)foldsReady225=SourceKernel225.Folds(scalarFolds,columns225,w,h,time);
#endif
            for(int y=0;y<h;y++)
            {
                rowWind[y]=M.Sin(y*.13f+time*.63f+phase)*dt;rowPulse[y]=.93f+.07f*M.Sin(time*19+y*1.4f);
                if(details&&!foldsReady225){float a=M.Sin(y*.43f+time*2.1f)*1.5f,b=M.Sin(y*.71f+time*3.8f);for(int x=0;x<w;x++)scalarFolds[y*w+x]=M.Sin(x*.67f-time*8.5f+a)*b;}
            }
            if(hasWaterCooling)for(int k=0;k<sources.Count;k++){var s=sources[k];float transmission=Transmission(new P2(s.x,s.y));s.fuel*=transmission;s.heat*=WMath.Sqrt(transmission);s.strength*=transmission;sources[k]=s;}
            Boundaries();
            Advect225(false,dt,decayFuel,decayHeat);
            Swap(ref u,ref nu);Swap(ref v,ref nv);
            for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++){int i=y*w+x;curl[i]=.5f*(v[i+1]-v[i-1]-u[i+w]+u[i-w]);}
            for(int y=2;y<h-2;y++)for(int x=2;x<w-2;x++)
            {
                int i=y*w+x;if(solid[i])continue;float gx=Math.Abs(curl[i+1])-Math.Abs(curl[i-1]),gy=Math.Abs(curl[i+w])-Math.Abs(curl[i-w]),norm=(float)Math.Sqrt(gx*gx+gy*gy)+.0001f;
                float f=Math.Max(-75,Math.Min(75,curl[i]*3.8f));u[i]+=gy/norm*f*dt;v[i]-=gx/norm*f*dt;
                u[i]+=rowWind[y];v[i]+=columnWind[x];
            }
            foreach(var s in sources)if(!s.still)DepositVelocity(s,dt,time);
            Boundaries();Array.Clear(pressure,0,n);
            for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++){int i=y*w+x;div[i]=solid[i]?0:-.5f*((solid[i+1]?0:u[i+1])-(solid[i-1]?0:u[i-1])+(solid[i+w]?0:v[i+w])-(solid[i-w]?0:v[i-w]));}
#if RIMWORLD_1_7
            if(!pressure225.Solve(pressure,div,pressureCount))
#endif
            for(int sweep=0;sweep<8;sweep++)for(int color=0;color<2;color++)for(int y=1;y<h-1;y++)for(int x=1+((y+color)&1);x<w-1;x+=2)
            {
                int i=y*w+x;if(solid[i])continue;int count=pressureCount[i];
                // Solid pressure entries stay zero after the per-step clear.
                if(count>0){float rhs=div[i]+pressure[i-1]+pressure[i+1]+pressure[i+w]+pressure[i-w];pressure[i]+=((count==4?rhs*.25f:rhs/count)-pressure[i])*1.5f;}
            }
            for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++)
            {
                int i=y*w+x;if(solid[i])continue;
                u[i]-=.5f*((solid[i+1]?pressure[i]:pressure[i+1])-(solid[i-1]?pressure[i]:pressure[i-1]));
                v[i]-=.5f*((solid[i+w]?pressure[i]:pressure[i+w])-(solid[i-w]?pressure[i]:pressure[i-w]));
                float speed=(float)Math.Sqrt(u[i]*u[i]+v[i]*v[i]),limit=airOnly?250:150;if(speed>limit){u[i]*=limit/speed;v[i]*=limit/speed;}
            }
            Boundaries();
            Advect225(true,dt,decayFuel,decayHeat);
            foreach(var s in sources)DepositScalars(s,time);
            if(airOnly&&hasWaterCooling)for(int i=0;i<n;i++)if(waterOpacity[i]>0){float keep=(float)Math.Exp(-waterOpacity[i]*dt*35);nf[i]*=keep;u[i]*=keep;v[i]*=keep;}
            Swap(ref fuel,ref nf);Swap(ref heat,ref nh);
        }
        void Advect225(bool scalar,float dt,float decayFuel,float decayHeat)
        {
#if RIMWORLD_1_7
            if(workers225>1&&n>=12000){scalarPhase225=scalar;dt225=dt;fuelDecay225=decayFuel;heatDecay225=decayHeat;Parallel.For(0,workers225,options225,advectBlock225);return;}
#endif
            if(scalar)ScalarRows225(1,h-1,dt,decayFuel,decayHeat);else VelocityRows225(1,h-1,dt);
        }
#if RIMWORLD_1_7
        void AdvectionBlock225(int block)
        {
            int first=1+(h-2)*block/workers225,last=1+(h-2)*(block+1)/workers225;
            if(scalarPhase225)ScalarRows225(first,last,dt225,fuelDecay225,heatDecay225);else VelocityRows225(first,last,dt225);
        }
#endif
        void VelocityRows225(int first,int last,float dt)
        {
            for(int y=first;y<last;y++)for(int x=1;x<w-1;x++)
            {
                int i=y*w+x;if(solid[i]){nu[i]=nv[i]=0;continue;}
                float mx=x-u[i]*dt*.5f,my=y-v[i]*dt*.5f;SamplePair(u,v,mx,my,out float midpointU,out float midpointV);
                P2 p=Trace(new P2(x,y),new P2(x-midpointU*dt,y-midpointV*dt));SamplePair(u,v,p.x,p.y,out nu[i],out nv[i]);nu[i]*=.998f;nv[i]*=.998f;
            }
        }
        void ScalarRows225(int first,int last,float dt,float decayFuel,float decayHeat)
        {
            for(int y=first;y<last;y++)for(int x=1;x<w-1;x++)
            {
                int i=y*w+x;if(solid[i]){nf[i]=nh[i]=0;continue;}
                float mx=x-u[i]*dt*.5f,my=y-v[i]*dt*.5f;SamplePair(u,v,mx,my,out float midpointU,out float midpointV);P2 p=Trace(new P2(x,y),new P2(x-midpointU*dt,y-midpointV*dt));
                SamplePair(fuel,heat,p.x,p.y,out float f,out float ht);f*=decayFuel;ht*=decayHeat;float burn=airOnly?0:Math.Min(f,Math.Max(0,ht)*dt*.3f);
                float sponge=borderKeep[edgeBand[i]];nf[i]=Math.Max(0,f-burn)*sponge;nh[i]=Math.Min(1.7f,ht+burn*.8f)*sponge;
            }
        }
        void DepositVelocity(FlowSource s,float dt,float time)
        {
            if(Blocked(s.x,s.y)||s.r<=0)return;
            bool clearPatch=PatchIsClear(s);
#if RIMWORLD_1_7
            if(clearPatch&&SourceKernel225.Velocity(s,dt,time,w,h,columns225,u,v))return;
#endif
            for(int y=Math.Max(1,(int)(s.y-s.r*2));y<Math.Min(h-1,s.y+s.r*2);y++)
            {
                float dy=(y-s.y)/s.r,targetV=s.v+M.Sin(dy*2+time*11)*2;
                for(int x=Math.Max(1,(int)(s.x-s.r*2));x<Math.Min(w-1,s.x+s.r*2);x++)
                {
                    int i=y*w+x;if(solid[i]||!clearPatch&&!Clear(new P2(s.x,s.y),new P2(x,y)))continue;
                    float dx=(x-s.x)/s.r,g=(float)Math.Exp(-dx*dx-dy*dy),blend=1-(float)Math.Exp(-dt*s.strength*g);
                    u[i]+=(s.u-u[i])*blend;v[i]+=(targetV-v[i])*blend;
                }
            }
        }
        bool PatchIsClear(FlowSource s){if(!anySolids)return true;int x=(int)Math.Floor(s.x+.5f),y=(int)Math.Floor(s.y+.5f);return x>=0&&y>=0&&x<w&&y<h&&distance[y*w+x]>4*s.r+3;}
        void DepositScalars(FlowSource s,float time)
        {
            if(Blocked(s.x,s.y)||s.r<=0)return;
            bool clearPatch=PatchIsClear(s);
#if RIMWORLD_1_7
            if(clearPatch&&SourceKernel225.Scalars(s,w,h,columns225,scalarFolds,rowPulse,nf,nh))return;
#endif
            for(int y=Math.Max(1,(int)(s.y-s.r*2));y<Math.Min(h-1,s.y+s.r*2);y++)for(int x=Math.Max(1,(int)(s.x-s.r*2));x<Math.Min(w-1,s.x+s.r*2);x++)
            {
                int i=y*w+x;if(solid[i]||!clearPatch&&!Clear(new P2(s.x,s.y),new P2(x,y)))continue;
                float dx=(x-s.x)/s.r,dy=(y-s.y)/s.r,rr=dx*dx+dy*dy;
                // Fold the fuel, so visible tongues and hot contact agree.
                float folds=scalarFolds[i];
                float contour=1+s.detail*folds*.28f,g=(float)Math.Exp(s.orb?-rr*rr*.7f/contour:-rr/contour);
                g*=1-s.detail*(.28f+.22f*folds);
                nf[i]=Math.Max(nf[i],g*s.fuel*rowPulse[y]);nh[i]=Math.Max(nh[i],g*s.heat);
            }
        }
        static void Swap(ref float[] a,ref float[] b){float[] c=a;a=b;b=c;}
        public void Clear(){foreach(var a in new[]{fuel,heat,u,v,nf,nh,nu,nv,pressure,div,curl})Array.Clear(a,0,n);sources.Clear();}
    }
    public sealed class FireScene
    {
        public const float PlaybackRate=.9f;
        public readonly FlowSolver grid;public readonly FireKind kind;public readonly int level,seed;
        public readonly float scale,sx,sy,tx;readonly int detailWidth;float ballStop=-1,sourceFade=1;public float time,arrival;public int impacts;
        private P2 ballFront,repelVelocity;
        internal float ballSize = 1.44f;
        internal float dragonHeadSize=1f;
        private readonly bool extendedFireOutlet;
        private const float FireOverrun=1.39f;
        private float ballRadius,repelledAt,repelImpact=-1f,emissionPausedUntil;
        private bool ballAirborne,ballRepelled;
        internal bool CanRepelBall=>kind==FireKind.Ball&&ballAirborne&&!ballRepelled&&!external&&
            grid.Sample(grid.fuel,ballFront.x,ballFront.y)>.015f;
        internal bool BallRepelled=>ballRepelled;
        internal P2 BallFront=>ballFront;
        internal float BallRadius=>ballRadius;
        internal void RepelEmission()=>emissionPausedUntil=Math.Max(emissionPausedUntil,time+.32f);
        internal void RepelBall(P2 velocity)
        {
            ballRepelled=true;
            repelledAt=time;
            repelVelocity=velocity;
        }
        public bool external;public readonly List<FlowSource> heads=new List<FlowSource>();
        public struct ImpactCue {public P2 point;public float at,r,power;}
        public readonly List<ImpactCue> hits=new List<ImpactCue>();
        public FireScene(FireKind kind,int level,int seed,int width=112,int height=64)
            : this(kind,level,seed,width,height,0) { }
        internal FireScene(FireKind kind,int level,int seed,int width,int height,int outletPadding)
        {
            this.kind=kind;
            this.level=Math.Max(1,Math.Min(8,level));
            this.seed=seed;
            scale=.70f+.15f*(this.level-1);
            detailWidth=width;
            extendedFireOutlet=outletPadding>0&&kind!=FireKind.Ball;
            int rows=height+(extendedFireOutlet&&kind==FireKind.Sea?32:0);
            int columns=width+(kind==FireKind.Ball?64:32)+(extendedFireOutlet?outletPadding:0);
            grid=new FlowSolver(columns,rows);
            sx=8;
            sy=rows*.5f;
            tx=width-15;
            grid.emitter=new P2(sx,sy);
        }
        public static float Size(int level)=>.70f+.15f*(Math.Max(1,Math.Min(8,level))-1);
        void Add(P2 p,float r,float power,float vx,float vy,float strength=60,bool orb=false,float detail=0)
        {grid.sources.Add(new FlowSource{x=p.x,y=p.y,r=r,fuel=power*sourceFade,heat=.95f,u=vx,v=vy,strength=strength,orb=orb,detail=detail});}
        static float Grow(float progress)
        {float p=Math.Max(0,Math.Min(1,progress));return p*p*(3-2*p);}
        P2 Line(float p)=>new P2(sx+(tx-sx)*p,sy);
        P2 Curve(float p,float bend,float end)
        {float q=1-p;return new P2(sx+(tx-sx)*p,sy+2*q*p*bend+p*p*end);}
        P2 Dragon(float p,int lane)=>new P2(sx+(tx-sx)*p,sy+3*p*(1-p)*lane*(detailWidth*64f/112)*.43f*scale);
        float Stop(Func<float,P2> path,float radius,float limit=1)
        {
            if(!grid.HasSolids)return limit;
            P2 last=path(0);
            int steps=(int)UnityEngine.Mathf.Round(limit*100);
            for(int k=1;k<=steps;k++)
            {
                P2 next=path(k*.01f),end=grid.Trace(last,next,radius);
                if((end-next).Length>.01f)return (k-1)*.01f;
                last=next;
            }
            return limit;
        }

        private float FlameRunout(float progress,float variation)
        {
            return extendedFireOutlet?1-WMath.Smooth(.95f+variation*.18f,1.32f+variation,progress):1;
        }
        void Burst(P2 p,float age,float radius,float power)
        {
            if(age<0||age>.7f)return;impacts++;
            if(age>.35f)return;float fade=(float)Math.Exp(-age*7);Add(p,radius*(.3f+age*2),power*fade,0,0,10);
            for(int k=0;k<7;k++){P2 dir=M.Polar(k*M.TAU/7,1),q=p+dir*(age*radius*1.8f);if(grid.Clear(p,q))Add(q,radius*.23f,power*.6f*fade,dir.x*50,dir.y*50,20);}
        }
        void AirFade(float age,float dt)
        {
            if(age<0)return;
            // Reaching an empty aim point is NOT an impact. Add no fuel and no
            // radial velocity; transport the remaining flame with inertia,
            // aerodynamic drag, cooling and fuel exhaustion.
            float fuel=(float)Math.Exp(-dt*(.65f+age*.4f)),cool=(float)Math.Exp(-dt*.35f);
            for(int i=0;i<grid.n;i++)
            {
                if(grid.fuel[i]<.001f&&grid.heat[i]<.001f)continue;
                grid.fuel[i]*=fuel;grid.heat[i]*=cool;
            }
        }
        void CarryFreeOrb(P2 velocity,float phase)
        {
            // A free flame is a transported scalar, not a solid piston driving
            // into stationary air. Keep its carrier flow coherent across the
            // core and surrounding air; pressure still resolves actual walls.
            for(int y=0;y<grid.h;y++)for(int x=0;x<grid.w;x++)
            {
                int i=y*grid.w+x;if(grid.solid[i])continue;
                // Divergence-free eddies roll the edge without compressing the
                // transported flame into a plate.
                float a=x*.23f-time*2.8f+phase,b=(y-sy)*.23f+M.Sin(time*1.7f+phase);
                grid.u[i]=velocity.x+M.Sin(a)*M.Cos(b)*5;
                grid.v[i]=velocity.y-M.Cos(a)*M.Sin(b)*5;
            }
        }
        P2? Ribbon(float front,float rscale,float phase,float wide,float power,float speed)
        {
            float headX=sx+(tx-sx)*front;
            Add(new P2(sx,sy),.45f*rscale,1.1f,speed*1.35f,0,80,false,.8f);
            int count=Math.Max(1,(int)Math.Ceiling((headX-sx)/2.4f));
            P2 origin=new(sx,sy);
            for(int k=1;k<=count;k++)
            {
                float q=k/(float)count,p=front*q,x=sx+(headX-sx)*q;
                P2 point=new(x,sy+M.Sin(p*11-time*5+phase)*.65f*rscale*Grow(p*2));
                P2 reached=grid.Trace(origin,point);
                if((reached-point).Length>.01f)return reached;
                float width=(.45f+Grow(p*1.6f)*wide)*rscale;
                float tip=FlameRunout(p,M.Sin(time*5+phase)*.03f);
                float arrival=extendedFireOutlet?WMath.Smooth(0,.075f,front-p):1;
                Add(point,width,power*tip*arrival,speed*(1.18f-q*.18f),
                    M.Sin(p*8-time*3+phase)*5*Grow(p*2),45*tip,false,.9f);
            }
            return null;
        }
        void BallBreath(float front,float radius,float rscale,float phase,float speed)
        {
            // A narrow continuous mouth-fed stream builds one advancing bulb.
            Ribbon(front,rscale,phase,1.6f,.8f,speed);
            P2 head=new P2(sx+(tx-sx)*front,sy);
            Add(head,radius,.95f,speed,0,55,true,.85f);
            for(int k=-1;k<=1;k+=2)
            {
                P2 lobe=head+new P2(-radius*.28f,k*radius*.48f+M.Sin(time*5+phase+k)*radius*.14f);
                if(grid.Clear(head,lobe))Add(lobe,radius*.60f,.66f,speed,k*6,30,true,1);
            }
        }
        void SeaBreath(float front,float rscale,float phase)
        {
            Add(new P2(sx,sy),.45f*rscale,1.1f,96,0,90,false,.9f);
            // Feed only the reached part of a widening mouth-fed fan.
            const int steps=30;
            int samples=extendedFireOutlet?(int)UnityEngine.Mathf.Ceil(steps*FireOverrun):steps;
            for(int k=1;k<=samples;k++)
            {
                float p=k/(float)steps;
                if(p>front+.05f)break;
                float x=sx+(tx-sx)*p;
                float cone=Math.Min(1,p);
                float half=(1.5f+(tx-sx)*cone*.30f*scale)*cone+Math.Max(0,p-1)*5*scale;
                const int lanes=7;
                for(int lane=0;lane<lanes;lane++)
                {
                    float side=lane/(float)(lanes-1)*2-1;
                    // A fixed set of streamlines avoids the old 1 -> 3 -> 7
                    // switch, whose new outer sources produced a shoulder.
                    // Their supply opens continuously outwards from the nozzle.
                    float opening=side==0?1:Grow(p*2.2f+.35f-Math.Abs(side)*.35f);
                    float wave=M.Sin(time*4.2f+phase+lane*1.67f);
                    float variation=.06f*wave-.075f*Math.Abs(side);
                    float laneFront=front-Math.Abs(side)*.055f+(extendedFireOutlet?.03f*wave:0);
                    float arrival=extendedFireOutlet?WMath.Smooth(0,.12f,laneFront-p):(p<=laneFront?1:0);
                    float envelope=FlameRunout(p,variation)*opening*arrival;
                    if(envelope<.002f)continue;
                    P2 point=new(x,sy+side*half+M.Sin(p*15-time*3.5f+phase+lane*1.7f)*1.7f*rscale*p);
                    if(!grid.Clear(new P2(sx,sy),point))continue;
                    Add(point,(.45f+Grow(p*1.5f)*3.55f)*rscale,.78f*envelope,
                        88+M.Sin(p*13-time*4+lane)*7,side*(7+cone*14)*scale,28,false,1);
                }
            }
        }
        private void EmitDragonHead(P2 tip,P2 forward,float progress,float stop,float radiusScale,float phase)
        {
            float shape=WMath.Smooth(.17f,.66f,progress);
            float power=shape*FlameRunout(progress,0)*(1-WMath.Smooth(stop-.075f,stop,progress));
            if(power<.002f||grid.Blocked(tip.x,tip.y))return;

            // A wide curl at the tip feeds a longer upper flame and a
            // shorter lower flame. The same flow field carries their fuel.
            float reach=(2.8f+4.3f*shape)*radiusScale*dragonHeadSize;
            float bend=M.Sin(time*9+phase)*.075f;
            P2 side=new(-forward.y,forward.x);
            P2 motion=forward*76;
            void Lobe(float ahead,float across,float radius,float fuel,float flare)
            {
                P2 wanted=tip+forward*(reach*ahead)+side*(reach*(across+bend));
                P2 position=grid.Trace(tip,wanted);
                P2 velocity=motion+side*flare;
                Add(position,reach*radius,power*fuel,velocity.x,velocity.y,17,false,1.12f);
            }
            Lobe(-.30f,-.10f,.46f,.72f,-5);
            Lobe(.27f,-.22f,.33f,.69f,-13);
            Lobe(.70f,-.25f,.23f,.62f,-10);
            Lobe(.48f,.36f,.20f,.51f,17);
        }

        void CoolOutlet(float dt,float phase)
        {
            // Enough open-air runout for the fuel to cool before the mesh edge.
            // Dissipate the transported scalars, not just a rendering alpha
            // rectangle: damage and ignition end with the same visible flame.
            for(int y=1;y<grid.h-1;y++)for(int x=(int)tx+4;x<grid.w-1;x++)
            {
                int i=y*grid.w+x;if(grid.fuel[i]<.001f&&grid.heat[i]<.001f)continue;
                // Edge mixing burns the outer sheath first. Curl-dependent
                // entrainment leaves staggered tongues, never a uniform alpha
                // plane across the whole stream at the nominal range.
                if(extendedFireOutlet)
                {
                    float stagger=M.Sin(y*.25f-time*2.5f+phase)*6+M.Sin(y*.59f+time*1.7f-phase)*4;
                    float runout=WMath.Smooth(tx+12+stagger,tx+60+stagger,x);
                    grid.fuel[i]*=WMath.Exp(-dt*runout*runout*13);
                    grid.heat[i]*=WMath.Exp(-dt*runout*runout*6);
                    continue;
                }
                float feather=Grow((x-tx-4)/16f);
                float eddies=M.Sin(y*.38f-time*2.1f+phase)*4+M.Sin(y*.71f+time*1.3f-phase)*3;
                float travel=Math.Max(0,x-tx-8+feather*(Math.Abs(y-sy)*.9f+eddies));
                grid.fuel[i]*=(float)Math.Exp(-dt*travel*travel*.12f);
                grid.heat[i]*=(float)Math.Exp(-dt*travel*travel*.035f);
            }
            // High-level wide fire seas can also reach a lateral edge. Cool
            // those outer eddies gradually rather than trimming a bright fan.
            for(int y=1;y<grid.h-1;y++)
            {
                float edge=Math.Min(y,grid.h-1-y),rim=Math.Max(0,16-edge);
                if(rim<=0)continue;float fuel=(float)Math.Exp(-dt*rim*rim*.6f),heat=(float)Math.Exp(-dt*rim*rim*.2f);
                for(int x=1;x<grid.w-1;x++){int i=y*grid.w+x;grid.fuel[i]*=fuel;grid.heat[i]*=heat;}
            }
        }
        public void Step(float dt)
        {
            dt*=PlaybackRate;
            time+=dt;float t=time,phase=M.Hash(seed)*9;grid.sources.Clear();impacts=0;sourceFade=1;
            if(kind==FireKind.Sea||kind==FireKind.Jet||kind==FireKind.Destruction)sourceFade=1-Grow((t-3.55f)/.55f);
            float rscale=scale*detailWidth/112f,flight=1.4f,launch=.9f;
            float far=extendedFireOutlet?FireOverrun:1;
            if(ballRepelled)
            {
                if(repelImpact<0f)
                {
                    P2 velocity=repelVelocity*(float)Math.Exp(-(t-repelledAt)*1.3f);
                    P2 next=ballFront+velocity*dt;
                    ballFront=grid.Trace(ballFront,next,ballRadius*.55f);
                    if((ballFront-next).Length>.04f)repelImpact=t;
                    else CarryFreeOrb(velocity,phase);
                }
                if(repelImpact>=0f)Burst(ballFront,t-repelImpact,ballRadius*1.35f,1f);
                else AirFade(t-repelledAt,dt);
            }
            else if(external)
            {
                foreach(var head in heads)grid.sources.Add(head);
                for(int k=hits.Count-1;k>=0;k--){var hit=hits[k];if(t-hit.at>.75f){hits.RemoveAt(k);continue;}Burst(hit.point,t-hit.at,hit.r,hit.power);}
            }
            else if(t<launch){if(t>.65f)Add(new P2(sx,sy),(.2f+(t-.65f)*.8f)*rscale,.65f,2,0,8);}
            else if(kind==FireKind.Ball)
            {
                float radius=5.1f*rscale*ballSize,end=ballStop>=0?ballStop:Stop(Line,radius*.8f),p=(t-launch)/flight;arrival=launch+flight*end;
                ballRadius=radius*(.10f+.90f*Grow(p*1.5f));
                if(p<end)
                {
                    ballFront=Line(p);
                    ballAirborne=true;
                    BallBreath(p,ballRadius,rscale,phase,(tx-sx)/flight);
                }
                else {ballStop=end;ballAirborne=end>=.999f;}
                if(end<.999f)Burst(Line(end),t-arrival,10*rscale*(.72f+.28f*ballSize),1.25f);
                else
                {
                    float speed=(tx-sx)/flight*(float)Math.Exp(-Math.Max(0,t-arrival)*1.55f);
                    if(p>=end)ballFront=new P2(Math.Max(ballFront.x,tx)+speed*dt,sy);
                    CarryFreeOrb(new P2(speed,0f),phase);
                }
            }
            else if(kind==FireKind.Phoenix)
            {
                float[] offsets={-13,7,0,14,-7,-11,10};
                for(int k=0;k<7;k++)
                {
                    float bend=offsets[k]*scale,endOffset=offsets[k]*.65f*scale,delay=launch+k*.15f,radius=1.9f*rscale;
                    Func<float,P2> path=p=>Curve(p,bend*2,endOffset);float stop=Stop(path,radius*.75f,far),p1=(t-delay)/flight;
                    if(p1>=0&&p1<stop)
                    {
                        P2 a=path(p1),b=path(p1+.005f);float growth=.16f+.84f*Grow(p1*2.5f);
                        Add(a,radius*growth,1.1f*FlameRunout(p1,k*.013f-.04f),(b.x-a.x)/(.005f*flight),(b.y-a.y)/(.005f*flight),80,false,.85f);
                        if(p1<.22f)
                        {
                            Add(new P2(sx,sy),.42f*rscale,1.0f,90,0,80,false,.8f);
                            for(float p=0;p<p1;p+=.025f){P2 q=path(p);if(grid.Clear(new P2(sx,sy),q))Add(q,(.35f+p*2)*rscale,.65f,75,0,30,false,1);}
                        }
                    }
                    if(!extendedFireOutlet||stop<far)Burst(path(stop),t-delay-flight*stop,3.6f*rscale,.9f);
                }
            }
            else if(kind==FireKind.Dragon)
            {
                float front=Math.Min(far,(t-launch)/1.7f),tail=Math.Max(0,(t-3.8f)/1.7f);
                for(int lane=-1;lane<=1;lane++)
                {
                    int l=lane;
                    P2 Path(float p)
                    {
                        if(p<=1)return Dragon(p,l);
                        P2 at=Dragon(1,l);
                        return at+new P2((p-1)*(tx-sx),0);
                    }
                    P2 FlamePath(float p)
                    {
                        P2 at=Path(p);
                        at.y+=M.Sin(p*M.PI)*M.Sin(p*18-t*5+phase+l)*1.7f;
                        return at;
                    }

                    float stop=Stop(Path,1.2f*rscale,far);
                    if(front>tail&&front<stop)
                        EmitDragonHead(FlamePath(front),(FlamePath(front)-FlamePath(front-.009f)).Unit,
                            front,stop,rscale,phase+lane);

                    for(float p=tail;p<=Math.Min(front,stop);p+=1/52f)
                    {
                        P2 a=Path(p),b=Path(p+.01f),q=FlamePath(p);
                        if(grid.Clear(a,q))
                            Add(q,(.42f+Grow(p*2)*2.25f)*rscale,.72f*FlameRunout(p,l*.025f)*(tail>0?Grow((p-tail)*12):1),
                                (b.x-a.x)/.017f,(b.y-a.y)/.017f,22,false,1);
                    }
                    float age=t-launch-1.7f*stop;
                    if(age>0&&t<4.8f&&(!extendedFireOutlet||stop<far))Burst(Path(stop),age%.45f,4*rscale,.6f);
                }
            }
            else if(t<4.1f)
            {
                float speed=kind==FireKind.Destruction?118:90;
                if(kind==FireKind.Sea)
                {
                    SeaBreath(Math.Min(far,(t-launch)/1.8f),rscale,phase);
                }
                else
                {
                    float front=Math.Min(far,(t-launch)/(kind==FireKind.Destruction?1.4f:1.7f));
                    P2? wallHit=Ribbon(front,rscale,phase,kind==FireKind.Destruction?3.1f:1.9f,.92f,speed);
                    P2? impact=extendedFireOutlet?wallHit:grid.Sample(grid.heat,tx,sy)>.2f?new P2(tx,sy):null;
                    if(impact is P2 point)Burst(point,(t-launch)%.4f,(kind==FireKind.Jet?3:5)*rscale,.35f);
                }
            }
            if(time<emissionPausedUntil)grid.sources.Clear();
            grid.Step(dt,time,seed);
            if(!external&&kind!=FireKind.Ball)CoolOutlet(dt,phase);
            if(!ballRepelled&&!external&&kind==FireKind.Ball&&ballStop>=.999f&&time>=arrival)AirFade(time-arrival,dt);
            if(external&&kind==FireKind.Ball&&heads.Count>0)
            {
                var head=heads[0];
                for(int y=1;y<grid.h-1;y++)for(int x=1;x<grid.w-1;x++){int i=y*grid.w+x;float rr=(new P2(x,y)-new P2(head.x,head.y)).Length/head.r;if(rr>1.15f){float e=(float)Math.Exp(-Math.Pow((rr-1.15f)*3.2f,2));grid.fuel[i]=Math.Min(grid.fuel[i],e*.8f);grid.heat[i]=Math.Min(grid.heat[i],e);}}
            }
            if(kind==FireKind.Jet||kind==FireKind.Destruction)
                for(int y=1;y<grid.h-1;y++)for(int x=1;x<grid.w-1;x++){int i=y*grid.w+x;float side=Math.Max(0,Math.Abs(y-sy)-(kind==FireKind.Jet?11:8)*rscale),decay=(float)Math.Exp(-dt*side*1.5f);grid.fuel[i]*=decay;grid.heat[i]*=decay;}
        }
    }
}
