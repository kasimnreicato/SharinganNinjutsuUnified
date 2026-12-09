using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Exercises the same Command/Targeter predicates as a player click; never calls Activate.
    // Only explicit disposable quicktest runs may prepare an arena or generate fixtures.
    public sealed class MapComponent_LightningTargetingDiagnostics : MapComponent
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly string[] Arts = { "NS_Chidori", "NS_GroundLightning", "NS_Raikiri",
            "NS_FourPillarBind", "NS_FalseDarkness", "NS_Kirin", "NS_LightningPulse" };
        internal static MapComponent_LightningTargetingDiagnostics Active;
        internal bool capturing;
        internal readonly List<Tuple<IntVec3, float>> rings = new List<Tuple<IntVec3, float>>();
        private readonly List<Thing> fixtures = new List<Thing>();
        private readonly List<Tuple<Thing, IntVec3, Rot4>> displaced = new List<Tuple<Thing, IntVec3, Rot4>>();
        private readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();
        private readonly List<object> selection = new List<object>();
        private bool ran;
        private int passed, failed;
        private IntVec3 origin;
        public MapComponent_LightningTargetingDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            NinjutsuSystem.NinjaLaunchArguments216.Passed("lightning-targeting-test") &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase);

        public override void MapComponentUpdate()
        {
            if (ran || !Permitted || Find.CurrentMap != map) return;
            ran = true; Run();
        }

        [DebugAction("Ninjutsu", "Test lightning player targeting", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DebugRun() => Find.CurrentMap?.GetComponent<MapComponent_LightningTargetingDiagnostics>().Run();

        private void Run()
        {
            if (!Permitted) { Log.Warning("[LightningTargetingTest] ABORT: requires isolated -quicktest -lightning-targeting-test."); return; }
            if (Find.Targeter.IsTargeting) { Log.Warning("[LightningTargetingTest] ABORT: existing player targeting session."); return; }
            selection.AddRange(Find.Selector.SelectedObjects);
            WeatherManager weather = map.weatherManager;
            WeatherDef oldCurrent = weather.curWeather, oldPrevious = weather.lastWeather;
            int oldAge = weather.curWeatherAge;
            passed = failed = 0; Find.TickManager.Pause();
            Log.Message("[LightningTargetingTest] BEGIN seven lightning arts; real Command/Targeter/CanHitTarget/ValidateTarget/QueueCastingJob; no Activate, AI ticks or save writes.");
            try
            {
                if (!PrepareArena()) { Check(false, "arena", "no disposable 132 by 15 strip"); return; }
                weather.curWeather = weather.lastWeather = WeatherDefOf.Clear;
                weather.curWeatherAge = 4000;
                Active = this; Rand.PushState(2601007);
                try
                {
                    foreach (bool enhanced in new[] { false, true })
                        foreach (string id in Arts)
                        {
                            try { Test(id, enhanced); }
                            catch (Exception error) { Check(false, id + (enhanced ? " enhanced" : " base") + " exception", error.ToString()); }
                            finally { ClearFixtures(); }
                        }
                }
                finally { Rand.PopState(); }
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                capturing = false; Active = null; Find.Targeter.StopTargeting(); ClearFixtures();
                foreach (var entry in terrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
                foreach (var entry in displaced)
                    if (!entry.Item1.Destroyed && !entry.Item1.Spawned)
                        GenSpawn.Spawn(entry.Item1, entry.Item2, map, entry.Item3);
                weather.curWeather = oldCurrent; weather.lastWeather = oldPrevious; weather.curWeatherAge = oldAge;
                Find.Selector.ClearSelection();
                foreach (object item in selection)
                    if (!(item is Thing thing) || (thing.Spawned && !thing.Destroyed)) Find.Selector.Select(item);
                Find.ColonistBar?.MarkColonistsDirty(); Find.TickManager.Pause();
                Log.Message($"[LightningTargetingTest] SUMMARY pass={passed} fail={failed}; fixtures removed; original things, terrain, weather and selection restored; save not written.");
            }
        }

        private bool PrepareArena()
        {
            // Check occupied rectangles once. Only unowned wildlife and natural objects may
            // be temporarily despawned; human pawns, corpses and constructed buildings remain.
            bool[,] protectedCells = new bool[map.Size.x, map.Size.z];
            foreach (Thing thing in map.listerThings.AllThings)
            {
                bool wild = thing is Pawn animal && animal.RaceProps.Animal && animal.Faction == null && !animal.Dead;
                if (!(thing is Corpse || thing is Pawn && !wild || thing is Building && !(thing is Mineable))) continue;
                foreach (IntVec3 cell in thing.OccupiedRect())
                    if (cell.InBounds(map)) protectedCells[cell.x, cell.z] = true;
            }
            for (int z = 8; z < map.Size.z - 8; z++)
                for (int x = 1; x + 132 < map.Size.x; x++)
                {
                    CellRect area = new CellRect(x, z - 7, 132, 15);
                    if (area.Any(c => protectedCells[c.x, c.z])) continue;
                    HashSet<Thing> seen = new HashSet<Thing>();
                    foreach (IntVec3 cell in area)
                    {
                        terrain[cell] = cell.GetTerrain(map);
                        foreach (Thing thing in cell.GetThingList(map).ToList())
                            if (thing.Spawned && seen.Add(thing))
                            { displaced.Add(Tuple.Create(thing, thing.Position, thing.Rotation)); thing.DeSpawn(DestroyMode.Vanish); }
                        map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                    }
                    origin = new IntVec3(x + 3, 0, z);
                    Log.Message($"[LightningTargetingTest] Arena origin={origin}; preserved original things={displaced.Count}; native radial ring limit={GenRadial.MaxRadialPatternRadius:0.###}.");
                    return true;
                }
            return false;
        }

        private Pawn Caster(string id, bool enhanced)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true, fixedBiologicalAge: 25f,
                mustBeCapableOfViolence: true));
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = false; affinity.primary = (int)ChakraNature.Lightning;
            affinity.innate = new List<int> { (int)ChakraNature.Lightning }; affinity.acquired.Clear(); affinity.practice.Clear();
            affinity.practice[(int)ChakraNature.Lightning] = enhanced ? 500f : 0f;
            ChakraUtility.Ensure(pawn);
            ChakraUtility.Comp(pawn).EnsureNinjutsuLevel(enhanced ? 20 : 0);
            var chakra = ChakraUtility.Comp(pawn); chakra.chakra = chakra.naturalEnergy = 10000f;
            if (enhanced)
            {
                var uses = (Dictionary<string, int>)typeof(HediffComp_Chakra).GetField("masteryUses", Fields).GetValue(chakra);
                uses[id] = Mathf.CeilToInt(50f / Mathf.Max(.001f, NinjutsuBalance.S.masterySpeed));
                pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NS_SageModeActive"));
            }
            GenSpawn.Spawn(pawn, origin, map, WipeMode.Vanish); fixtures.Add(pawn);
            chakra.chakra = chakra.naturalEnergy = 10000f;
            pawn.drafter.Drafted = true; pawn.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(id));
            Find.Selector.ClearSelection(); Find.Selector.Select(pawn);
            return pawn;
        }

        private Thing Spawn(ThingDef def, IntVec3 cell, ThingDef stuff = null)
        {
            Thing thing = ThingMaker.MakeThing(def, stuff);
            GenSpawn.Spawn(thing, cell, map, WipeMode.Vanish); fixtures.Add(thing); return thing;
        }

        private Pawn TargetPawn(IntVec3 cell, bool humanlike = false)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(humanlike ? PawnKindDefOf.Colonist : PawnKindDefOf.Thrumbo, Faction.OfAncientsHostile,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true, fixedBiologicalAge: 20f));
            if (pawn.Faction != Faction.OfAncientsHostile) pawn.SetFaction(Faction.OfAncientsHostile);
            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish); fixtures.Add(pawn); return pawn;
        }

        private void Test(string id, bool enhanced)
        {
            Pawn pawn = Caster(id, enhanced);
            Ability ability = pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id));
            float range = ability.verb.EffectiveRange;
            int edge = Mathf.FloorToInt(range), outside = edge + 1;
            IntVec3 insideCell = origin + new IntVec3(edge, 0, 0), outsideCell = origin + new IntVec3(outside, 0, 0);
            // Legacy Chidori inherits human-only pawn targeting from PsycastBase.
            // Use its supported living target rather than changing gameplay permissions.
            Pawn targetPawn = TargetPawn(insideCell, id == "NS_Chidori");
            Pawn outsidePawn = TargetPawn(outsideCell, id == "NS_Chidori");
            bool thingRequired = id == "NS_Chidori" || id == "NS_Raikiri";
            LocalTargetInfo inside = thingRequired ? new LocalTargetInfo(targetPawn) : new LocalTargetInfo(insideCell);
            LocalTargetInfo beyond = thingRequired ? new LocalTargetInfo(outsidePawn) : new LocalTargetInfo(outsideCell);
            bool ready = NinjutsuGroupCastUtility.Ready(ability, out string readyReason);
            var command = new Command_NinjutsuGroupCast(ability, pawn);
            command.ProcessInput(new Event { type = EventType.MouseDown, button = 0 });
            Targeter targeter = Find.Targeter;
            var validator = (Func<LocalTargetInfo, bool>)typeof(Targeter).GetField("targetValidator", Fields).GetValue(targeter);
            var action = (Action<LocalTargetInfo>)typeof(Targeter).GetField("action", Fields).GetValue(targeter);
            var highlight = (Action<LocalTargetInfo>)typeof(Targeter).GetField("highlightAction", Fields).GetValue(targeter);
            TargetingParameters parameters = (TargetingParameters)typeof(Targeter).GetField("targetParams", Fields).GetValue(targeter);
            bool paramOK = parameters?.CanTarget(inside.ToTargetInfo(map)) == true;
            bool from = ability.verb.CanHitTargetFrom(origin, inside), can = ability.verb.CanHitTarget(inside);
            bool valid = ability.verb.ValidateTarget(inside, false), apply = ability.CanApplyOn(inside);
            bool group = NinjutsuGroupCastUtility.Valid(ability, inside), picker = validator?.Invoke(inside) == true;
            float preview = Capture(() => ability.verb.DrawHighlight(inside));
            float groupRing = Capture(() => highlight?.Invoke(inside));
            string tag = id + (enhanced ? " enhanced" : " base");
            Check(targeter.IsTargeting && paramOK && from && can && valid && apply && group && picker,
                tag + " outer edge accepted", $"defrange={ability.def.verbProperties.range:0.###}; EffectiveRange={range:0.###}; control={NinjaAttributes.NinjutsuLevel(pawn)}; mastery={MasteryUtility.Value(pawn,id):0.###}; factor={MasteryUtility.RangeFactor(pawn,id):0.###}; previewRing={preview:0.###}; groupRing={groupRing:0.###}; targetDistance={edge}; Ready={ready}:{readyReason ?? "none"}; params={paramOK}; from={from}; can={can}; Validate={valid}; apply={apply}; group={group}; Targeter={picker}; verb={ability.verb.GetType().Name}");
            Check(Math.Abs(groupRing - range) < .001f && (range >= GenRadial.MaxRadialPatternRadius || Math.Abs(preview - range) < .001f),
                tag + " ring and picker share range", $"group requested={groupRing:0.###}; native preview={preview:0.###}; effective={range:0.###}; native ring limit={GenRadial.MaxRadialPatternRadius:0.###}");
            Check(!ability.verb.CanHitTargetFrom(origin, beyond) && !ability.verb.ValidateTarget(beyond, false) &&
                !NinjutsuGroupCastUtility.Valid(ability, beyond) && validator?.Invoke(beyond) == false,
                tag + " just outside rejected", $"distance={outside}; effective={range:0.###}");
            if (picker && paramOK && action != null)
            {
                action(inside); targeter.StopTargeting();
                List<Verse.AI.Job> jobs = pawn.jobs.AllJobs().Where(j => j.verbToUse == ability.verb).ToList();
                Check(jobs.Count == 1 && jobs[0].targetA.Cell == insideCell,
                    tag + " outer edge queues real job", $"jobs={jobs.Count}; destination={jobs.FirstOrDefault()?.targetA.Cell}");
                pawn.jobs.StopAll();
                ability.verb.Reset(); pawn.stances.CancelBusyStanceSoft();
            }
            else Check(false, tag + " outer edge queues real job", "player Targeter rejected outer point; Activate was not used");
            command.ProcessInput(new Event { type = EventType.MouseDown, button = 0 });
            validator = (Func<LocalTargetInfo, bool>)typeof(Targeter).GetField("targetValidator", Fields).GetValue(targeter);
            // Preserve the living victim while checking a wall at the same outer cell.
            targetPawn.DeSpawn(DestroyMode.Vanish);
            Thing wall = Spawn(ThingDefOf.Wall, insideCell, ThingDefOf.Steel);
            LocalTargetInfo wallTarget = new LocalTargetInfo(wall);
            Check(parameters?.CanTarget(wallTarget.ToTargetInfo(map)) == true && ability.verb.CanHitTarget(wallTarget) &&
                ability.verb.ValidateTarget(wallTarget, false) && validator?.Invoke(wallTarget) == true,
                tag + " outer wall itself accepted", $"distance={edge}; params={parameters?.CanTarget(wallTarget.ToTargetInfo(map))}; can={ability.verb.CanHitTarget(wallTarget)}; Validate={ability.verb.ValidateTarget(wallTarget,false)}; Targeter={validator?.Invoke(wallTarget)}");
            wall.Destroy(DestroyMode.Vanish);
            GenSpawn.Spawn(targetPawn, insideCell, map, WipeMode.Vanish);
            for (int dz = -5; dz <= 5; dz++) Spawn(ThingDefOf.Wall, origin + new IntVec3(4, 0, dz), ThingDefOf.Steel);
            Check(!ability.verb.CanHitTarget(inside) && !ability.verb.ValidateTarget(inside, false) &&
                validator?.Invoke(inside) == false, tag + " wall blocks point behind it",
                $"requiresLOS={ability.verb.verbProps.requireLineOfSight}; from={ability.verb.CanHitTargetFrom(origin,inside)}; Targeter={validator?.Invoke(inside)}");
            targeter.StopTargeting();
        }

        private float Capture(Action draw)
        {
            rings.Clear(); capturing = true;
            try { draw(); } finally { capturing = false; }
            return rings.Where(r => r.Item1 == origin).Select(r => r.Item2).DefaultIfEmpty(0f).Max();
        }

        private void Check(bool success, string name, string detail)
        { if (success) passed++; else failed++; Log.Message($"[LightningTargetingTest] {(success ? "PASS" : "FAIL")} {name}: {detail}"); }
        private void ClearFixtures()
        {
            Find.Targeter.StopTargeting(); Find.Selector.ClearSelection();
            foreach (Thing thing in fixtures)
            {
                if (thing is Pawn pawn) { pawn.jobs?.StopAll(); NinjutsuCastFeedback.EndCustom(pawn, false); }
                if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
            }
            fixtures.Clear();
        }
    }

    // Capture only during this explicit QA run. Suppress rendering of the captured
    // ring while recording the production call's center and radius exactly.
    [HarmonyPatch]
    internal static class LightningTargetingRingProbe
    {
        private static IEnumerable<MethodBase> TargetMethods() => AccessTools.GetDeclaredMethods(typeof(GenDraw))
            .Where(m => m.Name == nameof(GenDraw.DrawRadiusRing) || m.Name == nameof(GenDraw.DrawCircleOutline));
        private static bool Prefix(object[] __args)
        {
            var run = MapComponent_LightningTargetingDiagnostics.Active;
            if (run?.capturing != true) return true;
            IntVec3 center = __args[0] is IntVec3 cell ? cell : ((Vector3)__args[0]).ToIntVec3();
            run.rings.Add(Tuple.Create(center, (float)__args[1])); return false;
        }
    }
}
