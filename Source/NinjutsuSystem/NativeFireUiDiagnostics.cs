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
    // Opt-in, disposable quicktest only. No colony AI is stepped and no save is written.
    // OnGUI is deliberately NOT called here: the retained caster is for real mouse/GUI testing.
    public static class NativeFireUiDiagnostics
    {
        private static Map map;
        private static IntVec3 origin;
        private static CellRect arena;
        private static int tick, passed, failed;
        private static readonly List<Pawn> pawns = new List<Pawn>();
        private static readonly HashSet<Thing> originalThings = new HashSet<Thing>();
        private static readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();
        private static readonly List<Tuple<Thing, IntVec3, Rot4>> displaced = new List<Tuple<Thing, IntVec3, Rot4>>();
        private static readonly Dictionary<FieldInfo, Tuple<MapComponent, object>> detached =
            new Dictionary<FieldInfo, Tuple<MapComponent, object>>();
        private static MapComponent_NinjutsuEffects oldEffects;
        private static MapComponent_FireWindArts newEffects;
        private static MapComponent_FiveElementCasting casting;
        private static readonly MethodInfo FireTick = typeof(Fire).GetMethod("TickInterval", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo ProjectileTick = typeof(Projectile).GetMethod("TickInterval", BindingFlags.Instance | BindingFlags.NonPublic);

        private static bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            NinjutsuSystem.NinjaLaunchArguments216.Passed("nativefireuitest") &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith(
                "/five-elements-qa", StringComparison.OrdinalIgnoreCase);

        [DebugAction("Ninjutsu", "Test native fire and taijutsu targeting", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void Run()
        {
            if (!Permitted)
            { Log.Warning("[NativeFireUiTest] ABORT: requires -quicktest -nativefireuitest and isolated /five-elements-qa profile."); return; }
            map = Find.CurrentMap;
            if (map == null) return;
            int originalTick = Find.TickManager.TicksGame;
            WeatherDef originalWeather = map.weatherManager.curWeather;
            passed = failed = 0; tick = originalTick;
            pawns.Clear(); originalThings.Clear(); terrain.Clear(); displaced.Clear(); detached.Clear();
            foreach (Thing thing in map.listerThings.AllThings) originalThings.Add(thing);
            oldEffects = map.GetComponent<MapComponent_NinjutsuEffects>();
            newEffects = map.GetComponent<MapComponent_FireWindArts>();
            casting = map.GetComponent<MapComponent_FiveElementCasting>();
            Find.TickManager.Pause();
            bool prepared = false;
            try
            {
                prepared = PrepareArena();
                if (!prepared) { Check(false, "arena", "no unoccupied 44 by 35 area"); return; }
                DetachEffectLists();
                map.weatherManager.TransitionTo(WeatherDefOf.Clear);
                Rand.PushState(197304);
                try
                {
                    TestTaijutsuTargeting(); ClearCase();
                    foreach (string name in new[] { "NS_GreatFireAnnihilation", "NS_GreatFireDestruction", "NS_GreatFireball", "NS_PhoenixFire" })
                    { TestNativeFire(name); ClearCase(); }
                }
                finally { Rand.PopState(); }
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                ClearCase();
                foreach (var entry in detached) entry.Key.SetValue(entry.Value.Item1, entry.Value.Item2);
                RestoreArena();
                if (originalWeather != null) map.weatherManager.TransitionTo(originalWeather);
                Find.TickManager.DebugSetTicksGame(originalTick);
                Find.TickManager.Pause();
                Log.Message($"[NativeFireUiTest] SUMMARY pass={passed} fail={failed}; temporary fire fixtures cleaned; original tick restored; save not written.");
            }
            if (prepared) CreateMouseFixture();
        }

        private static bool PrepareArena()
        {
            // Retain wild animals and natural rocks temporarily, but keep actors, structures and existing fires safe.
            List<CellRect> protectedAreas = map.listerThings.AllThings
                .Where(t => t.Spawned && (t is Pawn pawn && !(pawn.Faction == null && pawn.RaceProps.Animal) ||
                    t is Corpse || t is Building && !(t is Mineable) || t is Fire))
                .Select(t => t.OccupiedRect()).ToList();
            for (int z = 22; z < map.Size.z - 22; z++)
                for (int x = 10; x < map.Size.x - 48; x++)
                {
                    CellRect candidate = new CellRect(x, z - 17, 44, 35);
                    if (protectedAreas.Any(p => p.minX <= candidate.maxX && p.maxX >= candidate.minX &&
                        p.minZ <= candidate.maxZ && p.maxZ >= candidate.minZ)) continue;
                    arena = candidate; origin = new IntVec3(x + 6, 0, z);
                    foreach (IntVec3 cell in arena)
                    {
                        terrain[cell] = cell.GetTerrain(map);
                        foreach (Thing thing in cell.GetThingList(map).ToList())
                        {
                            displaced.Add(Tuple.Create(thing, thing.Position, thing.Rotation));
                            thing.DeSpawn(DestroyMode.Vanish);
                        }
                        map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                    }
                    Check(true, "arena", $"origin={origin}; original objects temporarily despawned and retained={displaced.Count}");
                    return true;
                }
            return false;
        }

        private static void DetachEffectLists()
        {
            foreach (MapComponent component in Components())
                foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                    if (typeof(IList).IsAssignableFrom(field.FieldType))
                    {
                        detached[field] = Tuple.Create(component, field.GetValue(component));
                        field.SetValue(component, Activator.CreateInstance(field.FieldType));
                    }
        }
        private static IEnumerable<MapComponent> Components()
        { yield return oldEffects; yield return newEffects; yield return casting; }

        private static Pawn Caster(IntVec3 cell)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                forceNoIdeo: true, forceNoGear: true, allowAddictions: false, forbidAnyTitle: true));
            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish); pawns.Add(pawn);
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = false;
            affinity.primary = (int)ChakraNature.Fire;
            affinity.innate = new List<int> { 0, 1, 2, 3, 4 }; affinity.acquired.Clear();
            ChakraUtility.Ensure(pawn); ChakraUtility.Comp(pawn).chakra = 10000f;
            if (pawn.drafter != null) pawn.drafter.Drafted = true;
            return pawn;
        }
        private static Pawn Target(IntVec3 cell)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Thrumbo,
                null, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                forceNoGear: true, forceNoIdeo: true, allowAddictions: false));
            if (pawn.Faction != null) pawn.SetFaction(null);
            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish); pawns.Add(pawn); return pawn;
        }
        private static Ability Give(Pawn caster, string name)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamed(name);
            caster.abilities.GainAbility(def); return caster.abilities.GetAbility(def);
        }
        private static Hediff Gate(Pawn pawn, int count)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamed("NS_EightGatesActive");
            Hediff gate = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (gate == null) { gate = HediffMaker.MakeHediff(def, pawn); gate.Severity = count; pawn.health.AddHediff(gate); }
            else gate.Severity = count;
            EightGatesVisualUtility.Sync(pawn, count); return gate;
        }

        private static void TestTaijutsuTargeting()
        {
            Pawn caster = Caster(origin), target = Target(origin + new IntVec3(8, 0, 0));
            Gate(caster, 8);
            foreach (string name in new[] { "SC_Asakujaku", "SC_Hirudora", "SC_Sekizo", "SC_NightGuy" })
            {
                try
                {
                    Ability ability = Give(caster, name);
                    Verb_CastAbility verb = ability.verb as Verb_CastAbility;
                    bool correct = ability.GetType() == typeof(Ability) && verb?.GetType() == typeof(Verb_CastAbility);
                    Check(correct, name + " actual instance types", $"ability={ability.GetType().FullName}; verb={verb?.GetType().FullName}; def={ability.def.abilityClass.FullName}/{ability.def.verbProperties.verbClass.FullName}");
                    bool disabled = ability.GizmoDisabled(out string reason);
                    Check(!disabled, name + " enabled at gate 8", $"disabled={disabled}; reason={reason ?? "none"}");
                    LocalTargetInfo aim = name == "SC_Sekizo" ? new LocalTargetInfo(target) : new LocalTargetInfo(target.Position);
                    bool applicable = verb.IsApplicableTo(aim, false);
                    // This is the actual targeting-highlight method called by TargeterUpdate.
                    // Graphics drawing is legal here; IMGUI/OnGUI is not invoked from ticks.
                    verb.DrawHighlight(aim);
                    Check(applicable, name + " IsApplicableTo/DrawHighlight", $"applicable={applicable}; no targeting exception; OnGUI reserved for real UI");
                }
                catch (Exception error) { Check(false, name + " targeting exception", error.ToString()); }
            }
        }

        private static void TestNativeFire(string name)
        {
            Pawn caster = Caster(origin);
            IntVec3 impact = origin + new IntVec3(name == "NS_GreatFireball" ? 8 : 16, 0, 0);
            float fuelRadius = name == "NS_GreatFireDestruction" ? 10.5f : name == "NS_GreatFireAnnihilation" ? 10f : 4.5f;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(impact, fuelRadius, true).Where(c => c.InBounds(map) && arena.Contains(c)))
                SpawnWood(cell);
            if (name == "NS_GreatFireAnnihilation")
                for (int dx = 4; dx < 16; dx++) SpawnWood(origin + new IntVec3(dx, 0, 0));
            Ability ability = Give(caster, name);
            bool activated = ability.Activate(new LocalTargetInfo(impact), new LocalTargetInfo(impact));
            Check(activated, name + " actual Ability.Activate", $"activated={activated}; target={impact}");
            for (int i = 0; i < 480; i++) StepCast();
            List<Fire> fires = NewFires();
            Check(fires.Count > 0 && fires.All(f => f.def == ThingDefOf.Fire && f.GetType() == typeof(Fire)),
                name + " native persistent ground fire", $"native fires={fires.Count}; rain={map.weatherManager.RainRate:0.###}");
            Check(!map.listerThings.AllThings.Any(t => !originalThings.Contains(t) && t is NinjutsuGroundFire),
                name + " no custom ground fire", "no NinjutsuGroundFire or derived FireWindGroundFlame spawned");
            if (fires.Count == 0 || name != "NS_GreatFireDestruction") return;
            // The remaining trial runs only actual Fire objects produced by this cast.
            // Remove the other seeds and replenish native fuel to separate lingering fire
            // damage from the spell's initial impact, then let vanilla Fire own the entire lifecycle.
            Fire woodFire = fires[0];
            Fire treeFire = fires.Skip(1).OrderByDescending(f => f.Position.DistanceToSquared(woodFire.Position)).FirstOrDefault();
            HashSet<Fire> seeds = new HashSet<Fire> { woodFire };
            if (treeFire != null) seeds.Add(treeFire);
            foreach (Fire fire in fires.Where(f => !seeds.Contains(f))) fire.Destroy(DestroyMode.Vanish);
            ClearEffectLists();
            foreach (Projectile projectile in map.listerThings.AllThings.OfType<Projectile>().Where(p => !originalThings.Contains(p)).ToList()) projectile.Destroy(DestroyMode.Vanish);
            foreach (Fire seed in seeds)
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(seed.Position, 3.5f, true).Where(c => c.InBounds(map) && arena.Contains(c)))
                    SpawnWood(cell);
            RemoveFuelAt(woodFire.Position);
            Thing wood = SpawnWood(woodFire.Position);
            Plant tree = null;
            if (treeFire != null)
            {
                RemoveFuelAt(treeFire.Position);
                ThingDef treeDef = DefDatabase<ThingDef>.GetNamedSilentFail("Plant_TreeOak") ??
                    DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d => d.category == ThingCategory.Plant && d.plant?.IsTree == true);
                if (treeDef != null)
                { tree = (Plant)ThingMaker.MakeThing(treeDef); tree.Growth = 1f; GenSpawn.Spawn(tree, treeFire.Position, map); }
            }
            int woodHp = wood.HitPoints, treeHp = tree?.HitPoints ?? 0;
            HashSet<int> initialFireIds = new HashSet<int>(seeds.Select(f => f.thingIDNumber));
            bool spread = false; int actualTicks = 0;
            for (int interval = 0; interval < 40; interval++)
            {
                Find.TickManager.DebugSetTicksGame(tick += 150); actualTicks += 150;
                // A 150-tick interval is vanilla's own complex-calculation cadence.
                // No private Fire method, damage worker or spread method is called directly.
                foreach (Fire fire in NewFires().Take(16).ToList())
                    if (fire.Spawned && !fire.Destroyed) FireTick.Invoke(fire, new object[] { 150 });
                foreach (Projectile spark in map.listerThings.AllThings.OfType<Projectile>().Where(p => !originalThings.Contains(p)).ToList())
                    if (spark.Spawned && !spark.Destroyed) ProjectileTick.Invoke(spark, new object[] { 150 });
                spread |= NewFires().Any(f => !initialFireIds.Contains(f.thingIDNumber));
                for (int i = 0; i < 150; i++) map.flecks.FleckManagerTick();
                bool woodBurned = wood.Destroyed || wood.HitPoints < woodHp;
                bool treeBurned = tree != null && (tree.Destroyed || tree.HitPoints < treeHp);
                if (spread && woodBurned && treeBurned) break;
            }
            Check(wood.Destroyed || wood.HitPoints < woodHp, name + " Fire.TickInterval burns wood",
                $"hp={woodHp}->{(wood.Destroyed ? 0 : wood.HitPoints)}; destroyed={wood.Destroyed}; actual fire ticks={actualTicks}");
            Check(tree != null && (tree.Destroyed || tree.HitPoints < treeHp), name + " Fire.TickInterval burns tree",
                $"tree={tree?.def.defName ?? "missing second native seed"}; hp={treeHp}->{(tree == null || tree.Destroyed ? 0 : tree.HitPoints)}");
            Check(spread, name + " native fire spread", $"new Fire IDs beyond cast seeds={NewFires().Count(f => !initialFireIds.Contains(f.thingIDNumber))}; actual fire ticks={actualTicks}");
        }

        private static Thing SpawnWood(IntVec3 cell)
        {
            Thing existing = cell.GetThingList(map).FirstOrDefault(t => t.def == ThingDefOf.WoodLog && !originalThings.Contains(t));
            if (existing != null) return existing;
            Thing wood = ThingMaker.MakeThing(ThingDefOf.WoodLog); wood.stackCount = 75;
            GenSpawn.Spawn(wood, cell, map, WipeMode.Vanish); return wood;
        }
        private static void RemoveFuelAt(IntVec3 cell)
        {
            foreach (Thing thing in cell.GetThingList(map).Where(t => !(t is Fire) &&
                !originalThings.Contains(t) && (t is Plant || t.def == ThingDefOf.WoodLog)).ToList()) thing.Destroy(DestroyMode.Vanish);
        }
        private static List<Fire> NewFires() => map.listerThings.ThingsOfDef(ThingDefOf.Fire)
            .OfType<Fire>().Where(f => !originalThings.Contains(f)).ToList();
        private static void StepCast()
        {
            Find.TickManager.DebugSetTicksGame(++tick);
            casting.MapComponentTick(); oldEffects.MapComponentTick(); newEffects.MapComponentTick();
            foreach (Projectile projectile in map.listerThings.AllThings.OfType<Projectile>().Where(p => !originalThings.Contains(p)).ToList())
                if (projectile.Spawned && !projectile.Destroyed) ProjectileTick.Invoke(projectile, new object[] { 1 });
            map.flecks.FleckManagerTick();
        }
        private static void ClearEffectLists()
        {
            foreach (MapComponent component in Components())
                if (component != null)
                    foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                        if (field.GetValue(component) is IList list && detached.ContainsKey(field)) list.Clear();
        }
        private static void ClearCase()
        {
            ClearEffectLists();
            foreach (Pawn pawn in pawns)
            {
                NinjutsuCastFeedback.EndCustom(pawn, false);
                if (pawn.Corpse != null && !pawn.Corpse.Destroyed) pawn.Corpse.Destroy(DestroyMode.Vanish);
                if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
            }
            pawns.Clear();
            if (map != null)
                foreach (Thing thing in map.listerThings.AllThings.ToList())
                    if (!originalThings.Contains(thing) && !thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
        }
        private static void RestoreArena()
        {
            foreach (var entry in terrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
            foreach (var entry in displaced)
                if (!entry.Item1.Destroyed && !entry.Item1.Spawned)
                    GenSpawn.Spawn(entry.Item1, entry.Item2, map, entry.Item3, WipeMode.Vanish);
        }
        private static void CreateMouseFixture()
        {
            IntVec3 cell = CellFinder.StandableCellNear(origin, map, 5f);
            Pawn caster = Caster(cell);
            caster.Name = new NameTriple("原版火焰UI测试", "七门测试", "朝孔雀");
            Gate(caster, 7);
            foreach (string name in new[] { "SC_Asakujaku", "SC_Hirudora", "SC_Sekizo", "SC_NightGuy" })
            {
                Ability ability = Give(caster, name);
                bool disabled = ability.GizmoDisabled(out string reason);
                Log.Message($"[NativeFireUiTest] MOUSE FIXTURE {name}: pawn={caster.thingIDNumber}; position={cell}; gate=7; enabled={!disabled}; reason={reason ?? "none"}; verb={ability.verb.GetType().FullName}");
            }
            IntVec3 targetCell = CellFinder.StandableCellNear(cell + new IntVec3(8, 0, 0), map, 3f);
            Pawn target = Target(targetCell);
            Log.Message($"[NativeFireUiTest] MOUSE READY caster={caster.LabelShort}/{caster.thingIDNumber} at {cell}; neutral target={target.thingIDNumber} at {targetCell}; select 朝孔雀 then hover/click target for real OnGUI verification. Neither fixture is saved.");
            Find.Selector.ClearSelection(); Find.Selector.Select(caster, false, false);
            Find.CameraDriver.JumpToCurrentMapLoc(cell);
            Find.TickManager.Pause();
        }
        private static void Check(bool ok, string name, string detail)
        { if (ok) passed++; else failed++; Log.Message($"[NativeFireUiTest] {(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    }

    public sealed class MapComponent_NativeFireUiAutoTest : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        private bool ran;
        public MapComponent_NativeFireUiAutoTest(Map map) : base(map) { }
        public override void MapComponentTick()
        {
            if (ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("nativefireuitest") ||
                !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith(
                    "/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            ran = true; NativeFireUiDiagnostics.Run();
        }
    }
}
