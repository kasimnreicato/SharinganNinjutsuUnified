using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Disposable fixtures for the concrete Chibaku container lifetime regression.
    public sealed class MapComponent_ReleaseCombatDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed;
        private readonly List<Pawn> fixtures = new List<Pawn>();
        private readonly List<ThingWithComps> cores = new List<ThingWithComps>();
        private readonly List<Thing> materials = new List<Thing>();
        private readonly Dictionary<Thing, IntVec3> displaced = new Dictionary<Thing, IntVec3>();
        private readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();
        private IntVec3 origin;
        private static readonly Type CoreType = AccessTools.TypeByName("SharinganCybernetics.CompChibakuCore");

        public MapComponent_ReleaseCombatDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            (NinjutsuSystem.NinjaLaunchArguments216.Passed("release-readiness-test") || NinjutsuSystem.NinjaLaunchArguments216.Passed("chibaku-animation-test")) &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase);

        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if (ran || !Permitted || Find.CurrentMap != map || Find.TickManager == null) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 10f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true;
            int oldTick = Find.TickManager.TicksGame;
            Find.TickManager.Pause();
            Log.Message("[ReleaseReadinessCombat] BEGIN isolated Chibaku capture/container lifetime fixtures.");
            try
            {
                Check(typeof(MapComponent_EarthWaterArts).IsDefined(typeof(StaticConstructorOnStartup), false) &&
                    typeof(MapComponent_LightningArts).IsDefined(typeof(StaticConstructorOnStartup), false) &&
                    typeof(WeatherEvent_NinjutsuLightning).IsDefined(typeof(StaticConstructorOnStartup), false),
                    "combat material initialization runs on startup thread");
                if (!PrepareArena()) { Check(false, "fixture arena available"); return; }
                TestFormationLifetime(); ClearFixtures();
                TestUprootingAndCollapse(); ClearFixtures();
                TestDestroyedCore(); ClearFixtures();
                TestExplicitRelease(); ClearFixtures();
                TestDespawnAndSaving(); ClearFixtures();
                if (!NinjutsuSystem.NinjaLaunchArguments216.Passed("chibaku-animation-test")) {
                TestKamuiEvolution(); ClearFixtures();
                TestKamuiRemoval("SC_EternalMangekyoHediff", "SharinganCybernetics.HediffComp_MangekyoTechnique"); ClearFixtures();
                TestKamuiRemoval("SC_RinneganHediff", "SharinganCybernetics.HediffComp_Rinnegan"); ClearFixtures();
                TestKamuiCloneOwnership(); ClearFixtures();
                }
            }
            catch (Exception error) { Check(false, "unexpected exception: " + error); }
            finally
            {
                ClearFixtures();
                foreach (var entry in terrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
                foreach (var entry in displaced)
                    if (!entry.Key.Destroyed && !entry.Key.Spawned) GenSpawn.Spawn(entry.Key, entry.Value, map, WipeMode.Vanish);
                Find.TickManager.DebugSetTicksGame(oldTick); Find.TickManager.Pause();
                Find.ColonistBar?.MarkColonistsDirty();
                Log.Message($"[ReleaseReadinessCombat] SUMMARY pass={passed} fail={failed}; fixtures/terrain/ticks restored; no user save writes.");
            }
        }

        private bool PrepareArena()
        {
            foreach (IntVec3 candidate in GenRadial.RadialCellsAround(map.Center, 75f, true))
            {
                List<IntVec3> cells = GenRadial.RadialCellsAround(candidate, 11f, true).ToList();
                if (cells.Any(c => !c.InBounds(map) || c.GetThingList(map).Any(t => t is Pawn || t is Corpse || t is Fire ||
                    t is Building && !(t is Mineable)))) continue;
                origin = candidate;
                foreach (IntVec3 cell in cells)
                {
                    terrain[cell] = cell.GetTerrain(map); map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                    foreach (Thing thing in cell.GetThingList(map).ToList())
                        if (thing.Spawned && !(thing is Mote)) { displaced[thing] = cell; thing.DeSpawn(DestroyMode.Vanish); }
                }
                return true;
            }
            return false;
        }

        private Pawn NewPawn(Faction faction, IntVec3 cell)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, faction,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true, forceNoGear: true,
                allowAddictions: false, forbidAnyTitle: true, mustBeCapableOfViolence: true));
            fixtures.Add(pawn);
            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish);
            return pawn;
        }

        private Tuple<ThingWithComps, ThingComp, Pawn> Capture()
        {
            if (CoreType == null) throw new InvalidOperationException("Chibaku core component not found.");
            Faction hostile = Find.FactionManager.AllFactions.First(f => f != Faction.OfPlayer && f.HostileTo(Faction.OfPlayer));
            Pawn caster = NewPawn(Faction.OfPlayer, origin + new IntVec3(-5, 0, 0));
            Pawn captive = NewPawn(hostile, origin + IntVec3.East);
            var core = (ThingWithComps)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SC_ChibakuCore"));
            cores.Add(core); GenSpawn.Spawn(core, origin, map, WipeMode.Vanish);
            ThingComp comp = core.AllComps.First(c => CoreType.IsInstanceOfType(c));
            AccessTools.Method(CoreType, "Initialize", new[] { typeof(Pawn), typeof(float) }).Invoke(comp, new object[] { caster, 10f });
            AccessTools.Field(CoreType, "bornTick").SetValue(comp, Find.TickManager.TicksGame - 601);
            for (int i = 0; i < 20 && captive.Spawned; i++)
            {
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1);
                comp.CompTick();
            }
            if (captive.Spawned || !Sealed(comp).Contains(captive))
                throw new InvalidOperationException("Production CompTick did not seal the fixture pawn.");
            return Tuple.Create(core, comp, captive);
        }
        private static List<Pawn> Sealed(ThingComp comp) => (List<Pawn>)AccessTools.Field(CoreType, "sealedPawns").GetValue(comp);

        private void TestFormationLifetime()
        {
            Pawn source = NewPawn(Faction.OfPlayer, origin + new IntVec3(-5, 0, 0));
            var core = (ThingWithComps)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SC_ChibakuCore"));
            cores.Add(core); GenSpawn.Spawn(core, origin, map, WipeMode.Vanish);
            ThingComp comp = core.AllComps.First(c => CoreType.IsInstanceOfType(c));
            Thing steel = ThingMaker.MakeThing(ThingDefOf.Steel); steel.stackCount = 7; materials.Add(steel);
            IntVec3 initial = origin + new IntVec3(6, 0, 0); GenSpawn.Spawn(steel, initial, map, WipeMode.Vanish);
            AccessTools.Method(CoreType, "Launch").Invoke(comp, new object[] { source, 10f });
            int launched = Find.TickManager.TicksGame;
            for (int i = 0; i < 20; i++) { Find.TickManager.DebugSetTicksGame(launched + i); comp.CompTick(); }
            Check(steel.Spawned && steel.Position == initial, "flying black sphere does not attract material before arrival");
            while (!core.IsHashIntervalTick(20)) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1);
            AccessTools.Field(CoreType, "bornTick").SetValue(comp, Find.TickManager.TicksGame - 100);
            comp.CompTick();
            Check(steel.Spawned && steel.Position.DistanceTo(origin) < initial.DistanceTo(origin), "arrived core pulls material during formation");
            steel.DeSpawn(); GenSpawn.Spawn(steel, initial, map, WipeMode.Vanish);
            AccessTools.Field(CoreType, "bornTick").SetValue(comp, Find.TickManager.TicksGame - 1200);
            comp.CompTick();
            Check(steel.Spawned && steel.Position == initial && steel.stackCount == 7, "fully formed sphere stops pulling or consuming new material");
            var captured = Capture();
            AccessTools.Field(CoreType, "bornTick").SetValue(captured.Item2, Find.TickManager.TicksGame - 1200);
            for (int i = 0; i < 40; i++) { Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1); captured.Item2.CompTick(); }
            Check(!captured.Item3.Spawned && Sealed(captured.Item2).Contains(captured.Item3), "formation end retains already sealed pawn");
            Type visuals = AccessTools.TypeByName("SharinganCybernetics.ChibakuVisuals");
            var diameter = AccessTools.Method(visuals, "Diameter");
            float start = (float)diameter.Invoke(null, new object[] { 0, 32f });
            float completed = (float)diameter.Invoke(null, new object[] { 1200, 32f });
            float later = (float)diameter.Invoke(null, new object[] { 2400, 32f });
            Check(completed > 20f && completed == later && start < 1f, "rock sphere grows from seed to large stable final size");
        }

        private void TestDestroyedCore()
        {
            var fixture = Capture();
            fixture.Item1.Destroy(DestroyMode.KillFinalize);
            Check(fixture.Item3.Spawned && fixture.Item3.Map == map && !fixture.Item3.Destroyed && Sealed(fixture.Item2).Count == 0,
                "destroyed core releases its actual sealed pawn");
        }

        private void TestExplicitRelease()
        {
            var fixture = Capture();
            AccessTools.Method(CoreType, "ReleaseAndDestroy").Invoke(fixture.Item2, null);
            for (int i = 0; i < 200 && !fixture.Item1.Destroyed; i++)
            { Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1); fixture.Item2.CompTick(); }
            Check(fixture.Item1.Destroyed && fixture.Item3.Spawned && Sealed(fixture.Item2).Count == 0 &&
                map.mapPawns.AllPawnsSpawned.Count(p => p == fixture.Item3) == 1,
                "explicit cancel falls, impacts and releases sealed pawn once");
            CollectImpactFixtures();
        }

        private void CollectImpactFixtures()
        {
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(origin, map, 11f, true).ToList())
                if (thing is Explosion || thing.def.defName == "ChunkGranite")
                    if (!materials.Contains(thing)) materials.Add(thing);
        }

        private void TestUprootingAndCollapse()
        {
            Pawn source = NewPawn(Faction.OfPlayer, origin + new IntVec3(-5, 0, 0));
            var core = (ThingWithComps)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SC_ChibakuCore"));
            cores.Add(core); GenSpawn.Spawn(core, origin, map, WipeMode.Vanish);
            ThingComp comp = core.AllComps.First(c => CoreType.IsInstanceOfType(c));
            AccessTools.Method(CoreType, "Initialize", new[] { typeof(Pawn), typeof(float) }).Invoke(comp, new object[] { source, 10f });
            Thing tree = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Plant_TreeOak"));
            Thing wall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel);
            Thing ruin = ThingMaker.MakeThing(ThingDefOf.Bed, ThingDefOf.WoodLog);
            Thing mountain = ThingMaker.MakeThing(DefDatabase<ThingDef>.AllDefsListForReading.First(d =>
                typeof(Mineable).IsAssignableFrom(d.thingClass) && d.defName.Contains("Granite")));
            Thing[] fixedThings = { tree, wall, ruin, mountain };
            IntVec3[] spots = { new IntVec3(5,0,1), new IntVec3(5,0,3), new IntVec3(5,0,-3), new IntVec3(5,0,-1) };
            for (int i = 0; i < fixedThings.Length; i++)
            { materials.Add(fixedThings[i]); GenSpawn.Spawn(fixedThings[i], origin + spots[i], map, WipeMode.Vanish); }
            while (!core.IsHashIntervalTick(20)) Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1);
            AccessTools.Field(CoreType, "bornTick").SetValue(comp, Find.TickManager.TicksGame - 500);
            comp.CompTick();
            Check(tree.Destroyed && !wall.Spawned && !ruin.Spawned && !mountain.Spawned &&
                !wall.Destroyed && !ruin.Destroyed && !mountain.Destroyed,
                "formation uproots trees, player structures, multi-cell ruins and mineable rock");
            Check(((System.Collections.ICollection)AccessTools.Field(CoreType, "debris").GetValue(comp)).Count == 4,
                "uprooted structures produce actual traveling debris records");
            Thing impactWall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.Steel); materials.Add(impactWall);
            GenSpawn.Spawn(impactWall, origin + new IntVec3(4, 0, 0), map, WipeMode.Vanish);
            AccessTools.Field(CoreType, "bornTick").SetValue(comp, Find.TickManager.TicksGame - 1200);
            comp.CompTick(); Check(impactWall.Spawned, "formed sphere leaves later structures untouched");
            AccessTools.Method(CoreType, "ReleaseAndDestroy").Invoke(comp, null);
            Check(!core.Destroyed && (bool)AccessTools.Field(CoreType, "collapsing").GetValue(comp),
                "cancel begins animated fall rather than deleting the rock sphere");
            for (int i = 0; i < 95; i++)
            { Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1); comp.CompTick(); }
            List<Explosion> blasts = map.listerThings.AllThings.OfType<Explosion>().ToList();
            for (int i = 0; i < 180; i++)
            {
                Find.TickManager.DebugSetTicksGame(Find.TickManager.TicksGame + 1);
                foreach (Explosion blast in blasts)
                    if (blast.Spawned && !blast.Destroyed) AccessTools.Method(typeof(Explosion), "Tick").Invoke(blast, null);
                if (!core.Destroyed) comp.CompTick();
            }
            Check(core.Destroyed && (impactWall.Destroyed || impactWall.HitPoints < impactWall.MaxHitPoints),
                "fall impact actually damages structures in its area");
            Check(GenRadial.RadialDistinctThingsAround(origin, map, 11f, true).Any(t => t.def.defName == "ChunkGranite"),
                "fall leaves physical granite rubble");
            Check(wall.Spawned && ruin.Spawned && mountain.Spawned && !wall.Destroyed && !ruin.Destroyed &&
                map.listerThings.AllThings.Count(t => t == ruin) == 1,
                "fall releases actual stored buildings, multi-cell ruins and natural rock exactly once");
            CollectImpactFixtures();
        }

        private void TestDespawnAndSaving()
        {
            var fixture = Capture();
            fixture.Item1.DeSpawn(DestroyMode.Vanish);
            Check(!fixture.Item3.Spawned && Sealed(fixture.Item2).Contains(fixture.Item3),
                "ordinary core despawn keeps sealed ownership");
            GenSpawn.Spawn(fixture.Item1, origin, map, WipeMode.Vanish);
            Check(!fixture.Item3.Spawned && Sealed(fixture.Item2).Contains(fixture.Item3),
                "respawn does not release sealed pawn");
            string path = Path.Combine(GenFilePaths.SaveDataFolderPath, "ReleaseCombatFixture.xml");
            Pawn caster = (Pawn)AccessTools.Field(CoreType, "caster").GetValue(fixture.Item2);
            List<Ideo> fixtureIdeos = new[] { caster.Ideo, fixture.Item3.Ideo }
                .Where(ideo => ideo != null).Distinct().ToList();
            try
            {
                Scribe.saver.InitSaving(path, "ReleaseCombatFixture");
                // The standalone component fixture needs the reference owners that a full game save supplies.
                Scribe_Deep.Look(ref caster, "fixtureCaster");
                Pawn worldCaptive = fixture.Item3;
                Scribe_Deep.Look(ref worldCaptive, "fixtureWorldCaptive");
                Scribe_Collections.Look(ref fixtureIdeos, "fixtureIdeos", LookMode.Deep);
                fixture.Item2.PostExposeData();
                Scribe.saver.FinalizeSaving();
                string xml = File.ReadAllText(path);
                Check(xml.Contains("chibakuCaptives") && xml.Contains("fixtureWorldCaptive") && xml.Contains(fixture.Item3.ThingID) &&
                    xml.Contains("fixtureCaster") && xml.Contains(caster.ThingID) &&
                    !fixture.Item3.Spawned && Sealed(fixture.Item2).Contains(fixture.Item3),
                    "isolated XML save retains one owned world pawn and the core reference");
            }
            finally { if (Scribe.mode != LoadSaveMode.Inactive) Scribe.ForceStop(); }
        }

        private Tuple<Pawn, Hediff, HediffComp, List<Thing>> StoredEye(string defName, string compName)
        {
            Faction hostile = Find.FactionManager.AllFactions.First(f => f != Faction.OfPlayer && f.HostileTo(Faction.OfPlayer));
            Pawn holder = NewPawn(hostile, origin + new IntVec3(-5, 0, 0));
            BodyPartRecord part = holder.RaceProps.body.AllParts.First(p => p.def.defName == "Eye");
            Hediff eye = holder.health.AddHediff(DefDatabase<HediffDef>.GetNamed(defName), part);
            Type compType = AccessTools.TypeByName(compName);
            HediffComp comp = ((HediffWithComps)eye).comps.First(c => compType.IsInstanceOfType(c));
            Pawn captive = NewPawn(Faction.OfPlayer, origin + IntVec3.East);
            Thing steel = ThingMaker.MakeThing(ThingDefOf.Steel); steel.stackCount = 17; materials.Add(steel);
            GenSpawn.Spawn(steel, origin + new IntVec3(2, 0, 0), map, WipeMode.Vanish);
            var stored = new List<Thing> { captive, steel };
            // Compatibility fixture for the pre-map deep storage format. Real-map transfers
            // are covered separately; these tests retain the evolution/removal migration cases.
            int kamui = (int)Enum.Parse(AccessTools.TypeByName("SharinganCybernetics.MangekyoTechnique"), "Kamui");
            var techniqueField = AccessTools.Field(compType, "technique");
            if (techniqueField != null) techniqueField.SetValue(comp, kamui);
            else AccessTools.Field(compType, "inheritedTechniques").SetValue(comp, new List<int> { kamui });
            foreach (Thing thing in stored)
            {
                thing.DeSpawn();
                Kamui(comp).Add(thing);
            }
            return Tuple.Create(holder, eye, comp, stored);
        }
        private static List<Thing> Kamui(HediffComp comp) => (List<Thing>)AccessTools.Field(comp.GetType(), "kamuiContents").GetValue(comp);

        private void TestKamuiEvolution()
        {
            var fixture = StoredEye("SC_EternalMangekyoHediff", "SharinganCybernetics.HediffComp_MangekyoTechnique");
            Type techniqueType = AccessTools.TypeByName("SharinganCybernetics.MangekyoTechnique");
            AccessTools.Method(fixture.Item3.GetType(), "SetInheritedTechniques").Invoke(fixture.Item3,
                new object[] { Enum.Parse(techniqueType, "Kamui"), null });
            Type entry = AccessTools.TypeByName("SharinganCybernetics.SharinganModEntry");
            object settings = AccessTools.Field(entry, "Settings").GetValue(null);
            var field = AccessTools.Field(settings.GetType(), "enableAutomaticRinnegan");
            bool oldAutomatic = (bool)field.GetValue(settings);
            try
            {
                field.SetValue(settings, true);
                fixture.Item1.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_HashiramaCellsHediff"));
                Hediff evolved = fixture.Item1.health.hediffSet.hediffs.First(h => h.def.defName == "SC_RinneganHediff" && h.Part == fixture.Item2.Part);
                Type compType = AccessTools.TypeByName("SharinganCybernetics.HediffComp_Rinnegan");
                HediffComp comp = ((HediffWithComps)evolved).comps.First(c => compType.IsInstanceOfType(c));
                List<Thing> stored = Kamui(comp);
                Check(!fixture.Item1.health.hediffSet.hediffs.Contains(fixture.Item2) && Kamui(fixture.Item3).Count == 0 &&
                    stored.Count == 2 && fixture.Item4.All(t => stored.Any(s => ReferenceEquals(s, t)) && !t.Spawned && !t.Destroyed),
                    "automatic Rinnegan awakening moves the exact Kamui pawn/item instances");
            }
            finally { field.SetValue(settings, oldAutomatic); }
        }

        private void TestKamuiRemoval(string defName, string compName)
        {
            var fixture = StoredEye(defName, compName);
            fixture.Item1.health.RemoveHediff(fixture.Item2);
            Check(Kamui(fixture.Item3).Count == 0 && fixture.Item4.All(t => t.Spawned && t.Map == map && !t.Destroyed),
                defName + " actual removal releases its stored pawn and item");
            foreach (Thing thing in map.listerThings.AllThings.Where(t => t.def.defName.StartsWith("SC_") &&
                t.def.defName.EndsWith("Eye") && t.Position.DistanceTo(origin) <= 11f).ToList()) materials.Add(thing);
        }

        private void TestKamuiCloneOwnership()
        {
            bool valid = true;
            foreach (var spec in new[] {
                Tuple.Create("SC_EternalMangekyoHediff", "SharinganCybernetics.HediffComp_MangekyoTechnique"),
                Tuple.Create("SC_RinneganHediff", "SharinganCybernetics.HediffComp_Rinnegan") })
            {
                var fixture = StoredEye(spec.Item1, spec.Item2);
                Pawn clone = NewPawn(fixture.Item1.Faction, origin + new IntVec3(0, 0, -5));
                BodyPartRecord part = clone.RaceProps.body.AllParts.First(p => p.def.defName == "Eye");
                Hediff eye = clone.health.AddHediff(DefDatabase<HediffDef>.GetNamed(spec.Item1), part);
                Type compType = AccessTools.TypeByName(spec.Item2);
                HediffComp comp = ((HediffWithComps)eye).comps.First(c => compType.IsInstanceOfType(c));
                AccessTools.Method(compType, "CopyForWoodClone", new[] { compType }).Invoke(comp, new object[] { fixture.Item3 });
                valid &= Kamui(comp).Count == 0 && Kamui(fixture.Item3).Count == 2 &&
                    fixture.Item4.All(t => Kamui(fixture.Item3).Contains(t) && !t.Spawned && !t.Destroyed);
                // Release through the real method before clearing fixture holders.
                AccessTools.Method(compType, "TryReleaseFromKamui", new[] { typeof(IntVec3), typeof(Map) })
                    .Invoke(fixture.Item3, new object[] { origin, map });
            }
            Check(valid, "wood-clone eye copies never duplicate/share either real Kamui inventory");
        }

        private void ClearFixtures()
        {
            foreach (ThingWithComps core in cores)
                if (!core.Destroyed) core.Destroy(DestroyMode.Vanish);
            cores.Clear();
            foreach (Thing thing in materials)
                if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
            materials.Clear();
            foreach (Pawn pawn in fixtures)
                if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
            fixtures.Clear();
        }
        private void Check(bool success, string detail)
        {
            if (success) passed++; else failed++;
            Log.Message($"[ReleaseReadinessCombat] {(success ? "PASS" : "FAIL")} {detail}");
        }
    }
}
