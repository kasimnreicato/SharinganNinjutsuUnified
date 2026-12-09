using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public sealed class GameComponent_IzanagiAwakening : GameComponent
    {
        internal const string TripleEye = "SC_TripleTomoeHediff";
        private Dictionary<int, bool> outcomes = new Dictionary<int, bool>();
        private bool tripleRulesInitialized;

        public GameComponent_IzanagiAwakening(Game game) { }

        private static GameComponent_IzanagiAwakening CurrentData =>
            Current.Game?.GetComponent<GameComponent_IzanagiAwakening>();

        internal static void AwakenTriple(Pawn pawn, Hediff eye)
        {
            var data = CurrentData;
            if (data != null && !CloneCreationRules.IsTemporaryClone(pawn) && data.AwakeningResult(pawn))
                eye.TryGetComp<HediffComp_SharinganEvolution>().TripleIzanagi = true;
        }

        internal static bool HasTripleIzanagi(Hediff eye) =>
            eye.def.defName == TripleEye && HasUsableEyePart(eye) &&
            eye.TryGetComp<HediffComp_SharinganEvolution>()?.TripleIzanagi == true;

        internal static bool HasUsableEyePart(Hediff eye) =>
            eye.Part != null && !eye.pawn.health.hediffSet.PartIsMissing(eye.Part);

        internal static int ActivationPercent => SharinganModEntry.Settings?.izanagiActivationPercent ??
            SharinganSettings.DefaultIzanagiActivationPercent;

        internal static string PassiveTip => "NS_IzanagiActivationTooltip".Translate(ActivationPercent);

        internal static bool RollPercent(int percent) => percent >= 100 || (percent > 0 && Rand.Chance(percent / 100f));

        private bool AwakeningResult(Pawn pawn)
        {
            if (outcomes.TryGetValue(pawn.thingIDNumber, out bool awakened)) return awakened;

            awakened = RollPercent(SharinganModEntry.Settings?.izanagiAwakeningPercent ??
                SharinganSettings.DefaultIzanagiAwakeningPercent);
            outcomes.Add(pawn.thingIDNumber, awakened);
            if (awakened && pawn.Faction == Faction.OfPlayer)
                Messages.Message("NS_IzanagiNewAwakening".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
            return awakened;
        }

        [DebugAction("Ninjutsu", "测试觉醒伊邪那岐 / Test Izanagi awakening",
            allowedGameStates = AllowedGameStates.PlayingOnMap)]
        public static void DebugAwaken()
        {
            if (!Prefs.DevMode) return;
            var pawn = Find.Selector.SingleSelectedThing as Pawn;
            if (CurrentData?.GrantForTest(pawn) != true)
            {
                Messages.Message("NS_DebugIzanagiSelectPawn".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            Messages.Message("NS_IzanagiNewAwakening".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
        }

        internal bool GrantForTest(Pawn pawn)
        {
            if (pawn == null || pawn.Dead || CloneCreationRules.IsTemporaryClone(pawn)) return false;
            var tripleEyes = TripleEyes(pawn).ToList();
            var mangekyoEyes = MangekyoTechniqueUtility.TechniqueComps(pawn).Where(eye => HasUsableEyePart(eye.parent)).ToList();
            var rinneganEyes = pawn.health.hediffSet.hediffs.Where(HasUsableEyePart)
                .Select(eye => eye.TryGetComp<HediffComp_Rinnegan>()).Where(eye => eye != null).ToList();
            if (tripleEyes.Count == 0 && mangekyoEyes.Count == 0 && rinneganEyes.Count == 0) return false;

            outcomes[pawn.thingIDNumber] = true;
            foreach (var eye in tripleEyes) eye.TripleIzanagi = true;
            foreach (var eye in mangekyoEyes) eye.GrantIzanagi();
            foreach (var eye in rinneganEyes) eye.GrantIzanagi();
            return true;
        }

        public override void StartedNewGame() => tripleRulesInitialized = true;

        public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(() =>
        {
            bool migrateTripleEyes = !tripleRulesInitialized;
            tripleRulesInitialized = true;
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)
            {
                if (CloneCreationRules.IsTemporaryClone(pawn)) continue;
                bool awakened = outcomes.TryGetValue(pawn.thingIDNumber, out bool recorded) && recorded;
                foreach (var eye in pawn.health.hediffSet.hediffs)
                    eye.TryGetComp<HediffComp_Rinnegan>()?.RecoverLegacyIzanagi(awakened);

                if (!migrateTripleEyes) continue;
                var ownMangekyo = MangekyoTechniqueUtility.TechniqueComps(pawn)
                    .Where(eye => eye.IsOwnAwakenedEye(pawn)).ToList();
                if (ownMangekyo.Count > 0 && !outcomes.ContainsKey(pawn.thingIDNumber))
                    outcomes.Add(pawn.thingIDNumber,
                        ownMangekyo.Any(eye => eye.HasTechnique(MangekyoTechnique.Izanagi)));

                if (pawn.Faction != Faction.OfPlayer) continue;
                var tripleEyes = TripleEyes(pawn).ToList();
                if (tripleEyes.Count > 0 && AwakeningResult(pawn))
                    foreach (var eye in tripleEyes) eye.TripleIzanagi = true;
            }
        });

        private static IEnumerable<HediffComp_SharinganEvolution> TripleEyes(Pawn pawn) =>
            pawn.health.hediffSet.hediffs.Where(eye => eye.def.defName == TripleEye && HasUsableEyePart(eye))
                .Select(eye => eye.TryGetComp<HediffComp_SharinganEvolution>()).Where(comp => comp != null);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref outcomes, "izanagiAwakeningOutcomes", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref tripleRulesInitialized, "izanagiTripleRulesInitialized", false);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && outcomes == null)
                outcomes = new Dictionary<int, bool>();
        }
    }
}

