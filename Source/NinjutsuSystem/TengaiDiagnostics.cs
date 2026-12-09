using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Explicit disposable quicktest fixtures. No colony AI ticks or user save writes.
    public sealed class MapComponent_TengaiDiagnostics : MapComponent
    {
        private const string AbilityId = "SC_TengaiShinsei";
        private bool ran, visualPending, visualDescentPaused, visualWavePaused;
        private float readyAt = -1f;
        private int passed, failed, simulatedTick;
        private CellRect arena;
        private IntVec3 center, edge;
        private MapComponent meteorComponent;
        private FieldInfo meteorField;
        private IList originalMeteors;
        private readonly List<Pawn> fixtures = new List<Pawn>();
        private readonly HashSet<Thing> originals = new HashSet<Thing>();
        private readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();
        private readonly List<Tuple<Thing, IntVec3, Rot4>> displaced = new List<Tuple<Thing, IntVec3, Rot4>>();
        private static readonly HediffDef unarmored = new HediffDef
        {
            defName = "NS_TengaiUnarmoredFixture", label = "unarmored meteor test target",
            hediffClass = typeof(Hediff), isBad = false,
            stages = new List<HediffStage> { new HediffStage { statOffsets = new List<StatModifier>
            {
                new StatModifier { stat = StatDefOf.ArmorRating_Blunt, value = -10f },
                new StatModifier { stat = StatDefOf.ArmorRating_Sharp, value = -10f },
                new StatModifier { stat = StatDefOf.ArmorRating_Heat, value = -10f }
            } } }
        };

        public MapComponent_TengaiDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            (NinjutsuSystem.NinjaLaunchArguments216.Passed("tengai-test") || NinjutsuSystem.NinjaLaunchArguments216.Passed("tengai-visual-test")) &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase);
        private IList Meteors => (IList)meteorField.GetValue(meteorComponent);

        public override void MapComponentUpdate()
        {
            if (!Permitted || Find.CurrentMap != map || Find.TickManager == null) return;
            if (visualPending)
            {
                if (Meteors.Count > 0)
                {
                    object state = Meteors[0];
                    if (!visualDescentPaused && IntField(state, "phase") == 0 && IntField(state, "age") >= 90)
                    {
                        visualDescentPaused = true; Find.TickManager.Pause();
                        Log.Message($"[TengaiTest] VISUAL DESCENT paused at age={IntField(state, "age")}; impact={center}; Space resumes toward wave checkpoint.");
                    }
                    else if (!visualWavePaused && IntField(state, "phase") == 1 && IntField(state, "radius") >= 30)
                    {
                        visualWavePaused = true; Find.TickManager.Pause();
                        Log.Message($"[TengaiTest] VISUAL WAVE paused at radius={IntField(state, "radius")}; impact={center}; Space completes wave and restores fixtures.");
                    }
                    return;
                }
                visualPending = false;
                CleanCase(); RestoreArena(); RestoreComponent(); Find.TickManager.Pause();
                Log.Message("[TengaiTest] VISUAL FINISHED; disposable arena restored; no save written.");
                return;
            }
            if (ran) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 10f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true; Run();
        }

        private void Run()
        {
            int oldTick = Find.TickManager.TicksGame;
            simulatedTick = oldTick; Find.TickManager.Pause();
            Log.Message("[TengaiTest] BEGIN isolated actual activation, impact, wave, lifetime and persistence fixtures.");
            bool retainVisual = false;
            try
            {
                Type componentType = AccessTools.TypeByName("SharinganCybernetics.MapComponent_TengaiShinsei");
                if (componentType == null) throw new InvalidOperationException("Production meteor component was not loaded.");
                MethodInfo getComponent = typeof(Map).GetMethods().Single(m => m.Name == "GetComponent" && m.IsGenericMethodDefinition);
                meteorComponent = (MapComponent)getComponent.MakeGenericMethod(componentType).Invoke(map, null);
                meteorField = AccessTools.Field(componentType, "meteors");
                if (meteorComponent == null || meteorField == null) throw new InvalidOperationException("Production meteor state list missing.");
                originalMeteors = Meteors;
                meteorField.SetValue(meteorComponent, Activator.CreateInstance(meteorField.FieldType));
                foreach (Thing thing in map.listerThings.AllThings) originals.Add(thing);
                if (!PrepareArena()) { Check(false, "safe full-radius disposable arena", "no protected-object-free 56-radius footprint on map; " + ArenaCounts()); return; }
                Rand.PushState(731942);
                try
                {
                    TestActivation(); CleanCase();
                    TestImpactAndWave(); CleanCase();
                    TestCancellation(); CleanCase();
                    TestCloneProtection(); CleanCase();
                    TestEdge(); CleanCase();
                    Check(true, "all production steps complete without an exception", "actual MapComponentTick used throughout");
                }
                finally { Rand.PopState(); }
                if (failed == 0 && NinjutsuSystem.NinjaLaunchArguments216.Passed("tengai-visual-test"))
                {
                    StartVisual(); retainVisual = true; visualPending = true;
                }
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                if (!retainVisual) { CleanCase(); RestoreArena(); RestoreComponent(); }
                Find.TickManager.DebugSetTicksGame(oldTick); Find.TickManager.Pause();
                Find.ColonistBar?.MarkColonistsDirty();
                Log.Message($"[TengaiTest] SUMMARY pass={passed} fail={failed}; paused; {(retainVisual ? "visual cast retained until completion" : "fixtures restored")}; no user save written.");
            }
        }

        private bool PrepareArena()
        {
            const int size = 114;
            if (map.Size.x < size || map.Size.z < size) return false;
            List<CellRect> protectedAreas = ProtectedAreas();
            Log.Message("[TengaiTest] ARENA SEARCH " + ArenaCounts());
            var candidates = new List<IntVec3> { IntVec3.Zero, new IntVec3(map.Size.x-size, 0, 0),
                new IntVec3(0, 0, map.Size.z-size), new IntVec3(map.Size.x-size, 0, map.Size.z-size) };
            for (int z = 0; z <= map.Size.z-size; z += 4)
                for (int x = 0; x <= map.Size.x-size; x += 4) candidates.Add(new IntVec3(x, 0, z));
            // Prefer a fully clear rectangle. The second pass keeps the complete 50-cell damage
            // radius plus a six-cell push margin, leaving protected objects in unused corners intact.
            for (int pass = 0; pass < 2; pass++)
            foreach (IntVec3 corner in candidates.Distinct())
            {
                CellRect candidate = new CellRect(corner.x, corner.z, size, size);
                IntVec3 candidateCenter = corner + new IntVec3(56, 0, 56);
                if (pass == 0 ? protectedAreas.Any(p => p.minX <= candidate.maxX && p.maxX >= candidate.minX &&
                    p.minZ <= candidate.maxZ && p.maxZ >= candidate.minZ) : !DiskSafe(candidateCenter, protectedAreas)) continue;
                arena = candidate; center = candidateCenter;
                ClearCells(pass == 0 ? arena : GenRadial.RadialCellsAround(center, 56f, true).Where(c => c.InBounds(map)));
                Check(true, "safe full-radius arena prepared", $"center={center}; footprint={(pass == 0 ? "114-square" : "56-radius disk")}; retained originals={displaced.Count}");
                return true;
            }
            return false;
        }

        private List<CellRect> ProtectedAreas() => map.listerThings.AllThings
            .Where(t => t.Spawned && (t is Pawn pawn && !(pawn.Faction == null && pawn.RaceProps.Animal) ||
                t is Corpse || t is Building && t.Faction != null || t is Fire))
            .Select(t => t.OccupiedRect()).ToList();
        private string ArenaCounts() => $"mapSize={map.Size}; protectedPawns={map.listerThings.AllThings.OfType<Pawn>().Count(p => !(p.Faction == null && p.RaceProps.Animal))}; " +
            $"corpses={map.listerThings.AllThings.OfType<Corpse>().Count()}; fires={map.listerThings.AllThings.OfType<Fire>().Count()}; " +
            $"factionBuildings={map.listerThings.AllThings.OfType<Building>().Count(b => b.Faction != null)}; ambientBuildings={map.listerThings.AllThings.OfType<Building>().Count(b => b.Faction == null)}";
        private bool DiskSafe(IntVec3 point, List<CellRect> protectedAreas) => !protectedAreas.Any(p =>
        {
            int dx = point.x-Mathf.Clamp(point.x, p.minX, p.maxX);
            int dz = point.z-Mathf.Clamp(point.z, p.minZ, p.maxZ);
            return dx*dx+dz*dz <= 56*56;
        });
        private void ClearCells(IEnumerable<IntVec3> cells)
        {
            foreach (IntVec3 cell in cells)
            {
                if (!terrain.ContainsKey(cell)) terrain[cell] = cell.GetTerrain(map);
                foreach (Thing thing in cell.GetThingList(map).ToList())
                    if (thing.Spawned)
                    {
                        displaced.Add(Tuple.Create(thing, thing.Position, thing.Rotation));
                        thing.DeSpawn(DestroyMode.Vanish);
                    }
                map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
            }
        }
        private bool PrepareEdge()
        {
            List<CellRect> protectedAreas = ProtectedAreas();
            for (int coordinate = 57; coordinate < Mathf.Max(map.Size.x, map.Size.z)-57; coordinate += 4)
            foreach (IntVec3 point in new[] { new IntVec3(1, 0, coordinate), new IntVec3(map.Size.x-2, 0, coordinate),
                new IntVec3(coordinate, 0, 1), new IntVec3(coordinate, 0, map.Size.z-2) })
            {
                if (!point.InBounds(map) || !DiskSafe(point, protectedAreas)) continue;
                edge = point;
                ClearCells(GenRadial.RadialCellsAround(edge, 56f, true).Where(c => c.InBounds(map)));
                return true;
            }
            return false;
        }

        private Pawn PawnAt(IntVec3 cell, Faction faction, bool animal = false)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(animal ? PawnKindDefOf.Thrumbo : PawnKindDefOf.Colonist,
                faction, forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true, mustBeCapableOfViolence: true));
            if (pawn.Faction != faction) pawn.SetFaction(faction);
            foreach (Hediff injury in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList()) pawn.health.RemoveHediff(injury);
            if (animal) pawn.health.AddHediff(unarmored);
            fixtures.Add(pawn); GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish); return pawn;
        }

        private Pawn Caster(IntVec3 cell, bool eye = true)
        {
            Pawn pawn = PawnAt(cell, Faction.OfPlayer);
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = false; affinity.primary = (int)ChakraNature.Earth;
            affinity.innate = new List<int> { 0, 1, 2, 3, 4 }; affinity.acquired.Clear();
            ChakraUtility.Ensure(pawn); ChakraUtility.Comp(pawn).chakra = 10000f;
            if (pawn.drafter != null) pawn.drafter.Drafted = true;
            if (eye)
            {
                Type utility = AccessTools.TypeByName("SharinganCybernetics.SharinganAbilityUtility");
                FieldInfo suppression = AccessTools.Field(utility, "SuppressCloneSetup");
                bool old = (bool)suppression.GetValue(null);
                Hediff rinnegan;
                suppression.SetValue(null, true);
                try { rinnegan = pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_RinneganHediff"),
                    pawn.RaceProps.body.AllParts.First(p => p.def.defName == "Eye")); }
                finally { suppression.SetValue(null, old); }
                HediffComp comp = ((HediffWithComps)rinnegan).comps.First(c => c.GetType().Name == "HediffComp_Rinnegan");
                comp.GetType().GetMethods().Single(m => m.Name == "InitializeFrom" &&
                    m.GetParameters()[0].ParameterType.Name == "HediffComp_MangekyoTechnique").Invoke(comp, new object[] { null });
                Power(pawn, 400f);
            }
            pawn.psychicEntropy?.OffsetPsyfocusDirectly(-1f);
            return pawn;
        }

        private HediffComp Ocular(Pawn pawn) => pawn.health.hediffSet.hediffs.OfType<HediffWithComps>()
            .SelectMany(h => h.comps).First(c => c.GetType().Name == "HediffComp_OcularPower");
        private float Power(Pawn pawn) => (float)AccessTools.Field(Ocular(pawn).GetType(), "power").GetValue(Ocular(pawn));
        private void Power(Pawn pawn, float value) => AccessTools.Field(Ocular(pawn).GetType(), "power").SetValue(Ocular(pawn), value);
        private Ability AbilityFor(Pawn pawn, bool give = false)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamed(AbilityId);
            if (give) pawn.abilities.GainAbility(def);
            return pawn.abilities.GetAbility(def);
        }
        private bool Activate(Ability ability, IntVec3 target) => ability.Activate(new LocalTargetInfo(target), new LocalTargetInfo(target));
        private object Field(object state, string name) => AccessTools.Field(state.GetType(), name).GetValue(state);
        private int IntField(object state, string name) => Convert.ToInt32(Field(state, name));
        private HashSet<int> Affected(object state) => (HashSet<int>)Field(state, "affected");
        private void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                Find.TickManager.DebugSetTicksGame(++simulatedTick);
                meteorComponent.MapComponentTick();
                map.flecks.FleckManagerTick();
            }
        }
        private Thing Wall(IntVec3 cell, bool durable = false)
        {
            Thing wall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
            if (durable) wall.HitPoints = wall.MaxHitPoints * 100;
            GenSpawn.Spawn(wall, cell, map, WipeMode.Vanish); return wall;
        }
        private float Injury(Pawn pawn) => pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);

        private void TestActivation()
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamed(AbilityId);
            Pawn plain = Caster(center + new IntVec3(-32, 0, -5), false);
            Ability wrongEye = AbilityFor(plain, true);
            Check(wrongEye.GizmoDisabled(out string missingEye) && !Activate(wrongEye, center) && Meteors.Count == 0,
                "missing Rinnegan rejects real activation", $"reason={missingEye ?? "none"}");
            Pawn caster = Caster(center + new IntVec3(-32, 0, 0));
            Ability ability = AbilityFor(caster);
            Check(ability != null && def.level == 0 && !caster.health.hediffSet.hediffs.Any(h => h.def.defName == "PsychicAmplifier") &&
                !ability.GizmoDisabled(out _), "Rinnegan auto-syncs usable level-zero ability without psylink", "no manual GainAbility for Rinnegan caster");
            Check(Mathf.Abs(def.verbProperties.range-69.9f) < .01f && Mathf.Abs(def.verbProperties.warmupTime-3f) < .001f,
                "target picker range and cast warmup", $"range={def.verbProperties.range}; warmup={def.verbProperties.warmupTime}");
            ChakraUtility.Comp(caster).chakra = 0f;
            Check(ability.GizmoDisabled(out _) && !Activate(ability, center) && Meteors.Count == 0 && Mathf.Abs(Power(caster)-400f) < .001f,
                "insufficient chakra blocks cast without ocular payment", "zero chakra; full ocular reserve");
            ChakraUtility.Comp(caster).chakra = 10000f; Power(caster, 0f);
            Check(ability.GizmoDisabled(out _) && !Activate(ability, center) && Meteors.Count == 0 && ChakraUtility.Comp(caster).chakra == 10000f,
                "insufficient ocular reserve blocks cast without chakra payment", "zero ocular reserve and psyfocus");
            Power(caster, 400f);
            float chakra = ChakraUtility.Comp(caster).chakra;
            Check(!Activate(ability, IntVec3.Invalid) && Meteors.Count == 0 && ChakraUtility.Comp(caster).chakra == chakra,
                "invalid target rejects real activation before payment", "out-of-map target");
            bool activated = Activate(ability, center);
            float spent = chakra-ChakraUtility.Comp(caster).chakra;
            Check(activated && Meteors.Count == 1 && Mathf.Abs(spent-120f*NinjutsuBalance.S.chakraCost) < .01f &&
                Mathf.Abs(Power(caster)-280f) < .01f && ability.CooldownTicksRemaining == 18000,
                "real activation pays once and starts configured cooldown", $"activated={activated}; chakraSpent={spent}; ocular={Power(caster)}; cooldown={ability.CooldownTicksRemaining}");
            float after = ChakraUtility.Comp(caster).chakra;
            Check(!Activate(ability, center) && Meteors.Count == 1 && ChakraUtility.Comp(caster).chakra == after && Mathf.Abs(Power(caster)-280f) < .01f,
                "duplicate descending meteor cannot charge twice", "repeat actual Activate while descending");
            Step(400);
            CleanCase();
            Pawn exact = Caster(center + new IntVec3(-32, 0, 0));
            ChakraUtility.Comp(exact).chakra = 120f*NinjutsuBalance.S.chakraCost; Power(exact, 120f);
            Ability exactAbility = AbilityFor(exact);
            bool exactActivated = Activate(exactAbility, center);
            Check(exactActivated && Meteors.Count == 1 && IntField(Meteors[0], "phase") == 0 &&
                ChakraUtility.Comp(exact).chakra < .01f && Power(exact) < .01f && exactAbility.CooldownTicksRemaining == 18000,
                "exactly one cast of resources still completes actual activation", $"activated={exactActivated}; states={Meteors.Count}; chakra={ChakraUtility.Comp(exact).chakra}; ocular={Power(exact)}");
            Step(400);
        }

        private void TestImpactAndWave()
        {
            Pawn caster = Caster(center + new IntVec3(-32, 0, 0));
            Pawn victim = PawnAt(center + new IntVec3(6, 0, 2), null, true);
            Thing core = Wall(center + new IntVec3(4, 0, 0));
            Thing near = Wall(center + new IntVec3(27, 0, 0), true);
            Thing far = Wall(center + new IntVec3(40, 0, 0), true);
            Thing outside = Wall(center + new IntVec3(55, 0, 0));
            int nearBefore = near.HitPoints, farBefore = far.HitPoints, outsideBefore = outside.HitPoints;
            Thing steel = ThingMaker.MakeThing(ThingDefOf.Steel); steel.stackCount = 29;
            GenSpawn.Spawn(steel, center + new IntVec3(30, 0, 3), map, WipeMode.Vanish);
            int steelId = steel.thingIDNumber; IntVec3 steelBefore = steel.Position;
            int steelRing = Mathf.CeilToInt(steelBefore.DistanceTo(center));
            int push = Mathf.RoundToInt(16f*Mathf.Lerp(1f, .3f, steelRing/50f));
            IntVec3 collision = steelBefore + ((steelBefore-center).ToVector3().normalized*push).ToIntVec3();
            Thing otherSteel = ThingMaker.MakeThing(ThingDefOf.Steel); otherSteel.stackCount = 17;
            GenSpawn.Spawn(otherSteel, collision, map, WipeMode.Vanish);
            int otherSteelId = otherSteel.thingIDNumber;
            float victimBefore = Injury(victim), casterBefore = Injury(caster);
            Check(Activate(AbilityFor(caster), center), "impact fixture actual Ability.Activate", $"target={center}");
            object state = Meteors[0];
            Step(179);
            Check(!core.Destroyed && core.HitPoints == core.MaxHitPoints && Injury(victim) == victimBefore &&
                near.HitPoints == nearBefore && IntField(state, "phase") == 0 && IntField(state, "age") == 179,
                "180-tick descent causes no premature damage", "core building, living target and far wave target untouched at 179");
            Step(1);
            Check(core.Destroyed && (victim.Dead || Injury(victim) > victimBefore) && IntField(state, "phase") == 1,
                "landing damages actual core building and living target", $"coreDestroyed={core.Destroyed}; victimDead={victim.Dead}; injuries={Injury(victim):0.###}");
            Check(near.HitPoints == nearBefore && far.HitPoints == farBefore && outside.HitPoints == outsideBefore,
                "outer shockwave is delayed until its expanding front arrives", "27/40/55-cell targets untouched at core impact");
            Check(map.listerThings.AllThings.Any(t => !originals.Contains(t) && t.def.defName.IndexOf("Chunk", StringComparison.OrdinalIgnoreCase) >= 0),
                "landing leaves native rock chunks", "new residual rock objects present");
            Step(56); SaveFields(state, caster);
            Step(24);
            int farAfter = far.HitPoints;
            Check(near.HitPoints < nearBefore && farAfter < farBefore && nearBefore-near.HitPoints > farBefore-farAfter,
                "real distant wave damage decreases with distance", $"27-cell damage={nearBefore-near.HitPoints}; 40-cell damage={farBefore-farAfter}");
            Check(Affected(state).Contains(far.thingIDNumber), "far target enters persisted once-hit set", $"affectedIDs={Affected(state).Count}");
            Step(30);
            Check(far.HitPoints == farAfter, "one expanding wave never hits the same surviving object twice", $"hp={farAfter}->{far.HitPoints}");
            Check(!outside.Destroyed && outside.HitPoints == outsideBefore, "outside 50-cell wave stays untouched", "target distance=55");
            Check(!caster.Dead && Injury(caster) == casterBefore, "caster remains immune to own core and wave", $"caster distance=32; injury={Injury(caster):0.###}");
            Check(!steel.Destroyed && steel.Spawned && steel.Map == map && steel.thingIDNumber == steelId && steel.stackCount == 29 &&
                steel.Position.DistanceTo(center) > steelBefore.DistanceTo(center), "loose material moves outward with exact identity and quantity", $"id={steelId}; stack={steel.stackCount}; position={steelBefore}->{steel.Position}");
            Check(!steel.Destroyed && !otherSteel.Destroyed && steel.Spawned && otherSteel.Spawned &&
                otherSteel.thingIDNumber == otherSteelId && otherSteel.stackCount == 17 && steel.stackCount+otherSteel.stackCount == 46,
                "same-material collision preserves both original stacks", $"first destination={collision}; IDs={steelId}/{otherSteelId}; quantities={steel.stackCount}/{otherSteel.stackCount}");
            Check(Meteors.Count == 0, "completed meteor cleans its production state", "core and full 50-cell wave completed");
        }

        private void SaveFields(object state, Pawn caster)
        {
            string path = Path.Combine(GenFilePaths.SaveDataFolderPath, "TengaiFixture.xml");
            List<Ideo> fixtureIdeos = new[] { caster.Ideo }.Where(i => i != null).ToList();
            try
            {
                Scribe.saver.InitSaving(path, "TengaiFixture");
                Scribe_Deep.Look(ref caster, "fixtureCaster");
                Scribe_Collections.Look(ref fixtureIdeos, "fixtureIdeos", LookMode.Deep);
                meteorComponent.ExposeData(); Scribe.saver.FinalizeSaving();
                var xml = new XmlDocument(); xml.Load(path);
                XmlNode meteor = xml.SelectSingleNode("//tengaiMeteors/li");
                bool valid = meteor != null && meteor.SelectSingleNode("caster")?.InnerText == caster.GetUniqueLoadID() &&
                    meteor.SelectSingleNode("target") != null && IntVec3.FromString(meteor.SelectSingleNode("target").InnerText) == (IntVec3)Field(state, "target") &&
                    meteor.SelectSingleNode("age")?.InnerText == IntField(state, "age").ToString() &&
                    meteor.SelectSingleNode("phase")?.InnerText == "1" && meteor.SelectSingleNode("radius")?.InnerText == IntField(state, "radius").ToString() &&
                    meteor.SelectNodes("affectedIDs/li").Count == Affected(state).Count && Affected(state).Count > 0;
                Check(valid, "mid-wave save retains reference, coordinates, timing, phase, radius and once-hit IDs", $"isolated XML; liveRadius={IntField(state, "radius")}; affected={Affected(state).Count}");
            }
            finally { if (Scribe.mode != LoadSaveMode.Inactive) Scribe.ForceStop(); }
        }

        private void TestCancellation()
        {
            Pawn caster = Caster(center + new IntVec3(-32, 0, 0)); Thing wall = Wall(center);
            int before = wall.HitPoints;
            Activate(AbilityFor(caster), center); Step(90);
            foreach (Hediff eye in caster.health.hediffSet.hediffs.Where(h => h.def.defName == "SC_RinneganHediff").ToList()) caster.health.RemoveHediff(eye);
            Step(310);
            Check(Meteors.Count == 0 && !wall.Destroyed && wall.HitPoints == before && AbilityFor(caster) == null,
                "removing the last Rinnegan cancels a descending meteor", "real RemoveHediff at descent tick 90; target unharmed");
        }

        private void TestCloneProtection()
        {
            Pawn caster = Caster(center + new IntVec3(-32, 0, 0));
            Pawn ally = PawnAt(center + new IntVec3(4, 0, 0), Faction.OfPlayer);
            Pawn waveAlly = PawnAt(center + new IntVec3(32, 0, 0), Faction.OfPlayer);
            Pawn original = PawnAt(center + new IntVec3(8, 0, 0), Faction.OfPlayer);
            caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NS_ShadowCloneMarker")).TryGetComp<HediffComp_ShadowClone>().SetSource(original);
            float first = Injury(ally), second = Injury(waveAlly), body = Injury(original);
            IntVec3 firstPosition = ally.Position, secondPosition = waveAlly.Position;
            bool activated = Activate(AbilityFor(caster), center); Step(400);
            Check(activated && !ally.Dead && !waveAlly.Dead && !original.Dead && Injury(ally) == first && Injury(waveAlly) == second &&
                Injury(original) == body && ally.Position == firstPosition && waveAlly.Position == secondPosition,
                "shadow-clone meteor protects original and all friendly pawns", "core/wave allies retain health and position");
        }

        private void TestEdge()
        {
            if (!PrepareEdge()) { Check(false, "safe full-radius boundary fixture", "all map boundaries intersect protected original objects"); return; }
            IntVec3 inward = new IntVec3(edge.x == 1 ? 1 : -1, 0, edge.z == 1 ? 1 : -1);
            Pawn caster = Caster(edge + inward*20); Thing wall = Wall(edge + inward*8);
            bool activated = Activate(AbilityFor(caster), edge); Step(400);
            Check(activated && wall.Destroyed && Meteors.Count == 0 && !caster.Dead &&
                map.listerThings.AllThings.Where(t => !originals.Contains(t)).All(t => t.Position.InBounds(map)),
                "map-edge core, debris and 50-cell wave clip safely", $"target={edge}; actual component completed without out-of-bounds objects");
        }

        private void StartVisual()
        {
            Pawn caster = Caster(center + new IntVec3(-32, 0, 0));
            caster.Name = new NameTriple("天碍震星演示", "轮回眼", "陨石");
            Wall(center); Wall(center + new IntVec3(32, 0, 0));
            Ability ability = AbilityFor(caster);
            if (!Activate(ability, center)) throw new InvalidOperationException("Visual meteor failed to activate.");
            visualDescentPaused = visualWavePaused = false;
            Find.CameraDriver?.JumpToCurrentMapLoc(center.ToVector3Shifted());
            Log.Message($"[TengaiTest] VISUAL READY caster={caster.thingIDNumber} at {caster.Position}; impact={center}; descent=180 ticks; paused, unpause to observe; isolated fixtures restore after wave finishes.");
        }

        private void CleanCase()
        {
            if (meteorComponent != null && meteorField != null) Meteors.Clear();
            foreach (Pawn pawn in fixtures)
            {
                if (pawn.Corpse != null && !pawn.Corpse.Destroyed) pawn.Corpse.Destroy(DestroyMode.Vanish);
                if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
            }
            fixtures.Clear();
            if (originals.Count > 0)
                foreach (Thing thing in map.listerThings.AllThings.ToList())
                    if (!originals.Contains(thing) && !thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
        }
        private void RestoreArena()
        {
            foreach (var entry in terrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
            foreach (var entry in displaced)
                if (!entry.Item1.Destroyed && !entry.Item1.Spawned) GenSpawn.Spawn(entry.Item1, entry.Item2, map, entry.Item3, WipeMode.Vanish);
            terrain.Clear(); displaced.Clear();
        }
        private void RestoreComponent()
        {
            if (meteorComponent != null && meteorField != null && originalMeteors != null) meteorField.SetValue(meteorComponent, originalMeteors);
        }
        private void Check(bool success, string name, string detail)
        {
            if (success) passed++; else failed++;
            Log.Message($"[TengaiTest] {(success ? "PASS" : "FAIL")} {name}: {detail}");
        }
    }
}
