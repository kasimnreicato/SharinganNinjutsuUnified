using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public partial class NinjutsuMod
    {
        private enum SettingsPage
        {
            Training, Chakra, Body, Combat, AutomaticCombat, Clones, Summons,
            Eyes, WoodRelease, BloodlineFusion, Display, SpritePosition
        }

        private static readonly (SettingsPage Page, string Key)[] Pages =
        {
            (SettingsPage.Training, "NUI_PageTraining"),
            (SettingsPage.Chakra, "NUI_Chakra"),
            (SettingsPage.Body, "NUI_PageBody"),
            (SettingsPage.Combat, "NUI_PageCombat"),
            (SettingsPage.AutomaticCombat, "NUI_PageAutomaticCombat"),
            (SettingsPage.Clones, "NUI_Clones"),
            (SettingsPage.Summons, "NAC_Settings166"),
            (SettingsPage.Eyes, "NUI_PageEyes"),
            (SettingsPage.WoodRelease, "MW_Tab"),
            (SettingsPage.BloodlineFusion, "NBF_SettingsTab"),
            (SettingsPage.Display, "NUI_PageDisplay"),
            (SettingsPage.SpritePosition, "NS_SpritePosition")
        };

        private SettingsPage page;
        private float pageHeight;
        private Vector2 navigationScroll;
        private Vector2 pageScroll;
        private string dailyTrainingPointsBuffer;
        private readonly SpritePositionSettings spritePositions = new SpritePositionSettings();

        public override void DoSettingsWindowContents(Rect rect)
        {
            const float footerHeight = 32f;
            const float gap = 12f;
            float navigationWidth = Mathf.Min(156f, rect.width * .29f);
            float bodyHeight = rect.height - footerHeight - gap;
            var navigation = new Rect(rect.x, rect.y, navigationWidth, bodyHeight);
            DrawNavigation(navigation);

            var body = new Rect(navigation.xMax + gap, rect.y,
                rect.width - navigationWidth - gap, bodyHeight);
            DrawPageContents(body);
            DrawFooter(new Rect(rect.x, rect.yMax - footerHeight, rect.width, footerHeight));
            NinjutsuBalance.ConfigureAllCooldowns();
        }

        private void DrawNavigation(Rect region)
        {
            const float rowHeight = 32f;
            const float gap = 4f;
            float height = Pages.Length * (rowHeight + gap) - gap;
            float width = region.width - (height > region.height ? 18f : 0f);
            Widgets.BeginScrollView(region, ref navigationScroll, new Rect(0f, 0f, width, height));
            for (int index = 0; index < Pages.Length; index++)
            {
                var item = Pages[index];
                var button = new Rect(0f, index * (rowHeight + gap), width, rowHeight);
                if (Widgets.ButtonText(button, NinjaLocalization.T(item.Key)) && page != item.Page)
                    OpenPage(item.Page);
                if (page == item.Page) Widgets.DrawHighlightSelected(button);
            }
            Widgets.EndScrollView();
        }

        private void OpenPage(SettingsPage next)
        {
            if (page == SettingsPage.SpritePosition) spritePositions.ReleasePreview();
            page = next;
            pageHeight = 0f;
            pageScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        private void DrawPageContents(Rect region)
        {
            float height = pageHeight > 0f ? Mathf.Max(region.height, pageHeight) : 1450f;
            var view = new Rect(0f, 0f, region.width - 18f, height);
            Widgets.BeginScrollView(region, ref pageScroll, view);
            var list = new Listing_Standard();
            list.Begin(view);
            switch (page)
            {
                case SettingsPage.Training: DrawTraining(list); break;
                case SettingsPage.Chakra: DrawChakra(list); break;
                case SettingsPage.Body: DrawBody(list); break;
                case SettingsPage.Combat: DrawCombat(list); break;
                case SettingsPage.AutomaticCombat: DrawAutomaticCombat(list); break;
                case SettingsPage.Clones: DrawClones(list); break;
                case SettingsPage.Summons: SummonGrowth166.Settings(list); break;
                case SettingsPage.Eyes: DrawOcularSettings?.Invoke(list); break;
                case SettingsPage.WoodRelease: Settings.mokuton.Draw(list); break;
                case SettingsPage.BloodlineFusion: DrawBloodlineFusion(list); break;
                case SettingsPage.Display: DrawDisplay(list); break;
                case SettingsPage.SpritePosition: spritePositions.Draw(list); break;
            }
            pageHeight = list.CurHeight + 4f;
            list.End();
            Widgets.EndScrollView();
        }

        private void DrawFooter(Rect row)
        {
            const float gap = 8f;
            float guideWidth = Mathf.Min(140f, row.width * .24f);
            float updatesWidth = Mathf.Min(174f, row.width * .30f);
            var updates = new Rect(row.xMax - updatesWidth, row.y, updatesWidth, row.height);
            var guide = new Rect(updates.x - gap - guideWidth, row.y, guideWidth, row.height);
            var reset = new Rect(row.x, row.y, guide.x - gap - row.x, row.height);
            if (Widgets.ButtonText(reset, NinjaLocalization.T(page == SettingsPage.SpritePosition ? "NS_SpriteReset" : "NUI_ResetTab")))
                ResetPage();
            if (Widgets.ButtonText(guide, "NG_Open".Translate())) NinjaGuide.Open();
            if (Widgets.ButtonText(updates, NinjaLocalization.T("NUI_OpenUpdateNotes"))) NinjaUpdates194.Open(false);
        }

        private void DrawTraining(Listing_Standard list)
        {
            Slider(list, NinjaLocalization.T("NUI_GlobalTrainingSpeed"), ref Settings.trainingSpeed,
                1f, NinjutsuSettings.MaxTrainingSpeed, NinjaLocalization.T("NUI_GlobalTrainingSpeedHelp"));
            var quota = list.GetRect(28f);
            const float inputWidth = 100f;
            Widgets.Label(new Rect(quota.x, quota.y, quota.width - inputWidth - 8f, quota.height),
                NinjaLocalization.T("NUI_DailyTrainingPoints"));
            Widgets.TextFieldNumeric(new Rect(quota.xMax - inputWidth, quota.y, inputWidth, quota.height),
                ref Settings.dailyTrainingPoints, ref dailyTrainingPointsBuffer,
                NinjutsuSettings.MinDailyTrainingPoints, NinjutsuSettings.MaxDailyTrainingPoints);
            list.Label(NinjaLocalization.T("NUI_DailyTrainingPointsHelp",
                NinjutsuSettings.MinDailyTrainingPoints, NinjutsuSettings.MaxDailyTrainingPoints));
            if (Current.ProgramState == ProgramState.Playing &&
                list.ButtonText(NinjaLocalization.T("NUI_AutoAllocateColonists")))
                DailyTraining.AutoAllocateColonistsAndNotify();
            list.GapLine();
            Slider(list, NinjaLocalization.T("NUI_TrainingSpeed"), ref Settings.bodyTrainingSpeed,
                NinjutsuSettings.MinSpecializedProgressionSpeed, NinjutsuSettings.MaxTrainingSpeed,
                NinjaLocalization.T("NUI_BodyTrainingSpeedHelp"));
            list.Label(NinjaLocalization.T("NUI_EffectiveBodyTrainingSpeed", Settings.EffectiveBodyTrainingSpeed));
            list.GapLine();
            Slider(list, NinjaLocalization.T("NUI_TechniqueLearningSpeed"), ref Settings.learningSpeed,
                NinjutsuSettings.MinSpecializedProgressionSpeed, NinjutsuSettings.MaxTrainingSpeed,
                NinjaLocalization.T("NUI_LearningSpeedHelp"));
            Slider(list, NinjaLocalization.T("NAR_7B43718F7D73"), ref Settings.masterySpeed,
                NinjutsuSettings.MinSpecializedProgressionSpeed, NinjutsuSettings.MaxTrainingSpeed,
                NinjaLocalization.T("NUI_MasterySpeedHelp"));
        }

        private static void DrawChakra(Listing_Standard list)
        {
            Slider(list, NinjaLocalization.T("NAR_4C6AE1E7B75A"), ref Settings.chakraCapacity, .25f, 5f);
            Slider(list, NinjaLocalization.T("NAR_4CE3D94FEAC5"), ref Settings.chakraRecovery, .25f, 5f);
            Slider(list, NinjaLocalization.T("NAR_78075EAFF68B"), ref Settings.chakraCost, .25f, 3f);
            list.GapLine();
            list.CheckboxLabeled(NinjaLocalization.T("NAR_FDD22E194B2E"), ref Settings.allowOverdraw,
                NinjaLocalization.T("NAR_318126548AAB"));
            if (!Settings.allowOverdraw) return;
            list.Label(NinjaLocalization.T("NAR_B37F5A1279D8") + "：" + (Settings.overdrawLimit * 100f).ToString("0") + "%");
            Settings.overdrawLimit = list.Slider(Settings.overdrawLimit, .05f, .75f);
        }

        private static void DrawBody(Listing_Standard list)
        {
            Slider(list, NinjaLocalization.T("NUI_StaminaCapacity"), ref Settings.staminaCapacity, .25f, 5f);
            Slider(list, NinjaLocalization.T("NUI_StaminaRecovery"), ref Settings.staminaRecovery, .25f, 5f);
            list.GapLine();
            Slider(list, NinjaLocalization.T("NUI_GateDrain"), ref Settings.gateDrain, .25f, 3f);
            list.Label(NinjaLocalization.T("NUI_GateHelp"));
        }

        private static void DrawCombat(Listing_Standard list)
        {
            Slider(list, NinjaLocalization.T("NAR_E6586066CB19"), ref Settings.cooldownSpeed, .25f, 5f);
            Slider(list, NinjaLocalization.T("NAR_137B7B7EB246"), ref Settings.damage, .25f, 5f);
            Slider(list, NinjaLocalization.T("NE214_HumanMultiplier"), ref Settings.humanDamage214, 0f, 10f);
            Slider(list, NinjaLocalization.T("NE214_MechMultiplier"), ref Settings.mechDamage214, 0f, 10f);
            list.CheckboxLabeled("NN_Nonlethal".Translate(), ref Settings.nonlethalNinjutsu, "NN_NonlethalHelp".Translate());
            list.GapLine();
            SettingSection(list, "NS_DestructionTargets");
            list.CheckboxLabeled(NinjaLocalization.T("NE214_BuildingDamage"), ref Settings.allowBuildingDamage214,
                NinjaLocalization.T("NE214_DamageHelp"));
            Slider(list, NinjaLocalization.T("NE214_BuildingMultiplier"), ref Settings.buildingDamage214, 0f, 10f);
            list.CheckboxLabeled("NS_AllowWallDestruction".Translate(), ref Settings.allowWallDestruction, "NS_AllowWallDestructionHelp".Translate());
            list.CheckboxLabeled("NS_AllowCorpseDestruction".Translate(), ref Settings.allowCorpseDestruction, "NS_AllowCorpseDestructionHelp".Translate());
            list.CheckboxLabeled("NS_AllowEquipmentDestruction".Translate(), ref Settings.allowEquipmentDestruction, "NS_AllowEquipmentDestructionHelp".Translate());
        }

        private static void DrawAutomaticCombat(Listing_Standard list)
        {
            SettingSection(list, "NUI_FriendlyAutomaticCombat");
            list.Label(NinjaLocalization.T("NAC_DefaultOffHelp"));
            list.CheckboxLabeled(NinjaLocalization.T("NAC_PawnNinjutsu"), ref Settings.autoPawnNinjutsu);
            list.CheckboxLabeled(NinjaLocalization.T("NAC_PawnTaijutsu"), ref Settings.autoPawnTaijutsu);
            list.CheckboxLabeled(NinjaLocalization.T("NAC_ShadowNinjutsu"), ref Settings.autoShadowNinjutsu);
            list.CheckboxLabeled(NinjaLocalization.T("NAC_ShadowTaijutsu"), ref Settings.autoShadowTaijutsu);
            list.CheckboxLabeled(NinjaLocalization.T("NAC_WoodNinjutsu"), ref Settings.autoWoodNinjutsu);
            list.CheckboxLabeled(NinjaLocalization.T("NAC_WoodTaijutsu"), ref Settings.autoWoodTaijutsu);
            list.GapLine();
            SettingSection(list, "NUI_EnemyTactics");
            list.Label("NEAI_Help162".Translate());
            list.CheckboxLabeled("NEAI_Attack162".Translate(), ref Settings.enemyAttackJutsu);
            list.CheckboxLabeled("NEAI_Area162".Translate(), ref Settings.enemyAreaJutsu);
            list.CheckboxLabeled("NEAI_Move162".Translate(), ref Settings.enemyReposition);
            list.CheckboxLabeled("NEAI_Heal162".Translate(), ref Settings.enemyHealing);
            Slider(list, "NEAI_Interval162".Translate(), ref Settings.enemyCastInterval, .5f, 2f);
            list.Label("NEAI_IntervalHelp162".Translate());
        }

        private static void DrawClones(Listing_Standard list)
        {
            list.Label(NinjaLocalization.T("NUI_CloneReserve", Settings.cloneReserve));
            Settings.cloneReserve = Mathf.Round(list.Slider(Settings.cloneReserve, 50f, 500f) / 10f) * 10f;
            list.Label(NinjaLocalization.T("NUI_CloneHelp"));
        }

        private static void DrawBloodlineFusion(Listing_Standard list)
        {
            SettingSection(list, "NBF_SettingsHeader");
            list.Label(NinjaLocalization.T("NBF_SettingsSummary"));
            list.Gap(4f);
            list.Label(NinjaLocalization.T("NBF_Tier2Chance", Mathf.RoundToInt(Settings.bloodlineFusionChance * 100f)));
            Settings.bloodlineFusionChance = Mathf.Round(list.Slider(Settings.bloodlineFusionChance, 0f, 1f) * 20f) / 20f;
            list.Label(NinjaLocalization.T("NBF_Tier3Chance", Mathf.RoundToInt(Settings.otsutsukiFusionChance * 100f)));
            Settings.otsutsukiFusionChance = Mathf.Round(list.Slider(Settings.otsutsukiFusionChance, 0f, 1f) * 20f) / 20f;
            list.GapLine();
            list.CheckboxLabeled(NinjaLocalization.T("NBF_KeepRecessive"), ref Settings.keepRecessiveBloodlines,
                NinjaLocalization.T("NBF_KeepRecessiveHelp"));
            list.GapLine();
            list.Label(NinjaLocalization.T("NBF_RecipeOverview"));
        }

        private static void DrawDisplay(Listing_Standard list)
        {
            Visuals215.VfxMod.DrawSettings(list);
            list.GapLine();
            list.CheckboxLabeled("NUI_HideMultiResources153".Translate(), ref Settings.hideResourcesWhenMultiSelected,
                "NUI_HideMultiResourcesHelp153".Translate());
        }

        private void ResetPage()
        {
            switch (page)
            {
                case SettingsPage.Training:
                    Settings.trainingSpeed = Settings.bodyTrainingSpeed = Settings.learningSpeed = Settings.masterySpeed = 1f;
                    Settings.dailyTrainingPoints = DailyTraining.Limit;
                    dailyTrainingPointsBuffer = null;
                    break;
                case SettingsPage.Chakra:
                    Settings.chakraCapacity = Settings.chakraRecovery = Settings.chakraCost = 1f;
                    Settings.allowOverdraw = true;
                    Settings.overdrawLimit = .25f;
                    break;
                case SettingsPage.Body:
                    Settings.staminaCapacity = Settings.staminaRecovery = Settings.gateDrain = 1f;
                    break;
                case SettingsPage.Combat:
                    Settings.cooldownSpeed = Settings.damage = 1f;
                    Settings.allowBuildingDamage214 = true;
                    Settings.buildingDamage214 = Settings.humanDamage214 = Settings.mechDamage214 = 1f;
                    Settings.allowCorpseDestruction = Settings.allowEquipmentDestruction = Settings.allowWallDestruction = true;
                    Settings.nonlethalNinjutsu = false;
                    break;
                case SettingsPage.AutomaticCombat:
                    Settings.ResetAutomaticCombat();
                    Settings.ResetEnemyBattle();
                    break;
                case SettingsPage.Clones: Settings.cloneReserve = 50f; break;
                case SettingsPage.Summons: Settings.ResetContracts(); break;
                case SettingsPage.Eyes: ResetOcularSettings?.Invoke(); break;
                case SettingsPage.WoodRelease: Settings.mokuton = new MokutonSettings(); break;
                case SettingsPage.BloodlineFusion: Settings.ResetBloodlineFusion(); break;
                case SettingsPage.Display:
                    Settings.newNinjutsuVisuals215 = true;
                    Settings.hideResourcesWhenMultiSelected = true;
                    Visuals215.VfxMod.ApplyQuality(Visuals215.VfxQuality.Medium);
                    break;
                case SettingsPage.SpritePosition: spritePositions.ResetSelection(); break;
            }
        }

        public static void SettingSection(Listing_Standard list, string key)
        {
            var font = Text.Font;
            Text.Font = GameFont.Medium;
            list.Label(NinjaLocalization.T(key));
            Text.Font = font;
            list.Gap(3f);
        }

        private static void Slider(Listing_Standard list, string label, ref float value,
            float min, float max, string tooltip = null)
        {
            list.Label($"{label}：{value:0.00}×", tooltip: tooltip);
            value = list.Slider(value, min, max);
        }
    }
}
