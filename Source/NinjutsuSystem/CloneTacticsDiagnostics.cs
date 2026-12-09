using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // Explicitly opted-in disposable integration fixtures. No ordinary save runs this.
    public sealed class MapComponent_CloneTacticsDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed, tick;
        private IntVec3 origin;
        private readonly List<Pawn> fixtures = new List<Pawn>();
        private readonly HashSet<Thing> originals = new HashSet<Thing>();
        private readonly Dictionary<Thing, IntVec3> displaced = new Dictionary<Thing, IntVec3>();
        private readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();
        private readonly Dictionary<FieldInfo, Tuple<MapComponent, object>> queues = new Dictionary<FieldInfo, Tuple<MapComponent, object>>();
        private readonly List<object> selection = new List<object>();
        private readonly List<Ability> activations = new List<Ability>();
        private MapComponent_FiveElementCasting casting;
        private static readonly BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        internal static MapComponent_CloneTacticsDiagnostics Active;

        public MapComponent_CloneTacticsDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            (NinjutsuSystem.NinjaLaunchArguments216.Passed("clone-tactics-test") || NinjutsuSystem.NinjaLaunchArguments216.Passed("clone-movement-test") || NinjutsuSystem.NinjaLaunchArguments216.Passed("auto-combat-strategy-test")) &&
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
            bool oldOverdraw = NinjutsuBalance.S.allowOverdraw;
            float oldMastery = NinjutsuBalance.S.masterySpeed, oldCost = NinjutsuBalance.S.chakraCost;
            foreach (Thing thing in map.listerThings.AllThings) originals.Add(thing);
            selection.AddRange(Find.Selector.SelectedObjects); Find.TickManager.Pause();
            Log.Message("[CloneTacticsTest] BEGIN real inherited abilities, production cast scoring and real automatic JobDriver; paused; isolated profile; no save writes.");
            try
            {
                if (!PrepareArena()) { Check(false, "arena", "no safe fixture area"); return; }
                casting = map.GetComponent<MapComponent_FiveElementCasting>();
                foreach (MapComponent component in new MapComponent[] { casting, map.GetComponent<MapComponent_ShadowCloneCombat>(),
                    map.GetComponent<MapComponent_ShadowCloneSequence>(), map.GetComponent<MapComponent_NinjutsuEffects>(),
                    map.GetComponent<MapComponent_FireWindArts>(), map.GetComponent<MapComponent_EarthWaterArts>(), map.GetComponent<MapComponent_LightningArts>() })
                    foreach (FieldInfo field in component.GetType().GetFields(Fields))
                        if (typeof(IList).IsAssignableFrom(field.FieldType) || typeof(IDictionary).IsAssignableFrom(field.FieldType))
                        { queues[field] = Tuple.Create(component, field.GetValue(component)); field.SetValue(component, Activator.CreateInstance(field.FieldType)); }
                NinjutsuBalance.S.allowOverdraw = false; NinjutsuBalance.S.masterySpeed = 1f; NinjutsuBalance.S.chakraCost = 1f;
                Active = this; Rand.PushState(2601004);
                try
                {
                    if (NinjutsuSystem.NinjaLaunchArguments216.Passed("auto-combat-strategy-test")) { TestCombatStrategies(); ClearCase(); }
                    else if (NinjutsuSystem.NinjaLaunchArguments216.Passed("clone-movement-test")) { TestMovementPriority(); ClearCase(); TestDistanceTier(); ClearCase(); }
                    else {
                    TestAffinity(); ClearCase();
                    TestActualCostAndReadiness(); ClearCase();
                    TestCrowds(); ClearCase();
                    TestCoverage(); ClearCase();
                    TestLearnedOnly(); ClearCase();
                    TestRealJobAndOrders(); ClearCase();
                    }
                }
                finally { Rand.PopState(); }
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                Active = null; ClearCase();
                foreach (var entry in queues) entry.Key.SetValue(entry.Value.Item1, entry.Value.Item2);
                foreach (var entry in terrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
                foreach (var entry in displaced) if (!entry.Key.Destroyed && !entry.Key.Spawned) GenSpawn.Spawn(entry.Key, entry.Value, map, WipeMode.Vanish);
                NinjutsuBalance.S.allowOverdraw = oldOverdraw; NinjutsuBalance.S.masterySpeed = oldMastery; NinjutsuBalance.S.chakraCost = oldCost;
                Find.TickManager.DebugSetTicksGame(oldTick); Find.TickManager.Pause(); Find.Selector.ClearSelection();
                foreach (object item in selection) if (!(item is Thing t) || (t.Spawned && !t.Destroyed)) Find.Selector.Select(item);
                Find.ColonistBar?.MarkColonistsDirty();
                Log.Message($"[CloneTacticsTest] SUMMARY pass={passed} fail={failed}; fixtures cleaned; terrain/queues/settings/ticks restored; paused; no save written.");
            }
        }
        private bool PrepareArena()
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 75f, true))
            {
                if (!cell.InBounds(map) || map.mapPawns.AllPawnsSpawned.Any(p => p.Faction == Faction.OfPlayer && p.Position.DistanceTo(cell) < 25f)) continue;
                List<IntVec3> cells = GenRadial.RadialCellsAround(cell, 18f, true).ToList();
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
        private Pawn PawnAt(int x, int z, Faction faction = null)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, faction ?? Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true, forceNoGear: true,
                allowAddictions: false, forbidAnyTitle: true, mustBeCapableOfViolence: true));
            fixtures.Add(pawn);
            if (faction != null && pawn.Faction != faction) pawn.SetFaction(faction);
            var affinity = ChakraAffinityUtility.Ensure(pawn); affinity.initialized = true; affinity.noChakra = false;
            affinity.primary = (int)ChakraNature.Fire; affinity.innate = new List<int> { (int)ChakraNature.Fire };
            affinity.acquired = new List<int> { (int)ChakraNature.Water, (int)ChakraNature.Wind, (int)ChakraNature.Earth, (int)ChakraNature.Lightning };
            affinity.practice.Clear(); ChakraUtility.Ensure(pawn);
            ChakraUtility.Comp(pawn).EnsureNinjutsuLevel(20);
            ChakraUtility.Comp(pawn).SetKnowledgeLevel(20);
            foreach (Ability ability in pawn.abilities.AllAbilitiesForReading.ToList()) pawn.abilities.RemoveAbility(ability.def);
            GenSpawn.Spawn(pawn, origin + new IntVec3(x, 0, z), map, WipeMode.Vanish);
            var chakra = ChakraUtility.Comp(pawn); typeof(HediffComp_Chakra).GetField("trainedCapacity", Fields).SetValue(chakra, 1000f);
            chakra.chakra = 500f; chakra.naturalEnergy = 0f;
            if (pawn.Faction == Faction.OfPlayer && pawn.drafter != null) pawn.drafter.Drafted = true;
            return pawn;
        }
        private Pawn Caster(params string[] arts)
        {
            Pawn source = PawnAt(-2, 0); foreach (string id in arts) Give(source, id);
            Pawn clone = ShadowCloneUtility.Create(source);
            if (clone == null) throw new InvalidOperationException("Real clone creation failed.");
            fixtures.Add(clone); clone.jobs.StopAll(); clone.Position = origin; ChakraUtility.Comp(clone).chakra = 500f;
            return clone;
        }
        private Pawn Enemy(int x, int z) => PawnAt(x, z, Faction.OfAncientsHostile);
        private static Ability Give(Pawn pawn, string id)
        { AbilityDef def = DefDatabase<AbilityDef>.GetNamed(id); if (pawn.abilities.GetAbility(def) == null) pawn.abilities.GainAbility(def); return pawn.abilities.GetAbility(def); }
        private static Ability Art(Pawn pawn, string id) => pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id));
        private static void Affinity(Pawn pawn, ChakraNature primary, params ChakraNature[] innate)
        {
            var c = ChakraAffinityUtility.Ensure(pawn); c.primary = (int)primary; c.innate = innate.Select(n => (int)n).ToList();
            c.acquired = Enumerable.Range(0, 5).Where(n => !c.innate.Contains(n)).ToList(); c.practice.Clear();
        }
        private static bool Near(float a, float b) => Mathf.Abs(a - b) < .005f;
        private static string Id(Ability a) => a?.def?.defName ?? "none";
        private static string ChoiceDetail(Pawn pawn, Ability chosen, LocalTargetInfo aim, IEnumerable<Pawn> enemies) =>
            $"chosen={Id(chosen)}; aim={aim.Cell}; actualCost={(chosen == null ? -1 : ShadowCloneTactics.ActualCost(pawn, chosen)):0.###}; hits={(chosen == null ? 0 : ShadowCloneTactics.PredictedHitCount(pawn, chosen, aim, enemies))}";

        private void TestAffinity()
        {
            Pawn clone = Caster("NS_FireDragonFlame", "NS_WaterBullet"), enemy = Enemy(8, 0);
            Affinity(clone, ChakraNature.Fire, ChakraNature.Fire);
            bool choice = ShadowCloneTactics.TryChoose(clone, new[] { enemy }, out Ability selected, out LocalTargetInfo aim);
            Check(choice && Id(selected) == "NS_FireDragonFlame" &&
                ShadowCloneTactics.ActualCost(clone, Art(clone, "NS_FireDragonFlame")) > ShadowCloneTactics.ActualCost(clone, Art(clone, "NS_WaterBullet")),
                "innate affinity wins before cheaper acquired art", ChoiceDetail(clone, selected, aim, new[] { enemy }));
            ClearCase();
            clone = Caster("NS_WindBlades", "NS_PhoenixFire"); enemy = Enemy(8, 0);
            Affinity(clone, ChakraNature.Wind, ChakraNature.Wind, ChakraNature.Fire);
            choice = ShadowCloneTactics.TryChoose(clone, new[] { enemy }, out selected, out aim);
            Check(choice && Id(selected) == "NS_PhoenixFire" && ShadowCloneTactics.AffinityRank(clone, selected) == 0,
                "all innate affinities preferred and cheap innate beats primary", ChoiceDetail(clone, selected, aim, new[] { enemy }));
        }
        private void TestActualCostAndReadiness()
        {
            Pawn clone = Caster("NS_GreatFireball", "NS_PhoenixFire"), enemy = Enemy(8, 0);
            bool choice = ShadowCloneTactics.TryChoose(clone, new[] { enemy }, out Ability selected, out LocalTargetInfo aim);
            Check(choice && Id(selected) == "NS_PhoenixFire", "same-affinity chooses lower actual chakra cost", ChoiceDetail(clone, selected, aim, new[] { enemy }));
            var uses = (Dictionary<string, int>)typeof(HediffComp_Chakra).GetField("masteryUses", Fields).GetValue(ChakraUtility.Comp(clone));
            uses["NS_GreatFireball"] = 50;
            choice = ShadowCloneTactics.TryChoose(clone, new[] { enemy }, out selected, out aim);
            Check(choice && Id(selected) == "NS_GreatFireball" && Near(ShadowCloneTactics.ActualCost(clone, selected), 16.8f),
                "mastery discount changes actual-cost order", ChoiceDetail(clone, selected, aim, new[] { enemy }));
            NinjutsuMasteryCooldownPatch.CopyRemaining(Art(clone, "NS_GreatFireball"), 5000);
            choice = ShadowCloneTactics.TryChoose(clone, new[] { enemy }, out selected, out aim);
            Check(choice && Id(selected) == "NS_PhoenixFire", "cooling preferred art bypassed", ChoiceDetail(clone, selected, aim, new[] { enemy }));
            ClearCase();
            clone = Caster("NS_FireDragonFlame", "NS_WindBreakthrough"); enemy = Enemy(8, 0);
            ChakraUtility.Comp(clone).chakra = 35f;
            choice = ShadowCloneTactics.TryChoose(clone, new[] { enemy }, out selected, out aim);
            Check(choice && Id(selected) == "NS_WindBreakthrough" && ShadowCloneTactics.ActualCost(clone, selected) <= 35f,
                "insufficient chakra bypasses innate to affordable acquired art", ChoiceDetail(clone, selected, aim, new[] { enemy }));
        }
        private void TestCrowds()
        {
            Pawn clone = Caster("NS_LightningPulse", "NS_GreatFireDestruction");
            Affinity(clone, ChakraNature.Lightning, ChakraNature.Lightning);
            Pawn[] enemies = { Enemy(12, -3), Enemy(12, 0), Enemy(12, 3) };
            bool choice = ShadowCloneTactics.TryChoose(clone, enemies, out Ability selected, out LocalTargetInfo aim);
            Check(choice && Id(selected) == "NS_GreatFireDestruction" && ShadowCloneTactics.PredictedHitCount(clone, selected, aim, enemies) >= 3,
                "three-hostile crowd prioritizes covering area over affinity and cost", ChoiceDetail(clone, selected, aim, enemies));
            foreach (Pawn extra in enemies.Skip(1)) extra.DeSpawn(DestroyMode.Vanish);
            choice = ShadowCloneTactics.TryChoose(clone, new[] { enemies[0] }, out selected, out aim);
            Check(choice && Id(selected) == "NS_LightningPulse", "isolated enemy returns to innate cheap art", ChoiceDetail(clone, selected, aim, enemies.Take(1)));
            ClearCase();
            clone = Caster("NS_LightningPulse", "NS_EarthBoulder"); Affinity(clone, ChakraNature.Lightning, ChakraNature.Lightning);
            Pawn lone = Enemy(4, 0); Pawn[] dense = { Enemy(14, -2), Enemy(14, 0), Enemy(14, 2) };
            enemies = new[] { lone }.Concat(dense).ToArray();
            choice = ShadowCloneCombatUtility.TryChooseAttack(clone, out selected, out aim);
            Check(choice && Id(selected) == "NS_EarthBoulder" && aim.Cell.DistanceTo(lone.Position) > 5f &&
                ShadowCloneTactics.PredictedHitCount(clone, selected, aim, enemies) >= 3,
                "global choice aims at distant dense cluster over nearest singleton", ChoiceDetail(clone, selected, aim, enemies));
        }
        private void TestCoverage()
        {
            Pawn clone = Caster("NS_GreatFireDestruction"); Pawn target = Enemy(12, 0), valid = Enemy(13, 0);
            Pawn friendly = PawnAt(11, 0), downed = Enemy(12, -1), blocked = Enemy(12, 3);
            downed.health.AddHediff(HediffDefOf.Anesthetic);
            Thing wall = ThingMaker.MakeThing(ThingDefOf.Wall, DefDatabase<ThingDef>.GetNamed("BlocksGranite"));
            GenSpawn.Spawn(wall, origin + new IntVec3(12, 0, 2), map, WipeMode.Vanish);
            Ability ability = Art(clone, "NS_GreatFireDestruction");
            int count = ShadowCloneTactics.PredictedHitCount(clone, ability, new LocalTargetInfo(target), new[] { target, valid, friendly, downed, blocked });
            Check(downed.Downed && !GenSight.LineOfSight(target.Position, blocked.Position, map) && count == 2,
                "predicted coverage excludes friendly downed and blast-blocked pawns", $"valid predicted hits={count}; downed={downed.Downed}; blast LOS blocked={!GenSight.LineOfSight(target.Position, blocked.Position, map)}");
        }
        private void TestLearnedOnly()
        {
            Pawn clone = Caster("NS_WaterBullet"); Affinity(clone, ChakraNature.Fire, ChakraNature.Fire);
            Pawn enemy = Enemy(8, 0);
            bool choice = ShadowCloneTactics.TryChoose(clone, new[] { enemy }, out Ability selected, out LocalTargetInfo aim);
            Check(choice && Id(selected) == "NS_WaterBullet" && clone.abilities.AllAbilitiesForReading.Count == 1,
                "only inherited learned abilities considered; acquired fallback legal", ChoiceDetail(clone, selected, aim, new[] { enemy }));
        }
        internal void Record(Ability ability, bool result)
        { if (result && fixtures.Contains(ability.pawn)) activations.Add(ability); }
        private void StepJobs()
        {
            Find.TickManager.DebugSetTicksGame(++tick);
            foreach (Pawn pawn in fixtures.Where(p => p?.Spawned == true && !p.Dead).ToList())
            {
                pawn.jobs.JobTrackerTick(); pawn.stances.StanceTrackerTick();
                foreach (Ability ability in pawn.abilities.AllAbilitiesForReading) { ability.verb.VerbTick(); ability.AbilityTick(); }
            }
        }
        private void TestRealJobAndOrders()
        {
            Pawn clone = Caster("NS_FlameBullet"), source = ShadowCloneCombatUtility.Source(clone), enemy = Enemy(8, 0);
            bool chosen = ShadowCloneCombatUtility.TryChooseAttack(clone, out Ability selected, out LocalTargetInfo aim);
            ShadowCloneCombatUtility.Tick(clone);
            List<Job> jobs = clone.jobs.AllJobs().Where(ShadowCloneCombatUtility.IsAutomaticJob).ToList();
            Check(chosen && jobs.Count == 1 && jobs[0].ability == selected && !jobs[0].playerForced && jobs[0].targetA.Cell == aim.Cell,
                "production Tick queues selected autonomous ability once", $"chosen={Id(selected)}; automatic jobs={jobs.Count}; target={aim.Cell}");
            float before = ChakraUtility.Comp(clone).chakra, cost = MasteryUtility.ActualCost(clone, "NS_FlameBullet");
            for (int n = 0; n < 120 && activations.Count == 0; n++) StepJobs();
            Check(activations.Count == 1 && activations[0] == selected && selected.OnCooldown && casting.Busy(clone) && Near(ChakraUtility.Comp(clone).chakra, before - cost),
                "real autonomous JobDriver spends actual chakra and starts cooldown", $"successful activations={activations.Count}; chakra={ChakraUtility.Comp(clone).chakra:0.###}/{before-cost:0.###}; pending={casting.Busy(clone)}");
            Job manual = JobMaker.MakeJob(JobDefOf.Goto, origin + new IntVec3(2, 0, 2)); manual.playerForced = true;
            clone.jobs.TryTakeOrderedJob(manual, JobTag.Misc); ShadowCloneCombatUtility.Tick(clone);
            Check(clone.CurJob == manual && !casting.Busy(clone) && !NinjutsuCastFeedback.TryGet(clone, out _, out _) &&
                clone.jobs.AllJobs().All(j => !ShadowCloneCombatUtility.IsAutomaticJob(j)),
                "manual order cancels automatic charge and retains priority", $"manual retained={clone.CurJob == manual}; pending={casting.Busy(clone)}");
            // The prior canceled job deliberately leaves its legitimate cooldown
            // and combat stance intact. A fresh real clone isolates undrafting
            // from those unrelated readiness gates.
            ClearCase();
            clone = Caster("NS_FlameBullet"); source = ShadowCloneCombatUtility.Source(clone); enemy = Enemy(8, 0);
            ShadowCloneCombatUtility.Tick(clone); bool requeued = clone.jobs.AllJobs().Any(ShadowCloneCombatUtility.IsAutomaticJob);
            source.drafter.Drafted = false; ShadowCloneCombatUtility.Tick(clone);
            Check(requeued && !clone.Drafted && !ShadowCloneCombatUtility.AutomaticCombatAllowed(clone) &&
                clone.jobs.AllJobs().All(j => !ShadowCloneCombatUtility.IsAutomaticJob(j)),
                "source undraft cancels queued automatic cast", $"requeued={requeued}; clone drafted={clone.Drafted}; automatic allowed={ShadowCloneCombatUtility.AutomaticCombatAllowed(clone)}");
        }
        private void TestMovementPriority()
        {
            Pawn clone = Caster("NS_BodyFlicker", "NS_WaterBullet");
            Pawn source = ShadowCloneCombatUtility.Source(clone);
            source.Position = origin + new IntVec3(-12, 0, -12);
            Enemy(8, 0); Affinity(clone, ChakraNature.Water, ChakraNature.Water);
            var state = map.GetComponent<MapComponent_ShadowCloneCombat>().StateFor(clone);
            state.initialSpreadDone = true;
            for (int i = 0; i < 6; i++)
            {
                clone.jobs.StopAll(); Find.TickManager.DebugSetTicksGame(tick + i * 60);
                state.nextDecisionTick = 0; state.repositionDue = true;
                ShadowCloneCombatUtility.Tick(clone);
                Check(clone.jobs.AllJobs().Any(j => j.ability?.def.defName == "NS_WaterBullet") &&
                    !clone.jobs.AllJobs().Any(j => j.ability?.def.defName == "NS_BodyFlicker"),
                    "settled clone attacks instead of repeatedly flickering " + i,
                    string.Join(",", clone.jobs.AllJobs().Select(j => j.ability?.def.defName ?? j.def.defName)));
            }
            ClearCase(); Find.TickManager.DebugSetTicksGame(tick);
            clone = Caster("NS_BodyFlicker"); source = ShadowCloneCombatUtility.Source(clone);
            source.Position = origin + new IntVec3(-12, 0, -12); Enemy(16, 0);
            state = map.GetComponent<MapComponent_ShadowCloneCombat>().StateFor(clone); state.initialSpreadDone = true;
            state.nextMoveTick = 0; state.pendingTeleportCell = IntVec3.Invalid; state.lastTacticalMoveTick = -100000;
            ShadowCloneCombatUtility.Tick(clone);
            Check(clone.CurJob?.def == JobDefOf.Goto && clone.jobs.AllJobs().All(j => j.ability == null),
                "distant enemy uses ordinary approach rather than teleport travel", clone.CurJob?.ToString() ?? "none");
            ClearCase(); Find.TickManager.DebugSetTicksGame(tick);
            source = PawnAt(0, 0); Give(source, "NS_BodyFlicker");
            List<Pawn> squad = new List<Pawn>();
            for (int i = 0; i < 8; i++)
            {
                Pawn member = ShadowCloneUtility.Create(source);
                if (member == null) throw new InvalidOperationException("Movement formation clone failed");
                fixtures.Add(member); squad.Add(member);
            }
            List<IntVec3> destinations = squad.Select(ShadowCloneFormation.Destination).ToList();
            Check(destinations.All(c => c.IsValid) && destinations.Distinct().Count() == squad.Count,
                "initial teleports reserve eight distinct destinations", string.Join(";", destinations));
            Check(squad.Count(c => ShadowCloneFormation.Destination(c).DistanceTo(c.Position) >= 6f) >= 6,
                "initial flickers cover meaningful distances rather than adjacent steps", "at least six clones move six cells or farther");
            var quadrants = destinations.Select(c => (c.x >= source.Position.x ? 1 : 0) + (c.z >= source.Position.z ? 2 : 0)).Distinct().Count();
            Check(quadrants >= 3 && destinations.Any(c => c.x < source.Position.x) && destinations.Any(c => c.x > source.Position.x),
                "initial spread surrounds original instead of one direction", "quadrants=" + quadrants);
            Check(squad.All(c => map.GetComponent<MapComponent_ShadowCloneCombat>().StateFor(c).initialSpreadDone) &&
                squad.All(c => c.jobs.AllJobs().Any(j => j.ability?.def.defName == "NS_BodyFlicker")),
                "learned flicker used once for actual initial formation", "eight real automatic flicker jobs");
        }

        private void TestCombatStrategies()
        {
            Pawn clone=Caster("NS_WaterBullet","NS_Rasengan"), source=CloneTacticsPolicy.Source(clone), enemy=Enemy(8,0);
            var plan=CloneTacticsPolicy.Plan(source);plan.tactic=CloneBattleTactic.Melee;plan.cloneStyle=AutomaticCombatStyle.Ranged;plan.cooperative=true;
            plan.SetPriority("NS_WaterBullet",3);
            Check(AutomaticCombatStrategy.Style(clone)==AutomaticCombatStyle.Melee&&!CloneTacticsPolicy.Allows(clone,Art(clone,"NS_WaterBullet")),"melee formation overrides ranged style and highest ranged priority","strict melee filter");
            Check(Vector3.Distance(CloneTeamPolicy.Goal(clone,enemy),enemy.Position.ToVector3())<3f,"melee initial positioning stays near assigned enemy","no ranged formation offset");
            Check(!ShadowCloneTactics.TryChoose(clone,new[]{enemy},out _,out _),"melee formation excludes ranged selector","no ranged selection");
            Check(!ShadowCloneCombatUtility.CanAim(clone,enemy,Art(clone,"NS_WaterBullet"),out _)&&!map.GetComponent<MapComponent_CloneTeamBattle>().TryVolley(clone),"melee blocks alternate aim and squad volley paths","all paths share strategy");
            ShadowCloneCombatUtility.Tick(clone);
            Check(clone.jobs.AllJobs().Any(j=>j.ability?.def.defName=="NS_Rasengan"),"shadow clone arms melee enhancement before approach",clone.CurJob?.ToString()??"none");
            ClearCase();
            clone=Caster("NS_WaterBullet","NS_Rasengan");source=CloneTacticsPolicy.Source(clone);enemy=Enemy(16,0);CloneTacticsPolicy.Plan(source).tactic=CloneBattleTactic.Melee;
            ShadowCloneCombatUtility.Tick(clone);
            Check(clone.CurJob?.def==JobDefOf.AttackMelee&&clone.CurJob.targetA.Pawn==enemy&&clone.jobs.AllJobs().All(j=>j.ability==null),"far melee clone pursues instead of casting at range",clone.CurJob?.ToString()??"none");
            ClearCase();
            Pawn pawn=PawnAt(0,0);Give(pawn,"NS_WaterBullet");Give(pawn,"NS_Rasengan");enemy=Enemy(6,0);plan=CloneTacticsPolicy.Plan(pawn);plan.pawnStyle=AutomaticCombatStyle.Melee;
            AutomaticCombatStrategy.Tick(pawn);
            Check(pawn.jobs.AllJobs().Any(j=>j.ability?.def.defName=="NS_Rasengan"),"original pawn uses same melee enhancement policy",pawn.CurJob?.ToString()??"none");
            ClearCase();
            pawn=PawnAt(0,0);Give(pawn,"NS_WaterBullet");Give(pawn,"NS_Rasengan");enemy=Enemy(6,0);plan=CloneTacticsPolicy.Plan(pawn);plan.pawnStyle=AutomaticCombatStyle.Melee;TaijutsuUtility.Get(pawn).meleeAttacksRemaining=2;
            AutomaticCombatStrategy.Tick(pawn);
            Check(pawn.CurJob?.def==JobDefOf.AttackMelee&&pawn.jobs.AllJobs().All(j=>j.ability==null),"taijutsu followup takes ordinary melee before another spell",pawn.CurJob?.ToString()??"none");
            ClearCase();
            pawn=PawnAt(0,0);Give(pawn,"NS_WaterBullet");enemy=Enemy(10,0);plan=CloneTacticsPolicy.Plan(pawn);plan.pawnStyle=AutomaticCombatStyle.Ranged;
            AutomaticCombatStrategy.Tick(pawn);
            Check(pawn.jobs.AllJobs().Any(j=>j.ability?.def.defName=="NS_WaterBullet"),"original ranged pawn selects a ranged jutsu",pawn.CurJob?.ToString()??"none");
            ClearCase();
            pawn=PawnAt(0,0);Give(pawn,"NS_WaterBullet");enemy=Enemy(4,0);plan=CloneTacticsPolicy.Plan(pawn);plan.pawnStyle=AutomaticCombatStyle.Kite;
            AutomaticCombatStrategy.Tick(pawn);
            Check(pawn.CurJob?.def==JobDefOf.Goto&&pawn.CurJob.targetA.Cell.DistanceTo(enemy.Position)>pawn.Position.DistanceTo(enemy.Position)+2f,"kite retreats before casting at close enemy",pawn.CurJob?.ToString()??"none");
            Job manual=JobMaker.MakeJob(JobDefOf.Goto,origin+new IntVec3(2,0,2));manual.playerForced=true;pawn.jobs.TryTakeOrderedJob(manual,JobTag.Misc);AutomaticCombatStrategy.Tick(pawn);AutomaticCombatStrategy.Monitor(pawn);
            Check(pawn.CurJob==manual,"manual movement retains priority over kite","manual retained");
            ClearCase();
            pawn=PawnAt(0,0);Give(pawn,"NS_WaterBullet");enemy=Enemy(12,0);plan=CloneTacticsPolicy.Plan(pawn);plan.pawnStyle=AutomaticCombatStyle.Skirmish;
            map.GetComponent<MapComponent_ShadowCloneCombat>().StateFor(pawn).castsSinceMove=2;AutomaticCombatStrategy.Tick(pawn);
            Check(pawn.CurJob?.def==JobDefOf.Goto&&pawn.CurJob.targetA.Cell.z!=pawn.Position.z,"skirmish repositions sideways after two attack actions",pawn.CurJob?.ToString()??"none");
            ClearCase();
            clone=Caster("NS_WaterBullet");source=CloneTacticsPolicy.Source(clone);plan=CloneTacticsPolicy.Plan(source);plan.SetPriority("NS_WaterBullet",0);
            Check(AutomaticCombatStrategy.Allows(source,"NS_WaterBullet")&&!AutomaticCombatStrategy.Allows(clone,"NS_WaterBullet"),"original and clone skill priorities remain independent","clone-only disabled");
            ClearCase();
            source=PawnAt(-2,0);Give(source,"NS_WaterBullet");Give(source,"NS_Rasengan");
            Type woodType=AccessTools.TypeByName("SharinganCybernetics.WoodCloneUtility");
            Pawn wood=AccessTools.Method(woodType,"SpawnClone").Invoke(null,new object[]{source,origin}) as Pawn;
            if(wood==null)throw new InvalidOperationException("Real wood clone fixture failed");fixtures.Add(wood);wood.jobs.StopAll();ChakraUtility.Comp(wood).chakra=500f;enemy=Enemy(8,0);
            plan=CloneTacticsPolicy.Plan(source);plan.tactic=CloneBattleTactic.Melee;plan.cooperative=true;
            AutomaticCombatStrategy.Tick(wood);
            Check(CloneTacticsPolicy.Source(wood)==source&&!CloneTacticsPolicy.Allows(wood,Art(wood,"NS_WaterBullet"))&&wood.jobs.AllJobs().Any(j=>j.ability?.def.defName=="NS_Rasengan"),"real wood clone follows same melee strategy",wood.CurJob?.ToString()??"none");
            ClearCase();
            pawn=PawnAt(0,0);Give(pawn,"NS_WaterBullet");enemy=Enemy(10,0);plan=CloneTacticsPolicy.Plan(pawn);plan.pawnStyle=AutomaticCombatStyle.Ranged;
            bool old=NinjutsuBalance.S.autoPawnNinjutsu;NinjutsuBalance.S.autoPawnNinjutsu=false;
            try{AutomaticCombatStrategy.Tick(pawn);Check(pawn.jobs.AllJobs().All(j=>j.ability==null),"global automatic ninjutsu switch still applies","no automatic cast");}
            finally{NinjutsuBalance.S.autoPawnNinjutsu=old;}
        }

        private void ClearCase()
        {
            foreach (var entry in queues)
            { object value = entry.Key.GetValue(entry.Value.Item1); if (value is IList list) list.Clear(); else if (value is IDictionary dictionary) dictionary.Clear(); }
            foreach (Pawn clone in fixtures.Where(p => p != null && ShadowCloneBarEntriesPatch.IsShadowClone(p)).ToList())
                if (!clone.Destroyed) ShadowCloneUtility.Dissipate(clone, false);
            foreach (Pawn pawn in fixtures)
            { NinjutsuCastFeedback.EndCustom(pawn, false); if (pawn != null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish); }
            fixtures.Clear(); activations.Clear();
            foreach (Thing thing in map.listerThings.AllThings.Where(t => !originals.Contains(t)).ToList())
                if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
            foreach (IntVec3 cell in terrain.Keys) map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
        }
        private void TestDistanceTier()
        {
            Pawn clone = Caster("NS_GreatFireball");
            var uses = (Dictionary<string, int>)typeof(HediffComp_Chakra).GetField("masteryUses", Fields).GetValue(ChakraUtility.Comp(clone));
            uses["NS_GreatFireball"] = 100;
            Enemy(10, 0); Enemy(10, 1); Enemy(10, -1);
            bool chosen = ShadowCloneCombatUtility.TryChooseAttack(clone, out Ability art, out LocalTargetInfo aim);
            Check(chosen && NinjutsuCastLevel.Level(clone, "NS_GreatFireball") <= 2 && NinjutsuGrowth.FireballRadius(clone) < 5f,
                "near ten-cell cluster uses restrained fireball tier", "tier=" + NinjutsuCastLevel.Level(clone,"NS_GreatFireball"));
        }
        private void Check(bool ok, string name, string detail)
        { if (ok) passed++; else failed++; Log.Message($"[CloneTacticsTest] {(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class CloneTacticsDiagnosticsActivationObserver
    {
        private static void Postfix(Ability __instance, bool __result) => MapComponent_CloneTacticsDiagnostics.Active?.Record(__instance, __result);
    }
}
