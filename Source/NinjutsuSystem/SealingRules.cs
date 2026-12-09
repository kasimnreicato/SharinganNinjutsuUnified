using System;

namespace NinjutsuSystem
{
    public static class SealingRules
    {
        public const string Reaper = "NS_ReaperDeathSeal";
        public const string ReaperRelease = "NS_ReaperDeathSealRelease";
        public const string Four = "NS_FourSymbolsSeal";
        public const string Eight = "NS_EightTrigramsSeal";
        public const string BeastRelease = "NS_TailedBeastRelease";
        public const string Five = "NS_FiveElementsSeal";
        public const string Contract = "NS_ContractSeal";
        public const string FourStatus = "NS_FourSymbolsSealed";
        public const string EightStatus = "NS_EightTrigramsSealed";
        public const string FiveStatus = "NS_FiveElementsSealed";
        public const string ContractStatus = "NS_ContractSealed";
        public const string SoulStatus = "NS_ReaperSoulSealed";

        public static bool IsSeal(string id) => id == Reaper || id == ReaperRelease ||
            id == Four || id == Eight || id == BeastRelease || id == Five || id == Contract;
        public static bool Sacrificial(string id) => id == Reaper || id == ReaperRelease;
        public static string PressureStatus(string id, bool alreadyFour, bool alreadyEight) =>
            id == Eight || alreadyEight || id == Four && alreadyFour ? EightStatus : FourStatus;
        public static int Duration(string status) => status == FourStatus ? 6000 :
            status == EightStatus || status == FiveStatus ? 15000 : status == ContractStatus ? 30000 : 0;
        public static float ChakraCeiling(bool four, bool eight) => eight ? .10f : four ? .35f : 1f;
        public static bool Summoning(string id) => id == "NS_ShadowClone" || id == "NS_MultiShadowClone" ||
            id == "NS_WaterClone" || id == "SC_WoodClone" || id == "SC_MokutonClone";
        public static bool Blocked(string id, bool bodySkill, bool soul, bool five, bool eight, bool contract)
        {
            if (string.IsNullOrEmpty(id) || !(id.StartsWith("NS_", StringComparison.Ordinal) || id.StartsWith("SC_", StringComparison.Ordinal))) return false;
            if (soul) return true;
            if (bodySkill) return false;
            return five || eight || contract && Summoning(id);
        }
    }
}
