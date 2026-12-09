using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LudeonTK;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    // Opt-in only, in the disposable quicktest profile. This never ticks colony AI or writes a save.
    public static class WindVacuumDiagnostics
    {
        private static Map map;
        private static IntVec3 origin;
        private static int simulatedTick, passed, failed;
        private static readonly List<Pawn> pawns = new List<Pawn>();
        private static readonly HashSet<Thing> originalThings = new HashSet<Thing>();
        private static readonly Dictionary<IntVec3, TerrainDef> originalTerrain = new Dictionary<IntVec3, TerrainDef>();
        private static readonly Dictionary<FieldInfo, Tuple<MapComponent, object>> detachedLists =
            new Dictionary<FieldInfo, Tuple<MapComponent, object>>();
        private static MapComponent_FiveElementCasting casting;
        private static MapComponent_FireWindArts effects;
        private static readonly HediffDef unarmoredFixture = new HediffDef
        {
            defName = "NS_WindVacuumUnarmoredFixture",
            label = "unarmored wind test target",
            hediffClass = typeof(Hediff),
            isBad = false,
            stages = new List<HediffStage>
            {
                new HediffStage
                {
                    statOffsets = new List<StatModifier>
                    {
                        new StatModifier { stat = StatDefOf.ArmorRating_Sharp, value = -10f }
                    }
                }
            }
        };
        // Keep a visible Cut wound on the restrained target. A full-strength hit can
        // sever a small part, and vanilla then removes its Cut hediff entirely.
        private static readonly HediffDef boundDamageFixture = new HediffDef
        {
            defName = "NS_WindVacuumBoundDamageFixture",
            label = "restrained wind damage test target",
            hediffClass = typeof(Hediff),
            isBad = false,
            stages = new List<HediffStage>
            {
                new HediffStage
                {
                    statFactors = new List<StatModifier>
                    {
                        new StatModifier { stat = StatDefOf.IncomingDamageFactor, value = .15f }
                    }
                }
            }
        };

        [DebugAction("Ninjutsu", "Test vacuum cannons and slashing radius", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void Run()
        {
            if (!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase))
            { Log.Warning("[WindVacuumTest] ABORT: requires isolated five-elements-qa quicktest profile."); return; }
            map = Find.CurrentMap;
            if (map == null) return;
            int originalTick = Find.TickManager.TicksGame;
            passed = failed = 0; simulatedTick = originalTick;
            pawns.Clear(); originalTerrain.Clear(); originalThings.Clear(); detachedLists.Clear();
            foreach (Thing thing in map.listerThings.AllThings) originalThings.Add(thing);
            casting = map.GetComponent<MapComponent_FiveElementCasting>();
            effects = map.GetComponent<MapComponent_FireWindArts>();
            Find.TickManager.Pause();
            try
            {
                if (!PrepareArena()) { Check(false, "arena", "no empty disposable 48 by 21 strip"); return; }
                foreach (MapComponent component in new MapComponent[] { casting, effects })
                    foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                        if (typeof(IList).IsAssignableFrom(field.FieldType))
                        {
                            detachedLists[field] = Tuple.Create(component, field.GetValue(component));
                            field.SetValue(component, Activator.CreateInstance(field.FieldType));
                        }
                TestVacuum();
                ClearCase();
                TestSlashing();
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                ClearCase();
                foreach (var entry in detachedLists) entry.Key.SetValue(entry.Value.Item1, entry.Value.Item2);
                foreach (var entry in originalTerrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
                Find.TickManager.DebugSetTicksGame(originalTick);
                Find.TickManager.Pause();
                Log.Message($"[WindVacuumTest] SUMMARY pass={passed} fail={failed}; generated fixtures removed; original tick restored; save not written.");
            }
        }

        private static bool PrepareArena()
        {
            for (int z = 18; z < map.Size.z - 18; z += 8)
                for (int x = 8; x < map.Size.x - 50; x += 8)
                {
                    List<IntVec3> cells = new List<IntVec3>();
                    for (int dx = 0; dx < 48; dx++)
                        for (int dz = -10; dz <= 10; dz++) cells.Add(new IntVec3(x + dx, 0, z + dz));
                    if (cells.Any(c => c.GetThingList(map).Any(t => t is Pawn || t is Corpse ||
                        t is Building && !(t is Mineable)))) continue;
                    foreach (IntVec3 cell in cells)
                    {
                        originalTerrain[cell] = cell.GetTerrain(map);
                        foreach (Thing thing in cell.GetThingList(map).ToList())
                            if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
                        map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                    }
                    origin = new IntVec3(x + 3, 0, z);
                    Log.Message("[WindVacuumTest] Prepared disposable arena; colony pawns/buildings were not touched.");
                    return true;
                }
            return false;
        }

        private static Pawn MakePawn(IntVec3 cell, bool caster = false, bool hostile = false)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(caster ? PawnKindDefOf.Colonist : PawnKindDefOf.Thrumbo,
                caster ? Faction.OfPlayer : hostile ? Faction.OfAncientsHostile : null,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true,
                fixedBiologicalAge: caster ? (float?)null : 20f));
            if (!caster && !hostile && pawn.Faction != null) pawn.SetFaction(null);
            // Wild animal pawn kinds may discard the requested faction during generation.
            // Set the intended hostile fixture faction explicitly rather than altering combat filtering.
            if (hostile && pawn.Faction != Faction.OfAncientsHostile) pawn.SetFaction(Faction.OfAncientsHostile);
            // Only disposable generated targets receive this runtime-only status. Keep Thrumbo
            // health while preventing random natural armor blocks from hiding a real skill hit.
            if (!caster) pawn.health.AddHediff(unarmoredFixture);
            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish);
            pawns.Add(pawn);
            if (caster)
            {
                var affinity = ChakraAffinityUtility.Ensure(pawn);
                affinity.initialized = true; affinity.noChakra = false; affinity.primary = (int)ChakraNature.Wind;
                affinity.innate = new List<int> { 0, 1, 2, 3, 4 }; affinity.acquired.Clear();
                ChakraUtility.Ensure(pawn); ChakraUtility.Comp(pawn).chakra = 10000f;
                if (pawn.drafter != null) pawn.drafter.Drafted = true;
            }
            return pawn;
        }

        private static Ability Give(Pawn caster, string name)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamed(name);
            caster.abilities.GainAbility(def);
            return caster.abilities.GetAbility(def);
        }

        private static Thing Stack(ThingDef def, int count, IntVec3 cell, bool forbidden)
        {
            Thing thing = ThingMaker.MakeThing(def);
            thing.stackCount = count;
            GenSpawn.Spawn(thing, cell, map, WipeMode.Vanish);
            thing.SetForbidden(forbidden);
            return thing;
        }

        private static void TestVacuum()
        {
            Pawn caster = MakePawn(origin, true);
            Pawn middle = MakePawn(origin + new IntVec3(14, 0, 0));
            Pawn side = MakePawn(origin + new IntVec3(14, 0, 3));
            float before = Injury(middle), sideBefore = Injury(side);
            Thing chunk = Stack(DefDatabase<ThingDef>.GetNamed("ChunkGranite"), 1,
                origin + new IntVec3(18, 0, 0), false);
            int chunkHP = chunk.HitPoints;
            Thing wall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog);
            GenSpawn.Spawn(wall, origin + new IntVec3(24, 0, 0), map);
            int wallHP = wall.HitPoints;
            Ability ability = Give(caster, "NS_VacuumBullets");
            LocalTargetInfo aim = new LocalTargetInfo(origin + new IntVec3(38, 0, 0));
            bool activated = ability.Activate(aim, aim);
            int maximum = 0; bool scatterValid = true;
            for (int tick = 0; tick < 160; tick++)
            {
                Step(); List<object> active = ActiveWaves();
                maximum = Math.Max(maximum, active.Count);
                foreach (object missile in active)
                {
                    IntVec3 landing = (IntVec3)missile.GetType().GetField("target").GetValue(missile);
                    scatterValid &= landing.DistanceTo(aim.Cell) <= 2.01f;
                }
                if (active.Count > 0) break;
            }
            Check(activated && maximum == 6 && scatterValid, "six scattered air cannons", $"activated={activated}; count={maximum}; valid={scatterValid}");
            // Deterministic center lane isolates damage/collision from random aim spread.
            IList missiles = (IList)typeof(MapComponent_FireWindArts).GetField("missiles", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(effects);
            missiles.Clear();
            missiles.Add(new FireWindMissile { caster = caster, ability = "NS_VacuumBullets",
                target = aim.Cell, origin = caster.DrawPos, volley = simulatedTick });
            for (int tick = 0; tick < 100; tick++) Step();
            Check(middle.Dead || Injury(middle) > before, "straight-line target cut", $"dead={middle.Dead}; injury={Injury(middle)}");
            Check(!side.Dead && Injury(side) <= sideBefore + .001f, "off-axis target excluded", $"injury={Injury(side)}");
            Check(chunk.Destroyed || chunk.HitPoints < chunkHP, "rock chunk cut", $"destroyed={chunk.Destroyed}");
            Check(wall.Destroyed || wall.HitPoints < wallHP, "wall damaged", $"destroyed={wall.Destroyed}");
            Check(FireWindArts.VacuumRadius(1f) == .5f && FireWindArts.VacuumRadius(40f) == .5f,
                "one-cell width remains fixed", "half-width=.5");
        }

        private static void TestSlashing()
        {
            Pawn caster = MakePawn(origin, true);
            Pawn inside = MakePawn(origin + new IntVec3(5, 0, 2), hostile: true);
            Pawn outside = MakePawn(origin + new IntVec3(7, 0, 0), hostile: true);
            float insideBefore = Injury(inside), outsideBefore = Injury(outside);
            Ability ability = Give(caster, "NS_SlashingDance");
            LocalTargetInfo target = new LocalTargetInfo(caster);
            float energy = ChakraUtility.Comp(caster).chakra;
            Log.Message($"[WindVacuumTest] Slashing target armor: kind={inside.kindDef.defName}; insideSharp={inside.GetStatValue(StatDefOf.ArmorRating_Sharp):0.###}; outsideSharp={outside.GetStatValue(StatDefOf.ArmorRating_Sharp):0.###}; apparel={inside.apparel?.WornApparelCount ?? 0}/{outside.apparel?.WornApparelCount ?? 0}.");
            Log.Message($"[WindVacuumTest] Slashing fixture: casterFaction={caster.Faction?.def.defName ?? "null"}; insideFaction={inside.Faction?.def.defName ?? "null"}; outsideFaction={outside.Faction?.def.defName ?? "null"}; insideHostile={inside.HostileTo(caster)}; outsideHostile={outside.HostileTo(caster)}; allowed={ChakraAffinityUtility.Allowed(caster, "NS_SlashingDance", out string denied)}; denied={denied ?? "none"}; charge={MasteryUtility.ActualChargeSeconds(caster, "NS_SlashingDance"):0.###}s; radiusFactor={MasteryUtility.RangeFactor(caster, "NS_SlashingDance"):0.###}; insideLOS={GenSight.LineOfSight(caster.Position, inside.Position, map)}.");
            bool activated = ability.Activate(target, target);
            bool queued = casting.Busy(caster);
            for (int tick = 0; tick < 110; tick++) Step();
            Check(activated && Injury(inside) > insideBefore, "slashing reaches 5.4 cells", $"activated={activated}; queued={queued}; pendingAfter={casting.Busy(caster)}; chakra {energy:0.##}->{ChakraUtility.Comp(caster).chakra:0.##}; injured {insideBefore:0.##}->{Injury(inside):0.##}; insideHostile={inside.HostileTo(caster)}; castInterrupted={NinjutsuCastState.Interrupted(caster)}");
            Check(Injury(outside) <= outsideBefore + .001f, "slashing excludes seven cells", $"injury {outsideBefore:0.##}->{Injury(outside):0.##}");
        }

        private static List<object> ActiveWaves()
        {
            foreach (FieldInfo field in effects.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                if (field.Name.IndexOf("vacuum", StringComparison.OrdinalIgnoreCase) >= 0 && field.GetValue(effects) is IList list)
                    return list.Cast<object>().ToList();
            FieldInfo missileField = effects.GetType().GetField("missiles", BindingFlags.Instance | BindingFlags.NonPublic);
            if (!(missileField?.GetValue(effects) is IList missiles)) return new List<object>();
            return missiles.Cast<object>().Where(o => o.GetType().GetField("ability")?.GetValue(o) as string == "NS_VacuumBullets").ToList();
        }
        private static float ReadFloat(object item, params string[] names)
        {
            foreach (string name in names)
            {
                FieldInfo field = item.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null) return Convert.ToSingle(field.GetValue(item));
                PropertyInfo property = item.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (property != null) return Convert.ToSingle(property.GetValue(item, null));
            }
            return -1f;
        }
        private static void Step()
        {
            Find.TickManager.DebugSetTicksGame(++simulatedTick);
            casting.MapComponentTick(); effects.MapComponentTick(); map.flecks.FleckManagerTick();
            foreach (Pawn pawn in pawns.ToList())
                if (!pawn.Dead && !pawn.Destroyed) pawn.health.HealthTickInterval(1);
        }
        private static float Injury(Pawn pawn) => pawn?.health?.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity) ?? 0f;
        private static float CutInjury(Pawn pawn) => pawn?.health?.hediffSet.hediffs.OfType<Hediff_Injury>()
            .Where(h => h.def.defName == "Cut").Sum(h => h.Severity) ?? 0f;
        private static bool WasHit(object wave, int id) => HitCount(wave, id) > 0;
        private static int HitCount(object wave, int id)
        {
            if (wave == null) return 0;
            FieldInfo field = wave.GetType().GetField("hit", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return field?.GetValue(wave) is IList ids ? ids.Cast<object>().Count(value => Convert.ToInt32(value) == id) : 0;
        }
        private static void Check(bool success, string name, string detail)
        {
            if (success) passed++; else failed++;
            Log.Message($"[WindVacuumTest] {(success ? "PASS" : "FAIL")} {name}: {detail}");
        }
        private static void ClearCase()
        {
            foreach (MapComponent component in new MapComponent[] { casting, effects })
                if (component != null)
                    foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                        if (field.GetValue(component) is IList list) list.Clear();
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

    public sealed class MapComponent_WindVacuumAutoTest : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        private bool ran;
        public MapComponent_WindVacuumAutoTest(Map map) : base(map) { }
        public override void MapComponentTick()
        {
            if (ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("windvacuumtest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            ran = true;
            WindVacuumDiagnostics.Run();
        }
    }
}
