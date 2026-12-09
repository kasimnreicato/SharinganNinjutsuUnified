using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using RimWorld.Planet;

namespace NinjutsuSystem
{
    // An opt-in visual fixture for the isolated QA world. It never runs in a player's save.
    public sealed class MapComponent_FiveElementVisualPreview : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        private bool started;
        private int stopAt;
        public MapComponent_FiveElementVisualPreview(Map map) : base(map) { }
        public override void MapComponentTick()
        {
            bool wind = NinjutsuSystem.NinjaLaunchArguments216.Passed("windpressurepreview");
            if ((!wind && !NinjutsuSystem.NinjaLaunchArguments216.Passed("fiveelementpreview")) ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            if (!started)
            {
                started = true;
                IntVec3 origin = map.Center + new IntVec3(-14, 0, 0);
                if (wind && NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest"))
                {
                    // Clear a small native-rock area in this disposable world so the wave
                    // can be reviewed without early collision or trees covering its shape.
                    origin = new IntVec3(12, 0, 20);
                    var cells = new List<IntVec3>();
                    for (int z = -6; z <= 6; z++)
                        for (int x = -2; x <= 33; x++) cells.Add(origin + new IntVec3(x, 0, z));
                    if (cells.TrueForAll(c => c.InBounds(map) && !c.GetThingList(map).Exists(t => t is Pawn || t is Corpse)))
                        foreach (IntVec3 cell in cells)
                        {
                            foreach (Thing thing in cell.GetThingList(map).ToArray())
                                if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
                            map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                        }
                }
                Pawn caster = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                    Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                    mustBeCapableOfViolence: true, forceNoIdeo: true, forceNoGear: true));
                GenSpawn.Spawn(caster, origin, map, WipeMode.Vanish);
                caster.drafter.Drafted = true;
                HediffComp_ChakraAffinity affinity = ChakraAffinityUtility.Ensure(caster);
                affinity.initialized = true; affinity.noChakra = false;
                affinity.primary = (int)ChakraNature.Water;
                affinity.innate = new List<int> { 0, 1, 2, 3, 4 };
                ChakraUtility.Ensure(caster);
                ChakraUtility.Comp(caster).chakra = 10000f;
                foreach (string id in FiveElementCatalog.Arts.Keys)
                    caster.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));
                if (wind)
                    FireWindArts.Cast(caster, "NS_WindBlades", new LocalTargetInfo(origin + new IntVec3(28, 0, 0)));
                else
                    EarthWaterArts.Cast(caster, "NS_GreatWaterfall", new LocalTargetInfo(origin + new IntVec3(28, 0, 0)));
                CameraJumper.TryJump(new GlobalTargetInfo(origin + new IntVec3(12, 0, 0), map));
                if (wind)
                {
                    Find.CameraDriver.SetRootPosAndSize((origin + new IntVec3(12, 0, 0)).ToVector3Shifted(), 16f);
                }
                stopAt = Find.TickManager.TicksGame + (wind ? 12 : 25);
                Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                Log.Message("[FiveElementPreview] Started " + (wind ? "wind pressure" : "waterfall") + " fixture in isolated QA world.");
            }
            else if (stopAt > 0 && Find.TickManager.TicksGame >= stopAt)
            {
                stopAt = 0;
                Find.TickManager.Pause();
                Log.Message("[FiveElementPreview] Paused " + (wind ? "wind pressure" : "waterfall") + " mid-flight for visual review.");
            }
        }
    }
}
