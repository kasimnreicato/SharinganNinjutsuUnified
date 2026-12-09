using System;
using System.Collections.Generic;
using System.Diagnostics;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    internal sealed class WaterCast:IDisposable
    {
        internal readonly WaterScene scene;internal readonly Pawn caster;internal readonly string ability;internal readonly bool demo;
        internal readonly Vector3 origin,direction,side;internal readonly float unit;internal readonly int startTick;
        internal readonly float pressure;internal bool ready,dirty;
        internal FluidPose Pose=>new FluidPose{origin=new P2(origin.x,origin.z),forward=new P2(direction.x,direction.z),unit=unit,sx=scene.sx,sy=scene.sy};
        readonly Map map;readonly float visualRadius;readonly Thing explicitTarget;readonly NinjutsuCastSnapshot snapshot;readonly Mesh mesh=new Mesh();
        readonly List<Vector3> vertices=new List<Vector3>();readonly List<Color> colors=new List<Color>();readonly List<Vector2> uv=new List<Vector2>();readonly List<int> indices=new List<int>();
        readonly WaterProjectile shot;
        readonly bool sustained;
        int quietFrames;
        readonly FluidAppearance appearance;readonly FlowMeshUpload225 upload225=new FlowMeshUpload225();
        FlowGeometry225 geometry225;int maskVersion225;bool maskReady225;readonly HashSet<int> scanned225=new HashSet<int>();
        readonly FlowSurfaceVertex[] clipA=new FlowSurfaceVertex[12],clipB=new FlowSurfaceVertex[12];readonly HashSet<int> walls=new HashSet<int>();
        readonly Dictionary<int,float> coverage=new Dictionary<int,float>();readonly Dictionary<Thing,float> touched=new Dictionary<Thing,float>(),dealt=new Dictionary<Thing,float>();readonly HashSet<Pawn> pushed=new HashSet<Pawn>();
        readonly HashSet<int> shallowWaterCells=new HashSet<int>();
        readonly List<Thing> things=new List<Thing>();int nextStep,nextMask,nextContact,nextMesh;bool audio,impactAudio,hasMesh;float fade=1,visualPending;VfxQuality meshQuality;
        internal float lastMs;internal int damageCalls,wetCalls;internal float firstDamage=-1;internal readonly WaterKind kind;
        internal WaterCast(Map map,Pawn caster,string ability,Vector3 target,int level,WaterKind kind,int seed,bool demo,Thing explicitTarget,Vector3? fixedOrigin=null,float? strength=null,float visualRadius=0)
        {
            this.map=map;this.caster=caster;this.ability=ability;this.demo=demo;this.explicitTarget=explicitTarget;this.kind=kind;this.visualRadius=visualRadius;snapshot=BeastNinjutsuBoost.Capture(caster,ability);
            pressure=strength??ElementalPressure.Strength(caster,ChakraNature.Water);
            origin=fixedOrigin??caster.DrawPos;direction=target-origin;direction.y=0;if(direction.sqrMagnitude<.1f)direction=Vector3.right;direction.Normalize();side=new Vector3(-direction.z,0,direction.x);
            int w=VisualQuality.WaterWidth,h=VisualQuality.WaterHeight;
            if(kind==WaterKind.Ring)w=h;
            sustained=kind==WaterKind.Wave||kind==WaterKind.Jet;
            scene=new WaterScene(kind,level,seed,w,h,true){externalBullet=kind==WaterKind.Bullet};
            appearance=new FluidAppearance(scene.jet.n);
            unit=kind==WaterKind.Ring?visualRadius/(scene.jet.h*.5f-9):Math.Max(.075f,Math.Min(.4f,Vector3.Distance(origin,target)/(scene.tx-scene.sx)));
            startTick=nextStep=Find.TickManager.TicksGame;if(!demo||kind==WaterKind.Ring)scene.time=.65f;
            mesh.MarkDynamic();for(int y=0;y<scene.jet.h;y++)for(int x=0;x<scene.jet.w;x++){vertices.Add(World(x+.5f,y+.5f));colors.Add(Color.clear);uv.Add(new Vector2(.5f,.5f));}
            RefreshMask();
            if(kind==WaterKind.Bullet)
            {
                var obstacles=new List<WaterShotWall>();
                foreach(int key in walls)
                {
                    int wx=key%map.Size.x,wz=key/map.Size.x;
                    obstacles.Add(new WaterShotWall(wx+.5f,wz,wx+.5f,wz+1,1));
                }
                shot=new WaterProjectile(new P2(origin.x,origin.z),new P2(target.x,target.z),
                    1,1,level,1,obstacles.ToArray(),unit/.8f);
            }
            Build();
        }
        internal Vector3 World(float x,float y){Vector3 p=origin+direction*((x-scene.sx)*unit)+side*((y-scene.sy)*unit);p.y=AltitudeLayer.Projectile.AltitudeFor()+.015f;return p;}
        bool Blocked(int x,int z)=>x<0||z<0||x>=map.Size.x||z>=map.Size.z||walls.Contains(z*map.Size.x+x);
        internal bool Expired(int now)=>
            (sustained?quietFrames>=5||scene.time>scene.End+10f:scene.time>scene.End+1.5f)||now-startTick>4000;

        private P2 WaterWorld(float x,float y)
        {
            Vector3 p=World(x,y);
            return new P2(p.x,p.z);
        }

        private P2 WallNormal(P2 point)
        {
            int x=Mathf.FloorToInt(point.x),z=Mathf.FloorToInt(point.y);
            float nearest=unit*unit*12;
            P2 normal=default;
            void Edge(P2 a,P2 b,P2 facing)
            {
                P2 line=b-a,relative=point-a;
                float along=M.Clamp(relative.x*line.x+relative.y*line.y);
                P2 offset=relative-line*along;
                float dist=offset.x*offset.x+offset.y*offset.y;
                if(dist>=nearest||offset.x*facing.x+offset.y*facing.y<-.0001f)return;
                nearest=dist;
                normal=dist>1e-7f?offset.Unit:facing;
            }
            for(int dz=-2;dz<=2;dz++)
            for(int dx=-2;dx<=2;dx++)
            {
                int cx=x+dx,cz=z+dz;
                if(!Blocked(cx,cz))continue;
                if(!Blocked(cx-1,cz))Edge(new P2(cx,cz),new P2(cx,cz+1),new P2(-1,0));
                if(!Blocked(cx+1,cz))Edge(new P2(cx+1,cz),new P2(cx+1,cz+1),new P2(1,0));
                if(!Blocked(cx,cz-1))Edge(new P2(cx,cz),new P2(cx+1,cz),new P2(0,-1));
                if(!Blocked(cx,cz+1))Edge(new P2(cx,cz+1),new P2(cx+1,cz+1),new P2(0,1));
            }
            return normal;
        }
        void RefreshMask()
        {
            scanned225.Clear();var g=scene.jet;Vector3 a=World(0,0),b=World(g.w,0),c=World(0,g.h),d=World(g.w,g.h);
            int x0=Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(c.x,d.x)))-1,x1=Mathf.CeilToInt(Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(c.x,d.x)))+1;
            int z0=Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.z,b.z),Mathf.Min(c.z,d.z)))-1,z1=Mathf.CeilToInt(Mathf.Max(Mathf.Max(a.z,b.z),Mathf.Max(c.z,d.z)))+1;
            for(int z=Math.Max(0,z0);z<=Math.Min(map.Size.z-1,z1);z++)for(int x=Math.Max(0,x0);x<=Math.Min(map.Size.x-1,x1);x++)
            {var wall=new IntVec3(x,0,z).GetEdifice(map);if(wall!=null&&(!(wall is Building_Door door)||!door.Open)&&(wall.def.passability==Traversability.Impassable||wall.def.fillPercent>=.9f))scanned225.Add(z*map.Size.x+x);}
            bool changed225=!maskReady225||!walls.SetEquals(scanned225);
            if(changed225){walls.Clear();walls.UnionWith(scanned225);maskVersion225++;}
            if(changed225)
            {
                bool hasSolid=false;
                for(int y=0;y<g.h;y++)
                for(int x=0;x<g.w;x++)
                {
                    Vector3 p=World(x+.5f,y+.5f);
                    bool solid=Blocked(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.z));
                    g.solid[y*g.w+x]=solid;
                    hasSolid|=solid;
                }
                scene.SolidsChanged();
                P2 forward=new P2(direction.x,direction.z), lateral=new P2(side.x,side.z);
                scene.jetWall=g.wallBoundary=hasSolid
                    ?new WaterWallBoundary(g,WallNormal,WaterWorld,forward,lateral,unit,unit):null;
                scene.poolWall=scene.pool.wallBoundary=hasSolid
                    ?new WaterWallBoundary(scene.pool,WallNormal,(x,y)=>WaterWorld(x*2,y*2),forward,lateral,unit*2,unit*2):null;
            }
            maskReady225=true;
        }
        internal void Prepare(int now,bool force)
        {
            lastMs=0;dirty=false;ready=force||now>=nextStep;if(!ready)return;nextStep=now+(scene.time<12||force?3:6);
            if(now>=nextMask){RefreshMask();nextMask=now+30;}
        }
        internal void Simulate(float dt,bool deferVisuals=false)
        {
            if(!ready)return;
            long begin=Stopwatch.GetTimestamp();
            float active=dt;
            if(shot!=null)
            {
                float finish=scene.time+dt;
                active=shot.Advance(finish-.65f,dt,scene,WaterWorld,unit,unit);
                scene.time=finish-active;
            }
            float step=active*.5f;
            for(int slice=0;slice<2&&step>0;slice++)
            {
                scene.Step(step,false);
                if(scene.jetWall!=null)
                {
                    scene.jetWall.CarryAlongFace(scene.jet,step);
                    scene.poolWall.CarryAlongFace(scene.pool,step);
                    scene.jet.Refresh();
                    scene.pool.Refresh();
                }
                if(sustained&&scene.time>scene.End)
                {
                    float dry=WMath.Smooth(.45f,1.8f,scene.time-scene.End);
                    if(dry>0)
                    {
                        DryWater(scene.jet,step*dry,.78f);
                        DryWater(scene.pool,step*dry,1.56f);
                    }
                }
            }
            if(deferVisuals)visualPending+=dt;
            else scene.UpdateVisuals(dt,2);
            lastMs+=(float)((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency);
        }

        private void DryWater(WaterLayer layer,float dt,float referenceScale)
        {
            for(int i=0;i<layer.n;i++)
            {
                float depth=layer.depth[i];
                if(depth<=0)continue;
                float speed=WMath.Len(layer.u[i],layer.v[i])*referenceScale;
                float moving=WMath.Smooth(1.05f,5.4f,speed);
                float shallow=1-WMath.Smooth(.035f,.30f,depth);
                float remaining=WMath.Exp(-dt*(.12f+.46f*shallow+1.34f*(1-moving)));
                layer.depth[i]*=remaining;
                layer.qx[i]*=remaining;
                layer.qy[i]*=remaining;
                scene.evaporated+=(1-remaining)*depth*(layer==scene.pool?4:1);
            }
        }
        internal void Finish(int now)
        {
            if(!ready&&!dirty)return;long begin=Stopwatch.GetTimestamp();if(visualPending>0){scene.UpdateVisuals(visualPending,2);visualPending=0;}else if(dirty)scene.UpdateSurface();
            // Persistent, spreading water after supply stops. Its late drying is
            // explicitly separate from mass-conserving flight/contact transport.
            fade=sustained?1:Mathf.Clamp01((scene.End+1.5f-scene.time)/1.5f);var q=VfxMod.Settings.quality;bool rebuild=now>=nextMesh||meshQuality!=q;Build(rebuild);if(rebuild){nextMesh=now+VisualQuality.MeshInterval(q);meshQuality=q;}if(!demo&&now>=nextContact){Contact(now);nextContact=now+12;}
            lastMs+=(float)((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency);
        }
        void Build(bool upload=true)
        {
            if(!upload)return;
            var g=scene.jet;int n=g.n;var quality=VfxMod.Settings.quality;if(vertices.Count>n){vertices.RemoveRange(n,vertices.Count-n);colors.RemoveRange(n,colors.Count-n);uv.RemoveRange(n,uv.Count-n);}
            appearance.Water(scene);
            for(int i=0;i<n;i++)
            {
                float cutoff=1f;
                if(visualRadius>0)
                {
                    float radius=WMath.Len(i%g.w+.5f-scene.sx,i/g.w+.5f-scene.sy)*unit;
                    cutoff=1-WMath.Smooth(visualRadius*.95f,visualRadius*1.14f,radius);
                }
                Color color=appearance.WaterColor(scene,i,fade,cutoff,ability);
                if(shot!=null&&!g.solid[i])
                {
                    Vector3 p=vertices[i];
                    Color flight=shot.Shade(new P2(p.x,p.z));
                    if(flight.a>0)color=flight;
                }
                colors[i]=PreviewLook.Water(color);
            }
            indices.Clear();
            int stride=VisualQuality.MeshStride(quality);
            if(geometry225==null)geometry225=new FlowGeometry225(vertices,g.w,g.h);
            foreach(var quad225 in geometry225.Get(stride,maskVersion225,Blocked))
            {
                int i=quad225.i,j=quad225.j,k=quad225.k,l=quad225.l;
                if(colors[i].a+colors[j].a+colors[k].a+colors[l].a<.015f)continue;
                int x0=quad225.x0,x1=quad225.x1,z0=quad225.z0,z1=quad225.z1;bool touches=quad225.touches;
                if(!touches){indices.Add(i);indices.Add(k);indices.Add(j);indices.Add(j);indices.Add(k);indices.Add(l);}
                else for(int zz=z0;zz<=z1;zz++)for(int xx=x0;xx<=x1;xx++)if(!Blocked(xx,zz))Clip(i,k,l,j,xx,zz);
            }
            AppendParticles(quality);
            hasMesh=indices.Count>0;
            if(sustained&&scene.time>scene.End+1.8f)quietFrames=hasMesh?0:quietFrames+1;
            upload225.Upload(mesh,vertices,colors,uv,indices);
        }
        void AppendParticles(VfxQuality quality)
        {
            if(fade<=.02f)return;
            bool waterfall=ability=="NS_GreatWaterfall";
            bool jetArt=ability=="NS_WaterCuttingWave"||kind==WaterKind.Jet;
            float baseY=AltitudeLayer.Projectile.AltitudeFor()+.018f;
            const int vertexBudget=62000;

            // 1. Flow-advected whitewater ribbons (scene.trails)
            int trailLimit=VisualQuality.WaterTrails(quality);
            int trailCount=scene.trails.Count;
            if(trailLimit>0&&trailCount>0&&vertices.Count<vertexBudget)
            {
                int draw=Math.Min(trailLimit,trailCount);
                float trailY=baseY+.002f;
                for(int t=0;t<draw;t++)
                {
                    var tr=scene.trails[t*trailCount/draw];
                    if(tr.count<2||tr.life<=.01f)continue;
                    float lifeFade=WMath.Smooth(0,.16f,tr.age)*(1-WMath.Smooth(.55f,1f,tr.age/tr.life))*fade;
                    if(lifeFade<=.02f)continue;
                    if(vertices.Count+(tr.count+1)*2>vertexBudget)break;
                    float widthScale=unit*(jetArt?1.35f:waterfall?1.65f:1.25f)*Mathf.Max(.08f,tr.width)*2.4f;
                    int segs=tr.count;
                    int first=vertices.Count;
                    int added=0;
                    for(int s=0;s<=segs;s++)
                    {
                        P2 gp=s<segs?tr.history[s]:new P2(tr.x,tr.y);
                        if(visualRadius>0&&WMath.Len(gp.x-scene.sx,gp.y-scene.sy)*unit>visualRadius*1.08f)break;
                        Vector3 wp=World(gp.x,gp.y);
                        wp.y=trailY;
                        P2 gpNext=s<segs?(s+1<segs?tr.history[s+1]:new P2(tr.x,tr.y)):gp;
                        P2 gpPrev=s>0?tr.history[s-1]:gp;
                        Vector3 tangent=World(gpNext.x,gpNext.y)-World(gpPrev.x,gpPrev.y);
                        tangent.y=0f;
                        if(tangent.sqrMagnitude<1e-6f)tangent=direction;
                        else tangent.Normalize();
                        Vector3 left=new Vector3(-tangent.z,0f,tangent.x);
                        float along=s/(float)segs;
                        float taper=Mathf.Sin(along*Mathf.PI);
                        float hw=Mathf.Max(.028f,widthScale*(.35f+.65f*taper));
                        Color c=PreviewLook.Water(new Color(
                            jetArt?.86f:.80f,
                            jetArt?.97f:.95f,
                            1.0f,
                            Mathf.Clamp01((.28f+.40f*taper)*lifeFade)));
                        vertices.Add(wp+left*hw);colors.Add(c);uv.Add(new Vector2(.5f,.5f));
                        vertices.Add(wp-left*hw);colors.Add(c);uv.Add(new Vector2(.5f,.5f));
                        added++;
                    }
                    for(int s=0;s<added-1;s++)
                    {
                        int a=first+s*2,b=a+1,c=a+2,d=a+3;
                        indices.Add(a);indices.Add(c);indices.Add(b);
                        indices.Add(b);indices.Add(c);indices.Add(d);
                    }
                }
            }

            // 2. Breaking wave-front whitecap crests (scene.crests)
            int crestLimit=VisualQuality.WaterCrests(quality);
            int crestCount=scene.crests.Count;
            if(crestLimit>0&&crestCount>0&&vertices.Count<vertexBudget)
            {
                int draw=Math.Min(crestLimit,crestCount);
                float crestY=baseY+.005f;
                for(int cIdx=0;cIdx<draw;cIdx++)
                {
                    if(vertices.Count+16>vertexBudget)break;
                    var cr=scene.crests[cIdx*crestCount/draw];
                    if(cr.life<=.01f)continue;
                    if(visualRadius>0&&WMath.Len(cr.x-scene.sx,cr.y-scene.sy)*unit>visualRadius*1.08f)continue;
                    float lifeT=cr.age/cr.life;
                    float alpha=WMath.Smooth(0,.14f,lifeT)*(1-WMath.Smooth(.45f,1f,lifeT))*Mathf.Clamp01(.45f+cr.strength*.55f)*fade;
                    if(alpha<=.025f)continue;
                    Vector3 center=World(cr.x,cr.y);
                    center.y=crestY;
                    Vector3 fwd=direction*cr.nx+side*cr.ny;
                    fwd.y=0f;
                    if(fwd.sqrMagnitude<1e-5f)fwd=direction;else fwd.Normalize();
                    Vector3 across=new Vector3(-fwd.z,0f,fwd.x);
                    float span=Mathf.Clamp(cr.r*unit*(waterfall?1.55f:1.25f),.22f,1.65f);
                    float thick=span*(.24f+.16f*(1f-lifeT));
                    const int segs=4;
                    int first=vertices.Count;
                    for(int s=0;s<=segs;s++)
                    {
                        float u=s/(float)segs*2f-1f; // -1..1
                        float arch=1f-u*u;
                        Vector3 lead=center+across*(u*span)+fwd*(arch*thick*.85f);
                        Vector3 wake=center+across*(u*span*.88f)-fwd*(thick*(.65f+.55f*arch));
                        Color cLead=PreviewLook.Water(new Color(.93f,.985f,1.0f,Mathf.Clamp01(alpha*(.78f*arch+.12f))));
                        Color cWake=PreviewLook.Water(new Color(.52f,.88f,.98f,0f));
                        vertices.Add(lead);colors.Add(cLead);uv.Add(new Vector2(.5f,.5f));
                        vertices.Add(wake);colors.Add(cWake);uv.Add(new Vector2(.5f,.5f));
                    }
                    for(int s=0;s<segs;s++)
                    {
                        int a=first+s*2,b=a+1,c=a+2,d=a+3;
                        // lead(+across)->nextLead->wake gives +Y normal
                        indices.Add(a);indices.Add(b);indices.Add(c);
                        indices.Add(b);indices.Add(d);indices.Add(c);
                    }
                }
            }

            // 3. Ballistic 3D splash droplets (scene.drops)
            int dropLimit=VisualQuality.WaterDrops(quality);
            int dropCount=scene.drops.Count;
            if(dropLimit>0&&dropCount>0&&vertices.Count<vertexBudget)
            {
                int draw=Math.Min(dropLimit,dropCount);
                float dropY=baseY+.009f;
                for(int dIdx=0;dIdx<draw;dIdx++)
                {
                    if(vertices.Count+8>vertexBudget)break;
                    var dp=scene.drops[dIdx*dropCount/draw];
                    if(visualRadius>0&&WMath.Len(dp.x-scene.sx,dp.y-scene.sy)*unit>visualRadius*1.12f)continue;
                    float alpha=(1f-WMath.Smooth(.65f,1.4f,dp.age))*fade;
                    if(alpha<=.03f)continue;
                    // Simulate 3D arc height by nudging north (+Z) proportional to dp.z
                    Vector3 pos=World(dp.x,dp.y)+Vector3.forward*(Mathf.Max(0f,dp.z)*unit*.46f);
                    pos.y=dropY;
                    Vector3 vel=direction*dp.vx+side*dp.vy;
                    vel.y=0f;
                    float spd=vel.magnitude;
                    Vector3 dir=spd>.05f?vel/spd:direction;
                    Vector3 left=new Vector3(-dir.z,0f,dir.x);
                    float r=Mathf.Clamp(dp.r*unit*(waterfall?1.65f:1.35f),.055f,.28f);
                    float stretch=r*(1.15f+Mathf.Min(1.6f,spd*.035f));
                    int first=vertices.Count;
                    Color core=PreviewLook.Water(new Color(.88f,.97f,1.0f,Mathf.Clamp01(alpha*.88f)));
                    Color rim=PreviewLook.Water(new Color(.42f,.84f,.98f,Mathf.Clamp01(alpha*.18f)));
                    // Diamond droplet with bright core and soft outer ring (5 verts, 4 tris, +Y normal)
                    vertices.Add(pos);colors.Add(core);uv.Add(new Vector2(.5f,.5f));
                    vertices.Add(pos+dir*stretch);colors.Add(rim);uv.Add(new Vector2(.5f,.5f));
                    vertices.Add(pos-left*r);colors.Add(rim);uv.Add(new Vector2(.5f,.5f));
                    vertices.Add(pos-dir*stretch*1.25f);colors.Add(rim);uv.Add(new Vector2(.5f,.5f));
                    vertices.Add(pos+left*r);colors.Add(rim);uv.Add(new Vector2(.5f,.5f));
                    // Clockwise in XZ (+dir -> -left -> -dir -> +left) => +Y normal
                    indices.Add(first);indices.Add(first+1);indices.Add(first+2);
                    indices.Add(first);indices.Add(first+2);indices.Add(first+3);
                    indices.Add(first);indices.Add(first+3);indices.Add(first+4);
                    indices.Add(first);indices.Add(first+4);indices.Add(first+1);
                }
            }
        }
        FlowSurfaceVertex Vertex(int i){Vector3 p=vertices[i];Color c=colors[i];float w=scene.jet.solid[i]?0:1;return new FlowSurfaceVertex{x=p.x,z=p.z,r=c.r*w,g=c.g*w,b=c.b*w,a=c.a*w,support=w};}
        void Clip(int a,int b,int c,int d,int x,int z)
        {
            clipA[0]=Vertex(a);clipA[1]=Vertex(b);clipA[2]=Vertex(c);clipA[3]=Vertex(d);int count=FlowSurfaceClip.Tile(clipA,clipB,x,z);if(count<3||vertices.Count+count>64000)return;int first=vertices.Count;
            for(int k=0;k<count;k++){var p=clipA[k];vertices.Add(new Vector3(p.x,vertices[a].y,p.z));colors.Add(new Color(p.r,p.g,p.b,p.a));uv.Add(new Vector2(.5f,.5f));}for(int k=1;k<count-1;k++){indices.Add(first);indices.Add(first+k);indices.Add(first+k+1);}
        }
        void Mark(int x,int z,float amount,bool wall=false)
        {if(x<0||z<0||x>=map.Size.x||z>=map.Size.z||wall&&!Blocked(x,z))return;int key=z*map.Size.x+x;if(!coverage.TryGetValue(key,out float old)||amount>old)coverage[key]=amount;}
        internal float At(IntVec3 cell)=>coverage.TryGetValue(cell.z*map.Size.x+cell.x,out float value)?value:0;
        internal bool HasWater(IntVec3 cell)=>coverage.ContainsKey(cell.z*map.Size.x+cell.x);
        void Contact(int now)
        {
            shot?.PreparePassage(scene.time-.65f,.20f);
            coverage.Clear();shallowWaterCells.Clear();touched.Clear();var g=scene.jet;Vector3 furthest=origin;float front=0;
            // Still water remains wet and extinguishes fires, but only the fast
            // moving jet/crest has an attack budget. No delayed target explosion.
            for(int i=0;i<g.n;i++)
            {
                if(g.solid[i])continue;
                Vector3 p=vertices[i];
                float flying=shot?.Passage(new P2(p.x,p.z))??0;
                float depth=scene.surface[i];
                if(depth<.012f&&flying<.025f)continue;
                int ix=i%g.w,iy=i/g.w;
                float edge=Mathf.Min(Mathf.Min(ix,g.w-1-ix),Mathf.Min(iy,g.h-1-iy));
                float leading=scene.frontFoam[i],foam=Math.Max(scene.surfaceFoam[i]*.36f+scene.impact[i]*.25f,leading*.9f);
                int x=Mathf.FloorToInt(p.x),z=Mathf.FloorToInt(p.z);
                if(flying<.025f&&(depth<.018f||
                    Math.Max(WaterSurface.Alpha(depth,foam,edge,fade),leading*.80f*fade*M.Smooth(edge/14))<.025f))
                {
                    // Physical shallow water can douse a fire without expanding
                    // the damage, wet-status or knockback footprint of the cast.
                    if(!Blocked(x,z))shallowWaterCells.Add(z*map.Size.x+x);
                    continue;
                }
                float moving=Math.Max(flying,g.depth[i]*Math.Min(1,WMath.Len(g.u[i],g.v[i])/(18*scene.scale)));
                Mark(x,z,moving);float r=unit*.72f;Mark(Mathf.FloorToInt(p.x-r),z,moving,true);Mark(Mathf.FloorToInt(p.x+r),z,moving,true);Mark(x,Mathf.FloorToInt(p.z-r),moving,true);Mark(x,Mathf.FloorToInt(p.z+r),moving,true);
                float distance=(p-origin).sqrMagnitude;if(distance>front){front=distance;furthest=p;}
            }
            if(front>.5f&&scene.time<scene.End+2){(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(map))?.EffectFlight(this,caster,ability,furthest.ToIntVec3());audio=true;}
            using(BeastNinjutsuBoost.Enter(caster,ability,snapshot))using(NinjutsuWalls204.Enter(caster))using(NinjutsuWalls204.Direct())
            {
                foreach(var pair in coverage)
                {
                    IntVec3 cell=new IntVec3(pair.Key%map.Size.x,0,pair.Key/map.Size.x);if(!FiveElementUtility.Extinguish(cell,map,caster,pressure))continue;
                    things.Clear();things.AddRange(cell.GetThingList(map));foreach(Thing thing in things)
                    {
                        if(thing==caster||thing.Destroyed||!thing.Spawned)continue;
                        if(thing is Pawn pawn){if(pawn.Dead)continue;FiveElementUtility.Wet(pawn,240,caster);wetCalls++;if(thing!=explicitTarget&&!thing.HostileTo(caster))continue;}
                        else if(!(thing is Building)||!thing.def.useHitPoints)continue;
                        if(pair.Value<.045f)continue;if(!touched.TryGetValue(thing,out float previous)||pair.Value>previous)touched[thing]=pair.Value;
                    }
                }
                float cap=ability=="NS_WaterBullet"?62:ability=="NS_WaterCuttingWave"?52:ability=="NS_GreatWaterfall"?106:26;
                foreach(var pair in touched)
                {
                    Thing thing=pair.Key;if(thing.Destroyed||!thing.Spawned)continue;dealt.TryGetValue(thing,out float old);if(old>=cap)continue;
                    float damage=Math.Min(cap-old,cap*Mathf.Clamp01(pair.Value*2)*.2f);if(damage<.2f)continue;dealt[thing]=old+damage;
                    bool hit=FiveElementUtility.Hit(thing,caster,ability,ChakraNature.Water,ability=="NS_WaterCuttingWave"?DamageDefOf.Cut:DamageDefOf.Blunt,damage,ability=="NS_WaterCuttingWave"?.7f:.3f,scene.seed,false);damageCalls++;if(firstDamage<0)firstDamage=scene.time;
                    if(!impactAudio){NinjutsuStageAudio.Impact(caster,ability,thing.Position,map);impactAudio=true;}
                    if(hit&&thing is Pawn pawn&&!pawn.Dead){FiveElementUtility.Wet(pawn,1200,caster);if(ability=="NS_GreatWaterfall"&&pushed.Add(pawn))FiveElementUtility.Push(pawn,origin.ToIntVec3(),pawn.BodySize<=1.5f?6:2,caster);else if(ability=="NS_WaterCuttingWave"&&pushed.Add(pawn))FiveElementUtility.Bleed(pawn,2.5f,600,caster);}
                }
            }
            var pressureMarks=(global::NinjutsuSystem.NinjaMapComponents225.Get<FluidWaterPressure>(map));
            foreach(var pair in coverage)pressureMarks.Track(caster,new IntVec3(pair.Key%map.Size.x,0,pair.Key/map.Size.x),now);
            foreach(int key in shallowWaterCells)
            {
                if(coverage.ContainsKey(key))continue;
                IntVec3 cell=new IntVec3(key%map.Size.x,0,key/map.Size.x);
                FiveElementUtility.ExtinguishWaterFilm(cell,map,pressure);
            }
        }
        internal void Draw(Material material){if(hasMesh)Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0);}
        internal void RefreshVisuals()=>Build();
        public void Dispose(){if(audio)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(map))?.EndEffect(this,caster,ability,origin.ToIntVec3());UnityEngine.Object.Destroy(mesh);}
    }
    public sealed class WaterFlowMap:MapComponent
    {
        readonly List<WaterCast> casts=new List<WaterCast>();Material material;int serial,samples;float totalMs;public float LastMs{get;private set;}public float PeakMs{get;private set;}public float SteadyMaxMs{get;private set;}public float SteadyMeanMs=>samples>0?totalMs/samples:0;public int ActiveCount=>casts.Count;internal WaterCast Latest=>casts.Count>0?casts[casts.Count-1]:null;
        public static readonly string[] Abilities={"NS_WaterBullet","NS_WaterCuttingWave","NS_WaterWildWave","NS_GreatWaterfall"};public static readonly string[] Names={"水弹","水断波","水乱波","大瀑布"};
        public WaterFlowMap(Map map):base(map){}
        public static bool Kind(string id,out WaterKind kind){int i=Array.IndexOf(Abilities,id);kind=i==0?WaterKind.Bullet:i==1?WaterKind.Jet:WaterKind.Wave;return i>=0;}
        public void Begin(Pawn pawn,string id,Vector3 target,int level,bool demo=false,Thing victim=null)
        {
            if(pawn?.Spawned!=true||pawn.Map!=map||!Kind(id,out WaterKind kind))return;int now=Find.TickManager.TicksGame;
            foreach(var c in casts)if(c.caster==pawn&&c.ability==id&&now-c.startTick<4)return;
            if(casts.Count>=8){int ring=casts.FindIndex(c=>c.kind==WaterKind.Ring),drop=ring>=0?ring:0;casts[drop].Dispose();casts.RemoveAt(drop);}casts.Add(new WaterCast(map,pawn,id,target,level,kind,unchecked(now*1103515245^pawn.thingIDNumber*7919^++serial*1723),demo,victim));
            if(NinjutsuSystem.NinjaLaunchArguments216.Passed("flowwatertest"))Log.Message($"[WaterFlow] BEGIN {id} level={level} demo={demo} unit={Latest.unit:F3}");
        }
        internal bool Shockwave(Pawn pawn,float radius)
        {
            if(pawn?.Spawned!=true||pawn.Map!=map||radius<1||casts.Count>=8)return false;
            Vector3 origin=pawn.Position.ToVector3Shifted();
            casts.Add(new WaterCast(map,pawn,"NS_WaterShockwave",origin+Vector3.right,
                NinjutsuCastLevel.Level(pawn,"NS_WaterShockwave"),WaterKind.Ring,unchecked(pawn.thingIDNumber*7919+ ++serial*1723),true,null,origin,visualRadius:radius));
            return true;
        }
        public void ClearAll(){foreach(var c in casts)c.Dispose();casts.Clear();(global::NinjutsuSystem.NinjaMapComponents225.Get<FluidWaterPressure>(map)).ReleaseDry();}
        internal void RefreshVisuals(){foreach(var c in casts)c.RefreshVisuals();}
        internal void BeginBenchmark(Pawn pawn,Vector3 target){casts.Add(new WaterCast(map,pawn,"NS_GreatWaterfall",target,3,WaterKind.Wave,123,false,null,pawn.Position.ToVector3Shifted()));}
        internal void BeginWindTest(Pawn pawn,Vector3 target,float strength){casts.Add(new WaterCast(map,pawn,"NS_WaterCuttingWave",target,3,WaterKind.Jet,123,false,null,pawn.Position.ToVector3Shifted(),strength));}
        public bool Conductive(IntVec3 cell){foreach(var c in casts)if(!c.demo&&c.HasWater(cell))return true;return false;}
        internal void Collect(int now,List<WaterCast> result)
        {
            LastMs=0;bool removed=false;for(int i=casts.Count-1;i>=0;i--){var c=casts[i];if(c.Expired(now)){c.Dispose();casts.RemoveAt(i);removed=true;continue;}result.Add(c);}if(removed)(global::NinjutsuSystem.NinjaMapComponents225.Get<FluidWaterPressure>(map)).ReleaseDry();
        }
        internal void Metrics(int now){foreach(var c in casts){LastMs+=c.lastMs;if(c.lastMs>0&&now-c.startTick>24){totalMs+=c.lastMs;samples++;SteadyMaxMs=Math.Max(SteadyMaxMs,c.lastMs);}}PeakMs=Math.Max(PeakMs,LastMs);}
        public override void MapComponentDraw(){if(Find.CurrentMap!=map||casts.Count==0)return;material??=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);foreach(var c in casts)c.Draw(material);}
        public override void MapRemoved(){ClearAll();}
    }
}
