using System;
using System.Linq;
using RimWorld;
using Verse;
namespace NinjutsuSystem
{
    // Opt-in disposable manual-testing profile only. Never runs in normal colonies.
    public sealed class MapComponent_ManualNinjutsuFixture : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        private bool prepared;
        public MapComponent_ManualNinjutsuFixture(Map map):base(map){}
        public override void MapComponentTick()
        {
            if(prepared || !NinjutsuSystem.NinjaLaunchArguments216.Passed("manualninjutsufixture") || !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/manual-ninjutsu-test",StringComparison.OrdinalIgnoreCase))return;
            prepared=true;
            Pawn pawn=null;
            for(int i=0;i<30;i++){
                Pawn candidate=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoIdeo:true,forceNoGear:true));
                if(!candidate.WorkTagIsDisabled(WorkTags.Violent)){pawn=candidate;break;}candidate.Destroy();
            }
            if(pawn==null){Log.Error("[ManualNinjutsuFixture] Failed to generate a combat-capable caster.");return;}
            pawn.Name=new NameSingle("Ninjutsu Audio Tester");
            IntVec3 cell=CellFinder.RandomClosewalkCellNear(map.Center,map,10);GenSpawn.Spawn(pawn,cell,map);
            NinjaDebugCommands.UnlockNatures(pawn);NinjaDebugCommands.AddChakra(pawn,10000);NinjaDebugCommands.LearnAll(pawn);NinjaDebugCommands.RestoreAll(pawn);
            // Keep ordinary mastery, preserving hand seals and warmup for listening tests.
            pawn.drafter.Drafted=true;Find.Selector.ClearSelection();Find.Selector.Select(pawn,false,false);Find.CameraDriver.JumpToCurrentMapLoc(cell);Find.TickManager.Pause();
            Log.Message("[ManualNinjutsuFixture] READY pawn="+pawn.LabelShort+" violentDisabled="+pawn.WorkTagIsDisabled(WorkTags.Violent)+" skills="+pawn.abilities.AllAbilitiesForReading.Count+" chakra="+ChakraUtility.Comp(pawn).chakra+"; normal charge times retained; no save written.");
        }
    }
}
