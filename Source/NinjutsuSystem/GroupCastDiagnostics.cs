using System;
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
    // No effect in ordinary play. All fixtures run in an explicitly opted-in,
    // disposable quicktest profile, and the original colony never ticks here.
    public sealed class MapComponent_GroupCastDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed, simulatedTick;
        private IntVec3 origin;
        private readonly List<Pawn> fixtures = new List<Pawn>();
        private readonly HashSet<Thing> originals = new HashSet<Thing>();
        private readonly Dictionary<FieldInfo, KeyValuePair<object, object>> savedQueues = new Dictionary<FieldInfo, KeyValuePair<object, object>>();
        private readonly List<object> savedSelection = new List<object>();
        private MapComponent_FiveElementCasting casting;
        private static readonly BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        internal static MapComponent_GroupCastDiagnostics Active;
        private readonly List<Activation> activations = new List<Activation>();
        private sealed class Activation { public Ability ability; public LocalTargetInfo target; public int tick; public bool result; }

        public MapComponent_GroupCastDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            NinjutsuSystem.NinjaLaunchArguments216.Passed("group-cast-test") &&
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
            int oldTick = Find.TickManager.TicksGame;
            bool oldOverdraw = NinjutsuBalance.S.allowOverdraw;
            bool arenaReady = false;
            simulatedTick = oldTick;
            Find.TickManager.Pause();
            foreach (Thing thing in map.listerThings.AllThings) originals.Add(thing);
            savedSelection.AddRange(Find.Selector.SelectedObjects);
            casting = map.GetComponent<MapComponent_FiveElementCasting>();
            Log.Message("[GroupCastTest] BEGIN real Command/Targeter/QueueCastingJob/JobDriver fixtures; colony paused; no save writes.");
            try
            {
                if (!(arenaReady = FindArena())) { Check(false, "arena", "no empty fixture area"); return; }
                Detach(casting, "pending");
                Detach(map.GetComponent<MapComponent_ShadowCloneSequence>(), "charges", "bursts");
                Detach(map.GetComponent<MapComponent_ShadowCloneCombat>(), "states");
                NinjutsuBalance.S.allowOverdraw = false;
                Active = this; Rand.PushState(2601002);
                try
                {
                    TestTargetedGroup(); ClearFixtures();
                    TestSelfGroup(); ClearFixtures();
                    TestCloneOrders(); ClearFixtures();
                    TestCloneAutocasts(); ClearFixtures();
                    TestCloneManualChargeInterruption(); ClearFixtures();
                    TestCloneManualSpellReplacement(); ClearFixtures();
                }
                finally { Rand.PopState(); }
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                Active = null; ClearFixtures();
                foreach (var saved in savedQueues) saved.Key.SetValue(saved.Value.Key, saved.Value.Value);
                NinjutsuBalance.S.allowOverdraw = oldOverdraw;
                Find.TickManager.DebugSetTicksGame(oldTick); Find.TickManager.Pause();
                Find.Selector.ClearSelection();
                foreach (object selected in savedSelection)
                    if (!(selected is Thing t) || (t.Spawned && !t.Destroyed)) Find.Selector.Select(selected);
                Find.ColonistBar?.MarkColonistsDirty();
                if (arenaReady && Permitted && NinjutsuSystem.NinjaLaunchArguments216.Passed("group-cast-ui")) OpenQaGroup();
                Log.Message($"[GroupCastTest] SUMMARY pass={passed} fail={failed}; automated fixtures cleaned; queues/tick/settings restored; explicit UI fixtures retained if requested; paused; save not written.");
            }
        }

        private void Detach(object component, params string[] names)
        {
            foreach (string name in names)
            {
                FieldInfo field = component.GetType().GetField(name, Fields);
                savedQueues.Add(field, new KeyValuePair<object, object>(component, field.GetValue(component)));
                field.SetValue(component, Activator.CreateInstance(field.FieldType));
            }
        }
        private bool FindArena()
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 75f, true))
            {
                if (!cell.InBounds(map)) continue;
                if (GenRadial.RadialCellsAround(cell, 12f, true).Any(c => !c.InBounds(map) || !c.Standable(map) ||
                    c.GetThingList(map).Any(t => t is Pawn || t is Corpse || t is Building || t is Fire))) continue;
                if (!EnemyFixtureClearOfOriginalAllies(cell)) continue;
                origin = cell; return true;
            }
            IntVec3[] offsets = Enumerable.Range(0, 6).Select(z => new IntVec3(0, 0, z)).Concat(new[] {
                new IntVec3(2, 0, 0), new IntVec3(2, 0, 2), new IntVec3(8, 0, 0), new IntVec3(10, 0, 0)
            }).ToArray();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 75f, true))
            {
                if (offsets.Select(o => cell + o).Any(c => !c.InBounds(map) || !c.Standable(map) ||
                    c.GetThingList(map).Any(t => t is Pawn || t is Corpse || t is Building || t is Fire))) continue;
                IntVec3 target = cell + new IntVec3(10, 0, 0), enemy = cell + new IntVec3(8, 0, 0);
                if (!EnemyFixtureClearOfOriginalAllies(cell)) continue;
                if (Enumerable.Range(0, 6).Any(z => !GenSight.LineOfSight(cell + new IntVec3(0, 0, z), target, map)) ||
                    !GenSight.LineOfSight(cell + new IntVec3(0, 0, 2), enemy, map)) continue;
                origin = cell;
                Log.Message("[GroupCastTest] arena uses exact fixture-cell fallback; all spawn/target cells clear with required LOS; original map untouched.");
                return true;
            }
            return false;
        }
        private bool EnemyFixtureClearOfOriginalAllies(IntVec3 cell) => !map.mapPawns.AllPawnsSpawned.Any(p =>
            p.Faction == Faction.OfPlayer && !p.Dead && p.Position.DistanceTo(cell + new IntVec3(8, 0, 0)) <= 8f);
        private Pawn Fixture(IntVec3 position, Faction faction = null)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                faction ?? Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                forceNoIdeo: true, forceNoGear: true, allowAddictions: false, forbidAnyTitle: true,
                mustBeCapableOfViolence: true));
            fixtures.Add(pawn);
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = false; affinity.primary = (int)ChakraNature.Fire;
            affinity.innate = new List<int> { 0, 1, 2, 3, 4 }; affinity.acquired.Clear(); affinity.practice.Clear();
            ChakraUtility.Ensure(pawn);
            ChakraUtility.Comp(pawn).EnsureNinjutsuLevel(20);
            ChakraUtility.Comp(pawn).SetKnowledgeLevel(20);
            GenSpawn.Spawn(pawn, position, map, WipeMode.Vanish);
            if (pawn.drafter != null && pawn.Faction == Faction.OfPlayer) pawn.drafter.Drafted = true;
            var chakra = ChakraUtility.Comp(pawn);
            typeof(HediffComp_Chakra).GetField("trainedCapacity", Fields).SetValue(chakra, 1000f);
            chakra.chakra = 500f; chakra.naturalEnergy = 0f;
            return pawn;
        }
        private Pawn Clone(Pawn source, IntVec3 position)
        {
            Pawn clone = ShadowCloneUtility.Create(source);
            fixtures.Add(clone); clone.Position = position;
            ChakraUtility.Comp(clone).chakra = 500f;
            return clone;
        }
        private static Ability Give(Pawn pawn, string id)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamed(id);
            if (pawn.abilities.GetAbility(def) == null) pawn.abilities.GainAbility(def);
            return pawn.abilities.GetAbility(def);
        }
        private static bool Near(float actual, float expected) => Mathf.Abs(actual - expected) < .005f;
        private static void Select(params Pawn[] pawns)
        { Find.Selector.ClearSelection(); foreach (Pawn pawn in pawns) Find.Selector.Select(pawn); }
        private static List<Job> CastJobs(Pawn pawn, string id) => pawn.jobs.AllJobs().Where(j => j.ability?.def?.defName == id).Distinct().ToList();
        private List<FiveElementPendingCast> Pending => (List<FiveElementPendingCast>)typeof(MapComponent_FiveElementCasting).GetField("pending", Fields).GetValue(casting);
        internal void Record(Ability ability, LocalTargetInfo target, bool result)
        {
            if (fixtures.Contains(ability.pawn)) activations.Add(new Activation { ability = ability, target = target,
                tick = Find.TickManager.TicksGame, result = result });
        }
        private void StepJobs()
        {
            Find.TickManager.DebugSetTicksGame(++simulatedTick);
            foreach (Pawn pawn in fixtures.Where(p => p?.Spawned == true && !p.Dead).ToList())
            {
                pawn.jobs.JobTrackerTick(); pawn.stances.StanceTrackerTick();
                foreach (Ability ability in pawn.abilities?.AllAbilitiesForReading ?? new List<Ability>())
                { ability.verb.VerbTick(); ability.AbilityTick(); }
            }
        }
        private void CompleteJobs(int count)
        { for (int n = 0; n < 120 && activations.Count < count; n++) StepJobs(); for (int n = 0; n < 10; n++) StepJobs(); }

        private void TestTargetedGroup()
        {
            const string id = "NS_FlameBullet";
            Pawn source = Fixture(origin), clone = Clone(source, origin + new IntVec3(0, 0, 1));
            Pawn poor = Fixture(origin + new IntVec3(0, 0, 2)), cooling = Fixture(origin + new IntVec3(0, 0, 3));
            Pawn far = Fixture(origin + new IntVec3(0, 0, 4)), unselected = Fixture(origin + new IntVec3(0, 0, 5));
            LocalTargetInfo target = new LocalTargetInfo(origin + new IntVec3(10, 0, 0));
            Ability[] abilities = fixtures.Select(p => Give(p, id)).ToArray();
            IntVec3 distant = GenRadial.RadialCellsAround(target.Cell, 75f, true).First(c => c.InBounds(map) &&
                c.Standable(map) && c.DistanceTo(target.Cell) > abilities[4].verb.EffectiveRange + 5f &&
                !c.GetThingList(map).Any(t => t is Pawn || t is Building || t is Fire));
            far.Position = distant;
            ChakraUtility.Comp(source).chakra = 450f; ChakraUtility.Comp(clone).chakra = 300f;
            ChakraUtility.Comp(poor).chakra = 0f; NinjutsuMasteryCooldownPatch.CopyRemaining(abilities[3], 5000);
            Select(source, clone, poor, cooling, far);
            List<Ability> selected = NinjutsuGroupCastUtility.SelectedAbilities(abilities[0]);
            Check(selected.Count == 5 && selected.Contains(abilities[1]) && !selected.Contains(abilities[5]),
                "selected ordinary and real shadow clone", $"selected={selected.Count}; realClone={ShadowCloneCombatUtility.Source(clone) == source}; unselected excluded={!selected.Contains(abilities[5])}");
            Check(NinjutsuGroupCastUtility.Valid(abilities[0], target) && NinjutsuGroupCastUtility.Valid(abilities[1], target) &&
                !NinjutsuGroupCastUtility.Ready(abilities[2], out _) && !NinjutsuGroupCastUtility.Ready(abilities[3], out _) &&
                !NinjutsuGroupCastUtility.Valid(abilities[4], target), "per-caster readiness and range",
                "two ready/in range; zero chakra, own cooldown, and out-of-range member rejected");
            var menuA = new Command_FiveElementMenu(ChakraNature.Fire, new List<Command_Ability> { new Command_NinjutsuGroupCast(abilities[0], source) });
            var menuB = new Command_FiveElementMenu(ChakraNature.Fire, new List<Command_Ability> { new Command_NinjutsuGroupCast(abilities[1], clone) });
            menuA.MergeWith(menuB); menuA.MergeWith(menuB);
            List<FloatMenuOption> options = menuA.BuildOptions();
            Check(options.Count == 1 && !options[0].Disabled && !menuA.alsoClickIfOtherInGroupClicked && !menuA.InheritInteractionsFrom(menuB),
                "element menu merges once", $"same art options={options.Count}; duplicate menu merge does not replay input");
            options[0].action();
            var targeter = Find.Targeter;
            var validator = (Func<LocalTargetInfo, bool>)typeof(Targeter).GetField("targetValidator", Fields).GetValue(targeter);
            var action = (Action<LocalTargetInfo>)typeof(Targeter).GetField("action", Fields).GetValue(targeter);
            Check(targeter.IsTargeting && validator != null && validator(target) && action != null,
                "real menu command begins one targeter", "shared target accepted when at least one selected caster is valid");
            action(target); targeter.StopTargeting();
            Check(CastJobs(source, id).Count == 1 && CastJobs(clone, id).Count == 1 &&
                CastJobs(source, id)[0].targetA.Cell == target.Cell && CastJobs(clone, id)[0].targetA.Cell == target.Cell &&
                new[] { poor, cooling, far, unselected }.All(p => CastJobs(p, id).Count == 0),
                "actual QueueCastingJob fans out once", "two selected legal casters have one same-target job each; all other members skipped");
            float costA = MasteryUtility.ActualCost(source, id), costB = MasteryUtility.ActualCost(clone, id);
            int oldCooling = abilities[3].CooldownTicksRemaining;
            CompleteJobs(2);
            Check(activations.Count == 2 && activations.Count(a => a.ability == abilities[0] && a.result) == 1 &&
                activations.Count(a => a.ability == abilities[1] && a.result) == 1 && Pending.Count == 2 &&
                Pending.All(c => c.targetCell == target.Cell), "real JobDriver casts simultaneously once",
                $"activations={activations.Count}; pending={Pending.Count}; ticks={string.Join(",", activations.Select(a => a.tick))}");
            Check(Near(ChakraUtility.Comp(source).chakra, 450f - costA) && Near(ChakraUtility.Comp(clone).chakra, 300f - costB) &&
                abilities[0].OnCooldown && abilities[1].OnCooldown &&
                Near(ChakraUtility.Comp(poor).chakra, 0f) && !abilities[2].OnCooldown &&
                abilities[3].CooldownTicksRemaining <= oldCooling && Near(ChakraUtility.Comp(cooling).chakra, 500f) &&
                Near(ChakraUtility.Comp(far).chakra, 500f) && !abilities[4].OnCooldown &&
                Near(ChakraUtility.Comp(unselected).chakra, 500f) && !abilities[5].OnCooldown,
                "each caster pays own resource and cooldown", $"source={ChakraUtility.Comp(source).chakra:0.###}/{450f-costA:0.###}; clone={ChakraUtility.Comp(clone).chakra:0.###}/{300f-costB:0.###}; skipped pawns unchanged");
        }

        private void TestSelfGroup()
        {
            const string id = "NS_FireDragonClaw";
            Pawn source = Fixture(origin), clone = Clone(source, origin + new IntVec3(0, 0, 3));
            Ability a = Give(source, id), b = Give(clone, id);
            Select(source, clone);
            var command = new Command_NinjutsuGroupCast(a, source);
            command.ProcessInput(new Event { type = EventType.MouseDown, button = 0 });
            Check(!a.def.targetRequired && CastJobs(source, id).Count == 1 && CastJobs(clone, id).Count == 1 &&
                CastJobs(source, id)[0].targetA.Pawn == source && CastJobs(clone, id)[0].targetA.Pawn == clone,
                "self command targets each caster", "each selected caster receives own-Pawn target, no targeter required");
            CompleteJobs(2);
            Check(activations.Count == 2 && activations.All(c => c.result && c.target.Pawn == c.ability.pawn) &&
                Pending.Count == 2 && Pending.All(c => c.targetThing == c.caster) && a.OnCooldown && b.OnCooldown,
                "self real cast uses own target", $"activations={activations.Count}; pending own-target casts={Pending.Count(c => c.targetThing == c.caster)}");
        }

        private void TestCloneOrders()
        {
            Pawn source = Fixture(origin), clone = Clone(source, origin + new IntVec3(0, 0, 2));
            Check(clone.Drafted && ShadowCloneCombatUtility.Source(clone) == source,
                "real clone inherits draft", "new clone tracks its source and starts drafted");
            source.drafter.Drafted = false; ShadowCloneCombatUtility.SyncDraftState(clone);
            bool undrafted = !clone.Drafted;
            source.drafter.Drafted = true; ShadowCloneCombatUtility.SyncDraftState(clone);
            Check(undrafted && clone.Drafted, "source draft changes synchronize", "undraft and redraft follow source");
            Faction hostile = Find.FactionManager.AllFactions.FirstOrDefault(f => f.HostileTo(Faction.OfPlayer) && !f.def.hidden);
            if (hostile == null) { Check(false, "AI fixture enemy faction", "no hostile faction in quicktest"); return; }
            Pawn enemy = Fixture(origin + new IntVec3(8, 0, 0), hostile);
            Give(clone, "NS_FlameBullet");
            Job manual = JobMaker.MakeJob(JobDefOf.Goto, origin + new IntVec3(2, 0, 2)); manual.playerForced = true;
            clone.jobs.TryTakeOrderedJob(manual, JobTag.Misc);
            ShadowCloneCombatUtility.Tick(clone);
            Check(clone.CurJob == manual && clone.jobs.AllJobs().All(j => !ShadowCloneCombatUtility.IsAutomaticJob(j)) &&
                Near(ChakraUtility.Comp(clone).chakra, 500f), "manual player order has priority", "nearby enemy does not replace playerForced Goto or consume chakra");
            clone.jobs.StopAll();
            casting.Start(clone, "NS_FlameBullet", new LocalTargetInfo(enemy));
            List<Job> before = clone.jobs.AllJobs().ToList();
            ShadowCloneCombatUtility.Tick(clone);
            Check(casting.Busy(clone) && clone.jobs.AllJobs().SequenceEqual(before) &&
                clone.jobs.AllJobs().All(j => !ShadowCloneCombatUtility.IsAutomaticJob(j)) && Near(ChakraUtility.Comp(clone).chakra, 500f),
                "charge blocks automatic recast", "busy actual five-element charge queues no new attack against nearby enemy");
        }

        private void TestCloneAutocasts()
        {
            Pawn source = Fixture(origin);
            Give(source, "NS_FlameBullet"); Give(source, "NS_WindBlades");
            source.drafter.Drafted = false;
            Pawn clone = Clone(source, origin + new IntVec3(0, 0, 2));
            Check(!clone.Drafted && ShadowCloneCombatUtility.Source(clone) == source,
                "undrafted source creates undrafted real clone", "Create itself inherits source draft state; QA does not set clone draft");
            Faction hostile = Find.FactionManager.AllFactions.FirstOrDefault(f => f.HostileTo(Faction.OfPlayer) && !f.def.hidden);
            if (hostile == null) { Check(false, "positive AI fixture enemy faction", "no hostile faction in quicktest"); return; }
            Pawn enemy = Fixture(origin + new IntVec3(8, 0, 0), hostile);
            ShadowCloneCombatUtility.Tick(clone);
            Check(!clone.Drafted && clone.jobs.AllJobs().All(j => !ShadowCloneCombatUtility.IsAutomaticJob(j)),
                "undrafted real clone starts no automatic attack", "nearby hostile pawn cannot trigger a cast before source drafts");
            source.drafter.Drafted = true;
            ShadowCloneCombatUtility.SyncDraftState(clone);
            Check(new[] { "NS_FlameBullet", "NS_WindBlades" }.All(id =>
                NinjutsuGroupCastUtility.Ready(clone.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id)), out _)),
                "positive AI has two ready inherited arts", "two known, affordable, not-on-cooldown attack candidates");
            map.GetComponent<MapComponent_ShadowCloneCombat>().StateFor(clone).lastAbility = "NS_WindBlades";
            bool chosenFirst = ShadowCloneCombatUtility.TryChooseAttack(clone, enemy, out Ability first, out LocalTargetInfo firstAim);
            ShadowCloneCombatUtility.Tick(clone);
            List<Job> firstJobs = clone.jobs.AllJobs().Where(ShadowCloneCombatUtility.IsAutomaticJob).ToList();
            Check(chosenFirst && firstJobs.Count == 1 && firstJobs[0].ability == first && !firstJobs[0].playerForced &&
                firstJobs[0].targetA.Cell == firstAim.Cell && source.jobs.AllJobs().All(j => j.ability == null),
                "drafted clone really queues autonomous cast", $"chosen={first?.def?.defName ?? "none"}; automatic jobs={firstJobs.Count}; source never broadcasts AI cast");
            if (!chosenFirst || firstJobs.Count != 1) return;
            float cost = MasteryUtility.ActualCost(clone, first.def.defName);
            CompleteJobs(1);
            Check(activations.Count == 1 && activations[0].ability == first && activations[0].result &&
                first.OnCooldown && Near(ChakraUtility.Comp(clone).chakra, 500f - cost) && Pending.Count == 1 &&
                Near(ChakraUtility.Comp(source).chakra, 500f), "autonomous real JobDriver pays and starts cooldown",
                $"ability={first.def.defName}; successful activations={activations.Count}; chakra={ChakraUtility.Comp(clone).chakra:0.###}/{500f-cost:0.###}; cooldown={first.CooldownTicksRemaining}");
            // Complete only the test caster's deferred charge. Its projectile is
            // created but never ticked, so no original colony object can be hit.
            for (int n = 0; n < 240 && casting.Busy(clone); n++)
            { Find.TickManager.DebugSetTicksGame(++simulatedTick); casting.MapComponentTick(); }
            for (int n = 0; n < 20 && clone.CurJob?.ability != null; n++) StepJobs();
            bool chosenSecond = ShadowCloneCombatUtility.TryChooseAttack(clone, enemy, out Ability second, out LocalTargetInfo secondAim);
            ShadowCloneCombatUtility.Tick(clone);
            List<Job> secondJobs = clone.jobs.AllJobs().Where(ShadowCloneCombatUtility.IsAutomaticJob).ToList();
            Check(first.OnCooldown && !casting.Busy(clone) && chosenSecond && second != first &&
                secondJobs.Count == 1 && secondJobs[0].ability == second && secondJobs[0].targetA.Cell == secondAim.Cell,
                "next AI decision uses another ready art", $"first={first.def.defName} cooldown={first.CooldownTicksRemaining}; next={second?.def?.defName ?? "none"}; automatic jobs={secondJobs.Count}");
            source.drafter.Drafted = false;
            ShadowCloneCombatUtility.SyncDraftState(clone); ShadowCloneCombatUtility.Tick(clone);
            Check(!clone.Drafted && clone.jobs.AllJobs().All(j => !ShadowCloneCombatUtility.IsAutomaticJob(j)) &&
                !ShadowCloneCombatUtility.AutomaticCombatAllowed(clone), "source undraft ends queued automatic attack",
                "clone follows undraft and keeps no automatic casting job");
        }

        private void TestCloneManualChargeInterruption()
        {
            Pawn source = Fixture(origin); Give(source, "NS_FlameBullet");
            Pawn clone = Clone(source, origin + new IntVec3(0, 0, 2));
            // The fixture steps jobs, not pawn movement. Start this interruption
            // case after the separately verified spawn-scatter phase has ended.
            clone.jobs.StopAll(); clone.pather?.StopDead();
            Faction hostile = Find.FactionManager.AllFactions.FirstOrDefault(f => f.HostileTo(Faction.OfPlayer) && !f.def.hidden);
            if (hostile == null) { Check(false, "manual-interruption enemy faction", "no hostile faction in quicktest"); return; }
            Pawn enemy = Fixture(origin + new IntVec3(8, 0, 0), hostile);
            bool chosen = ShadowCloneCombatUtility.TryChooseAttack(clone, enemy, out Ability attack, out _);
            Log.Message($"[GroupCastTest] MANUAL CHARGE PRE chosen={chosen}; art={attack?.def?.defName ?? "none"}; enemyDowned={enemy.Downed}; enemyDead={enemy.Dead}; jobs={string.Join(",", clone.jobs.AllJobs().Select(j => j.def.defName))}; feedback={NinjutsuCastFeedback.CurrentAbility(clone) ?? "none"}");
            ShadowCloneCombatUtility.Tick(clone);
            CompleteJobs(1);
            Log.Message($"[GroupCastTest] MANUAL CHARGE START activations={activations.Count}; art={activations.LastOrDefault()?.ability?.def?.defName ?? "none"}; enemyDowned={enemy.Downed}; pending={casting.Busy(clone)}; jobs={string.Join(",", clone.jobs.AllJobs().Select(j => j.def.defName + ":" + (j.ability?.def?.defName ?? "none")))}; feedback={NinjutsuCastFeedback.CurrentAbility(clone) ?? "none"}");
            bool started = activations.Count == 1 && activations[0].result && casting.Busy(clone) &&
                NinjutsuCastFeedback.CurrentAbility(clone) == "NS_FlameBullet";
            Job manual = JobMaker.MakeJob(JobDefOf.Goto, origin + new IntVec3(2, 0, 2)); manual.playerForced = true;
            clone.jobs.TryTakeOrderedJob(manual, JobTag.Misc);
            // The manual-order hook cancels only the former automatic charge.
            // One component tick confirms no deferred work or feedback remains.
            casting.MapComponentTick();
            var state = map.GetComponent<MapComponent_ShadowCloneCombat>().StateFor(clone);
            Check(started && clone.CurJob == manual && !casting.Busy(clone) &&
                !NinjutsuCastFeedback.TryGet(clone, out _, out _) && state.pendingAutomaticAbility == null &&
                activations.Count == 1 && clone.jobs.AllJobs().All(j => !ShadowCloneCombatUtility.IsAutomaticJob(j)),
                "manual order interrupts already-started automatic charge",
                $"auto charge started={started}; manual retained={clone.CurJob == manual}; pending={casting.Busy(clone)}; feedback={NinjutsuCastFeedback.CurrentAbility(clone) ?? "none"}; no second activation");
        }

        private void TestCloneManualSpellReplacement()
        {
            Pawn source = Fixture(origin);
            Give(source, "NS_FlameBullet"); Give(source, "NS_WindBlades");
            Pawn clone = Clone(source, origin + new IntVec3(0, 0, 2));
            // Complete the initial formation phase before testing a real auto
            // cast. ReadyForDecision must keep honoring movement in production.
            clone.jobs.StopAll(); clone.pather?.StopDead();
            Faction hostile = Find.FactionManager.AllFactions.FirstOrDefault(f => f.HostileTo(Faction.OfPlayer) && !f.def.hidden);
            if (hostile == null) { Check(false, "manual replacement enemy faction", "no hostile faction in quicktest"); return; }
            Pawn enemy = Fixture(origin + new IntVec3(8, 0, 0), hostile);
            map.GetComponent<MapComponent_ShadowCloneCombat>().StateFor(clone).lastAbility = "NS_WindBlades";
            ShadowCloneCombatUtility.Tick(clone); CompleteJobs(1);
            bool fireStarted = activations.Count == 1 && activations[0].result &&
                activations[0].ability.def.defName == "NS_FlameBullet" &&
                Pending.Any(c => c.caster == clone && c.ability == "NS_FlameBullet");
            Ability wind = clone.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_WindBlades"));
            float before = ChakraUtility.Comp(clone).chakra, cost = MasteryUtility.ActualCost(clone, "NS_WindBlades");
            int orderedAt = Find.TickManager.TicksGame, firstWindTick = -1;
            wind.QueueCastingJob(new LocalTargetInfo(enemy), LocalTargetInfo.Invalid);
            bool manualQueued = clone.jobs.AllJobs().Any(j => j.ability == wind && !ShadowCloneCombatUtility.IsAutomaticJob(j));
            bool oldFireCleared = true, windSeen = false, windCanceled = false, staleInterrupt = false;
            for (int n = 0; n < 16; n++)
            {
                StepJobs(); casting.MapComponentTick();
                if (NinjutsuCastState.Interrupted(clone)) staleInterrupt = true;
                if (Pending.Any(c => c.caster == clone && c.ability == "NS_FlameBullet")) oldFireCleared = false;
                bool pendingWind = Pending.Any(c => c.caster == clone && c.ability == "NS_WindBlades");
                if (pendingWind)
                { windSeen = true; if (firstWindTick < 0) firstWindTick = Find.TickManager.TicksGame; }
                else if (windSeen) windCanceled = true;
            }
            Check(fireStarted && manualQueued && oldFireCleared && windSeen && !windCanceled && !staleInterrupt &&
                firstWindTick > orderedAt && firstWindTick - orderedAt <= 15 &&
                Pending.Any(c => c.caster == clone && c.ability == "NS_WindBlades" && c.targetThing == enemy) &&
                NinjutsuCastFeedback.CurrentAbility(clone) == "NS_WindBlades" &&
                activations.Count == 2 && activations.Count(a => a.ability == wind && a.result) == 1 &&
                wind.OnCooldown && Near(ChakraUtility.Comp(clone).chakra, before - cost),
                "manual spell replaces automatic charge without stale interruption",
                $"fireStarted={fireStarted}; manualQueued={manualQueued}; oldFireCleared={oldFireCleared}; windFirstAfter={firstWindTick-orderedAt}; windStayed={windSeen && !windCanceled}; staleInterrupt={staleInterrupt}; feedback={NinjutsuCastFeedback.CurrentAbility(clone) ?? "none"}; successfulWind={activations.Count(a => a.ability == wind && a.result)}; chakra={ChakraUtility.Comp(clone).chakra:0.###}/{before-cost:0.###}");
        }

        private void OpenQaGroup()
        {
            // Explicit second opt-in leaves only disposable QA pawns on screen.
            // Root exits this profile after mouse testing; this writes no save.
            try
            {
                Pawn source = Fixture(origin);
                source.Name = new NameSingle("群体测试本体");
                string[] arts = { "NS_FlameBullet", "NS_WindBlades", "NS_FireDragonClaw", "NS_WindHandBlade" };
                foreach (string id in arts) Give(source, id);
                Pawn cloneA = Clone(source, origin + new IntVec3(0, 0, 2));
                Pawn cloneB = Clone(source, origin + new IntVec3(2, 0, 0));
                Pawn ordinary = Fixture(origin + new IntVec3(2, 0, 2));
                ordinary.Name = new NameSingle("群体测试忍者");
                foreach (string id in arts) Give(ordinary, id);
                Select(source, cloneA, cloneB, ordinary);
                CameraJumper.TryJump(origin, map);
                Find.ColonistBar?.MarkColonistsDirty(); Find.TickManager.Pause();
                Pawn[] group = { source, cloneA, cloneB, ordinary };
                foreach (Pawn pawn in group)
                    foreach (string id in arts)
                    {
                        Ability ability = pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id));
                        bool ready = NinjutsuGroupCastUtility.Ready(ability, out string reason);
                        Log.Message($"[GroupCastTest] UI STATUS pawn={pawn.LabelShort}/{pawn.thingIDNumber}; art={id}; ready={ready}; reason={reason ?? "none"}; CanCast={ability.CanCast}; CanQueueCast={ability.CanQueueCast}; drafted={pawn.Drafted}; violence={!pawn.WorkTagIsDisabled(WorkTags.Violent)}; chakra={ChakraUtility.Comp(pawn).chakra:0.###}");
                    }
                bool readyGroup = arts.All(id => group.Count(p => NinjutsuGroupCastUtility.Ready(
                    p.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id)), out _)) >= 2);
                Check(readyGroup,
                    "retained UI group has at least two ready casters for every art", "all four demonstration arts must have at least two actually ready selected casters");
                var nativeMenus = new List<Command_FiveElementMenu>();
                foreach (Pawn pawn in group)
                    foreach (Command_FiveElementMenu menu in pawn.GetGizmos().OfType<Command_FiveElementMenu>())
                    {
                        nativeMenus.Add(menu);
                        foreach (FloatMenuOption option in menu.BuildOptions())
                            Log.Message($"[GroupCastTest] UI NATIVE pawn={pawn.thingIDNumber}; menu={menu.defaultLabel}; label={option.Label}; disabled={option.Disabled}");
                    }
                var mergedOptions = new List<FloatMenuOption>();
                foreach (var menus in nativeMenus.GroupBy(m => m.defaultLabel))
                {
                    Command_FiveElementMenu merged = menus.First();
                    foreach (Command_FiveElementMenu member in menus.Skip(1)) merged.MergeWith(member);
                    List<FloatMenuOption> options = merged.BuildOptions(); mergedOptions.AddRange(options);
                    foreach (FloatMenuOption option in options)
                        Log.Message($"[GroupCastTest] UI MERGED menu={merged.defaultLabel}; label={option.Label}; disabled={option.Disabled}");
                }
                bool readyMenus = mergedOptions.Count == arts.Length && mergedOptions.All(o => !o.Disabled);
                Check(readyMenus,
                    "retained UI native merged menus ready", $"four actual Pawn.GetGizmos arts once each; merged options={mergedOptions.Count}; disabled={mergedOptions.Count(o => o.Disabled)}");
                Log.Message($"[GroupCastTest] UI {(readyGroup && readyMenus ? "READY" : "NOT READY")} four selected disposable test pawns including two real shadow clones; Fire/Wind attacks and self arts learned; camera at arena; paused; no save written.");
            }
            catch (Exception error) { Check(false, "retained UI fixture preparation", error.ToString()); }
        }

        private void ClearFixtures()
        {
            Find.Targeter?.StopTargeting(); Find.Selector?.ClearSelection();
            foreach (var saved in savedQueues)
                ((System.Collections.IList)saved.Key.GetValue(saved.Value.Key)).Clear();
            foreach (Pawn clone in fixtures.Where(p => p != null && ShadowCloneBarEntriesPatch.IsShadowClone(p)).ToList())
                if (!clone.Destroyed) ShadowCloneUtility.Dissipate(clone, false);
            foreach (Pawn pawn in fixtures)
            { NinjutsuCastFeedback.EndCustom(pawn, false); if (pawn != null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish); }
            fixtures.Clear(); activations.Clear();
            foreach (Thing thing in map.listerThings.AllThings.Where(t => !originals.Contains(t)).ToList())
                if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
        }
        private void Check(bool ok, string name, string detail)
        { if (ok) passed++; else failed++; Log.Message($"[GroupCastTest] {(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class GroupCastDiagnosticsActivationObserver
    {
        private static void Postfix(Ability __instance, LocalTargetInfo __0, bool __result) =>
            MapComponent_GroupCastDiagnostics.Active?.Record(__instance, __0, __result);
    }
}
