using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
    public sealed class ContractNeeds194Diagnostics:MapComponent
    {
        bool done,begun;float ready=-1;int phase,started,pass,fail;Pawn owner,animal;AnimalContract166 contract;float initial;bool observedJob;string previousJob;
        public ContractNeeds194Diagnostics(Map m):base(m){}
        int Now=>Find.TickManager.TicksGame;
        void Check(bool b,string s){if(b){pass++;Log.Message("[ContractNeeds194] PASS "+s);}else{fail++;Log.Error("[ContractNeeds194] FAIL "+s);}}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("contractneeds194test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||!GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/ramune-194-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+20;return;}if(Time.realtimeSinceStartup<ready)return;
            try{
                if(!begun){begun=true;Begin();return;}
                var job=animal.CurJob;bool timeout=Now-started>15000;
                if(phase==1&&previousJob!=job?.def.defName){previousJob=job?.def.defName;if(Now-started<1000)Log.Message("[ContractNeeds194] FOOD TRACE job="+job+" food="+animal.needs.food.CurLevelPercentage+" break="+contract.needsBreak194);}
                if(phase==1){
                    observedJob|=job?.def==JobDefOf.Ingest||job?.def.defName=="IngestLikeHumans";
                    if(animal.needs.food.CurLevelPercentage>.15f||timeout){Check(observedJob&&animal.needs.food.CurLevelPercentage>.15f,"real summoned Miko selects original ingest job and gains food despite distant owner; job="+job);AnimalContracts166.Assist(contract);Check(ReferenceEquals(animal.CurJob,job),"assistance does not replace the active native feeding job");phase=2;started=Now;animal.needs.food.CurLevelPercentage=1;animal.needs.rest.CurLevelPercentage=.01f;animal.needs.joy.CurLevelPercentage=1;initial=animal.needs.rest.CurLevelPercentage;observedJob=false;}
                }else if(phase==2){
                    observedJob|=job?.def==JobDefOf.LayDown;
                    if(animal.needs.rest.CurLevelPercentage>initial+.10f||timeout){Check(observedJob&&animal.needs.rest.CurLevelPercentage>initial+.1f,"real summoned Miko sleeps and recovers rest without follow interruption; job="+job);animal.jobs.StopAll();animal.needs.food.CurLevelPercentage=1;animal.needs.rest.CurLevelPercentage=1;animal.needs.joy.CurLevelPercentage=.01f;initial=animal.needs.joy.CurLevelPercentage;phase=3;started=Now;observedJob=false;}
                }else if(phase==3){
                    observedJob|=job!=null&&job.def!=JobDefOf.Goto&&job.def!=JobDefOf.Wait_Wander;
                    if(animal.needs.joy.CurLevelPercentage>initial+.1f||timeout){Check(observedJob&&animal.needs.joy.CurLevelPercentage>initial+.1f,"real summoned Miko uses original mod recreation and gains joy; job="+job);animal.jobs.StopAll();animal.needs.food.CurLevelPercentage=animal.needs.rest.CurLevelPercentage=animal.needs.joy.CurLevelPercentage=1;AnimalContracts166.Assist(contract);Check(!contract.needsBreak194,"needs recovery releases automatic assistance again");Finish();}
                }
            }catch(Exception e){Check(false,e.ToString());Finish();}
        }
        void Begin()
        {
            foreach(var w in Find.WindowStack.Windows.OfType<Window_NinjaUpdates194>().ToList())w.Close();Find.TickManager.Pause();
            var kind=DefDatabase<PawnKindDef>.GetNamedSilentFail("miko");Check(kind!=null&&LoadedModManager.RunningModsListForReading.Any(m=>m.PackageIdPlayerFacing.Equals("Moo.Hardworking.Kz",StringComparison.OrdinalIgnoreCase)),"actual Kemomimihouse and Hardworking extension are loaded");if(kind==null){Finish();return;}
            var center=map.Center;foreach(var c in CellRect.CenteredOn(center,22).ClipInsideMap(map)){foreach(var t in c.GetThingList(map).ToList())if(!(t is Pawn)&&t.def.destroyable)t.Destroy();map.terrainGrid.SetTerrain(c,TerrainDefOf.Concrete);map.roofGrid.SetRoof(c,null);map.fogGrid.Unfog(c);}
            owner=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);GenSpawn.Spawn(owner,center,map);ChakraAffinityUtility.Ensure(owner).noChakra=false;ChakraUtility.Ensure(owner);NinjaDebugCommands.RestoreAll(owner);owner.drafter.Drafted=true;
            animal=PawnGenerator.GeneratePawn(kind,Faction.OfPlayer);GenSpawn.Spawn(animal,center+new IntVec3(1,0,0),map);Check(AnimalContracts166.Sign(owner,animal),"actual Miko signs contract");contract=GameComponent_AnimalContracts166.Current.Find(animal);NinjaDebugCommands.RestoreAll(owner);Check(AnimalContracts166.Summon(contract),"actual Miko summons with original identity");
            Check(animal.needs.food!=null&&animal.needs.rest!=null&&animal.needs.joy!=null,"modded animal retains food, rest and joy needs");if(animal.needs.joy==null){Finish();return;}
            owner.Position=center+new IntVec3(19,0,0);owner.Notify_Teleported(false,false);
            int i=0;foreach(var def in new[]{ThingDefOf.MealSurvivalPack,ThingDefOf.MealSimple,DefDatabase<ThingDef>.GetNamed("RawRice")}){var food=ThingMaker.MakeThing(def);food.stackCount=20;GenSpawn.Spawn(food,animal.Position+new IntVec3(-2,0,i++),map);food.SetForbidden(false);Log.Message("[ContractNeeds194] FOOD SOURCE "+def.defName+" willEat="+FoodUtility.WillEat(animal,food,animal));}
            animal.needs.food.CurLevelPercentage=animal.needs.rest.CurLevelPercentage=animal.needs.joy.CurLevelPercentage=1;
            var follow=JobMaker.MakeJob(JobDefOf.Goto,owner.Position);follow.expiryInterval=250;contract.assistJob194=follow;contract.assistJobId194=follow.loadID;animal.jobs.StartJob(follow,JobCondition.InterruptForced);animal.needs.food.CurLevelPercentage=.05f;AnimalContracts166.Assist(contract);
            Check(contract.needsBreak194&&contract.assistJob194==null,"low food cancels only our follow job and yields to original think tree; job="+animal.CurJob+" forced="+animal.CurJob?.playerForced+" stunned="+animal.stances.stunner.Stunned);
            phase=1;started=Now;Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
        }
        void Finish(){done=true;Find.TickManager.Pause();Log.Message($"[ContractNeeds194] COMPLETE passed={pass} failed={fail}");}
    }
}
