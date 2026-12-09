using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    // Only an explicitly launched isolated quick-test profile can run this.
    public sealed class SteamRegressionFixture:MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        Pawn left,right;IntVec3 a,b;int phase=-1,start;bool done;
        readonly List<string> results=new List<string>();
        static readonly System.Reflection.FieldInfo pressureIndex=AccessTools.Field(typeof(MapComponent_ElementalPressure),"index"),clouds=AccessTools.Field(typeof(MapComponent_ElementalSteam),"clouds");
        bool Permitted=>NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")&&NinjutsuSystem.NinjaLaunchArguments216.Passed("windsteamtest")&&GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/wind-flow-qa",StringComparison.OrdinalIgnoreCase);
        public SteamRegressionFixture(Map map):base(map){}
        Dictionary<IntVec3,ElementalPressureRecord> Records=>(Dictionary<IntVec3,ElementalPressureRecord>)pressureIndex.GetValue(map.GetComponent<MapComponent_ElementalPressure>());
        int Clouds=>((IList)clouds.GetValue(map.GetComponent<MapComponent_ElementalSteam>())).Count;
        public override void MapComponentTick()
        {
            if(!Permitted||done)return;
            try
            {
                if(phase<0){Prepare();Begin(0);return;}
                if(Find.TickManager.TicksGame-start<210)return;
                var e=map.GetComponent<ElementalFlowMap>();
                if(phase==0)
                {
                    var wet=Records.FirstOrDefault(p=>p.Value.nature==ChakraNature.Water&&p.Value.expires>Find.TickManager.TicksGame);
                    if(wet.Value==null)throw new Exception("Water cast never reached the native pressure bridge");
                    int count=Records.Count(p=>p.Value.nature==ChakraNature.Water&&p.Value.expires>Find.TickManager.TicksGame);
                    var external=Records.First(p=>p.Key!=wet.Key&&p.Value.nature==ChakraNature.Water&&p.Value.expires>Find.TickManager.TicksGame).Key;
                    map.GetComponent<MapComponent_ElementalPressure>().Touch(left,ChakraNature.Water,external,3000,10000);
                    map.GetComponent<WaterFlowMap>().ClearAll();
                    bool phantom=map.GetComponent<MapComponent_ElementalPressure>().HasWater(wet.Key);
                    ElementalPressure.Touch(left,ChakraNature.Fire,wet.Key,map,10);
                    string evidence=$"waterMarkers={count}; afterClearWater={phantom}; steamClouds={Clouds}";
                    if(NinjutsuSystem.NinjaLaunchArguments216.Passed("steamrepro")){Log.Message("[SteamQA] BEFORE "+evidence);done=true;Find.TickManager.Pause();return;}
                    if(phantom||Clouds!=0)throw new Exception("Cleared water generated phantom steam: "+evidence);
                    if(!map.GetComponent<MapComponent_ElementalPressure>().HasWater(external))throw new Exception("Clearing fluid erased a later independent water ability");
                    Pass("cleared water + fire: "+evidence+"; independentWaterPreserved=True");Begin(1);
                }
                else if(phase==1)
                {
                    if(e.WindFireContacts==0||e.SteamCount!=0||e.ReactionContacts!=0||Clouds!=0)throw new Exception($"Wind/fire steam: windFire={e.WindFireContacts} fluidSteam={e.SteamCount} thermal={e.ReactionContacts} legacySteam={Clouds}");
                    Pass($"wind + fire: contacts={e.WindFireContacts}; fluidSteam=0; legacySteam=0");Begin(2);
                }
                else
                {
                    if(e.ReactionContacts==0||e.SteamCount==0||e.EvaporatedWorld<=0)throw new Exception("Real water/fire stopped producing steam");
                    Pass($"water + fire: contacts={e.ReactionContacts}; steam={e.SteamCount}; evaporated={e.EvaporatedWorld:F4}");
                    Log.Message("[SteamQA] COMPLETE all 3 regression cases passed");File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,"steam-results.txt"),results);done=true;Find.TickManager.Pause();
                }
            }
            catch(Exception ex){done=true;Find.TickManager.Pause();Log.Error("[SteamQA] FAILED "+ex);}
        }
        void Pass(string text){results.Add(text);Log.Message("[SteamQA] PASS "+text);}
        void Prepare()
        {
            a=map.Center+new IntVec3(-16,0,0);b=map.Center+new IntVec3(16,0,0);
            foreach(var c in CellRect.CenteredOn(map.Center,65,45).ClipInsideMap(map))
            {foreach(var t in c.GetThingList(map).ToList()){if(t is Pawn||t is Mote)continue;if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);}map.terrainGrid.SetTerrain(c,TerrainDefOf.Concrete);map.roofGrid.SetRoof(c,null);}
            left=Create("SteamQA Wind",a);right=Create("SteamQA FireWater",b);
            foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())if(p!=left&&p!=right){p.Position=map.Center+new IntVec3(0,0,38);p.Notify_Teleported(false,true);}
            Find.Selector.ClearSelection();Find.Selector.Select(left);CameraJumper.TryJump(map.Center,map);map.weatherManager.TransitionTo(WeatherDefOf.Clear);
        }
        Pawn Create(string name,IntVec3 at){var p=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);p.Name=new NameSingle(name);GenSpawn.Spawn(p,at,map);p.drafter.Drafted=true;return p;}
        void Begin(int next)
        {
            map.GetComponent<FlowMap>().ClearAll();map.GetComponent<WaterFlowMap>().ClearAll();map.GetComponent<WindFlowMap>().ClearAll();map.GetComponent<ElementalFlowMap>().ClearAll();
            foreach(var r in Records.Values)r.expires=0;((IList)clouds.GetValue(map.GetComponent<MapComponent_ElementalSteam>())).Clear();
            foreach(var t in map.listerThings.AllThings.Where(t=>t is Fire).ToList())t.Destroy(DestroyMode.Vanish);
            phase=next;start=Find.TickManager.TicksGame;
            if(phase==0)map.GetComponent<WaterFlowMap>().BeginWindTest(right,a.ToVector3Shifted(),300);
            else if(phase==1){map.GetComponent<WindFlowMap>().Test(left,"NS_WindBreakthrough",b.ToVector3Shifted(),3,3000);map.GetComponent<FlowMap>().BeginWindTest(right,a.ToVector3Shifted(),300);}
            else{map.GetComponent<FlowMap>().BeginWindTest(left,b.ToVector3Shifted(),300);map.GetComponent<WaterFlowMap>().BeginWindTest(right,a.ToVector3Shifted(),300);}
            Log.Message("[SteamQA] BEGIN "+phase);Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;
        }
    }
}
