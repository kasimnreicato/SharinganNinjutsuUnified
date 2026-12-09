using System;
using LudeonTK;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public static class ChibakuPreview
    {
        [DebugAction("Ninjutsu", "Preview Chibaku animation", actionType = DebugActionType.ToolMap, allowedGameStates = AllowedGameStates.PlayingOnMap)]
        private static void Preview()
        {
            if (!NinjutsuSystem.NinjaLaunchArguments216.Passed("chibaku-animation-test") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            Map map = Find.CurrentMap; IntVec3 target = UI.MouseCell();
            if (!target.InBounds(map) || !target.Standable(map)) return;
            IntVec3 start = CellFinder.StandableCellNear(target + new IntVec3(-12, 0, -2), map, 3f);
            Pawn caster = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoGear: true, forceNoIdeo: true));
            GenSpawn.Spawn(caster, start, map);
            Thing core = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SC_ChibakuCore"));
            GenSpawn.Spawn(core, target, map);
            core.TryGetComp<CompChibakuCore>().Launch(caster, 24f);
            Log.Message("[ChibakuPreview] caster=" + start + "; target=" + target + "; real launch/renderer; disposable map only");
        }
    }
}

