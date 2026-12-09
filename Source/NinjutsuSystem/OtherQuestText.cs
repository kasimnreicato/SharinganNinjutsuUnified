using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace NinjutsuSystem
{
    public sealed class QuestNode_DiscoveryTextContext : QuestNode
    {
        protected override bool TestRunInt(Slate slate) => true;

        protected override void RunInt()
        {
            string discovery = "NS_DiscoveryQuestMethod".Translate();
            QuestGen.AddQuestDescriptionRules(new List<Rule>
            {
                new Rule_String($"discoveryMethod(priority=-10)->{discovery}")
            });
        }
    }

    internal static class OtherQuestText
    {
        internal static void Repair(Quest quest)
        {
            bool brokenName = Broken(quest.name);
            bool brokenDescription = Broken(quest.description);
            if (!brokenName && !brokenDescription) return;

            string root = quest.root?.defName;
            string name;
            string description;
            switch (root)
            {
                case "BuildMonument_Basic":
                case "BuildMonument_TimeProtect":
                    name = "NS_MonumentQuestName".Translate();
                    description = MonumentDescription(quest, root == "BuildMonument_TimeProtect");
                    break;
                case "SanguophageMeetingHost":
                    name = "NS_BloodMeetingQuestName".Translate();
                    description = "NS_BloodMeetingQuestDescription".Translate();
                    var meeting = quest.GetFirstPartOfType<QuestPart_SagnuophageMeeting>();
                    if (meeting?.meetingDurationTicks > 0)
                        description += "\n" + "NS_BloodMeetingQuestDuration".Translate(meeting.meetingDurationTicks.ToStringTicksToPeriod());
                    break;
                case "PawnLend":
                    name = "NS_PawnLendQuestName".Translate();
                    description = PawnLendDescription(quest);
                    break;
                case "Opportunity_AncientInfestedSettlement":
                    GetSiteText(quest, "NS_InfestedQuest", out name, out description);
                    break;
                case "Opportunity_AncientStructureChemfuelRefinery":
                case "Opportunity_AncientStructureGarrison":
                case "Opportunity_AncientStructureLaunchSite":
                case "Opportunity_AncientStructureWarehouse":
                    GetSiteText(quest, "NS_AncientStructureQuest", out name, out description);
                    break;
                case "OpportunitySite_AncientComplex_Giver":
                    GetSiteText(quest, "NS_AncientComplexQuest", out name, out description);
                    break;
                case "OpportunitySite_AncientMercenaries":
                    GetSiteText(quest, "NS_AncientMercenariesQuest", out name, out description);
                    break;
                case "OpportunitySite_BanditCamp_Giver":
                    GetSiteText(quest, "NS_BanditCampQuest", out name, out description);
                    break;
                case "OpportunitySite_ItemStash_Giver":
                    GetSiteText(quest, "NS_ItemStashQuest", out name, out description);
                    break;
                default:
                    return;
            }
            if (brokenName) quest.name = name;
            if (brokenDescription) quest.description = description;
        }

        private static bool Broken(string value) => value?.StartsWith("ERR:", StringComparison.Ordinal) == true;

        private static string MonumentDescription(Quest quest, bool mustProtect)
        {
            string text = "NS_MonumentQuestDescription".Translate();
            var marker = quest.PartsListForReading.OfType<QuestPart_DropPods>()
                .SelectMany(part => part.Things ?? Enumerable.Empty<Thing>())
                .Select(thing => thing is MinifiedThing minified ? minified.InnerThing : thing)
                .OfType<MonumentMarker>().FirstOrDefault();
            if (marker?.sketch != null)
                text += "\n" + "NS_MonumentQuestSize".Translate(marker.Size.x, marker.Size.z);

            var delays = quest.PartsListForReading.OfType<QuestPart_Delay>();
            var deadline = delays.FirstOrDefault(p => IsMonumentCompletedSignal(p.inSignalDisable));
            if (deadline?.delayTicks > 0)
                text += "\n" + "NS_MonumentQuestDeadline".Translate(deadline.delayTicks.ToStringTicksToPeriod());

            var protection = delays.FirstOrDefault(p => IsMonumentCompletedSignal(p.inSignalEnable)
                && !p.inspectString.NullOrEmpty());
            if (protection?.delayTicks > 0)
            {
                string key = mustProtect ? "NS_MonumentQuestProtection" : "NS_MonumentQuestKeep";
                text += "\n" + key.Translate(protection.delayTicks.ToStringTicksToPeriod());
            }
            else if (mustProtect)
                text += "\n" + "NS_MonumentQuestProtectAfterCompletion".Translate();
            return text;
        }

        private static bool IsMonumentCompletedSignal(string signal) =>
            signal?.EndsWith(".MonumentCompleted", StringComparison.Ordinal) == true;

        private static string PawnLendDescription(Quest quest)
        {
            var lend = quest.GetFirstPartOfType<QuestPart_LendColonistsToFaction>();
            int duration = lend?.returnLentColonistsInTicks ?? 0;
            int count = quest.GetFirstPartOfType<QuestPart_RequiredShuttleThings>()?.requiredColonistCount ?? 0;
            if (count <= 0)
                count = quest.GetFirstPartOfType<QuestPart_RequirePawnsCurrentlyOnShuttle>()?.requiredColonistCount ?? 0;
            if (count <= 0)
                count = quest.PartsListForReading.OfType<QuestPart_SetupTransportShip>()
                    .Select(p => p.transportShip?.ShuttleComp?.requiredColonistCount ?? 0)
                    .FirstOrDefault(required => required > 0);
            string text = "NS_PawnLendQuestDescription".Translate();
            if (count > 0)
                text += "\n" + "NS_PawnLendQuestCount".Translate(count);
            if (duration > 0)
                text += "\n" + "NS_PawnLendQuestDuration".Translate(duration.ToStringTicksToPeriod());
            return text;
        }

        private static void GetSiteText(Quest quest, string key, out string name, out string description)
        {
            var site = quest.PartsListForReading.OfType<QuestPart_SpawnWorldObject>()
                .Select(p => p.worldObject).OfType<Site>().FirstOrDefault();
            name = site?.LabelCap ?? (key + "Name").Translate();
            description = (key + "Description").Translate();
            if (site == null) return;

            description += "\n" + "NS_DiscoveryQuestLocation".Translate(site.LabelCap);
            if (key != "NS_ItemStashQuest") return;

            var stash = site.parts.FirstOrDefault()?.things;
            if (stash?.Count > 0)
                description += "\n" + string.Join(", ", stash.Select(thing => thing.LabelCap.ToString()));
        }
    }
}

