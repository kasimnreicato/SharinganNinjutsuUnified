#if RIMWORLD_1_7
using System;
using System.Numerics;

namespace NinjutsuSystem.Visuals215
{
    internal static class SourceKernel225
    {
        static readonly Vector<long> TailMask=new Vector<long>(0x1fffffff),Half=new Vector<long>(0x10000000),Margin=new Vector<long>(4097);
        static readonly Vector<double> MinNormal=new Vector<double>(1.1754943508222875e-38);
        internal static readonly bool Available=Vector.IsHardwareAccelerated&&SelfTest();
        static bool Guard(Vector<double> value)
        {return !Vector.EqualsAll(value,value)||Vector.LessThanAny(Vector.Abs(value),MinNormal)||Vector.LessThanAny(Vector.Abs((Vector.AsVectorInt64(value)&TailMask)-Half),Margin);}
        static bool Guard(double value)
        {long tail=BitConverter.DoubleToInt64Bits(value)&0x1fffffff;return !double.IsFinite(value)||Math.Abs(value)<1.1754943508222875e-38||Math.Abs(tail-0x10000000)<=4096;}
        // Evaluate in double precision before rounding to the original float
        // field. Near a float rounding boundary, use the original scalar libm.
        // This avoids changing the simulated field to a float approximation.
        static Vector<float> Round(Vector<float> input,Vector<double> lo,Vector<double> hi,bool sine)
        {
            var result=Vector.Narrow(lo,hi);
            if(Guard(lo)||Guard(hi))for(int lane=0;lane<Vector<float>.Count;lane++)
            {double value=lane<Vector<double>.Count?lo[lane]:hi[lane-Vector<double>.Count];if(Guard(value))result=Vector.WithElement(result,lane,(float)(sine?Math.Sin(input[lane]):Math.Exp(input[lane])));}
            return result;
        }
        static Vector<float> Exp(Vector<float> input){Vector.Widen(input,out Vector<double> lo,out Vector<double> hi);return Round(input,Vector.Exp(lo),Vector.Exp(hi),false);}
        static Vector<float> Sin(Vector<float> input){Vector.Widen(input,out Vector<double> lo,out Vector<double> hi);return Round(input,Vector.Sin(lo),Vector.Sin(hi),true);}
        static bool SelfTest()
        {
            var input=new float[Vector<float>.Count];
            for(int batch=0;batch<8192;batch++)
            {
                for(int lane=0;lane<input.Length;lane++)input[lane]=-128*(batch*input.Length+lane)/(8192f*input.Length);
                var value=Exp(new Vector<float>(input));
                for(int lane=0;lane<input.Length;lane++)if(BitConverter.SingleToInt32Bits(value[lane])!=BitConverter.SingleToInt32Bits((float)Math.Exp(input[lane])))return false;
                for(int lane=0;lane<input.Length;lane++)input[lane]=input[lane]*2+128;
                value=Sin(new Vector<float>(input));
                for(int lane=0;lane<input.Length;lane++)if(BitConverter.SingleToInt32Bits(value[lane])!=BitConverter.SingleToInt32Bits((float)Math.Sin(input[lane])))return false;
            }
            return true;
        }
        internal static bool Folds(float[] output,float[] columns,int w,int h,float time)
        {
            if(!Available)return false;int lanes=Vector<float>.Count;var rate=new Vector<float>(.67f);var phase=new Vector<float>(time*8.5f);
            for(int y=0;y<h;y++)
            {
                float a=M.Sin(y*.43f+time*2.1f)*1.5f,b=M.Sin(y*.71f+time*3.8f);int x=0;
                for(;x+lanes<=w;x+=lanes)(Sin(new Vector<float>(columns,x)*rate-phase+new Vector<float>(a))*new Vector<float>(b)).CopyTo(output,y*w+x);
                for(;x<w;x++)output[y*w+x]=M.Sin(x*.67f-time*8.5f+a)*b;
            }
            return true;
        }
        internal static bool Velocity(FlowSource s,float dt,float time,int w,int h,float[] columns,float[] u,float[] v)
        {
            if(!Available)return false;int lanes=Vector<float>.Count,x0=Math.Max(1,(int)(s.x-s.r*2)),end=(int)Math.Ceiling(Math.Min(w-1,s.x+s.r*2));
            var sx=new Vector<float>(s.x);var r=new Vector<float>(s.r);var stress=new Vector<float>(-dt*s.strength);var speed=new Vector<float>(s.u);var one=Vector<float>.One;
            for(int y=Math.Max(1,(int)(s.y-s.r*2));y<Math.Min(h-1,s.y+s.r*2);y++)
            {
                float dy=(y-s.y)/s.r,targetV=s.v+M.Sin(dy*2+time*11)*2;var ddy=new Vector<float>(dy*dy);int x=x0;
                for(;x+lanes<=end;x+=lanes)
                {
                    int i=y*w+x;var dx=(new Vector<float>(columns,x)-sx)/r;var blend=one-Exp(stress*Exp(-dx*dx-ddy));
                    var oldU=new Vector<float>(u,i);var oldV=new Vector<float>(v,i);
                    (oldU+(speed-oldU)*blend).CopyTo(u,i);(oldV+(new Vector<float>(targetV)-oldV)*blend).CopyTo(v,i);
                }
                for(;x<end;x++){int i=y*w+x;float dx=(x-s.x)/s.r,g=(float)Math.Exp(-dx*dx-dy*dy),blend=1-(float)Math.Exp(-dt*s.strength*g);u[i]+=(s.u-u[i])*blend;v[i]+=(targetV-v[i])*blend;}
            }
            return true;
        }
        internal static bool Scalars(FlowSource s,int w,int h,float[] columns,float[] folds,float[] pulse,float[] fuel,float[] heat)
        {
            if(!Available)return false;int lanes=Vector<float>.Count,x0=Math.Max(1,(int)(s.x-s.r*2)),end=(int)Math.Ceiling(Math.Min(w-1,s.x+s.r*2));
            var sx=new Vector<float>(s.x);var r=new Vector<float>(s.r);var detail=new Vector<float>(s.detail);var one=Vector<float>.One;
            for(int y=Math.Max(1,(int)(s.y-s.r*2));y<Math.Min(h-1,s.y+s.r*2);y++)
            {
                float dy=(y-s.y)/s.r;var ddy=new Vector<float>(dy*dy);int x=x0;
                for(;x+lanes<=end;x+=lanes)
                {
                    int i=y*w+x;var dx=(new Vector<float>(columns,x)-sx)/r;var rr=dx*dx+ddy;var fold=new Vector<float>(folds,i);
                    var contour=one+detail*fold*new Vector<float>(.28f);var g=Exp(s.orb?-rr*rr*new Vector<float>(.7f)/contour:-rr/contour);
                    g*=one-detail*(new Vector<float>(.28f)+new Vector<float>(.22f)*fold);
                    Vector.Max(new Vector<float>(fuel,i),g*new Vector<float>(s.fuel)*new Vector<float>(pulse[y])).CopyTo(fuel,i);
                    Vector.Max(new Vector<float>(heat,i),g*new Vector<float>(s.heat)).CopyTo(heat,i);
                }
                for(;x<end;x++)
                {
                    int i=y*w+x;float dx=(x-s.x)/s.r,rr=dx*dx+dy*dy,fold=folds[i],contour=1+s.detail*fold*.28f,g=(float)Math.Exp(s.orb?-rr*rr*.7f/contour:-rr/contour);g*=1-s.detail*(.28f+.22f*fold);
                    fuel[i]=Math.Max(fuel[i],g*s.fuel*pulse[y]);heat[i]=Math.Max(heat[i],g*s.heat);
                }
            }
            return true;
        }
    }
}
#endif
