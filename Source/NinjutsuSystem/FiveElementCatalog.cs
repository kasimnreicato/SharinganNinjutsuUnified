using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class FiveElementArtSpec
    {
        public string Id, Target;
        public ChakraNature Nature;
        public float Cost, Range, Learning;
        public int ChargeTicks, CooldownTicks;
        public NinjutsuGrade Grade;
        public FiveElementArtSpec(string id, ChakraNature nature, float cost, float range, int charge, int cooldown, NinjutsuGrade grade, string target, float learning)
        { Id=id; Nature=nature; Cost=cost; Range=range; ChargeTicks=charge; CooldownTicks=cooldown; Grade=grade; Target=target; Learning=learning; }
    }
    public static class FiveElementCatalog
    {
        public static readonly Dictionary<string,FiveElementArtSpec> Arts = new Dictionary<string,FiveElementArtSpec>
        {
            {"NS_GenjutsuFear", new FiveElementArtSpec("NS_GenjutsuFear", (ChakraNature)(-1), 18f, 12f, 60, 1200, NinjutsuGrade.C, "pawn", 3500f)},
            {"NS_GenjutsuBlur", new FiveElementArtSpec("NS_GenjutsuBlur", (ChakraNature)(-1), 16f, 14f, 45, 900, NinjutsuGrade.C, "pawn", 3500f)},
            {"NS_GenjutsuRelease", new FiveElementArtSpec("NS_GenjutsuRelease", (ChakraNature)(-1), 12f, 10f, 30, 600, NinjutsuGrade.C, "pawn", 3500f)},
            {"NS_ReaperDeathSeal", new FiveElementArtSpec("NS_ReaperDeathSeal", (ChakraNature)(-1), 150f, 8f, 300, 60000, NinjutsuGrade.S, "pawn", 13000f)},
            {"NS_ReaperDeathSealRelease", new FiveElementArtSpec("NS_ReaperDeathSealRelease", (ChakraNature)(-1), 120f, 0f, 300, 60000, NinjutsuGrade.S, "self", 13000f)},
            {"NS_FourSymbolsSeal", new FiveElementArtSpec("NS_FourSymbolsSeal", (ChakraNature)(-1), 50f, 3f, 120, 1200, NinjutsuGrade.A, "pawn", 8500f)},
            {"NS_EightTrigramsSeal", new FiveElementArtSpec("NS_EightTrigramsSeal", (ChakraNature)(-1), 70f, 3f, 180, 1800, NinjutsuGrade.A, "pawn", 8500f)},
            {"NS_TailedBeastRelease", new FiveElementArtSpec("NS_TailedBeastRelease", (ChakraNature)(-1), 100f, 3f, 240, 3000, NinjutsuGrade.S, "pawn", 13000f)},
            {"NS_FiveElementsSeal", new FiveElementArtSpec("NS_FiveElementsSeal", (ChakraNature)(-1), 60f, 3f, 120, 1800, NinjutsuGrade.A, "pawn", 8500f)},
            {"NS_ContractSeal", new FiveElementArtSpec("NS_ContractSeal", (ChakraNature)(-1), 45f, 3f, 60, 1800, NinjutsuGrade.A, "pawn", 8500f)},
            {"NS_FireAnnihilationStrike", new FiveElementArtSpec("NS_FireAnnihilationStrike", ChakraNature.Fire, 25f, 0f, 45, 1800, NinjutsuGrade.C, "self", 3500f)},
            {"NS_FireDragonClaw", new FiveElementArtSpec("NS_FireDragonClaw", ChakraNature.Fire, 30f, 0f, 45, 720, NinjutsuGrade.C, "self", 3500f)},
            {"NS_FlameBullet", new FiveElementArtSpec("NS_FlameBullet", ChakraNature.Fire, 40f, 30f, 90, 900, NinjutsuGrade.B, "cell", 5500f)},
            {"NS_FireDragonFlame", new FiveElementArtSpec("NS_FireDragonFlame", ChakraNature.Fire, 70f, 50f, 180, 2400, NinjutsuGrade.A, "cell", 8500f)},
            {"NS_GreatFireDestruction", new FiveElementArtSpec("NS_GreatFireDestruction", ChakraNature.Fire, 90f, 45f, 210, 3000, NinjutsuGrade.S, "cell", 13000f)},
            {"NS_WindHandBlade", new FiveElementArtSpec("NS_WindHandBlade", ChakraNature.Wind, 25f, 0f, 45, 1800, NinjutsuGrade.C, "self", 3500f)},
            {"NS_WindBlades", new FiveElementArtSpec("NS_WindBlades", ChakraNature.Wind, 40f, 30f, 75, 900, NinjutsuGrade.B, "cell", 5500f)},
            {"NS_VacuumBullets", new FiveElementArtSpec("NS_VacuumBullets", ChakraNature.Wind, 35f, 42f, 75, 720, NinjutsuGrade.B, "cell", 5500f)},
            {"NS_GreatVacuumBullet", new FiveElementArtSpec("NS_GreatVacuumBullet", ChakraNature.Wind, 65f, 42f, 105, 1500, NinjutsuGrade.A, "cell", 8500f)},
            {"NS_Raikiri", new FiveElementArtSpec("NS_Raikiri", ChakraNature.Lightning, 60f, 16f, 90, 1500, NinjutsuGrade.A, "thing", 8500f)},
            {"NS_ChidoriSpear", new FiveElementArtSpec("NS_ChidoriSpear", ChakraNature.Lightning, 50f, 24f, 90, 1200, NinjutsuGrade.A, "cell", 8500f)},
            {"NS_FourPillarBind", new FiveElementArtSpec("NS_FourPillarBind", ChakraNature.Lightning, 55f, 18f, 120, 1800, NinjutsuGrade.B, "cell", 5500f)},
            {"NS_FalseDarkness", new FiveElementArtSpec("NS_FalseDarkness", ChakraNature.Lightning, 55f, 30f, 120, 1500, NinjutsuGrade.A, "cell", 8500f)},
            {"NS_LightningFangs", new FiveElementArtSpec("NS_LightningFangs", ChakraNature.Lightning, 40f, 0f, 60, 1800, NinjutsuGrade.B, "self", 5500f)},
            {"NS_Kirin", new FiveElementArtSpec("NS_Kirin", ChakraNature.Lightning, 100f, 50f, 240, 4200, NinjutsuGrade.S, "cell", 13000f)},
            {"NS_LightningPulse", new FiveElementArtSpec("NS_LightningPulse", ChakraNature.Lightning, 40f, 45f, 90, 900, NinjutsuGrade.B, "cell", 5500f)},
            {"NS_EarthFlowSurge", new FiveElementArtSpec("NS_EarthFlowSurge", ChakraNature.Earth, 30f, 3f, 60, 720, NinjutsuGrade.C, "cell", 3500f)},
            {"NS_EarthFist", new FiveElementArtSpec("NS_EarthFist", ChakraNature.Earth, 30f, 0f, 60, 1800, NinjutsuGrade.C, "self", 3500f)},
            {"NS_EarthPrisonArt", new FiveElementArtSpec("NS_EarthPrisonArt", ChakraNature.Earth, 45f, 25f, 90, 1500, NinjutsuGrade.B, "pawn", 5500f)},
            {"NS_EarthBoulder", new FiveElementArtSpec("NS_EarthBoulder", ChakraNature.Earth, 80f, 40f, 180, 2400, NinjutsuGrade.A, "cell", 8500f)},
            {"NS_WaterCuttingWave", new FiveElementArtSpec("NS_WaterCuttingWave", ChakraNature.Water, 30f, 6f, 45, 720, NinjutsuGrade.B, "pawn", 5500f)},
            {HiddenMist.Ability, new FiveElementArtSpec(HiddenMist.Ability, ChakraNature.Water, 35f, 0f, 90, 1800, NinjutsuGrade.B, "self", 5500f)},
            {"NS_WaterVortex", new FiveElementArtSpec("NS_WaterVortex", ChakraNature.Water, 40f, 0f, 75, 1800, NinjutsuGrade.B, "self", 5500f)},
            {"NS_WaterWildWave", new FiveElementArtSpec("NS_WaterWildWave", ChakraNature.Water, 45f, 24f, 90, 1200, NinjutsuGrade.B, "cell", 5500f)},
            {"NS_WaterPrisonArt", new FiveElementArtSpec("NS_WaterPrisonArt", ChakraNature.Water, 45f, 22f, 90, 1500, NinjutsuGrade.B, "pawn", 5500f)},
            {"NS_GreatWaterfall", new FiveElementArtSpec("NS_GreatWaterfall", ChakraNature.Water, 80f, 42f, 180, 2400, NinjutsuGrade.A, "cell", 8500f)},
            {"NS_WaterBullet", new FiveElementArtSpec("NS_WaterBullet", ChakraNature.Water, 40f, 45f, 90, 900, NinjutsuGrade.C, "cell", 3500f)},
        };
        public static FiveElementArtSpec Get(string id) => id != null && Arts.TryGetValue(id, out FiveElementArtSpec art) ? art : null;
        public static float BaseCost(Pawn pawn, string id)
        {
            FiveElementArtSpec art=Get(id); if(art==null)return 0f;
            return art.Cost * (id=="NS_EarthFlowSurge" && FiveElementUtility.MountainTerrain(pawn) ? .8f :
                id=="NS_GreatWaterfall" && FiveElementUtility.WaterTerrain(pawn) ? .5f : 1f);
        }
        public static void Cast(Pawn pawn,string id,LocalTargetInfo target)
        {
            FiveElementArtSpec art=Get(id); if(art==null || pawn?.Spawned!=true)return;
            if (id == HiddenMist.Ability) { HiddenMist.Cast(pawn); return; }
            if (BasicGenjutsu.IsTechnique(id)) { BasicGenjutsu.Cast(pawn,id,target.Pawn); return; }
            if(SealingRules.IsSeal(id)){SealingArts.Cast(pawn,id,target);return;}
            if(art.Nature==ChakraNature.Fire || art.Nature==ChakraNature.Wind)FireWindArts.Cast(pawn,id,target);
            else if(art.Nature==ChakraNature.Lightning)LightningArts.Cast(pawn,id,target);
            else EarthWaterArts.Cast(pawn,id,target);
        }
    }
}
