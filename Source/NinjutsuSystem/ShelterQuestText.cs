using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace NinjutsuSystem
{
    public sealed class QuestNode_ShelterTextContext : QuestNode
    {
        protected override bool TestRunInt(Slate slate) => true;

        protected override void RunInt()
        {
            var asker = QuestGen.slate.Get<Pawn>("asker");
            var faction = asker?.Faction;
            var title = faction == null ? null : asker.royalty?.GetCurrentTitle(faction);
            var constants = new Dictionary<string, string>
            {
                ["askerIsNull"] = (asker == null).ToString(),
                ["asker_factionLeader"] = (faction != null && faction.leader == asker).ToString(),
                ["asker_royalInCurrentFaction"] = (title != null).ToString()
            };
            QuestGen.AddQuestNameConstants(constants);
            QuestGen.AddQuestDescriptionConstants(constants);
            if (title != null)
            {
                var rules = new List<Rule>
                {
                    new Rule_String("asker_royalTitleInCurrentFaction", title.GetLabelCapFor(asker))
                };
                QuestGen.AddQuestNameRules(rules);
                QuestGen.AddQuestDescriptionRules(rules);
            }
        }
    }

    [HarmonyPatch(typeof(QuestGen), nameof(QuestGen.Generate), typeof(QuestScriptDef), typeof(Slate))]
    internal static class ShelterQuestTextGeneration
    {
        private static void Postfix(Quest __result)
        {
            if (__result != null) ShelterQuestText.RepairSavedQuest(__result);
        }
    }

    public sealed class QuestTextRecovery : GameComponent
    {
        public QuestTextRecovery(Game game) { }

        public override void LoadedGame() => LongEventHandler.ExecuteWhenFinished(() =>
        {
            foreach (var quest in Find.QuestManager.QuestsListForReading)
                ShelterQuestText.RepairSavedQuest(quest);
        });
    }


    internal static class ShelterQuestText
    {
        internal static void RepairSavedQuest(Quest quest)
        {
            string root = quest.root?.defName;
            string nameKey;
            string descriptionKey;
            switch (root)
            {
                case "Hospitality_Joiners":
                    nameKey = "NS_ShelterSavedName";
                    descriptionKey = "NS_ShelterSavedDescription";
                    break;
                case "Hospitality_Animals":
                    nameKey = "NS_HospitalityAnimalName";
                    descriptionKey = "NS_HospitalityAnimalDescription";
                    break;
                case "Hospitality_Prisoners":
                    nameKey = "NS_HospitalityPrisonerName";
                    descriptionKey = "NS_HospitalityPrisonerDescription";
                    break;
                default:
                    OtherQuestText.Repair(quest);
                    return;
            }
            bool brokenName = Broken(quest.name);
            bool brokenDescription = Broken(quest.description);
            if (!brokenName && !brokenDescription) return;

            var shuttle = quest.PartsListForReading.OfType<QuestPart_ShuttleDelay>().FirstOrDefault();
            var guests = shuttle?.lodgers?.Where(pawn => pawn != null)
                .Select(pawn => pawn.LabelShortCap.ToString()).Distinct().ToList();
            if (brokenName)
                quest.name = root == "Hospitality_Joiners" && guests?.Count == 1
                    ? "NS_ShelterSavedNamed".Translate(guests[0])
                    : nameKey.Translate();
            if (!brokenDescription) return;

            string description = descriptionKey.Translate();
            if (guests?.Count > 0)
                description += "\n" + "NS_ShelterSavedGuests".Translate(string.Join(", ", guests));
            if (shuttle?.delayTicks > 0)
                description += "\n" + "NS_ShelterSavedDuration".Translate(shuttle.delayTicks.ToStringTicksToPeriod());
            quest.description = description;
        }

        private static bool Broken(string value) => value?.StartsWith("ERR:", StringComparison.Ordinal) == true;
    }
}