using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class BeastBombPresentation
    {
        public const float ParticleLifetime=.42f;
        public const int BlastLifetime=180;
        public static float Progress(int now,int start,int duration)=>Mathf.Clamp01((now-start)/(float)Mathf.Max(1,duration));
        public static float ChargeDiameter(float maximum,float progress)=>maximum*Mathf.Lerp(.18f,1f,Mathf.SmoothStep(0,1,progress));
        public static Vector3 ChargeCenter(Vector3 drawPos,IntVec3 origin,IntVec3 target,float diameter)
        {
            Vector3 direction=(target-origin).ToVector3().Yto0().normalized;
            if(direction.sqrMagnitude<.001f)direction=Vector3.forward;
            return drawPos+direction*(.8f+diameter*.55f);
        }
        public static Vector3 InwardVelocity(Vector3 source,Vector3 center)=>(center-source).Yto0()/ParticleLifetime;
        public static float BlastRadius(float radius,int age)=>radius*Mathf.Lerp(.05f,1.35f,1f-Mathf.Pow(1f-Mathf.Clamp01(age/120f),2));
        public static float BlastOpacity(int age)=>1f-Mathf.SmoothStep(0,1,Mathf.Clamp01((age-45f)/135f));
        // A filled disc and annular ring provide a clear opaque core and rim.
        // Mesh data are generated once, shared by all charges and projectiles.
        public static Vector3[] DiscVertices(int segments)
        {
            var points=new Vector3[segments+2];
            for(int i=0;i<=segments;i++)
            { float angle=i*Mathf.PI*2f/segments;points[i+1]=new Vector3(Mathf.Cos(angle)*.5f,0,Mathf.Sin(angle)*.5f); }
            return points;
        }
        public static int[] DiscTriangles(int segments)
        {
            var triangles=new int[segments*3];
            for(int i=0;i<segments;i++){triangles[i*3]=0;triangles[i*3+1]=i+2;triangles[i*3+2]=i+1;}
            return triangles;
        }
    }

    [StaticConstructorOnStartup]
    public static class BeastBombVisual
    {
        private static readonly Mesh disc,ring;
        private static readonly Material[] pressure=new Material[16],fire=new Material[16],flash=new Material[16];
        static BeastBombVisual()
        {
            disc=CreateMesh(BeastBombPresentation.DiscVertices(64),BeastBombPresentation.DiscTriangles(64));
            disc.name="Beast blast core";ring=CreateRing(.91f,1f,360);
            for(int i=0;i<16;i++)
            {
                float alpha=(i+1)/16f;
                pressure[i]=Mat(new Color(1,.94f,.74f,.85f*alpha));
                fire[i]=Mat(new Color(1,.26f,.025f,.66f*alpha));
                flash[i]=Mat(new Color(1,.96f,.79f,.88f*alpha));
            }
        }
        private static Material Mat(Color color)=>MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,color);
        private static Mesh CreateMesh(Vector3[] vertices,int[] triangles)
        {
            var colors=new Color[vertices.Length];var uv=new Vector2[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            { colors[i]=Color.white;uv[i]=new Vector2(vertices[i].x+.5f,vertices[i].z+.5f); }
            var mesh=new Mesh { vertices=vertices,triangles=triangles,colors=colors,uv=uv };
            mesh.RecalculateBounds();return mesh;
        }
        private static Mesh CreateRing(float inner,float outer,float arc)
        {
            const int count=96;var vertices=new Vector3[(count+1)*2];var triangles=new int[count*6];
            for(int i=0;i<=count;i++)
            {
                float angle=i*arc*Mathf.Deg2Rad/count;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*.5f;
                vertices[i*2]=radial*inner;vertices[i*2+1]=radial*outer;
                if(i==count)continue;
                int a=i*2,b=a+2,t=i*6;
                triangles[t]=a;triangles[t+1]=b;triangles[t+2]=a+1;
                triangles[t+3]=a+1;triangles[t+4]=b;triangles[t+5]=b+1;
            }
            return CreateMesh(vertices,triangles);
        }
        private static void Draw(Mesh mesh,Material material,Vector3 center,float x,float z,float angle=0,float layer=0)
        {
            center.y=AltitudeLayer.MoteOverhead.AltitudeFor()+layer*.001f;
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(center,Quaternion.AngleAxis(angle,Vector3.up),new Vector3(x,1,z)),material,0);
        }
        public static void DrawOrb(Vector3 center,float diameter,int tick)
        { BeastChakraOrbVisual.DrawBall(center,diameter,tick); }
        public static void DrawBlast(Vector3 center,float radius,int age)
        {
            float opacity=BeastBombPresentation.BlastOpacity(age);
            if(opacity<=.005f)return;
            int index=Mathf.Clamp(Mathf.CeilToInt(opacity*16)-1,0,15);
            float size=BeastBombPresentation.BlastRadius(radius,age)*2;
            Draw(ring,pressure[index],center,size,size,0,0);
            Draw(ring,fire[index],center,size*.92f,size*.92f,0,1);
            if(age<36)
            {
                int coreIndex=Mathf.Clamp(Mathf.CeilToInt((1f-age/36f)*16)-1,0,15);
                float body=radius*Mathf.Lerp(.3f,1.3f,Mathf.Clamp01(age/24f));
                Draw(disc,fire[coreIndex],center,body*1.2f,body*1.2f,0,2);
                Draw(disc,flash[coreIndex],center,body,body,0,3);
            }
        }
    }

    public sealed class MapComponent_BeastBombVisuals : MapComponent
    {
        private sealed class Charge
        {
            internal Pawn pawn;
            internal Vector3 center;
            internal IntVec3 aim;
            internal float diameter, maximum, warningRadius;
            internal int lastTick;
        }
        private sealed class Impact { internal IntVec3 cell;internal float radius;internal int born; }
        private readonly Dictionary<int,Charge> charges=new Dictionary<int,Charge>();
        private readonly List<Impact> impacts=new List<Impact>();
        private readonly List<int> expired=new List<int>();
        public MapComponent_BeastBombVisuals(Map map):base(map) { }
        public void TrackCharge(Pawn pawn,TailedBeastRecord record)
        {
            var s=record.reservoir;var p=BeastHostProfiles.Get(record.tails);
            IntVec3 aim=s.bombTarget?.Spawned==true&&s.bombTarget.Map==map?s.bombTarget.Position:s.bombCell;
            Track(pawn, aim, BeastBombTuning.Diameter(p.BombDiameter,s.bombVolley), 0f, s.chargeStart, s.chargeTotal);
        }
        internal void TrackWildCharge(Pawn pawn, IntVec3 aim, float diameter, float radius, int start, int ticks) =>
            Track(pawn, aim, diameter, radius, start, ticks);
        internal void StopWildCharge(Pawn pawn) => charges.Remove(pawn.thingIDNumber);

        private void Track(Pawn pawn, IntVec3 aim, float maximum, float warningRadius, int start, int ticks)
        {
            int now = Find.TickManager.TicksGame;
            if(!charges.TryGetValue(pawn.thingIDNumber,out var charge))
            { charge=new Charge { pawn=pawn };charges[pawn.thingIDNumber]=charge; }
            charge.center=JinchurikiHost.BombMuzzle(pawn,aim,maximum);
            charge.aim = aim;
            charge.warningRadius = warningRadius;
            float progress=BeastBombPresentation.Progress(now,start,ticks);
            charge.diameter=BeastBombPresentation.ChargeDiameter(maximum,progress);charge.maximum=maximum;charge.lastTick=now;
        }
        public void Blast(IntVec3 cell,float radius)
        {
            int now=Find.TickManager.TicksGame;Impact existing=null;
            foreach(var impact in impacts)
                if(now-impact.born<90&&impact.cell.InHorDistOf(cell,3f)){existing=impact;break;}
            if(existing==null)
            {
                if(impacts.Count>=12)impacts.RemoveAt(0);
                existing=new Impact { cell=cell };impacts.Add(existing);
            }
            existing.radius=Mathf.Max(existing.radius,radius);existing.born=now;
            FleckMaker.Static(cell,map,FleckDefOf.ExplosionFlash,radius*1.4f);
            for(int i=0;i<40;i++)
            {
                float angle=i*Mathf.PI*2/40;Vector3 radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                Vector3 at=cell.ToVector3Shifted()+radial*radius*Rand.Range(.2f,.85f);
                if(!at.ToIntVec3().InBounds(map))continue;
                var data=FleckMaker.GetDataStatic(at,map,FleckDefOf.DustPuffThick,Rand.Range(2f,4.5f));
                data.instanceColor=new Color(.32f,.23f,.22f,.85f);data.velocityAngle=angle*Mathf.Rad2Deg;
                data.velocitySpeed=Rand.Range(2f,5f);map.flecks.CreateFleck(data);
            }
        }
        public override void MapComponentTick()
        {
            int now=Find.TickManager.TicksGame;expired.Clear();
            foreach(var pair in charges)if(now-pair.Value.lastTick>2)expired.Add(pair.Key);
            foreach(int id in expired)charges.Remove(id);
            for(int i=impacts.Count-1;i>=0;i--)if(now-impacts[i].born>=BeastBombPresentation.BlastLifetime)impacts.RemoveAt(i);
        }
        public override void MapComponentDraw()
        {
            int now=Find.TickManager.TicksGame;
            foreach(var charge in charges.Values)
            {
                if (!charge.pawn.Spawned || charge.pawn.Map != map || now - charge.lastTick > 2) continue;
                if (charge.warningRadius > 0f)
                {
                    Vector3 marker = charge.aim.ToVector3Shifted();
                    marker.y = AltitudeLayer.MetaOverlays.AltitudeFor();
                    GenDraw.DrawCircleOutline(marker, charge.warningRadius);
                }
                else if (!(JinchurikiHost.Record(charge.pawn)?.reservoir.queuedBombs > 0)) continue;
                BeastChakraOrbVisual.DrawCharge(charge.center,charge.diameter,charge.maximum,now);
            }
            foreach(var impact in impacts)BeastBombVisual.DrawBlast(impact.cell.ToVector3Shifted(),impact.radius,now-impact.born);
        }
    }
}
