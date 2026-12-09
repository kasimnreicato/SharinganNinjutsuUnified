using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    // One saved ledger per pawn, shared by both training jobs. Editing the plan
    // never refunds points already spent today.
    public static class DailyTraining
    {
        public const int Limit = 15;
        public static int BaseQuota => NinjutsuMod.Settings?.dailyTrainingPoints ?? Limit;
        public const int Count = 8;
        public const int Genjutsu = 6;
        public const int Knowledge = 7;
        public static readonly int[] Order = { 5, 3, Genjutsu, Knowledge, 1, 2, 0, 4 };
        internal static readonly int[] ChakraBranches = { 4, 0, 5, Genjutsu, Knowledge };
        private static readonly string[] Labels =
            { "Sei", "Riki", "Soku", "Tai", "In", "Nin", "Gen", "Ken" };

        public static bool ChakraCategory(int i) => i == 0 || i == 4 || i == 5 || i == Genjutsu || i == Knowledge;

        public static int NextChakra(Pawn pawn)
        {
            if (Body(pawn) == null) return -1;
            int preferred = ChakraUtility.Comp(pawn)?.trainingBranch ?? 0;
            if (ChakraCategory(preferred) && Can(pawn, preferred)) return preferred;
            foreach (int branch in ChakraBranches)
                if (Can(pawn, branch)) return branch;
            return -1;
        }

        public static string Label(int category) => NinjaLocalization.T("NUI_Attribute" + Labels[category], "").TrimEnd();
        public static HediffComp_Taijutsu Body(Pawn pawn) => TaijutsuUtility.Ensure(pawn);
        public static bool Can(Pawn pawn, int category) => Body(pawn)?.TrainingRemaining(category) > .0000001;
        public static void Open(Pawn pawn) { if (pawn != null) Find.WindowStack.Add(new Dialog_TrainingPlan(pawn)); }
        internal static List<int> CreateDefaultPlan(Pawn pawn)
        {
            var weights = ChakraAffinityUtility.Get(pawn)?.HasNoChakra == true
                ? new[] { 0, 6, 4, 5, 0, 0, 0, 0 }
                : new[] { 3, 0, 0, 3, 3, 3, 0, 3 };
            if (NinjaAttributes.Knowledge(pawn) >= NinjaAttributes.MaxLevel)
                weights[Knowledge] = 0;

            int quota = BaseQuota;
            int totalWeight = weights.Sum();
            var plan = weights.Select(weight => weight * quota / totalWeight).ToList();
            // Use the largest fractional shares for points left after rounding.
            foreach (int category in Enumerable.Range(0, Count)
                .OrderByDescending(category => weights[category] * quota % totalWeight)
                .Take(quota - plan.Sum()))
                plan[category]++;
            return plan;
        }

        public static void AutoAllocate(Pawn pawn) => TryAutoAllocate(pawn);

        public static int AutoAllocateColonists()
        {
            if (Current.Game == null || Current.ProgramState != ProgramState.Playing) return 0;

            var colonists = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoLodgers.ToArray();
            int count = 0;
            foreach (Pawn pawn in colonists)
                if (TryAutoAllocate(pawn)) count++;
            return count;
        }

        internal static void AutoAllocateColonistsAndNotify()
        {
            int updated = AutoAllocateColonists();
            string message = updated == 0 ? NinjaLocalization.T("NUI_AutoAllocateNoColonists") :
                NinjaLocalization.T("NUI_AutoAllocateResult", updated);
            Messages.Message(message, MessageTypeDefOf.NeutralEvent, false);
        }

        private static bool TryAutoAllocate(Pawn pawn)
        {
            var body = Body(pawn);
            if (body == null) return false;
            body.PrepareTraining();
            var chakra = ChakraUtility.Comp(pawn);
            var points = new[]
            {
                chakra?.TrainedCapacity ?? 0f, body.strength, body.agility, body.endurance,
                chakra?.sealControl ?? 0f, chakra?.natureMastery ?? 0f,
                NinjaAttributes.GenjutsuPoints(pawn), NinjaAttributes.KnowledgePoints(pawn)
            };
            bool noChakra = ChakraAffinityUtility.Get(pawn)?.HasNoChakra == true;
            var eligible = Order.Where(i => !(noChakra && ChakraCategory(i)) &&
                (i != Knowledge || NinjaAttributes.Knowledge(pawn) < NinjaAttributes.MaxLevel)).ToArray();
            var plan = new List<int>(new int[Count]);
            var used = body.dailySpent.Select(n => (int)Math.Ceiling(Math.Max(0d, n - 1e-7))).ToArray();
            int totalLimit = NinjaResearch156.TrainingLimit(pawn);
            var unusedByGroup = new[] { NinjaResearch156.CategoryLimit(pawn, 0), NinjaResearch156.CategoryLimit(pawn, 1) };
            int Group(int category) => ChakraCategory(category) ? 0 : 1;

            // Preserve already-used slots first. The actual spent values remain saved separately.
            var planLeftByGroup = (int[])unusedByGroup.Clone();
            int planLeft = totalLimit;
            foreach (int category in eligible)
            {
                int group = Group(category);
                int amount = Math.Min(used[category], Math.Min(planLeft, planLeftByGroup[group]));
                plan[category] = amount;
                planLeft -= amount;
                planLeftByGroup[group] -= amount;
            }

            // Count even unavailable attributes' prior spending against today's quotas.
            for (int category = 0; category < Count; category++)
                unusedByGroup[Group(category)] -= used[category];
            int unused = totalLimit - used.Sum();
            while (unused > 0)
            {
                int next = -1;
                double lowest = double.PositiveInfinity;
                foreach (int category in eligible)
                {
                    if (unusedByGroup[Group(category)] <= 0) continue;
                    double score = points[category] + Math.Max(0d, plan[category] - body.dailySpent[category]);
                    if (next >= 0 && score.CompareTo(lowest) >= 0) continue;
                    next = category;
                    lowest = score;
                }

                if (next < 0) break;
                plan[next]++;
                unusedByGroup[Group(next)]--;
                unused--;
            }
            body.dailyAllocation = plan;
            return true;
        }

        private const string PlanPrefix = "NinjutsuTraining:1:";

        internal static string CopyPlan(Pawn pawn)
        {
            var body = Body(pawn);
            if (body == null) return null;
            body.PrepareTraining();
            return PlanPrefix + string.Join(",", body.dailyAllocation.Select(value =>
                value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        internal static string PastePlan(Pawn pawn, string clipboard)
        {
            var code = clipboard?.Trim();
            if (code == null || !code.StartsWith(PlanPrefix, StringComparison.Ordinal))
                return "NTR_PasteInvalid";

            var values = code.Substring(PlanPrefix.Length).Split(',');
            if (values.Length != Count) return "NTR_PasteInvalid";

            var plan = new List<int>(Count);
            long bodyPoints = 0, chakraPoints = 0;
            for (int category = 0; category < Count; category++)
            {
                if (!int.TryParse(values[category], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int points))
                    return "NTR_PasteInvalid";

                plan.Add(points);
                if (ChakraCategory(category)) chakraPoints += points;
                else bodyPoints += points;
            }

            if (chakraPoints > 0 && ChakraAffinityUtility.Get(pawn)?.HasNoChakra == true)
                return "NTR_PasteNoChakra";
            if (plan[Knowledge] > 0 && NinjaAttributes.Knowledge(pawn) >= NinjaAttributes.MaxLevel)
                return "NTR_PasteKnowledge";
            if (chakraPoints + bodyPoints > NinjaResearch156.TrainingLimit(pawn) ||
                chakraPoints > NinjaResearch156.CategoryLimit(pawn, 0) ||
                bodyPoints > NinjaResearch156.CategoryLimit(pawn, 1))
                return "NTR_PasteLimit";

            var body = Body(pawn);
            if (body == null) return "NTR_PasteInvalid";
            body.PrepareTraining();
            body.dailyAllocation = plan;
            return null;
        }

        public static string Summary(Pawn pawn)
        {
            var b = Body(pawn); if (b == null) return "";
            b.PrepareTraining();
            return "NR_TrainingUsed156".Translate(b.dailySpent.Sum().ToString("0.0"),NinjaResearch156.TrainingLimit(pawn)).ToString() + "\n" +
                string.Join("  ·  ", Order.Where(i => b.dailyAllocation[i] > 0).Select(i => Label(i) + " " + b.dailyAllocation[i]));
        }
    }
    public class Dialog_TrainingPlan : Window
    {
        private readonly Pawn pawn;
        public override Vector2 InitialSize => new Vector2(620, 668);
        private int statusAt = -1;
        private bool statusEnabled;
        private string requiredStatus;
        public Dialog_TrainingPlan(Pawn pawn) { this.pawn = pawn; doCloseX = true; }
        public override void DoWindowContents(Rect r)
        {
            var b = DailyTraining.Body(pawn); b.PrepareTraining();
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0, 0, r.width - 32, 34), NinjaLocalization.T("NTR_Title")); Text.Font = GameFont.Small;
            Widgets.Label(new Rect(0, 42, r.width, 50), DailyTraining.Summary(pawn));
            float buttonWidth = (r.width - 12) / 3;
            var auto = new Rect(0, 94, buttonWidth, 30);
            var copy = new Rect(buttonWidth + 6, 94, buttonWidth, 30);
            var paste = new Rect((buttonWidth + 6) * 2, 94, buttonWidth, 30);
            if (Widgets.ButtonText(auto, NinjaLocalization.T("NTR_Auto"))) DailyTraining.AutoAllocate(pawn);
            NinjaTooltip167.Region(auto, NinjaLocalization.T("NTR_AutoTip"));
            if (Widgets.ButtonText(copy, NinjaLocalization.T("NTR_CopyPlan")))
            {
                GUIUtility.systemCopyBuffer = DailyTraining.CopyPlan(pawn);
                Messages.Message("NTR_PlanCopied".Translate(), MessageTypeDefOf.NeutralEvent, false);
            }
            if (Widgets.ButtonText(paste, NinjaLocalization.T("NTR_PastePlan")))
            {
                var error = DailyTraining.PastePlan(pawn, GUIUtility.systemCopyBuffer);
                Messages.Message((error ?? "NTR_PlanPasted").Translate(),
                    error == null ? MessageTypeDefOf.NeutralEvent : MessageTypeDefOf.RejectInput, false);
            }
            var autoAll = new Rect(0, 132, r.width, 30);
            if (Widgets.ButtonText(autoAll, NinjaLocalization.T("NUI_AutoAllocateColonists")))
                DailyTraining.AutoAllocateColonistsAndNotify();
            NinjaTooltip167.Region(autoAll, NinjaLocalization.T("NTR_AutoTip"));

            var required = new Rect(0, 170, r.width * .5f, 29);
            Widgets.CheckboxLabeled(required, NinjaLocalization.T("NTR_Required"), ref b.requireDailyTraining);
            NinjaTooltip167.Region(required, NinjaLocalization.T("NTR_RequiredTip"));
            float bulkWidth = (r.width - required.width - 12f) / 2f;
            if (Widgets.ButtonText(new Rect(required.xMax + 6f, 170, bulkWidth, 29), NinjaLocalization.T("NTR_RequiredAllOn")))
                SetRequiredForColony(true);
            if (Widgets.ButtonText(new Rect(required.xMax + bulkWidth + 12f, 170, bulkWidth, 29), NinjaLocalization.T("NTR_RequiredAllOff")))
                SetRequiredForColony(false);

            if (b.requireDailyTraining)
            {
                int frame = Time.frameCount;
                if (statusAt < 0 || !statusEnabled || frame - statusAt >= 30)
                {
                    requiredStatus = NinjaLocalization.T(DailyTrainingRequirement.Status(pawn));
                    statusAt = frame;
                }
                Widgets.Label(new Rect(0, 201, r.width, 30), requiredStatus);
            }
            statusEnabled = b.requireDailyTraining;

            const float firstAttributeY = 236f;
            const float attributeRowHeight = 38f;
            for (int row = 0; row < DailyTraining.Count; row++)
            {
                int i=DailyTraining.Order[row]; int category = i; float y = firstAttributeY + row * attributeRowHeight;
                Widgets.Label(new Rect(0, y, 185, 30), DailyTraining.Label(i));
                NinjaTooltip167.Region(new Rect(0,y,r.width-100,40),DailyTraining.ChakraCategory(i)
                    ? ChakraTrainingRules.BranchTooltip(pawn,i) : TaijutsuUtility.TrainingTooltip(pawn,i));
                Widgets.Label(new Rect(190, y, 140, 30), NinjaLocalization.T("NTR_Category", b.dailyAllocation[i], b.dailySpent[i]));
                if (Widgets.ButtonText(new Rect(r.width - 92, y, 38, 30), "−") && b.dailyAllocation[i] > 0) b.dailyAllocation[i]--;
                bool disabled = DailyTraining.ChakraCategory(i) && ChakraAffinityUtility.Get(pawn)?.HasNoChakra == true;
                if (!disabled && Widgets.ButtonText(new Rect(r.width - 45, y, 38, 30), "+") && NinjaResearch156.CanAllocate(pawn,b.dailyAllocation,category)) b.dailyAllocation[category]++;
            }
            int spare = NinjaResearch156.TrainingLimit(pawn) - b.dailyAllocation.Sum();
            int chakraAllocated = DailyTraining.ChakraBranches.Sum(category => b.dailyAllocation[category]);
            int bodyAllocated = b.dailyAllocation.Sum() - chakraAllocated;
            bool exceedsLimit = spare < 0 || chakraAllocated > NinjaResearch156.CategoryLimit(pawn, 0) ||
                bodyAllocated > NinjaResearch156.CategoryLimit(pawn, 1);
            string help = exceedsLimit ? NinjaLocalization.T("NUI_TrainingPlanOverQuota") :
                NinjaLocalization.T("NTR_Help", spare);
            Widgets.Label(new Rect(0, firstAttributeY + DailyTraining.Count * attributeRowHeight + 6f, r.width, 75), help);
        }

        private static void SetRequiredForColony(bool enabled)
        {
            int changed = DailyTrainingRequirement.SetForColonists(enabled);
            var key = enabled ? "NTR_RequiredEnabledCount" : "NTR_RequiredDisabledCount";
            Messages.Message(NinjaLocalization.T(key, changed), MessageTypeDefOf.NeutralEvent, false);
        }
    }
}
