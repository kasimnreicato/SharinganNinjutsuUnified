#if RIMWORLD_1_7
using System;
using System.Numerics;

namespace NinjutsuSystem.Visuals215
{
    internal sealed class WaterTransport225
    {
        readonly int w,h,n;readonly float gravity;readonly bool[] solid;
        readonly float[] fh,fq,fr;readonly int[] active,wall,wet;
        float[] depth,along,across;bool vertical;
        internal WaterTransport225(int w,int h,float gravity,bool[] solid)
        {this.w=w;this.h=h;n=w*h;this.gravity=gravity;this.solid=solid;int faces=n+Math.Max(w,h);fh=new float[faces];fq=new float[faces];fr=new float[faces];active=new int[faces];wall=new int[n];wet=new int[n];}
        internal bool Refresh(float drag,float limit,float[] depth,float[] qx,float[] qy,float[] u,float[] v,float[] foam,ref double correction,out float maxSignal)
        {
            maxSignal=1;if(!Vector.IsHardwareAccelerated)return false;
            for(int i=0;i<n;i++)
            {
                if(solid[i]){depth[i]=qx[i]=qy[i]=u[i]=v[i]=foam[i]=0;wet[i]=0;continue;}
                float d=depth[i];if(d<0){correction-=d;depth[i]=d=0;}wet[i]=d<1e-9f?0:-1;
            }
            int size=Vector<float>.Count,k=0;var max=Vector<float>.One;var zero=Vector<float>.Zero;var one=Vector<float>.One;
            var resistance=new Vector<float>(drag);var capValue=new Vector<float>(limit);var capSq=new Vector<float>(limit*limit);var g=new Vector<float>(gravity);
            for(;k+size<=n;k+=size)
            {
                var mask=new Vector<int>(wet,k);
                if(Vector.EqualsAll(mask,Vector<int>.Zero)){zero.CopyTo(qx,k);zero.CopyTo(qy,k);zero.CopyTo(u,k);zero.CopyTo(v,k);continue;}
                var d=new Vector<float>(depth,k);var denominator=Vector.ConditionalSelect(mask,d,one);
                var x=new Vector<float>(qx,k)*resistance;var y=new Vector<float>(qy,k)*resistance;var vx=x/denominator;var vy=y/denominator;
                var sq=vx*vx+vy*vy;var capped=Vector.GreaterThan(sq,capSq);
                var factor=Vector.ConditionalSelect(capped,capValue/Vector.SquareRoot(sq),one);
                vx*=factor;vy*=factor;x*=factor;y*=factor;
                vx=Vector.ConditionalSelect(mask,vx,zero);vy=Vector.ConditionalSelect(mask,vy,zero);
                Vector.ConditionalSelect(mask,x,zero).CopyTo(qx,k);Vector.ConditionalSelect(mask,y,zero).CopyTo(qy,k);vx.CopyTo(u,k);vy.CopyTo(v,k);
                var signal=Vector.Max(Vector.Abs(vx),Vector.Abs(vy))+Vector.SquareRoot(Vector.Max(zero,g*d));max=Vector.Max(max,Vector.ConditionalSelect(mask,signal,zero));
            }
            for(int lane=0;lane<size;lane++)maxSignal=Math.Max(maxSignal,max[lane]);
            for(;k<n;k++)
            {
                if(wet[k]==0){qx[k]=qy[k]=u[k]=v[k]=0;continue;}
                float d=depth[k];qx[k]*=drag;qy[k]*=drag;float vx=qx[k]/d,vy=qy[k]/d,sq=vx*vx+vy*vy;
                if(sq>limit*limit){float cap=limit/WMath.Sqrt(sq);vx*=cap;vy*=cap;qx[k]*=cap;qy[k]*=cap;}
                u[k]=vx;v[k]=vy;maxSignal=Math.Max(maxSignal,Math.Max(Math.Abs(vx),Math.Abs(vy))+WMath.Sqrt(gravity*d));
            }
            return true;
        }
        void Face(int il,int ir,int target)
        {
            bool sl=il>=0&&solid[il],sr=ir>=0&&solid[ir];
            float hl=il<0||sl?0:depth[il],hr=ir<0||sr?0:depth[ir],ql=il<0||sl?0:along[il],qr=ir<0||sr?0:along[ir],rl=il<0||sl?0:across[il],rr=ir<0||sr?0:across[ir];
            if(sl){hl=hr;ql=-qr;rl=rr;}if(sr){hr=hl;qr=-ql;rr=rl;}
            if(sl&&sr||hl+hr<1e-9f){active[target]=0;fh[target]=fq[target]=fr[target]=0;return;}
            float ul=hl>1e-7f?ql/hl:0,ur=hr>1e-7f?qr/hr:0,speed=Math.Max(Math.Abs(ul)+WMath.Sqrt(gravity*hl),Math.Abs(ur)+WMath.Sqrt(gravity*hr));
            fh[target]=(ql+qr-speed*(hr-hl))*.5f;fq[target]=(ql*ul+.5f*gravity*hl*hl+qr*ur+.5f*gravity*hr*hr-speed*(qr-ql))*.5f;fr[target]=(rl*ul+rr*ur-speed*(rr-rl))*.5f;active[target]=-1;
        }
        void Faces(int il,int ir,int target)
        {
            var zero=Vector<float>.Zero;var one=Vector<float>.One;var all=new Vector<int>(-1);
            var sl=new Vector<int>(wall,il);var sr=new Vector<int>(wall,ir);
            var hl=Vector.ConditionalSelect(sl,zero,new Vector<float>(depth,il));var hr=Vector.ConditionalSelect(sr,zero,new Vector<float>(depth,ir));
            hl=Vector.ConditionalSelect(sl,hr,hl);hr=Vector.ConditionalSelect(sr,hl,hr);
            var enabled=(all^(sl&sr))&Vector.GreaterThanOrEqual(hl+hr,new Vector<float>(1e-9f));
            enabled.CopyTo(active,target);if(Vector.EqualsAll(enabled,Vector<int>.Zero))return;
            var ql=Vector.ConditionalSelect(sl,zero,new Vector<float>(along,il));var qr=Vector.ConditionalSelect(sr,zero,new Vector<float>(along,ir));
            var rl=Vector.ConditionalSelect(sl,zero,new Vector<float>(across,il));var rr=Vector.ConditionalSelect(sr,zero,new Vector<float>(across,ir));
            ql=Vector.ConditionalSelect(sl,-qr,ql);rl=Vector.ConditionalSelect(sl,rr,rl);
            qr=Vector.ConditionalSelect(sr,-ql,qr);rr=Vector.ConditionalSelect(sr,rl,rr);
            var epsilon=new Vector<float>(1e-7f);var ml=Vector.GreaterThan(hl,epsilon);var mr=Vector.GreaterThan(hr,epsilon);
            var ul=Vector.ConditionalSelect(ml,ql/Vector.ConditionalSelect(ml,hl,one),zero);var ur=Vector.ConditionalSelect(mr,qr/Vector.ConditionalSelect(mr,hr,one),zero);
            var g=new Vector<float>(gravity);var hg=new Vector<float>(.5f*gravity);var half=new Vector<float>(.5f);
            var speed=Vector.Max(Vector.Abs(ul)+Vector.SquareRoot(Vector.Max(zero,g*hl)),Vector.Abs(ur)+Vector.SquareRoot(Vector.Max(zero,g*hr)));
            ((ql+qr-speed*(hr-hl))*half).CopyTo(fh,target);
            ((ql*ul+hg*hl*hl+qr*ur+hg*hr*hr-speed*(qr-ql))*half).CopyTo(fq,target);
            ((rl*ul+rr*ur-speed*(rr-rl))*half).CopyTo(fr,target);
        }
        internal bool Axis(float dt,bool vertical,float[] depth,float[] along,float[] across,float[] nh,float[] nq,float[] nr,ref double outflow)
        {
            if(!Vector.IsHardwareAccelerated||w<Vector<float>.Count)return false;
            this.depth=depth;this.along=along;this.across=across;this.vertical=vertical;int size=Vector<float>.Count;
            for(int i=0;i<n;i++)wall[i]=solid[i]?-1:0;
            FacesRows225(0,vertical?h-1:h);
            if(vertical)
            {
                for(int x=0;x<w;x++){Face(-1,x,x);if(active[x]!=0)outflow-=dt*fh[x];Face(n-w+x,-1,n+x);if(active[n+x]!=0)outflow+=dt*fh[n+x];}
            }
            else
            {
                for(int y=0;y<h;y++)
                {
                    int row=y*w,face=y*(w+1);
                    Face(-1,row,face);if(active[face]!=0)outflow-=dt*fh[face];Face(row+w-1,-1,face+w);if(active[face+w]!=0)outflow+=dt*fh[face+w];
                }
            }
            ApplyRows225(0,h,dt,nh,nq,nr);
            return true;
        }
        void FacesRows225(int first,int last)
        {
            int size=Vector<float>.Count;
            if(vertical){int i=first*w,end=last*w;for(;i+size<=end;i+=size)Faces(i,i+w,i+w);for(;i<end;i++)Face(i,i+w,i+w);}
            else for(int y=first;y<last;y++){int row=y*w,face=y*(w+1),x=0;for(;x+size<=w-1;x+=size)Faces(row+x,row+x+1,face+x+1);for(;x<w-1;x++)Face(row+x,row+x+1,face+x+1);}
        }
        void ApplyRows225(int first,int last,float dt,float[] nh,float[] nq,float[] nr)
        {
            int size=Vector<float>.Count;var dtime=new Vector<float>(dt);var allMask=new Vector<int>(-1);
            for(int y=first;y<last;y++)
            {
                int row=y*w,start=y*(vertical?w:w+1),shift=vertical?w:1,x=0;
                for(;x+size<=w;x+=size)
                {
                    int i=row+x,left=start+x,right=left+shift;var free=allMask^new Vector<int>(wall,i);
                    var lm=new Vector<int>(active,left)&free;var rm=new Vector<int>(active,right)&free;
                    var hd=new Vector<float>(depth,i);var qd=new Vector<float>(along,i);var rd=new Vector<float>(across,i);
                    if(Vector.EqualsAll(lm|rm,Vector<int>.Zero)){hd.CopyTo(nh,i);qd.CopyTo(nq,i);rd.CopyTo(nr,i);continue;}
                    hd=Vector.ConditionalSelect(lm,hd+dtime*new Vector<float>(fh,left),hd);hd=Vector.ConditionalSelect(rm,hd-dtime*new Vector<float>(fh,right),hd);
                    qd=Vector.ConditionalSelect(lm,qd+dtime*new Vector<float>(fq,left),qd);qd=Vector.ConditionalSelect(rm,qd-dtime*new Vector<float>(fq,right),qd);
                    rd=Vector.ConditionalSelect(lm,rd+dtime*new Vector<float>(fr,left),rd);rd=Vector.ConditionalSelect(rm,rd-dtime*new Vector<float>(fr,right),rd);
                    hd.CopyTo(nh,i);qd.CopyTo(nq,i);rd.CopyTo(nr,i);
                }
                for(;x<w;x++)
                {
                    int i=row+x,left=start+x,right=left+shift;float hd=depth[i],qd=along[i],rd=across[i];
                    if(!solid[i]){if(active[left]!=0){hd+=dt*fh[left];qd+=dt*fq[left];rd+=dt*fr[left];}if(active[right]!=0){hd-=dt*fh[right];qd-=dt*fq[right];rd-=dt*fr[right];}}
                    nh[i]=hd;nq[i]=qd;nr[i]=rd;
                }
            }
        }
    }
}
#endif
