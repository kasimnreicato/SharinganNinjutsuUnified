using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public static class NinjaTrainerRules
    {
        public const string Retired="SC_RetiredTrainer";
        private static readonly HashSet<string> Arts=new HashSet<string>
        {
            BasicGenjutsu.Fear, BasicGenjutsu.Blur, BasicGenjutsu.Release,
            "NS_BodyFlicker","NS_Chidori","NS_ContractSeal","NS_DancingLeaf","NS_DynamicEntry","NS_EarthBoulder","NS_EarthBullet","NS_EarthFist","NS_EarthFlowSurge","NS_EarthPrisonArt","NS_EarthWall","NS_EdoTensei","NS_EdoTenseiRelease","NS_EightGates","NS_EightTrigramsSeal","NS_FalseDarkness","NS_FireAnnihilationStrike","NS_FireDragonClaw","NS_FireDragonFlame","NS_FiveElementsSeal","NS_FlameBullet","NS_FlyingRaijinSecondStep","NS_FourPillarBind","NS_FourSymbolsSeal","NS_GreatFireAnnihilation","NS_GreatFireDestruction","NS_GreatFireball","NS_GreatVacuumBullet","NS_GreatWaterfall","NS_GroundLightning","NS_Kirin","NS_LeafWhirlwind","NS_LightningChakraMode","NS_LightningFangs","NS_LightningPulse","NS_LionsBarrage","NS_MultiShadowClone","NS_MysticalPalm","NS_OdamaRasengan","NS_PhoenixFire","NS_Raikiri","NS_Rasengan","NS_Rasenshuriken","NS_ReaperDeathSeal","NS_ReaperDeathSealRelease","NS_SageMode","NS_ShadowClone","NS_SlashingDance","NS_Swamp","NS_TailedBeastRelease","NS_Transformation","NS_VacuumBullets","NS_WaterBullet","NS_WaterClone","NS_WaterCuttingWave","NS_WaterPrisonArt","NS_WaterShockwave","NS_WaterVortex","NS_WaterWalking","NS_WaterWall","NS_WaterWildWave","NS_WindBlades","NS_WindBreakthrough","NS_WindHandBlade","SC_Amaterasu","SC_Amenotejikara","SC_Asakujaku","SC_BanshoTenin","SC_ChibakuTensei","SC_DustReleaseGenkai","SC_DustReleaseKengai","SC_FlyingRaijinBlink","SC_FlyingRaijinMark","SC_Hirudora","SC_HypnosisEye","SC_HypnosisEyeDual","SC_InsightMode","SC_InsightModeDual","SC_Izanagi","SC_KamuiIntangibility","SC_KamuiPortal","SC_KamuiRelease","SC_KamuiTransport","SC_KamuiTravel","SC_KamuiWarp","SC_Kotoamatsukami","SC_NightGuy","SC_NingendoSoulExtract","SC_RinneTensei","SC_Sekizo","SC_SharinganGenjutsu","SC_SharinganGenjutsuDual","SC_ShriRaGuard","SC_ShriRaTensei","SC_SuperShinraTensei","SC_Susanoo","SC_TengaiShinsei","SC_Tsukuyomi","SC_WoodClone","SC_WoodReleaseForest"
        };
        public static bool OwnAbility(AbilityDef def)=>def!=null&&(Arts.Contains(def.defName)||def.defName.StartsWith("NS_Wood",StringComparison.Ordinal));
        public static bool RetiredName(string name)=>name!=null&&name.StartsWith("Psytrainer_",StringComparison.Ordinal)&&(Arts.Contains(name.Substring("Psytrainer_".Length))||name.Substring("Psytrainer_".Length).StartsWith("NS_Wood",StringComparison.Ordinal));
        public static IEnumerable<ThingDef> Filter(IEnumerable<ThingDef> defs)=>defs.Where(d=>!RetiredName(d.defName)&&d.comps?.OfType<CompProperties_UseEffect_GainAbility>().Any(c=>OwnAbility(c.ability))!=true);
        public static void InstallEarly()=>new Harmony("Codex.SharinganCybernetics.Evolution").CreateClassProcessor(typeof(NinjaTrainerGeneration)).Patch();
    }
    // Mod construction occurs before implied defs are generated; startup constructors are too late.
    [HarmonyPatch(typeof(ThingDefGenerator_Neurotrainer),nameof(ThingDefGenerator_Neurotrainer.ImpliedThingDefs))]
    public static class NinjaTrainerGeneration
    {
        public static bool Prepare()=>Harmony.GetPatchInfo(AccessTools.Method(typeof(ThingDefGenerator_Neurotrainer),nameof(ThingDefGenerator_Neurotrainer.ImpliedThingDefs)))?.Postfixes.Any(p=>p.PatchMethod.DeclaringType==typeof(NinjaTrainerGeneration))!=true;
        public static void Postfix(ref IEnumerable<ThingDef> __result)=>__result=NinjaTrainerRules.Filter(__result);
    }
    // Saved trainers load as an inert item instead of leaving a missing-def error.
    [HarmonyPatch(typeof(BackCompatibility),nameof(BackCompatibility.BackCompatibleDefName))]
    public static class NinjaTrainerSaveCompat
    {
        public static void Prefix(Type defType,ref string defName)
        {if(defType==typeof(ThingDef)&&NinjaTrainerRules.RetiredName(defName))defName=NinjaTrainerRules.Retired;}
    }
    public static class NinjaEyeAccess
    {
        public static bool Managed(AbilityDef def)=>def!=null&&SharinganAbilityUtility.Manages(def.defName);
        public static bool Allowed(Pawn pawn,AbilityDef def)=>!Managed(def)||SharinganAbilityUtility.SuppressCloneSetup||SharinganAbilityUtility.ShouldHave(pawn,def.defName);
    }
    [HarmonyPatch(typeof(Pawn_AbilityTracker),nameof(Pawn_AbilityTracker.GainAbility))]
    public static class NinjaEyeGain
    {
        private static readonly AccessTools.FieldRef<Pawn_AbilityTracker,Pawn> Owner=AccessTools.FieldRefAccess<Pawn_AbilityTracker,Pawn>("pawn");
        public static bool Prefix(Pawn_AbilityTracker __instance,AbilityDef def)=>NinjaEyeAccess.Allowed(Owner(__instance),def);
    }
    [HarmonyPatch]
    public static class NinjaEyeCanCast
    {
        public static IEnumerable<MethodBase> TargetMethods()=>new[]{AccessTools.PropertyGetter(typeof(Ability),nameof(Ability.CanCast)),AccessTools.PropertyGetter(typeof(Psycast),nameof(Ability.CanCast))}.Where(m=>m!=null).Distinct();
        public static bool Prefix(Ability __instance,ref AcceptanceReport __result)
        {if(NinjaEyeAccess.Allowed(__instance.pawn,__instance.def))return true;__result=new AcceptanceReport("SC_EyeRequired142".Translate().ToString());return false;}
    }
    [HarmonyPatch]
    public static class NinjaEyeActivate
    {
        public static IEnumerable<MethodBase> TargetMethods()=>new[]{AccessTools.Method(typeof(Ability),nameof(Ability.Activate),new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)}),AccessTools.Method(typeof(Psycast),nameof(Ability.Activate),new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)})}.Where(m=>m!=null).Distinct();
        public static bool Prefix(Ability __instance,ref bool __result)
        {if(NinjaEyeAccess.Allowed(__instance.pawn,__instance.def))return true;__result=false;return false;}
    }
    public sealed class GameComponent_NinjaEyeAccessMigration:GameComponent
    {
        public GameComponent_NinjaEyeAccessMigration(Game game){}
        public override void LoadedGame()
        {
            foreach(var pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive.ToList())
                if(pawn.abilities?.AllAbilitiesForReading.Any(a=>NinjaEyeAccess.Managed(a.def))==true)SharinganAbilityUtility.Sync(pawn);
        }
    }
}
