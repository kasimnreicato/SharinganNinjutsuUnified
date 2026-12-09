namespace NinjutsuSystem
{
    public static class ShadowCloneMeleeTactics
    {
        public const float CloseDistance = 3f;
        public static bool Close(float distance) => distance >= 0f && distance <= CloseDistance;
        public static string BuffFor(string ability)
        {
            switch (ability)
            {
                case "NS_FireAnnihilationStrike": return "NS_FireStrikeEnchant";
                case "NS_WindHandBlade": return "NS_WindBladeEnchant";
                case "NS_EarthFist": return "NS_EarthFistArmor";
                case "NS_LightningFangs": return "NS_LightningFangsActive";
                case "NS_Rasengan": return "NS_RasenganBuff";
                case "NS_OdamaRasengan": return "NS_OdamaRasenganBuff";
                default: return null;
            }
        }
        public static bool IsEnhancement(string hediff) => hediff == "NS_FireStrikeEnchant" ||
            hediff == "NS_WindBladeEnchant" || hediff == "NS_EarthFistArmor" ||
            hediff == "NS_LightningFangsActive" || hediff == "NS_RasenganBuff" || hediff == "NS_OdamaRasenganBuff" ||
            hediff == "NS_LightningChakraModeActive" || hediff == "NS_FireDragonClawEnchant";
    }
}
