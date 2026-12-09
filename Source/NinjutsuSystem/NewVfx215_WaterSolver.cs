using System;
using System.Collections.Generic;

namespace NinjutsuSystem.Visuals215
{
    // Port of the approved 0.4 preview: conservative shallow-water layers,
    // reflected solid faces, equal-and-opposite contact impulses. No Unity dependency.
    public enum WaterKind { Bullet, Jet, Wave, Ring }
    public static class WMath
    {
        public static float Sqrt(float x)=>(float)Math.Sqrt(Math.Max(0,x));
        public static float Exp(float x)=>(float)Math.Exp(x);
        public static float Len(float x,float y)=>Sqrt(x*x+y*y);
        public static float Smooth(float a,float b,float x)=>M.Smooth((x-a)/(b-a));
    }
    public sealed class WaterLayer
    {
        public readonly int w,h,n;public readonly float g,limit;
        public readonly float[] depth,qx,qy,u,v,foam;
        readonly float[] nh,nx,ny,nf;public readonly bool[] solid;
        readonly float[] edgeKeep225;readonly int[] edges225;
#if RIMWORLD_1_7
        readonly WaterTransport225 transport225;
#endif
        public float maxSignal=100;public double outflow,correction;
        internal WaterWallBoundary wallBoundary;
        public WaterLayer(int w,int h,float g,float limit)
        {
            this.w=w;this.h=h;n=w*h;this.g=g;this.limit=limit;
            depth=new float[n];qx=new float[n];qy=new float[n];u=new float[n];v=new float[n];foam=new float[n];
            nh=new float[n];nx=new float[n];ny=new float[n];nf=new float[n];solid=new bool[n];
            edges225=new int[n];edgeKeep225=new float[Math.Min(w,h)/2+1];
#if RIMWORLD_1_7
            transport225=new WaterTransport225(w,h,g,solid);
#endif
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)edges225[y*w+x]=Math.Min(Math.Min(x,w-1-x),Math.Min(y,h-1-y));
        }
        public float Sample(float[] a,float x,float y)
        {
            x=Math.Max(.5f,Math.Min(w-.501f,x))-.5f;y=Math.Max(.5f,Math.Min(h-.501f,y))-.5f;
            int ix=(int)x,iy=(int)y,i=iy*w+ix;float fx=x-ix,fy=y-iy;
            // Never blend a wall's zero value into the adjacent water surface.
            float sum=0,weight=0;AddSample(a,i,(1-fx)*(1-fy),ref sum,ref weight);AddSample(a,i+1,fx*(1-fy),ref sum,ref weight);
            AddSample(a,i+w,(1-fx)*fy,ref sum,ref weight);AddSample(a,i+w+1,fx*fy,ref sum,ref weight);
            return weight>1e-6f?sum/weight:0;
        }
        void AddSample(float[] a,int i,float t,ref float sum,ref float weight){if(!solid[i]){sum+=a[i]*t;weight+=t;}}
        public bool Blocked(float x,float y)=>x<0||y<0||x>=w||y>=h||solid[(int)y*w+(int)x];
        public bool Clear(P2 a,P2 b)=>!Blocked(a.x,a.y)&&(Trace(a,b)-b).Length<.001f;
        public P2 Trace(P2 a,P2 b)
        {
            int steps=Math.Max(1,(int)Math.Ceiling((b-a).Length/.4f));P2 p=a;
            for(int k=1;k<=steps;k++){P2 next=a+(b-a)*(k/(float)steps);if(Blocked(next.x,next.y))return p;p=next;}return p;
        }
        public void Axis(float dt,bool vertical)
        {
            float[] Q=vertical?qy:qx,R=vertical?qx:qy,OQ=vertical?ny:nx,OR=vertical?nx:ny;
#if RIMWORLD_1_7
            if(!transport225.Axis(dt,vertical,depth,Q,R,nh,OQ,OR,ref outflow))
#endif
            {
            Array.Copy(depth,nh,n);Array.Copy(Q,OQ,n);Array.Copy(R,OR,n);
            int rows=vertical?w:h,cols=vertical?h:w;
            for(int row=0;row<rows;row++)for(int face=0;face<=cols;face++)
            {
                int il=face>0?(vertical?(face-1)*w+row:row*w+face-1):-1;
                int ir=face<cols?(vertical?face*w+row:row*w+face):-1;
                bool sl=il>=0&&solid[il],sr=ir>=0&&solid[ir];if(sl&&sr)continue;
                float hl=il<0||sl?0:depth[il],hr=ir<0||sr?0:depth[ir];
                float ql=il<0||sl?0:Q[il],qr=ir<0||sr?0:Q[ir],rl=il<0||sl?0:R[il],rr=ir<0||sr?0:R[ir];
                if(sl){hl=hr;ql=-qr;rl=rr;}if(sr){hr=hl;qr=-ql;rr=rl;}if(hl+hr<1e-9f)continue;
                float fh,fq,fr;
                {
                    float ul=hl>1e-7f?ql/hl:0,ur=hr>1e-7f?qr/hr:0,speed=Math.Max(Math.Abs(ul)+WMath.Sqrt(g*hl),Math.Abs(ur)+WMath.Sqrt(g*hr));
                    fh=(ql+qr-speed*(hr-hl))*.5f;fq=(ql*ul+.5f*g*hl*hl+qr*ur+.5f*g*hr*hr-speed*(qr-ql))*.5f;fr=(rl*ul+rr*ur-speed*(rr-rl))*.5f;
                }
                if(il>=0&&!sl){nh[il]-=dt*fh;OQ[il]-=dt*fq;OR[il]-=dt*fr;}if(ir>=0&&!sr){nh[ir]+=dt*fh;OQ[ir]+=dt*fq;OR[ir]+=dt*fr;}
                if(il<0)outflow-=dt*fh;if(ir<0)outflow+=dt*fh;
            }
            }
            wallBoundary?.KeepWallPressure(this,dt,vertical,Q,OQ);
            for(int i=0;i<n;i++){if(nh[i]<0){correction-=nh[i];nh[i]=0;}if(nh[i]<1e-9f)OQ[i]=OR[i]=0;}
            Array.Copy(nh,depth,n);Array.Copy(OQ,Q,n);Array.Copy(OR,R,n);
        }
        
        public void Refresh(float drag=1)
        {
#if RIMWORLD_1_7
            if(transport225.Refresh(drag,limit,depth,qx,qy,u,v,foam,ref correction,out maxSignal))return;
#endif
            float max=1;
            for(int i=0;i<n;i++)
            {
                if(solid[i]){depth[i]=qx[i]=qy[i]=u[i]=v[i]=foam[i]=0;continue;}
                float d=depth[i];if(d<0){correction-=d;depth[i]=d=0;}if(d<1e-9f){qx[i]=qy[i]=u[i]=v[i]=0;continue;}
                qx[i]*=drag;qy[i]*=drag;float vx=qx[i]/d,vy=qy[i]/d,sq=vx*vx+vy*vy;
                if(sq>limit*limit){float cap=limit/WMath.Sqrt(sq);vx*=cap;vy*=cap;qx[i]*=cap;qy[i]*=cap;}
                u[i]=vx;v[i]=vy;max=Math.Max(max,Math.Max(Math.Abs(vx),Math.Abs(vy))+WMath.Sqrt(g*d));
            }maxSignal=max;
        }
        public void Foam(float dt,bool ground,float[] impact=null,bool[] near=null)
        {
            Array.Clear(nf,0,n);float decay=WMath.Exp(-dt*(ground?.65f:1.2f));
            for(int y=1;y<h-1;y++)for(int x=1;x<w-1;x++)
            {
                int i=y*w+x;float d=depth[i];if(solid[i]||d<.004f)continue;
                P2 p=new P2(x+.5f,y+.5f),back=p-new P2(u[i],v[i])*dt;if(near!=null&&near[i])back=Trace(p,back);
                float old=Sample(foam,back.x,back.y),grad=WMath.Len(depth[i+1]-depth[i-1],depth[i+w]-depth[i-w]);
                float source;
                if(ground)source=Math.Max(0,grad/(d+.1f)-.4f)*.18f;
                else
                {
                    float curl=Math.Abs(v[i+1]-v[i-1]-u[i+w]+u[i-w]),compression=Math.Max(0,-(u[i+1]-u[i-1]+v[i+w]-v[i-w]));
                    source=Math.Max(0,grad/(d+.07f)-.24f)*WMath.Len(u[i],v[i])*.072f+Math.Max(0,curl-5)*.036f+compression*.014f+(near!=null&&near[i]?compression*.12f:0)+(impact==null?0:impact[i]*4.5f);
                }
                nf[i]=Math.Min(1,old*decay+dt*source);
            }Array.Copy(nf,foam,n);
        }
        public double Mass(){double sum=0;foreach(float x in depth)sum+=x;return sum;}
        public void OpenEdges(float dt,float band)
        {
            // Absorbing open halo: outgoing water keeps moving beyond the local
            // simulated patch instead of drawing its rectangular last row.
            for(int edge=0;edge<edgeKeep225.Length&&edge<band;edge++)
            {float f=1-edge/band;edgeKeep225[edge]=WMath.Exp(-dt*8*f*f);}
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                int i=y*w+x;int edge=edges225[i];if(edge>=band||depth[i]<=0)continue;
                float keep=edgeKeep225[edge];outflow+=depth[i]*(1-keep);depth[i]*=keep;qx[i]*=keep;qy[i]*=keep;foam[i]*=keep;
            }
        }
    }
    public struct WaterContact{public float x,y,nx,ny,strength,closing;}
    public struct WaterDrop{public float x,y,z,vx,vy,vz,age,r;}
    public struct WaterCrest{public float x,y,nx,ny,r,age,life,strength;}
    public sealed class WaterTrail
    {
        public float x,y,age,life,width;public int count;public readonly P2[] history=new P2[9];
        public void Add(P2 p){if(count==history.Length){Array.Copy(history,1,history,0,history.Length-1);count--;}history[count++]=p;}
    }
    public static class WaterSurface
    {
        public static float FrontFoam(float depth,float gx,float gy,float u,float v)
        {
            if(depth<.018f)return 0;float speed=WMath.Len(u,v);if(speed<.6f)return 0;
            float gradient=WMath.Len(gx,gy);if(gradient<.001f)return 0;
            float facing=Math.Max(0,-(u*gx+v*gy)/(speed*gradient));
            return WMath.Smooth(.018f,.10f,depth)*WMath.Smooth(.12f,.9f,gradient/(depth+.025f))*WMath.Smooth(.35f,.95f,facing);
        }
        public static float Alpha(float depth,float foam,float edge,float fade)
        {
            float wet=WMath.Smooth(.012f,.070f,depth),body=1-WMath.Exp(-depth*5f);
            return Math.Min(.97f,body*.96f+Math.Min(.12f,foam*.1f))*wet*M.Smooth(edge/14)*fade;
        }
    }
    public sealed class WaterScene
    {
        public readonly WaterLayer jet,pool;public readonly WaterKind kind;public readonly int level,seed;
        public readonly float scale,sx,sy,tx;public readonly int padding;public readonly bool[] near;
        public readonly float[] impact,surface,surfaceU,surfaceV,surfaceFoam,frontFoam;
        struct SurfaceStencil{internal int index,mask;internal float a,b,c,d,weight;}
        readonly SurfaceStencil[] surfaceStencils;
        readonly float[] bed,snapshot,landingRate,sinX,cosX,sinY,cosY;readonly int[] poolIndices;readonly bool[] wallLanding;public readonly List<WaterContact> contacts=new List<WaterContact>(72);
        public readonly List<WaterDrop> drops=new List<WaterDrop>(260);
        public readonly List<WaterTrail> trails=new List<WaterTrail>(320);
        public readonly List<WaterCrest> crests=new List<WaterCrest>(128);readonly List<WaterContact> fronts=new List<WaterContact>(96);
        public float time;public double injected,transferred,collisionWork,exchangedMomentum,evaporated;public bool coupling=true;
        uint randomSeed;
        internal WaterWallBoundary jetWall, poolWall;
        internal float jetSpeedScale = 1.65f;
        internal float nozzleScale = .47f;
        internal bool externalBullet;
        public WaterScene(WaterKind kind,int level,int seed,int w=192,int h=112,bool padded=false)
        {
            this.kind=kind;this.level=Math.Max(1,Math.Min(8,level));this.seed=seed;randomSeed=(uint)seed;
            scale=w/240f;padding=padded?2*(int)Math.Ceiling(24*scale/2):0;sx=23*scale+padding;sy=h*.53f+padding;tx=w*.69f+padding;w+=padding*2;h+=padding*2;
            if(kind==WaterKind.Ring){sx=w*.5f;sy=h*.5f;}jet=new WaterLayer(w,h,300*scale*scale,kind==WaterKind.Ring?h*.68f:kind==WaterKind.Jet?156*scale:112*scale);pool=new WaterLayer(w/2,h/2,jet.g*.42f,38*scale);
            near=new bool[jet.n];impact=new float[jet.n];surface=new float[jet.n];surfaceU=new float[jet.n];surfaceV=new float[jet.n];surfaceFoam=new float[jet.n];frontFoam=new float[jet.n];bed=new float[pool.n];snapshot=new float[pool.n];
            landingRate=new float[jet.n];poolIndices=new int[jet.n];wallLanding=new bool[jet.n];sinX=new float[jet.w];cosX=new float[jet.w];sinY=new float[jet.h];cosY=new float[jet.h];
            surfaceStencils=new SurfaceStencil[jet.n];
            for(int i=0;i<jet.n;i++)
            {
                float x=(i%jet.w+.5f)/2,y=(i/jet.w+.5f)/2;
                x=Math.Max(.5f,Math.Min(pool.w-.501f,x))-.5f;y=Math.Max(.5f,Math.Min(pool.h-.501f,y))-.5f;
                int ix=(int)x,iy=(int)y;float fx=x-ix,fy=y-iy;
                surfaceStencils[i]=new SurfaceStencil{index=iy*pool.w+ix,a=(1-fx)*(1-fy),b=fx*(1-fy),c=(1-fx)*fy,d=fx*fy};
            }
            RefreshSurfaceStencils();
            for(int i=0;i<jet.n;i++)
            {
                float distance=WMath.Len(i%jet.w+.5f-sx,i/jet.w+.5f-sy)/scale;
                landingRate[i]=WMath.Smooth(70,145,distance)*(kind==WaterKind.Bullet?2:kind==WaterKind.Wave?1.15f:.9f);wallLanding[i]=distance>8;
                poolIndices[i]=(i/jet.w/2)*pool.w+(i%jet.w/2);
            }
        }
        public float End=>kind==WaterKind.Ring?1.26f:kind==WaterKind.Bullet?1.55f:kind==WaterKind.Wave?5.8f:5.05f;
        float Speed=>kind==WaterKind.Ring?(jet.h*.5f-9)*1.25f:(kind==WaterKind.Bullet?80:kind==WaterKind.Wave?70:78*jetSpeedScale)*scale;
        public float Emission=>kind==WaterKind.Bullet&&externalBullet?0:kind==WaterKind.Ring?WMath.Smooth(.64f,.74f,time)*(1-WMath.Smooth(.87f,1.02f,time)):WMath.Smooth(.65f,kind==WaterKind.Jet?.80f:.95f,time)*(1-WMath.Smooth(End-.3f,End,time));
        public float Random(){unchecked{randomSeed=1664525u*randomSeed+1013904223u;return randomSeed/4294967296f;}}
        public void SolidsChanged()
        {
            int w=jet.w,h=jet.h;Array.Clear(near,0,near.Length);
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)if(jet.solid[y*w+x])for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)if(x+dx>=0&&y+dy>=0&&x+dx<w&&y+dy<h)near[(y+dy)*w+x+dx]=true;
            // Any overlap blocks the coarse bed, preventing it leaking through
            // thin/slanted walls even where the sample at its centre is outside.
            bool changed=false;
            for(int y=0;y<pool.h;y++)for(int x=0;x<pool.w;x++)
            {int j=y*2*w+x*2,i=y*pool.w+x;bool blocked=jet.solid[j]||jet.solid[j+1]||jet.solid[j+w]||jet.solid[j+w+1];changed|=pool.solid[i]!=blocked;pool.solid[i]=blocked;}
            if(changed)RefreshSurfaceStencils();
            jet.Refresh();pool.Refresh();
        }
        void RefreshSurfaceStencils()
        {
            for(int i=0;i<surfaceStencils.Length;i++)
            {
                var st=surfaceStencils[i];int j=st.index;st.mask=0;st.weight=0;
                if(!pool.solid[j]){st.mask|=1;st.weight+=st.a;}if(!pool.solid[j+1]){st.mask|=2;st.weight+=st.b;}
                if(!pool.solid[j+pool.w]){st.mask|=4;st.weight+=st.c;}if(!pool.solid[j+pool.w+1]){st.mask|=8;st.weight+=st.d;}
                surfaceStencils[i]=st;
            }
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
        float SampleSurface(float[] data,in SurfaceStencil st)
        {
            float sum=0;int j=st.index;
            if((st.mask&1)!=0)sum+=data[j]*st.a;if((st.mask&2)!=0)sum+=data[j+1]*st.b;
            if((st.mask&4)!=0)sum+=data[j+pool.w]*st.c;if((st.mask&8)!=0)sum+=data[j+pool.w+1]*st.d;
            return st.weight>1e-6f?sum/st.weight:0;
        }
        void Inject(float dt)
        {
            if(kind==WaterKind.Ring){InjectRing(dt);return;}
            float power=Emission;if(power<=0)return;float grow=WMath.Smooth(.65f,2.5f,time),width=(.62f+(kind==WaterKind.Wave?1.45f:.60f)*grow)*scale; if(kind==WaterKind.Jet)width*=nozzleScale;
            float wiggle=(M.Sin(time*3.1f+seed)*.23f+M.Sin(time*5.3f)*.10f)*scale,sum=0; if(kind==WaterKind.Jet)wiggle=((int)sy+.5f-sy)+wiggle*.26f;
            int x0=(int)sx-2,x1=(int)sx+2,y0=(int)(sy-4*scale)-1,y1=(int)(sy+4*scale)+1;
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){float dx=(x+.5f-sx)/(.85f*scale),dy=(y+.5f-sy-wiggle)/width,weight=WMath.Exp(-2*(dx*dx+dy*dy));if(weight>=.003f&&!jet.solid[y*jet.w+x])sum+=weight;}
            if(sum<1e-6f)return;
            float amount=(kind==WaterKind.Bullet?200:kind==WaterKind.Wave?560:147)*scale*scale*(.68f+level*.105f)*power*dt;
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
            {
                int i=y*jet.w+x;float dx=(x+.5f-sx)/(.85f*scale),dy=(y+.5f-sy-wiggle)/width,weight=WMath.Exp(-2*(dx*dx+dy*dy));if(weight<.003f||jet.solid[i])continue;
                float mass=amount*weight/sum,angle=Math.Max(-1,Math.Min(1,dy*.65f))*(kind==WaterKind.Bullet?.1f:kind==WaterKind.Wave?.52f:.056f)*grow+M.Sin(time*5.5f)*.035f+M.Sin(time*11.1f+seed)*.016f;
                float speed=Speed*(.88f+.12f*grow)*(1+.035f*M.Sin(time*8.4f)+.018f*M.Sin(time*14.7f));jet.depth[i]+=mass;jet.qx[i]+=mass*speed*M.Cos(angle);jet.qy[i]+=mass*speed*M.Sin(angle);injected+=mass;
            }
        }
        // A small outward surge, then no more inflow. Both wall deflection
        // and the moving film use the same solver as the directed casts.
        void InjectRing(float dt)
        {
            float power=Emission;if(power<=0)return;
            float width=Math.Max(2.5f,4.5f*scale),amount=14*power*dt;
            int extent=(int)Math.Ceiling(width*2);
            for(int y=(int)sy-extent;y<=(int)sy+extent;y++)for(int x=(int)sx-extent;x<=(int)sx+extent;x++)
            {
                int i=y*jet.w+x;
                float dx=x+.5f-sx,dy=y+.5f-sy,r=WMath.Len(dx,dy),q=r/width-1;
                if(jet.solid[i]||r<.25f||Math.Abs(q)>1||!jet.Clear(new P2(sx,sy),new P2(x+.5f,y+.5f)))continue;
                float mass=amount*WMath.Exp(-4*q*q),speed=Speed*(.78f+.22f*WMath.Smooth(0,1,r/width));
                jet.depth[i]+=mass;jet.qx[i]+=mass*speed*dx/r;jet.qy[i]+=mass*speed*dy/r;injected+=mass;
            }
        }
        int PoolIndex(int i)=>poolIndices[i];
        void Land(float dt)
        {
            for(int i=0;i<jet.n;i++)
            {
                float d=jet.depth[i];if(jet.solid[i]||d<1e-9f)continue;int pi=PoolIndex(i);if(pool.solid[pi])continue;
                bool wall=near[i]&&wallLanding[i];
                                // An oblique strike keeps the tangential momentum when water
                // transfers to the ground film, so it can keep running along the wall.
                float grazing=wall&&jetWall!=null?jetWall.Grazing(jet,i):0;
                float rate=landingRate[i]+(wall?4.2f-2.8f*grazing:0);
                float fraction=dt*rate/(1+dt*rate),loss=d*fraction,old=pool.depth[pi],added=loss/4,retain=wall?.46f+.38f*grazing:kind==WaterKind.Wave?.52f:.26f;
                if(loss<=0)continue;pool.qx[pi]+=jet.qx[i]/d*loss*retain/8;pool.qy[pi]+=jet.qy[i]/d*loss*retain/8;
                pool.foam[pi]=(pool.foam[pi]*old+jet.foam[i]*added*.55f)/(old+added);pool.depth[pi]+=added;transferred+=loss;
                jet.depth[i]-=loss;jet.qx[i]*=1-fraction;jet.qy[i]*=1-fraction;
            }
        }
        // Resolve head-on counter-flow collisions inside the active jet layer itself
        // (e.g. incoming source jet slamming directly into wall-reflected backwash):
        // opposing streams build a hydraulic jump, spill into the ground sheet,
        // deflect laterally down the transverse pressure gradient, and churn foam/spray.
        void ResolveCounterFlow(float dt)
        {
            int w=jet.w,h=jet.h;
            float minSpeed=3.2f*scale;
            for(int y=1;y<h-1;y++)
            for(int x=1;x<w-1;x++)
            {
                int i=y*w+x;
                float d=jet.depth[i];
                if(jet.solid[i]||d<.008f)continue;
                int pi=PoolIndex(i);
                if(pool.solid[pi])continue;

                float uL=jet.solid[i-1]?0:jet.u[i-1],uR=jet.solid[i+1]?0:jet.u[i+1];
                float vD=jet.solid[i-w]?0:jet.v[i-w],vU=jet.solid[i+w]?0:jet.v[i+w];
                // Detect true opposing streams meeting at this cell (not merely uniform deceleration).
                float opposeX=(uL>minSpeed&&uR<-minSpeed)?(uL-uR):0f;
                float opposeY=(vD>minSpeed&&vU<-minSpeed)?(vD-vU):0f;
                float oppose=WMath.Len(opposeX,opposeY);
                if(oppose<6f*scale)continue;

                float clash=WMath.Smooth(6f*scale,46f*scale,oppose)*WMath.Smooth(.008f,.08f,d);
                if(clash<=.02f)continue;

                // Axis of head-on collision and its perpendicular splash axis.
                float ax=opposeX/oppose,ay=opposeY/oppose;
                float px=-ay,py=ax;
                // Choose outward lateral splash side from local transverse depth gradient,
                // falling back to offset from the stream centerline so symmetric impacts fan out cleanly.
                float dPlus=jet.Sample(jet.depth,x+.5f+px*1.5f,y+.5f+py*1.5f);
                float dMinus=jet.Sample(jet.depth,x+.5f-px*1.5f,y+.5f-py*1.5f);
                float sideBias=dMinus-dPlus;
                float sideSign;
                if(Math.Abs(sideBias)>.003f)sideSign=sideBias>0?1f:-1f;
                else
                {
                    float offset=(x+.5f-sx)*px+(y+.5f-sy)*py;
                    sideSign=Math.Abs(offset)>.15f?(offset>=0?1f:-1f):(((x+y+seed)&1)==0?1f:-1f);
                }

                // Damp opposing axial momentum at the collision front and redirect a bounded
                // fraction of that lost energy into lateral splash-out.
                float axial=jet.u[i]*ax+jet.v[i]*ay;
                float damp=1f-WMath.Exp(-dt*(14f+32f*clash));
                float removedAxial=axial*damp;
                float latSpeed=Math.Min(oppose*.32f,WMath.Sqrt(clash)*oppose*.24f)*damp*sideSign;
                jet.qx[i]+=d*(-ax*removedAxial+px*latSpeed);
                jet.qy[i]+=d*(-ay*removedAxial+py*latSpeed);

                // Collapse a mass-conserving share of the boiling stagnation crest into pool,
                // carrying the lateral splash impulse into the ground layer as well.
                float jumpFraction=dt*clash*7.5f/(1f+dt*clash*7.5f);
                float landed=d*jumpFraction;
                if(landed>0f)
                {
                    float added=landed/4f,old=pool.depth[pi];
                    float qxL=jet.qx[i]*jumpFraction,qyL=jet.qy[i]*jumpFraction;
                    jet.depth[i]-=landed;jet.qx[i]-=qxL;jet.qy[i]-=qyL;
                    pool.depth[pi]+=added;
                    pool.qx[pi]+=(qxL+landed*px*latSpeed*.45f)/8f;
                    pool.qy[pi]+=(qyL+landed*py*latSpeed*.45f)/8f;
                    pool.foam[pi]=(pool.foam[pi]*old+Math.Min(1f,.65f+clash*.35f)*added)/(old+added);
                    transferred+=landed;
                }

                float strength=Math.Min(1.9f,clash*(.55f+oppose/(55f*scale)));
                impact[i]=Math.Max(impact[i],strength);
                jet.foam[i]=Math.Min(1f,jet.foam[i]+strength*.46f);
                collisionWork+=.5*d*damp*oppose*oppose*.25;
                if(((uint)i*1103515245u)%13<4&&contacts.Count<72)
                    contacts.Add(new WaterContact{x=x+.5f,y=y+.5f,nx=ax,ny=ay,strength=strength,closing=oppose});
            }
        }
        public void Couple(float dt,bool pressure=true)
        {
            Array.Copy(pool.depth,snapshot,pool.n);Array.Clear(bed,0,bed.Length);contacts.Clear();float decay=WMath.Exp(-dt*4.6f);
            for(int i=0;i<jet.n;i++){impact[i]*=decay;if(!jet.solid[i])bed[PoolIndex(i)]+=jet.depth[i]/4;}
            ResolveCounterFlow(dt);
            jet.Refresh();pool.Refresh();Array.Copy(pool.depth,snapshot,pool.n);
            if(!coupling)return;
            for(int i=0;i<jet.n;i++)
            {
                float jh=jet.depth[i];int pi=PoolIndex(i);float ph=pool.depth[pi];if(jet.solid[i]||pool.solid[pi]||jh<.004f||ph<.004f)continue;
                int x=pi%pool.w,y=pi/pool.w;float l=x>0&&!pool.solid[pi-1]?snapshot[pi-1]:snapshot[pi],r=x<pool.w-1&&!pool.solid[pi+1]?snapshot[pi+1]:snapshot[pi],t=y>0&&!pool.solid[pi-pool.w]?snapshot[pi-pool.w]:snapshot[pi],b=y<pool.h-1&&!pool.solid[pi+pool.w]?snapshot[pi+pool.w]:snapshot[pi];
                float gx=(r-l)/4,gy=(b-t)/4,gradient=WMath.Len(gx,gy),uj=jet.qx[i]/jh,vj=jet.qy[i]/jh,ug=pool.qx[pi]/ph*2,vg=pool.qy[pi]/ph*2,du=uj-ug,dv=vj-vg,relative=WMath.Len(du,dv);
                float jSpeed=WMath.Len(uj,vj),gSpeed=WMath.Len(ug,vg);
                float dot=uj*ug+vj*vg;
                // True head-on opposition cosine (1 when incoming jet directly meets wall-reflected pool).
                float headOn=(jSpeed>2f*scale&&gSpeed>1.2f*scale&&dot<0f)?Math.Min(1f,-dot/(jSpeed*gSpeed)):0f;
                float closing=gradient>.0005f?Math.Max(0,(du*gx+dv*gy)/gradient):0;
                float opposing=gSpeed>1.2f*scale?Math.Max(0,-dot/gSpeed)+headOn*Math.Min(jSpeed,gSpeed)*1.6f:0f;
                float wet=WMath.Smooth(.005f,.09f,ph);
                float shock=WMath.Smooth(4.2f*scale,30f*scale,Math.Max(closing,opposing))*WMath.Smooth(.005f,.05f,jh)*wet;
                // Strongly boost momentum exchange during head-on collision so incoming source water
                // physically collides with reflected water instead of ghosting straight through it.
                float coupleRate=12f+62f*shock*(.40f+.60f*headOn);
                float blend=dt*coupleRate/(1f+dt*coupleRate);
                float reduced=jh*ph/(jh+ph),factor=blend*wet,ix=reduced*factor*du,iy=reduced*factor*dv;
                jet.qx[i]-=ix;jet.qy[i]-=iy;pool.qx[pi]+=ix/8;pool.qy[pi]+=iy/8;exchangedMomentum+=WMath.Len(ix,iy);

                if(shock>.015f&&relative>5.5f*scale)
                {
                    collisionWork+=.5*reduced*(2*factor-factor*factor)*relative*relative;
                    float strength=Math.Min(2.0f,shock*(.45f+.35f*headOn+relative/(55f*scale)));
                    impact[i]=Math.Max(impact[i],strength);
                    jet.foam[i]=Math.Min(1f,jet.foam[i]+strength*.42f);

                    // Incompressible head-on collision deflects colliding water sideways
                    // (perpendicular to the relative collision axis), forming a live turbulent fan.
                    if(headOn>.15f||shock>.12f)
                    {
                        float px=-dv/relative,py=du/relative;
                        int jx=i%jet.w,jy=i/jet.w;
                        float dPlus=jet.Sample(jet.depth,jx+.5f+px*1.5f,jy+.5f+py*1.5f);
                        float dMinus=jet.Sample(jet.depth,jx+.5f-px*1.5f,jy+.5f-py*1.5f);
                        float sideBias=dMinus-dPlus;
                        float sideSign;
                        if(Math.Abs(sideBias)>.0025f)sideSign=sideBias>0?1f:-1f;
                        else
                        {
                            float off=(jx+.5f-sx)*px+(jy+.5f-sy)*py;
                            sideSign=Math.Abs(off)>.15f?(off>=0?1f:-1f):(((jx+jy+seed)&1)==0?1f:-1f);
                        }
                        float lateralScale=WMath.Sqrt(shock*(.35f+.65f*headOn));
                        float latImpulse=reduced*factor*Math.Min(relative*.48f,relative*.44f*lateralScale)*sideSign;
                        jet.qx[i]+=px*latImpulse;jet.qy[i]+=py*latImpulse;
                        pool.qx[pi]+=px*latImpulse*(.65f/8f);pool.qy[pi]+=py*latImpulse*(.65f/8f);
                    }

                    if(((uint)i*1103515245u)%13<4&&contacts.Count<72)
                        contacts.Add(new WaterContact{x=i%jet.w+.5f,y=i/jet.w+.5f,nx=gradient>.0005f?gx/gradient:du/relative,ny=gradient>.0005f?gy/gradient:dv/relative,strength=strength,closing=Math.Max(closing,opposing)});
                    float jumpRate=5.5f+9.5f*headOn;
                    float fraction=dt*shock*jumpRate/(1+dt*shock*jumpRate),landed=jh*fraction,qx=jet.qx[i]*fraction,qy=jet.qy[i]*fraction,old=pool.depth[pi],added=landed/4;
                    jet.depth[i]-=landed;jet.qx[i]-=qx;jet.qy[i]-=qy;pool.depth[pi]+=added;pool.qx[pi]+=qx/8;pool.qy[pi]+=qy/8;pool.foam[pi]=(pool.foam[pi]*old+Math.Min(1,strength)*added)/(old+added);transferred+=landed;jh-=landed;
                }
                if(pressure)
                {
                    float pScale=1f+1.5f*shock*(.4f+.6f*headOn);
                    jet.qx[i]-=jet.g*pScale*jh*gx*dt;jet.qy[i]-=jet.g*pScale*jh*gy*dt;
                }
            }
            if(pressure)for(int y=0;y<pool.h;y++)for(int x=0;x<pool.w;x++)
            {
                int i=y*pool.w+x;float h=snapshot[i];if(pool.solid[i]||h<.005f)continue;
                float l=x>0&&!pool.solid[i-1]?bed[i-1]:bed[i],r=x<pool.w-1&&!pool.solid[i+1]?bed[i+1]:bed[i],t=y>0&&!pool.solid[i-pool.w]?bed[i-pool.w]:bed[i],b=y<pool.h-1&&!pool.solid[i+pool.w]?bed[i+pool.w]:bed[i];
                pool.qx[i]-=pool.g*h*(r-l)*.65f*dt;pool.qy[i]-=pool.g*h*(b-t)*.65f*dt;
            }jet.Refresh();pool.Refresh();
        }
        public void Step(float duration,bool updateVisuals=true)
        {
            float left=duration;
            while(left>1e-8f){float signal=Emission>0?Speed*1.06f+14*scale:1,dt=Math.Min(left,Math.Min(.008f,.47f/Math.Max(jet.maxSignal,signal)));Inject(dt);jetWall?.Redirect(jet,dt);jet.Axis(dt,false);jet.Axis(dt,true);jetWall?.Redirect(jet,dt);Land(dt);jet.Refresh();time+=dt;left-=dt;}
            // Trigonometric phases are separable by column and row. Evaluate the
            // exact same expressions once, retaining every pressure substep.
            for(int x=0;x<jet.w;x++){float a=(x/scale-time*16)*.19f+seed*.01f;sinX[x]=M.Sin(a);cosX[x]=M.Cos(a);}
            float rowPhase=M.Sin(time*2.1f)*.7f;
            for(int y=0;y<jet.h;y++){float b=y/scale*.26f+rowPhase;sinY[y]=M.Sin(b);cosY[y]=M.Cos(b);}
            for(int i=0;i<jet.n;i++)if(!jet.solid[i]&&jet.depth[i]>1e-9f)
            {
                float d=jet.depth[i],x=i%jet.w,y=i/jet.w,drag=WMath.Exp(-duration*(.02f+(1-WMath.Smooth(.015f,.3f,d))*.1f)),stir=(kind==WaterKind.Ring?0:kind==WaterKind.Wave?18:11)*scale*WMath.Smooth(sx+5*scale,sx+28*scale,x)*WMath.Smooth(.015f,.16f,d);
                jet.qx[i]=d*(jet.u[i]*drag+duration*stir*.26f*sinX[(int)x]*cosY[(int)y]);jet.qy[i]=d*(jet.v[i]*drag-duration*stir*.19f*cosX[(int)x]*sinY[(int)y]);
            }jet.Refresh();Couple(duration);jet.Foam(duration,false,impact,near);pool.Refresh();left=duration;
            while(left>1e-8f){float dt=Math.Min(left,Math.Min(.025f,.40f/Math.Max(20*scale,pool.maxSignal)));poolWall?.Redirect(pool,dt);pool.Axis(dt,false);pool.Axis(dt,true);poolWall?.Redirect(pool,dt);pool.Refresh(WMath.Exp(-dt*.10f));left-=dt;}
            if(padding>0){jet.OpenEdges(duration,padding);pool.OpenEdges(duration,padding*.5f);}
            pool.Foam(duration,true);if(updateVisuals)UpdateVisuals(duration);
        }
        public void UpdateVisuals(float duration,int steps=1)
        {
            UpdateSurface();float dt=duration/steps;
            for(int i=0;i<steps;i++){UpdateDrops(dt);UpdateTrails(dt);UpdateCrests(dt);}
        }
        public void UpdateSurface()
        {
            for(int i=0;i<jet.n;i++)
            {
                if(jet.solid[i]){surface[i]=surfaceU[i]=surfaceV[i]=surfaceFoam[i]=0;continue;}
                ref readonly var st=ref surfaceStencils[i];float p=SampleSurface(pool.depth,in st),j=jet.depth[i],total=p+j;surface[i]=total;
                if(total<1e-8f){surfaceU[i]=surfaceV[i]=surfaceFoam[i]=0;continue;}
                int k=st.index;float pu=0,pv=0,pf=0;
                if((st.mask&1)!=0){pu+=pool.u[k]*st.a;pv+=pool.v[k]*st.a;pf+=pool.foam[k]*st.a;}
                if((st.mask&2)!=0){pu+=pool.u[k+1]*st.b;pv+=pool.v[k+1]*st.b;pf+=pool.foam[k+1]*st.b;}
                if((st.mask&4)!=0){pu+=pool.u[k+pool.w]*st.c;pv+=pool.v[k+pool.w]*st.c;pf+=pool.foam[k+pool.w]*st.c;}
                if((st.mask&8)!=0){pu+=pool.u[k+pool.w+1]*st.d;pv+=pool.v[k+pool.w+1]*st.d;pf+=pool.foam[k+pool.w+1]*st.d;}
                if(st.weight>1e-6f){pu/=st.weight;pv/=st.weight;pf/=st.weight;}else pu=pv=pf=0;
                surfaceU[i]=(j*jet.u[i]+p*pu*2)/total;surfaceV[i]=(j*jet.v[i]+p*pv*2)/total;surfaceFoam[i]=(j*jet.foam[i]+p*pf)/total;
            }
            fronts.Clear();Array.Clear(frontFoam,0,frontFoam.Length);
            for(int y=1;y<jet.h-1;y++)for(int x=1;x<jet.w-1;x++)
            {
                int i=y*jet.w+x;if(jet.solid[i])continue;float gx=surface[i+1]-surface[i-1],gy=surface[i+jet.w]-surface[i-jet.w],u=surfaceU[i],v=surfaceV[i];
                float strength=WaterSurface.FrontFoam(surface[i],gx,gy,u,v);frontFoam[i]=strength;
                if(strength>.25f&&((uint)i*1103515245u)%29<3&&fronts.Count<96){float speed=WMath.Len(u,v);fronts.Add(new WaterContact{x=x+.5f,y=y+.5f,nx=u/speed,ny=v/speed,strength=strength});}
            }
        }
        void UpdateCrests(float dt)
        {
            if(fronts.Count>0)for(int k=0;k<5;k++)
            {
                WaterContact p=fronts[(int)(Random()*fronts.Count)%fronts.Count];
                crests.Add(new WaterCrest{x=p.x,y=p.y,nx=p.nx,ny=p.ny,r=(.7f+Random()*1.15f)*scale,life=.28f+Random()*.35f,strength=p.strength});
                if(k<2&&Random()<p.strength*.75f){float side=(Random()-.5f)*12*scale;drops.Add(new WaterDrop{x=p.x,y=p.y,z=.2f*scale,vx=surfaceU[(int)p.y*jet.w+(int)p.x]*.36f-p.ny*side,vy=surfaceV[(int)p.y*jet.w+(int)p.x]*.36f+p.nx*side,vz=(5+Random()*7)*scale,r=(.16f+Random()*.18f)*scale});}
            }
            // Emit turbulent hydraulic-jump crests right along incoming-vs-reflected collision fronts.
            if(contacts.Count>0)for(int k=0;k<4;k++)
            {
                WaterContact c=contacts[(int)(Random()*contacts.Count)%contacts.Count];
                if(Random()>Math.Min(1,c.strength*.85f))continue;
                float flip=Random()<.5f?-1f:1f;
                crests.Add(new WaterCrest{x=c.x,y=c.y,nx=-c.ny*flip,ny=c.nx*flip,r=(.85f+Random()*1.25f)*scale,life=.30f+Random()*.36f,strength=Math.Min(1.2f,c.strength)});
            }
            if(crests.Count>128)crests.RemoveRange(0,crests.Count-128);
            for(int k=crests.Count-1;k>=0;k--)
            {
                WaterCrest p=crests[k];p.age+=dt;float u=jet.Sample(surfaceU,p.x,p.y),v=jet.Sample(surfaceV,p.x,p.y),speed=WMath.Len(u,v);
                if(p.age>=p.life||jet.Sample(surface,p.x,p.y)<.018f||jet.Blocked(p.x,p.y)){crests.RemoveAt(k);continue;}
                P2 end=jet.Trace(new P2(p.x,p.y),new P2(p.x+u*dt,p.y+v*dt));p.x=end.x;p.y=end.y;if(speed>.6f){p.nx=u/speed;p.ny=v/speed;}crests[k]=p;
            }
        }
        void UpdateDrops(float dt)
        {
            if(contacts.Count>0)for(int k=0;k<11;k++)
            {
                WaterContact c=contacts[(int)(Random()*contacts.Count)%contacts.Count];if(Random()>Math.Min(1,c.strength*dt*32))continue;float side=Random()<.5f?-1:1,spread=11*scale+Math.Min(28*scale,c.closing*.42f),back=(2.5f+c.strength*3.5f)*scale;
                drops.Add(new WaterDrop{x=c.x,y=c.y,z=.35f*scale,vx=-c.ny*spread*side-c.nx*back,vy=c.nx*spread*side-c.ny*back,vz=(10+c.strength*8.5f)*scale,r=(.19f+Random()*.27f)*scale});
            }
            for(int trial=0,emitted=0;trial<180&&emitted<5;trial++)
            {
                int x=2+(int)(Random()*(jet.w-4)),y=2+(int)(Random()*(jet.h-4)),i=y*jet.w+x;float d=jet.depth[i];if(jet.solid[i]||d<.035f||jet.foam[i]<.12f)continue;
                float u=jet.u[i],v=jet.v[i],speed=WMath.Len(u,v),grad=WMath.Len(jet.depth[i+1]-jet.depth[i-1],jet.depth[i+jet.w]-jet.depth[i-jet.w]);if(speed<4*scale||grad<d*.13f)continue;
                float a=(float)Math.Atan2(v,u)+(Random()-.5f)*1.8f,s=speed*(.25f+Random()*.25f);drops.Add(new WaterDrop{x=x+.5f,y=y+.5f,z=.25f*scale,vx=M.Cos(a)*s,vy=M.Sin(a)*s,vz=(5+Random()*8)*scale,r=(.12f+Random()*.23f)*scale});emitted++;
            }
            if(drops.Count>260)drops.RemoveRange(0,drops.Count-260);
            for(int k=drops.Count-1;k>=0;k--){WaterDrop p=drops[k];P2 a=new P2(p.x,p.y),end=jet.Trace(a,a+new P2(p.vx,p.vy)*dt);p.x=end.x;p.y=end.y;p.z+=p.vz*dt;p.vz-=23*scale*dt;p.age+=dt;if(p.z<0||p.age>1.4f)drops.RemoveAt(k);else drops[k]=p;}
        }
        void UpdateTrails(float dt)
        {
            // World-space foam markers integrate the real velocity. No x+y
            // phase bands: changes of flow direction bend the same marker.
            if(Emission>.02f)for(int k=0;k<3&&trails.Count<320;k++)
            {float y=sy+(Random()-.5f)*2.1f*scale;trails.Add(new WaterTrail{x=sx+scale,y=y,life=1.8f+Random(),width=.09f+Random()*.10f});}
            for(int trial=0,added=0;trial<110&&added<5&&trails.Count<320;trial++)
            {
                float x=2+Random()*(jet.w-4),y=2+Random()*(jet.h-4);int i=(int)y*jet.w+(int)x;
                if(jet.solid[i]||surface[i]<.04f||WMath.Len(surfaceU[i],surfaceV[i])<1.5f*scale)continue;
                trails.Add(new WaterTrail{x=x,y=y,life=.6f+Random()*1.1f,width=.07f+Random()*.12f});added++;
            }
            for(int k=trails.Count-1;k>=0;k--)
            {
                WaterTrail p=trails[k];p.age+=dt;float depth=jet.Sample(surface,p.x,p.y),vx=jet.Sample(surfaceU,p.x,p.y),vy=jet.Sample(surfaceV,p.x,p.y);
                if(p.age>p.life||depth<.018f||jet.Blocked(p.x,p.y)){trails.RemoveAt(k);continue;}
                P2 start=new P2(p.x,p.y),end=jet.Trace(start,start+new P2(vx,vy)*dt);p.Add(start);p.x=end.x;p.y=end.y;
            }
        }
        public double Mass=>jet.Mass()+pool.Mass()*4;
        public double Balance=>Mass+jet.outflow+pool.outflow*4+evaporated-injected-jet.correction-pool.correction*4;
    }
}
