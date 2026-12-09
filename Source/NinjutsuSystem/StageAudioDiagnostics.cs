using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using RimWorld;
using Verse;
namespace NinjutsuSystem
{
    // Explicit opt-in only; uses a disposable profile and never writes a colony save.
    public sealed class MapComponent_StageAudioDiagnostics : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        private bool ran;private int passed,failed;private readonly List<string> events=new List<string>();
        public MapComponent_StageAudioDiagnostics(Map map):base(map){}
        private void Check(bool ok,string name){if(ok)passed++;else failed++;Log.Message("[StageAudioTest] "+(ok?"PASS ":"FAIL ")+name);}
        public override void MapComponentTick()
        {
            if(ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("stageaudiotest") || !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/stage-audio-qa",StringComparison.OrdinalIgnoreCase))return;
            ran=true;Pawn pawn=null;int oldTick=Find.TickManager.TicksGame;var manager=map.GetComponent<MapComponent_NinjutsuStageAudio>();
            var profile=NinjutsuStageAudio.Profile("NS_GreatFireball");SoundDef oldCharge=profile?.charge,oldSustain=profile?.sustain,oldImpact=profile?.impact,oldFlight=profile?.flight;int oldDuration=profile?.sustainTicks??180;
            try{
                Check(DefDatabase<NinjutsuAudioDef>.AllDefsListForReading.Count==101,"101 skill profiles loaded");
                Check(DefDatabase<NinjutsuAudioDef>.AllDefsListForReading.All(d=>!d.ConfigErrors().Any()),"phase sound types and duration configuration");
                Check(DefDatabase<NinjutsuAudioDef>.AllDefsListForReading.All(d=>DefDatabase<AbilityDef>.GetNamedSilentFail(d.ability)!=null),"all profile abilities resolve");
                Check(DefDatabase<NinjutsuAudioDef>.AllDefsListForReading.Where(d=>d.ability.StartsWith("SC_")).All(d=>d.seal==null),"ocular abilities have no hand-seal sound");
                Check(NinjutsuStageAudio.Profile("NS_EightGates").seal==null && NinjutsuStageAudio.Profile("NS_Rasengan").seal==null && NinjutsuStageAudio.Profile("NS_SageMode").seal==null,"taijutsu and non-hand-seal techniques excluded");
                Check(profile.seal?.defName=="NS_HandSealStorm4","hand-seal clip configured for ordinary ninjutsu");
                Check(profile?.enabled==true && profile.release!=null,"selected clip migrated to release phase");
                var ability=DefDatabase<AbilityDef>.GetNamedSilentFail("NS_GreatFireball");
                Check(ability.verbProperties.soundCast==null,"old verb sound removed");
                pawn=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoIdeo:true,forceNoGear:true));
                IntVec3 cell=CellFinder.RandomClosewalkCellNear(map.Center,map,12);GenSpawn.Spawn(pawn,cell,map);pawn.pather.StopDead();
                profile.charge=DefDatabase<SoundDef>.GetNamed("StageLoop_NS_RasenganSound");profile.sustain=profile.charge;profile.flight=profile.charge;profile.impact=profile.release;profile.sustainTicks=3;
                NinjutsuStageAudio.Trace=e=>events.Add(e);
                NinjutsuCastFeedback.BeginCustom(pawn,"NS_GreatFireball");NinjutsuCastFeedback.BeginCustom(pawn,"NS_GreatFireball");
                Check(events.Count(e=>e.EndsWith("/seal"))==1,"hand-seal sound plays once per charge");
                Check(events.Count(e=>e.EndsWith("/charge-begin"))==1,"duplicate charge observer does not restart audio");
                Check(manager.DebugLoopCount==1,"charge sustainer created");
                NinjutsuStageAudio.RequestRelease(pawn,"NS_GreatFireball");
                Check(manager.DebugPendingCount==0,"custom charging blocks early release");
                NinjutsuCastFeedback.EndCustom(pawn,true);manager.MapComponentTick();
                Check(manager.DebugLoopCount==0 && !events.Any(e=>e.EndsWith("/release")),"interruption stops charge and prevents release");
                NinjutsuCastFeedback.BeginCustom(pawn,"NS_GreatFireball");NinjutsuCastFeedback.EndCustom(pawn,false);
                NinjutsuStageAudio.Release(pawn,"NS_GreatFireball");NinjutsuStageAudio.Release(pawn,"NS_GreatFireball");
                Check(events.Count(e=>e.EndsWith("/release"))==1,"release deduplicated in the same tick");
                Check(manager.DebugLoopCount==1,"release transitions to sustained effect");
                NinjutsuStageAudio.Impact(pawn,"NS_GreatFireball",cell,map);NinjutsuStageAudio.Impact(pawn,"NS_GreatFireball",cell,map);
                Check(events.Count(e=>e.EndsWith("/impact"))==1,"multi-hit impact rate limiter");
                Find.TickManager.DebugSetTicksGame(oldTick+4);manager.MapComponentTick();
                Check(manager.DebugLoopCount==0,"sustained effect expires and stops");
                NinjutsuStageAudio.RequestRelease(pawn,"NS_GreatFireball");NinjutsuStageAudio.RequestRelease(pawn,"NS_GreatFireball");
                Find.TickManager.DebugSetTicksGame(oldTick+5);manager.MapComponentTick();
                Check(events.Count(e=>e.EndsWith("/release"))==2,"successful immediate cast dispatches once on next tick");
                NinjutsuStageAudio.Finish(pawn,"NS_GreatFireball");Check(manager.DebugLoopCount==0,"explicit effect completion stops loop");
                object token=new object();manager.EffectFlight(token,pawn,"NS_GreatFireball",cell);manager.EffectFlight(token,pawn,"NS_GreatFireball",cell+IntVec3.East);
                Check(manager.DebugLoopCount==1,"custom projectile follows position without restarting sound");manager.EndEffect(token,pawn,"NS_GreatFireball",cell);
                Check(manager.DebugLoopCount==0,"custom projectile completion stops flight loop");
                NinjutsuStageAudio.BeginCharge(pawn,"NS_GreatFireball");pawn.DeSpawn();manager.MapComponentTick();
                Check(manager.DebugLoopCount==0,"despawn clears audio loops");
            }catch(Exception e){failed++;Log.Error("[StageAudioTest] EXCEPTION "+e);}
            finally{
                NinjutsuStageAudio.Trace=null;if(pawn!=null){manager.StopOwner(pawn);if(!pawn.Destroyed)pawn.Destroy();}
                if(profile!=null){profile.charge=oldCharge;profile.sustain=oldSustain;profile.impact=oldImpact;profile.flight=oldFlight;profile.sustainTicks=oldDuration;}
                Find.TickManager.DebugSetTicksGame(oldTick);
                string result="COMPLETE passed="+passed+" failed="+failed;Log.Message("[StageAudioTest] "+result);File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"StageAudio-results.txt"),result+"\n"+string.Join("\n",events));
                UnityEngine.Application.Quit();
            }
        }
    }
}
