using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using HarmonyLib;
using NinjutsuSystem;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    internal struct SteamWisp{internal P2 p,v;internal float age,life,r,seed;internal bool demo;}
    internal struct SteamBudget{internal P2 position,velocity;internal float water,energy;internal bool demo;}
    public sealed class ElementalFlowMap:MapComponent
    {
        readonly List<FlowCast> fires=new List<FlowCast>();readonly List<WaterCast> waters=new List<WaterCast>();
        readonly List<WindCast> winds=new List<WindCast>();readonly WindLedger windLedger=new WindLedger();
        readonly List<ElementalRepulsion> repulsion=new List<ElementalRepulsion>(8);
        public int WindFireContacts=>windLedger.fireContacts;public int WindWaterContacts=>windLedger.waterContacts;public int WindAbsorbedCells=>windLedger.absorbedCells;public double WindExtinguished=>windLedger.extinguished;public double WindMovedWater=>windLedger.movedWater;
        readonly List<ThermalReaction> reactions=new List<ThermalReaction>(4096);readonly Dictionary<int,SteamBudget> steamSources=new Dictionary<int,SteamBudget>();readonly List<int> sourceKeys=new List<int>();
        readonly Dictionary<IntVec3,int> ownedSteam=new Dictionary<IntVec3,int>();readonly List<IntVec3> expired=new List<IntVec3>();
        readonly List<SteamWisp> wisps=new List<SteamWisp>(256);readonly Frame frame=new Frame();
        Mesh mesh;
        bool meshNeedsUpload;
        readonly List<Vector3> vertices=new List<Vector3>();readonly List<Color> colors=new List<Color>();readonly List<Vector2> uv=new List<Vector2>();
        readonly List<int> triangles=new List<int>();
        readonly ExchangeLedger ledger=new ExchangeLedger();Material material;int next,serial,nextMesh;bool hasMesh;VfxQuality meshQuality;
        readonly Action parallelWaterStep;float parallelDt;public static bool UsesParallelSteps=>Environment.ProcessorCount>=4;
        FlowMap fireMap;
        WaterFlowMap waterMap;
        WindFlowMap windMap;
        public float LastMs{get;private set;}public float PeakMs{get;private set;}public int SteamCount=>wisps.Count;public int ReactionContacts=>ledger.contacts;public double EvaporatedWorld=>ledger.evaporatedWorld;
        double totalMs;int samples;public double MeanMs=>samples>0?totalMs/samples:0;
        public double RemovedHeat=>ledger.removedHeat;public double SteamEnergy=>ledger.steamEnergy;
        public ElementalFlowMap(Map map):base(map){parallelWaterStep=SimulateWaterWorker;}
        internal void QueueRepulsion(ElementalRepulsion pulse)
        {
            fireMap??=NinjaMapComponents225.Get<FlowMap>(map);
            waterMap??=NinjaMapComponents225.Get<WaterFlowMap>(map);
            windMap??=NinjaMapComponents225.Get<WindFlowMap>(map);
            if (fireMap.ActiveCount+waterMap.ActiveCount+windMap.ActiveCount==0) return;
            if (repulsion.Count<64) repulsion.Add(pulse);
        }
        // Worker touches only pure numeric scene arrays. Map queries, mesh
        // uploads, audio, health and all contact resolution stay on main thread.
        void SimulateWaterWorker(){foreach(var w in waters)w.Simulate(parallelDt,true);}
        public void ClearAll(){repulsion.Clear();wisps.Clear();steamSources.Clear();ownedSteam.Clear();ledger.contacts=0;ledger.evaporatedWorld=ledger.removedHeat=ledger.steamEnergy=0;windLedger.Clear();PeakMs=0;totalMs=0;samples=0;hasMesh=false;}
        internal static void Install()
        {
            var h=new Harmony("codex.ninjavfx.elemental.flow");
            h.Patch(AccessTools.DeclaredMethod(typeof(MapComponent_ElementalSteam),"Contact",new[]{typeof(IntVec3)}),prefix:new HarmonyMethod(typeof(ElementalFlowMap),nameof(LegacySteam)));
            h.Patch(AccessTools.DeclaredMethod(typeof(MapComponent_ElementalSteam),"Contains",new[]{typeof(IntVec3)}),postfix:new HarmonyMethod(typeof(ElementalFlowMap),nameof(ContainsSteam)));
            Log.Message("[ElementalFlow] 2.0.215 coupled scheduler ready; canonical physics with independent three-level visual quality.");
        }
        static bool LegacySteam(MapComponent_ElementalSteam __instance,IntVec3 cell)=>!(global::NinjutsuSystem.NinjaMapComponents225.Get<ElementalFlowMap>(__instance.map)).OwnsSteam(cell);
        static void ContainsSteam(MapComponent_ElementalSteam __instance,IntVec3 cell,ref bool __result){if(!__result)__result=(global::NinjutsuSystem.NinjaMapComponents225.Get<ElementalFlowMap>(__instance.map)).SteamAt(cell);}
        public bool OwnsSteam(IntVec3 cell)=>ownedSteam.TryGetValue(cell,out int until)&&until>Find.TickManager.TicksGame;
        public bool SteamAt(IntVec3 cell)
        {
            P2 p=new P2(cell.x+.5f,cell.z+.5f);foreach(var s in wisps)if(!s.demo&&s.age>.1f&&(s.p-p).Length<s.r*(.7f+s.age/s.life))return true;return false;
        }
        static bool Pair(FlowCast f,WaterCast w)=>f.demo==w.demo&&f.Pose.Bounds(f.scene.grid.w,f.scene.grid.h).Overlaps(w.Pose.Bounds(w.scene.jet.w,w.scene.jet.h));
        static bool Pair(WindCast a,FlowCast b)=>a.demo==b.demo&&a.Pose.Bounds(a.scene.grid.w,a.scene.grid.h).Overlaps(b.Pose.Bounds(b.scene.grid.w,b.scene.grid.h));
        static bool Pair(WindCast a,WaterCast b)=>a.demo==b.demo&&a.Pose.Bounds(a.scene.grid.w,a.scene.grid.h).Overlaps(b.Pose.Bounds(b.scene.jet.w,b.scene.jet.h));
        public override void MapComponentTick()
        {
            if(!VfxMod.ActiveAtStartup)return;int now=Find.TickManager.TicksGame;LastMs=0;if(now<next)return;next=now+3;
            var fm=fireMap??(fireMap=(global::NinjutsuSystem.NinjaMapComponents225.Get<FlowMap>(map)));
            var wm=waterMap??(waterMap=(global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(map)));
            var am=windMap??(windMap=(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(map)));
            if(fm.ActiveCount==0&&wm.ActiveCount==0&&am.ActiveCount==0&&
                wisps.Count==0&&ownedSteam.Count==0&&!hasMesh&&
                fm.LastUpdateMs==0&&fm.LastHotCells==0&&wm.LastMs==0&&am.LastMs==0)return;
            long begin=Stopwatch.GetTimestamp();
            fires.Clear();waters.Clear();winds.Clear();fm.Collect(now,fires);wm.Collect(now,waters);am.Collect(now,winds);
            // Collect first so expired casts still dispose. Keep ticking until all
            // steam meshes and native steam ownership have also drained.
            if(fires.Count==0&&waters.Count==0&&winds.Count==0&&wisps.Count==0&&ownedSteam.Count==0&&!hasMesh){repulsion.Clear();return;}
            bool thermal=false,windInteraction=false;if(VfxMod.Settings.fireWaterInteraction)foreach(var f in fires)foreach(var w in waters)if(Pair(f,w)){thermal=true;break;}
            foreach(var a in winds){foreach(var f in fires)if(Pair(a,f))windInteraction=true;foreach(var w in waters)if(Pair(a,w))windInteraction=true;}bool interaction=thermal||windInteraction;
            try
            {
                foreach(var f in fires)f.Prepare(map,now);foreach(var w in waters)w.Prepare(now,interaction);foreach(var a in winds)a.Prepare(now);
                if(repulsion.Count>0)
                {
                    foreach(var f in fires)ElementalFluidRepulsion.Fire(f,repulsion);
                    foreach(var w in waters)ElementalFluidRepulsion.Water(w,repulsion);
                    foreach(var a in winds)ElementalFluidRepulsion.Wind(a,repulsion);
                    repulsion.Clear();
                }
                steamSources.Clear();int steps=interaction?4:2;float dt=.05f/steps;
                for(int sub=0;sub<steps;sub++)
                {
                    foreach(var f in fires)
                    {
                        f.scene.grid.ResetCooling();if(thermal)foreach(var w in waters)if(Pair(f,w))ElementalExchange.PrepareCooling(f.scene.grid,f.Pose,w.scene,w.Pose,f.pressure,w.pressure);
                    }
                    foreach(var a in winds)
                    {
                        a.scene.grid.ResetCooling();foreach(var f in fires)if(Pair(a,f))WindExchange.FireResistance(a.scene,a.Pose,f.scene.grid,f.Pose,a.pressure,f.pressure*f.scene.scale);
                        foreach(var w in waters)if(Pair(a,w))WindExchange.WaterResistance(a.scene,a.Pose,w.scene,w.Pose,a.pressure,w.pressure*w.scene.scale);a.PrepareNativeResistance();
                    }
                    if(interaction&&UsesParallelSteps)
                    {
                        parallelDt=dt;var job=Task.Run(parallelWaterStep);
                        try{foreach(var f in fires)f.Simulate(dt);foreach(var a in winds)a.Simulate(dt);}finally{job.GetAwaiter().GetResult();}
                    }
                    else{foreach(var f in fires)f.Simulate(dt);foreach(var w in waters)w.Simulate(dt,interaction);foreach(var a in winds)a.Simulate(dt);}
                    foreach(var a in winds)
                    {
                        foreach(var f in fires)if(Pair(a,f)){WindExchange.Fire(a.scene,a.Pose,f.scene.grid,f.Pose,dt,a.pressure,f.pressure*f.scene.scale,windLedger);a.dirty=f.dirty=true;}
                        foreach(var w in waters)if(Pair(a,w)){WindExchange.Water(a.scene,a.Pose,w.scene,w.Pose,dt,a.pressure,w.pressure*w.scene.scale,windLedger);a.dirty=w.dirty=true;}
                    }
                    if(thermal)foreach(var f in fires)foreach(var w in waters)if(Pair(f,w))
                    {
                        reactions.Clear();int before=ledger.contacts;ElementalExchange.Resolve(f.scene.grid,f.Pose,w.scene,w.Pose,dt,f.pressure,w.pressure,reactions,ledger);
                        if(ledger.contacts>before){f.dirty=w.dirty=true;foreach(var reaction in reactions)Accumulate(reaction,f.demo,now);}
                    }
                }
                // Both meshes and all contact damage see the same post-exchange
                // state. Tick ordering of the two old MapComponents cannot leak hits.
                foreach(var w in waters)w.Finish(now);foreach(var f in fires)f.Finish(now);foreach(var a in winds)a.Finish(now);fm.Metrics(now);wm.Metrics(now);am.Metrics();
                EmitSteam(now);AdvanceSteam(.05f);var q=VfxMod.Settings.quality;if(now>=nextMesh||meshQuality!=q){BuildSteam();nextMesh=now+VisualQuality.MeshInterval(q);meshQuality=q;}
                if(now%120==0){expired.Clear();foreach(var p in ownedSteam)if(p.Value<=now)expired.Add(p.Key);foreach(var p in expired)ownedSteam.Remove(p);}
            }
            catch(Exception e)
            {
                repulsion.Clear();
                fm.ClearAll();wm.ClearAll();am.ClearAll();wisps.Clear();hasMesh=false;
                Log.ErrorOnce("[ElementalFlow] effects cancelled: "+e,0xEF1050);
            }
            LastMs=(float)((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency);if(fires.Count+waters.Count+winds.Count>0){PeakMs=Math.Max(PeakMs,LastMs);totalMs+=LastMs;samples++;QualityBenchmarkFixture.RecordSolver(map,LastMs);}
        }
        void Accumulate(ThermalReaction r,bool demo,int now)
        {
            int x=(int)Math.Floor(r.position.x*2),y=(int)Math.Floor(r.position.y*2),key=((x&65535)<<16)|(y&65535);if(demo)key^=int.MinValue;
            steamSources.TryGetValue(key,out SteamBudget b);float total=b.water+r.water;if(total<=0)return;
            b.position=(b.position*b.water+r.position*r.water)*(1/total);b.velocity=(b.velocity*b.water+r.velocity*r.water)*(1/total);b.water=total;b.energy+=r.energy;b.demo=demo;steamSources[key]=b;
            if(!demo){var cell=new IntVec3((int)Math.Floor(r.position.x),0,(int)Math.Floor(r.position.y));ownedSteam[cell]=now+18;}
        }
        void EmitSteam(int now)
        {
            if(steamSources.Count==0)return;sourceKeys.Clear();foreach(int key in steamSources.Keys)sourceKeys.Add(key);
            int count=Math.Min(12,sourceKeys.Count),offset=(now/3*7)%sourceKeys.Count;
            for(int k=0;k<count;k++)
            {
                SteamBudget b=steamSources[sourceKeys[(offset+k)%sourceKeys.Count]];if(b.water<.00005f)continue;float random=M.Hash(++serial*7717+now),angle=M.Hash(serial*3571)*M.TAU;
                P2 jitter=M.Polar(angle,.18f),v=b.velocity*.13f+M.Polar(angle,.35f+random*.5f);
                wisps.Add(new SteamWisp{p=b.position+jitter,v=v,life=1.8f+random*1.4f,r=.45f+Math.Min(1.0f,WMath.Sqrt(b.water)*3),seed=random*19,demo=b.demo});
            }
            // All qualities retain the same logical vapour field for sight tests.
            const int cap=256;if(wisps.Count>cap)wisps.RemoveRange(0,wisps.Count-cap);
        }
        bool Solid(P2 p)
        {
            var cell=new IntVec3((int)Math.Floor(p.x),0,(int)Math.Floor(p.y));if(!cell.InBounds(map))return true;var b=cell.GetEdifice(map);
            return b!=null&&(!(b is RimWorld.Building_Door d)||!d.Open)&&(b.def.passability==Traversability.Impassable||b.def.fillPercent>=.9f);
        }
        void AdvanceSteam(float dt)
        {
            for(int i=wisps.Count-1;i>=0;i--)
            {
                var s=wisps[i];s.age+=dt;if(s.age>=s.life){wisps.RemoveAt(i);continue;}
                s.v=s.v*WMath.Exp(-dt*.7f);P2 velocity=s.v+new P2(M.Sin(s.seed+s.age*3)*.45f,.25f+M.Cos(s.seed+s.age*2.2f)*.35f),next=s.p+velocity*dt;
                if(!Solid(next))s.p=next;else{P2 slide=new P2(next.x,s.p.y);if(!Solid(slide))s.p=slide;else{slide=new P2(s.p.x,next.y);if(!Solid(slide))s.p=slide;}}wisps[i]=s;
            }
        }
        void BuildSteam()
        {
            hasMesh = false;
            if (wisps.Count == 0) return;
            frame.Clear();var quality=VfxMod.Settings.quality;int count=Math.Min(wisps.Count,VisualQuality.SteamPuffs(quality)),segments=VisualQuality.SteamSegments(quality),lobes=VisualQuality.SteamLobes(quality);
            for(int k=0;k<count;k++)
            {
                var s=wisps[k*wisps.Count/count];
                float t=s.age/s.life,fade=WMath.Smooth(0,.12f,s.age)*(1-M.Smooth(Math.Max(0,(t-.45f)/.55f))),r=s.r*(.7f+t*1.6f),a=.39f*fade;
                // A few rolling lobes, batched into one soft vertex-colour mesh.
                P2 center=s.p+new P2(M.Sin(s.seed+s.age*3)*r*.15f,M.Cos(s.seed+s.age*2.6f)*r*.12f);
                frame.Disc(center,r,new Tint(.96f,.98f,1,a),new Tint(.9f,.95f,.98f,0),segments,.8f);
                for(int l=1;l<lobes;l++)frame.Disc(center+M.Polar(s.seed+s.age*1.2f+l*2,r*.4f),r*.65f,new Tint(1,1,1,a*.6f),new Tint(.9f,.95f,1,0),segments,.9f);
            }
            if (frame.indices.Count == 0) return;
            vertices.Clear();colors.Clear();uv.Clear();float altitude=AltitudeLayer.MoteOverhead.AltitudeFor()+.02f;
            foreach(var p in frame.vertices){vertices.Add(new Vector3(p.p.x,altitude,p.p.y));colors.Add(new Color(p.c.r,p.c.g,p.c.b,p.c.a));uv.Add(new Vector2(.5f,.5f));}
            // Frame uses XY counter-clockwise triangles. Mapping Y to world Z
            // reverses the visible normal; orient every puff toward the camera.
            triangles.Clear();for(int k=0;k<frame.indices.Count;k+=3){triangles.Add(frame.indices[k]);triangles.Add(frame.indices[k+2]);triangles.Add(frame.indices[k+1]);}
            meshNeedsUpload = true;
            hasMesh = true;
        }
        internal void RefreshVisuals()=>BuildSteam();
        public override void MapComponentDraw()
        {
            if (Find.CurrentMap != map || !hasMesh) return;
            // Map components can be constructed on the map generation thread.
            // Create and upload the native mesh in the main-thread draw callback.
            if (meshNeedsUpload)
            {
                if (mesh == null)
                {
                    mesh = new Mesh();
                    mesh.MarkDynamic();
                }
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                meshNeedsUpload = false;
            }
            material ??= MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.Transparent, Color.white);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
        }
        public override void MapRemoved()
        {
            repulsion.Clear();
            wisps.Clear();
            hasMesh = false;
            if (mesh != null)
            {
                UnityEngine.Object.Destroy(mesh);
                mesh = null;
            }
        }
    }
}
