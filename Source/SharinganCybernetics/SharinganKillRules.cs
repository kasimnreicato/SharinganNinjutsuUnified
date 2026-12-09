namespace SharinganCybernetics
{
    public static class SharinganKillRules
    {
        public static bool NewDeath(bool wasDead,bool isDead,bool ownsEvent)=>!wasDead&&isDead&&ownsEvent;
        public static bool EligibleTier(string tier,bool allTiers)=>tier=="SC_DoubleTomoeHediff"||allTiers&&
            (tier=="SC_SingleTomoeHediff"||tier=="SC_TripleTomoeHediff"||tier=="SC_MangekyoHediff");
    }
}
