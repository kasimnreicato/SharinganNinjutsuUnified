using NinjutsuSystem;
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;
using System.Reflection;
using System.IO;
using System.Xml;

namespace SharinganCybernetics
{
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class SharinganAbilitySoundPatch
    {
        private static readonly Dictionary<string, float> OcularCosts = new Dictionary<string, float>
        {
            {"SC_InsightMode",.03f},{"SC_InsightModeDual",.04f},{"SC_SharinganGenjutsu",.025f},
            {"SC_SharinganGenjutsuDual",.035f},{"SC_HypnosisEye",.06f},{"SC_HypnosisEyeDual",.08f},
            {"SC_Kotoamatsukami",.35f},{"SC_Tsukuyomi",.08f},{"SC_KamuiIntangibility",.10f},
            {"SC_KamuiWarp",.12f},{"SC_KamuiTransport",.05f},{"SC_KamuiRelease",.01f},{"SC_KamuiTravel",.05f},
            {"SC_Amaterasu",.12f},{"SC_Izanagi",.18f},{"SC_Susanoo",.15f},{"SC_ChibakuTensei",.45f}
        };
        private static readonly HashSet<string> SharinganSounds = new HashSet<string>
        {
            "SC_InsightMode", "SC_InsightModeDual", "SC_SharinganGenjutsu", "SC_SharinganGenjutsuDual",
            "SC_HypnosisEye", "SC_HypnosisEyeDual",
            "SC_KamuiIntangibility", "SC_KamuiWarp",
            "SC_KamuiTravel", "SC_KamuiTransport", "SC_KamuiPortal", "SC_KamuiRelease"
        };
        private static readonly HashSet<string> MangekyoSounds = new HashSet<string>
        {
            "SC_Kotoamatsukami", "SC_Tsukuyomi", "SC_Amaterasu", "SC_Izanagi"
        };
        private static bool Prefix(Ability __instance)
        {
            Pawn pawn = __instance?.pawn;
            if (pawn?.Spawned != true) return true;
            // Transport pays only after the original target actually reaches its destination.
            if (__instance.def.defName == KamuiTransportPayment.AbilityId)
                return KamuiTransportPayment.CanPay(pawn, true);
            if (__instance.def.defName == "SC_Kotoamatsukami" &&
                __instance.comps.OfType<CompAbilityEffect_Kotoamatsukami>().Any(c => c.GizmoDisabled(out _)))
                return false;
            if (__instance.def.defName == KamuiEndGizmo.AbilityId && KamuiEndGizmo.Active(pawn) != null) return false;
            if (OcularCosts.TryGetValue(__instance.def.defName, out float cost) &&
                !OcularPowerUtility.TryPay(pawn, cost, true)) return false;
            if (NinjutsuStageAudio.Handles(__instance.def.defName,"release")) return true;
            string sound = SharinganSounds.Contains(__instance.def.defName) ? "SC_SharinganActivate" :
                MangekyoSounds.Contains(__instance.def.defName) ? "SC_MangekyoActivate" :
                __instance.def.defName == "SC_ShriRaTensei" ? "SC_ShinraTenseiSound" : null;
            switch (__instance.def.defName) {
                case "SC_InsightMode": sound = "SelectedStorm4_SC_InsightMode"; break;
                case "SC_InsightModeDual": sound = "SelectedStorm4_SC_InsightModeDual"; break;
                case "SC_SharinganGenjutsu": sound = "SelectedStorm4_SC_SharinganGenjutsu"; break;
                case "SC_SharinganGenjutsuDual": sound = "SelectedStorm4_SC_SharinganGenjutsuDual"; break;
                case "SC_HypnosisEye": sound = "SelectedStorm4_SC_HypnosisEye"; break;
                case "SC_HypnosisEyeDual": sound = "SelectedStorm4_SC_HypnosisEyeDual"; break;
                case "SC_Kotoamatsukami": sound = "SelectedStorm4_SC_Kotoamatsukami"; break;
                case "SC_Tsukuyomi": sound = "SelectedStorm4_SC_Tsukuyomi"; break;
            }
            if (sound == null) return true;
            DefDatabase<SoundDef>.GetNamedSilentFail(sound)?.PlayOneShot(new TargetInfo(pawn.Position, pawn.Map));
            return true;
        }
    }

    public class HediffCompProperties_OcularPower : HediffCompProperties
    { public HediffCompProperties_OcularPower() => compClass = typeof(HediffComp_OcularPower); }

    public class HediffComp_OcularPower : HediffComp
    {
        private float power;
        public int enemySusanooRetryAt;
        public float Power => power;
        internal void DebugRefill(){power=Maximum;}
        public void CopyForWoodClone(HediffComp_OcularPower source)
        {
            if (source != null) power = Mathf.Min(Maximum, source.power);
        }
        public float Maximum => parent?.pawn == null ? 0f : OcularPowerUtility.Capacity(parent.pawn);
        public override string CompLabelInBracketsExtra => $"{power:0}/{Maximum:0}";
        public override string CompTipStringExtra => parent?.pawn == null ? string.Empty :
            NinjutsuSystem.NinjaLocalization.T("NAR_25E59DCA3E38", power, Maximum, OcularPowerUtility.RecoveryPerDay(parent.pawn));
        public override void CompPostPostAdd(DamageInfo? dinfo) { base.CompPostPostAdd(dinfo); power = Maximum; }
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (parent.pawn.IsHashIntervalTick(60))
                power = Mathf.Min(Maximum, power + OcularPowerUtility.RecoveryPerDay(parent.pawn) / 1000f);
        }
        public float Spend(float amount) { float used=Mathf.Min(power,Mathf.Max(0f,amount)); power-=used; return used; }
        public override void CompExposeData() { base.CompExposeData(); Scribe_Values.Look(ref power,"ocularPower",0f); Scribe_Values.Look(ref enemySusanooRetryAt,"enemySusanooRetryAt147",0); }
    }

    internal static class OcularPowerUtility
    {
        private static MethodInfo chakraAvailable;
        private static MethodInfo chakraSpend;
        private static bool chakraResolved;

        private static void ResolveChakra()
        {
            if (chakraResolved) return;
            chakraResolved = true;
            Type type = AccessTools.TypeByName("NinjutsuSystem.ChakraUtility");
            chakraAvailable = type?.GetMethod("AvailableFocus", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(Pawn) }, null);
            chakraSpend = type?.GetMethod("SpendFocus", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(Pawn), typeof(float) }, null);
        }

        private static float ChakraAvailable(Pawn pawn)
        {
            ResolveChakra();
            return chakraAvailable == null ? 0f : (float)chakraAvailable.Invoke(null, new object[] { pawn });
        }

        private static bool ChakraEnabled()
        {
            ResolveChakra();
            return chakraAvailable != null && chakraSpend != null;
        }

        private static float SpendChakra(Pawn pawn, float amount)
        {
            ResolveChakra();
            return chakraSpend == null ? 0f : (float)chakraSpend.Invoke(null, new object[] { pawn, amount });
        }

        internal static HediffComp_OcularPower Comp(Pawn pawn) => pawn?.health?.hediffSet?.hediffs
            .Select(h=>h.TryGetComp<HediffComp_OcularPower>()).FirstOrDefault(c=>c!=null);
        internal static HediffComp_OcularPower PaymentComp(Pawn pawn) =>
            Comp(NinjutsuSystem.Puppets227.ResourceOwner(pawn));
        internal static float CostFor(Pawn pawn, float focus) =>
            focus * NinjutsuSystem.NinjaBloodlines.OcularCostFactor(NinjutsuSystem.Puppets227.ResourceOwner(pawn));
        internal static float Capacity(Pawn pawn)
        {
            IEnumerable<string> defs=pawn.health.hediffSet.hediffs.Select(h=>h.def.defName);
            float research=NinjaResearch156.OcularCapacity(pawn)*NinjutsuSystem.NinjaBloodlines.OcularCapacityFactor(pawn);
            if(defs.Contains("SC_RinneganHediff")||NinjutsuSystem.Puppets227.SixReceiver(pawn))return 400f*research;
            if(defs.Contains("SC_EternalMangekyoHediff"))return 250f*research;
            if(defs.Contains("SC_MangekyoHediff"))return 150f*research;
            if(defs.Contains("SC_TripleTomoeHediff"))return 100f*research;
            if(defs.Contains("SC_DoubleTomoeHediff"))return 80f*research;
            return 60f*research;
        }
        internal static float RecoveryPerDay(Pawn pawn) => (pawn.health.hediffSet.hediffs
            .Any(h=>h.def.defName=="SC_HashiramaCellsHediff")||NinjutsuSystem.NinjaBloodlines.HasHashiramaCompat(pawn) ? 60f : 20f)
            * NinjutsuSystem.NinjaBloodlines.OcularRecoveryFactor(pawn);
        internal static float AvailableFocus(Pawn pawn) => (PaymentComp(pawn)?.Power ?? 0f) / 100f;
        internal static bool CanPay(Pawn pawn,float focus,bool message)
        {
            if(focus<=0f)return true;
            float ocular=CostFor(pawn,focus);
            bool linked=NinjutsuSystem.Puppets227.IsSixPaths(pawn);
            if ((PaymentComp(pawn)?.Power ?? 0f) < ocular * 100f)
            { if(message)Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_BBE1504184EE"),pawn,MessageTypeDefOf.RejectInput,false); return false; }
            if(linked ? !NinjutsuSystem.ChakraUtility.CanPayWithoutOverdraw(pawn, focus*100f) :
                ChakraEnabled() && ChakraAvailable(pawn)+0.0001f<focus)
            { if(message)Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_111AA9F5F8C4", focus*100f),pawn,MessageTypeDefOf.RejectInput,false); return false; }
            return true;
        }
        internal static bool TryPay(Pawn pawn,float focus,bool message)
        {
            if(focus<=0f)return true;
            if(!CanPay(pawn,focus,message))return false;
            float ocular=CostFor(pawn,focus);
            if(NinjutsuSystem.Puppets227.IsSixPaths(pawn))
            {
                if(!NinjutsuSystem.ChakraUtility.TrySpend(pawn,focus*100f))return false;
                PaymentComp(pawn).Spend(ocular*100f);
                return true;
            }
            if(ChakraEnabled()) SpendChakra(pawn,focus);
            PaymentComp(pawn)?.Spend(ocular * 100f);
            return true;
        }

        internal static bool TryPayWoodRelease(Pawn pawn, float focus, float entropy = 0f)
        {
            if (NinjutsuSystem.Puppets227.IsSixPaths(pawn)) return false;
            Pawn_PsychicEntropyTracker tracker = pawn?.psychicEntropy;
            float ocular = CostFor(pawn, focus);
            if (AvailableFocus(pawn) + Mathf.Max(0f, tracker?.CurrentPsyfocus ?? 0f) + .0001f < ocular ||
                ChakraEnabled() && ChakraAvailable(pawn) + .0001f < focus ||
                entropy > 0f && (tracker == null || tracker.WouldOverflowEntropy(entropy)))
                return false;
            if (ChakraEnabled()) SpendChakra(pawn, focus);
            float used = PaymentComp(pawn)?.Spend(ocular * 100f) ?? 0f;
            float remaining = Mathf.Max(0f, ocular - used / 100f);
            if (remaining > 0f) tracker?.OffsetPsyfocusDirectly(-remaining);
            if (entropy > 0f) tracker.TryAddEntropy(entropy, pawn, false, false);
            return true;
        }
        internal static void Ensure(Pawn pawn)
        {
            if(pawn?.health?.hediffSet==null)return;
            bool hasEye=NinjutsuSystem.Puppets227.SixReceiver(pawn)||pawn.health.hediffSet.hediffs.Any(h=>h.def.defName.StartsWith("SC_") &&
                (h.def.defName.Contains("Tomoe")||h.def.defName.Contains("Mangekyo")||h.def.defName.Contains("Rinnegan")));
            Hediff existing=pawn.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("SC_OcularPowerReserve"));
            if(hasEye&&existing==null)pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_OcularPowerReserve"));
            else if(!hasEye&&existing!=null)pawn.health.RemoveHediff(existing);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    internal static class OcularPowerGizmoPatch
    {
        private static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            HediffComp_OcularPower comp=OcularPowerUtility.PaymentComp(__instance);
            if(comp!=null)__result=__result.Concat(new Gizmo[]{new Gizmo_OcularPower(comp)});
        }
    }

    [StaticConstructorOnStartup]
    public class Gizmo_OcularPower : Gizmo
    {
        private readonly HediffComp_OcularPower comp;
        private static readonly Texture2D Full=SolidColorMaterials.NewSolidColorTexture(new Color(.65f,.08f,.14f));
        private static readonly Texture2D Empty=SolidColorMaterials.NewSolidColorTexture(new Color(.12f,.04f,.08f));
        public Gizmo_OcularPower(HediffComp_OcularPower value){comp=value;Order=-99f;}
        public override float GetWidth(float maxWidth)=>150f;
        public override GizmoResult GizmoOnGUI(Vector2 topLeft,float maxWidth,GizmoRenderParms parms)
        {
            if(comp?.parent?.pawn?.health == null) return new GizmoResult(GizmoState.Clear);
            GameFont oldFont=Text.Font; TextAnchor oldAnchor=Text.Anchor;
            try {
                Rect outer=new Rect(topLeft.x,topLeft.y,GetWidth(maxWidth),75f); Widgets.DrawWindowBackground(outer);
                Rect inner=outer.ContractedBy(7f); Text.Anchor=TextAnchor.UpperLeft; Text.Font=GameFont.Tiny;
                Widgets.Label(new Rect(inner.x,inner.y,inner.width,24f),NinjutsuSystem.NinjaLocalization.T("NAR_81B19F5BA9B1"));
                Rect bar=new Rect(inner.x,inner.y+29f,inner.width,27f);
                Widgets.FillableBar(bar,comp.Power/Mathf.Max(1f,comp.Maximum),Full,Empty,false);
                Text.Anchor=TextAnchor.MiddleCenter; Text.Font=GameFont.Small; Widgets.Label(bar,$"{comp.Power:0}/{comp.Maximum:0}");
                NinjutsuSystem.NinjaTooltip167.Region(outer,comp.CompTipStringExtra);
                return new GizmoResult(GizmoState.Clear);
            } finally { Text.Font=oldFont; Text.Anchor=oldAnchor; }
        }
    }
    public class SharinganSettings : ModSettings
    {
        internal const int DefaultIzanagiAwakeningPercent = 25;
        internal const int DefaultIzanagiActivationPercent = 100;
        public int izanagiAwakeningPercent = DefaultIzanagiAwakeningPercent;
        public int izanagiActivationPercent = DefaultIzanagiActivationPercent;
        public float rareRaiderChance = 0.0015f;
        public float susanooShieldMultiplier = 1f;
        public float susanooDamageMultiplier = 1f;
        public float hashiramaHealing = 1.5f;
        public int mangekyoStrainLimit = 40;
        public bool enableRareRaiders = true;
        public bool enableAutomaticRinnegan = true;
        public bool enableKillEvolution = false;
        public bool drawHumanEyeOverlays = true;

        public override void ExposeData()
        {
            Scribe_Values.Look(ref izanagiAwakeningPercent, "izanagiAwakeningPercent", DefaultIzanagiAwakeningPercent);
            Scribe_Values.Look(ref izanagiActivationPercent, "izanagiActivationPercent", DefaultIzanagiActivationPercent);
            izanagiAwakeningPercent = Mathf.Clamp(izanagiAwakeningPercent, 0, 100);
            izanagiActivationPercent = Mathf.Clamp(izanagiActivationPercent, 0, 100);
            Scribe_Values.Look(ref rareRaiderChance, "rareRaiderChance", 0.0015f);
            Scribe_Values.Look(ref susanooShieldMultiplier, "susanooShieldMultiplier", 1f);
            Scribe_Values.Look(ref susanooDamageMultiplier, "susanooDamageMultiplier", 1f);
            Scribe_Values.Look(ref hashiramaHealing, "hashiramaHealing", 1.5f);
            Scribe_Values.Look(ref mangekyoStrainLimit, "mangekyoStrainLimit189", 40);
            mangekyoStrainLimit = Mathf.Clamp(mangekyoStrainLimit, 10, 100);
            Scribe_Values.Look(ref enableRareRaiders, "enableRareRaiders", true);
            Scribe_Values.Look(ref enableAutomaticRinnegan, "enableAutomaticRinnegan", true);
            Scribe_Values.Look(ref enableKillEvolution, "enableKillEvolution", false);
            Scribe_Values.Look(ref drawHumanEyeOverlays, "drawHumanEyeOverlays", true);
        }
    }

    public class SharinganModEntry : Mod
    {
        public static SharinganSettings Settings;
        public SharinganModEntry(ModContentPack content) : base(content) {
            NinjaTrainerRules.InstallEarly();
            Settings = GetSettings<SharinganSettings>();
            RestoreLegacySettings(content);
            NinjutsuSystem.NinjutsuMod.DrawOcularSettings = DrawSettings;
            NinjutsuSystem.NinjutsuMod.SaveOcularSettings = WriteSettings;
            NinjutsuSystem.NinjutsuMod.ResetOcularSettings = () => {
                var defaults=new SharinganSettings();
                Settings.rareRaiderChance=defaults.rareRaiderChance;Settings.susanooShieldMultiplier=defaults.susanooShieldMultiplier;
                Settings.susanooDamageMultiplier=defaults.susanooDamageMultiplier;Settings.hashiramaHealing=defaults.hashiramaHealing;
                Settings.enableRareRaiders=defaults.enableRareRaiders;Settings.enableAutomaticRinnegan=defaults.enableAutomaticRinnegan;Settings.enableKillEvolution=defaults.enableKillEvolution;
                Settings.drawHumanEyeOverlays=defaults.drawHumanEyeOverlays;
                Settings.mangekyoStrainLimit=defaults.mangekyoStrainLimit;
                Settings.izanagiAwakeningPercent=defaults.izanagiAwakeningPercent;
                Settings.izanagiActivationPercent=defaults.izanagiActivationPercent;
                RefreshEyeGraphics();
            };
        }
        public override string SettingsCategory() => "";
        private void RestoreLegacySettings(ModContentPack content)
        {
            string current = Path.Combine(GenFilePaths.ConfigFolderPath, GenText.SanitizeFilename($"Mod_{content.FolderName}_{GetType().Name}.xml"));
            string legacy = Path.Combine(GenFilePaths.ConfigFolderPath, GenText.SanitizeFilename($"Mod_SharinganCybernetics_{GetType().Name}.xml"));
            if (current == legacy || !File.Exists(legacy)) return;
            try
            {
                if (!File.Exists(current))
                {
                    var previous = LoadedModManager.ReadModSettings<SharinganSettings>("SharinganCybernetics", GetType().Name);
                    foreach (FieldInfo field in typeof(SharinganSettings).GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                        field.SetValue(Settings, field.GetValue(previous));
                }
                else
                {
                    var active = new XmlDocument(); active.Load(current);
                    if (active.SelectSingleNode("/SettingsBlock/ModSettings/drawHumanEyeOverlays") != null) return;
                    var old = new XmlDocument(); old.Load(legacy);
                    if (bool.TryParse(old.SelectSingleNode("/SettingsBlock/ModSettings/drawHumanEyeOverlays")?.InnerText, out bool value))
                        Settings.drawHumanEyeOverlays = value;
                }
            }
            catch (Exception error) { Log.Warning("[Sharingan] Could not restore legacy visual settings: " + error.Message); }
        }
        public override void DoSettingsWindowContents(Rect rect)
        {
            Listing_Standard list = new Listing_Standard(); list.Begin(rect); DrawSettings(list); list.End();
        }
        private static void DrawSettings(Listing_Standard list)
        {
            NinjutsuSystem.NinjutsuMod.SettingSection(list, "NUI_EyesAppearance");
            bool previous = Settings.drawHumanEyeOverlays;
            list.CheckboxLabeled(NinjutsuSystem.NinjaLocalization.T("NUI_EyeOverlay"), ref Settings.drawHumanEyeOverlays,
                NinjutsuSystem.NinjaLocalization.T("NUI_EyeOverlayHelp"));
            if (previous != Settings.drawHumanEyeOverlays) RefreshEyeGraphics();
            list.GapLine();
            NinjutsuSystem.NinjutsuMod.SettingSection(list, "NUI_RareEnemyNinjas");
            list.CheckboxLabeled(NinjutsuSystem.NinjaLocalization.T("NAR_EE7FDB004CB6"), ref Settings.enableRareRaiders,
                NinjutsuSystem.NinjaLocalization.T("NAR_CAB19E119156"));
            list.Label(NinjutsuSystem.NinjaLocalization.T("NAR_2B83A03F478F", Settings.rareRaiderChance * 100f));
            Settings.rareRaiderChance = list.Slider(Settings.rareRaiderChance, 0f, 0.01f);
            list.GapLine();
            NinjutsuSystem.NinjutsuMod.SettingSection(list, "NUI_EyeEvolution");
            list.CheckboxLabeled(NinjutsuSystem.NinjaLocalization.T("NAR_A74F2F11001B"), ref Settings.enableAutomaticRinnegan);
            list.CheckboxLabeled(NinjutsuSystem.NinjaLocalization.T("SC_SettingsKillEvolution"), ref Settings.enableKillEvolution,
                NinjutsuSystem.NinjaLocalization.T("SC_SettingsKillEvolutionTip"));
            list.Label(NinjutsuSystem.NinjaLocalization.T("NE214_EvolutionSettings"));
            list.Label("NS_IzanagiAwakeningSetting".Translate(Settings.izanagiAwakeningPercent), tooltip: "NS_IzanagiAwakeningSettingTip".Translate());
            Settings.izanagiAwakeningPercent = Mathf.RoundToInt(list.Slider(Settings.izanagiAwakeningPercent, 0f, 100f));
            list.Label("NS_IzanagiActivationSetting".Translate(Settings.izanagiActivationPercent), tooltip: "NS_IzanagiActivationSettingTip".Translate());
            Settings.izanagiActivationPercent = Mathf.RoundToInt(list.Slider(Settings.izanagiActivationPercent, 0f, 100f));
            list.Label(NinjutsuSystem.NinjaLocalization.T("SC_MangekyoLimit189", Settings.mangekyoStrainLimit));
            Settings.mangekyoStrainLimit = Mathf.RoundToInt(list.Slider(Settings.mangekyoStrainLimit, 10f, 100f));
            list.GapLine();
            NinjutsuSystem.NinjutsuMod.SettingSection(list, "NUI_EyeImplants");
            list.Label(NinjutsuSystem.NinjaLocalization.T("NAR_F1FE66F7F7BB", Settings.hashiramaHealing));
            Settings.hashiramaHealing = list.Slider(Settings.hashiramaHealing, 0.25f, 5f);
            list.Label(NinjutsuSystem.NinjaLocalization.T("NAR_3AD167608E07", Settings.susanooShieldMultiplier));
            Settings.susanooShieldMultiplier = list.Slider(Settings.susanooShieldMultiplier, 0.25f, 3f);
            list.Label(NinjutsuSystem.NinjaLocalization.T("NS_SusanooAttackStages"));
        }
        private static void RefreshEyeGraphics()
        {
            if (Find.Maps == null) return;
            foreach (Pawn pawn in Find.Maps.SelectMany(m => m.mapPawns.AllPawnsSpawned))
            { pawn.Drawer?.renderer?.SetAllGraphicsDirty(); PortraitsCache.SetDirty(pawn); }
        }
    }

    public class CompProperties_RinneganData : CompProperties
    { public CompProperties_RinneganData() => compClass = typeof(CompRinneganData); }

    public class CompRinneganData : ThingComp
    {
        private Pawn originPawn; private string sourcePartLabel; private bool amenote;
        private int eternalAwakenTick = -1;
        private List<int> techniques = new List<int>();
        public Pawn OriginPawn => originPawn; public string SourcePartLabel => sourcePartLabel;
        public bool HasAmenotejikara => amenote;
        internal int EternalAwakenTick => eternalAwakenTick;
        public IEnumerable<MangekyoTechnique> Techniques => techniques.Select(x => (MangekyoTechnique)x);
        public void Set(Pawn origin, string part, bool hasAmenote, IEnumerable<MangekyoTechnique> values)
        { originPawn = origin; sourcePartLabel = part; amenote = hasAmenote; techniques = values.Select(x => (int)x).Distinct().ToList(); }
        internal void Capture(HediffComp_Rinnegan eye, Pawn holder)
        {
            Set(eye.OriginPawn ?? holder, eye.OriginPartLabel, eye.HasAmenotejikara, eye.InheritedTechniques);
            eternalAwakenTick = eye.EternalAwakenTick;
        }
        public override string CompInspectStringExtra() => RinneganDataUtility.Describe(originPawn, sourcePartLabel, amenote, Techniques);
        public override void PostExposeData()
        { base.PostExposeData(); Scribe_References.Look(ref originPawn, "rinneganItemOrigin"); Scribe_Values.Look(ref sourcePartLabel, "rinneganItemPart"); Scribe_Values.Look(ref amenote, "rinneganItemAmenote"); Scribe_Collections.Look(ref techniques, "rinneganItemTechniques", LookMode.Value); Scribe_Values.Look(ref eternalAwakenTick, "rinneganItemAwakenTick", -1); techniques ??= new List<int>(); }
    }

    internal static class RinneganDataUtility
    {
        internal static string Describe(Pawn origin, string part, bool amenote, IEnumerable<MangekyoTechnique> techniques)
        {
            string arts = string.Join("、", techniques.Select(MangekyoTechniqueUtility.Label));
            if (string.IsNullOrEmpty(arts)) arts = NinjutsuSystem.NinjaLocalization.T("NAR_7F7A824AEFCA");
            return NinjutsuSystem.NinjaLocalization.T("NAR_D5DAF0F95BF7", origin?.LabelShort ?? NinjutsuSystem.NinjaLocalization.T("NAR_9C170E63449F"), part ?? NinjutsuSystem.NinjaLocalization.T("NAR_4D8C1C5B4283"), arts) + (amenote ? NinjutsuSystem.NinjaLocalization.T("NAR_1C245D1D06C5") : "");
        }
    }

    public class Recipe_InstallRinneganEye : Recipe_InstallArtificialBodyPart
    {
        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            CompRinneganData data=ingredients.Select(x=>x.TryGetComp<CompRinneganData>()).FirstOrDefault(x=>x!=null);
            if (data!=null && !string.IsNullOrEmpty(data.SourcePartLabel) && data.SourcePartLabel!=part.Label)
            { Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_581ED156A94B", data.SourcePartLabel),pawn,MessageTypeDefOf.RejectInput,false); return; }
            Hediff previous = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == recipe.addsHediff && h.Part == part);
            base.ApplyOnPawn(pawn,part,billDoer,ingredients,bill);
            Hediff installed = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.def == recipe.addsHediff && h.Part == part);
            if (installed != previous)
                installed?.TryGetComp<HediffComp_Rinnegan>()?.InitializeFrom(data);
            SharinganAbilityUtility.Sync(pawn);
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new Type[]{typeof(PawnGenerationRequest)})]
    internal static class RareSharinganRaiderPatch
    {
        private static void Postfix(Pawn __result)
        {
            Pawn p=__result; SharinganSettings s=SharinganModEntry.Settings;
            // World generation may not have created the player faction yet. This getter is nullable and does not log.
            Faction player=Current.Game?.World?.factionManager?.OfPlayer;
            if (p?.RaceProps?.Humanlike!=true || s?.enableRareRaiders!=true || p.Faction==null || player==null || p.Faction==player || !p.Faction.HostileTo(player) || !Rand.Chance(s.rareRaiderChance) || p.health.hediffSet.hediffs.Any(h=>h.def.defName.StartsWith("SC_")&&h.def.defName.Contains("Eye"))) return;
            List<BodyPartRecord> eyes=p.RaceProps.body.AllParts.Where(SharinganUtility.IsSightPart).Take(2).ToList(); if(eyes.Count==0)return;
            string def=Rand.Chance(0.08f)?"SC_MangekyoHediff":Rand.Chance(0.55f)?"SC_TripleTomoeHediff":"SC_DoubleTomoeHediff";
            HediffDef hd=DefDatabase<HediffDef>.GetNamedSilentFail(def); if(hd==null)return;
            int count=Rand.Chance(0.35f)?Math.Min(2,eyes.Count):1; for(int i=0;i<count;i++)p.health.AddHediff(hd,eyes[i]);
            SharinganAbilityUtility.Sync(p);
        }
    }
}
