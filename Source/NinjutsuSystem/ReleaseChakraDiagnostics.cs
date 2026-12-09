using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Bounded release regressions, disabled outside the disposable test profile.
    public sealed class MapComponent_ReleaseChakraDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed;
        private static readonly BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<Pawn> fixtures = new List<Pawn>();

        public MapComponent_ReleaseChakraDiagnostics(Map map) : base(map) { }

        public override void MapComponentUpdate()
        {
            base.MapComponentUpdate();
            if (ran || Find.CurrentMap != map || Find.TickManager == null ||
                !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !NinjutsuSystem.NinjaLaunchArguments216.Passed("release-readiness-test") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith(
                    "/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 10f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true;
            Run();
        }

        private void Run()
        {
            int originalTick = Find.TickManager.TicksGame;
            Find.TickManager.Pause();
            Log.Message("[ReleaseReadinessChakra] BEGIN exact daily capacity and save compatibility; no colony save writes.");
            Rand.PushState(261001);
            try
            {
                Check(Scribe.mode == LoadSaveMode.Inactive, "scribe idle", Scribe.mode.ToString());
                TestDailyGrowth(1000f);
                TestDailyGrowth(100000f);
                TestSaveRoundTrip(false);
                TestSaveRoundTrip(true);
                TestNoChakra();
                TestPillHistory();
                TestBirthProbabilities();
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                if (Scribe.mode == LoadSaveMode.Saving) Scribe.saver.ForceStop();
                else if (Scribe.mode != LoadSaveMode.Inactive) Scribe.loader.ForceStop();
                foreach (Pawn pawn in fixtures) if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
                fixtures.Clear();
                Find.TickManager.DebugSetTicksGame(originalTick);
                Find.TickManager.Pause();
                Rand.PopState();
                Log.Message($"[ReleaseReadinessChakra] SUMMARY pass={passed} fail={failed}; fixtures removed; ticks restored; no colony save written.");
            }
        }

        private Pawn Fixture()
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,
                Faction.OfPlayer, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                forceNoIdeo: true, forceNoGear: true, allowAddictions: false, forbidAnyTitle: true));
            fixtures.Add(pawn);
            HediffComp_ChakraAffinity affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = false;
            affinity.primary = (int)ChakraNature.Fire;
            affinity.innate = new List<int> { 0, 1, 2, 3, 4 };
            affinity.acquired.Clear(); affinity.trainingNature = -1;
            ChakraUtility.Ensure(pawn);
            var body=DailyTraining.Body(pawn);body.PrepareTraining();body.dailyAllocation=new List<int>{5,0,0,5,0,0};
            return pawn;
        }

        private static void Set(HediffComp_Chakra comp, string name, object value) =>
            typeof(HediffComp_Chakra).GetField(name, Fields).SetValue(comp, value);
        private static double Residue(HediffComp_Chakra comp) =>
            (double)typeof(HediffComp_Chakra).GetField("trainedCapacityRemainder", Fields).GetValue(comp);

        private void TestDailyGrowth(float start)
        {
            HediffComp_Chakra comp = ChakraUtility.Comp(Fixture());
            Set(comp, "trainedCapacity", start); Set(comp, "trainedCapacityRemainder", 0d);
            for (int tick = 0; tick < ChakraMeridian.SessionTicks; tick++) comp.TrainCapacityTick();
            Check(comp.TrainedCapacity == start + 5f && comp.TrainingTicksToday == 5000,
                $"daily +5 from {start:0}", $"capacity={comp.TrainedCapacity:0.######}; ticks={comp.TrainingTicksToday}; residue={Residue(comp):G}");
            comp.TrainCapacityTick();
            Check(comp.TrainedCapacity == start + 5f, $"daily cap from {start:0}", "extra training tick does not add capacity");
            int nextDay = (Find.TickManager.TicksGame / 60000 + 1) * 60000;
            Find.TickManager.DebugSetTicksGame(nextDay);
            for (int tick = 0; tick < ChakraMeridian.SessionTicks; tick++) comp.TrainCapacityTick();
            Check(comp.TrainedCapacity == start + 10f && comp.TrainingTicksToday == 5000,
                $"next-day +5 from {start:0}", $"capacity={comp.TrainedCapacity:0.######}");
        }

        private void TestSaveRoundTrip(bool oldSave)
        {
            HediffComp_Chakra original = ChakraUtility.Comp(Fixture());
            Set(original, "trainedCapacity", 100000f); Set(original, "trainedCapacityRemainder", 0d);
            for (int i = 0; i < 1234; i++) original.TrainCapacityTick();
            string file = Path.Combine(GenFilePaths.SaveDataFolderPath,
                oldSave ? "release-chakra-old-fixture.xml" : "release-chakra-fixture.xml");
            Scribe.saver.InitSaving(file, "chakraFixture");
            original.CompExposeData();
            Scribe.saver.FinalizeSaving();
            if (oldSave)
            {
                XmlDocument document = new XmlDocument(); document.Load(file);
                XmlNode residue = document.DocumentElement["chakraTrainedCapacityRemainder"];
                if (residue != null) residue.ParentNode.RemoveChild(residue);
                document.Save(file);
            }
            HediffComp_Chakra loaded = ChakraUtility.Comp(Fixture());
            Scribe.loader.InitLoading(file);
            loaded.CompExposeData();
            Scribe.loader.FinalizeLoading();
            if (oldSave)
            {
                Check(loaded.TrainedCapacity == original.TrainedCapacity && Residue(loaded) == 0d,
                    "legacy float save loads without new residue", $"capacity={loaded.TrainedCapacity}; residue={Residue(loaded)}");
            }
            else
            {
                Check(loaded.TrainedCapacity == original.TrainedCapacity &&
                    Math.Abs(Residue(loaded) - Residue(original)) < 1e-12 && loaded.TrainingTicksToday == 1234,
                    "new save preserves fractional residue and daily progress", $"capacity={loaded.TrainedCapacity}; ticks={loaded.TrainingTicksToday}");
                for (int i = 1234; i < 5000; i++) loaded.TrainCapacityTick();
                Check(loaded.TrainedCapacity == 100005f, "continued training after load reaches exact +5", $"capacity={loaded.TrainedCapacity}");
                HediffComp_Chakra copy = ChakraUtility.Comp(Fixture()); copy.CopyForWoodClone(original);
                Check(copy.TrainedCapacity == original.TrainedCapacity && Residue(copy) == Residue(original),
                    "clone capacity preserves rounding residue", $"capacity={copy.TrainedCapacity}; residue={Residue(copy):G}");
            }
        }

        private void TestNoChakra()
        {
            Pawn pawn = Fixture(); ChakraAffinityUtility.Get(pawn).noChakra = true;
            ChakraUtility.Ensure(pawn);
            Check(ChakraUtility.Comp(pawn) == null && !ChakraAffinityUtility.Allowed(pawn, "NS_Rasengan", out _) &&
                !NinjaRankUtility.CanLearn(pawn, "NS_GreatFireball", out _) &&
                NinjaRankUtility.CanLearn(pawn, "NS_EightGates", out _),
                "no chakra remains taijutsu-only", "no reservoir, no ninjutsu learning/casting, eight gates allowed");
        }

        private void TestPillHistory()
        {
            SoldierPillDoseHistory history = new SoldierPillDoseHistory();
            float first = history.TakeDose(0), second = history.TakeDose(1), third = history.TakeDose(2);
            Check(Math.Abs(first - 1f) < 1e-6 && Math.Abs(second - .4f) < 1e-6 && Math.Abs(third - .16f) < 1e-6,
                "pill recovery declines per dose", $"multipliers={first}/{second}/{third}");
            Check(history.FinishEffect(60001) == 0 && history.FinishEffect(60002) == 3 && history.FinishEffect(60003) == 0,
                "pill aftermath triggers once after final full-day effect", "three-dose peak survives until expiry");
            history.Prune(180002);
            Check(history.doseTicks.Count == 0 && history.TakeDose(180002) == 1f,
                "pill tolerance expires after three days", "full recovery returns after all prior doses age out");
        }

        private void TestBirthProbabilities()
        {
            int[] counts = new int[6];
            for (int roll = 0; roll < 100; roll++) counts[ChakraAffinityRules.InnateCount(roll)]++;
            Check(counts[0] == 30 && counts[1] == 61 && counts[2] == 5 && counts[3] == 3 && counts[5] == 1,
                "birth probabilities unchanged", "no chakra 30%, one 61%, two 5%, three 3%, five 1%");
        }

        private void Check(bool ok, string name, string detail)
        {
            if (ok) passed++; else failed++;
            Log.Message($"[ReleaseReadinessChakra] {(ok ? "PASS" : "FAIL")} {name}: {detail}");
        }
    }
}
