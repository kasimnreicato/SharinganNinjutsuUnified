using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    public sealed class QualityBenchmarkFixture:MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        sealed class Result
        {
            internal readonly string name;internal readonly List<double> frames=new List<double>(2000),solver=new List<double>(1000);
            internal double fire,water,evaporation;internal int contacts,unfocused;internal bool fingerprint;
            internal Result(string name){this.name=name;}
        }
        readonly Result idle=new Result("空场");Result[] results;bool running,finished,measuringPrevious,checkedCycle;int castIndex=-1,startTick,lastFrame=-1,preview=-1;long lastStamp;VfxQuality original;
        internal static bool Requested=>NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")&&NinjutsuSystem.NinjaLaunchArguments216.Passed("flowqualitytest")&&GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/quality-flow-qa",StringComparison.OrdinalIgnoreCase);
        public QualityBenchmarkFixture(Map map):base(map){}
        internal static void CancelForManual(){if(!Requested||Find.CurrentMap==null)return;var c=Find.CurrentMap.GetComponent<QualityBenchmarkFixture>();if(!c.running)return;c.running=false;c.finished=false;c.measuringPrevious=false;c.preview=-1;Log.Message("[QualityFPS] CANCELLED manual quality/replay operation; incomplete samples discarded.");}
        internal void Start()
        {
            if(!Requested||running||!ElementalTestFixture.Available)return;original=VfxMod.Settings.quality;results=new[]{new Result("流畅"),new Result("普通"),new Result("极致")};idle.frames.Clear();idle.solver.Clear();idle.unfocused=0;
            ElementalTestFixture.StopAutoReview();map.GetComponent<FlowMap>().ClearAll();map.GetComponent<WaterFlowMap>().ClearAll();map.GetComponent<ElementalFlowMap>().ClearAll();running=true;finished=false;castIndex=-1;startTick=Find.TickManager.TicksGame;measuringPrevious=false;lastStamp=0;lastFrame=-1;preview=-1;
            Find.TickManager.CurTimeSpeed=TimeSpeed.Normal;Log.Message($"[QualityFPS] START {Screen.width}x{Screen.height}; normal game speed; idle baseline then 6 alternating rounds x 3 qualities; first round warm-up; measure only contact window 1.5-3.3s; parallelNumericSteps={ElementalFlowMap.UsesParallelSteps}, cores={Environment.ProcessorCount}.");
        }
        bool Measuring
        {
            get{if(!running||Find.TickManager.Paused)return false;int elapsed=Find.TickManager.TicksGame-startTick;return castIndex<0?elapsed>=60&&elapsed<360:castIndex>=3&&elapsed>=90&&elapsed<198;}
        }
        Result Active=>castIndex<0?idle:results[castIndex%3];
        internal static void RecordSolver(Map map,float ms){if(!Requested)return;var fixture=map.GetComponent<QualityBenchmarkFixture>();if(fixture.Measuring)fixture.Active.solver.Add(ms);}
        public override void MapComponentDraw()
        {
            if(!Requested||!running||Find.CurrentMap!=map)return;int frame=RealTime.frameCount;if(frame==lastFrame)return;lastFrame=frame;long stamp=Stopwatch.GetTimestamp();bool measuring=Measuring;
            if(measuring&&measuringPrevious&&lastStamp!=0){Active.frames.Add((stamp-lastStamp)*1000.0/Stopwatch.Frequency);if(!Application.isFocused)Active.unfocused++;}
            lastStamp=stamp;measuringPrevious=measuring;
        }
        public override void MapComponentTick()
        {
            if(!Requested)return;int now=Find.TickManager.TicksGame;
            if(preview>=0&&now>=preview){preview=-1;Find.TickManager.Pause();ElementalTestFixture.SelectTester();}
            if(!running)return;
            try
            {
                int elapsed=now-startTick;
                if(castIndex>=3&&elapsed>=150&&!checkedCycle){checkedCycle=true;CheckFingerprint(Active);}
                if(elapsed<(castIndex<0?360:210))return;
                castIndex++;if(castIndex>=18){Finish();return;}
                VfxMod.Settings.quality=(VfxQuality)(castIndex%3);ElementalTestFixture.FixedClash();startTick=now;checkedCycle=false;measuringPrevious=false;lastStamp=0;
            }
            catch(Exception e){running=false;Find.TickManager.Pause();Log.Error("[QualityFPS] FAILED "+e);}
        }
        void CheckFingerprint(Result r)
        {
            var f=map.GetComponent<FlowMap>().Latest;var w=map.GetComponent<WaterFlowMap>().Latest;var e=map.GetComponent<ElementalFlowMap>();
            if(f==null||w==null||e.ReactionContacts==0||e.SteamCount==0)throw new Exception("No live clash during FPS capture");
            double fire=0;for(int i=0;i<f.scene.grid.n;i++)fire+=f.scene.grid.fuel[i]*f.scene.grid.heat[i]*(1+i%31);
            double water=w.scene.Mass,evap=e.EvaporatedWorld;
            if(r.fingerprint&&(Math.Abs(r.fire-fire)>.02||Math.Abs(r.water-water)>.02||Math.Abs(r.evaporation-evap)>.002))throw new Exception($"Fixed-seed physics changed between repetitions: index={castIndex}, fire={r.fire:R}/{fire:R}, water={r.water:R}/{water:R}, evaporation={r.evaporation:R}/{evap:R}, powers={f.pressure:R}/{w.pressure:R}, origin={w.origin}");
            r.fire=fire;r.water=water;r.evaporation=evap;r.contacts=e.ReactionContacts;r.fingerprint=true;
        }
        static double Percentile(List<double> data,double p){if(data.Count==0)return 0;var sorted=data.OrderBy(x=>x).ToArray();return sorted[(int)Math.Ceiling((sorted.Length-1)*p)];}
        static double Fps(Result r)=>r.frames.Count==0?0:1000*r.frames.Count/r.frames.Sum();
        static string F(double value)=>value.ToString("F4",CultureInfo.InvariantCulture);
        void Finish()
        {
            running=false;finished=true;
            foreach(var r in results)if(r.frames.Count<100||r.solver.Count<100)throw new Exception("Too few live samples: "+r.name);
            var first=results[0];foreach(var r in results)if(Math.Abs(first.fire-r.fire)>.02||Math.Abs(first.water-r.water)>.02||Math.Abs(first.evaporation-r.evaporation)>.002||first.contacts!=r.contacts)throw new Exception("Quality changes physical clash result");
            var csv=new StringBuilder("quality,frames,seconds,avgFps,p95FrameMs,p99FrameMs,solverMeanMs,solverP95Ms,unfocusedSamples,fireFingerprint,waterMass,evaporation,contacts\n");
            foreach(var r in new[]{idle}.Concat(results))
            {
                csv.AppendLine(string.Join(",",new[]{r.name,r.frames.Count.ToString(),F(r.frames.Sum()/1000),F(Fps(r)),F(Percentile(r.frames,.95)),F(Percentile(r.frames,.99)),F(r.solver.Count>0?r.solver.Average():0),F(Percentile(r.solver,.95)),r.unfocused.ToString(),F(r.fire),F(r.water),F(r.evaporation),r.contacts.ToString()}));
                Log.Message($"[QualityFPS] RESULT {r.name}: {Fps(r):F1} FPS; frame p95={Percentile(r.frames,.95):F2}ms p99={Percentile(r.frames,.99):F2}ms; solver={(r.solver.Count>0?r.solver.Average():0):F2}ms; frames={r.frames.Count}; unfocused={r.unfocused}; physicalContacts={r.contacts}.");
            }
            File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"quality-benchmark.csv"),csv.ToString(),new UTF8Encoding(false));
            Log.Message("[QualityFPS] COMPLETE frame timing measured in live 2K game; all three qualities have matching fire/water/evaporation fingerprints and contacts.");
            VfxMod.Settings.quality=original;ElementalTestFixture.FixedClash();preview=Find.TickManager.TicksGame+150;
        }
        public override void MapComponentOnGUI()
        {
            if(!Requested||!ElementalTestFixture.Available)return;var rect=new Rect(18,100,650,finished?270:194);Widgets.DrawWindowBackground(rect);var inside=rect.ContractedBy(9);
            Widgets.Label(new Rect(inside.x,inside.y,inside.width,28),"动画质量："+VisualQuality.Name(VfxMod.Settings.quality)+" · 可在同一暂停画面切换对比");
            for(int i=0;i<3;i++){var q=(VfxQuality)i;if(Widgets.ButtonText(new Rect(inside.x+i*208,inside.y+32,200,32),(VfxMod.Settings.quality==q?"✓ ":"")+VisualQuality.Name(q)))VfxMod.ApplyQuality(q);}
            string detail=VfxMod.Settings.quality==VfxQuality.Low?"简洁水面，少量飞沫，轻量蒸汽。":VfxMod.Settings.quality==VfxQuality.High?"明亮前缘浪花，密集水纹和飞沫，多层翻滚蒸汽。":"标准浪花、水纹和蒸汽，保留完整水火主体。";
            Widgets.Label(new Rect(inside.x,inside.y+72,inside.width,28),detail);
            if(Widgets.ButtonText(new Rect(inside.x,inside.y+106,200,32),"重播水火对撞"))ElementalTestFixture.Replay();
            if(Widgets.ButtonText(new Rect(inside.x+208,inside.y+106,200,32),running?"停止帧率测试":"实测三档帧率")){if(running)CancelForManual();else Start();}
            if(running)Widgets.Label(new Rect(inside.x,inside.y+144,inside.width,38),castIndex<0?"记录空场基线…":$"测量中：第 {castIndex/3+1}/6 轮。切档或重播会停止本轮统计。");
            else if(finished){var text=new StringBuilder("2K 对撞实测（平均 FPS / 95% 帧时间）\n");foreach(var r in results)text.AppendLine($"{r.name}：{Fps(r):F1} FPS / {Percentile(r.frames,.95):F1} ms");Widgets.Label(new Rect(inside.x,inside.y+148,inside.width,100),text.ToString());}
        }
    }
}
