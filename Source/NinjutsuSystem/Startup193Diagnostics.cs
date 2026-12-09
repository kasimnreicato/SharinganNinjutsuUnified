using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class Startup193Diagnostics:MapComponent
    {
        bool done;float ready=-1;int pass,fail;
        public Startup193Diagnostics(Map map):base(map){}
        void Check(bool ok,string text){if(ok){pass++;Log.Message("[Startup193] PASS "+text);}else{fail++;Log.Error("[Startup193] FAIL "+text);}}
        static void Set(ScenPart_NinjaOrigin s,string field,object value)=>AccessTools.Field(typeof(ScenPart_NinjaOrigin),field).SetValue(s,value);
        Pawn Colonist(){var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoGear:true));GenSpawn.Spawn(p,CellFinder.RandomClosewalkCellNear(map.Center,map,8),map);return p;}
        ScenPart_NinjaOrigin Legacy(Pawn host,int tails){var s=new ScenPart_NinjaOrigin{origin=NinjaOrigin.Jinchuriki};Set(s,"prepared",true);Set(s,"completed",true);Set(s,"tails",tails);Set(s,"starters",new List<Pawn>{host});return s;}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("startup193test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||!GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/startup-193-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+5;return;}if(Time.realtimeSinceStartup<ready)return;done=true;Find.TickManager.Pause();
            try{
                Check(PatchStartup193.Failures==0,"both assemblies finish startup without failed patch classes");
                Check(PatchStartup193.AppliedClasses>300,"all annotated patch classes processed");
                var capture=AccessTools.Method(typeof(FloatMenuOptionProvider_CapturePawn),"GetSingleOptionFor",new[]{typeof(Pawn),typeof(FloatMenuContext)});
                Check(Harmony.GetPatchInfo(capture)?.Postfixes.Any(p=>p.PatchMethod.DeclaringType==typeof(CaptureToBedLabel182))==true,"capture label attached to native provider");
                Check(Harmony.GetPatchInfo(AccessTools.Method(typeof(Pawn),nameof(Pawn.GetGizmos)))?.Postfixes.Any(p=>p.PatchMethod.DeclaringType==typeof(CommandDeckPatch163))==true,"command deck gizmo postfix installed");
                var generate=AccessTools.Method(typeof(PawnGenerator),nameof(PawnGenerator.GeneratePawn),new[]{typeof(PawnGenerationRequest)});
                Check(Harmony.GetPatchInfo(generate)?.Postfixes.Any(p=>p.PatchMethod.DeclaringType==typeof(UniqueTailedBeastGenerationPatch))==true,"unique beast registration postfix installed");
                Check(TailedBeastSealBridge.Available,"beast seal provider registered after patch installation");
                var host=Colonist();Check(host.GetGizmos().OfType<DeckLauncher163>().Count()==1,"selected eligible colonist has exactly one command deck entry");
                Find.Selector.ClearSelection();Find.Selector.Select(host);NinjaCommandDeck163.Open(host);
                var panel=Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().FirstOrDefault();Check(panel?.Pawn==host,"command deck opens for the selected colonist");panel?.Close(false);
                var origin=new ScenPart_NinjaOrigin{origin=NinjaOrigin.Jinchuriki};var oldInit=Current.Game.InitData;
                try{Current.Game.InitData=new GameInitData{startingPawnCount=1,startingAndOptionalPawns=new List<Pawn>{host}};origin.PostGameStart();}
                finally{Current.Game.InitData=oldInit;}
                var record=TailedBeasts.Registry.ForHost(host);
                Check(record?.beast!=null,"real Jinchuriki scenario PostGameStart assigns a beast");
                Check(record!=null&&TailedBeasts.Registry.IsRegistered(record.beast),"starting beast is registered in the unique ledger");
                Check(record?.beast?.Spawned==false&&Find.WorldPawns.Contains(record.beast),"sealed starting beast retained as original world pawn");
                Check(TailedBeastSealBridge.CanExtract(host,out _),"host is visible to the actual beast seal provider");
                var beast=record.beast;origin.Tick();origin.PostGameStart();Check(ReferenceEquals(TailedBeasts.Registry.ForHost(host)?.beast,beast),"repeated start and tick do not duplicate the beast");
                var failedHost=Colonist();int free=TailedBeasts.Number(TailedBeastMissions.Available().First().race);var failed=Legacy(failedHost,free);failed.Tick();
                var repaired=TailedBeasts.Registry.ForHost(failedHost);Check(repaired?.tails==free&&TailedBeasts.Registry.IsRegistered(repaired.beast),"legacy failed start with no beast identity recovers its original tail number");
                failed.Tick();Check(ReferenceEquals(repaired,TailedBeasts.Registry.ForHost(failedHost)),"legacy recovery remains one-time");
                var third=Colonist();var occupied=Legacy(third,free);occupied.Tick();Check(TailedBeasts.Registry.ForHost(third)==null&&ReferenceEquals(repaired.host,failedHost),"occupied beast is never stolen or duplicated by recovery");
                record.host=null;TailedBeastGameplay.RemoveHostStatus(host);var extracted=Legacy(host,record.tails);extracted.Tick();
                Check(TailedBeasts.Registry.ForHost(host)==null&&ReferenceEquals(TailedBeasts.Registry.Existing(record.tails),beast),"legacy host that genuinely lost its beast receives no replacement");
                Check(TailedBeasts.CreateStartingBeast(free,third)==null,"unique generation rejects a second copy of an occupied tail");
            }catch(Exception e){Check(false,e.ToString());}
            Log.Message($"[Startup193] COMPLETE passed={pass} failed={fail}");
        }
    }
}
