using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public sealed class Ramune194Diagnostics:MapComponent
    {
        bool done;float ready=-1;int pass,fail;
        public Ramune194Diagnostics(Map map):base(map){}
        void Check(bool ok,string s){if(ok){pass++;Log.Message("[Ramune194] PASS "+s);}else{fail++;Log.Error("[Ramune194] FAIL "+s);}}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("ramune194test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||!GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/ramune-194-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+5;return;}if(Time.realtimeSinceStartup<ready)return;done=true;Find.TickManager.Pause();
            try{
                var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoGear:true));
                GenSpawn.Spawn(p,CellFinder.RandomClosewalkCellNear(map.Center,map,5),map);ChakraAffinityUtility.Ensure(p).noChakra=false;ChakraUtility.Ensure(p);var c=ChakraUtility.Comp(p);var cooldown=DefDatabase<HediffDef>.GetNamed("NS_RamuneCooldown");
                foreach(float capacity in new[]{300f,1000f,5000f}){
                    var h=p.health.hediffSet.GetFirstHediffOfDef(cooldown);if(h!=null)p.health.RemoveHediff(h);c.DebugCapacity(capacity);c.chakra=0;
                    float expected=c.Maximum*.1f,gain=EverydayGear192.Ramune(p);Check(Math.Abs(gain-expected)<.01f&&gain>20,"ten-percent recovery above twenty with trained capacity "+capacity+"; actual="+gain);
                }
                Check(EverydayGear192.Ramune(p)==0,"six-hour interval still blocks repeat recovery");
                p.health.RemoveHediff(p.health.hediffSet.GetFirstHediffOfDef(cooldown));c.chakra=c.Maximum-2;
                Check(Math.Abs(EverydayGear192.Ramune(p)-2)<.01f&&c.chakra==c.Maximum,"recovery never exceeds own maximum pool");
                p.health.RemoveHediff(p.health.hediffSet.GetFirstHediffOfDef(cooldown));ChakraAffinityUtility.Get(p).noChakra=true;c.chakra=0;
                Check(EverydayGear192.Ramune(p)==0&&c.chakra==0,"no-chakra restriction unchanged");
                Check(!DefDatabase<ThingDef>.GetNamed("NS_Ramune").description.Contains("最多20"),"item description no longer advertises flat cap");
                Check(PatchStartup193.Failures==0,"startup compatibility fix remains healthy");
                var backstory=DefDatabase<BackstoryDef>.AllDefsListForReading.First(b=>b.workDisables!=WorkTags.None);
                p.story.Childhood=backstory;p.Notify_DisabledWorkTypesChanged();p.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
                var enabled=DefDatabase<WorkTypeDef>.AllDefsListForReading.First(w=>!p.WorkTypeIsDisabled(w));p.workSettings.SetPriority(enabled,2);
                var clone=ShadowCloneUtility.Create(p,false,false);
                Check(clone!=null&&DefDatabase<WorkTypeDef>.AllDefsListForReading.Any(w=>clone.WorkTypeIsDisabled(w)),"real shadow clone preserves disabled-work restrictions");
                Check(clone?.workSettings.GetPriority(enabled)==p.workSettings.GetPriority(enabled),"real shadow clone still inherits enabled work priority; type="+enabled.defName+" source="+p.workSettings.GetPriority(enabled)+" clone="+clone?.workSettings.GetPriority(enabled));
            }catch(Exception e){Check(false,e.ToString());}
            Log.Message($"[Ramune194] COMPLETE passed={pass} failed={fail}");
        }
    }
}
