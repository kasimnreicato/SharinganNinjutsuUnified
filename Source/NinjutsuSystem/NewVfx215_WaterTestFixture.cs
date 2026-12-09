using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    // Only a new -quicktest map in this task's isolated data folder is altered.
    public sealed class WaterTestFixture:MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        internal static WaterTestFixture Current;Pawn caster;IntVec3 origin,target;bool ready,done,review;int phase,next,early,audit,shape;Thing probe;int initial;
        readonly List<Thing> walls=new List<Thing>();
        bool Permitted=>NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")&&NinjutsuSystem.NinjaLaunchArguments216.Passed("flowwatertest")&&GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/water-flow-qa",StringComparison.OrdinalIgnoreCase);
        public WaterTestFixture(Map map):base(map){}
        public override void MapComponentTick()
        {
            if(!Permitted||done)return;
            try
            {
                if(!ready){Prepare();return;}int now=Find.TickManager.TicksGame;
                if(early>0&&now>=early){early=0;CheckEarly();}
                if(audit>0&&now>=audit){audit=0;CheckArrival();}
                if(now<next)return;
                if(phase<4)
                {
                    map.GetComponent<WaterFlowMap>().ClearAll();if(probe?.Spawned==true)probe.Destroy(DestroyMode.Vanish);
                    // Test water hitting a real multi-hitpoint object on the path.
                    probe=ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel);GenSpawn.Spawn(probe,origin+new IntVec3(14,0,0),map);initial=probe.HitPoints;
                    int i=phase++,level=i==0?1:i==3?5:3;string id=WaterFlowMap.Abilities[i];Verse.Current.Game.GetComponent<GameComponent_NinjutsuCastLevels>().Set(caster,id,level);
                    if(i==0)map.GetComponent<MapComponent_NinjutsuEffects>().StartWaterBullets(caster,target);else EarthWaterArts.Cast(caster,id,new LocalTargetInfo(target));
                    Log.Message($"[WaterFlowQA] CAST {id} level={level} active={map.GetComponent<WaterFlowMap>().ActiveCount}");early=now+6;audit=now+210;next=now+660;return;
                }
                if(!review)
                {
                    review=true;if(probe?.Spawned==true)probe.Destroy(DestroyMode.Vanish);SetWall(1);
                    caster.pather?.StopDead();caster.Position=origin;caster.Notify_Teleported(false,false);
                    map.GetComponent<WaterFlowMap>().Begin(caster,"NS_WaterCuttingWave",(target+new IntVec3(0,0,10)).ToVector3Shifted(),3,true);next=now+270;return;
                }
                done=true;Find.TickManager.Pause();Find.Selector.ClearSelection();Find.Selector.Select(caster);CameraJumper.TryJump(origin+new IntVec3(12,0,0),map);
                var metrics=map.GetComponent<WaterFlowMap>();var visible=metrics.Latest?.scene;int leadingNodes=visible?.frontFoam.Count(x=>x>.2f)??0;
                if(visible==null||visible.crests.Count==0||leadingNodes==0)throw new Exception("No leading whitecaps in live diagonal review");
                Log.Message($"[WaterFlowQA] COMPLETE four release hooks; peak={metrics.PeakMs:F2} ms; steady mean={metrics.SteadyMeanMs:F2} ms; steady max={metrics.SteadyMaxMs:F2} ms; leading nodes={leadingNodes}; moving crests={visible.crests.Count}; no colony loaded or saved; diagonal review paused.");
            }
            catch(Exception e){done=true;Find.TickManager.Pause();Log.Error("[WaterFlowQA] FAILED "+e);}
        }
        void Prepare()
        {
            ready=true;Current=this;origin=map.Center+new IntVec3(-18,0,0);target=origin+new IntVec3(27,0,0);
            var area=new CellRect(origin.x-5,origin.z-22,53,45);area.ClipInsideMap(map);
            foreach(var cell in area){foreach(var t in cell.GetThingList(map).ToList()){if(t is Pawn||t is Mote)continue;if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);else t.DeSpawn(DestroyMode.Vanish);}}
            caster=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);GenSpawn.Spawn(caster,origin,map);caster.Name=new NameSingle("WaterFlow Tester");
            foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())if(p!=caster&&p.Faction==Faction.OfPlayer){var safe=map.Center+new IntVec3(0,0,32);if(safe.Standable(map)){p.pather?.StopDead();p.Position=safe;p.Notify_Teleported(false,false);if(p.drafter!=null)p.drafter.Drafted=true;}}
            var affinity=ChakraAffinityUtility.Ensure(caster);affinity.initialized=true;affinity.noChakra=false;affinity.primary=(int)ChakraNature.Water;affinity.innate=new List<int>{0,1,2,3,4};affinity.acquired.Clear();ChakraUtility.Ensure(caster);ChakraUtility.Comp(caster).chakra=10000;
            foreach(string id in WaterFlowMap.Abilities){caster.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));for(int i=0;i<600;i++)ChakraUtility.Comp(caster).RecordUse(id);}
            if(caster.drafter!=null)caster.drafter.Drafted=true;Find.Selector.ClearSelection();Find.Selector.Select(caster);CameraJumper.TryJump(origin+new IntVec3(12,0,0),map);map.weatherManager.TransitionTo(WeatherDefOf.Clear);Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;next=Find.TickManager.TicksGame+90;
            Log.Message($"[WaterFlowQA] READY isolated test; resolution={Screen.width}x{Screen.height}; origin={origin} target={target}.");
        }
        void CheckEarly()
        {
            var c=map.GetComponent<WaterFlowMap>().Latest;if(c==null)throw new Exception("Water release was not hooked");
            if(probe.HitPoints!=initial||c.damageCalls!=0)throw new Exception("Damage preceded visual arrival");
            foreach(var owner in new MapComponent[]{map.GetComponent<MapComponent_NinjutsuEffects>(),map.GetComponent<MapComponent_EarthWaterArts>()})foreach(string field in new[]{"scheduledShots","casts"})
                if(AccessTools.Field(owner.GetType(),field)?.GetValue(owner) is IList list&&list.Count>0)throw new Exception("Legacy water payload still active: "+field);
            Log.Message($"[WaterFlowQA] EARLY PASS {c.ability}; target unchanged, no legacy payload.");
        }
        void CheckArrival()
        {
            var c=map.GetComponent<WaterFlowMap>().Latest;if(c==null||c.damageCalls<1)throw new Exception("No actual wall contact damage");
            Log.Message($"[WaterFlowQA] CONTACT PASS {c.ability}; hits={c.damageCalls}, first={c.firstDamage:F2}s, pool={c.scene.pool.Mass()*4:F2}, volumeBalance={c.scene.Balance:F4}, collisions={c.scene.collisionWork:F1}, update={c.lastMs:F2}ms");
        }
        public static string WallName=>Current==null?"仅隔离档可用":new[]{"空地","直墙","L形","U形","缺口","岩石"}[Current.shape];
        public static void NextWall(){if(Current?.Permitted==true)Current.SetWall((Current.shape+1)%6);else Messages.Message("墙体布置只在隔离测试地图生效。",MessageTypeDefOf.RejectInput,false);}
        void SetWall(int value)
        {
            shape=value;map.GetComponent<WaterFlowMap>().ClearAll();foreach(var t in walls)if(t.Spawned)t.Destroy(DestroyMode.Vanish);walls.Clear();int x=origin.x+14,z=origin.z;
            var cells=new HashSet<IntVec3>();Action<int,int,int,int> line=(x0,z0,x1,z1)=>{for(int yy=z0;yy<=z1;yy++)for(int xx=x0;xx<=x1;xx++)cells.Add(new IntVec3(xx,0,yy));};
            if(value==1||value==2)line(x,z-7,x,z+7);if(value==2)line(x,z-7,x+8,z-7);if(value==3){line(x,z-7,x+8,z-7);line(x,z+7,x+8,z+7);line(x+8,z-7,x+8,z+7);}if(value==4){line(x,z-12,x,z-2);line(x,z+2,x,z+12);}if(value==5)foreach(var cell in GenRadial.RadialCellsAround(new IntVec3(x,0,z),2.8f,true))cells.Add(cell);
            foreach(var cell in cells)if(cell.InBounds(map)&&cell.GetFirstPawn(map)==null){var t=ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel);GenSpawn.Spawn(t,cell,map);walls.Add(t);}Log.Message("[WaterFlowQA] WALL "+WallName);
        }
    }
}
