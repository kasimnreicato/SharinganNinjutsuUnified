using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class MapComponent_FlyingRaijinLearningDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed;
        private IntVec3 origin;
        private readonly List<Pawn> pawns = new List<Pawn>();
        private readonly List<Thing> things = new List<Thing>();
        public MapComponent_FlyingRaijinLearningDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            NinjutsuSystem.NinjaLaunchArguments216.Passed("flying-raijin-learning-test") &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase);
        public override void MapComponentUpdate()
        {
            if (ran || !Permitted || Find.CurrentMap != map || Find.TickManager == null) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 12f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true; Find.TickManager.Pause();
            NinjutsuSettings settings = NinjutsuMod.Settings;
            bool temporarySettings = settings == null;
            if (temporarySettings) settings = NinjutsuMod.Settings = new NinjutsuSettings();
            float oldLearning = settings.learningSpeed, oldCost = settings.chakraCost;
            bool oldOverdraw = settings.allowOverdraw;
            settings.learningSpeed = settings.chakraCost = 1f; settings.allowOverdraw = false;
            Log.Message("[FlyingRaijinLearningTest] BEGIN actual XML scroll doer/Ability.Activate/clone inheritance; isolated; no save writes.");
            Rand.PushState(2601007);
            try
            {
                origin = GenRadial.RadialCellsAround(map.Center, 75f, true).Where(c => c.InBounds(map) &&
                    GenRadial.RadialCellsAround(c, 6f, true).All(p => p.InBounds(map) && p.Standable(map) &&
                        !p.GetThingList(map).Any(t => t is Pawn || t is Fire || t is Building)))
                    .Select(c => (IntVec3?)c).FirstOrDefault() ?? IntVec3.Invalid;
                if (!origin.IsValid) throw new InvalidOperationException("No safe flight learning fixture area.");
                Run();
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                if (FlyingRaijinUtility.MarkThingDef != null)
                    foreach (Thing mark in map.listerThings.ThingsOfDef(FlyingRaijinUtility.MarkThingDef).ToList())
                        if (pawns.Contains(mark.TryGetComp<CompFlyingRaijinMarkThing>()?.Caster)) mark.Destroy(DestroyMode.Vanish);
                foreach (Pawn pawn in pawns) if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
                foreach (Thing thing in things) if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
                settings.learningSpeed = oldLearning; settings.chakraCost = oldCost; settings.allowOverdraw = oldOverdraw;
                if (temporarySettings) NinjutsuMod.Settings = null;
                Rand.PopState(); Find.ColonistBar?.MarkColonistsDirty(); Find.TickManager.Pause();
                Log.Message($"[FlyingRaijinLearningTest] SUMMARY pass={passed} fail={failed}; fixtures/settings cleaned; paused; no save written.");
            }
        }
        private Pawn Fixture(int offset = 0)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true, mustBeCapableOfViolence: true));
            pawns.Add(pawn);
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = false; affinity.primary = (int)ChakraNature.Fire;
            affinity.innate = new List<int> { (int)ChakraNature.Fire }; affinity.acquired.Clear(); ChakraUtility.Ensure(pawn);
            GenSpawn.Spawn(pawn, origin + new IntVec3(0, 0, offset), map);
            Skills(pawn, 16, 10); ChakraUtility.Comp(pawn).chakra = 100f;
            return pawn;
        }
        private static void Skills(Pawn pawn, int control, int intellect)
        {
            ChakraUtility.Comp(pawn).natureMastery = control * NinjaAttributes.PointsPerLevel;
            ChakraUtility.Comp(pawn).SetKnowledgeLevel(intellect);
        }
        private static Ability Ability(Pawn pawn, string id) => pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(id));
        private static bool Pair(Pawn pawn) => Ability(pawn, FlyingRaijinLearning.Record) != null && Ability(pawn, FlyingRaijinLearning.Blink) != null;
        private void Run()
        {
            Pawn source = Fixture();
            FlyingRaijinLearning.Sync(source);
            Check(!Pair(source) && !FlyingRaijinLearning.Learned(source), "new chakra users receive no free flight", "no record and no paired abilities after calibration");
            source.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(FlyingRaijinLearning.Record));
            source.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(FlyingRaijinLearning.Blink));
            Thing oldMark = GenSpawn.Spawn(FlyingRaijinUtility.MarkThingDef, origin + new IntVec3(3, 0, 0), map);
            oldMark.TryGetComp<CompFlyingRaijinMarkThing>().Caster = source; things.Add(oldMark);
            bool unlearnedCast = Ability(source, FlyingRaijinLearning.Record).Activate(new LocalTargetInfo(origin + new IntVec3(4, 0, 0)), LocalTargetInfo.Invalid);
            FlyingRaijinLearning.Sync(source);
            Check(!unlearnedCast && Ability(source, FlyingRaijinLearning.Record) == null && Ability(source, FlyingRaijinLearning.Blink) == null &&
                !oldMark.Destroyed && oldMark.TryGetComp<CompFlyingRaijinMarkThing>().Caster == source,
                "legacy free abilities removed but existing marks retained", $"blockedActivate={!unlearnedCast}; markRetained={!oldMark.Destroyed}");

            Book book = (Book)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_ScrollFlyingRaijin")); things.Add(book);
            BookOutcomeDoer_LearnNinjutsu doer = book.BookComp.Doers.OfType<BookOutcomeDoer_LearnNinjutsu>().Single();
            var chakra = ChakraUtility.Comp(source);
            Skills(source, 15, 10); doer.OnReadingTick(source, FlyingRaijinLearning.Required);
            Check(chakra.Progress(FlyingRaijinLearning.Record) == 0f && !NinjaRankUtility.CanLearn(source, FlyingRaijinLearning.Record, out _),
                "control 15 blocks actual flight scroll", "progress remains zero");
            Skills(source, 16, 9); doer.OnReadingTick(source, FlyingRaijinLearning.Required);
            Check(chakra.Progress(FlyingRaijinLearning.Record) == 0f && !NinjaRankUtility.CanLearn(source, FlyingRaijinLearning.Record, out _),
                "intellect 9 blocks actual flight scroll", "progress remains zero");
            Skills(source, 16, 10);
            Check(NinjaRankUtility.Grade(FlyingRaijinLearning.Record) == NinjutsuGrade.S && NinjaRankUtility.Grade(FlyingRaijinLearning.Blink) == NinjutsuGrade.S &&
                NinjaRankUtility.CanLearn(source, FlyingRaijinLearning.Record, out _) && doer.DoesProvidesOutcome(source),
                "exact S requirements unlock study", "control16/intellect10; both ability labels S");
            doer.OnReadingTick(source, FlyingRaijinLearning.Required);
            Check(FlyingRaijinLearning.Learned(source) && Pair(source) && !doer.DoesProvidesOutcome(source),
                "one real scroll completion unlocks both abilities", $"record={chakra.Progress(FlyingRaijinLearning.Record)}; paired={Pair(source)}");
            source.abilities.RemoveAbility(DefDatabase<AbilityDef>.GetNamed(FlyingRaijinLearning.Record));
            source.abilities.RemoveAbility(DefDatabase<AbilityDef>.GetNamed(FlyingRaijinLearning.Blink));
            Skills(source, 0, 0); NinjutsuLearning.Sync(source);
            Check(Pair(source), "saved completed learning restores pair after skills fall", "knowledge remains learned; no automatic free record is created");
            float before = chakra.chakra;
            bool mark = Ability(source, FlyingRaijinLearning.Record).Activate(new LocalTargetInfo(origin + new IntVec3(5, 0, 0)), LocalTargetInfo.Invalid);
            bool blink = Ability(source, FlyingRaijinLearning.Blink).Activate(new LocalTargetInfo(oldMark.Position), LocalTargetInfo.Invalid);
            Check(mark && blink && source.Position == oldMark.Position && Math.Abs(chakra.chakra - (before - FlyingRaijinUtility.BlinkChakraCost)) < .01f,
                "learned mark and blink use real Activate and chakra", $"mark={mark}; blink={blink}; chakra={chakra.chakra}/{before-FlyingRaijinUtility.BlinkChakraCost}");

            Type cloneType = typeof(ChakraUtility).Assembly.GetType("NinjutsuSystem.ShadowCloneUtility", true);
            Pawn clone = (Pawn)AccessTools.Method(cloneType, "Create").Invoke(null, new object[] { source });
            if (clone == null) throw new InvalidOperationException("Real inherited clone failed.");
            pawns.Add(clone); clone.jobs.StopAll();
            bool independent = FlyingRaijinUtility.CollectMarks(clone, map).Count == 0;
            IntVec3 cloneMarkCell = origin + new IntVec3(5, 0, 2);
            bool cloneMark = Pair(clone) && Ability(clone, FlyingRaijinLearning.Record).Activate(new LocalTargetInfo(cloneMarkCell), LocalTargetInfo.Invalid);
            bool cloneBlink = Pair(clone) && Ability(clone, FlyingRaijinLearning.Blink).Activate(new LocalTargetInfo(cloneMarkCell), LocalTargetInfo.Invalid);
            Check(FlyingRaijinLearning.Learned(clone) && independent && cloneMark && cloneBlink && clone.Position == cloneMarkCell,
                "real clone inherits learned flight and uses own marks", $"paired={Pair(clone)}; separateMarks={independent}; mark={cloneMark}; blink={cloneBlink}");

            Pawn empty = Fixture(4); ChakraAffinityUtility.Get(empty).noChakra = true; ChakraUtility.Ensure(empty);
            empty.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(FlyingRaijinLearning.Record));
            bool emptyCast = Ability(empty, FlyingRaijinLearning.Record).Activate(new LocalTargetInfo(origin + new IntVec3(4, 0, 4)), LocalTargetInfo.Invalid);
            doer.OnReadingTick(empty, FlyingRaijinLearning.Required); FlyingRaijinLearning.Sync(empty);
            Check(!emptyCast && ChakraUtility.Comp(empty) == null && !FlyingRaijinLearning.Learned(empty) && !Pair(empty) &&
                !NinjaRankUtility.CanLearn(empty, FlyingRaijinLearning.Record, out _), "no chakra blocks learning and casting", "no reservoir, no learning record, no abilities");
        }
        private void Check(bool ok, string name, string detail)
        { if (ok) passed++; else failed++; Log.Message($"[FlyingRaijinLearningTest] {(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    }
}
