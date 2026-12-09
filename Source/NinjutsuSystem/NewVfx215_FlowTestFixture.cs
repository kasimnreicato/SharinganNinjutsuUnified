using System;
using System.Collections.Generic;
using System.Linq;
using System.Collections;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    // Opt-in only, in the explicitly isolated profile. Never opens, clears, or
    // saves a user's colony. Retains a controllable caster for manual testing.
    public sealed class FlowTestFixture : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        internal static FlowTestFixture Current;Pawn caster;IntVec3 origin,target;readonly List<Thing> walls=new List<Thing>();
        int wallShape;bool prepared,finished;int phase,next;float maxMs;
        int probeTick,auditTick;Thing nearFuel,farFuel;int initialFarHp;
        public FlowTestFixture(Map map):base(map){}
        bool Permitted=>NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")&&NinjutsuSystem.NinjaLaunchArguments216.Passed("flowfiretest")&&GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/fire-flow-qa",StringComparison.OrdinalIgnoreCase);
        public override void MapComponentTick()
        {
            if(!Permitted)return;
            if(prepared&&caster?.Spawned==true){if(caster.GetAttachment(ThingDefOf.Fire) is Fire attached)attached.Destroy(DestroyMode.Vanish);}
            if(finished)return;
            try
            {
                if(!prepared){Prepare();return;}
                maxMs=Math.Max(maxMs,map.GetComponent<FlowMap>().LastUpdateMs);
                int now=Find.TickManager.TicksGame;
                if(probeTick>0&&now>=probeTick){probeTick=0;CheckEarly();}
                if(auditTick>0&&now>=auditTick){auditTick=0;CheckContact();}
                if(now<next)return;
                if(phase<6)
                {
                    map.GetComponent<FlowMap>().ClearAll();CleanupBattle();PrepareFuel();int i=phase++,level=i%3==0?1:i%3==1?3:5;
                    Verse.Current.Game.GetComponent<GameComponent_NinjutsuCastLevels>().Set(caster,FlowMap.Abilities[i],level);
                    if(i==0)map.GetComponent<MapComponent_NinjutsuEffects>().StartGreatFireball(caster,target);
                    else if(i==1)map.GetComponent<MapComponent_NinjutsuEffects>().StartPhoenixFire(caster,target);
                    else if(i==2)map.GetComponent<MapComponent_NinjutsuEffects>().StartGreatFireAnnihilation(caster,target);
                    else FireWindArts.Cast(caster,FlowMap.Abilities[i],new LocalTargetInfo(target));
                    Log.Message($"[FireFlowQA] CAST {FlowMap.Abilities[i]} level={level}; active={map.GetComponent<FlowMap>().ActiveCount}");probeTick=now+6;auditTick=now+180;next=now+420;return;
                }
                finished=true;var metrics=map.GetComponent<FlowMap>();Log.Message($"[FireFlowQA] COMPLETE six real release hooks exercised; initial/max={maxMs:F2} ms; steady mean={metrics.SteadyMeanMs:F2} ms; steady max={metrics.SteadyMaxMs:F2} ms; no save written.");
                CleanupBattle();
                map.GetComponent<FlowMap>().ClearAll();Find.TickManager.Pause();Find.Selector.ClearSelection();Find.Selector.Select(caster);CameraJumper.TryJump(origin+new IntVec3(10,0,0),map);Find.WindowStack.Add(new FireFlowWindow(caster));
            }
            catch(Exception e){finished=true;Log.Error("[FireFlowQA] FAILED "+e);}
        }
        void Prepare()
        {
            prepared=true;Current=this;origin=map.Center+new IntVec3(-18,0,0);target=origin+new IntVec3(25,0,0);
            new Harmony("codex.ninjavfx.isolated.fixture").Patch(AccessTools.Method(typeof(Thing),"TakeDamage"),prefix:new HarmonyMethod(typeof(FlowTestFixture),nameof(ProtectTester)));
            var area=new CellRect(origin.x-5,origin.z-18,48,37);area.ClipInsideMap(map);
            foreach(IntVec3 cell in area)
            {
                foreach(var thing in cell.GetThingList(map).ToList())
                {
                    if(thing is Pawn||thing is Mote)continue;
                    if(thing.def.destroyable)thing.Destroy(DestroyMode.Vanish);
                    else thing.DeSpawn(DestroyMode.Vanish); // isolated unsaved arena only: mountains/geysers also obstruct test shots
                }
                map.terrainGrid.SetTerrain(cell,TerrainDefOf.Concrete);
            }
            caster=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);GenSpawn.Spawn(caster,origin,map);caster.Name=new NameSingle("FireFlow Tester");
            foreach(Pawn other in map.mapPawns.AllPawnsSpawned.ToList())if(other!=caster&&other.Faction==Faction.OfPlayer){IntVec3 safe=map.Center+new IntVec3(0,0,30);if(safe.InBounds(map)&&safe.Standable(map)){other.pather?.StopDead();other.Position=safe;other.Notify_Teleported(false,false);if(other.drafter!=null)other.drafter.Drafted=true;}}
            var affinity=ChakraAffinityUtility.Ensure(caster);affinity.initialized=true;affinity.noChakra=false;affinity.primary=(int)ChakraNature.Fire;affinity.innate=new List<int>{0,1,2,3,4};affinity.acquired.Clear();
            ChakraUtility.Ensure(caster);ChakraUtility.Comp(caster).chakra=10000;
            foreach(string id in FlowMap.Abilities){caster.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));for(int i=0;i<600;i++)ChakraUtility.Comp(caster).RecordUse(id);}
            if(caster.drafter!=null)caster.drafter.Drafted=true;
            Find.Selector.ClearSelection();Find.Selector.Select(caster);CameraJumper.TryJump(origin+new IntVec3(10,0,0),map);map.weatherManager.TransitionTo(WeatherDefOf.Clear);
            Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;next=Find.TickManager.TicksGame+90;
            Log.Message("[FireFlowQA] READY isolated 48x37 arena; actual fire skills granted; test caster selected.");
        }
        static void ProtectTester(Thing __instance,ref DamageInfo __0)
        {if(Current?.Permitted==true&&__instance==Current.caster)__0.SetAmount(0);}
        void PrepareFuel()
        {
            if(nearFuel?.Spawned==true)nearFuel.Destroy(DestroyMode.Vanish);if(farFuel?.Spawned==true)farFuel.Destroy(DestroyMode.Vanish);
            nearFuel=ThingMaker.MakeThing(ThingDefOf.WoodLog);nearFuel.stackCount=50;GenSpawn.Spawn(nearFuel,origin+new IntVec3(10,0,0),map);
            farFuel=ThingMaker.MakeThing(ThingDefOf.WoodLog);farFuel.stackCount=50;GenSpawn.Spawn(farFuel,target,map);initialFarHp=farFuel.HitPoints;
        }
        void CheckEarly()
        {
            var flow=map.GetComponent<FlowMap>().Latest;
            if(flow==null)throw new Exception("No flow available for early arrival audit");
            float targetHeat=flow.HeatAt(target);bool targetFire=target.GetFirstThing<Fire>(map)!=null;
            Log.Message($"[FireFlowQA] EARLY AUDIT {flow.ability}; time={flow.scene.time:F3}; target heat={targetHeat:F3}; target HP={farFuel.HitPoints}/{initialFarHp}; target fire={targetFire}; all local ignitions={flow.ignitions}; all hit calls={flow.damageCalls}");
            // A narrow mouth-fed stream can contact a nearer fuel cell before
            // reaching the selected distant aim point. Audit the destination,
            // rather than mistaking any legitimate local ignition for a hit.
            if(targetHeat>0||farFuel.HitPoints!=initialFarHp||targetFire)throw new Exception("Premature destination damage/ignition before visual arrival");
            foreach(var owner in new MapComponent[]{map.GetComponent<MapComponent_NinjutsuEffects>(),map.GetComponent<MapComponent_FireWindArts>()})
                foreach(string name in new[]{"streams","scheduledShots","missiles","fields"})
                    if(AccessTools.Field(owner.GetType(),name)?.GetValue(owner) is IList items&&items.Count>0)throw new Exception("Legacy payload still running: "+name);
            Log.Message("[FireFlowQA] EARLY PASS "+flow.ability+"; target cold; HP unchanged; no ignition; no legacy payload.");
        }
        void CheckContact()
        {
            var flow=map.GetComponent<FlowMap>().Latest;if(flow==null)throw new Exception("Flow ended before contact audit");
            if(flow.damageCalls==0||flow.ignitions==0)throw new Exception($"Flow contact failed to burn real fuel: {flow.ability}; hits={flow.damageCalls}; ignitions={flow.ignitions}");
            Log.Message($"[FireFlowQA] CONTACT PASS {flow.ability}; hit calls={flow.damageCalls}; fires={flow.ignitions}; first damage={flow.firstDamageAt:F2}; first ignition={flow.firstIgnitionAt:F2}.");
        }
        void CleanupBattle()
        {
            foreach(var owner in new MapComponent[]{map.GetComponent<MapComponent_NinjutsuEffects>(),map.GetComponent<MapComponent_FireWindArts>()})
                foreach(string name in new[]{"streams","scheduledShots","delayedCasts","missiles","fields","visualPulses","windPressurePulses"})
                    if(AccessTools.Field(owner.GetType(),name)?.GetValue(owner) is IList items)items.Clear();
            foreach(var fire in map.listerThings.AllThings.OfType<Fire>().ToList())fire.Destroy(DestroyMode.Vanish);
            foreach(var injury in caster.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())injury.Heal(10000);
            if(caster.GetAttachment(ThingDefOf.Fire) is Fire attached)attached.Destroy(DestroyMode.Vanish);
            caster.pather?.StopDead();caster.Position=origin;caster.Notify_Teleported(false,false);if(caster.drafter!=null)caster.drafter.Drafted=true;
        }
        public static void NextWall()
        {if(Current?.Permitted==true)Current.SetWall((Current.wallShape+1)%6);else Messages.Message("墙体布置仅用于隔离测试地图。",MessageTypeDefOf.RejectInput,false);}
        void SetWall(int value)
        {
            wallShape=value;foreach(var wall in walls)if(wall.Spawned)wall.Destroy(DestroyMode.Vanish);walls.Clear();map.GetComponent<FlowMap>().ClearAll();int x=origin.x+13,z=origin.z;
            var cells=new HashSet<IntVec3>();Action<int,int,int,int> line=(x0,z0,x1,z1)=>{for(int zz=z0;zz<=z1;zz++)for(int xx=x0;xx<=x1;xx++)cells.Add(new IntVec3(xx,0,zz));};
            if(value==1||value==2)line(x,z-7,x,z+7);
            if(value==2)line(x,z-7,x+9,z-7);
            if(value==3){line(x,z-7,x+9,z-7);line(x,z+7,x+9,z+7);line(x+9,z-7,x+9,z+7);}
            if(value==4){line(x,z-11,x,z-2);line(x,z+2,x,z+11);}
            if(value==5){line(x,z-7,x+16,z-7);line(x,z+7,x+16,z+7);line(x,z-7,x,z+7);line(x+16,z-7,x+16,z+7);}
            foreach(var cell in cells)if(cell.InBounds(map)&&cell.GetFirstPawn(map)==null){var wall=ThingMaker.MakeThing(ThingDefOf.Wall,DefDatabase<ThingDef>.GetNamed("BlocksGranite"));GenSpawn.Spawn(wall,cell,map);wall.SetFaction(Faction.OfPlayer);walls.Add(wall);}
            Messages.Message(new[]{"无墙","直墙","L形墙","U形墙","缺口墙","封闭围墙"}[value],MessageTypeDefOf.NeutralEvent,false);
        }
    }
}
