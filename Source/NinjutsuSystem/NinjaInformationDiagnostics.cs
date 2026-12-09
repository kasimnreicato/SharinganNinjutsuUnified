using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Only explicit quicktests in the disposable QA profile may create fixtures.
    // Tests use real gizmo actions, building float-menu options and ordered jobs.
    public sealed class MapComponent_NinjaInformationDiagnostics : MapComponent
    {
        private static readonly BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed, tick;
        private IntVec3 origin;
        private Building spot;
        private readonly List<Thing> fixtures = new List<Thing>();
        private readonly List<object> selection = new List<object>();
        private readonly List<Tuple<Thing, IntVec3, Rot4>> displaced = new List<Tuple<Thing, IntVec3, Rot4>>();
        private readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();

        public MapComponent_NinjaInformationDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            (NinjutsuSystem.NinjaLaunchArguments216.Passed("ninja-information-test") || NinjutsuSystem.NinjaLaunchArguments216.Passed("ninja-information-visual-test")) &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase);

        public override void MapComponentUpdate()
        {
            if (ran || !Permitted || Find.CurrentMap != map || Find.TickManager == null) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 10f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true; Run();
        }

        private void Run()
        {
            int oldTick = Find.TickManager.TicksGame;
            bool oldDev = Prefs.DevMode, retain = false;
            selection.AddRange(Find.Selector.SelectedObjects);
            tick = oldTick; Find.TickManager.Pause();
            Log.Message("[NinjaInformationTest] BEGIN actual merged commands, no-chakra access, right-click options and training jobs; isolated QA profile only.");
            Rand.PushState(26100113);
            try
            {
                if (!PrepareArena()) { Check(false, "disposable arena", "no clear 12-cell square found"); return; }
                spot = (Building)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_ChakraTrainingSpot"));
                GenSpawn.Spawn(spot, origin, map, WipeMode.Vanish); fixtures.Add(spot);
                Check(spot.GetType().Name == "Building_ChakraTrainingSpot", "building definition uses training menu class", spot.GetType().FullName);
                Pawn regular = Fixture(false, origin);
                Prefs.DevMode = false; TestInformation(regular, "regular");
                Prefs.DevMode = true; TestInformation(regular, "developer mode");
                Pawn noChakra = Fixture(true, origin + new IntVec3(3, 0, 0));
                TestInformation(noChakra, "no chakra");
                Check(ChakraUtility.Comp(noChakra) == null, "no-chakra pawn remains without energy reservoir", "opening info does not grant chakra");
                Check(TrainingOptions(noChakra).All(o => o.Disabled), "no-chakra training disabled", Labels(noChakra));
                TestLegacySpot(regular);
                TestTraining(regular);
                if (failed == 0 && NinjutsuSystem.NinjaLaunchArguments216.Passed("ninja-information-visual-test"))
                {
                    regular.jobs.StopAll();
                    Set(ChakraUtility.Comp(regular), "trainingTicksToday", 0);
                    Set(ChakraUtility.Comp(regular), "lastTrainingDay", oldTick / 60000);
                    regular.Position = origin + new IntVec3(-2, 0, 0);
                    regular.Notify_Teleported();
                    regular.Name = new NameSingle("忍者信息测试");
                    noChakra.Name = new NameSingle("无查克拉测试");
                    ChakraUtility.Comp(regular).EnsureNinjutsuLevel(18);
                    ChakraUtility.Comp(regular).SetKnowledgeLevel(8);
                    foreach (string id in new[] { "NS_ShadowClone", "NS_Rasengan", "NS_PhoenixFire", "NS_GreatFireAnnihilation", "NS_WaterBullet", "NS_SageMode", "NS_EightGates", "SC_HypnosisEye" })
                    {
                        AbilityDef ability = DefDatabase<AbilityDef>.GetNamedSilentFail(id);
                        if (ability != null) regular.abilities.GainAbility(ability);
                    }
                    ChakraUtility.Comp(regular).RecordUse("NS_PhoenixFire");
                    Find.Selector.ClearSelection(); Find.Selector.Select(regular);
                    Find.CameraDriver.JumpToCurrentMapLoc(origin);
                    retain = true;
                    Log.Message($"[NinjaInformationTest] VISUAL READY pawn={regular.ThingID} position={regular.Position}; spot={origin}; select 忍者信息 or right-click the blue training spot; second pawn has no chakra. Fixtures remain only in unsaved QA session.");
                }
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                Prefs.DevMode = oldDev;
                if (Scribe.mode == LoadSaveMode.Saving) Scribe.saver.ForceStop();
                else if (Scribe.mode != LoadSaveMode.Inactive) Scribe.loader.ForceStop();
                foreach (Window window in Find.WindowStack.Windows.OfType<Dialog_NinjaInformation>().ToList()) window.Close(false);
                if (!retain) Restore();
                Find.TickManager.DebugSetTicksGame(oldTick); Find.TickManager.Pause();
                Find.ColonistBar?.MarkColonistsDirty(); Rand.PopState();
                Log.Message($"[NinjaInformationTest] SUMMARY pass={passed} fail={failed}; {(retain ? "paused visual fixtures retained" : "fixtures and originals restored")}; no player save written.");
            }
        }

        private bool PrepareArena()
        {
            List<CellRect> protectedAreas = map.listerThings.AllThings.Where(t => t.Spawned &&
                (t is Pawn || t is Corpse || t is Building && !(t is Mineable) || t is Fire))
                .Select(t => t.OccupiedRect()).ToList();
            for (int z = 12; z < map.Size.z - 24; z += 6)
            for (int x = 12; x < map.Size.x - 24; x += 6)
            {
                CellRect area = new CellRect(x, z, 12, 12);
                if (protectedAreas.Any(p => p.minX <= area.maxX && p.maxX >= area.minX && p.minZ <= area.maxZ && p.maxZ >= area.minZ)) continue;
                HashSet<Thing> seen = new HashSet<Thing>();
                foreach (IntVec3 cell in area)
                {
                    terrain[cell] = cell.GetTerrain(map);
                    foreach (Thing thing in cell.GetThingList(map).ToList())
                        if (thing.Spawned && seen.Add(thing))
                        { displaced.Add(Tuple.Create(thing, thing.Position, thing.Rotation)); thing.DeSpawn(DestroyMode.Vanish); }
                    map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                }
                origin = new IntVec3(x + 5, 0, z + 5); return true;
            }
            return false;
        }

        private Pawn Fixture(bool noChakra, IntVec3 cell)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true,
                fixedBiologicalAge: 25f, mustBeCapableOfViolence: true));
            HediffComp_ChakraAffinity affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = noChakra; affinity.primary = noChakra ? -1 : (int)ChakraNature.Fire;
            affinity.innate = noChakra ? new List<int>() : new List<int> { (int)ChakraNature.Fire };
            affinity.acquired.Clear(); affinity.studies.Clear(); affinity.trainingNature = -1;
            ChakraUtility.Ensure(pawn);
            ChakraUtility.Comp(pawn)?.EnsureNinjutsuLevel(8);
            if (pawn.needs?.food != null) pawn.needs.food.CurLevelPercentage = 1f;
            if (pawn.needs?.rest != null) pawn.needs.rest.CurLevelPercentage = 1f;
            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish); fixtures.Add(pawn);
            pawn.drafter.Drafted = false;
            return pawn;
        }

        private void TestInformation(Pawn pawn, string tag)
        {
            Find.Selector.ClearSelection(); Find.Selector.Select(pawn);
            List<Command_Action> commands = pawn.GetGizmos().OfType<Command_Action>().ToList();
            var merged = commands.Where(c => c.defaultLabel == "忍者信息").ToList();
            Check(merged.Count == 1, tag + " one merged information command", "count=" + merged.Count);
            Check(!commands.Any(c => new[] { "查克拉属性", "无查克拉·体术", "性质修炼", "DEV：先天属性", "忍术信息" }.Contains(c.defaultLabel)),
                tag + " old information commands removed", string.Join(" | ", commands.Select(c => c.defaultLabel)));
            if (merged.Count != 1) return;
            merged[0].action();
            Dialog_NinjaInformation dialog = Find.WindowStack.Windows.OfType<Dialog_NinjaInformation>().LastOrDefault();
            Check(dialog != null, tag + " real action opens merged information window", dialog?.GetType().FullName ?? "no window");
            dialog?.Close(false);
        }

        private List<FloatMenuOption> TrainingOptions(Pawn pawn) => spot.GetFloatMenuOptions(pawn)
            .Where(o => !o.Label.StartsWith(NinjaLocalization.T("NTR_Title"),StringComparison.Ordinal) && (o.Label.Contains("修炼") || new[]{0,4,5}.Any(i=>o.Label.StartsWith(DailyTraining.Label(i),StringComparison.Ordinal)))).ToList();
        private string Labels(Pawn pawn) => string.Join(" | ", TrainingOptions(pawn).Select(o => o.Label + (o.Disabled ? " [disabled]" : " [enabled]")));
        private FloatMenuOption NatureOption(Pawn pawn, ChakraNature nature) => TrainingOptions(pawn)
            .FirstOrDefault(o => o.Label.StartsWith("修炼" + NatureUtility.Label(nature), StringComparison.Ordinal));

        private void TestLegacySpot(Pawn pawn)
        {
            string file = Path.Combine(GenFilePaths.SaveDataFolderPath, "ninja-information-legacy-training-spot.xml");
            Building legacy = new Building { def = spot.def, thingIDNumber = Find.UniqueIDsManager.GetNextThingID() };
            legacy.PostMake();
            Scribe.saver.InitSaving(file, "legacyTrainingFixture");
            Scribe_Deep.Look(ref legacy, "trainingSpot");
            Scribe.saver.FinalizeSaving();
            Building loaded = null;
            Scribe.loader.InitLoading(file);
            Scribe_Deep.Look(ref loaded, "trainingSpot");
            Scribe.loader.FinalizeLoading();
            Check(loaded?.GetType() == typeof(Building) && loaded.def == spot.def,
                "legacy Class=Building deep save retains base runtime class", loaded?.GetType().FullName ?? "null");
            if (loaded == null) return;
            GenSpawn.Spawn(loaded, origin + new IntVec3(2, 0, 0), map, WipeMode.Vanish);
            fixtures.Add(loaded);
            List<FloatMenuOption> options = loaded.GetFloatMenuOptions(pawn).Where(o => o.Label.Contains("修炼")).ToList();
            Check(options.Count == 5 && options.All(o => !o.Disabled),
                "loaded legacy spot exposes real training menu without replacing building", string.Join(" | ", options.Select(o => o.Label)));
            FloatMenuOption water = options.FirstOrDefault(o => o.Label.StartsWith("修炼" + NatureUtility.Label(ChakraNature.Water), StringComparison.Ordinal));
            water?.action?.Invoke();
            Check(water != null && pawn.CurJob?.def.defName == "NS_ChakraTraining" && pawn.CurJob.targetA.Thing == loaded &&
                ChakraAffinityUtility.Get(pawn).trainingNature == (int)ChakraNature.Water,
                "loaded legacy spot menu orders actual nature training", $"job={pawn.CurJob?.def.defName}; target={pawn.CurJob?.targetA}");
            pawn.jobs.StopAll(); ChakraAffinityUtility.Get(pawn).trainingNature = -1;
            loaded.Destroy(DestroyMode.Vanish); fixtures.Remove(loaded);
            File.Delete(file);
        }

        private void TestTraining(Pawn pawn)
        {
            var affinity = ChakraAffinityUtility.Get(pawn);
            var chakra = ChakraUtility.Comp(pawn);
            Check(TrainingOptions(pawn).Count == 7 && TrainingOptions(pawn).All(o => !o.Disabled),
                "three chakra branches plus four unlearned natures available", Labels(pawn));
            Check(NatureOption(pawn, ChakraNature.Fire) == null, "known innate nature excluded from unlock choices", Labels(pawn));
            chakra.natureMastery = 0;
            Check(TrainingOptions(pawn).Count(o => !o.Disabled) == 3 && NatureOption(pawn, ChakraNature.Water)?.Disabled == true,
                "insufficient control disables new-nature choices but keeps the three training branches", Labels(pawn));
            chakra.EnsureNinjutsuLevel(8);
            pawn.drafter.Drafted = true;
            Check(TrainingOptions(pawn).All(o => o.Disabled), "drafted pawn cannot start work training", Labels(pawn));
            pawn.drafter.Drafted = false;
            FloatMenuOption water = NatureOption(pawn, ChakraNature.Water);
            if (water == null || water.Disabled) { Check(false, "water study action available", Labels(pawn)); return; }
            water.action();
            Check(pawn.CurJob?.def.defName == "NS_ChakraTraining" && pawn.CurJob.targetA.Thing == spot && affinity.trainingNature == (int)ChakraNature.Water,
                "right-click nature action orders real spot job and stores selected direction", $"job={pawn.CurJob?.def.defName}; target={pawn.CurJob?.targetA}; nature={affinity.trainingNature}");
            float capacity = chakra.TrainedCapacity, energy = chakra.chakra, mastery = chakra.natureMastery;
            for (int i = 0; i < 240; i++) Step(pawn);
            affinity.studies.TryGetValue((int)ChakraNature.Water, out float study);
            Check(chakra.TrainingTicksToday > 0 && chakra.TrainedCapacity == capacity && study > 0f && chakra.natureMastery > 0f,
                "ordered nature training increases nature mastery and study without increasing capacity", $"ticks={chakra.TrainingTicksToday}; capacity={capacity}->{chakra.TrainedCapacity}; ninjutsuPoints={mastery}->{chakra.natureMastery}; waterStudy={study}");
            Check(Math.Abs(chakra.chakra - energy) < .001f, "training does not restore chakra", $"energy={energy}->{chakra.chakra}");
            pawn.jobs.StopAll();
            FloatMenuOption capacityOnly = TrainingOptions(pawn).FirstOrDefault(o => o.Label.StartsWith(DailyTraining.Label(0), StringComparison.Ordinal));
            capacityOnly?.action();
            Check(capacityOnly != null && affinity.trainingNature == -1 && pawn.CurJob?.def.defName == "NS_ChakraTraining",
                "capacity-only action changes direction and orders training", $"nature={affinity.trainingNature}; job={pawn.CurJob?.def.defName}");
            float beforeStudy = study;
            var budget=DailyTraining.Body(pawn);budget.PrepareTraining();for(int branch=0;branch<6;branch++)budget.dailySpent[branch]=budget.dailyAllocation[branch];budget.dailySpent[0]=budget.dailyAllocation[0]-.002d;
            Set(chakra, "lastTrainingDay", Find.TickManager.TicksGame / 60000);
            Set(chakra, "trainingTicksToday", ChakraMeridian.SessionTicks - 2);
            for (int i = 0; i < 8; i++) Step(pawn);
            affinity.studies.TryGetValue((int)ChakraNature.Water, out study);
            Check(chakra.TrainingTicksToday == ChakraMeridian.SessionTicks && pawn.CurJob?.def.defName != "NS_ChakraTraining",
                "daily training limit finishes ordered job", $"ticks={chakra.TrainingTicksToday}; job={pawn.CurJob?.def.defName}");
            Check(Math.Abs(study - beforeStudy) < .001f, "capacity-only training preserves prior nature study", $"waterStudy={beforeStudy}->{study}");
            Check(TrainingOptions(pawn).All(o => o.Disabled), "finished daily quota disables manual choices", Labels(pawn));
        }

        private void Step(Pawn pawn)
        {
            Find.TickManager.DebugSetTicksGame(++tick);
            pawn.jobs.JobTrackerTick(); pawn.pather.PatherTick(); pawn.stances.StanceTrackerTick();
            float severity = 0f;
            ChakraUtility.Comp(pawn)?.CompPostTick(ref severity);
        }

        private static void Set(HediffComp_Chakra comp, string name, object value) => typeof(HediffComp_Chakra).GetField(name, Fields).SetValue(comp, value);
        private void Check(bool ok, string name, string detail)
        { if (ok) passed++; else failed++; Log.Message($"[NinjaInformationTest] {(ok ? "PASS" : "FAIL")} {name}: {detail}"); }

        private void Restore()
        {
            Find.Selector.ClearSelection();
            foreach (Thing fixture in fixtures)
            { if (fixture is Pawn pawn) pawn.jobs.StopAll(); if (!fixture.Destroyed) fixture.Destroy(DestroyMode.Vanish); }
            fixtures.Clear();
            foreach (var entry in terrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
            foreach (var entry in displaced)
                if (!entry.Item1.Destroyed && !entry.Item1.Spawned) GenSpawn.Spawn(entry.Item1, entry.Item2, map, entry.Item3);
            foreach (object item in selection)
                if (!(item is Thing thing) || thing.Spawned && !thing.Destroyed) Find.Selector.Select(item);
        }
    }
}
