using System;
using System.Collections.Generic;
using System.Diagnostics;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    internal sealed class WindCast:IDisposable
    {
        internal readonly WindScene scene;internal readonly Pawn caster;internal readonly string ability;internal readonly bool demo;internal readonly int startTick;internal readonly Thing attachment;
        internal readonly Vector3 origin,direction,side;internal readonly float unit,pressure;internal bool dirty;internal float lastMs;
        internal FluidPose Pose=>new FluidPose{origin=new P2(origin.x,origin.z),forward=new P2(direction.x,direction.z),unit=unit,sx=scene.sx,sy=scene.sy};
        readonly Map map;readonly NinjutsuCastSnapshot snapshot;readonly Mesh mesh=new Mesh();readonly FluidAppearance appearance;
        readonly List<Vector3> vertices=new List<Vector3>();readonly List<Color> colors=new List<Color>();readonly List<Vector2> uv=new List<Vector2>();readonly List<int> triangles=new List<int>();
        readonly FlowMeshUpload225 upload225=new FlowMeshUpload225();
        readonly HashSet<int> walls=new HashSet<int>();readonly Dictionary<IntVec3,float> coverage=new Dictionary<IntVec3,float>();readonly Dictionary<Thing,float> dealt=new Dictionary<Thing,float>(),touched=new Dictionary<Thing,float>();readonly Dictionary<Pawn,int> nextPush=new Dictionary<Pawn,int>();readonly List<Thing> cellThings=new List<Thing>();
        FlowGeometry225 geometry225;int maskVersion225;bool maskReady225;readonly HashSet<int> scanned225=new HashSet<int>();
        readonly FlowSurfaceVertex[] clipA=new FlowSurfaceVertex[12],clipB=new FlowSurfaceVertex[12];int nextMask,nextMesh,nextContact;bool hasMesh,audio;VfxQuality meshQuality;
        internal int damageCalls,nativeExtinguished,pushCalls,buildingDamageCalls;internal float firstDamage=-1;
        internal WindCast(Map map,Pawn caster,string ability,WindKind kind,int level,Vector3 origin,Vector3 target,int seed,bool demo,Thing attachment=null,float burstRadius=6,float? strength=null)
        {
            this.map=map;this.caster=caster;this.ability=ability;this.demo=demo;this.origin=origin;this.attachment=attachment;direction=target-origin;direction.y=0;if(direction.sqrMagnitude<.1f)direction=Vector3.right;direction.Normalize();side=new Vector3(-direction.z,0,direction.x);
            scene=kind==WindKind.Gust?new WindScene(kind,level,seed,64,36):new WindScene(kind,level,seed,160,96,outletPadding:kind==WindKind.Burst?0:64);appearance=new FluidAppearance(scene.grid.n);unit=kind==WindKind.Gust?Mathf.Clamp(burstRadius/21,.055f,.21f):kind==WindKind.Burst?Math.Max(.08f,burstRadius/28):Math.Max(.075f,Math.Min(.45f,Vector3.Distance(origin,target)/(scene.tx-scene.sx)));
            pressure=(strength??ElementalPressure.Strength(caster,ChakraNature.Wind))*scene.scale;snapshot=BeastNinjutsuBoost.Capture(caster,ability);startTick=Find.TickManager.TicksGame;
            if((!demo&&kind!=WindKind.Burst)||kind==WindKind.Gust)scene.time=.6f;mesh.MarkDynamic();for(int y=0;y<scene.grid.h;y++)for(int x=0;x<scene.grid.w;x++){vertices.Add(World(x,y));colors.Add(Color.clear);uv.Add(new Vector2(.5f,.5f));}RefreshMask();Build();
        }
        internal Vector3 World(float x,float y){var p=origin+direction*((x-scene.sx)*unit)+side*((y-scene.sy)*unit);p.y=AltitudeLayer.Projectile.AltitudeFor()+.025f;return p;}
        bool Blocked(int x,int z)=>x<0||z<0||x>=map.Size.x||z>=map.Size.z||walls.Contains(z*map.Size.x+x);
        internal bool Expired(int now)=>scene.time>(scene.kind==WindKind.Gust?1.95f:7)||now-startTick>600;
        void RefreshMask()
        {
            var g=scene.grid;scanned225.Clear();Vector3 a=World(0,0),b=World(g.w,0),c=World(0,g.h),d=World(g.w,g.h);
            int x0=Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.x,b.x),Mathf.Min(c.x,d.x)))-1,x1=Mathf.CeilToInt(Mathf.Max(Mathf.Max(a.x,b.x),Mathf.Max(c.x,d.x)))+1,z0=Mathf.FloorToInt(Mathf.Min(Mathf.Min(a.z,b.z),Mathf.Min(c.z,d.z)))-1,z1=Mathf.CeilToInt(Mathf.Max(Mathf.Max(a.z,b.z),Mathf.Max(c.z,d.z)))+1;
            for(int z=Math.Max(0,z0);z<=Math.Min(map.Size.z-1,z1);z++)for(int x=Math.Max(0,x0);x<=Math.Min(map.Size.x-1,x1);x++){var wall=new IntVec3(x,0,z).GetEdifice(map);if(wall!=null&&(!(wall is Building_Door door)||!door.Open)&&(wall.def.passability==Traversability.Impassable||wall.def.fillPercent>=.9f))scanned225.Add(z*map.Size.x+x);}
            bool changed225=!maskReady225||!walls.SetEquals(scanned225);
            if(changed225){walls.Clear();walls.UnionWith(scanned225);maskVersion225++;}
            for(int y=0;y<g.h;y++)for(int x=0;x<g.w;x++){Vector3 p=World(x,y);int i=y*g.w+x;g.solid[i]=Blocked(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.z));if(g.solid[i])g.fuel[i]=g.u[i]=g.v[i]=0;}if(changed225)g.SolidsChanged();maskReady225=true;
        }
        internal void Prepare(int now){lastMs=0;dirty=false;if(now>=nextMask){RefreshMask();nextMask=now+15;}if(attachment!=null&&attachment.Destroyed&&scene.time<5)scene.time=5;}
        internal void PrepareNativeResistance()
        {
            if(demo)return;var g=scene.grid;var bounds=Pose.Bounds(g.w,g.h);
            foreach(var thing in map.listerThings.ThingsOfDef(ThingDefOf.Fire))if(thing is Fire fire&&thing.Spawned)
            {
                var cell=fire.Position;if(cell.x<bounds.minX||cell.x>bounds.maxX||cell.z<bounds.minY||cell.z>bounds.maxY)continue;float other=WindBridge.NativeFireStrength(map,cell,fire.fireSize);if(other<=pressure)continue;
                P2 p=Pose.Local(new P2(cell.x+.5f,cell.z+.5f));int r=Math.Max(1,(int)Math.Ceiling(.7f/unit));
                for(int y=Math.Max(1,(int)p.y-r);y<Math.Min(g.h-1,p.y+r);y++)for(int x=Math.Max(1,(int)p.x-r);x<Math.Min(g.w-1,p.x+r);x++)g.waterOpacity[y*g.w+x]=Math.Max(g.waterOpacity[y*g.w+x],2);g.hasWaterCooling=true;
            }
        }
        internal void Simulate(float dt){long t=Stopwatch.GetTimestamp();scene.Step(dt);lastMs+=(float)((Stopwatch.GetTimestamp()-t)*1000.0/Stopwatch.Frequency);}
        internal void Finish(int now)
        {
            long t=Stopwatch.GetTimestamp();scene.AdvanceTrails(.05f);UpdateCoverage();var q=VfxMod.Settings.quality;if(now>=nextMesh||meshQuality!=q){Build();nextMesh=now+VisualQuality.MeshInterval(q);meshQuality=q;}if(!demo&&now>=nextContact){Contact(now);nextContact=now+9;}
            lastMs+=(float)((Stopwatch.GetTimestamp()-t)*1000.0/Stopwatch.Frequency);
        }
        void UpdateCoverage()
        {
            coverage.Clear();var g=scene.grid;float fade=scene.kind==WindKind.Gust?1-WMath.Smooth(1.04f,1.95f,scene.time):scene.time<5.6f?1:M.Clamp((7-scene.time)/1.4f);
            for(int i=0;i<g.n;i++)
            {
                if(g.solid[i]||g.fuel[i]<.035f||i%g.w>=160)continue;int x=i%g.w,y=i/g.w;var cell=World(x,y).ToIntVec3();if(!cell.InBounds(map))continue;float d=Math.Min(1,g.fuel[i])*fade;Cover(cell,d);
                // Contact the exposed wall face, without filling the solid
                // cell or projecting damage onto the far side of that wall.
                if(scene.CuttingPressure){if(x>0&&g.solid[i-1])Cover(World(x-1,y).ToIntVec3(),d);if(x<g.w-1&&g.solid[i+1])Cover(World(x+1,y).ToIntVec3(),d);if(y>0&&g.solid[i-g.w])Cover(World(x,y-1).ToIntVec3(),d);if(y<g.h-1&&g.solid[i+g.w])Cover(World(x,y+1).ToIntVec3(),d);}
            }
        }
        void Cover(IntVec3 cell,float value){if(cell.InBounds(map)&&(!coverage.TryGetValue(cell,out float old)||value>old))coverage[cell]=value;}
        internal float At(IntVec3 cell)=>coverage.TryGetValue(cell,out float value)?value:0;
        void Contact(int now)
        {
            bool suppressed=false;touched.Clear();foreach(var pair in coverage)
            {
                IntVec3 cell=pair.Key;if(pair.Value<.05f)continue;cellThings.Clear();cellThings.AddRange(cell.GetThingList(map));
                foreach(var thing in cellThings)
                {
                    if(thing is Fire fire)
                    {float strength=WindBridge.NativeFireStrength(map,cell,fire.fireSize);if(pressure*pair.Value>strength){fire.fireSize=Math.Max(0,fire.fireSize-.3f*pair.Value);if(fire.fireSize<=.02f){fire.Destroy(DestroyMode.Vanish);nativeExtinguished++;}}else{SuppressAt(cell,.85f);suppressed=true;}continue;}
                    if(thing==caster||thing.Destroyed||!thing.Spawned||thing is Mote||thing is NinjutsuGroundFire||(!(thing is Pawn)&&!thing.def.useHitPoints))continue;
                    if(thing is Pawn pawn&&pawn.Dead)continue;if(!touched.TryGetValue(thing,out float old)||old<pair.Value)touched[thing]=pair.Value;
                }
            }
            if(suppressed){UpdateCoverage();Build();}if(coverage.Count>0){(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(map)).EffectFlight(this,caster,ability,origin.ToIntVec3());audio=true;}
            var mist = NinjaMapComponents225.Get<MapComponent_HiddenMist>(map);
            if (mist?.HasClouds == true)
                foreach (var pair in coverage)
                    if (pair.Value >= .05f && !Blocked(pair.Key.x, pair.Key.z))
                        mist.Disperse(pair.Key);
            if(scene.kind==WindKind.Burst)return; // existing Rasenshuriken field owns its damage; the bridge gates it by this post-collision coverage.
            float cap=scene.kind==WindKind.Blades?85:scene.kind==WindKind.Bullets?70:95;
            using(BeastNinjutsuBoost.Enter(caster,ability,snapshot))using(NinjutsuWalls204.Enter(caster))using(NinjutsuWalls204.Direct())
            foreach(var pair in touched)
            {
                Thing thing=pair.Key;if(thing.Destroyed||!thing.Spawned||At(thing.Position)<.035f)continue;
                if(scene.CuttingPressure){dealt.TryGetValue(thing,out float previous);float amount=Math.Min(cap-previous,pair.Value*cap*.15f);if(amount>=.4f){dealt[thing]=previous+amount;if(FiveElementUtility.Hit(thing,caster,ability,ChakraNature.Wind,DamageDefOf.Cut,amount,.35f,scene.seed,false)){damageCalls++;if(thing is Building)buildingDamageCalls++;if(firstDamage<0)firstDamage=scene.time;}}}
                // Great Breakthrough is a blunt wind wave. Its non-cutting flow
                // still deals one impact to each pawn it reaches.
                if (scene.kind == WindKind.Blast && thing is Pawn && !dealt.ContainsKey(thing))
                {
                    const float baseDamage = 4f;
                    if (FiveElementUtility.Hit(thing, caster, ability, ChakraNature.Wind,
                        DamageDefOf.Blunt, baseDamage, 1f, scene.seed, false))
                    {
                        dealt.Add(thing, baseDamage);
                        damageCalls++;
                        if (firstDamage < 0f) firstDamage = scene.time;
                    }
                }
                // Airflow and cutting pressure both push. Damage absorption
                // must not suppress the movement of ordinary non-damaging air.
                if(thing is Pawn pawn&&pawn.Spawned&&!pawn.Dead&&(!nextPush.TryGetValue(pawn,out int due)||now>=due))
                {
                    P2 p=Pose.Local(new P2(pawn.Position.x+.5f,pawn.Position.z+.5f)),v=scene.Velocity(p);if(v.Length<2)continue;P2 flow=Pose.Velocity(v.x,v.y).Unit;IntVec3 before=pawn.Position;
                    var from=(pawn.Position.ToVector3Shifted()-new Vector3(flow.x,0,flow.y)*4).ToIntVec3();FiveElementUtility.Push(pawn,from,scene.kind==WindKind.Orb?3:2,caster);nextPush[pawn]=now+30;if(pawn.Position!=before)pushCalls++;
                }
            }
        }
        void SuppressAt(IntVec3 cell,float fraction)
        {
            var g=scene.grid;P2 p=Pose.Local(new P2(cell.x+.5f,cell.z+.5f));int radius=Math.Max(1,(int)Math.Ceiling(.8f/unit));
            for(int y=Math.Max(1,(int)p.y-radius);y<Math.Min(g.h-1,p.y+radius);y++)for(int x=Math.Max(1,(int)p.x-radius);x<Math.Min(g.w-1,p.x+radius);x++){int i=y*g.w+x;g.fuel[i]*=1-fraction;g.u[i]*=1-fraction;g.v[i]*=1-fraction;}
        }
        void Build()
        {
            var g=scene.grid;int n=g.n;if(vertices.Count>n){vertices.RemoveRange(n,vertices.Count-n);colors.RemoveRange(n,colors.Count-n);uv.RemoveRange(n,uv.Count-n);}triangles.Clear();var quality=VfxMod.Settings.quality;float fade=scene.kind==WindKind.Gust?1-WMath.Smooth(1.04f,1.95f,scene.time):scene.time<5.6f?1:M.Clamp((7-scene.time)/1.4f);
            appearance.Wind(scene);
            for(int i=0;i<n;i++)
                colors[i]=PreviewLook.Wind(appearance.WindColor(scene,i,fade));
            int stride=VisualQuality.MeshStride(quality);
            if(geometry225==null)geometry225=new FlowGeometry225(vertices,g.w,g.h);
            foreach(var quad225 in geometry225.Get(stride,maskVersion225,Blocked))
            {
                int i=quad225.i,j=quad225.j,k=quad225.k,l=quad225.l;
                if(colors[i].a+colors[j].a+colors[k].a+colors[l].a<.015f)continue;
                int x0=quad225.x0,x1=quad225.x1,z0=quad225.z0,z1=quad225.z1;bool hit=quad225.touches;
                if(!hit){triangles.Add(i);triangles.Add(k);triangles.Add(j);triangles.Add(j);triangles.Add(k);triangles.Add(l);}else for(int z=z0;z<=z1;z++)for(int ax=x0;ax<=x1;ax++)if(!Blocked(ax,z))Clip(i,k,l,j,ax,z);
            }
            hasMesh=triangles.Count>0;upload225.Upload(mesh,vertices,colors,uv,triangles);
        }
        FlowSurfaceVertex Surface(int i){var p=vertices[i];var c=colors[i];float weight=scene.grid.solid[i]?0:1;return new FlowSurfaceVertex{x=p.x,z=p.z,r=c.r*weight,g=c.g*weight,b=c.b*weight,a=c.a*weight,support=weight};}
        void Clip(int a,int b,int c,int d,int x,int z){clipA[0]=Surface(a);clipA[1]=Surface(b);clipA[2]=Surface(c);clipA[3]=Surface(d);int count=FlowSurfaceClip.Tile(clipA,clipB,x,z);if(count<3)return;int first=vertices.Count;for(int k=0;k<count;k++){var p=clipA[k];vertices.Add(new Vector3(p.x,vertices[a].y,p.z));colors.Add(new Color(p.r,p.g,p.b,p.a));uv.Add(new Vector2(.5f,.5f));}for(int k=1;k<count-1;k++){triangles.Add(first);triangles.Add(first+k);triangles.Add(first+k+1);}}
        internal void RefreshVisuals()=>Build();internal void Draw(Material material){if(hasMesh)Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0);}
        public void Dispose(){if(audio)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(map))?.EndEffect(this,caster,ability,origin.ToIntVec3());UnityEngine.Object.Destroy(mesh);}
    }
    public sealed class WindFlowMap:MapComponent
    {
        readonly List<WindCast> casts=new List<WindCast>();Material material;int serial;public int ActiveCount=>casts.Count;public float LastMs{get;private set;}
        internal WindCast Latest=>casts.Count==0?null:casts[casts.Count-1];
        readonly List<FlowCast> contactFires=new List<FlowCast>();readonly List<WaterCast> contactWaters=new List<WaterCast>();
        public static readonly string[] Abilities={"NS_WindBreakthrough","NS_WindBlades","NS_VacuumBullets","NS_GreatVacuumBullet"};public static readonly string[] Names={"大突破","风刃","真空玉","真空大玉"};
        public WindFlowMap(Map map):base(map){}public static bool Kind(string id,out WindKind kind){int i=Array.IndexOf(Abilities,id);kind=(WindKind)Math.Max(0,i);return i>=0;}
        public void Begin(Pawn pawn,string id,Vector3 target,int level,bool demo=false){if(pawn?.Spawned!=true||pawn.Map!=map||!Kind(id,out WindKind kind))return;Add(new WindCast(map,pawn,id,kind,level,pawn.DrawPos,target,unchecked(Find.TickManager.TicksGame*7919+ ++serial*5311),demo));}
        internal void Test(Pawn pawn,string id,Vector3 target,int level,float strength,bool demo=false){Kind(id,out WindKind kind);Add(new WindCast(map,pawn,id,kind,level,pawn.Position.ToVector3Shifted(),target,431,demo,null,6,strength));}
        internal void DemoBurst(Pawn pawn,Vector3 at,int level){Add(new WindCast(map,pawn,"NS_Rasenshuriken",WindKind.Burst,level,at,at+Vector3.right,431,true,null,6));}
        internal bool Gust(Pawn pawn,Vector3 at,Vector3 direction,float radius)
        {
            // A cosmetic close-range burst should never evict a full attack.
            if(pawn?.Spawned!=true||pawn.Map!=map||casts.Count>=5)return false;
            const string id="NS_WindHandBlade";
            Add(new WindCast(map,pawn,id,WindKind.Gust,NinjutsuCastLevel.Level(pawn,id),at,at+direction,
                unchecked(pawn.thingIDNumber*7919+ ++serial*5311),true,null,radius));
            return true;
        }
        void Add(WindCast c){if(casts.Count>=5){int gust=casts.FindIndex(x=>x.scene.kind==WindKind.Gust),drop=gust>=0?gust:0;casts[drop].Dispose();casts.RemoveAt(drop);}casts.Add(c);}
        internal void Burst(Pawn pawn,RasenshurikenField field){if(field?.Spawned!=true||FindAttached(field)!=null)return;Add(new WindCast(map,pawn,"NS_Rasenshuriken",WindKind.Burst,NinjutsuCastLevel.Level(pawn,"NS_Rasenshuriken"),field.DrawPos,field.DrawPos+Vector3.right,field.thingIDNumber*7919,false,field,field.Radius));Log.Message("[WindFlow] Rasenshuriken pressure field linked: "+field.thingIDNumber);}
        internal WindCast FindAttached(Thing thing){foreach(var c in casts)if(c.attachment==thing)return c;return null;}
        internal bool ContestPoint(Pawn caster,IntVec3 cell)
        {
            if(!cell.InBounds(map))return false;float strength=ElementalPressure.Strength(caster,ChakraNature.Wind);P2 world=new P2(cell.x+.5f,cell.z+.5f);contactFires.Clear();contactWaters.Clear();int now=Verse.Find.TickManager.TicksGame;(global::NinjutsuSystem.NinjaMapComponents225.Get<FlowMap>(map)).Collect(now,contactFires);(global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(map)).Collect(now,contactWaters);
            foreach(var f in contactFires)if(!f.demo){P2 p=f.Pose.Local(world);var g=f.scene.grid;if(p.x<0||p.y<0||p.x>=g.w-1||p.y>=g.h-1)continue;float heat=g.Sample(g.fuel,p.x,p.y)*g.Sample(g.heat,p.x,p.y);if(heat<.025f)continue;if(strength<f.pressure*heat)return false;int x=(int)p.x,y=(int)p.y;int i=y*g.w+x;g.fuel[i]*=.1f;g.heat[i]*=.1f;f.dirty=true;}
            foreach(var w in contactWaters)if(!w.demo){P2 p=w.Pose.Local(world);var g=w.scene.jet;if(p.x<0||p.y<0||p.x>=g.w-1||p.y>=g.h-1)continue;float d=g.Sample(g.depth,p.x,p.y)+w.scene.pool.Sample(w.scene.pool.depth,p.x*.5f,p.y*.5f);if(d<.025f)continue;if(strength<w.pressure*Math.Min(1.5f,WMath.Sqrt(d)))return false;P2 dir=caster?.Spawned==true?(world-new P2(caster.Position.x+.5f,caster.Position.z+.5f)).Unit:new P2(1,0);int x=(int)p.x,y=(int)p.y;if(!g.solid[y*g.w+x]){int i=y*g.w+x;g.qx[i]+=(dir.x*w.Pose.forward.x+dir.y*w.Pose.forward.y)*g.depth[i]*20;g.qy[i]+=(dir.x*w.Pose.Side.x+dir.y*w.Pose.Side.y)*g.depth[i]*20;w.dirty=true;}}
            var fires=cell.GetThingList(map);for(int i=fires.Count-1;i>=0;i--)if(fires[i] is Fire fire){if(strength<WindBridge.NativeFireStrength(map,cell,fire.fireSize))return false;fire.fireSize-=.35f;if(fire.fireSize<=.02f)fire.Destroy(DestroyMode.Vanish);}
            NinjaMapComponents225.Get<MapComponent_HiddenMist>(map)?.Disperse(cell);
            return true;
        }
        internal void Collect(int now,List<WindCast> result){LastMs=0;for(int i=casts.Count-1;i>=0;i--){var c=casts[i];if(c.Expired(now)){c.Dispose();casts.RemoveAt(i);}else result.Add(c);}}
        internal void Metrics(){LastMs=0;foreach(var c in casts)LastMs+=c.lastMs;}
        public void ClearAll(){foreach(var c in casts)c.Dispose();casts.Clear();}internal void RefreshVisuals(){foreach(var c in casts)c.RefreshVisuals();}
        public override void MapComponentDraw(){if(Find.CurrentMap!=map||casts.Count==0)return;material??=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);foreach(var c in casts)c.Draw(material);}
        public override void MapRemoved()=>ClearAll();
    }
}

