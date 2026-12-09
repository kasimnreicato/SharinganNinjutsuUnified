using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    public sealed class VfxSettings
    {
        public VfxQuality quality;
        public readonly bool fireFlow,waterFlow,windFlow,fireWaterInteraction;
        internal VfxSettings(bool active,VfxQuality quality){fireFlow=waterFlow=windFlow=fireWaterInteraction=active;this.quality=quality;}
    }
    public static class VfxMod
    {
        public static VfxSettings Settings{get;private set;}=new VfxSettings(false,VfxQuality.Medium);
        public static bool ActiveAtStartup{get;private set;}
        public static bool PendingRestart=>NinjutsuMod.Settings!=null&&NinjutsuMod.Settings.newNinjutsuVisuals215!=ActiveAtStartup;
        internal static bool Testing=>NinjutsuSystem.NinjaLaunchArguments216.Passed("windflowtest")||NinjutsuSystem.NinjaLaunchArguments216.Passed("windsteamtest")||NinjutsuSystem.NinjaLaunchArguments216.Passed("flowfiretest")||NinjutsuSystem.NinjaLaunchArguments216.Passed("flowwatertest")||NinjutsuSystem.NinjaLaunchArguments216.Passed("vfxintegrationtest");
        static bool initialized;
        internal static readonly string[] PatchIds={"codex.ninjavfx.flow.test","codex.ninjavfx.water","codex.ninjavfx.water.pressure","codex.ninjavfx.wind","codex.ninjavfx.elemental.flow"};
        internal static void Initialize(NinjutsuSettings configured)
        {
            if(initialized)return;initialized=true;
            ActiveAtStartup=configured.newNinjutsuVisuals215;
            Settings=new VfxSettings(ActiveAtStartup,(VfxQuality)Mathf.Clamp(configured.newNinjutsuVisualQuality215,0,2));
            if(!ActiveAtStartup){Log.Message("[NinjutsuVisuals215] OFF at startup; original ninjutsu effects active; changes require restart.");return;}
            try
            {
                FlowBridge.Install();WaterBridge.Install();FluidWaterPressure.Install();WindBridge.Install();ElementalFlowMap.Install();
                Log.Message("[NinjutsuVisuals215] ON at startup; built into NinjutsuSystem; changes require restart.");
            }
            catch(Exception e)
            {
                foreach(var method in Harmony.GetAllPatchedMethods().ToArray())foreach(string id in PatchIds)new Harmony(id).Unpatch(method,HarmonyPatchType.All,id);
                ActiveAtStartup=false;Settings=new VfxSettings(false,Settings.quality);
                Log.Error("[NinjutsuVisuals215] New effects could not initialize; original effects restored: "+e);
            }
        }
        internal static void DrawSettings(Listing_Standard listing)
        {
            bool zh=NinjaUpdates194.Zh;
            listing.CheckboxLabeled(zh?"忍术新视觉特效开关":"New ninjutsu visual effects toggle",ref NinjutsuMod.Settings.newNinjutsuVisuals215,
                zh?"火、水、风遁流体、雷遁电弧与土遁破土特效。修改后重启游戏生效。":"Fire, water and wind fluids, lightning arcs and earth effects. Restart the game to apply changes.");
            if(PendingRestart){Color before=GUI.color;GUI.color=new Color(1f,.8f,.3f);listing.Label(zh?"重启生效":"Restart required");GUI.color=before;}
            if(NinjutsuMod.Settings.newNinjutsuVisuals215&&listing.ButtonText((zh?"动画质量：":"Animation quality: ")+VisualQuality.Name((VfxQuality)NinjutsuMod.Settings.newNinjutsuVisualQuality215)))QualityMenu();
        }
        public static void QualityMenu()
        {
            var choices=new List<FloatMenuOption>();foreach(VfxQuality quality in Enum.GetValues(typeof(VfxQuality))){var value=quality;choices.Add(new FloatMenuOption(VisualQuality.Name(quality),()=>ApplyQuality(value)));}Find.WindowStack.Add(new FloatMenu(choices));
        }
        internal static void ApplyQuality(VfxQuality value)
        {
            QualityBenchmarkFixture.CancelForManual();NinjutsuMod.Settings.newNinjutsuVisualQuality215=(int)value;Settings.quality=value;NinjutsuMod.Instance?.WriteSettings();
            var map=Find.CurrentMap;(global::NinjutsuSystem.NinjaMapComponents225.Get<FlowMap>(map))?.RefreshVisuals();(global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(map))?.RefreshVisuals();(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(map))?.RefreshVisuals();(global::NinjutsuSystem.NinjaMapComponents225.Get<ElementalFlowMap>(map))?.RefreshVisuals();
        }
    }
}
