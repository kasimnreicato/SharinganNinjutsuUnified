using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Explicit command-line opt-in in a disposable profile only. This component
    // never advances colony AI and never writes a save.
    public sealed class MapComponent_ControlLearningDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed, simulatedTick;
        private IntVec3 origin;
        private readonly List<Pawn> fixtures = new List<Pawn>();
        private readonly HashSet<Thing> originalThings = new HashSet<Thing>();
        private readonly Dictionary<FieldInfo, object> originalQueues = new Dictionary<FieldInfo, object>();
        private MapComponent_ShadowCloneSequence sequence;
        private static readonly BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        public MapComponent_ControlLearningDiagnostics(Map map) : base(map) { }

        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            NinjutsuSystem.NinjaLaunchArguments216.Passed("control-learning-test") &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith(
                "/five-elements-qa", StringComparison.OrdinalIgnoreCase);

        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if (ran || !Permitted || Find.CurrentMap != map || Find.TickManager == null) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 10f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true;
            Run();
        }

        private void Run()
        {
            int originalTick = Find.TickManager.TicksGame;
            float originalMasterySpeed = NinjutsuBalance.S.masterySpeed;
            passed = failed = 0; simulatedTick = originalTick;
            Find.TickManager.Pause();
            foreach (Thing thing in map.listerThings.AllThings) originalThings.Add(thing);
            sequence = map.GetComponent<MapComponent_ShadowCloneSequence>();
            Log.Message("[ControlLearningTest] BEGIN isolated real Pawn/Ability fixtures; colony AI paused; no save writes.");
            try
            {
                if (!FindArena()) { Check(false, "arena", "no empty walkable fixture area"); return; }
                foreach (string fieldName in new[] { "charges", "bursts" })
                {
                    FieldInfo field = typeof(MapComponent_ShadowCloneSequence).GetField(fieldName, PrivateInstance);
                    originalQueues.Add(field, field.GetValue(sequence));
                    field.SetValue(sequence, Activator.CreateInstance(field.FieldType));
                }
                NinjutsuBalance.S.masterySpeed = 1f;
                Rand.PushState(2601001);
                try
                {
                    TestLearning(); ClearFixtures();
                    TestControlScaling(); ClearFixtures();
                    TestLegacyCapacity(); ClearFixtures();
                    TestCloneRules();
                    TestCloneCast(false); ClearFixtures();
                    TestCloneCast(true); ClearFixtures();
                    TestCloneChargeRecalculation(115f, 2); ClearFixtures();
                    TestCloneChargeRecalculation(29f, 0); ClearFixtures();
                }
                finally { Rand.PopState(); }
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                ClearFixtures();
                foreach (var entry in originalQueues) entry.Key.SetValue(sequence, entry.Value);
                NinjutsuBalance.S.masterySpeed = originalMasterySpeed;
                Find.TickManager.DebugSetTicksGame(originalTick);
                Find.TickManager.Pause();
                Find.ColonistBar?.MarkColonistsDirty();
                Log.Message($"[ControlLearningTest] SUMMARY pass={passed} fail={failed}; fixtures/queues cleaned; original tick/settings restored; paused; save not written.");
            }
            OpenQaDialog();
        }

        private bool FindArena()
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(map.Center, 75f, true))
            {
                if (!cell.InBounds(map)) continue;
                var cells = GenRadial.RadialCellsAround(cell, 5f, true).ToList();
                if (cells.Any(c => !c.InBounds(map) || !c.Standable(map) ||
                    c.GetThingList(map).Any(t => t is Pawn || t is Corpse || t is Building || t is Fire))) continue;
                origin = cell; return true;
            }
            return false;
        }

        private Pawn Fixture()
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                forceNoIdeo: true, forceNoGear: true, allowAddictions: false, forbidAnyTitle: true));
            fixtures.Add(pawn);
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = false; affinity.primary = (int)ChakraNature.Fire;
            affinity.innate = new List<int> { 0, 1, 2, 3, 4 };
            affinity.acquired.Clear(); affinity.practice.Clear();
            ChakraUtility.Ensure(pawn);
            GenSpawn.Spawn(pawn, origin, map, WipeMode.Vanish);
            if (pawn.drafter != null) pawn.drafter.Drafted = true;
            foreach (SkillRecord record in pawn.skills.skills) SetLevel(record, 0);
            Skills(pawn, 20, 20);
            return pawn;
        }

        private static void SetLevel(SkillRecord record, int level)
        {
            record.levelInt = level - record.Aptitude;
            record.xpSinceLastLevel = record.xpSinceMidnight = 0f;
        }
        private static void Skills(Pawn pawn, int control, int intellectual)
        {
            ChakraUtility.Comp(pawn).natureMastery = control * NinjaAttributes.PointsPerLevel;
            ChakraUtility.Comp(pawn).SetKnowledgeLevel(intellectual);
        }
        private static void SetField(object instance, string name, object value) =>
            instance.GetType().GetField(name, PrivateInstance).SetValue(instance, value);
        private static T ReadField<T>(object instance, string name) =>
            (T)instance.GetType().GetField(name, PrivateInstance).GetValue(instance);
        private static float BaseCapacity(HediffComp_Chakra chakra) =>
            (float)typeof(HediffComp_Chakra).GetProperty("BaseCapacity", PrivateInstance).GetValue(chakra, null);
        private static Ability Give(Pawn pawn, string name)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamed(name);
            if (pawn.abilities.GetAbility(def) == null) pawn.abilities.GainAbility(def);
            return pawn.abilities.GetAbility(def);
        }
        private static bool Near(float actual, float expected) => Mathf.Abs(actual - expected) < .002f;

        private void TestLearning()
        {
            Pawn pawn = Fixture();
            string[] arts = { "NS_GreatFireball", "NS_ShadowClone", "NS_Rasengan", "NS_Rasenshuriken" };
            for (int n = 0; n < arts.Length; n++)
            {
                NinjutsuGrade grade = (NinjutsuGrade)(n + 1);
                int control = NinjaRankUtility.RequiredProficiency(grade), intellectual = NinjaRankUtility.RequiredKnowledge(grade);
                Skills(pawn, control, intellectual);
                bool exact = NinjaRankUtility.CanLearn(pawn, arts[n], out string exactReason);
                Check(exact && NinjaRankUtility.MaximumGrade(pawn) == grade, $"{grade} exact skills", $"control={control}, intellect={intellectual}, canLearn={exact}, reason={exactReason ?? "none"}");
                Skills(pawn, control - 1, intellectual);
                Check(!NinjaRankUtility.CanLearn(pawn, arts[n], out _), $"{grade} control below by one", NinjaRankUtility.SkillRequirement(pawn, arts[n]));
                Skills(pawn, control, intellectual - 1);
                Check(!NinjaRankUtility.CanLearn(pawn, arts[n], out _), $"{grade} intellect below by one", NinjaRankUtility.SkillRequirement(pawn, arts[n]));
            }
            Skills(pawn, 20, 20);
            var chakra = ChakraUtility.Comp(pawn);
            SetField(chakra, "ninjaRank", 3);
            Give(pawn, "NS_Rasenshuriken"); Give(pawn, "NS_SageMode");
            bool thirdAllowed = NinjaRankUtility.CanLearn(pawn, "NS_Kirin", out string blocked);
            Check(thirdAllowed, "former Jonin can learn third S", blocked ?? "two S already known, no rank/count gate");
            var progress = ReadField<Dictionary<string, float>>(chakra, "learning");
            progress["NS_Kirin"] = progress["NS_GreatFireDestruction"] = 100000f;
            NinjutsuLearning.Sync(pawn);
            Check(new[] { "NS_Rasenshuriken", "NS_SageMode", "NS_Kirin", "NS_GreatFireDestruction" }
                .All(n => pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(n)) != null),
                "Sync grants additional S arts", "four S arts retained/learned without old count limit");
            Skills(pawn, 0, 0);
            var known = pawn.abilities.AllAbilitiesForReading.Select(a => a.def.defName).ToList();
            progress["NS_Rasengan"] = 100000f;
            NinjutsuLearning.Sync(pawn);
            Check(known.All(n => pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(n)) != null) &&
                pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_Rasengan")) == null,
                "Sync protects already learned arts", "lower skills preserve learned arts and block newly pending A art");
            var affinity = ChakraAffinityUtility.Get(pawn);
            affinity.noChakra = true;
            Check(NinjaRankUtility.CanLearn(pawn, "NS_EightGates", out _) &&
                !NinjaRankUtility.CanLearn(pawn, "NS_Transformation", out _),
                "no-chakra body path", "zero-skill Eight Gates allowed; chakra ninjutsu rejected");
        }

        private void TestControlScaling()
        {
            Pawn pawn = Fixture();
            var uses = ReadField<Dictionary<string, int>>(ChakraUtility.Comp(pawn), "masteryUses");
            foreach (string art in new[] { "NS_FlameBullet", "NS_GreatFireball", "NS_Chidori" })
            {
                Ability ability = Give(pawn, art);
                foreach (int control in new[] { 0, 20 })
                    foreach (int mastery in new[] { 0, 1 })
                    {
                        Skills(pawn, control, 20); uses[art] = mastery == 0 ? 0 : 50;
                        float expectedPower = (1f + control * .025f) * NinjutsuGrowth.Power(mastery,NinjutsuGrowth.Capacity(pawn)) * ChakraTrainingRules.NeutralPowerFactor(pawn, art);
                        float expectedRangeFactor = (1f + control * .015f) * NinjutsuGrowth.Range(mastery,NinjutsuGrowth.Capacity(pawn)) * ChakraTrainingRules.RangeFactor(pawn, art);
                        float expectedRange = art == "NS_GreatFireball" ? NinjutsuGrowth.FireballRange(pawn) : ability.def.verbProperties.range * expectedRangeFactor;
                        Check(Near(MasteryUtility.PowerFactor(pawn, art), expectedPower) &&
                            Near(MasteryUtility.RangeFactor(pawn, art), expectedRangeFactor) &&
                            Near(ability.verb.EffectiveRange, expectedRange), $"scaling {art} control{control} mastery{mastery}",
                            $"power={MasteryUtility.PowerFactor(pawn, art):0.###}/{expectedPower:0.###}; rangeFactor={MasteryUtility.RangeFactor(pawn, art):0.###}/{expectedRangeFactor:0.###}; actualRange={ability.verb.EffectiveRange:0.###}/{expectedRange:0.###}");
                    }
            }
            Skills(pawn, 20, 20);
            Check(new[] { "NS_EightGates", "SC_Asakujaku", "SC_Hirudora", "SC_Sekizo", "SC_NightGuy" }.All(n =>
                Near(ChakraControlScaling.PowerFactor(pawn, n), 1f) && Near(ChakraControlScaling.RangeFactor(pawn, n), 1f)),
                "pure body arts excluded from control buff", "all five taijutsu abilities receive no control power/range multiplier");
        }

        private void TestLegacyCapacity()
        {
            Pawn pawn = Fixture(); var chakra = ChakraUtility.Comp(pawn);
            SetField(chakra, "ninjaRank", 3); SetField(chakra, "rankCapacityMigrated", false);
            SetField(chakra, "legacyRankCapacityBonus", 0f); SetField(chakra, "trainedCapacity", 17f);
            float baseBefore = BaseCapacity(chakra);
            chakra.MigrateLegacyRankCapacity();
            float bonus = chakra.LegacyCapacityBonus;
            Check(Near(bonus, baseBefore * 1.1f) && Near(chakra.Maximum, baseBefore * 2.1f + 17f),
                "legacy Jonin capacity converted", $"base={baseBefore:0.###}; bonus={bonus:0.###}; maximum={chakra.Maximum:0.###}");
            SetField(chakra, "trainingPoints", 25000f); SetField(chakra, "ninjutsuUses", 100);
            chakra.MigrateLegacyRankCapacity();
            Check(Near(chakra.LegacyCapacityBonus, bonus) && Near(chakra.Maximum, BaseCapacity(chakra) + 17f + bonus),
                "legacy bonus frozen after growth", $"newBase={BaseCapacity(chakra):0.###}; savedBonus={chakra.LegacyCapacityBonus:0.###}");
            Pawn clone = ShadowCloneUtility.Create(pawn); fixtures.Add(clone);
            var cloneChakra = ChakraUtility.Comp(clone);
            cloneChakra.MigrateLegacyRankCapacity(); cloneChakra.MigrateLegacyRankCapacity();
            Check(Near(cloneChakra.LegacyCapacityBonus, bonus) && Near(cloneChakra.Maximum, chakra.Maximum) &&
                ReadField<bool>(cloneChakra, "rankCapacityMigrated"), "clone inherits frozen capacity once",
                $"sourceBonus={bonus:0.###}; cloneBonus={cloneChakra.LegacyCapacityBonus:0.###}; max={cloneChakra.Maximum:0.###}/{chakra.Maximum:0.###}");
        }

        private void TestCloneRules()
        {
            foreach (bool multiple in new[] { false, true })
            {
                float threshold = multiple ? 20f : 30f; int cap = multiple ? 15 : 5;
                Check(ShadowCloneRules.Count(50f + threshold - .01f, multiple) == 0 &&
                    ShadowCloneRules.Count(50f + threshold, multiple) == 1 &&
                    ShadowCloneRules.Count(50f + threshold * 2f, multiple) == 2 &&
                    ShadowCloneRules.Count(50f + threshold * cap, multiple) == cap &&
                    ShadowCloneRules.Count(10000f, multiple) == cap,
                    $"{(multiple ? "multi" : "ordinary")} count thresholds/cap", $"perClone={threshold}, cap={cap}");
                Check(ShadowCloneRules.Count(float.NaN, multiple) == 0 && ShadowCloneRules.Count(float.PositiveInfinity, multiple) == 0,
                    $"{(multiple ? "multi" : "ordinary")} invalid energy rejected", "NaN/infinity never spawn clones");
            }
        }

        private List<Pawn> NewClones() => map.mapPawns.AllPawnsSpawned
            .Where(p => !originalThings.Contains(p) && ShadowCloneBarEntriesPatch.IsShadowClone(p)).ToList();
        private void Step()
        {
            Find.TickManager.DebugSetTicksGame(++simulatedTick);
            sequence.MapComponentTick();
        }
        private void TestCloneCast(bool multiple)
        {
            Pawn pawn = Fixture(); var chakra = ChakraUtility.Comp(pawn);
            SetField(chakra, "trainedCapacity", 1000f);
            Ability ability = Give(pawn, ShadowCloneRules.AbilityName(multiple));
            LocalTargetInfo target = new LocalTargetInfo(pawn);
            chakra.chakra = multiple ? 19.99f : 29.99f; chakra.naturalEnergy = 90f;
            float rejectedEnergy = chakra.chakra;
            bool rejected = ability.Activate(target, target);
            Check(!rejected && !sequence.Busy(pawn) && !ability.OnCooldown && Near(chakra.chakra, rejectedEnergy) && NewClones().Count == 0,
                $"{ability.def.defName} insufficient real Activate", $"result={rejected}; busy={sequence.Busy(pawn)}; cooldown={ability.OnCooldown}; energy={chakra.chakra:0.###}");
            chakra.chakra = multiple ? 365f : 205f;
            float initialEnergy = chakra.chakra, initialNatural = chakra.naturalEnergy;
            int expectedCount = multiple ? 15 : 5;
            int chargeTicks = Mathf.RoundToInt((multiple ? 180 : 120) * MasteryUtility.ChargeFactor(pawn, ability.def.defName));
            bool activated = ability.Activate(target, target);
            bool queued = sequence.Busy(pawn), earlyBirth = false, multipleSameTick = false, conserved = true;
            var births = new List<int>(); int previousCount = 0;
            for (int tick = 1; tick <= chargeTicks + expectedCount * 12 + 30; tick++)
            {
                Step(); List<Pawn> clones = NewClones();
                if (tick < chargeTicks && clones.Count > 0) earlyBirth = true;
                if (clones.Count - previousCount > 1) multipleSameTick = true;
                if (clones.Count > previousCount) births.Add(tick);
                previousCount = clones.Count;
                foreach (Pawn clone in clones) if (!fixtures.Contains(clone)) fixtures.Add(clone);
                var pending = ReadField<List<ShadowCloneBurst>>(sequence, "bursts").Where(b => b.caster == pawn).ToList();
                float energy = chakra.chakra + clones.Sum(c => ChakraUtility.Comp(c)?.chakra ?? 0f) + pending.Sum(b => b.share * b.remaining);
                float natural = chakra.naturalEnergy + clones.Sum(c => ChakraUtility.Comp(c)?.naturalEnergy ?? 0f) + pending.Sum(b => b.naturalShare * b.remaining);
                if (!Near(energy, initialEnergy) || !Near(natural, initialNatural)) conserved = false;
                if (!sequence.Busy(pawn)) break;
            }
            var complete = NewClones();
            Check(activated && queued && !earlyBirth && complete.Count == expectedCount && !sequence.Busy(pawn),
                $"{ability.def.defName} real cast and sequence", $"activated={activated}; queued={queued}; charge={chargeTicks}; births={complete.Count}/{expectedCount}; first={(births.Count == 0 ? -1 : births[0])}; ended={!sequence.Busy(pawn)}");
            Check(!multipleSameTick && births.Count == expectedCount && births.Zip(births.Skip(1), (a, b) => b - a).All(gap => gap >= 6 && gap <= 12),
                $"{ability.def.defName} staggered births", "birthTicks=" + string.Join(",", births));
            float finalEnergy = chakra.chakra + complete.Sum(c => ChakraUtility.Comp(c)?.chakra ?? 0f);
            float finalNatural = chakra.naturalEnergy + complete.Sum(c => ChakraUtility.Comp(c)?.naturalEnergy ?? 0f);
            Check(conserved && Near(finalEnergy, initialEnergy) && Near(finalNatural, initialNatural),
                $"{ability.def.defName} both energy pools conserved", $"chakra={finalEnergy:0.###}/{initialEnergy:0.###}; natural={finalNatural:0.###}/{initialNatural:0.###}; pending included at every step={conserved}");
        }

        private void TestCloneChargeRecalculation(float remainingEnergy, int expectedCount)
        {
            Pawn pawn = Fixture(); var chakra = ChakraUtility.Comp(pawn);
            SetField(chakra, "trainedCapacity", 1000f);
            Ability ability = Give(pawn, "NS_ShadowClone");
            LocalTargetInfo target = new LocalTargetInfo(pawn);
            chakra.chakra = 155f; chakra.naturalEnergy = 90f;
            int chargeTicks = Mathf.RoundToInt(120 * MasteryUtility.ChargeFactor(pawn, ability.def.defName));
            bool activated = ability.Activate(target, target);
            for (int tick = 0; tick < chargeTicks / 2; tick++) Step();
            chakra.chakra = remainingEnergy;
            int cooldownBefore = ability.CooldownTicksRemaining;
            bool repeated = ability.Activate(target, target);
            Check(activated && !repeated && sequence.Busy(pawn) &&
                ability.CooldownTicksRemaining == cooldownBefore && Near(chakra.chakra, remainingEnergy) &&
                Near(chakra.naturalEnergy, 90f) && ReadField<List<ShadowCloneCharge>>(sequence, "charges").Count(c => c.caster == pawn) == 1,
                $"ordinary charge {remainingEnergy:0} repeated Activate rejected",
                $"first={activated}; repeated={repeated}; cooldown={ability.CooldownTicksRemaining}/{cooldownBefore}; energy={chakra.chakra:0.###}; one queued charge");
            for (int tick = 0; tick <= chargeTicks + expectedCount * 12 + 30 && sequence.Busy(pawn); tick++)
            {
                Step();
                foreach (Pawn clone in NewClones()) if (!fixtures.Contains(clone)) fixtures.Add(clone);
            }
            List<Pawn> clones = NewClones();
            float energy = chakra.chakra + clones.Sum(c => ChakraUtility.Comp(c)?.chakra ?? 0f);
            float natural = chakra.naturalEnergy + clones.Sum(c => ChakraUtility.Comp(c)?.naturalEnergy ?? 0f);
            bool cooldownValid = expectedCount != 0 || !ability.OnCooldown;
            Check(clones.Count == expectedCount && !sequence.Busy(pawn) && cooldownValid &&
                Near(energy, remainingEnergy) && Near(natural, 90f),
                $"ordinary charge 155 to {remainingEnergy:0} recalculates births",
                $"births={clones.Count}/{expectedCount}; ended={!sequence.Busy(pawn)}; cooldown={ability.OnCooldown}; chakra={energy:0.###}/{remainingEnergy:0.###}; natural={natural:0.###}/90");
        }

        private void OpenQaDialog()
        {
            // This helper touches only the disposable quicktest colony in this
            // explicitly opted-in profile. It leaves a visible UI for inspection.
            try
            {
                Pawn pawn = originalThings.OfType<Pawn>().FirstOrDefault(p => p.Spawned && !p.Dead &&
                    p.IsColonistPlayerControlled && p.RaceProps.Humanlike);
                if (pawn == null) { Log.Message("[ControlLearningTest] UI SKIPPED no original colonist"); return; }
                var affinity = ChakraAffinityUtility.Ensure(pawn);
                affinity.noChakra = false;
                ChakraUtility.Ensure(pawn);
                Skills(pawn, 12, 7);
                foreach (string art in new[] { "NS_GreatFireball", "NS_ShadowClone", "NS_MultiShadowClone", "NS_Rasengan", "NS_Rasenshuriken", "NS_GreatFireDestruction" }) Give(pawn, art);
                Find.Selector.ClearSelection(); Find.Selector.Select(pawn);
                Find.WindowStack.Add(new Dialog_NinjutsuMastery(pawn));
                Log.Message("[ControlLearningTest] UI READY original quicktest colonist selected; control12/intellect7; six demonstration arts; no save written.");
            }
            catch (Exception error) { Log.Warning("[ControlLearningTest] UI helper skipped: " + error); }
        }

        private void ClearFixtures()
        {
            if (sequence != null && originalQueues.Count > 0)
            {
                ReadField<List<ShadowCloneBurst>>(sequence, "bursts").Clear();
                ReadField<List<ShadowCloneCharge>>(sequence, "charges").Clear();
            }
            foreach (Pawn clone in NewClones())
                if (!clone.Destroyed) ShadowCloneUtility.Dissipate(clone, false);
            foreach (Pawn pawn in fixtures)
            {
                NinjutsuCastFeedback.EndCustom(pawn, false);
                if (pawn != null && !pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
            }
            fixtures.Clear();
            foreach (Thing thing in map.listerThings.AllThings.Where(t => !originalThings.Contains(t)).ToList())
                if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
        }
        private void Check(bool ok, string name, string detail)
        {
            if (ok) passed++; else failed++;
            Log.Message($"[ControlLearningTest] {(ok ? "PASS" : "FAIL")} {name}: {detail}");
        }
    }
}
