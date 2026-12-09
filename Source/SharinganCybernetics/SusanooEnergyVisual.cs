using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    internal static class SusanooEnergyGeometry
    {
        private static readonly float[] ArcOffsets={-2.475f,-1.125f,-.3375f,0,.3375f,1.0125f};
        private static readonly float[] ArcStrength={0,.18f,.55f,.95f,.55f,0};
        private static readonly float[] RingScales={0,.30f,.80f,1,1.14f};
        internal const int TravelTicks=(SusanooCleave.WaveSteps-1)*SusanooCleave.WaveInterval;
        internal static int Duration(SusanooCleave.Strike strike)=>(SusanooCleave.WaveSteps-1)*SusanooCleave.TickInterval(strike);
        internal static float Front(float progress,float limit)=>Mathf.Min(limit,SusanooCleave.Ranges[5]*(.1f+.9f*Mathf.Clamp01(progress)));
        internal static float Opacity(float progress)=>1-Mathf.SmoothStep(0,1,Mathf.Clamp01((progress-2f/3)*3));
        internal static Color Purple(float alpha)=>new Color(.61f,.16f,1,alpha);
        internal static void Vertex(NinjutsuSystem.EdoMeshData d,Vector3 p,Color c){d.vertices.Add(p);d.colors.Add(c);}
        internal static void Triangle(NinjutsuSystem.EdoMeshData d,int a,int b,int c)
        {
            // Clipping can collapse only one half of a quad, so orient each real triangle independently.
            if(Vector3.Cross(d.vertices[b]-d.vertices[a],d.vertices[c]-d.vertices[a]).y<0){int swap=b;b=c;c=swap;}
            d.triangles.Add(a);d.triangles.Add(b);d.triangles.Add(c);
        }
        internal static void Quad(NinjutsuSystem.EdoMeshData d,int n){Triangle(d,n,n+1,n+2);Triangle(d,n,n+2,n+3);}
        internal static NinjutsuSystem.EdoMeshData Wave(Vector3 forward,float progress,float limit,int now)=>
            Arc(forward,progress,Enumerable.Repeat(limit,SusanooCleave.ArcSegments+1).ToArray(),now);
        internal static NinjutsuSystem.EdoMeshData Arc(Vector3 forward,float progress,float[] limits,int now,NinjutsuSystem.EdoMeshData reuse=null,SusanooPalette palette=null)
        {
            palette??=SusanooPalette.Purple;
            var d=reuse??new NinjutsuSystem.EdoMeshData();d.vertices.Clear();d.colors.Clear();d.triangles.Clear();
            if(progress<0||progress>=1f||limits==null||limits.Length!=SusanooCleave.ArcSegments+1)return d;
            float fade=Opacity(progress);
            // Open, uneven pressure-ring bands like Shinra Tensei. No filled sector and no straight ribbons.
            for(int echo=0;echo<2;echo++)for(int i=0;i<SusanooCleave.ArcSegments;i++)
            {
                float raw=Front(progress,SusanooCleave.Ranges[5])-echo*3f;
                // Stop each portion of the arc at its captured first opaque edifice.
                if(Mathf.Min(limits[i],limits[i+1])<=.001f||raw>Mathf.Min(limits[i],limits[i+1])+.6f)continue;
                for(int band=0;band<ArcOffsets.Length-1;band++)
                {
                    Point(i,band);Point(i+1,band);Point(i+1,band+1);Point(i,band+1);
                    Quad(d,d.vertices.Count-4);
                    void Point(int segment,int edge)
                    {
                        float t=segment/(float)SusanooCleave.ArcSegments;
                        Vector3 direction=SusanooCleave.ArcDirection(forward,t,5);
                        float uneven=.08f*Mathf.Sin(segment*.59f+now*.15f)+.04f*Mathf.Sin(segment*1.71f-now*.22f);
                        float radius=Mathf.Clamp(raw+ArcOffsets[edge]+uneven,.05f,limits[segment]);
                        float taper=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*Mathf.PI)),.25f);
                        float alpha=ArcStrength[edge]*fade*(echo==0?1:.24f)*taper;
                        Vertex(d,direction*radius,SusanooPalette.WithAlpha(edge==3?palette.Highlight:palette.Energy,alpha));
                    }
                }
            }
            return d;
        }
        internal static NinjutsuSystem.EdoMeshData Explosion(float progress,float radius,int now,NinjutsuSystem.EdoMeshData reuse=null,SusanooPalette palette=null)
        {
            palette??=SusanooPalette.Purple;
            var d=reuse??new NinjutsuSystem.EdoMeshData();d.vertices.Clear();d.colors.Clear();d.triangles.Clear();if(progress<0||progress>=1)return d;
            float grow=Mathf.Sqrt(progress),alpha=(1-progress)*(1-progress);
            const int count=64;
            for(int i=0;i<count;i++)
            {
                float a=i*Mathf.PI*2/count,b=(i+1)*Mathf.PI*2/count;
                float ring=radius*(.12f+.88f*grow);
                for(int band=0;band<4;band++)
                {
                    Point(a,band);Point(b,band);Point(b,band+1);Point(a,band+1);Quad(d,d.vertices.Count-4);
                    void Point(float angle,int edge)
                    {
                        
                        float r=ring*RingScales[edge]*(1+.035f*Mathf.Sin(angle*13-now*.1f));
                        float strength=edge==0?.8f:edge==1?.48f:edge==2?.16f:edge==3?.85f:0;
                        Color highlight=palette.IsPurple?new Color(.94f,.72f,1):palette.Highlight;
                        Color color=SusanooPalette.WithAlpha(edge<2?highlight:palette.Energy,alpha*strength);
                        Vertex(d,new Vector3(Mathf.Cos(angle)*r,0,Mathf.Sin(angle)*r),color);
                    }
                }
            }
            return d;
        }
    }

    internal sealed class SusanooEnergyVisual
    {
        private sealed class WaveState
        {internal SusanooCleave.Strike strike;internal Vector3 origin,direction;internal int start,lastLimits=-1,lastMeshTick=-1;internal float[] limits;internal SusanooPalette palette;internal readonly Mesh mesh=new Mesh();internal readonly NinjutsuSystem.EdoMeshData geometry=new NinjutsuSystem.EdoMeshData();}
        private sealed class BlastState
        {internal IntVec3 center;internal float radius;internal int start,lastMeshTick=-1;internal SusanooPalette palette;internal readonly Mesh mesh=new Mesh();internal readonly NinjutsuSystem.EdoMeshData geometry=new NinjutsuSystem.EdoMeshData();}
        private readonly List<WaveState> waves=new List<WaveState>();
        private readonly List<BlastState> blasts=new List<BlastState>();
        private Material material;
        internal void Launch(SusanooCleave.Strike strike)
        {
            if(strike.form!=5)return;
            Add(strike,Find.TickManager.TicksGame+SusanooCleave.Windup(strike));
        }
        internal void Restore(SusanooCleave.Strike strike)
        {
            if(strike.step<0||strike.step>=SusanooCleave.WaveSteps)return;
            Add(strike,strike.impactTick>=0?strike.impactTick:strike.dueTick-strike.step*SusanooCleave.TickInterval(strike));
        }
        private void Add(SusanooCleave.Strike strike,int start)
        {
            SusanooCleave.EnsureArcLimits(strike);
            if(strike.laneLimits?.Count!=SusanooCleave.ArcSegments+1)return;
            if(waves.Count>=32){UnityEngine.Object.Destroy(waves[0].mesh);waves.RemoveAt(0);}
            waves.Add(new WaveState{strike=strike,origin=strike.origin.ToVector3Shifted(),direction=strike.direction,start=start,limits=strike.laneLimits.ToArray(),palette=SusanooPalette.ForPawn(strike.caster)});
        }
        internal void Blast(IntVec3 center,float radius,int now,SusanooPalette palette)
        {
            if(blasts.Count>=64){UnityEngine.Object.Destroy(blasts[0].mesh);blasts.RemoveAt(0);}
            blasts.Add(new BlastState{center=center,radius=radius,start=now,palette=palette});
        }
        private static void Upload(Mesh mesh,NinjutsuSystem.EdoMeshData d)
        {
            mesh.Clear();mesh.SetVertices(d.vertices);mesh.SetColors(d.colors);mesh.SetTriangles(d.triangles,0);mesh.RecalculateBounds();
        }
        internal void Draw(Map map)
        {
            int now=Find.TickManager.TicksGame;
            if(material==null)material=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
            for(int i=waves.Count-1;i>=0;i--)
            {
                var s=waves[i];float p=(now-s.start)/(float)SusanooEnergyGeometry.Duration(s.strike);
                if(p>=1f||now<s.start-SusanooCleave.Windup(s.strike))
                {UnityEngine.Object.Destroy(s.mesh);waves.RemoveAt(i);continue;}
                if(p<0||map.fogGrid?.IsFogged(s.origin.ToIntVec3())==true)continue;
                Vector3 at=s.origin;at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.04f;
                if(s.lastLimits<0||now-s.lastLimits>=SusanooCleave.TickInterval(s.strike))
                {SusanooCleave.RefreshArcLimits(s.strike);s.limits=s.strike.laneLimits.ToArray();s.lastLimits=now;}
                if(s.lastMeshTick!=now){Upload(s.mesh,SusanooEnergyGeometry.Arc(s.direction,p,s.limits,now,s.geometry,s.palette));s.lastMeshTick=now;}
                Graphics.DrawMesh(s.mesh,Matrix4x4.TRS(at,Quaternion.identity,Vector3.one),material,0);
            }
            for(int i=blasts.Count-1;i>=0;i--)
            {
                var s=blasts[i];float p=(now-s.start)/18f;
                if(p<0||p>=1){UnityEngine.Object.Destroy(s.mesh);blasts.RemoveAt(i);continue;}
                if(map.fogGrid?.IsFogged(s.center)==true)continue;
                if(s.lastMeshTick!=now){Upload(s.mesh,SusanooEnergyGeometry.Explosion(p,s.radius,now,s.geometry,s.palette));s.lastMeshTick=now;}
                Vector3 at=s.center.ToVector3Shifted();at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.045f;
                Graphics.DrawMesh(s.mesh,Matrix4x4.TRS(at,Quaternion.identity,Vector3.one),material,0);
            }
        }
        internal void Dispose()
        {foreach(var s in waves)UnityEngine.Object.Destroy(s.mesh);foreach(var s in blasts)UnityEngine.Object.Destroy(s.mesh);waves.Clear();blasts.Clear();}
    }
}
