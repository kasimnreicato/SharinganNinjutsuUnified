using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // Disposable visual fixture. It is inert unless all three opt-in guards
    // match; it neither loads nor writes the player's normal save profile.
    public sealed class MapComponent_NightGuyVisualDiagnostics : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        private bool started, running, inspectingDeathGate, waitingGateActivation;
        private bool chargePaused, dashPaused, impactPaused, followPaused, fullBlastPaused;
        private bool persistenceChecked;
        private float readyAt = -1f;
        private int startTick, impactTick = -1;
        private Pawn caster;
        private Thing innerWall, outerWall;
        private int outerWallHp;
        private IntVec3 origin, target;
        private CellRect arena;
        private WeatherDef oldWeather;
        private readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();
        private readonly List<Tuple<Thing, IntVec3, Rot4>> displaced = new List<Tuple<Thing, IntVec3, Rot4>>();
        private readonly HashSet<Thing> originalThings = new HashSet<Thing>();

        public MapComponent_NightGuyVisualDiagnostics(Map map) : base(map) { }

        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            NinjutsuSystem.NinjaLaunchArguments216.Passed("nightguy-visual-test") &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith(
                "/five-elements-qa", StringComparison.OrdinalIgnoreCase);

        // Default: six manual screenshot pauses, starting with idle Death Gate.
        // Optional continuous recording:
        // -nightguy-visual-no-pauses. Individual checkpoints can be selected with
        // -nightguy-visual-deathgate-only / -charge-only / -dash-only / -impact-only / -follow-only / -fullblast-only.
        private bool PauseAt(string phase)
        {
            if (NinjutsuSystem.NinjaLaunchArguments216.Passed("nightguy-visual-no-pauses")) return false;
            string[] phases = { "deathgate", "charge", "dash", "impact", "follow", "fullblast" };
            bool selective = phases.Any(p => NinjutsuSystem.NinjaLaunchArguments216.Passed("nightguy-visual-" + p + "-only"));
            return !selective || NinjutsuSystem.NinjaLaunchArguments216.Passed("nightguy-visual-" + phase + "-only");
        }

        public override void MapComponentUpdate()
        {
            if (started || !Permitted || Find.CurrentMap != map || Find.TickManager == null) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 8f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            started = true;
            Find.TickManager.Pause();
            try
            {
                if (!PrepareArena())
                    throw new InvalidOperationException("No unoccupied 96 by 50 arena; protected pawns/buildings/fires are retained.");
                oldWeather = map.weatherManager.curWeather;
                map.weatherManager.TransitionTo(WeatherDefOf.Clear);
                CreateCaster();
                innerWall = SteelWall(target + new IntVec3(0, 0, 18));
                outerWall = SteelWall(target + new IntVec3(0, 0, 22));
                outerWallHp = outerWall.HitPoints;
                startTick = Find.TickManager.TicksGame;
                running = inspectingDeathGate = true;
                Find.Selector.ClearSelection();
                Camera(origin);
                bool continuous = NinjutsuSystem.NinjaLaunchArguments216.Passed("nightguy-visual-no-pauses");
                if (continuous) Find.TickManager.CurTimeSpeed = TimeSpeed.Normal;
                Log.Message($"[NightGuyVisualTest] READY caster={caster.thingIDNumber}; origin={origin}; target={target}; Gate8 idle first=60 ticks; innerWall={innerWall.Position} radius18; outerWall={outerWall.Position} radius22 hp={outerWallHp}; {(continuous ? "automatic continuous run" : "paused; Space resumes to DEATHGATE/CHARGE/DASH/IMPACT/FOLLOW/FULLBLAST")}; no save written.");
            }
            catch (Exception error)
            {
                Log.Error("[NightGuyVisualTest] FAIL " + error);
                Cleanup();
            }
        }

        public override void MapComponentTick()
        {
            if (!running || !Permitted || Find.TickManager == null) return;
            int now = Find.TickManager.TicksGame;
            if (caster == null || caster.Dead || !caster.Spawned)
            {
                Log.Error("[NightGuyVisualTest] FAIL isolated caster died/despawned before the visual fixture completed.");
                Cleanup(); return;
            }
            if (inspectingDeathGate)
            {
                if (waitingGateActivation)
                {
                    try { ActivateNightGuy(); }
                    catch (Exception error)
                    {
                        Log.Error("[NightGuyVisualTest] FAIL actual activation " + error);
                        Cleanup();
                    }
                    return;
                }
                if (now - startTick >= 60)
                {
                    waitingGateActivation = true;
                    Checkpoint("DEATHGATE", "deathgate", origin,
                        $"gate=8; idleAge={now - startTick}; dashAbsent={caster.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("SC_NightGuyDash")) == null}; next tick starts actual Ability.Activate");
                }
                return;
            }
            Hediff dash = caster.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("SC_NightGuyDash"));
            HediffComp_NightGuyDash state = dash?.TryGetComp<HediffComp_NightGuyDash>();
            if (state != null)
            {
                int remaining = (int)AccessTools.Field(typeof(HediffComp_NightGuyDash), "chargeTicksRemaining").GetValue(state);
                if (!chargePaused && remaining > 0 && remaining <= 30)
                {
                    chargePaused = true;
                    Checkpoint("CHARGE", "charge", origin,
                        $"chargeAge={180 - remaining}; remaining={remaining}; casterAlive={!caster.Dead}; particles are from real charge ticks");
                }
                else if (!dashPaused && remaining == 0 &&
                    caster.Position.DistanceTo(origin) >= origin.DistanceTo(target) * .5f)
                {
                    dashPaused = true;
                    Checkpoint("DASH", "dash", caster.Position,
                        $"position={caster.Position}; travel={caster.Position.DistanceTo(origin):0.0}/{origin.DistanceTo(target):0.0}; real leading pressure arc and red wake");
                }
                return;
            }
            if (impactTick < 0)
            {
                impactTick = now;
                Log.Message($"[NightGuyVisualTest] LANDED actual production dash removed; caster={caster.Position}; expectedTarget={target}; actual forward heading should be +X; impactTick={impactTick}.");
            }
            int impactAge = now - impactTick;
            if (!persistenceChecked && impactAge >= 20 && NinjutsuSystem.NinjaLaunchArguments216.Passed("nightguy-wave-save-test"))
            {
                persistenceChecked = true;
                TestWavePersistence();
            }
            if (!impactPaused && impactAge >= 2)
            {
                impactPaused = true;
                Checkpoint("IMPACT", "impact", target,
                    $"impactAge={impactAge}; target explosion and dust; casterDowned={caster.Downed}; recoil retained");
            }
            else if (!followPaused && impactAge >= 20)
            {
                followPaused = true;
                Checkpoint("FOLLOW", "follow", target + new IntVec3(7, 0, 0),
                    $"impactAge={impactAge}; forward wave must be right of target; radial blast remains around target; casterDowned={caster.Downed}");
            }
            else if (!fullBlastPaused && impactAge >= 76)
            {
                fullBlastPaused = true;
                Checkpoint("FULLBLAST", "fullblast", target,
                    $"impactAge={impactAge}; full 20-cell radial blast and thick outer dust; inner18Destroyed={innerWall?.Destroyed}; outer22Hp={outerWall?.HitPoints}/{outerWallHp}; paused cameraRootSize=28");
                if (PauseAt("fullblast"))
                    Find.CameraDriver?.SetRootPosAndSize(target.ToVector3Shifted(), 28f);
            }
            else if (impactAge >= 150)
            {
                bool innerDestroyed = innerWall != null && innerWall.Destroyed;
                bool outerUnchanged = outerWall != null && !outerWall.Destroyed && outerWall.Spawned && outerWall.HitPoints == outerWallHp;
                string result = innerDestroyed && outerUnchanged ? "PASS" : "FAIL";
                Log.Message($"[NightGuyVisualTest] {result} ACTUAL_RADIUS inner18Destroyed={innerDestroyed}; outer22Spawned={outerWall?.Spawned}; outer22Unchanged={outerUnchanged}; outer22Hp={outerWall?.HitPoints}/{outerWallHp}; actual production impactAge={impactAge}; no fixture damage calls were made.");
                Cleanup();
                Log.Message("[NightGuyVisualTest] FINISHED deathgate/charge/dash/impact/follow/fullblast and 20-cell real damage fixture; original objects and terrain restored; paused; no save written.");
            }
            if (now - startTick > 900)
            {
                Log.Error("[NightGuyVisualTest] FAIL visual fixture exceeded 900 ticks.");
                Cleanup();
            }
        }

        private void Checkpoint(string marker, string phase, IntVec3 camera, string detail)
        {
            bool pause = PauseAt(phase);
            if (pause) { Camera(camera); Find.TickManager.Pause(); }
            Log.Message($"[NightGuyVisualTest] {marker} {detail}; activeRedParticles={ParticleCount()}; {(pause ? "PAUSED; Space resumes" : "continuous")}");
        }

        private void ActivateNightGuy()
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamed("SC_NightGuy");
            caster.abilities.GainAbility(def);
            Ability ability = caster.abilities.GetAbility(def);
            bool activated = ability.Activate(new LocalTargetInfo(target), new LocalTargetInfo(target));
            Hediff dash = caster.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("SC_NightGuyDash"));
            if (!activated || dash?.TryGetComp<HediffComp_NightGuyDash>() == null)
                throw new InvalidOperationException("Actual SC_NightGuy Ability.Activate did not create the production dash state.");
            inspectingDeathGate = waitingGateActivation = false;
            startTick = Find.TickManager.TicksGame;
            Log.Message($"[NightGuyVisualTest] CAST actual Ability.Activate=true; idle baseline particles={ParticleCount()}; charge=180 ticks; next checkpoint=CHARGE.");
        }

        private Thing SteelWall(IntVec3 cell)
        {
            Thing wall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel);
            GenSpawn.Spawn(wall, cell, map, WipeMode.Vanish);
            return wall;
        }

        private int ParticleCount()
        {
            // Reflection keeps diagnostics buildable against the last release
            // while the new visual component is being implemented separately.
            Type type = AccessTools.TypeByName("SharinganCybernetics.MapComponent_NightGuyParticles");
            if (type == null) return -1;
            var get = typeof(Map).GetMethods().Single(m => m.Name == "GetComponent" && m.IsGenericMethodDefinition);
            object component = get.MakeGenericMethod(type).Invoke(map, null);
            var particles = AccessTools.Field(type, "particles")?.GetValue(component) as System.Collections.ICollection;
            return particles?.Count ?? -1;
        }

        // Optional actual Scribe round trip in the disposable profile only.
        // It loads a tiny wave-only XML, never a colony/player save. Existing
        // map/pawn references are registered just as full game loading does.
        private void TestWavePersistence()
        {
            GameComponent_NightGuyImpactWave component = Current.Game.GetComponent<GameComponent_NightGuyImpactWave>();
            var field = AccessTools.Field(typeof(GameComponent_NightGuyImpactWave), "waves");
            var oldList = field.GetValue(component) as System.Collections.IList;
            object original = oldList?.Cast<object>().FirstOrDefault(w =>
                (Pawn)AccessTools.Field(w.GetType(), "caster").GetValue(w) == caster);
            if (original == null)
            { Log.Error("[NightGuyVisualTest] FAIL SAVE_ROUNDTRIP no active real impact wave."); return; }
            Type waveType = original.GetType();
            Func<object, string, object> value = (wave, name) => AccessTools.Field(waveType, name).GetValue(wave);
            var originalPawns = (HashSet<Pawn>)value(original, "affectedPawns");
            // The caster is always excluded from damage before the once-hit
            // set is checked, so this temporary reference fixture changes no
            // combat outcome while verifying nonempty Pawn de-dup storage.
            bool addedReferenceFixture = originalPawns.Add(caster);
            var cells = new HashSet<IntVec3>((HashSet<IntVec3>)value(original, "affectedCells"));
            var pawns = new HashSet<Pawn>(originalPawns);
            int savedStart = (int)value(original, "startTick");
            float savedRadius = (float)value(original, "radius");
            string file = Path.Combine(GenFilePaths.SaveDataFolderPath, "NightGuyWaveFixture.xml");
            bool passed = false;
            try
            {
                if (Scribe.mode != LoadSaveMode.Inactive)
                    throw new InvalidOperationException("Scribe was busy; no round trip started.");
                Scribe.saver.InitSaving(file, "NightGuyWaveFixture");
                component.ExposeData();
                Scribe.saver.FinalizeSaving();
                Scribe.loader.InitLoading(file);
                object directory = AccessTools.Field(typeof(CrossRefHandler), "loadedObjectDirectory")
                    .GetValue(Scribe.loader.crossRefs);
                var register = AccessTools.Method(directory.GetType(), "RegisterLoaded");
                register.Invoke(directory, new object[] { map });
                foreach (Pawn reference in pawns.Concat(new[] { caster }).Where(p => p != null).Distinct())
                    register.Invoke(directory, new object[] { reference });
                Scribe.loader.crossRefs.RegisterForCrossRefResolve(component);
                Scribe.loader.initer.RegisterForPostLoadInit(component);
                component.ExposeData();
                Scribe.loader.FinalizeLoading();
                var loadedList = field.GetValue(component) as System.Collections.IList;
                object loaded = loadedList?.Cast<object>().FirstOrDefault(w =>
                    (Pawn)value(w, "caster") == caster);
                passed = loaded != null && !ReferenceEquals(loaded, original) &&
                    ReferenceEquals(value(loaded, "map"), map) && (IntVec3)value(loaded, "center") == target &&
                    (int)value(loaded, "startTick") == savedStart &&
                    Math.Abs((float)value(loaded, "radius") - savedRadius) < .0001f &&
                    cells.SetEquals((HashSet<IntVec3>)value(loaded, "affectedCells")) &&
                    pawns.SetEquals((HashSet<Pawn>)value(loaded, "affectedPawns")) && cells.Count > 0;
                if (loaded != null && addedReferenceFixture)
                    ((HashSet<Pawn>)value(loaded, "affectedPawns")).Remove(caster);
                Log.Message($"[NightGuyVisualTest] {(passed ? "PASS" : "FAIL")} SAVE_ROUNDTRIP actual Scribe save/load; same map/caster references; startTick={savedStart}; radius={savedRadius:0.000}; cells={cells.Count}; once-hit pawn references={pawns.Count}; reloaded state used for remaining real 20-cell expansion; player saves never loaded.");
            }
            catch (Exception error)
            { Log.Error("[NightGuyVisualTest] FAIL SAVE_ROUNDTRIP " + error); }
            finally
            {
                if (Scribe.mode != LoadSaveMode.Inactive) Scribe.ForceStop();
                if (addedReferenceFixture) originalPawns.Remove(caster);
                if (!passed) field.SetValue(component, oldList);
                if (File.Exists(file)) File.Delete(file);
            }
        }

        private void Camera(IntVec3 cell)
        {
            Find.CameraDriver?.JumpToCurrentMapLoc(cell.ToVector3Shifted());
        }

        private bool PrepareArena()
        {
            const int width = 96, height = 50;
            List<CellRect> protectedAreas = map.listerThings.AllThings.Where(t => t.Spawned &&
                (t is Pawn p && !(p.Faction == null && p.RaceProps.Animal) ||
                 t is Corpse || t is Building b && !(b is Mineable) || t is Fire))
                .Select(t => t.OccupiedRect()).ToList();
            for (int z = 8; z <= map.Size.z - height - 8; z += 3)
            for (int x = 8; x <= map.Size.x - width - 8; x += 3)
            {
                CellRect candidate = new CellRect(x, z, width, height);
                if (protectedAreas.Any(p => p.minX <= candidate.maxX && p.maxX >= candidate.minX &&
                    p.minZ <= candidate.maxZ && p.maxZ >= candidate.minZ)) continue;
                arena = candidate;
                origin = new IntVec3(x + 12, 0, z + 25);
                target = origin + new IntVec3(44, 0, 0);
                foreach (Thing t in map.listerThings.AllThings) originalThings.Add(t);
                foreach (IntVec3 cell in arena)
                {
                    terrain[cell] = cell.GetTerrain(map);
                    foreach (Thing thing in cell.GetThingList(map).ToList())
                    {
                        if (!thing.Spawned) continue;
                        displaced.Add(Tuple.Create(thing, thing.Position, thing.Rotation));
                        thing.DeSpawn(DestroyMode.Vanish);
                    }
                    map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                }
                Log.Message($"[NightGuyVisualTest] ARENA {arena}; retained originals={displaced.Count}; forward-wave buffer=40 cells after impact; protected fixtures avoided.");
                return true;
            }
            return false;
        }

        private void CreateCaster()
        {
            caster = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true, mustBeCapableOfViolence: true));
            // Fresh healthy legs are essential: recordings with pre-existing lost
            // legs can terminate before the final visuals. Production recoil and
            // death-gate damage are left intact throughout this short real cast.
            foreach (Hediff h in caster.health.hediffSet.hediffs.ToList()) caster.health.RemoveHediff(h);
            caster.Name = new NameTriple("Night Guy", "夜凯视觉测试", "Fixture");
            var affinity = ChakraAffinityUtility.Ensure(caster);
            affinity.initialized = true; affinity.noChakra = false;
            affinity.primary = (int)ChakraNature.Fire;
            affinity.innate = new List<int> { (int)ChakraNature.Fire }; affinity.acquired.Clear();
            ChakraUtility.Ensure(caster);
            if (ChakraUtility.Comp(caster) != null) ChakraUtility.Comp(caster).chakra = 10000f;
            GenSpawn.Spawn(caster, origin, map, WipeMode.Vanish);
            if (caster.drafter != null) caster.drafter.Drafted = true;
            Hediff gate = HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("NS_EightGatesActive"), caster);
            gate.Severity = 8f; caster.health.AddHediff(gate);
            EightGatesVisualUtility.Sync(caster, 8);
            caster.jobs.StopAll(); caster.pather?.StopDead();
            caster.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        private void Cleanup()
        {
            running = false;
            Find.TickManager?.Pause();
            if (caster != null)
            {
                if (caster.Corpse != null && !caster.Corpse.Destroyed) caster.Corpse.Destroy(DestroyMode.Vanish);
                if (!caster.Destroyed) caster.Destroy(DestroyMode.Vanish);
            }
            if (terrain.Count > 0)
            {
                foreach (Thing t in map.listerThings.AllThings.ToList())
                    if (t.Spawned && arena.Contains(t.Position) && !originalThings.Contains(t) && !t.Destroyed)
                        t.Destroy(DestroyMode.Vanish);
                foreach (var entry in terrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
                foreach (var entry in displaced)
                    if (!entry.Item1.Destroyed && !entry.Item1.Spawned)
                        GenSpawn.Spawn(entry.Item1, entry.Item2, map, entry.Item3, WipeMode.Vanish);
            }
            if (oldWeather != null) map.weatherManager.TransitionTo(oldWeather);
            terrain.Clear(); displaced.Clear(); originalThings.Clear();
            Find.ColonistBar?.MarkColonistsDirty();
        }
    }
}
