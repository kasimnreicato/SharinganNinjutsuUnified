using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // Opt-in integration fixtures only. Ordinary colonies never run these tests.
    public sealed class MapComponent_CloneSafetyDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed, tick;
        private IntVec3 origin;
        private Faction allyFaction;
        private readonly List<Pawn> pawns = new List<Pawn>();
        private readonly HashSet<Thing> originals = new HashSet<Thing>();
        private readonly Dictionary<Thing, IntVec3> displaced = new Dictionary<Thing, IntVec3>();
        private readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();
        private readonly Dictionary<FieldInfo, Tuple<MapComponent, object>> queues = new Dictionary<FieldInfo, Tuple<MapComponent, object>>();
        private readonly Dictionary<FactionRelation, Tuple<int, FactionRelationKind>> relations = new Dictionary<FactionRelation, Tuple<int, FactionRelationKind>>();
        private readonly List<object> selection = new List<object>();
        private MapComponent_FireWindArts fireWind;
        private MapComponent_EarthWaterArts earthWater;
        private MapComponent_LightningArts lightning;
        private static readonly BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly MethodInfo FireTick = typeof(Fire).GetMethod("TickInterval", Fields);
        private static readonly MethodInfo ProjectileTick = typeof(Projectile).GetMethod("TickInterval", Fields);
        private static readonly MethodInfo ExplosionTick = typeof(Explosion).GetMethod("Tick", Fields | BindingFlags.Public);
        private static readonly string[] HarmfulStatuses = { "NS_ElementalBurn", "NS_ElementalBleeding", "NS_ElementalParalysis", "NS_CircuitShutdown", "NS_EarthPrison", "NS_WaterPrison" };
        private static readonly HediffDef UnarmoredFixture = new HediffDef
        {
            defName = "NS_CloneSafetyUnarmoredFixture", label = "unarmored clone safety test target",
            hediffClass = typeof(Hediff), isBad = false,
            stages = new List<HediffStage> { new HediffStage { statOffsets = new List<StatModifier> {
                new StatModifier { stat = StatDefOf.ArmorRating_Sharp, value = -10f },
                new StatModifier { stat = StatDefOf.ArmorRating_Blunt, value = -10f },
                new StatModifier { stat = StatDefOf.ArmorRating_Heat, value = -10f }
            } } }
        };

        public MapComponent_CloneSafetyDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            NinjutsuSystem.NinjaLaunchArguments216.Passed("clone-safety-test") &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase);
        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if (ran || !Permitted || Find.CurrentMap != map || Find.TickManager == null) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 10f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true; Run();
        }
        private void Run()
        {
            int oldTick = Find.TickManager.TicksGame; tick = oldTick;
            foreach (Thing thing in map.listerThings.AllThings) originals.Add(thing);
            selection.AddRange(Find.Selector.SelectedObjects);
            Find.TickManager.Pause();
            Log.Message("[CloneSafetyTest] BEGIN real clone elemental effects, native explosion/fire, and ordinary formation jobs; colony paused; no save writes.");
            try
            {
                if (!PrepareArena()) { Check(false, "arena", "no safe empty test area"); return; }
                fireWind = map.GetComponent<MapComponent_FireWindArts>();
                earthWater = map.GetComponent<MapComponent_EarthWaterArts>();
                lightning = map.GetComponent<MapComponent_LightningArts>();
                foreach (MapComponent component in new MapComponent[] { fireWind, earthWater, lightning,
                    map.GetComponent<MapComponent_NinjutsuEffects>(), map.GetComponent<MapComponent_FiveElementCasting>(),
                    map.GetComponent<MapComponent_ShadowCloneSequence>(), map.GetComponent<MapComponent_ShadowCloneCombat>(),
                    map.GetComponent<MapComponent_ShadowCloneFireSafety>() })
                    foreach (FieldInfo field in component.GetType().GetFields(Fields))
                        if (typeof(IList).IsAssignableFrom(field.FieldType) || typeof(IDictionary).IsAssignableFrom(field.FieldType))
                        { queues[field] = Tuple.Create(component, field.GetValue(component)); field.SetValue(component, Activator.CreateInstance(field.FieldType)); }
                PrepareAlly();
                Rand.PushState(2601003);
                try
                {
                    TestProtectedRelations(); ClearCase();
                    TestFire(); ClearCase();
                    TestWind(); ClearCase();
                    TestWater(); ClearCase();
                    TestLightning(); ClearCase();
                    TestNativeExplosion(); ClearCase();
                    TestNativeFlameExplosion(); ClearCase();
                    TestNativeFire(); ClearCase();
                    TestUnchangedCombat(); ClearCase();
                    TestFormation(); ClearCase();
                }
                finally { Rand.PopState(); }
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                ClearCase();
                foreach (var saved in queues) saved.Key.SetValue(saved.Value.Item1, saved.Value.Item2);
                foreach (var saved in terrain) map.terrainGrid.SetTerrain(saved.Key, saved.Value);
                foreach (var saved in displaced) if (!saved.Key.Destroyed && !saved.Key.Spawned) GenSpawn.Spawn(saved.Key, saved.Value, map, WipeMode.Vanish);
                foreach (var saved in relations) { saved.Key.baseGoodwill = saved.Value.Item1; saved.Key.kind = saved.Value.Item2; }
                Find.TickManager.DebugSetTicksGame(oldTick); Find.TickManager.Pause();
                Find.Selector.ClearSelection();
                foreach (object item in selection) if (!(item is Thing t) || (t.Spawned && !t.Destroyed)) Find.Selector.Select(item);
                Find.ColonistBar?.MarkColonistsDirty();
                Log.Message($"[CloneSafetyTest] SUMMARY pass={passed} fail={failed}; fixtures cleaned, terrain/relations/queues/tick restored; paused; save not written.");
            }
        }
        private bool PrepareArena()
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 75f, true))
            {
                if (!cell.InBounds(map) || map.mapPawns.AllPawnsSpawned.Any(p => p.Faction == Faction.OfPlayer && p.Position.DistanceTo(cell) < 25f)) continue;
                List<IntVec3> cells = GenRadial.RadialCellsAround(cell, 18f, true).ToList();
                // Mountain quicktests rarely have a naturally open large circle.
                // In this disposable profile, preserve/despawn natural rocks and
                // plants instead of requiring a special map seed. Colony pawns,
                // corpses, constructed buildings and existing fires are excluded.
                if (cells.Any(c => !c.InBounds(map) || c.GetThingList(map).Any(t => t is Pawn || t is Corpse ||
                    t is Building && !(t is Mineable) || t is Fire))) continue;
                origin = cell;
                foreach (IntVec3 c in cells)
                {
                    terrain[c] = c.GetTerrain(map); map.terrainGrid.SetTerrain(c, TerrainDefOf.Soil);
                    foreach (Thing thing in c.GetThingList(map).ToList())
                        if (thing.Spawned && !(thing is Mote)) { displaced[thing] = c; thing.DeSpawn(DestroyMode.Vanish); }
                }
                return true;
            }
            return false;
        }
        private void PrepareAlly()
        {
            allyFaction = Find.FactionManager.AllFactions.FirstOrDefault(f => f != Faction.OfPlayer && f.HasGoodwill && !f.def.hidden && f.def.humanlikeFaction);
            if (allyFaction == null) throw new InvalidOperationException("No diplomatic faction available for allied fixture.");
            foreach (FactionRelation relation in new[] { allyFaction.RelationWith(Faction.OfPlayer), Faction.OfPlayer.RelationWith(allyFaction) })
            { relations[relation] = Tuple.Create(relation.baseGoodwill, relation.kind); relation.baseGoodwill = 100; relation.kind = FactionRelationKind.Ally; }
        }
        private Pawn PawnAt(IntVec3 cell, Faction faction = null, bool toughEnemy = false)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(toughEnemy ? PawnKindDefOf.Thrumbo : PawnKindDefOf.Colonist,
                faction ?? Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                forceNoIdeo: true, forceNoGear: true, allowAddictions: false, forbidAnyTitle: true, mustBeCapableOfViolence: true));
            pawns.Add(pawn);
            if (faction != null && pawn.Faction != faction) pawn.SetFaction(faction);
            if (toughEnemy) pawn.health.AddHediff(UnarmoredFixture);
            if (!toughEnemy)
            {
                var affinity = ChakraAffinityUtility.Ensure(pawn); affinity.initialized = true; affinity.noChakra = false;
                affinity.primary = -1; affinity.innate = new List<int> { 0, 1, 2, 3, 4 }; affinity.acquired.Clear(); affinity.practice.Clear();
                ChakraUtility.Ensure(pawn);
                ChakraUtility.Comp(pawn).EnsureNinjutsuLevel(20);
                pawn.skills.GetSkill(SkillDefOf.Intellectual).levelInt = 20;
            }
            GenSpawn.Spawn(pawn, cell, map, WipeMode.Vanish);
            if (ChakraUtility.Comp(pawn) is HediffComp_Chakra comp) comp.chakra = 10000f;
            return pawn;
        }
        private Pawn CloneAt(Pawn source, IntVec3 cell)
        {
            Pawn clone = ShadowCloneUtility.Create(source);
            if (clone == null) throw new InvalidOperationException("Real shadow clone creation returned null.");
            pawns.Add(clone); clone.jobs.StopAll(); clone.Position = cell;
            if (ChakraUtility.Comp(clone) is HediffComp_Chakra comp) comp.chakra = 10000f;
            return clone;
        }
        private FixtureGroup Group()
        {
            Pawn source = PawnAt(origin + new IntVec3(2, 0, 0));
            Pawn caster = CloneAt(source, origin);
            Pawn sibling = CloneAt(source, origin + new IntVec3(3, 0, 1));
            Pawn otherSource = PawnAt(origin + new IntVec3(2, 0, -3));
            Pawn otherClone = CloneAt(otherSource, origin + new IntVec3(4, 0, -1));
            Pawn ordinary = PawnAt(origin + new IntVec3(5, 0, 0));
            Pawn ally = PawnAt(origin + new IntVec3(6, 0, 1), allyFaction);
            Pawn alliedAnimal = PawnAt(origin + new IntVec3(4, 0, 2), Faction.OfPlayer, true);
            Pawn enemy = PawnAt(origin + new IntVec3(9, 0, 0), Faction.OfAncientsHostile, true);
            return new FixtureGroup { source = source, caster = caster, enemy = enemy,
                friendly = new List<Pawn> { caster, source, sibling, otherClone, ordinary, ally, alliedAnimal } };
        }
        private sealed class FixtureGroup { internal Pawn source, caster, enemy; internal List<Pawn> friendly; }
        private sealed class Snapshot
        {
            internal readonly Pawn pawn; internal readonly IntVec3 cell; internal readonly float injury;
            internal readonly int harmful; internal readonly bool burning, stunned;
            internal Snapshot(Pawn p) { pawn = p; cell = p.Position; injury = Injury(p); harmful = Harmful(p); burning = p.IsBurning(); stunned = p.stances?.stunner?.Stunned == true; }
            internal bool Unchanged => pawn.Spawned && !pawn.Dead && !pawn.Destroyed && pawn.Position == cell &&
                Mathf.Abs(Injury(pawn) - injury) < .001f && Harmful(pawn) == harmful && pawn.IsBurning() == burning && (pawn.stances?.stunner?.Stunned == true) == stunned;
            internal string Detail => $"pawn={pawn.LabelShort}/{pawn.thingIDNumber}; spawned={pawn.Spawned}; cell={cell}->{pawn.Position}; injury={injury:0.###}->{Injury(pawn):0.###}; bad-status={harmful}->{Harmful(pawn)}; burning={burning}->{pawn.IsBurning()}; stunned={stunned}->{pawn.stances?.stunner?.Stunned}";
        }
        private static float Injury(Pawn p) => p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);
        private static int Harmful(Pawn p) => p.health.hediffSet.hediffs.Count(h => HarmfulStatuses.Contains(h.def.defName));
        private static List<Snapshot> Save(FixtureGroup group) => group.friendly.Select(p => new Snapshot(p)).ToList();
        private void CheckFriendly(List<Snapshot> saved, string label)
        { Check(saved.All(s => s.Unchanged), label, string.Join(" | ", saved.Where(s => !s.Unchanged).Select(s => s.Detail).DefaultIfEmpty("all protected pawns alive, unmoved, no injuries/burn/bleeding/paralysis"))); }
        private void Step(int count, bool projectile = false)
        {
            for (int n = 0; n < count; n++)
            {
                Find.TickManager.DebugSetTicksGame(++tick);
                fireWind.MapComponentTick(); earthWater.MapComponentTick(); lightning.MapComponentTick();
                if (projectile) foreach (Projectile shot in map.listerThings.AllThings.OfType<Projectile>().Where(t => !originals.Contains(t)).ToList())
                    if (shot.Spawned && !shot.Destroyed) ProjectileTick.Invoke(shot, new object[] { 1 });
                map.flecks.FleckManagerTick();
            }
        }
        private void TestProtectedRelations()
        {
            FixtureGroup g = Group();
            Check(g.friendly.All(p => ShadowCloneNinjutsuSafety.Protects(g.caster, p)) && !ShadowCloneNinjutsuSafety.Protects(g.caster, g.enemy),
                "real clone ally classification", "caster/self, original, same-source clone, different-source clone, ordinary same-faction pawn, allied faction, player animal; enemy excluded");
            var saved = Save(g);
            foreach (Pawn friend in g.friendly)
            {
                bool connected = FiveElementUtility.Hit(friend, g.caster, "NS_FlameBullet", ChakraNature.Fire, DamageDefOf.Flame, 20f, 1f);
                Check(!connected, "protected elemental hit returns false " + friend.thingIDNumber, "prevents callers adding statuses or consuming collision hit slots");
                FiveElementUtility.Burn(friend, g.caster, 4f); FiveElementUtility.Paralyze(friend, g.caster, 300);
                FiveElementUtility.AddStatus(friend, "NS_ElementalBleeding", 600, 2f, g.caster);
            }
            CheckFriendly(saved, "protected direct status applications");
            ThingDef ninjaProjectile = DefDatabase<ThingDef>.GetNamed("NS_GreatFireballProjectile");
            NinjutsuCastFeedback.BeginCustom(g.source, "NS_GroundLightning");
            for (int i = 0; i < 20; i++)
                g.source.TakeDamage(new DamageInfo(DamageDefOf.Flame, 5f, 1f, -1f, g.caster, weapon: ninjaProjectile));
            Check(!NinjutsuCastState.Interrupted(g.source) && NinjutsuCastFeedback.CurrentAbility(g.source) == "NS_GroundLightning" && saved[1].Unchanged,
                "blocked raw ninja damage does not interrupt allied charge", "twenty real TakeDamage attempts with NS projectile weapon metadata; charge and body untouched");
        }
        private void TestFire()
        {
            FixtureGroup g = Group(); var saved = Save(g); float before = Injury(g.enemy);
            fireWind.Ring(g.caster, "NS_FireDragonClaw", ChakraNature.Fire, 8f, 12f, 1f, true);
            CheckFriendly(saved, "actual fire claw area path protects all allies");
            Check(Injury(g.enemy) > before && g.enemy.health.hediffSet.hediffs.Any(h => h.def.defName == "NS_ElementalBurn"),
                "actual fire claw damages and burns enemy", $"injury={before:0.###}->{Injury(g.enemy):0.###}");
            fireWind.Launch(g.caster, "NS_FlameBullet", g.friendly[4].Position, g.friendly[4], 0, tick);
            Step(30);
            CheckFriendly(saved, "fire missile and landing field protect explicitly targeted ally and bystanders");
        }
        private void TestWind()
        {
            FixtureGroup g = Group(); var saved = Save(g); IntVec3 enemyBefore = g.enemy.Position; float injury = Injury(g.enemy);
            fireWind.Launch(g.caster, "NS_VacuumBullets", origin + new IntVec3(16, 0, 0), null, 0, tick);
            Step(45);
            CheckFriendly(saved, "actual vacuum cutting and carry leave all allies unmoved");
            Check(Injury(g.enemy) > injury && g.enemy.Position != enemyBefore,
                "vacuum still cuts and carries enemy", $"injury={injury:0.###}->{Injury(g.enemy):0.###}; cell={enemyBefore}->{g.enemy.Position}");
        }
        private void TestWater()
        {
            FixtureGroup g = Group(); var saved = Save(g);
            foreach (Pawn friend in g.friendly.Where(p => p != g.caster)) EarthWaterArts.Cast(g.caster, "NS_WaterCuttingWave", new LocalTargetInfo(friend));
            CheckFriendly(saved, "water cutting explicit allies gain no injury or bleed");
            float injury = Injury(g.enemy); IntVec3 cell = g.enemy.Position;
            EarthWaterArts.Cast(g.caster, "NS_GreatWaterfall", new LocalTargetInfo(g.enemy)); Step(50);
            CheckFriendly(saved, "actual waterfall crest and impact do not push or hurt allies");
            Check(Injury(g.enemy) > injury && g.enemy.Position != cell,
                "waterfall still damages and pushes enemy", $"injury={injury:0.###}->{Injury(g.enemy):0.###}; cell={cell}->{g.enemy.Position}");
        }
        private void TestLightning()
        {
            FixtureGroup g = Group(); var saved = Save(g);
            foreach (Pawn friend in g.friendly) LightningArts.Strike(friend, g.caster, "NS_LightningPulse", 20f, 300, false, 1f, tick);
            CheckFriendly(saved, "lightning direct path adds no burn paralysis or stun to allies");
            TerrainDef metal = DefDatabase<TerrainDef>.GetNamedSilentFail("MetalTile");
            if (metal == null) { Check(false, "metal conductive fixture", "MetalTile terrain missing"); return; }
            for (int x = 0; x <= 10; x++) map.terrainGrid.SetTerrain(origin + new IntVec3(x, 0, 0), metal);
            float injury = Injury(g.enemy);
            LightningArts.Conduct(g.caster, "NS_FalseDarkness", new[] { origin }, new HashSet<Thing>(), 9f, 120, tick, 30, false);
            CheckFriendly(saved, "actual metal conduction protects same and allied faction pawns");
            Check(Injury(g.enemy) > injury && g.enemy.health.hediffSet.hediffs.Any(h => h.def.defName == "NS_ElementalParalysis"),
                "metal conduction still damages and paralyzes enemy", $"injury={injury:0.###}->{Injury(g.enemy):0.###}");
        }
        private void TestNativeExplosion()
        {
            FixtureGroup g = Group(); var saved = Save(g); float injury = Injury(g.enemy);
            GenExplosion.DoExplosion(origin + new IntVec3(5, 0, 0), map, 6f, DamageDefOf.Bomb, g.caster,
                damAmount: 12, armorPenetration: 1f, ignoredThings: ShadowCloneNinjutsuSafety.ExplosionIgnored(g.caster, map));
            TickExplosions(90);
            CheckFriendly(saved, "actual native explosion ignores all protected allied pawns");
            Check(Injury(g.enemy) > injury, "native explosion still hurts enemy", $"injury={injury:0.###}->{Injury(g.enemy):0.###}");
        }
        private void TickExplosions(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Find.TickManager.DebugSetTicksGame(++tick);
                foreach (Explosion explosion in map.listerThings.AllThings.OfType<Explosion>().Where(e => !originals.Contains(e)).ToList())
                    if (explosion.Spawned && !explosion.Destroyed) ExplosionTick.Invoke(explosion, null);
            }
        }
        private void TestNativeFlameExplosion()
        {
            FixtureGroup g = Group(); var saved = Save(g); float injury = Injury(g.enemy);
            foreach (Pawn friend in g.friendly.Where(p => p != g.caster))
            {
                Thing fuel = ThingMaker.MakeThing(ThingDefOf.WoodLog); fuel.stackCount = 75;
                GenSpawn.Spawn(fuel, friend.Position, map, WipeMode.Vanish);
            }
            ThingDef projectile = DefDatabase<ThingDef>.GetNamed("SC_AsakujakuProjectile");
            using (ShadowCloneNinjutsuSafety.Begin(g.caster))
                GenExplosion.DoExplosion(origin + new IntVec3(5, 0, 0), map, 6f, DamageDefOf.Flame, g.caster,
                    damAmount: 12, armorPenetration: 1f, weapon: projectile, projectile: projectile,
                    chanceToStartFire: 1f, ignoredThings: ShadowCloneNinjutsuSafety.ExplosionIgnored(g.caster, map));
            // The casting scope has ended. Each deferred Explosion.AffectCell
            // must establish its own saved source before either fire path.
            TickExplosions(90);
            CheckFriendly(saved, "deferred native flame explosion protects allies from damage and fire attachments");
            Check(Injury(g.enemy) > injury, "native flame explosion still damages enemy", $"injury={injury:0.###}->{Injury(g.enemy):0.###}");
            List<Fire> fires = map.listerThings.AllThings.OfType<Fire>().Where(f => !originals.Contains(f)).ToList();
            Check(fires.Count > 0 && fires.All(f => map.GetComponent<MapComponent_ShadowCloneFireSafety>().FactionFor(f) == Faction.OfPlayer),
                "native flame explosion marks both worker and chanceToStartFire paths", $"remaining native fires={fires.Count}; every fire retains clone faction after original scope expired");
        }
        private void TestNativeFire()
        {
            FixtureGroup g = Group(); var saved = Save(g);
            Pawn friend = g.friendly[4];
            Thing wood = ThingMaker.MakeThing(ThingDefOf.WoodLog); wood.stackCount = 75;
            GenSpawn.Spawn(wood, friend.Position, map, WipeMode.Vanish);
            foreach (IntVec3 nearby in GenAdj.CardinalDirections.Select(d => friend.Position + d))
            {
                Thing fuel = ThingMaker.MakeThing(ThingDefOf.WoodLog); fuel.stackCount = 75;
                GenSpawn.Spawn(fuel, nearby, map, WipeMode.Vanish);
            }
            bool ignited = NinjutsuGroundFire.TryIgniteNative(friend.Position, map, g.caster, 1.4f);
            List<Fire> seed = map.listerThings.AllThings.OfType<Fire>().Where(f => !originals.Contains(f)).ToList();
            Check(ignited && seed.Count > 0 && seed.All(f => f.GetType() == typeof(Fire)), "ninjutsu creates real native fire fixture", $"ignited={ignited}; fires={seed.Count}");
            Check(seed.Count > 0 && seed.All(f => map.GetComponent<MapComponent_ShadowCloneFireSafety>().FactionFor(f) == Faction.OfPlayer),
                "native fire persists clone faction provenance", "TryIgniteNative produced marked real Fire, using map component rather than temporary cast context");
            HashSet<int> seedIds = new HashSet<int>(seed.Select(f => f.thingIDNumber));
            // A lingering fire must stay safe after its casting clone disappears.
            saved.RemoveAll(s => s.pawn == g.caster); ShadowCloneUtility.Dissipate(g.caster, false);
            // The real Fire ticker chooses fuel, damages pawns, and attempts
            // attachments itself. No safety helper is used to simulate a hit.
            int woodHp = wood.HitPoints;
            for (int i = 0; i < 25; i++)
            {
                Find.TickManager.DebugSetTicksGame(tick += 150);
                foreach (Fire fire in map.listerThings.AllThings.OfType<Fire>().Where(f => !originals.Contains(f)).Take(12).ToList())
                    if (fire.Spawned && !fire.Destroyed) FireTick.Invoke(fire, new object[] { 150 });
                foreach (Projectile spark in map.listerThings.AllThings.OfType<Projectile>().Where(p => !originals.Contains(p)).Take(12).ToList())
                    if (spark.Spawned && !spark.Destroyed) ProjectileTick.Invoke(spark, new object[] { 150 });
            }
            CheckFriendly(saved, "actual residual native fire cannot burn or attach to protected ally");
            Check(wood.Destroyed || wood.HitPoints < woodHp, "residual native fire still burns world fuel", $"wood hp={woodHp}->{(wood.Destroyed ? 0 : wood.HitPoints)}");
            List<Fire> spread = map.listerThings.AllThings.OfType<Fire>().Where(f => !originals.Contains(f) && !seedIds.Contains(f.thingIDNumber)).ToList();
            Check(spread.Count > 0 && spread.All(f => map.GetComponent<MapComponent_ShadowCloneFireSafety>().FactionFor(f) == Faction.OfPlayer),
                "spread fire retains friendly safety provenance", $"remaining spread fires={spread.Count}; all source-marked; original caster disappeared before ticker");
        }
        private void TestUnchangedCombat()
        {
            FixtureGroup g = Group(); Pawn friend = g.friendly[4]; float before = Injury(friend);
            bool ordinaryHit = FiveElementUtility.Hit(friend, g.source, "NS_WaterCuttingWave", ChakraNature.Water, DamageDefOf.Cut, 3f, 2f, tick);
            Check(ordinaryHit && Injury(friend) > before, "ordinary ninja friendly damage unchanged", $"hit={ordinaryHit}; injury={before:0.###}->{Injury(friend):0.###}");
            Pawn clone = g.friendly[2]; float cloneInjury = Injury(clone);
            clone.TakeDamage(new DamageInfo(DamageDefOf.Cut, 1f, 2f, -1f, g.enemy));
            Check(!clone.Destroyed && clone.Spawned && Injury(clone) > cloneInjury,
                "nonlethal enemy hit injures the shadow clone", $"destroyed={clone.Destroyed}; spawned={clone.Spawned}");
            clone.TakeDamage(new DamageInfo(DamageDefOf.Cut, 10000f, 2f, -1f, g.enemy, hitPart:clone.RaceProps.body.corePart));
            Check(clone.Destroyed && !clone.Spawned, "lethal enemy hit dissipates shadow clone", $"destroyed={clone.Destroyed}; spawned={clone.Spawned}");
        }
        private void TestFormation()
        {
            Pawn source = PawnAt(origin); source.drafter.Drafted = true;
            List<Pawn> clones = new List<Pawn>();
            for (int i = 0; i < 5; i++)
            {
                Pawn clone = ShadowCloneUtility.Create(source);
                if (clone == null) throw new InvalidOperationException("Formation clone creation failed.");
                clones.Add(clone); pawns.Add(clone);
            }
            List<IntVec3> destinations = clones.Select(ShadowCloneFormation.Destination).ToList();
            Check(clones.All(c => c.Drafted && ShadowCloneFormation.IsFormationJob(c.CurJob) && !c.CurJob.playerForced) && destinations.Distinct().Count() == clones.Count,
                "generated drafted clones receive distinct initial spread jobs", string.Join(";", clones.Select(c => c.Position + "->" + ShadowCloneFormation.Destination(c))));
            Check(clones.Select((c, i) => c.CanReach(destinations[i], PathEndMode.OnCell, Danger.None) && destinations[i].Standable(map) &&
                destinations[i].GetFirstPawn(map) == null && destinations[i].DistanceTo(source.Position) >= 2f && destinations[i].DistanceTo(source.Position) <= 6f).All(b => b),
                "formation destinations are reachable clear and 2-6 cells from source", "ordinary Goto movement, no teleports or occupied destination");
            Pawn ordered = clones[0]; Job manual = JobMaker.MakeJob(JobDefOf.Goto, origin + new IntVec3(1, 0, -2)); manual.playerForced = true;
            ordered.jobs.TryTakeOrderedJob(manual, JobTag.Misc);
            bool scattered = ShadowCloneFormation.ScatterAfterSpawn(ordered); ShadowCloneCombatUtility.Tick(ordered);
            Check(!scattered && ordered.CurJob == manual, "manual order overrides spreading and automatic combat", $"scatter accepted={scattered}; manual retained={ordered.CurJob == manual}");
        }
        private void ClearCase()
        {
            foreach (var entry in queues)
            {
                object queue = entry.Key.GetValue(entry.Value.Item1);
                if (queue is IList list) list.Clear(); else if (queue is IDictionary dict) dict.Clear();
            }
            foreach (Pawn clone in pawns.Where(p => p != null && ShadowCloneBarEntriesPatch.IsShadowClone(p)).ToList())
                if (!clone.Destroyed) ShadowCloneUtility.Dissipate(clone, false);
            foreach (Pawn pawn in pawns)
            { NinjutsuCastFeedback.EndCustom(pawn, false); if (pawn != null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish); }
            pawns.Clear();
            foreach (Thing thing in map.listerThings.AllThings.Where(t => !originals.Contains(t)).ToList())
                if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
            foreach (var saved in terrain) map.terrainGrid.SetTerrain(saved.Key, TerrainDefOf.Soil);
        }
        private void Check(bool success, string name, string detail)
        { if (success) passed++; else failed++; Log.Message($"[CloneSafetyTest] {(success ? "PASS" : "FAIL")} {name}: {detail}"); }
    }
}
