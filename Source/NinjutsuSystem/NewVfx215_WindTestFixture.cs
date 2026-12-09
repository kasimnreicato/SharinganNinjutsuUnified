using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    public sealed class WindTestFixture:MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        static WindTestFixture current;Pawn wind,opponent;IntVec3 a,b;readonly List<Thing> walls=new List<Thing>();bool prepared,running,finished;int scenario,start,renderFrame=-1;long lastFrame;bool previousMeasure;
        readonly List<double> frames=new List<double>(),solver=new List<double>();readonly List<string> rows=new List<string>();bool sawBurst;int burstFrames,cutAttempts;float closestBurst,initialBurst;
        static readonly string[] Names={"强风对火","弱风对火","强风对水","弱风对水","大突破穿缺口","风刃撞墙","真空玉撞墙","真空大玉撞墙","螺旋手里剑持续风压"};
        bool Permitted=>NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")&&NinjutsuSystem.NinjaLaunchArguments216.Passed("windflowtest")&&GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/wind-flow-qa",StringComparison.OrdinalIgnoreCase);
        public WindTestFixture(Map map):base(map){}
        public override void MapComponentTick()
        {
            if(!Permitted||NinjutsuSystem.NinjaLaunchArguments216.Passed("vfxintegrationtest")&&!IntegrationFixture215.Completed)return;try
            {
                if(!prepared){Prepare();StartAll();return;}if(!running)return;int elapsed=Find.TickManager.TicksGame-start;
                var e=map.GetComponent<ElementalFlowMap>();if(elapsed>(scenario==8?360:80)&&elapsed<(scenario==8?500:220))solver.Add(e.LastMs);
                if(scenario==8&&map.GetComponent<WindFlowMap>().Latest?.scene.kind==WindKind.Burst){var burst=map.GetComponent<WindFlowMap>().Latest;sawBurst=true;burstFrames++;closestBurst=Math.Min(closestBurst,opponent.Position.DistanceTo(b));if(burstFrames%60==1)Log.Message($"[WindFlowQA] BURST tick={elapsed} origin={burst.origin} target={opponent.Position} density={burst.At(opponent.Position):F4} radius={(burst.attachment as RasenshurikenField)?.Radius:F2} cuts={cutAttempts} distance={closestBurst:F2} gridMax={burst.scene.grid.fuel.Max():F3}");}
                if(elapsed<(scenario==8?650:250))return;Audit();scenario++;if(scenario==9){running=false;finished=true;File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,"wind-results.csv"),new[]{"scenario,avgFps,p95ms,meanSolverMs,fireContacts,waterContacts,absorbedCells,removedFire,pushedWater,burstTicks"}.Concat(rows),new UTF8Encoding(false));Log.Message($"[WindFlowQA] COMPLETE {rows.Count} native scenarios passed; no colony loaded or saved.");Preview(4);Find.TickManager.Pause();return;}Begin();
            }catch(Exception e){running=false;Find.TickManager.Pause();Log.Error("[WindFlowQA] FAILED "+e);}
        }
        void Prepare()
        {
            prepared=true;current=this;a=map.Center+new IntVec3(-16,0,0);b=map.Center+new IntVec3(16,0,0);var arena=CellRect.CenteredOn(map.Center,65,45);arena.ClipInsideMap(map);
            foreach(var cell in arena){foreach(var thing in cell.GetThingList(map).ToList()){if(thing is Pawn||thing is Mote)continue;if(thing.def.destroyable)thing.Destroy(DestroyMode.Vanish);else thing.DeSpawn(DestroyMode.Vanish);}map.terrainGrid.SetTerrain(cell,TerrainDefOf.Concrete);map.roofGrid.SetRoof(cell,null);}
            wind=Create("WindFlow Tester",a);opponent=Create("Element Tester",b);foreach(var p in map.mapPawns.AllPawnsSpawned.ToList())if(p!=wind&&p!=opponent&&p.Faction==Faction.OfPlayer)Move(p,map.Center+new IntVec3(0,0,38));
            new Harmony("codex.ninjavfx.wind.qa").Patch(AccessTools.Method(typeof(Thing),"TakeDamage"),prefix:new HarmonyMethod(typeof(WindTestFixture),nameof(Protect)));
            Find.Selector.ClearSelection();Find.Selector.Select(wind);CameraJumper.TryJump(map.Center,map);map.weatherManager.TransitionTo(WeatherDefOf.Clear);VfxMod.Settings.quality=VfxQuality.Medium;Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;
            Log.Message($"[WindFlowQA] READY {Screen.width}x{Screen.height}; isolated profile; 4 dominance cases, walls, native Rasenshuriken launch.");
        }
        Pawn Create(string name,IntVec3 pos)
        {
            Pawn p=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);GenSpawn.Spawn(p,pos,map);p.Name=new NameSingle(name);var c=ChakraAffinityUtility.Ensure(p);c.initialized=true;c.noChakra=false;c.primary=2;c.innate=new List<int>{0,1,2,3,4};c.acquired.Clear();ChakraUtility.Ensure(p);ChakraUtility.Comp(p).chakra=10000;
            foreach(string id in WindFlowMap.Abilities.Concat(FlowMap.Abilities).Concat(WaterFlowMap.Abilities).Concat(new[]{"NS_Rasenshuriken"})){var def=DefDatabase<AbilityDef>.GetNamedSilentFail(id);if(def!=null)p.abilities.GainAbility(def);}
            if(p.drafter!=null)p.drafter.Drafted=true;return p;
        }
        static void Protect(Thing __instance,ref DamageInfo __0){if(current?.Permitted==true&&__instance is Pawn){if(__instance==current.opponent&&__0.Def==DamageDefOf.Cut&&__0.Amount>0)current.cutAttempts++;__0.SetAmount(0);}}
        void Move(Pawn p,IntVec3 at){p.pather?.StopDead();p.Position=at;p.Notify_Teleported(false,true);p.Drawer.tweener.ResetTweenedPosToRoot();if(p.drafter!=null)p.drafter.Drafted=true;}
        void Clear()
        {
            map.GetComponent<FlowMap>().ClearAll();map.GetComponent<WaterFlowMap>().ClearAll();map.GetComponent<WindFlowMap>().ClearAll();map.GetComponent<ElementalFlowMap>().ClearAll();foreach(var w in walls)if(w.Spawned)w.Destroy(DestroyMode.Vanish);walls.Clear();
            foreach(var thing in map.listerThings.AllThings.Where(t=>t is Fire||t is RasenshurikenField||t is Projectile_Rasenshuriken).ToList())thing.Destroy(DestroyMode.Vanish);Move(wind,a);Move(opponent,b);
        }
        void StartAll(){scenario=NinjutsuSystem.NinjaLaunchArguments216.Passed("windrasentest")?8:0;rows.Clear();finished=false;running=true;Begin();}
        void Begin()
        {
            Clear();start=Find.TickManager.TicksGame;frames.Clear();solver.Clear();previousMeasure=false;lastFrame=0;sawBurst=false;burstFrames=0;cutAttempts=0;
            if(scenario<4)
            {
                map.GetComponent<WindFlowMap>().Test(wind,"NS_WindBreakthrough",b.ToVector3Shifted(),3,scenario%2==0?3000:15);
                if(scenario<2)map.GetComponent<FlowMap>().BeginWindTest(opponent,a.ToVector3Shifted(),300);else map.GetComponent<WaterFlowMap>().BeginWindTest(opponent,a.ToVector3Shifted(),300);
            }
            else if(scenario<8)
            {
                for(int z=map.Center.z-18;z<=map.Center.z+18;z++){if(scenario==4&&Math.Abs(z-map.Center.z)<2)continue;var wall=ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Plasteel);GenSpawn.Spawn(wall,new IntVec3(map.Center.x,0,z),map);walls.Add(wall);}
                Move(opponent,map.Center+new IntVec3(-8,0,0));string id=WindFlowMap.Abilities[scenario-4];map.GetComponent<WindFlowMap>().Test(wind,id,b.ToVector3Shifted(),5,1000);
            }
            else
            {
                Move(opponent,b+new IntVec3(2,0,1));initialBurst=closestBurst=opponent.Position.DistanceTo(b);ChakraAffinityUtility.Get(opponent).primary=(int)ChakraNature.Lightning;Verse.Current.Game.GetComponent<GameComponent_NinjutsuCastLevels>().Set(wind,"NS_Rasenshuriken",3);ChakraUtility.Comp(wind).chakra=10000;
                map.GetComponent<MapComponent_NinjutsuEffects>().StartRasenshurikenCharge(wind,new LocalTargetInfo(b));
            }
            Log.Message("[WindFlowQA] BEGIN "+scenario+" "+Names[scenario]);Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;
        }
        void Audit()
        {
            var e=map.GetComponent<ElementalFlowMap>();var air=map.GetComponent<WindFlowMap>().Latest;
            if(scenario<2&&e.WindFireContacts==0)throw new Exception("Wind/fire missed each other");if(scenario==0&&e.WindExtinguished<=0)throw new Exception("Strong wind did not extinguish fire");if(scenario==1&&e.WindAbsorbedCells==0)throw new Exception("Weak wind not absorbed by fire");
            if(scenario==2&&(e.WindWaterContacts==0||e.WindMovedWater<=0))throw new Exception("Strong wind did not displace water");if(scenario==3&&(e.WindWaterContacts==0||e.WindAbsorbedCells==0))throw new Exception("Weak wind not absorbed by water");
            if(scenario>4&&scenario<8&&air?.scene.wallHits<=0)throw new Exception("Wind projectile missed blocking wall");if(scenario==8&&(!sawBurst||burstFrames<100))throw new Exception("Rasenshuriken did not sustain wind field after native launch");
            if(scenario==4&&(air==null||air.pushCalls==0||air.damageCalls!=0||cutAttempts!=0||walls.Any(w=>w.HitPoints!=w.MaxHitPoints)))throw new Exception("Ordinary airflow must push without cutting or damaging buildings");
            if(scenario>4&&scenario<8&&(air==null||air.pushCalls==0||air.buildingDamageCalls==0||cutAttempts==0))throw new Exception("Cutting wind must push targets, cut, and damage the wall face");
            if(scenario==8&&(closestBurst>=initialBurst||cutAttempts<2))throw new Exception($"Rasenshuriken must pull inward and continuously cut: {initialBurst:F2}->{closestBurst:F2}, cuts={cutAttempts}, burstTicks={burstFrames}");
            double fps=frames.Count>0?1000/frames.Average():0;var sorted=frames.OrderBy(x=>x).ToArray();double p95=sorted.Length>0?sorted[(int)((sorted.Length-1)*.95)]:0,ms=solver.Count>0?solver.Average():0;
            rows.Add(string.Join(",",new[]{Names[scenario],fps.ToString("F2",CultureInfo.InvariantCulture),p95.ToString("F2",CultureInfo.InvariantCulture),ms.ToString("F2",CultureInfo.InvariantCulture),e.WindFireContacts.ToString(),e.WindWaterContacts.ToString(),e.WindAbsorbedCells.ToString(),e.WindExtinguished.ToString("F3",CultureInfo.InvariantCulture),e.WindMovedWater.ToString("F3",CultureInfo.InvariantCulture),burstFrames.ToString()}));
            Log.Message($"[WindFlowQA] PASS {scenario} {Names[scenario]}: fps={fps:F1} p95={p95:F1}ms solver={ms:F1}ms fire={e.WindFireContacts} water={e.WindWaterContacts} absorbed={e.WindAbsorbedCells} removedFire={e.WindExtinguished:F1} movedWater={e.WindMovedWater:F1} burstTicks={burstFrames} pushes={air?.pushCalls} cuts={cutAttempts} wallHits={air?.buildingDamageCalls} pull={initialBurst:F2}->{closestBurst:F2}.");
        }
        void Preview(int index){running=false;scenario=index;Begin();running=false;}
        public override void MapComponentDraw()
        {
            if(!Permitted||!running||Find.CurrentMap!=map||RealTime.frameCount==renderFrame)return;renderFrame=RealTime.frameCount;long now=Stopwatch.GetTimestamp();int age=Find.TickManager.TicksGame-start;bool measure=age>=(scenario==8?360:85)&&age<=(scenario==8?500:225)&&Find.TickManager.CurTimeSpeed==TimeSpeed.Normal;
            if(measure&&previousMeasure&&lastFrame>0)frames.Add((now-lastFrame)*1000.0/Stopwatch.Frequency);previousMeasure=measure;lastFrame=now;
        }
        public override void MapComponentOnGUI()
        {
            if(!Permitted||!prepared)return;var rect=new Rect(18,100,590,finished?360:205);Widgets.DrawWindowBackground(rect);Widgets.Label(new Rect(28,108,565,28),"风遁接入测试 · "+(running?Names[scenario]:"可手动试播"));
            for(int i=0;i<3;i++){var q=(VfxQuality)i;if(Widgets.ButtonText(new Rect(28+i*186,140,178,30),VisualQuality.Name(q)))VfxMod.ApplyQuality(q);}
            if(Widgets.ButtonText(new Rect(28,180,178,30),"重测全部"))StartAll();if(Widgets.ButtonText(new Rect(214,180,178,30),"切换风遁/碰撞场景")){Preview((scenario+1)%Names.Length);Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;}if(Widgets.ButtonText(new Rect(400,180,178,30),"风遁试验台"))Find.WindowStack.Add(new WindFlowWindow(wind));
            var e=map.GetComponent<ElementalFlowMap>();Widgets.Label(new Rect(28,221,560,65),$"水火接触：{e.WindFireContacts} / {e.WindWaterContacts}  风压吸收格：{e.WindAbsorbedCells}\n本次流体更新：{e.LastMs:F1} ms · 完成后保留测试地图供操作");
            if(finished)Widgets.Label(new Rect(28,290,560,160),string.Join("\n",rows.Select(r=>r.Split(',')).Select(r=>r[0]+"："+r[1]+" FPS")));
        }
    }
}

