using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LudeonTK;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Opt-in only: no colony AI ticks, no save writes, and no changes to live ability/race defs.
    public static class LightningRangeDiagnostics
    {
        private const string AbilityId = "NS_FalseDarkness";
        private static Map map;
        private static IntVec3 origin;
        private static int simulatedTick, passed, failed;
        private static float visualDistance;
        private static MapComponent_FiveElementCasting casting;
        private static MapComponent_LightningArts lightning;
        private static readonly List<Pawn> pawns = new List<Pawn>();
        private static readonly HashSet<Thing> originalThings = new HashSet<Thing>();
        private static readonly Dictionary<IntVec3, TerrainDef> originalTerrain = new Dictionary<IntVec3, TerrainDef>();
        private static readonly List<Tuple<Thing, IntVec3, Rot4>> displacedThings = new List<Tuple<Thing, IntVec3, Rot4>>();
        private static readonly List<Tuple<Pawn, IntVec3, Rot4>> relocatedWildPawns = new List<Tuple<Pawn, IntVec3, Rot4>>();
        private static readonly Dictionary<FieldInfo, Tuple<MapComponent, object>> detachedLists =
            new Dictionary<FieldInfo, Tuple<MapComponent, object>>();
        private static readonly HediffDef unarmoredFixture = new HediffDef
        {
            defName = "NS_LightningRangeUnarmoredFixture", label = "unarmored lightning test target",
            hediffClass = typeof(Hediff), isBad = false,
            stages = new List<HediffStage> { new HediffStage { statOffsets = new List<StatModifier>
            { new StatModifier { stat = StatDefOf.ArmorRating_Heat, value = -10f } } } }
        };

        [DebugAction("Ninjutsu", "Test false darkness range", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void Run()
        {
            if (!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase))
            { Log.Warning("[LightningRangeTest] ABORT: requires isolated five-elements-qa quicktest profile."); return; }
            map = Find.CurrentMap;
            if (map == null) return;
            int originalTick = Find.TickManager.TicksGame;
            simulatedTick = originalTick; passed = failed = 0;
            pawns.Clear(); originalThings.Clear(); originalTerrain.Clear(); detachedLists.Clear();
            displacedThings.Clear(); relocatedWildPawns.Clear();
            foreach (Thing thing in map.listerThings.AllThings) originalThings.Add(thing);
            casting = map.GetComponent<MapComponent_FiveElementCasting>();
            lightning = map.GetComponent<MapComponent_LightningArts>();
            Find.TickManager.Pause();
            try
            {
                if (!PrepareArena()) { Check(false, "arena", "no disposable 65 by 55 strip"); return; }
                foreach (MapComponent component in new MapComponent[] { casting, lightning })
                    foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                        if (typeof(IList).IsAssignableFrom(field.FieldType))
                        {
                            detachedLists[field] = Tuple.Create(component, field.GetValue(component));
                            field.SetValue(component, Activator.CreateInstance(field.FieldType));
                        }
                TestRange(10, false);
                ClearCase();
                TestRange(30, false);
                ClearCase();
                TestRange(36, true);
                ClearCase();
                TestConduction("MetalTile");
                ClearCase();
                TestConduction("WaterShallow");
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                ClearCase();
                foreach (var entry in detachedLists) entry.Key.SetValue(entry.Value.Item1, entry.Value.Item2);
                foreach (var entry in originalTerrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
                foreach (var entry in displacedThings)
                    if (!entry.Item1.Destroyed && !entry.Item1.Spawned)
                        GenSpawn.Spawn(entry.Item1, entry.Item2, map, entry.Item3);
                bool restoredWildPawns = true;
                foreach (var entry in relocatedWildPawns)
                {
                    Pawn pawn = entry.Item1;
                    if (!pawn.Destroyed && pawn.Spawned && pawn.Map == map)
                    {
                        pawn.Position = entry.Item2; pawn.Rotation = entry.Item3;
                        pawn.Notify_Teleported(false, false);
                    }
                    restoredWildPawns &= !pawn.Destroyed && pawn.Spawned && pawn.Map == map &&
                        pawn.Position == entry.Item2 && pawn.Rotation == entry.Item3;
                }
                if (relocatedWildPawns.Count > 0)
                    Check(restoredWildPawns, "ambient wild animals restored exactly",
                        $"temporarily relocated={relocatedWildPawns.Count}; original positions/rotations restored={restoredWildPawns}");
                Find.TickManager.DebugSetTicksGame(originalTick);
                Find.TickManager.Pause();
                Log.Message($"[LightningRangeTest] SUMMARY pass={passed} fail={failed}; fixtures removed; original tick restored; save not written.");
            }
        }

        private static bool PrepareArena()
        {
            // First preserve the empty-arena preference, then allow only live,
            // factionless wild animals to be moved outside the strip temporarily.
            for (int pass = 0; pass < 2; pass++)
            for (int z = 28; z < map.Size.z - 28; z += 4)
                for (int x = 2; x < map.Size.x - 67; x += 4)
                {
                    CellRect candidate = new CellRect(x, z - 27, 65, 55);
                    if (candidate.Any(c => c.GetThingList(map).Any(t => t is Corpse ||
                        t is Building && !(t is Mineable) ||
                        t is Pawn pawn && (pass == 0 || !CanRelocateWildPawn(pawn))))) continue;
                    List<Pawn> wildPawns = candidate.SelectMany(c => c.GetThingList(map)).OfType<Pawn>().Distinct().ToList();
                    Dictionary<Pawn, IntVec3> destinations = RelocationDestinations(candidate, wildPawns);
                    if (destinations == null) continue;
                    foreach (var entry in destinations)
                    {
                        Pawn pawn = entry.Key;
                        relocatedWildPawns.Add(Tuple.Create(pawn, pawn.Position, pawn.Rotation));
                        pawn.Position = entry.Value; pawn.Notify_Teleported(false, false);
                    }
                    foreach (IntVec3 cell in candidate)
                    {
                        originalTerrain[cell] = cell.GetTerrain(map);
                        foreach (Thing thing in cell.GetThingList(map).ToList())
                            if (!thing.Destroyed)
                            {
                                displacedThings.Add(Tuple.Create(thing, thing.Position, thing.Rotation));
                                thing.DeSpawn(DestroyMode.Vanish);
                            }
                        map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                    }
                    origin = new IntVec3(x + 3, 0, z);
                    Log.Message($"[LightningRangeTest] Prepared disposable arena: origin={origin}; retained original things={displacedThings.Count}; temporary wild animal relocations={relocatedWildPawns.Count}.");
                    return true;
                }
            return false;
        }

        private static bool CanRelocateWildPawn(Pawn pawn) => pawn?.Spawned == true &&
            pawn.RaceProps.Animal && pawn.Faction == null && !pawn.Dead && !pawn.Downed;

        private static Dictionary<Pawn, IntVec3> RelocationDestinations(CellRect candidate, List<Pawn> wildPawns)
        {
            var destinations = new Dictionary<Pawn, IntVec3>();
            if (wildPawns.Count == 0) return destinations;
            foreach (IntVec3 cell in map.AllCells)
            {
                if (candidate.Contains(cell) || !cell.Standable(map) || cell.GetFirstPawn(map) != null ||
                    cell.GetThingList(map).Any(t => t is Fire || t is Corpse)) continue;
                destinations.Add(wildPawns[destinations.Count], cell);
                if (destinations.Count == wildPawns.Count) return destinations;
            }
            return null;
        }

        private static Pawn MakePawn(IntVec3 cell, bool caster = false)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                caster ? PawnKindDefOf.Colonist : PawnKindDefOf.Thrumbo, caster ? Faction.OfPlayer : null,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true));
            if (!caster)
            {
                if (pawn.Faction != null) pawn.SetFaction(null);
                pawn.health.AddHediff(unarmoredFixture);
            }
            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish); pawns.Add(pawn);
            if (caster)
            {
                var affinity = ChakraAffinityUtility.Ensure(pawn);
                affinity.initialized = true; affinity.noChakra = false; affinity.primary = (int)ChakraNature.Lightning;
                affinity.innate = new List<int> { 0, 1, 2, 3, 4 }; affinity.acquired.Clear(); affinity.practice.Clear();
                ChakraUtility.Ensure(pawn); ChakraUtility.Comp(pawn).chakra = 10000f;
                if (pawn.drafter != null) pawn.drafter.Drafted = true;
                pawn.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(AbilityId));
            }
            return pawn;
        }

        private static void TestRange(int clickDistance, bool mastered)
        {
            Pawn caster = MakePawn(origin, true);
            if (mastered)
            {
                object chakra = ChakraUtility.Comp(caster);
                var uses = (Dictionary<string, int>)chakra.GetType().GetField("masteryUses", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(chakra);
                uses[AbilityId] = Mathf.CeilToInt(50f / Mathf.Max(.001f, NinjutsuBalance.S.masterySpeed));
                ChakraAffinityUtility.Get(caster).practice[(int)ChakraNature.Lightning] = 500f;
            }
            Pawn endpoint = MakePawn(origin + new IntVec3(clickDistance, 0, 0));
            Pawn beyond = MakePawn(origin + new IntVec3(clickDistance + 2, 0, 0));
            Pawn coneEdge = MakePawn(origin + new IntVec3(8, 0, 5));
            Pawn outsideAngle = MakePawn(origin + new IntVec3(8, 0, 7));
            // Pawn generation can include old scars/injuries; a range test
            // compares added damage rather than assuming perfect health.
            float endpointBefore = Injury(endpoint), beyondBefore = Injury(beyond);
            float edgeBefore = Injury(coneEdge), outsideBefore = Injury(outsideAngle);
            Ability ability = caster.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(AbilityId));
            float range = ability.verb.EffectiveRange;
            float length = LightningArts.FalseDarknessLength(caster, endpoint.Position);
            Check(range >= clickDistance - .001f && Mathf.Abs(length - clickDistance) < .001f,
                $"selectable/click length {clickDistance}", $"effectiveRange={range:0.###}; actualLength={length:0.###}; mastery={MasteryUtility.Value(caster, AbilityId):0.###}");
            float energy = ChakraUtility.Comp(caster).chakra;
            visualDistance = 0f;
            LocalTargetInfo aim = new LocalTargetInfo(endpoint.Position);
            bool activated = ability.Activate(aim, aim);
            for (int tick = 0; tick < 180; tick++) Step();
            Check(activated && ChakraUtility.Comp(caster).chakra < energy && !casting.Busy(caster),
                $"real cast {clickDistance}", $"activated={activated}; chakra={energy:0.##}->{ChakraUtility.Comp(caster).chakra:0.##}; heatArmor={endpoint.GetStatValue(StatDefOf.ArmorRating_Heat):0.###}");
            Check(Injury(endpoint) > endpointBefore && HasParalysis(endpoint), $"endpoint hit {clickDistance}",
                $"injury={endpointBefore:0.###}->{Injury(endpoint):0.###}; paralysis={HasParalysis(endpoint)}");
            Check(Injury(beyond) <= beyondBefore + .001f && !HasParalysis(beyond),
                $"beyond click excluded {clickDistance}",
                $"distance={clickDistance + 2}; injury={beyondBefore:0.###}->{Injury(beyond):0.###}; paralysis={HasParalysis(beyond)}");
            Check(Injury(coneEdge) > edgeBefore && Injury(outsideAngle) <= outsideBefore + .001f &&
                    !HasParalysis(outsideAngle), $"cone angle {clickDistance}",
                $"inside(8,5)={edgeBefore:0.###}->{Injury(coneEdge):0.###}; outside(8,7)={outsideBefore:0.###}->{Injury(outsideAngle):0.###}; outsideParalysis={HasParalysis(outsideAngle)}");
            Check(visualDistance >= length - .5f && visualDistance <= length + .85f,
                $"visual matches damage length {clickDistance}", $"maxScheduledFleckDistance={visualDistance:0.###}; length={length:0.###}; stock spark jitter tolerance=.85");
            Check(Mathf.Abs(LightningArts.FalseDarknessLength(caster, origin + new IntVec3(58, 0, 0)) -
                ability.verb.EffectiveRange) < .001f, $"range clamp {clickDistance}", "out-of-range direct developer target clamps to actual picker range");
        }

        private static void TestConduction(string terrainName)
        {
            Pawn caster = MakePawn(origin, true);
            Pawn victim = MakePawn(origin + new IntVec3(5, 0, 8));
            float before = Injury(victim);
            TerrainDef terrain = DefDatabase<TerrainDef>.GetNamed(terrainName);
            for (int z = 0; z <= 8; z++) map.terrainGrid.SetTerrain(origin + new IntVec3(5, 0, z), terrain);
            LightningArts.Cast(caster, AbilityId, new LocalTargetInfo(origin + new IntVec3(10, 0, 0)));
            Check(Injury(victim) > before && HasParalysis(victim), $"connected {terrainName} conduction",
                $"outside-cone victim at(5,8) injury={before:0.###}->{Injury(victim):0.###}; paralysis={HasParalysis(victim)}");
            for (int z = 0; z <= 8; z++) map.terrainGrid.SetTerrain(origin + new IntVec3(5, 0, z), TerrainDefOf.Soil);
        }

        private static void Step()
        {
            Find.TickManager.DebugSetTicksGame(++simulatedTick);
            casting.MapComponentTick();
            if (typeof(MapComponent_LightningArts).GetField("groundNodes", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(lightning) is IList nodes)
                foreach (LightningGroundNode node in nodes)
                {
                    Vector3 offset = node.position - origin.ToVector3Shifted(); offset.y = 0f;
                    visualDistance = Mathf.Max(visualDistance, offset.magnitude);
                }
            lightning.MapComponentTick(); map.flecks.FleckManagerTick();
            foreach (Pawn pawn in pawns.ToList())
                if (!pawn.Dead && !pawn.Destroyed) pawn.health.HealthTickInterval(1);
        }
        private static float Injury(Pawn pawn) => pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
        private static bool HasParalysis(Pawn pawn) => pawn.health.hediffSet.hediffs.Any(h => h.def.defName == "NS_ElementalParalysis");
        private static void Check(bool success, string name, string detail)
        { if (success) passed++; else failed++; Log.Message($"[LightningRangeTest] {(success ? "PASS" : "FAIL")} {name}: {detail}"); }
        private static void ClearCase()
        {
            foreach (MapComponent component in new MapComponent[] { casting, lightning })
                if (component != null)
                    foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                        if (detachedLists.ContainsKey(field) && field.GetValue(component) is IList list) list.Clear();
            foreach (Pawn pawn in pawns)
            {
                NinjutsuCastFeedback.EndCustom(pawn, false);
                if (pawn.Corpse != null && !pawn.Corpse.Destroyed) pawn.Corpse.Destroy(DestroyMode.Vanish);
                if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
            }
            pawns.Clear();
            if (map != null) foreach (Thing thing in map.listerThings.AllThings.ToList())
                if (!originalThings.Contains(thing) && !thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
        }
    }

    public sealed class MapComponent_LightningRangeAutoTest : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        private bool ran;
        public MapComponent_LightningRangeAutoTest(Map map) : base(map) { }
        public override void MapComponentTick()
        {
            if (ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("lightningrangetest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            ran = true; LightningRangeDiagnostics.Run();
        }
    }
}
