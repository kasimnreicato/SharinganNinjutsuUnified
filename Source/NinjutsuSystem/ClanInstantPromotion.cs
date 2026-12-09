using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace NinjutsuSystem
{
    public sealed class QuestNode_ClanInstantPromotion : QuestNode
    {
        protected override bool TestRunInt(Slate slate) => true;

        protected override void RunInt()
        {
            var pawn = QuestGen.slate.Get<Pawn>("titleHolder");
            var faction = QuestGen.slate.Get<Faction>("bestowingFaction");
            var title = QuestGen.slate.Get<RoyalTitleDef>("newTitle");
            var quest = QuestGen.quest;
            quest.AddPart(new QuestPart_ClanInstantPromotion { pawn = pawn, faction = faction, title = title });
            quest.AddPart(new QuestPart_InvolvedFactions { factions = { faction } });
            quest.AddPart(new QuestPart_Choice
            {
                choices =
                {
                    new QuestPart_Choice.Choice
                    {
                        rewards =
                        {
                            new Reward_BestowingCeremony
                            {
                                awardingFaction = faction, royalTitle = title, titleName = title.GetLabelCapFor(pawn),
                                targetPawnName = pawn.LabelShortCap
                            }
                        }
                    }
                }
            });
        }
    }

    public sealed class QuestPart_ClanInstantPromotion : QuestPart_RequirementsToAccept
    {
        public Pawn pawn;
        public Faction faction;
        public RoyalTitleDef title;

        public override AcceptanceReport CanAccept() =>
            ClanPromotion.CanAward(pawn, faction, title) ? AcceptanceReport.WasAccepted :
                new AcceptanceReport("NS_ClanPromotionUnavailable".Translate());

        public override void Notify_QuestSignalReceived(Signal signal)
        {
            base.Notify_QuestSignalReceived(signal);
            if (signal.tag != quest.InitiateSignal || quest.Historical) return;
            bool promoted = ClanPromotion.TryAwardInstant(pawn, faction, title);
            quest.End(promoted ? QuestEndOutcome.Success : QuestEndOutcome.Unknown, false, false);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref pawn, "recipient");
            Scribe_References.Look(ref faction, "awardingClan");
            Scribe_Defs.Look(ref title, "offeredTitle");
        }
    }

    [HarmonyPatch(typeof(RoyalTitleUtility), nameof(RoyalTitleUtility.GetCurrentBestowingCeremonyQuest))]
    internal static class ClanInstantPromotionLookup
    {
        private static void Postfix(Pawn pawn, Faction faction, ref Quest __result)
        {
            if (__result != null || !ClanHonors.IsAwardingClan(faction)) return;
            __result = Find.QuestManager?.QuestsListForReading.FirstOrDefault(q => !q.Historical &&
                q.PartsListForReading.OfType<QuestPart_ClanInstantPromotion>()
                    .Any(p => p.pawn == pawn && p.faction == faction));
        }
    }
}