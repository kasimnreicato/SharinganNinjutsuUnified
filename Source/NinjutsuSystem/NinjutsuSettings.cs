using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public class NinjutsuSettings:ModSettings
    {
        public MokutonSettings mokuton=new MokutonSettings();
        public string lastSeenUpdate194="";
        public bool newNinjutsuVisuals215=true;
        public int newNinjutsuVisualQuality215=1;
        public float chakraCapacity=1f,chakraRecovery=1f,chakraCost=1f,cooldownSpeed=1f,damage=1f,learningSpeed=1f,masterySpeed=1f,cloneDuration=1f,overdrawLimit=.25f;public bool allowOverdraw=true;
        public const float MaxTrainingSpeed = 50f;
        internal const float MinSpecializedProgressionSpeed = .25f;
        public float trainingSpeed = 1f;
        internal const int MinDailyTrainingPoints = 1;
        internal const int MaxDailyTrainingPoints = 500;
        public int dailyTrainingPoints = DailyTraining.Limit;
        public float EffectiveBodyTrainingSpeed => Mathf.Min(MaxTrainingSpeed, trainingSpeed * bodyTrainingSpeed);

        private static float ClampProgressionSpeed(float speed, float minimum) =>
            float.IsNaN(speed) ? 1f : Mathf.Clamp(speed, minimum, MaxTrainingSpeed);
        public float staminaCapacity=1f, staminaRecovery=1f, bodyTrainingSpeed=1f, gateDrain=1f, cloneReserve=50f;
        public bool autoPawnNinjutsu=false,autoPawnTaijutsu=false,autoShadowNinjutsu=false,autoShadowTaijutsu=false,autoWoodNinjutsu=false,autoWoodTaijutsu=false;
        public float contractDamagePerLevel=.04f,contractHealthPerLevel=.04f,contractSpeedPerLevel=.005f,contractCostPerLevel=.05f,contractTimeExperience=40,contractCombatExperience=.5f;
        public void ResetContracts(){contractDamagePerLevel=contractHealthPerLevel=.04f;contractSpeedPerLevel=.005f;contractCostPerLevel=.05f;contractTimeExperience=40;contractCombatExperience=.5f;}
        public bool enemyAttackJutsu=true,enemyAreaJutsu=true,enemyReposition=true,enemyHealing=true;
        public float enemyCastInterval=1f;
        public void ResetEnemyBattle(){enemyAttackJutsu=enemyAreaJutsu=enemyReposition=enemyHealing=true;enemyCastInterval=1f;}
        public bool nonlethalNinjutsu=false;
        public bool allowBuildingDamage214=true;
        public bool allowCorpseDestruction=true,allowEquipmentDestruction=true,allowWallDestruction=true;
        public float buildingDamage214=1f,humanDamage214=1f,mechDamage214=1f;
        private static float SafeDamage(float f)=>float.IsNaN(f)||float.IsInfinity(f)?1f:Mathf.Clamp(f,0f,10f);
        public bool hideResourcesWhenMultiSelected=true;
        public float bloodlineFusionChance = .45f;
        public float otsutsukiFusionChance = .15f;
        public bool keepRecessiveBloodlines = true;
        public void ResetBloodlineFusion() { bloodlineFusionChance = .45f; otsutsukiFusionChance = .15f; keepRecessiveBloodlines = true; }
        public int ninjutsuDamageDefaultsVersion=1;
        public void MigrateLethalDefaults()
        {if(ninjutsuDamageDefaultsVersion<1){nonlethalNinjutsu=false;ninjutsuDamageDefaultsVersion=1;}}
        public int autoCombatDefaultsVersion = 2;
        public void ResetAutomaticCombat()
        { autoPawnNinjutsu=autoPawnTaijutsu=autoShadowNinjutsu=autoShadowTaijutsu=autoWoodNinjutsu=autoWoodTaijutsu=false; }
        public void MigrateAutomaticCombatDefaults()
        {
            if (autoCombatDefaultsVersion >= 2) return;
            ResetAutomaticCombat();
            autoCombatDefaultsVersion = 2;
        }

        private Dictionary<string, DirectionalSpriteOffsets> spriteOffsets = new Dictionary<string, DirectionalSpriteOffsets>();
        private List<string> spriteOffsetKeys;
        private List<DirectionalSpriteOffsets> spriteOffsetValues;

        internal Vector2 GetSpriteOffset(ThingDef def, Rot4 facing)
        {
            return def != null && spriteOffsets != null && spriteOffsets.TryGetValue(def.defName, out var profile)
                ? profile.Get(facing) : Vector2.zero;
        }

        internal void SetSpriteOffset(ThingDef def, Rot4 facing, Vector2 value)
        {
            if (GetSpriteOffset(def, facing) == value) return;
            if (!spriteOffsets.TryGetValue(def.defName, out var profile))
                spriteOffsets[def.defName] = profile = new DirectionalSpriteOffsets();
            profile.Set(facing, value);
            if (profile.IsEmpty) spriteOffsets.Remove(def.defName);
            InvalidateSpritePosition(def);
        }

        internal void ResetSpriteOffset(ThingDef def)
        {
            if (spriteOffsets.Remove(def.defName)) InvalidateSpritePosition(def);
        }

        private static void InvalidateSpritePosition(ThingDef def)
        {
            if (Current.Game == null) return;
            foreach (var map in Find.Maps)
            foreach (var pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.def != def && pawn.equipment?.Primary?.def != def &&
                    pawn.apparel?.WornApparel.Any(apparel => apparel.def == def) != true) continue;
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                PortraitsCache.SetDirty(pawn);
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref spriteOffsets, "spritePositionByDef", LookMode.Value, LookMode.Deep,
                ref spriteOffsetKeys, ref spriteOffsetValues);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
                spriteOffsets ??= new Dictionary<string, DirectionalSpriteOffsets>();
            Scribe_Values.Look(ref newNinjutsuVisuals215,"newNinjutsuVisuals215",true);
            Scribe_Values.Look(ref newNinjutsuVisualQuality215,"newNinjutsuVisualQuality215",1);
            newNinjutsuVisualQuality215=Mathf.Clamp(newNinjutsuVisualQuality215,0,2);
            Scribe_Deep.Look(ref mokuton,"mokutonSettings");
            mokuton ??= new MokutonSettings();
            Scribe_Values.Look(ref lastSeenUpdate194,"lastSeenUpdate194","");
            Scribe_Values.Look(ref contractDamagePerLevel,"contractDamagePerLevel166",.04f);Scribe_Values.Look(ref contractHealthPerLevel,"contractHealthPerLevel166",.04f);Scribe_Values.Look(ref contractSpeedPerLevel,"contractSpeedPerLevel166",.005f);Scribe_Values.Look(ref contractCostPerLevel,"contractCostPerLevel166",.05f);Scribe_Values.Look(ref contractTimeExperience,"contractTimeExperience166",40f);Scribe_Values.Look(ref contractCombatExperience,"contractCombatExperience166",.5f);
            if(float.IsNaN(contractDamagePerLevel)||float.IsInfinity(contractDamagePerLevel)||float.IsNaN(contractHealthPerLevel)||float.IsInfinity(contractHealthPerLevel)||float.IsNaN(contractSpeedPerLevel)||float.IsInfinity(contractSpeedPerLevel)||float.IsNaN(contractCostPerLevel)||float.IsInfinity(contractCostPerLevel)||float.IsNaN(contractTimeExperience)||float.IsInfinity(contractTimeExperience)||float.IsNaN(contractCombatExperience)||float.IsInfinity(contractCombatExperience))ResetContracts();
            contractDamagePerLevel=Mathf.Clamp(contractDamagePerLevel,0,.15f);contractHealthPerLevel=Mathf.Clamp(contractHealthPerLevel,0,.15f);contractSpeedPerLevel=Mathf.Clamp(contractSpeedPerLevel,0,.03f);contractCostPerLevel=Mathf.Clamp(contractCostPerLevel,0,.2f);contractTimeExperience=Mathf.Clamp(contractTimeExperience,0,200);contractCombatExperience=Mathf.Clamp(contractCombatExperience,0,2);
            Scribe_Values.Look(ref enemyAttackJutsu,"enemyAttackJutsu162",true);
            Scribe_Values.Look(ref enemyAreaJutsu,"enemyAreaJutsu162",true);
            Scribe_Values.Look(ref enemyReposition,"enemyReposition162",true);
            Scribe_Values.Look(ref enemyHealing,"enemyHealing162",true);
            Scribe_Values.Look(ref enemyCastInterval,"enemyCastInterval162",1f);
            if(float.IsNaN(enemyCastInterval)||float.IsInfinity(enemyCastInterval))enemyCastInterval=1f;
            enemyCastInterval=Mathf.Clamp(enemyCastInterval,.5f,2f);
            Scribe_Values.Look(ref hideResourcesWhenMultiSelected,"hideResourcesWhenMultiSelected",true);
            Scribe_Values.Look(ref bloodlineFusionChance, "bloodlineFusionChance", .45f);
            Scribe_Values.Look(ref otsutsukiFusionChance, "otsutsukiFusionChance", .15f);
            Scribe_Values.Look(ref keepRecessiveBloodlines, "keepRecessiveBloodlines", true);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                if (float.IsNaN(bloodlineFusionChance) || float.IsInfinity(bloodlineFusionChance)) bloodlineFusionChance = .45f;
                if (float.IsNaN(otsutsukiFusionChance) || float.IsInfinity(otsutsukiFusionChance)) otsutsukiFusionChance = .15f;
                bloodlineFusionChance = Mathf.Clamp01(bloodlineFusionChance);
                otsutsukiFusionChance = Mathf.Clamp01(otsutsukiFusionChance);
            }
            Scribe_Values.Look(ref nonlethalNinjutsu,"nonlethalNinjutsu",false);
            Scribe_Values.Look(ref allowBuildingDamage214,"allowBuildingDamage214",true);
            Scribe_Values.Look(ref allowCorpseDestruction,"allowCorpseDestruction",true);
            Scribe_Values.Look(ref allowEquipmentDestruction,"allowEquipmentDestruction",true);
            Scribe_Values.Look(ref allowWallDestruction,"allowWallDestruction",true);
            Scribe_Values.Look(ref buildingDamage214,"buildingDamage214",1f);Scribe_Values.Look(ref humanDamage214,"humanDamage214",1f);Scribe_Values.Look(ref mechDamage214,"mechDamage214",1f);
            buildingDamage214=SafeDamage(buildingDamage214);humanDamage214=SafeDamage(humanDamage214);mechDamage214=SafeDamage(mechDamage214);
            Scribe_Values.Look(ref ninjutsuDamageDefaultsVersion,"ninjutsuDamageDefaultsVersion",0);
            if(Scribe.mode==LoadSaveMode.LoadingVars)MigrateLethalDefaults();
            Scribe_Values.Look(ref autoPawnNinjutsu,"autoPawnNinjutsu",false);Scribe_Values.Look(ref autoPawnTaijutsu,"autoPawnTaijutsu",false);
            Scribe_Values.Look(ref autoShadowNinjutsu,"autoShadowNinjutsu",false);Scribe_Values.Look(ref autoShadowTaijutsu,"autoShadowTaijutsu",false);
            Scribe_Values.Look(ref autoWoodNinjutsu,"autoWoodNinjutsu",false);Scribe_Values.Look(ref autoWoodTaijutsu,"autoWoodTaijutsu",false);
            Scribe_Values.Look(ref autoCombatDefaultsVersion,"autoCombatDefaultsVersion",0);
            if (Scribe.mode == LoadSaveMode.LoadingVars) MigrateAutomaticCombatDefaults();
            Scribe_Values.Look(ref trainingSpeed, "trainingSpeed", 1f);
            Scribe_Values.Look(ref dailyTrainingPoints, "dailyTrainingPoints", DailyTraining.Limit);
            Scribe_Values.Look(ref staminaCapacity,"staminaCapacity",1f); Scribe_Values.Look(ref staminaRecovery,"staminaRecovery",1f); Scribe_Values.Look(ref bodyTrainingSpeed,"bodyTrainingSpeed",1f); Scribe_Values.Look(ref gateDrain,"gateDrain",1f); Scribe_Values.Look(ref cloneReserve,"cloneReserve",50f);
            Scribe_Values.Look(ref chakraCapacity,"chakraCapacity",1f);Scribe_Values.Look(ref chakraRecovery,"chakraRecovery",1f);Scribe_Values.Look(ref chakraCost,"chakraCost",1f);Scribe_Values.Look(ref cooldownSpeed,"cooldownSpeed",1f);Scribe_Values.Look(ref damage,"damage",1f);Scribe_Values.Look(ref learningSpeed,"learningSpeed",1f);Scribe_Values.Look(ref masterySpeed,"masterySpeed",1f);Scribe_Values.Look(ref cloneDuration,"cloneDuration",1f);Scribe_Values.Look(ref allowOverdraw,"allowOverdraw",true);Scribe_Values.Look(ref overdrawLimit,"overdrawLimit",.25f);
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                dailyTrainingPoints = Mathf.Clamp(dailyTrainingPoints, MinDailyTrainingPoints, MaxDailyTrainingPoints);
                trainingSpeed = ClampProgressionSpeed(trainingSpeed, 1f);
                bodyTrainingSpeed = ClampProgressionSpeed(bodyTrainingSpeed, MinSpecializedProgressionSpeed);
                learningSpeed = ClampProgressionSpeed(learningSpeed, MinSpecializedProgressionSpeed);
                masterySpeed = ClampProgressionSpeed(masterySpeed, MinSpecializedProgressionSpeed);
            }
        }
    }
    public partial class NinjutsuMod:Mod
    {
        public static NinjutsuSettings Settings;
        public static NinjutsuMod Instance;
        public NinjutsuMod(ModContentPack content):base(content){Instance=this;Settings=GetSettings<NinjutsuSettings>();Visuals215.VfxMod.Initialize(Settings);}
        public static System.Action<Listing_Standard> DrawOcularSettings;
        public static System.Action SaveOcularSettings;
        public static System.Action ResetOcularSettings;
        public override string SettingsCategory()=>NinjaLocalization.T("NUI_Settings");
        public override void WriteSettings() { base.WriteSettings(); SaveOcularSettings?.Invoke(); }
    }
    internal static class NinjutsuBalance
    {
        internal static NinjutsuSettings S=>NinjutsuMod.Settings??new NinjutsuSettings();
        private static readonly Dictionary<string,int> Cooldowns=new Dictionary<string,int>
        {
            {"NS_WaterClone",1800},{"NS_LeafWhirlwind",360},{"NS_DynamicEntry",480},{"NS_DancingLeaf",420},{"NS_LionsBarrage",720},{"NS_GreatFireball",600},{"NS_WaterBullet",480},{"NS_BodyFlicker",300},{"NS_MysticalPalm",900},{"NS_ShadowClone",1800},{"NS_MultiShadowClone",6000},{"NS_Rasengan",1200},{"NS_OdamaRasengan",1200},{"NS_PhoenixFire",720},{"NS_GreatFireAnnihilation",1800},{"NS_EarthWall",900},{"NS_EarthBullet",600},{"NS_Rasenshuriken",2400},{"NS_WaterWall",1200},{"NS_WaterShockwave",2400},{"NS_Swamp",1800},{"NS_WindBreakthrough",600},{"NS_Chidori",1200},{"NS_GroundLightning",900}
        };
        internal static void ConfigureCooldown(Ability ability)
        {
            if(ability==null)return;int ticks=BaseCooldown(ability.def.defName);if(ticks<=0)return;
            int adjusted=Mathf.Max(1,Mathf.RoundToInt(ticks/Mathf.Max(.05f,S.cooldownSpeed)));
            ability.def.cooldownTicksRange=new IntRange(adjusted,adjusted);
        }
        internal static int BaseCooldown(string defName)=>Mokuton.Art(defName)?.cooldown??FiveElementCatalog.Get(defName)?.CooldownTicks??(Cooldowns.TryGetValue(defName,out int ticks)?ticks:0);
        internal static void ConfigureAllCooldowns()
        {
            var names=System.Linq.Enumerable.Concat(System.Linq.Enumerable.Concat(Cooldowns.Keys,FiveElementCatalog.Arts.Keys),System.Linq.Enumerable.Select(DefDatabase<WoodArtDef>.AllDefsListForReading,a=>a.defName));
            foreach(string name in new HashSet<string>(names)){AbilityDef def=DefDatabase<AbilityDef>.GetNamedSilentFail(name);if(def==null)continue;int adjusted=Mathf.Max(1,Mathf.RoundToInt(BaseCooldown(name)/Mathf.Max(.05f,S.cooldownSpeed)));def.cooldownTicksRange=new IntRange(adjusted,adjusted);}
        }
    }
}

