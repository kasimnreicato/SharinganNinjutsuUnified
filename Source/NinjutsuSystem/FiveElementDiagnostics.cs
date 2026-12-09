using System;
using System.Collections;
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
    // Explicit developer action only. Run on a disposable save copy; this never
    // writes a save or ticks colony AI. Only newly generated test pawns are used.
    public static class FiveElementDiagnostics
    {
        private static Map testMap;
        private static IntVec3 origin;
        private static int simulatedTick, passed, failed;
        private static readonly List<Pawn> pawns = new List<Pawn>();
        private static readonly Dictionary<Pawn, HashSet<string>> seenStatuses = new Dictionary<Pawn, HashSet<string>>();
        private static readonly HashSet<Thing> originalThings = new HashSet<Thing>();
        private static readonly Dictionary<IntVec3, TerrainDef> changedTerrain = new Dictionary<IntVec3, TerrainDef>();
        private static readonly Dictionary<FieldInfo, Tuple<object, object>> componentLists = new Dictionary<FieldInfo, Tuple<object, object>>();
        private static readonly Dictionary<IDictionary,List<DictionaryEntry>> componentIndexes = new Dictionary<IDictionary,List<DictionaryEntry>>();
        private static readonly Dictionary<Thing, Tuple<IntVec3, Rot4>> displacedThings = new Dictionary<Thing, Tuple<IntVec3, Rot4>>();
        private static List<MapComponent> components;
        private static readonly HediffDef unarmoredFixture = new HediffDef
        {
            defName = "NS_FiveElementUnarmoredFixture", label = "unarmored damage test target",
            hediffClass = typeof(Hediff), isBad = false,
            stages = new List<HediffStage> { new HediffStage { statOffsets = new List<StatModifier>
            {
                new StatModifier { stat = StatDefOf.ArmorRating_Heat, value = -10f },
                new StatModifier { stat = StatDefOf.ArmorRating_Sharp, value = -10f },
                new StatModifier { stat = StatDefOf.ArmorRating_Blunt, value = -10f }
            } } }
        };

        [DebugAction("Ninjutsu", "Test five element arts", allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void TestAll()
        {
            testMap = Find.CurrentMap;
            if (testMap == null) return;
            int originalTick = Find.TickManager.TicksGame;
            TimeSpeed originalSpeed = Find.TickManager.CurTimeSpeed;
            WeatherDef originalWeather = testMap.weatherManager.curWeather;
            testMap.weatherManager.TransitionTo(WeatherDefOf.Clear);
            Find.TickManager.Pause();
            simulatedTick = originalTick; passed = failed = 0;
            pawns.Clear(); seenStatuses.Clear(); originalThings.Clear(); changedTerrain.Clear(); componentLists.Clear();
            displacedThings.Clear();
            componentIndexes.Clear();
            foreach (Thing thing in testMap.listerThings.AllThings) originalThings.Add(thing);
            components = new List<MapComponent> {
                testMap.GetComponent<MapComponent_FiveElementCasting>(),
                testMap.GetComponent<MapComponent_FireWindArts>(),
                testMap.GetComponent<MapComponent_LightningArts>(),
                testMap.GetComponent<MapComponent_EarthWaterArts>(),
                testMap.GetComponent<MapComponent_ElementalPressure>(),
                testMap.GetComponent<MapComponent_LightningConduction>(),
                testMap.GetComponent<MapComponent_ElementalSteam>(),
                testMap.GetComponent<MapComponent_HiddenMist>() };
            try
            {
                // Record originals before any fallback preparation, and cover
                // preparation with the same finally block as the test cases.
                if (!FindClearArea(out origin) && !PrepareIsolatedArea(out origin))
                { Check(false, "arena", "no protected-object-free 70 by 27 area"); return; }
                // Existing spell queues remain detached and resume unchanged afterwards.
                foreach (MapComponent component in components)
                    foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                        if (typeof(IList).IsAssignableFrom(field.FieldType))
                        {
                            componentLists[field] = Tuple.Create((object)component, field.GetValue(component));
                            field.SetValue(component, Activator.CreateInstance(field.FieldType));
                        }
                        else if(field.GetValue(component) is IDictionary index)
                        { var copy=new List<DictionaryEntry>();foreach(DictionaryEntry entry in index)copy.Add(entry);componentIndexes[index]=copy;index.Clear(); }
                MapComponent_FireWindArts.DiagnosticOnlyPawns = new HashSet<Pawn>();
                foreach (FiveElementArtSpec art in FiveElementCatalog.Arts.Values)
                {
                    try { TestArt(art); }
                    catch (Exception error) { Check(false, art.Id, error.ToString()); }
                    finally { ClearCase(); }
                }
                try { TestInteractions(); }
                catch (Exception error) { Check(false, "interactions", error.ToString()); }
                Messages.Message($"五行测试：通过 {passed}，失败 {failed}；结果已写入游戏日志。请重新载入原存档。",
                    MessageTypeDefOf.NeutralEvent, false);
            }
            finally
            {
                ClearCase();
                foreach (var entry in componentLists) entry.Key.SetValue(entry.Value.Item1, entry.Value.Item2);
                foreach(var entry in componentIndexes){entry.Key.Clear();foreach(var item in entry.Value)entry.Key.Add(item.Key,item.Value);}
                foreach (var entry in changedTerrain) testMap.terrainGrid.SetTerrain(entry.Key, entry.Value);
                foreach (var entry in displacedThings)
                    if (!entry.Key.Destroyed && !entry.Key.Spawned)
                    {
                        GenSpawn.Spawn(entry.Key, entry.Value.Item1, testMap, entry.Value.Item2);
                        entry.Key.Rotation = entry.Value.Item2;
                    }
                if (displacedThings.Count > 0)
                    Check(displacedThings.All(entry => !entry.Key.Destroyed && entry.Key.Spawned &&
                        entry.Key.Position == entry.Value.Item1 && entry.Key.Rotation == entry.Value.Item2),
                        "arena originals restored exactly", $"same original instances/positions/rotations restored={displacedThings.Count}");
                MapComponent_FireWindArts.DiagnosticOnlyPawns = null;
                Find.TickManager.DebugSetTicksGame(originalTick);
                Find.TickManager.CurTimeSpeed = originalSpeed;
                testMap.weatherManager.TransitionTo(originalWeather);
                Log.Message($"[FiveElementTest] SUMMARY pass={passed} fail={failed}; save was not written; original game tick restored.");
            }
        }

        private static bool FindClearArea(out IntVec3 start)
        {
            List<CellRect> protectedAreas = testMap.listerThings.AllThings.Where(t =>
                t is Pawn || t is Building || t is Corpse || t is Fire || t.def.category == ThingCategory.Item)
                .Select(t => t.OccupiedRect()).ToList();
            for (int z = 13; z < testMap.Size.z - 15; z++)
                for (int x = 2; x < testMap.Size.x - 71; x++)
                {
                    CellRect area = new CellRect(x, z - 12, 70, 27);
                    if (IntersectsProtected(area, protectedAreas) || area.Any(c => !c.Walkable(testMap))) continue;
                    PrepareRetainedArea(area);
                    start = new IntVec3(x + 2, 0, z); return true;
                }
            start = IntVec3.Invalid; return false;
        }

        private static bool PrepareIsolatedArea(out IntVec3 start)
        {
            start = IntVec3.Invalid;
            if (!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return false;
            List<CellRect> protectedAreas = testMap.listerThings.AllThings.Where(t =>
                t is Pawn pawn && !(pawn.RaceProps.Animal && pawn.Faction == null && !pawn.Dead) ||
                t is Corpse || t is Building && !(t is Mineable) || t is Fire)
                .Select(t => t.OccupiedRect()).ToList();
            for (int z = 13; z < testMap.Size.z - 15; z++)
                for (int x = 2; x < testMap.Size.x - 71; x++)
                {
                    CellRect area = new CellRect(x, z - 12, 70, 27);
                    if (IntersectsProtected(area, protectedAreas)) continue;
                    PrepareRetainedArea(area);
                    start = new IntVec3(x + 2, 0, z);
                    Log.Message($"[FiveElementTest] Prepared retained arena in disposable quicktest map: origin={start}; originals temporarily despawned={displacedThings.Count}.");
                    return true;
                }
            return false;
        }

        private static bool IntersectsProtected(CellRect area, List<CellRect> protectedAreas) =>
            protectedAreas.Any(p => p.minX <= area.maxX && p.maxX >= area.minX &&
                p.minZ <= area.maxZ && p.maxZ >= area.minZ);

        private static void PrepareRetainedArea(CellRect area)
        {
            foreach (IntVec3 cell in area)
            {
                if (!changedTerrain.ContainsKey(cell)) changedTerrain[cell] = cell.GetTerrain(testMap);
                foreach (Thing thing in cell.GetThingList(testMap).ToList())
                    if (!thing.Destroyed)
                    {
                        if (!displacedThings.ContainsKey(thing))
                            displacedThings.Add(thing, Tuple.Create(thing.Position, thing.Rotation));
                        thing.DeSpawn(DestroyMode.Vanish);
                    }
                testMap.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            }
        }

        private static Pawn MakePawn(PawnKindDef kind, IntVec3 cell, bool caster = false)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,
                caster ? Faction.OfPlayer : Faction.OfAncientsHostile, forceGenerateNewPawn: true,
                canGeneratePawnRelations: false, mustBeCapableOfViolence: true,
                allowAddictions: false, forceNoIdeo: true, forbidAnyTitle: true, forceNoGear: true));
            GenSpawn.Spawn(pawn, cell, testMap, WipeMode.Vanish);
            pawns.Add(pawn); seenStatuses[pawn] = new HashSet<string>(); MapComponent_FireWindArts.DiagnosticOnlyPawns.Add(pawn);
            // Standardize damage fixtures so random natural armor cannot turn a
            // genuine hit into a false failure. Actual added-injury checks stay required.
            if (!caster) pawn.health.AddHediff(unarmoredFixture);
            if (caster || pawn.RaceProps.Humanlike)
            {
                HediffComp_ChakraAffinity affinity = ChakraAffinityUtility.Ensure(pawn);
                affinity.noChakra = false; affinity.initialized = true; affinity.primary = 0;
                affinity.innate = new List<int> { 0, 1, 2, 3, 4 }; affinity.acquired.Clear();
                ChakraUtility.Ensure(pawn); ChakraUtility.Comp(pawn).chakra = 10000f;
            }
            if (caster && pawn.drafter != null) pawn.drafter.Drafted = true;
            return pawn;
        }

        private static void TestArt(FiveElementArtSpec art)
        {
            Pawn caster = MakePawn(PawnKindDefOf.Colonist, origin, true);
            bool melee = art.Id == "NS_FireAnnihilationStrike" || art.Id == "NS_FireDragonClaw" || art.Id == "NS_WindHandBlade" ||
                art.Id == "NS_LightningFangs" || art.Id == "NS_EarthFist";
            bool close = art.Target == "self" || art.Id == "NS_EarthFlowSurge" || art.Id == "NS_WaterCuttingWave";
            PawnKindDef victimKind = art.Id == "NS_LightningPulse" ?
                DefDatabase<PawnKindDef>.GetNamedSilentFail("Mech_CentipedeGunner") ?? PawnKindDefOf.Thrumbo : PawnKindDefOf.Thrumbo;
            Pawn victim = MakePawn(victimKind, origin + new IntVec3(melee || close ? 1 : 8, 0, 0));
            if (art.Id == "NS_LightningFangs")
                caster.equipment.AddEquipment((ThingWithComps)ThingMaker.MakeThing(
                    DefDatabase<ThingDef>.GetNamed("MeleeWeapon_LongSword"), ThingDefOf.Steel));
            IntVec3 beforePosition = victim.Position;
            float before = Injury(victim), energy = ChakraUtility.Comp(caster).chakra;
            var missingBefore = new HashSet<BodyPartRecord>(victim.health.hediffSet.hediffs
                .OfType<Hediff_MissingPart>().Select(h => h.Part));
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(art.Id);
            if (def == null) { Check(false, art.Id, "missing AbilityDef"); return; }
            caster.abilities.GainAbility(def);
            Ability ability = caster.abilities.GetAbility(def);
            LocalTargetInfo target = art.Target == "self" ? new LocalTargetInfo(caster) : new LocalTargetInfo(victim);
            bool activated = ability.Activate(target, target);
            Step(art.ChargeTicks + 15);
            string buff = art.Id == "NS_FireAnnihilationStrike" ? "NS_FireStrikeEnchant" : art.Id == "NS_EarthFist" ? "NS_EarthFistArmor" : art.Id == "NS_LightningFangs" ? "NS_LightningFangsActive" :
                art.Id == "NS_WindHandBlade" ? "NS_WindBladeEnchant" : art.Id == "NS_FireDragonClaw" ? "NS_FireDragonClawEnchant" : null;
            bool armed = buff == null || Has(caster, buff);
            if (melee)
                for (int attempt = 0; attempt < 12 && !victim.Dead && Injury(victim) <= before; attempt++)
                {
                    caster.stances.SetStance(new Stance_Mobile());
                    caster.meleeVerbs.TryMeleeAttack(victim,
                        art.Id == "NS_LightningFangs" ? caster.equipment.PrimaryEq.PrimaryVerb : null, true);
                    Step(10);
                }
            Step(140);
            float after = Injury(victim);
            // Vanilla removes the wound when its body part is destroyed. A newly
            // missing part with a recorded injury is also concrete damage evidence.
            int newInjuredMissingParts = victim.health.hediffSet.hediffs.OfType<Hediff_MissingPart>()
                .Count(h => h.lastInjury != null && !missingBefore.Contains(h.Part));
            bool damaged = victim.Dead || after > before + .01f || newInjuredMissingParts > 0;
            string required = art.Nature == ChakraNature.Fire ? "NS_ElementalBurn" :
                art.Nature == ChakraNature.Wind ? "NS_ElementalBleeding" :
                art.Nature == ChakraNature.Lightning ? art.Id == "NS_LightningPulse" ? "NS_CircuitShutdown" : "NS_ElementalParalysis" :
                art.Id == "NS_EarthPrisonArt" ? "NS_EarthPrison" : art.Id == "NS_WaterPrisonArt" ? "NS_WaterPrison" :
                art.Nature == ChakraNature.Water ? "NS_Wet" : null;
            bool status = required == null || victim.Dead || seenStatuses[victim].Contains(required) || Has(victim, required);
            // The pressure cannon is a blunt burst, not a cutting wind blade.
            if (art.Id == "NS_GreatVacuumBullet") status = true;
            if (art.Id == HiddenMist.Ability)
            {
                damaged = HiddenMist.Blocks(victim, caster);
                status = !HiddenMist.Blocks(caster, victim);
            }
            if (art.Id == "NS_WaterVortex")
            { damaged = seenStatuses[victim].Contains("NS_WaterVortexSlow"); status &= damaged; }
            bool extra = art.Id != "NS_Raikiri" || caster.Position.DistanceTo(beforePosition) <= 1.5f;
            if (art.Id == "NS_FourPillarBind") extra = testMap.listerThings.AllThings.Any(t => t.def.defName == "NS_LightningPillarFence" && !originalThings.Contains(t));
            if (art.Id == "NS_GreatWaterfall") extra = victim.Dead || victim.Position != beforePosition;
            Check(activated && armed && damaged && status && extra && ChakraUtility.Comp(caster).chakra < energy,
                art.Id, $"activate={activated} armed={armed} injury={before:0.##}->{after:0.##} damagedPartLoss={newInjuredMissingParts} dead={victim.Dead} status={required}:{status} extra={extra} chakraSpent={energy - ChakraUtility.Comp(caster).chakra:0.##}" +
                    $" weapon={caster.equipment.Primary?.def.defName ?? "none"} heatArmor={victim.GetStatValue(StatDefOf.ArmorRating_Heat):0.###} sharpArmor={victim.GetStatValue(StatDefOf.ArmorRating_Sharp):0.###}");
        }

        private static void TestInteractions()
        {
            Pawn caster = MakePawn(PawnKindDefOf.Colonist, origin, true);
            Pawn victim = MakePawn(PawnKindDefOf.Thrumbo, origin + new IntVec3(3, 0, 0));
            FiveElementUtility.Burn(victim, caster, 3, 600);
            float before = Injury(victim); Step(65);
            Check(Injury(victim) > before && Has(victim, "NS_ElementalBurn"), "burn DOT", $"injury={before:0.##}->{Injury(victim):0.##}");
            FiveElementUtility.Wet(victim, 600);
            Check(!Has(victim, "NS_ElementalBurn") && Has(victim, "NS_Wet"), "water clears burn", "burn removed and wet applied");
            FiveElementUtility.AddStatus(victim, "NS_EarthPrison", 720, 1, caster);
            Check(FiveElementUtility.Restrained(victim), "earth prison restricts", "Restrained=true");
            // Animals intentionally have no affinity. Use a separate human
            // captive for the earth-vs-water knockback regression.
            Pawn captive = MakePawn(PawnKindDefOf.Colonist, origin + new IntVec3(4, 0, 0));
            HediffComp_ChakraAffinity captiveAffinity = ChakraAffinityUtility.Ensure(captive);
            captiveAffinity.noChakra = false; captiveAffinity.initialized = true;
            captiveAffinity.primary = (int)ChakraNature.Water;
            captiveAffinity.innate = new List<int> { (int)ChakraNature.Water };
            FiveElementUtility.AddStatus(captive, "NS_EarthPrison", 720, 1, caster);
            IntVec3 prisonPosition = captive.Position;
            before = Injury(captive);
            Step(185);
            Check(captive.Position == prisonPosition && Injury(captive) > before,
                "prison DOT has no repeated knockback", "earth counters water but captive remains in its cell");
            captiveAffinity.primary = -1;
            FiveElementUtility.Hit(victim, caster, "NS_FlameBullet", ChakraNature.Fire, DamageDefOf.Flame, 30, .2f);
            Check(!Has(victim, "NS_EarthPrison"), "fire breaks earth prison", "high heat released captive");
            FiveElementUtility.AddStatus(victim, "NS_WaterPrison", 600, 1, caster);
            FiveElementUtility.Hit(victim, caster, "NS_LightningPulse", ChakraNature.Lightning, DamageDefOf.Burn, 10, .5f);
            Check(!Has(victim, "NS_WaterPrison") && Has(victim, "NS_ElementalParalysis"), "lightning breaks water prison", "captive released and shocked");
            FiveElementUtility.AddStatus(victim, "NS_EarthPrison", 90, 1, caster); Step(100);
            Check(!Has(victim, "NS_EarthPrison"), "status expiry", "90-tick prison removed after 100 ticks");
            Pawn conductorVictim = MakePawn(PawnKindDefOf.Thrumbo, origin + new IntVec3(5, 0, 7));
            TerrainDef metal = DefDatabase<TerrainDef>.GetNamedSilentFail("MetalTile");
            for (int z = 0; z <= 7; z++)
            {
                IntVec3 cell = origin + new IntVec3(5, 0, z);
                if (!changedTerrain.ContainsKey(cell)) changedTerrain[cell] = cell.GetTerrain(testMap);
                testMap.terrainGrid.SetTerrain(cell, metal);
            }
            before = Injury(conductorVictim);
            LightningArts.Cast(caster, "NS_FalseDarkness", new LocalTargetInfo(origin + new IntVec3(10, 0, 0)));
            Step(60);
            Check(Injury(conductorVictim) > before && Has(conductorVictim, "NS_ElementalParalysis"), "metal conduction outside cone", "target at (5,7) reached through MetalTile chain");
            ClearCase();
            caster = MakePawn(PawnKindDefOf.Colonist, origin, true);
            conductorVictim = MakePawn(PawnKindDefOf.Thrumbo, origin + new IntVec3(5, 0, 7));
            TerrainDef water = DefDatabase<TerrainDef>.GetNamed("WaterShallow");
            for (int z = 0; z <= 7; z++)
            {
                IntVec3 cell = origin + new IntVec3(5, 0, z);
                if (!changedTerrain.ContainsKey(cell)) changedTerrain[cell] = cell.GetTerrain(testMap);
                testMap.terrainGrid.SetTerrain(cell, water);
            }
            before = Injury(conductorVictim);
            LightningArts.Cast(caster, "NS_FalseDarkness", new LocalTargetInfo(origin + new IntVec3(10, 0, 0)));
            Step(60);
            Check(Injury(conductorVictim) > before && Has(conductorVictim, "NS_ElementalParalysis"),
                "water conduction outside cone", "target at (5,7) reached through WaterShallow chain");
            ClearCase();
            caster = MakePawn(PawnKindDefOf.Colonist, origin, true);
            IntVec3 impact = origin + new IntVec3(16, 0, 0);
            TestNativeFireAfterLanding(caster, impact);
            ClearCase();
            caster = MakePawn(PawnKindDefOf.Colonist, origin, true);
            EarthWaterArts.Cast(caster, "NS_EarthBoulder", new LocalTargetInfo(impact));
            Step(75);
            int chunks = testMap.listerThings.AllThings.Count(t => !originalThings.Contains(t) && t.def.defName.StartsWith("Chunk"));
            Check(chunks >= 4, "boulder leaves real stone debris", $"new native chunks={chunks}");
        }

        private static void TestNativeFireAfterLanding(Pawn caster, IntVec3 impact)
        {
            WeatherDef originalWeather = testMap.weatherManager.curWeather;
            Rand.PushState(2610012);
            try
            {
                testMap.weatherManager.TransitionTo(WeatherDefOf.Clear);
                Plant tree = (Plant)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Plant_TreeOak"));
                tree.Growth = 1f;
                IntVec3 fuelCell = impact + new IntVec3(2, 0, 0);
                GenSpawn.Spawn(tree, fuelCell, testMap, WipeMode.Vanish);
                FireWindArts.Cast(caster, "NS_GreatFireDestruction", new LocalTargetInfo(impact));
                Step(50);
                bool hasNativeFire = fuelCell.GetThingList(testMap).Any(t => t is Fire);
                Check(hasNativeFire, "fire sea leaves native flames on fuel", "vanilla Fire exists at the fuel tree after impact");
                int treeHealth = tree.Destroyed ? 0 : tree.HitPoints;
                Pawn newcomer = MakePawn(PawnKindDefOf.Thrumbo, fuelCell);
                newcomer.health.AddHediff(unarmoredFixture);
                float before = Injury(newcomer);
                MethodInfo fireTick = typeof(Fire).GetMethod("TickInterval", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int interval = 0; interval < 12 &&
                    ((!tree.Destroyed && tree.HitPoints >= treeHealth) || Injury(newcomer) <= before); interval++)
                {
                    Find.TickManager.DebugSetTicksGame(simulatedTick += 150);
                    foreach (Fire fire in testMap.listerThings.AllThings.OfType<Fire>().Where(f =>
                        !originalThings.Contains(f)).Take(16).ToList())
                        if (fire.Spawned && !fire.Destroyed) fireTick.Invoke(fire, new object[] { 150 });
                }
                Check(treeHealth > 0 && (tree.Destroyed || tree.HitPoints < treeHealth),
                    "fire sea native fire damages tree after landing", $"hp after impact={treeHealth}; hp after native ticker={(tree.Destroyed ? 0 : tree.HitPoints)}");
                Check(Injury(newcomer) > before && newcomer.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(h =>
                    h.def.defName == "Burn"), "fire sea native fire burns an entering pawn",
                    $"initial injury={before:0.###}; after native ticker={Injury(newcomer):0.###}; no spell DOT was advanced");
            }
            finally
            {
                if (originalWeather != null) testMap.weatherManager.TransitionTo(originalWeather);
                Rand.PopState();
            }
        }

        private static void Step(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Find.TickManager.DebugSetTicksGame(++simulatedTick);
                foreach (MapComponent component in components) component.MapComponentTick();
                testMap.flecks.FleckManagerTick();
                foreach (Pawn pawn in pawns.ToList())
                    if (!pawn.Dead && !pawn.Destroyed)
                    {
                        foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
                            if (!hediff.ShouldRemove) seenStatuses[pawn].Add(hediff.def.defName);
                        pawn.health.HealthTickInterval(1);
                    }
            }
        }
        private static float Injury(Pawn pawn) => pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
        private static bool Has(Pawn pawn, string name) => pawn.health.hediffSet.hediffs.Any(h => h.def.defName == name && !h.ShouldRemove);
        private static void Check(bool success, string name, string detail)
        { if (success) passed++; else failed++; Log.Message($"[FiveElementTest] {(success ? "PASS" : "FAIL")} {name}: {detail}"); }

        private static void ClearCase()
        {
            foreach(var index in componentIndexes.Keys)index.Clear();
            foreach (MapComponent component in components ?? new List<MapComponent>())
                foreach (FieldInfo field in component.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic))
                        if (componentLists.ContainsKey(field) && field.GetValue(component) is IList list) list.Clear();
            foreach (Pawn pawn in pawns)
            {
                NinjutsuCastFeedback.EndCustom(pawn, false);
                if (pawn.Corpse != null && !pawn.Corpse.Destroyed) pawn.Corpse.Destroy(DestroyMode.Vanish);
                if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
            }
            pawns.Clear(); seenStatuses.Clear(); MapComponent_FireWindArts.DiagnosticOnlyPawns?.Clear();
            foreach (Thing thing in testMap.listerThings.AllThings.ToList())
                if (!originalThings.Contains(thing) && !(thing is Pawn) && !thing.Destroyed)
                    thing.Destroy(DestroyMode.Vanish);
        }
    }

    // Explicit command-line opt-in on an isolated QA profile only; never runs in normal play.
    public sealed class MapComponent_FiveElementAutoTest : MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        private bool ran;
        public MapComponent_FiveElementAutoTest(Map map) : base(map) { }
        public override void MapComponentTick()
        {
            if (ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("fiveelementtest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            ran = true;
            FiveElementDiagnostics.TestAll();
            Find.TickManager.Pause();
        }
    }
}
