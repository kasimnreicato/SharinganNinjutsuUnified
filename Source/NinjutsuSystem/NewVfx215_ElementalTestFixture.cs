using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    // Strictly opt-in; only the new quicktest map in this isolated profile.
    public sealed class ElementalTestFixture:MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        internal static ElementalTestFixture Current;Pawn fire,water;IntVec3 a,b;bool prepared,done;int phase,next,audit,early;readonly List<Thing> walls=new List<Thing>();
        bool Permitted=>NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")&&(NinjutsuSystem.NinjaLaunchArguments216.Passed("flowcollisiontest")&&GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/elemental-flow-qa",StringComparison.OrdinalIgnoreCase)||QualityBenchmarkFixture.Requested);
        public ElementalTestFixture(Map map):base(map){}
        public override void MapComponentTick()
        {
            if(!Permitted||done)return;
            try
            {
                if(!prepared){Prepare();if(QualityBenchmarkFixture.Requested){done=true;Find.TickManager.Pause();}return;}int now=Find.TickManager.TicksGame;
                if(early>0&&now>=early){early=0;var e=map.GetComponent<ElementalFlowMap>();if(e.ReactionContacts!=0||e.SteamCount!=0)throw new Exception("Steam appeared before fronts reached each other");Log.Message("[ElementalFlowQA] EARLY PASS no steam before actual front contact.");}
                if(audit>0&&now>=audit)
                {
                    audit=0;var e=map.GetComponent<ElementalFlowMap>();var f=map.GetComponent<FlowMap>().Latest;var w=map.GetComponent<WaterFlowMap>().Latest;
                    if(f==null||w==null)throw new Exception("A cast disappeared during coupled update");
                    if(phase==1){if(e.ReactionContacts!=0)throw new Exception("Thermal reaction crossed a closed wall");}
                    else if(e.ReactionContacts<10||e.SteamCount<1||e.EvaporatedWorld<=0)throw new Exception("No live coupled reaction/steam");
                    if(Math.Abs(e.RemovedHeat-e.SteamEnergy)>.001||Math.Abs(w.scene.Balance)>.2)throw new Exception("Thermal or water ledger mismatch");
                    Log.Message($"[ElementalFlowQA] CONTACT PASS phase={phase}; {f.ability} vs {w.ability}; contacts={e.ReactionContacts}; steam={e.SteamCount}; evaporated={e.EvaporatedWorld:F4}; heat={e.RemovedHeat:F4}; steamEnergy={e.SteamEnergy:F4}; waterBalance={w.scene.Balance:F5}; updateMean={e.MeanMs:F2}ms peak={e.PeakMs:F2}ms.");
                }
                if(now<next)return;
                if(phase==0){Start(0,true,false);phase++;early=now+6;audit=now+150;next=now+240;return;}
                if(phase==1){Start(0,false,false);phase++;early=now+6;audit=now+150;next=now+270;return;}
                if(phase==2){Start(1,false,false);phase++;early=now+6;audit=now+150;next=now+270;return;}
                if(phase==3){Start(1,false,true);phase++;early=now+6;audit=now+150;next=now+153;return;}
                done=true;Find.TickManager.Pause();Find.Selector.ClearSelection();Find.Selector.Select(fire);CameraJumper.TryJump(map.Center,map);
                Log.Message($"[ElementalFlowQA] COMPLETE wall separation, opposing jets, wide fire/water, diagonal live review; {Screen.width}x{Screen.height}; no colony loaded or saved.");
            }
            catch(Exception e){done=true;Find.TickManager.Pause();Log.Error("[ElementalFlowQA] FAILED "+e);}
        }
        void Prepare()
        {
            prepared=true;Current=this;a=map.Center+new IntVec3(-18,0,0);b=map.Center+new IntVec3(18,0,0);
            var area=CellRect.CenteredOn(map.Center,QualityBenchmarkFixture.Requested?82:38,QualityBenchmarkFixture.Requested?72:33);area.ClipInsideMap(map);
            foreach(var cell in area){foreach(var t in cell.GetThingList(map).ToList()){if(t is Pawn||t is Mote)continue;if(t.def.destroyable)t.Destroy(DestroyMode.Vanish);else t.DeSpawn(DestroyMode.Vanish);}map.terrainGrid.SetTerrain(cell,TerrainDefOf.Concrete);if(QualityBenchmarkFixture.Requested)map.roofGrid.SetRoof(cell,null);}
            fire=Create("FireFlow",a,ChakraNature.Fire);water=Create("WaterFlow",b,ChakraNature.Water);
            foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())if(p!=fire&&p!=water&&p.Faction==Faction.OfPlayer){p.pather?.StopDead();p.Position=map.Center+new IntVec3(0,0,35);p.Notify_Teleported(false,false);if(p.drafter!=null)p.drafter.Drafted=true;}
            new Harmony("codex.ninjavfx.collision.qa").Patch(AccessTools.Method(typeof(Thing),"TakeDamage"),prefix:new HarmonyMethod(typeof(ElementalTestFixture),nameof(Protect)));
            Find.Selector.ClearSelection();Find.Selector.Select(fire);CameraJumper.TryJump(map.Center,map);map.weatherManager.TransitionTo(WeatherDefOf.Clear);Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;next=Find.TickManager.TicksGame+60;
            Log.Message($"[ElementalFlowQA] READY isolated arena {Screen.width}x{Screen.height}; primary 2K monitor requested.");
        }
        Pawn Create(string name,IntVec3 at,ChakraNature nature)
        {
            Pawn p=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);GenSpawn.Spawn(p,at,map);p.Name=new NameSingle(name);
            var affinity=ChakraAffinityUtility.Ensure(p);affinity.initialized=true;affinity.noChakra=false;affinity.primary=(int)nature;affinity.innate=new List<int>{0,1,2,3,4};affinity.acquired.Clear();ChakraUtility.Ensure(p);ChakraUtility.Comp(p).chakra=10000;
            foreach(string id in FlowMap.Abilities.Concat(WaterFlowMap.Abilities)){p.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));for(int i=0;i<600;i++)ChakraUtility.Comp(p).RecordUse(id);}if(p.drafter!=null)p.drafter.Drafted=true;return p;
        }
        static void Protect(Thing __instance,ref DamageInfo __0){if(Current?.Permitted==true&&__instance is Pawn)__0.SetAmount(0);}
        void Move(Pawn p,IntVec3 to){p.pather?.StopDead();p.Position=to;p.Notify_Teleported(false,true);p.Drawer.tweener.ResetTweenedPosToRoot();if(p.drafter!=null)p.drafter.Drafted=true;}
        internal void Start(int wide,bool barrier,bool diagonal,bool fixedSeed=false)
        {
            if(QualityBenchmarkFixture.Requested)map.weatherManager.TransitionTo(WeatherDefOf.Clear);
            map.GetComponent<FlowMap>().ClearAll();map.GetComponent<WaterFlowMap>().ClearAll();map.GetComponent<ElementalFlowMap>().ClearAll();foreach(var wall in walls)if(wall.Spawned)wall.Destroy(DestroyMode.Vanish);walls.Clear();
            foreach(var f in map.listerThings.AllThings.OfType<Fire>().ToList())f.Destroy(DestroyMode.Vanish);
            a=map.Center+new IntVec3(-18,0,diagonal?-8:0);b=map.Center+new IntVec3(18,0,diagonal?8:0);Move(fire,a);Move(water,b);
            if(barrier)for(int z=map.Center.z-30;z<=map.Center.z+30;z++){var wall=ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Plasteel);GenSpawn.Spawn(wall,new IntVec3(map.Center.x,0,z),map);walls.Add(wall);}
            string fid=wide==1?"NS_GreatFireAnnihilation":"NS_FlameBullet",wid=wide==1?"NS_GreatWaterfall":"NS_WaterCuttingWave";
            Verse.Current.Game.GetComponent<GameComponent_NinjutsuCastLevels>().Set(fire,fid,3);Verse.Current.Game.GetComponent<GameComponent_NinjutsuCastLevels>().Set(water,wid,3);
            if(fixedSeed){map.GetComponent<FlowMap>().BeginBenchmark(fire,b.ToVector3Shifted());map.GetComponent<WaterFlowMap>().BeginBenchmark(water,a.ToVector3Shifted());}
            else{if(wide==1)map.GetComponent<MapComponent_NinjutsuEffects>().StartGreatFireAnnihilation(fire,b);else FireWindArts.Cast(fire,fid,new LocalTargetInfo(b));EarthWaterArts.Cast(water,wid,new LocalTargetInfo(a));}
            Log.Message($"[ElementalFlowQA] CAST {fid} vs {wid}; wall={barrier} diagonal={diagonal}; active={map.GetComponent<FlowMap>().ActiveCount}/{map.GetComponent<WaterFlowMap>().ActiveCount}; powers={map.GetComponent<FlowMap>().Latest?.pressure:F2}/{map.GetComponent<WaterFlowMap>().Latest?.pressure:F2}");
        }
        internal static bool Available=>Current?.Permitted==true;
        internal static void FixedClash(){if(Available)Current.Start(1,false,true,true);}
        internal static void StopAutoReview(){if(!Available)return;Current.done=true;Current.audit=Current.early=0;}
        internal static void SelectTester(){if(!Available)return;Find.Selector.ClearSelection();Find.Selector.Select(Current.fire);CameraJumper.TryJump(Current.map.Center,Current.map);}
        internal static void Replay(){if(!Available)return;QualityBenchmarkFixture.CancelForManual();var c=Current;c.done=false;c.phase=4;c.Start(1,false,true);c.early=Find.TickManager.TicksGame+6;c.audit=Find.TickManager.TicksGame+150;c.next=Find.TickManager.TicksGame+153;Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;}
    }
}
