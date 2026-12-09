using System;
using System.Collections.Generic;
using System.Diagnostics;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    internal sealed partial class FlowCast : IDisposable
    {
        internal readonly FireScene scene;internal readonly Pawn caster;internal readonly string ability;
        internal readonly Vector3 origin,direction,side;internal readonly float unit;
        internal readonly bool demo;internal readonly int startTick;
        internal readonly float pressure;internal bool ready,dirty;
        internal FluidPose Pose=>new FluidPose{origin=new P2(origin.x,origin.z),forward=new P2(direction.x,direction.z),unit=unit,sx=scene.sx,sy=scene.sy};
        internal readonly Mesh mesh=new Mesh();
        readonly FlowMeshUpload225 upload225=new FlowMeshUpload225();
        readonly List<Vector3> positions=new List<Vector3>();readonly List<Color> colors=new List<Color>();
        readonly List<Vector2> uv=new List<Vector2>();readonly List<int> triangles=new List<int>();
        internal int nextStep,nextMask;internal float lastMs;internal int hotCells;int nextMesh;VfxQuality meshQuality;bool hasMesh;
        float[] border225;
        readonly int contactColumns;readonly P2[] flowLines=new P2[96];int lineFrame;
        readonly HashSet<int> blockedWorld=new HashSet<int>();int mapWidth,mapHeight;
        FlowGeometry225 geometry225;int maskVersion225;bool maskReady225;readonly HashSet<int> scanned225=new HashSet<int>();
        readonly FlowSurfaceVertex[] clipA=new FlowSurfaceVertex[12],clipB=new FlowSurfaceVertex[12];
        internal FlowCast(Map map,Pawn caster,string ability,FireKind kind,int level,Vector3 start,Vector3 target,int seed,bool demo,float? strength=null)
        {
            this.caster=caster;this.ability=ability;this.demo=demo;origin=start;direction=target-start;direction.y=0;if(direction.sqrMagnitude<.1f)direction=Vector3.right;direction.Normalize();side=new Vector3(-direction.z,0,direction.x);
            int w=VisualQuality.FireWidth,h=VisualQuality.FireHeight;
            contactColumns=w+(kind==FireKind.Ball?64:32);
            scene=new FireScene(kind,level,seed,w,h,outletPadding:56);unit=Mathf.Max(.01f,Vector3.Distance(start,target)/(scene.tx-scene.sx));startTick=Find.TickManager.TicksGame;nextStep=startTick;
            combatMap=map;snapshot=NinjutsuSystem.BeastNinjutsuBoost.Capture(caster,ability);
            pressure=strength??NinjutsuSystem.ElementalPressure.Strength(caster,NinjutsuSystem.ChakraNature.Fire);
            if(!demo)scene.time=.9f;
            float altitude=AltitudeLayer.Projectile.AltitudeFor()+.02f;
            for(int y=0;y<scene.grid.h;y++)for(int x=0;x<scene.grid.w;x++){Vector3 p=World(x,y);p.y=altitude;positions.Add(p);colors.Add(Color.clear);uv.Add(new Vector2(.5f,.5f));}
            border225=new float[scene.grid.n];
            for(int i=0;i<border225.Length;i++){
                int x=i%scene.grid.w,y=i/scene.grid.w;
                float edge=Mathf.Min(Mathf.Min(x,scene.grid.w-1-x),Mathf.Min(y,scene.grid.h-1-y));
                border225[i]=Mathf.SmoothStep(0,1,Mathf.Clamp01((edge+Mathf.Sin(x*.51f+y*.38f+scene.seed%17)*1.5f)/9f));
            }
            mesh.MarkDynamic();RefreshMask(map);Build();
        }
        internal Vector3 World(float x,float y)=>origin+direction*((x-scene.sx)*unit)+side*((y-scene.sy)*unit);
        P2 Local(Vector3 p){Vector3 v=p-origin;return new P2(Vector3.Dot(v,direction)/unit+scene.sx,Vector3.Dot(v,side)/unit+scene.sy);}
        internal bool Covers(Vector3 p)
        {Vector3 v=p-origin;float x=Vector3.Dot(v,direction)/unit+scene.sx,y=Vector3.Dot(v,side)/unit+scene.sy;return x>=0&&y>=0&&x<scene.grid.w&&y<scene.grid.h;}
        internal bool Expired(int now)=>scene.time>6.5f||now-startTick>600||caster!=null&&(!caster.Spawned||caster.Dead);
        void RefreshMask(Map map)
        {
            var g=scene.grid;mapWidth=map.Size.x;mapHeight=map.Size.z;scanned225.Clear();
            Vector3 a=World(0,0),b=World(g.w-1,0),c=World(0,g.h-1),d=World(g.w-1,g.h-1);
            int x0=Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(c.x,d.x)))-1,x1=Mathf.CeilToInt(Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(c.x,d.x)))+1;
            int z0=Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.z,b.z),Mathf.Min(c.z,d.z)))-1,z1=Mathf.CeilToInt(Mathf.Max(Mathf.Max(a.z,b.z),Mathf.Max(c.z,d.z)))+1;
            for(int z=Mathf.Max(0,z0);z<=Mathf.Min(map.Size.z-1,z1);z++)for(int x=Mathf.Max(0,x0);x<=Mathf.Min(map.Size.x-1,x1);x++)
            {var wall=new IntVec3(x,0,z).GetEdifice(map);if(wall!=null&&(!(wall is Building_Door door)||!door.Open)&&(wall.def.passability==Traversability.Impassable||wall.def.fillPercent>=.9f))scanned225.Add(z*mapWidth+x);}
            bool changed225=!maskReady225||!blockedWorld.SetEquals(scanned225);
            if(changed225){blockedWorld.Clear();blockedWorld.UnionWith(scanned225);maskVersion225++;}
            for(int y=0;y<g.h;y++)for(int x=0;x<g.w;x++)
            {
                Vector3 center=World(x,y);bool blocked=WorldBlocked(Mathf.FloorToInt(center.x),Mathf.FloorToInt(center.z));
                int i=y*g.w+x;g.solid[i]=blocked;if(blocked)g.fuel[i]=g.heat[i]=g.u[i]=g.v[i]=0;
            }
            if(changed225)g.SolidsChanged();maskReady225=true;
        }
        internal void Prepare(Map map,int now)
        {
            ready=now>=nextStep;dirty=false;lastMs=0;if(!ready)return;nextStep=now+3;
            if(now>=nextMask){RefreshMask(map);nextMask=now+12;}
        }
        internal void Simulate(float dt){if(!ready)return;long begin=Stopwatch.GetTimestamp();scene.Step(dt);lastMs+=(float)((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency);}
        internal void Finish(int now){if(!ready&&!dirty)return;long begin=Stopwatch.GetTimestamp();var q=VfxMod.Settings.quality;bool rebuild=now>=nextMesh||meshQuality!=q;Build(rebuild);if(rebuild){nextMesh=now+VisualQuality.MeshInterval(q);meshQuality=q;}if(!demo)ApplyContact(now,.05f);lastMs+=(float)((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency);}
        void Build(bool upload=true)
        {
            var g=scene.grid;hotCells=0;
            if(positions.Count>g.n){positions.RemoveRange(g.n,positions.Count-g.n);colors.RemoveRange(g.n,colors.Count-g.n);uv.RemoveRange(g.n,uv.Count-g.n);}
            float fade=scene.time>5.2f?Mathf.Clamp01((6.5f-scene.time)/1.3f):1;
            for(int i=0;i<g.n;i++)
            {
                float f=g.fuel[i],ht=g.heat[i];if(g.solid[i]||f<.018f||ht<.025f){colors[i]=Color.clear;continue;}
                float border=border225[i];
                float core=Mathf.Clamp01(f*1.6f)*Mathf.Clamp01(ht*1.3f),a=FlowExposure.Alpha(f,ht,fade,border);
                colors[i]=PreviewLook.Fire(new Color(.96f+core*.04f,.188f+core*.72f,.031f+core*.23f,a));hotCells++;
            }
            if(!upload)return;triangles.Clear();int stride=VisualQuality.MeshStride(VfxMod.Settings.quality);
            if(geometry225==null)geometry225=new FlowGeometry225(positions,g.w,g.h);
            foreach(var quad225 in geometry225.Get(stride,maskVersion225,WorldBlocked))
            {
                int i=quad225.i,j=quad225.j,k=quad225.k,l=quad225.l;
                if(colors[i].a+colors[j].a+colors[k].a+colors[l].a<.02f)continue;
                int x0=quad225.x0,x1=quad225.x1,z0=quad225.z0,z1=quad225.z1;bool touches=quad225.touches;
                if(!touches){triangles.Add(i);triangles.Add(k);triangles.Add(j);triangles.Add(j);triangles.Add(k);triangles.Add(l);continue;}
                // Clip boundary quads against real map-cell faces, rather than
                // discarding whole rotated grid quads and exposing stair steps.
                for(int zz=z0;zz<=z1;zz++)for(int xx=x0;xx<=x1;xx++)if(!WorldBlocked(xx,zz))ClipTile(i,k,l,j,xx,zz);
            }
            // Thin streaks are carried by the same velocity field as the flame.
            // They do not run on independent looping sprite animations.
            int count=VisualQuality.FireStreaks(VfxMod.Settings.quality);lineFrame++;
            for(int k=0;k<count;k++)
            {
                P2 p=flowLines[k];if(g.Sample(g.fuel,p.x,p.y)<.12f||g.Blocked(p.x,p.y)||lineFrame%40==k%40)
                {
                    for(int j=0;j<8;j++){p=new P2(2+M.Hash(scene.seed+k*73+lineFrame*331+j*19)*(g.w-4),2+M.Hash(scene.seed+k*151+lineFrame*91+j*277)*(g.h-4));if(g.Sample(g.fuel,p.x,p.y)>.15f)break;}
                }
                P2 velocity=new P2(g.Sample(g.u,p.x,p.y),g.Sample(g.v,p.x,p.y)),end=g.Trace(p,p+velocity*(.05f*FireScene.PlaybackRate));flowLines[k]=end;
                float fuel=g.Sample(g.fuel,end.x,end.y),ht=g.Sample(g.heat,end.x,end.y);if(fuel<.13f||ht<.1f||(end-p).Length<.02f||g.solid[Mathf.Clamp(Mathf.RoundToInt(end.y),0,g.h-1)*g.w+Mathf.Clamp(Mathf.RoundToInt(end.x),0,g.w-1)])continue;
                bool high=VfxMod.Settings.quality==VfxQuality.High;float maxLength=high?1.3f:.65f;
                Vector3 a=World(p.x,p.y),b=World(end.x,end.y),dir=b-a;dir.y=0;float length=dir.magnitude;if(length>maxLength)a=b-dir/length*maxLength;
                if(length<.01f)continue;Vector3 n=new Vector3(-dir.z,0,dir.x).normalized*(high?.026f:.012f);float altitude=AltitudeLayer.Projectile.AltitudeFor()+.021f;a.y=b.y=altitude;
                int i=positions.Count;Color color=PreviewLook.Fire(new Color(1,.92f,.70f,Mathf.Min(high?.72f:.45f,fuel*(high?.8f:.5f))*fade));
                positions.Add(a+n);positions.Add(a-n);positions.Add(b+n);positions.Add(b-n);
                for(int j=0;j<4;j++){colors.Add(color);uv.Add(new Vector2(.5f,.5f));}
                triangles.Add(i);triangles.Add(i+2);triangles.Add(i+1);triangles.Add(i+1);triangles.Add(i+2);triangles.Add(i+3);
            }
            hasMesh=triangles.Count>0;upload225.Upload(mesh,positions,colors,uv,triangles);
        }
        bool WorldBlocked(int x,int z)=>x<0||z<0||x>=mapWidth||z>=mapHeight||blockedWorld.Contains(z*mapWidth+x);
        void ClipTile(int a,int b,int c,int d,int x,int z)
        {
            clipA[0]=SurfaceVertex(a);clipA[1]=SurfaceVertex(b);clipA[2]=SurfaceVertex(c);clipA[3]=SurfaceVertex(d);
            int count=FlowSurfaceClip.Tile(clipA,clipB,x,z);
            if(count<3)return;int first=positions.Count;
            float altitude=positions[a].y;
            for(int k=0;k<count;k++){var p=clipA[k];positions.Add(new Vector3(p.x,altitude,p.z));colors.Add(new Color(p.r,p.g,p.b,p.a));uv.Add(new Vector2(.5f,.5f));}
            for(int k=1;k<count-1;k++){triangles.Add(first);triangles.Add(first+k);triangles.Add(first+k+1);}
        }
        FlowSurfaceVertex SurfaceVertex(int i)
        {var p=positions[i];var c=colors[i];float weight=scene.grid.solid[i]?0:1;return new FlowSurfaceVertex{x=p.x,z=p.z,r=c.r*weight,g=c.g*weight,b=c.b*weight,a=c.a*weight,support=weight};}
        internal void Draw(Material material){if(hasMesh)Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0);}
        internal void RefreshVisuals()=>Build();
        public void Dispose(){EndAudio();UnityEngine.Object.Destroy(mesh);}
    }
    public sealed class FlowMap : MapComponent
    {
        readonly List<FlowCast> casts=new List<FlowCast>();Material material;int serial;
        public int ActiveCount=>casts.Count;public float LastUpdateMs{get;private set;}
        internal FlowCast Latest=>casts.Count==0?null:casts[casts.Count-1];
        public float SteadyMeanMs=>samples>0?totalMs/samples:0;public float SteadyMaxMs{get;private set;}float totalMs;int samples;
        public int LastHotCells{get;private set;}
        public FlowMap(Map map):base(map){}
        public static readonly string[] Abilities={"NS_GreatFireball","NS_PhoenixFire","NS_GreatFireAnnihilation","NS_GreatFireDestruction","NS_FireDragonFlame","NS_FlameBullet"};
        public static readonly string[] Names={"豪火球","凤仙火","豪火灭却","豪火灭失","火龙炎弹","火焰弹"};
        public static bool Kind(string id,out FireKind kind){int i=Array.IndexOf(Abilities,id);kind=(FireKind)Math.Max(0,i);return i>=0;}
        public void Begin(Pawn pawn,string id,Vector3 target,int level,bool demo=false)
        {
            if(pawn?.Spawned!=true||pawn.Map!=map||!Kind(id,out FireKind kind))return;
            int now=Find.TickManager.TicksGame;
            for(int i=casts.Count-1;i>=0;i--)if(casts[i].caster==pawn&&casts[i].ability==id&&now-casts[i].startTick<4)return;
            if(casts.Count>=4){casts[0].Dispose();casts.RemoveAt(0);}
            int seed=unchecked(now*1103515245^pawn.thingIDNumber*7919^++serial*1723);
            casts.Add(new FlowCast(map,pawn,id,kind,level,pawn.DrawPos,target,seed,demo));
            if(NinjutsuSystem.NinjaLaunchArguments216.Passed("flowfiretest"))Log.Message($"[FireFlow] BEGIN {id} level={level} size={FireScene.Size(level):F2} seed={seed} demo={demo}");
        }
        internal bool Covers(Vector3 position){foreach(var c in casts)if(!c.demo&&c.Covers(position))return true;return false;}
        public void ClearAll(){foreach(var c in casts)c.Dispose();casts.Clear();}
        internal void RefreshVisuals(){foreach(var c in casts)c.RefreshVisuals();}
        internal void BeginBenchmark(Pawn pawn,Vector3 target){casts.Add(new FlowCast(map,pawn,"NS_GreatFireAnnihilation",FireKind.Sea,3,pawn.Position.ToVector3Shifted(),target,431,false));}
        internal void BeginWindTest(Pawn pawn,Vector3 target,float strength){casts.Add(new FlowCast(map,pawn,"NS_FlameBullet",FireKind.Jet,3,pawn.Position.ToVector3Shifted(),target,431,false,strength));}
        internal void Collect(int now,List<FlowCast> result)
        {
            LastUpdateMs=0;LastHotCells=0;
            for(int i=casts.Count-1;i>=0;i--)
            {
                var c=casts[i];if(c.Expired(now)){c.Dispose();casts.RemoveAt(i);continue;}
                result.Add(c);
            }
        }
        internal void Metrics(int now){foreach(var c in casts){LastUpdateMs+=c.lastMs;LastHotCells+=c.hotCells;if(c.lastMs>0&&now-c.startTick>18){totalMs+=c.lastMs;samples++;SteadyMaxMs=Math.Max(SteadyMaxMs,c.lastMs);}}}
        public override void MapComponentDraw()
        {
            if(Find.CurrentMap!=map||casts.Count==0)return;
            material??=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
            foreach(var c in casts)c.Draw(material);
        }
        public override void MapRemoved(){ClearAll();}
    }
}
