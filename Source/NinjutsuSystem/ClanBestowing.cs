using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using RimWorld.QuestGen;
using Verse.Grammar;
using Verse;

namespace NinjutsuSystem
{
    [HarmonyPatch]
    internal static class ClanBestowing
    {
        private static bool Prepare() => ModsConfig.RoyaltyActive;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(QuestNode_Root_BestowingCeremony), "RunInt");
            yield return AccessTools.Method(typeof(QuestNode_Root_BestowingCeremony), "TestRunInt");
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            var target = AccessTools.Method(typeof(QuestNode_Root_BestowingCeremony), "TryGetCeremonyTarget");
            int call = code.FindIndex(i => i.Calls(target));
            // The last out parameter of TryGetCeremonyTarget holds the awarding faction.
            if (call < 1 || (code[call - 1].opcode != OpCodes.Ldloca && code[call - 1].opcode != OpCodes.Ldloca_S) || !(code[call - 1].operand is LocalBuilder factionLocal))
            {
                Log.Error("[NinjutsuSystem] Could not identify the faction in the title ceremony.");
                return code;
            }

            var bestowerField = AccessTools.Field(typeof(PawnKindDefOf), nameof(PawnKindDefOf.Empire_Royal_Bestower));
            var guardField = AccessTools.Field(typeof(PawnKindDefOf), nameof(PawnKindDefOf.Empire_Fighter_Janissary));
            var empireGetter = AccessTools.PropertyGetter(typeof(Faction), nameof(Faction.OfEmpire));
            var replaceKinds = AccessTools.Method(typeof(ClanBestowing), nameof(ChooseKind));
            var replaceFaction = AccessTools.Method(typeof(ClanBestowing), nameof(ChooseShuttleFaction));

            for (int i = code.Count - 1; i > call; i--)
            {
                var instruction = code[i];
                if (instruction.LoadsField(bestowerField) || instruction.LoadsField(guardField))
                {
                    code.Insert(i + 1, new CodeInstruction(OpCodes.Ldloc, factionLocal));
                    code.Insert(i + 2, new CodeInstruction(OpCodes.Call, replaceKinds));
                }
                else if (instruction.Calls(empireGetter))
                {
                    code.Insert(i + 1, new CodeInstruction(OpCodes.Ldloc, factionLocal));
                    code.Insert(i + 2, new CodeInstruction(OpCodes.Call, replaceFaction));
                }
            }
            var nameRules = AccessTools.Method(typeof(QuestGen), nameof(QuestGen.AddQuestNameRules),
                new[] { typeof(List<Rule>) });
            int addName = code.FindIndex(i => i.Calls(nameRules));
            if (addName >= 0)
            {
                int grammarStart = code.FindLastIndex(addName, i => i.opcode == OpCodes.Newobj &&
                    i.operand is ConstructorInfo ctor && ctor.DeclaringType == typeof(List<Rule>));
                if (grammarStart < 0)
                    throw new System.InvalidOperationException("Clan promotion could not identify the stock text builder.");
                var vanillaText = generator.DefineLabel();
                var checkClan = new CodeInstruction(OpCodes.Ldloc, factionLocal);
                checkClan.labels.AddRange(code[grammarStart].labels);
                code[grammarStart].labels.Clear();
                code[grammarStart].labels.Add(vanillaText);
                code.InsertRange(grammarStart, new[] {
                    checkClan,
                    new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(ClanHonors), nameof(ClanHonors.IsAwardingClan))),
                    new CodeInstruction(OpCodes.Brfalse, vanillaText),
                    new CodeInstruction(OpCodes.Ret)
                });
            }
            return code;
        }

        private static PawnKindDef ChooseKind(PawnKindDef original, Faction faction)
        {
            if (!ClanHonors.IsAwardingClan(faction)) return original;
            if (original == PawnKindDefOf.Empire_Royal_Bestower)
                return faction.def.fixedLeaderKinds.First();
            return faction.def.basicMemberKind;
        }

        private static Faction ChooseShuttleFaction(Faction original, Faction faction) =>
            ClanHonors.IsAwardingClan(faction) ? faction : original;
    }

    internal static class ClanPromotion
    {
        internal const string QuestId = "NS_ClanPromotionCeremony";
        internal const string InstantQuestId = "NS_ClanInstantPromotion";

        internal static bool Instant(RoyalTitleDef title) =>
            title != null && (title.defName == "NS_ClanRank_Genin" || title.defName == "NS_ClanRank_Chunin" ||
                title.defName == "NS_ClanRank_SpecialJonin");

        internal static bool CanAward(Pawn pawn, Faction clan, RoyalTitleDef title) =>
            Instant(title) && pawn?.Faction == Faction.OfPlayer && !pawn.Dead &&
            ClanHonors.IsAwardingClan(clan) && !clan.defeated && !clan.HostileTo(Faction.OfPlayer) &&
            OfferedTitle(pawn, clan) == title;

        internal static bool TryAwardInstant(Pawn pawn, Faction clan, RoyalTitleDef title) =>
            CanAward(pawn, clan, title) && pawn.royalty.TryUpdateTitle(clan, true, title);

        [System.ThreadStatic]
        internal static Faction GeneratingFor;

        internal static RoyalTitleDef OfferedTitle(Pawn pawn, Faction clan) =>
            pawn?.royalty?.GetTitleAwardedWhenUpdating(clan, pawn.royalty.GetFavor(clan));

        internal static bool CanOffer(Pawn pawn, Faction clan) =>
            ClanHonors.IsAwardingClan(clan) && !clan.defeated && pawn?.Spawned == true &&
            !pawn.Dead && pawn.Map.IsPlayerHome && !clan.HostileTo(Faction.OfPlayer) &&
            RoyalTitleUtility.ShouldGetBestowingCeremonyQuest(pawn, clan);

        internal static bool CompleteParts(Quest quest, QuestPart_BestowingCeremony ceremony) =>
            ceremony?.target != null && ceremony.bestower != null && ceremony.shuttle != null &&
            quest.PartsListForReading.OfType<QuestPart_AddShipJob_Arrive>().Any();

        internal static void SetText(Quest quest, Pawn pawn, Faction clan, RoyalTitleDef title)
        {
            quest.name = "NS_ClanPromotionTitle".Translate(pawn.LabelShortCap, title.GetLabelCapFor(pawn));
            quest.description = (Instant(title) ? "NS_ClanInstantDescription" : "NS_ClanBestowingDescription").Translate(clan.Name, pawn.LabelShortCap,
                title.GetLabelCapFor(pawn), title.favorCost);
        }

        internal static void RemoveNeuroformers(Pawn envoy)
        {
            var inventory = envoy.inventory?.innerContainer;
            if (inventory == null) return;
            foreach (var item in inventory.Where(t => t.def == ThingDefOf.PsychicAmplifier).ToList())
                item.Destroy(DestroyMode.Vanish);
        }
    }

    [HarmonyPatch(typeof(RoyalTitleUtility), nameof(RoyalTitleUtility.GenerateBestowingCeremonyQuest),
        typeof(Pawn), typeof(Faction))]
    internal static class ClanPromotionOffer
    {
        private static bool Prepare() => ModsConfig.RoyaltyActive;

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Pawn pawn, Faction faction)
        {
            if (!ClanHonors.IsAwardingClan(faction)) return true;
            if (!ClanPromotion.CanOffer(pawn, faction)) return false;
            var title = ClanPromotion.OfferedTitle(pawn, faction);
            if (title == null) return false;
            bool instant = ClanPromotion.Instant(title);
            var script = DefDatabase<QuestScriptDef>.GetNamed(instant ? ClanPromotion.InstantQuestId : ClanPromotion.QuestId);

            var slate = new Slate();
            slate.Set("titleHolder", pawn);
            slate.Set("bestowingFaction", faction);
            slate.Set("newTitle", title);
            if (!script.CanRun(slate, pawn.Map)) return false;

            Quest quest;
            Faction previous = ClanPromotion.GeneratingFor;
            ClanPromotion.GeneratingFor = faction;
            try { quest = QuestGen.Generate(script, slate); }
            finally { ClanPromotion.GeneratingFor = previous; }

            var ceremony = quest?.PartsListForReading.OfType<QuestPart_BestowingCeremony>().FirstOrDefault();
            if (quest == null) return false;
            if (instant ? !quest.PartsListForReading.OfType<QuestPart_ClanInstantPromotion>().Any() :
                !ClanPromotion.CompleteParts(quest, ceremony) || ceremony.target != pawn || ceremony.bestower.Faction != faction)
            {
                // Failed generation must not publish a task or charge honor.
                quest.End(QuestEndOutcome.Unknown, false, false);
                return false;
            }

            ClanPromotion.SetText(quest, pawn, faction, title);
            if (ceremony != null) ClanPromotion.RemoveNeuroformers(ceremony.bestower);
            Find.QuestManager.Add(quest);
            if (script.sendAvailableLetter) QuestUtility.SendLetterQuestAvailable(quest);
            return false;
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), typeof(PawnGenerationRequest))]
    internal static class ClanPromotionPawnGeneration
    {
        private static bool Prepare() => ModsConfig.RoyaltyActive;

        [HarmonyPriority(Priority.Last)]
        private static void Prefix(ref PawnGenerationRequest __0)
        {
            // Existing colonists can have NameSingle. The vanilla parent/child workers
            // assume NameTriple while generating family members for visiting pawns.
            if (ClanPromotion.GeneratingFor != null && __0.Faction == ClanPromotion.GeneratingFor)
                __0.CanGeneratePawnRelations = false;
        }
    }

    public sealed class ClanPromotionRecovery : GameComponent
    {
        private bool pending;

        public ClanPromotionRecovery(Game game) { }

        public override void LoadedGame() => pending = ModsConfig.RoyaltyActive;

        public override void GameComponentUpdate()
        {
            if (!pending || Current.ProgramState != ProgramState.Playing || Find.QuestManager == null) return;
            pending = false;
            Recover();
        }

        private static bool BrokenText(string text) =>
            text != null && (text.StartsWith("ERR:", System.StringComparison.Ordinal) ||
                text.Contains("[pawn_definite]") || text.Contains("[newTitle]") || text.Contains("[psylinkLevel]"));

        private static void Retire(Quest quest)
        {
            foreach (var letter in Find.LetterStack.LettersListForReading.OfType<ChoiceLetter>()
                .Where(l => l.quest == quest).ToList())
                Find.LetterStack.RemoveLetter(letter);
            if (!quest.Historical) quest.End(QuestEndOutcome.Unknown, false, false);
            Find.QuestManager.Remove(quest);
        }

        internal static void Recover()
        {
            var queue = new HashSet<(Pawn pawn, Faction faction)>();
            bool orphaned = false;
            foreach (Quest quest in Find.QuestManager.QuestsListForReading.ToList())
            {
                if (quest.root != QuestScriptDefOf.BestowingCeremony && quest.root?.defName != ClanPromotion.QuestId) continue;
                var parts = quest.PartsListForReading;
                var ceremony = parts.OfType<QuestPart_BestowingCeremony>().FirstOrDefault();
                var condition = parts.OfType<QuestPart_RequirementsToAcceptThroneRoom>().FirstOrDefault();
                var involved = parts.OfType<QuestPart_InvolvedFactions>().SelectMany(p => p.factions)
                    .Where(f => f != null).Distinct().ToList();
                var clan = ceremony?.bestower?.Faction ?? condition?.faction ??
                    (involved.Count == 1 ? involved[0] : null);
                bool broken = BrokenText(quest.name) || BrokenText(quest.description);
                if (ClanHonors.IsAwardingClan(clan) && ClanPromotion.CompleteParts(quest, ceremony))
                {
                    var title = condition?.forTitle ?? ClanPromotion.OfferedTitle(ceremony.target, clan);
                    if (ClanPromotion.Instant(title) && !quest.Historical)
                    {
                        var pawn = ceremony.target;
                        bool awarded = quest.State == QuestState.Ongoing && ClanPromotion.TryAwardInstant(pawn, clan, title);
                        if (awarded)
                        {
                            ClanPromotion.SetText(quest, pawn, clan, title);
                            quest.End(QuestEndOutcome.Success, false, false);
                        }
                        else
                        {
                            Retire(quest);
                            queue.Add((pawn, clan));
                        }
                    }
                    else if (title != null && (!quest.Historical || broken))
                        ClanPromotion.SetText(quest, ceremony.target, clan, title);
                    continue;
                }

                // Unattributed legacy cards qualify only when generation left no ceremony
                // and no competing faction attribution, so healthy quests are preserved.
                bool unassigned = clan == null && involved.Count == 0 && ceremony == null;
                if (!broken || (!ClanHonors.IsAwardingClan(clan) && !unassigned)) continue;
                var recipient = ceremony?.target ?? condition?.forPawn;
                Retire(quest);
                if (recipient != null && clan != null) queue.Add((recipient, clan));
                else orphaned = true;
            }

            if (orphaned)
            {
                foreach (var map in Find.Maps.Where(m => m.IsPlayerHome))
                foreach (var pawn in map.mapPawns.FreeColonistsSpawned)
                foreach (var clan in Find.FactionManager.AllFactionsListForReading.Where(ClanHonors.IsAwardingClan))
                    if (ClanPromotion.CanOffer(pawn, clan)) queue.Add((pawn, clan));
            }
            foreach (var pair in queue)
                RoyalTitleUtility.GenerateBestowingCeremonyQuest(pair.pawn, pair.faction);
        }
    }
}
