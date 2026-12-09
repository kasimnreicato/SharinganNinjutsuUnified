using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public sealed class MapComponent_ContractChannel191Diagnostics:MapComponent
    {
        private bool begun,done,oldOverdraw;
        private float ready=-1;
        private int phase,started,passed,failed;
        private Pawn owner,animal;
        private AnimalContract166 contract;
        private readonly List<string> audio=new List<string>();
        private Action<string> oldTrace;
        public MapComponent_ContractChannel191Diagnostics(Map map):base(map) { }
        private int Now=>Find.TickManager.TicksGame;
        private GameComponent_AnimalContracts166 State=>GameComponent_AnimalContracts166.Current;
        private void Check(bool ok,string name){if(ok){passed++;Log.Message("[Contract191] PASS "+name);}else{failed++;Log.Error("[Contract191] FAIL "+name);}}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("contract191test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/contract-191-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+5;return;}if(Time.realtimeSinceStartup<ready)return;
            try
            {
                if(!begun){Begin();return;}
                if(Now-started>4000){Check(false,"native job timeout phase "+phase+" job="+owner.CurJob+" owner="+owner.Position+" animal="+animal.Position+" allowed="+AnimalContracts166.CanSign(owner,animal,out string why)+" reason="+why);Finish();return;}
                string casting=NinjutsuCastFeedback.CurrentAbility(owner);
                if(phase==1&&casting=="Contract_Sign191")
                {
                    Check(animal.Spawned&&State.Find(animal)==null,"signing begins channel instead of instant contract");
                    Check(audio.Contains("Contract_Sign191/seal"),"signing plays shared hand-seal audio");
                    float chakra=ChakraUtility.Comp(owner).chakra;owner.jobs.EndCurrentJob(JobCondition.InterruptForced);
                    Check(State.Find(animal)==null&&animal.Spawned&&ChakraUtility.Comp(owner).chakra==chakra,"interrupted signing does not consume animal or chakra");
                    Check(NinjutsuCastFeedback.CurrentAbility(owner)==null&&map.GetComponent<MapComponent_NinjutsuStageAudio>().DebugLoopCount==0,"interrupted signing clears bar and sound");
                    AnimalContracts166.OrderSign(owner,animal);phase=2;started=Now;
                }
                else if(phase==2&&State.Find(animal)!=null)
                {
                    contract=State.Find(animal);Check(Now-started>=180&&!animal.Spawned&&State.Holds(animal),"completed signing waits full channel then stores original animal");
                    NinjaDebugCommands.RestoreAll(owner);audio.Clear();
                    var entry=NinjaCommandDeck163.Summons(owner).First(e=>e.animal==animal);entry.summon();phase=3;started=Now;
                }
                else if(phase==3&&casting=="Contract_Summon191")
                {
                    Check(State.Holds(animal)&&!animal.Spawned,"command deck summon channels before deployment");
                    Check(audio.Contains("Contract_Summon191/seal"),"summon plays shared hand-seal audio");
                    var job=owner.CurJob;ContractChannel191.OrderSummon(contract);Check(ReferenceEquals(job,owner.CurJob),"repeated summon click does not restart channel");
                    float chakra=ChakraUtility.Comp(owner).chakra;owner.jobs.EndCurrentJob(JobCondition.InterruptForced);
                    Check(State.Holds(animal)&&!animal.Spawned&&ChakraUtility.Comp(owner).chakra==chakra,"interrupted summon keeps animal and chakra");
                    Check(NinjutsuCastFeedback.CurrentAbility(owner)==null&&map.GetComponent<MapComponent_NinjutsuStageAudio>().DebugLoopCount==0,"interrupted summon stops bar and loop");
                    ContractChannel191.OrderSummon(contract);phase=4;started=Now;
                }
                else if(phase==4&&animal.Spawned)
                {
                    Check(Now-started>=180&&!State.Holds(animal)&&AnimalContracts166.Marked(animal),"successful summon deploys same animal only after three seconds");
                    Check(NinjutsuCastFeedback.CurrentAbility(owner)==null&&map.GetComponent<MapComponent_NinjutsuStageAudio>().DebugLoopCount==0,"successful summon ends channel loop");
                    Check(audio.Count(s=>s=="Contract_Summon/release")==1,"summon keeps one existing appearance sound");
                    Check(!audio.Contains("Contract_Summon/seal"),"completed summon does not repeat hand-seal audio");
                    AnimalContracts166.Recall(contract);NinjaDebugCommands.RestoreAll(owner);ContractChannel191.OrderSummon(contract);phase=5;started=Now;
                }
                else if(phase==5&&casting=="Contract_Summon191")
                {NinjutsuBalance.S.allowOverdraw=false;ChakraUtility.Comp(owner).chakra=0;phase=6;}
                else if(phase==6&&casting==null)
                {
                    Check(State.Holds(animal)&&!animal.Spawned,"losing required chakra during channel cancels safely");
                    Check(map.GetComponent<MapComponent_NinjutsuStageAudio>().DebugLoopCount==0,"failed validation stops sustained sound");Finish();
                }
            }
            catch(Exception e){Check(false,e.ToString());Finish();}
        }
        private void Begin()
        {
            begun=true;Find.TickManager.Pause();oldOverdraw=NinjutsuBalance.S.allowOverdraw;oldTrace=NinjutsuStageAudio.Trace;
            NinjutsuStageAudio.Trace=s=>{audio.Add(s);oldTrace?.Invoke(s);};
            owner=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoGear:true));
            GenSpawn.Spawn(owner,CellFinder.RandomClosewalkCellNear(map.Center,map,8),map);
            ChakraAffinityUtility.Ensure(owner).noChakra=false;ChakraUtility.Ensure(owner);NinjaDebugCommands.RestoreAll(owner);
            owner.drafter.Drafted=true;
            animal=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Husky"),Faction.OfPlayer);
            GenSpawn.Spawn(animal,CellFinder.RandomClosewalkCellNear(owner.Position,map,1),map);animal.jobs.StopAll();
            AnimalContracts166.OrderSign(owner,animal);phase=1;started=Now;Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
        }
        private void Finish()
        {
            done=true;NinjutsuStageAudio.Trace=oldTrace;NinjutsuBalance.S.allowOverdraw=oldOverdraw;Find.TickManager.Pause();
            Log.Message($"[Contract191] COMPLETE passed={passed} failed={failed}; isolated job and audio trace check.");
        }
    }
}
