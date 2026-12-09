using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class NinjaAttributeCards
    {
        internal const float Height = 102f;
        private const float CardHeight = 48f;
        private const float Gap = 6f;
        private const int Columns = 4;

        private static string T(string key, params object[] args) => NinjaLocalization.T("NUI_" + key, args);

        internal static void Draw(Rect area, Pawn pawn, int tooltipId)
        {
            var body = TaijutsuUtility.Get(pawn);
            var stats = Stats(pawn, body);
            for (int i = 0; i < stats.Length; i++)
            {
                var (label, points) = stats[i];
                var cell = CardRect(area, i);
                Widgets.DrawAltRect(cell);
                Widgets.Label(new Rect(cell.x + 10f, cell.y + 10f, cell.width - 20f, 28f),
                    T("Attribute" + label, points.HasValue ? NinjaAttributes.DisplayLevel(points.Value).ToString("0.##") : "—"));
                if (Mouse.IsOver(cell))
                    TooltipHandler.TipRegion(cell, new TipSignal(AttributeTooltip(pawn, label, points, body),
                        Gen.HashCombineInt(tooltipId, i)));
            }
        }

        internal static Rect CardRect(Rect area, int index)
        {
            float width = (area.width - (Columns - 1) * Gap) / Columns;
            return new Rect(area.x + index % Columns * (width + Gap), area.y + index / Columns * (CardHeight + Gap),
                width, CardHeight);
        }

        private static (string label, float? points)[] Stats(Pawn pawn, HediffComp_Taijutsu body)
        {
            var chakra = ChakraAffinityUtility.Get(pawn)?.HasNoChakra == true ? null : ChakraUtility.Comp(pawn);
            if (chakra != null) LegacyChakraControlMigration.Apply(chakra);
            return new (string label, float? points)[]
            {
                ("Nin", chakra?.natureMastery),
                ("Tai", body?.endurance),
                ("Gen", chakra?.GenjutsuTraining),
                ("Ken", chakra?.KnowledgeTraining),
                ("Riki", body?.strength),
                ("Soku", body?.agility),
                ("Sei", chakra?.TrainedCapacity),
                ("In", chakra?.sealControl)
            };
        }

        internal static string AttributeTooltip(Pawn pawn, string attribute, float? training, HediffComp_Taijutsu body)
        {
            if (!(training is float points)) return T("AttributeUnavailable");
            float cap = NinjaAttributes.PointsPerLevel * NinjaAttributes.MaxLevel;
            string total = T("AttributeTrainingTotal", points, NinjaAttributes.PointsPerLevel, NinjaAttributes.MaxLevel);
            if (points >= cap)
                total += "\n" + (attribute == "Ken" ? T("AttributeKnowledgeCapped") : T("AttributeBeyondCap", points - cap));
            return total + "\n\n" + T("AttributeCurrentEffects") + "\n" + AttributeEffects(pawn, attribute, points, body);
        }

        private static string AttributeEffects(Pawn pawn, string attribute, float points, HediffComp_Taijutsu body)
        {
            const string example = "NS_Rasengan";
            switch (attribute)
            {
                case "Nin":
                    var lines = new List<string>
                    {
                        T("AttributeNinjutsuGeneral", (ChakraControlScaling.PowerFactor(pawn, example) - 1f) * 100f,
                            (ChakraControlScaling.RangeFactor(pawn, example) - 1f) * 100f),
                        T("AttributeNinjutsuNeutral", (ChakraTrainingRules.NeutralPowerFactor(pawn, example) - 1f) * 100f,
                            (ChakraTrainingRules.RangeFactor(pawn, example) - 1f) * 100f)
                    };
                    var affinity = ChakraAffinityUtility.Get(pawn);
                    if (affinity != null)
                        for (int i = 0; i < 5; i++)
                        {
                            var nature = (ChakraNature)i;
                            if (!affinity.Knows(nature)) continue;
                            lines.Add(T("AttributeNinjutsuNature", NatureUtility.Label(nature),
                                (ChakraTrainingRules.PowerFactor(pawn, nature) - 1f) * 100f,
                                ChakraTrainingRules.RangeBonus(pawn, nature) * 100f,
                                ChakraTrainingRules.ArmorPenetration(pawn, nature) * 100f));
                        }
                    return string.Join("\n", lines);
                case "Tai":
                    return T("AttributeTaijutsuEffects", points * NinjutsuBalance.S.staminaCapacity,
                        body.EnduranceDamageBonus * 100f, body.ArmorPenetrationBonus * 100f,
                        (1f - body.CostFactor) * 100f, (body.RecoveryFactor - 1f) * 100f);
                case "Gen":
                    return T("AttributeGenjutsuEffects", (NinjaAttributes.GenjutsuStrength(pawn, null) - 1f) * 100f,
                        (1f - NinjaAttributes.GenjutsuStrength(null, pawn)) * 100f,
                        (1f - NinjaAttributes.ReleaseTimeFactor(pawn)) * 100f);
                case "Ken":
                    int level = NinjaAttributes.Knowledge(pawn);
                    float transferBonus = GentleBeastTransfer.Chance(pawn) -
                        BeastTransferRules.Success(0, NinjaAttributes.NinjutsuLevel(pawn));
                    return T("AttributeKnowledgeEffects", level, transferBonus * 100f);
                case "Riki":
                    return T("AttributeStrengthEffects", points * NinjutsuBalance.S.staminaCapacity,
                        body.StrengthDamageBonus * 100f);
                case "Soku":
                    return T("AttributeSpeedEffects", points * NinjutsuBalance.S.staminaCapacity,
                        (body.WalkSpeedFactor - 1f) * 100f, (body.AttackSpeedFactor - 1f) * 100f);
                case "Sei":
                    return T("AttributeCapacityEffects", points,
                        (1f - ChakraTrainingRules.CostFactor(pawn, example)) * 100f,
                        (ChakraTrainingRules.ExhaustionRecovery(pawn) - 1f) * 100f,
                        (1f - ChakraTrainingRules.RecoilFactor(pawn)) * 100f);
                case "In":
                    return T("AttributeSealEffects", (1f - ChakraTrainingRules.ChargeFactor(pawn, example)) * 100f,
                        (1f - ChakraTrainingRules.CooldownFactor(pawn, example)) * 100f,
                        (1f - ChakraTrainingRules.InterruptFactor(pawn)) * 100f);
                default:
                    return string.Empty;
            }
        }
    }
}
