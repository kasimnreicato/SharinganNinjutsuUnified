using System;
using System.Collections;
using System.Linq;
using System.IO;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    public sealed class IntegrationFixture215:MapComponent, NinjutsuSystem.INinjaMapTickDiagnostic
    {
        bool done;int passed;internal static bool Completed{get;private set;}
        public IntegrationFixture215(Map map):base(map){}
        public override void MapComponentTick()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("vfxintegrationtest")||!GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/wind-flow-qa",StringComparison.OrdinalIgnoreCase))return;
            done=true;bool boot=VfxMod.ActiveAtStartup;
            try
            {
                Check(boot==NinjutsuMod.Settings.newNinjutsuVisuals215,"startup snapshot matches persisted setting");
                Check(typeof(VfxMod).Assembly==typeof(NinjutsuMod).Assembly,"effects compiled into main NinjutsuSystem assembly");
                Check(!AppDomain.CurrentDomain.GetAssemblies().Any(a=>a.GetName().Name=="NinjaVfx"),"no standalone NinjaVfx assembly loaded");
                Check(!LoadedModManager.RunningModsListForReading.Any(m=>m.PackageId.Equals("codex.ninjavfx.prototype",StringComparison.OrdinalIgnoreCase)),"no standalone prototype required");
                var method=AccessTools.DeclaredMethod(typeof(MapComponent_NinjutsuEffects),"StartGreatFireball");
                var patches=Harmony.GetPatchInfo(method);
                bool installed=patches!=null&&patches.Prefixes.Any(p=>VfxMod.PatchIds.Contains(p.owner));
                Check(installed==boot,"replacement hooks follow startup switch");
                NinjutsuMod.Settings.newNinjutsuVisuals215=!boot;
                Check(VfxMod.PendingRestart&&VfxMod.ActiveAtStartup==boot,"toggle shows restart pending without changing live effects");
                Pawn caster=PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist,Faction.OfPlayer);
                IntVec3 at=map.Center,target=at+new IntVec3(12,0,0);GenSpawn.Spawn(caster,at,map);caster.drafter.Drafted=true;
                var native=map.GetComponent<MapComponent_NinjutsuEffects>();
                var waves=(IList)AccessTools.Field(typeof(MapComponent_NinjutsuEffects),"windWaves").GetValue(native);
                var shots=(IList)AccessTools.Field(typeof(MapComponent_NinjutsuEffects),"scheduledShots").GetValue(native);
                int waveBefore=waves.Count,shotsBefore=shots.Count,projectiles=map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("NS_GreatFireballProjectile")).Count;
                native.StartGreatFireball(caster,target);native.StartWindWave(caster,target);native.StartWaterBullets(caster,target);
                if(boot)
                {
                    Check(map.GetComponent<FlowMap>().ActiveCount==1&&map.GetComponent<WindFlowMap>().ActiveCount==1&&map.GetComponent<WaterFlowMap>().ActiveCount==1,"ON keeps new fire/water/wind after checkbox disabled pending restart");
                    Check(waves.Count==waveBefore&&shots.Count==shotsBefore&&map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("NS_GreatFireballProjectile")).Count==projectiles,"ON avoids duplicate native payloads");
                }
                else
                {
                    Check(map.GetComponent<FlowMap>().ActiveCount==0&&map.GetComponent<WindFlowMap>().ActiveCount==0&&map.GetComponent<WaterFlowMap>().ActiveCount==0,"OFF does not start new effects after checkbox enabled pending restart");
                    Check(waves.Count==waveBefore+1&&shots.Count>shotsBefore&&map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("NS_GreatFireballProjectile")).Count==projectiles+1,"OFF restores native fire projectile, wind wave and water shots");
                }
                NinjutsuMod.Settings.newNinjutsuVisuals215=boot;Check(!VfxMod.PendingRestart,"reverting checkbox clears restart notice");
                if(NinjutsuSystem.NinjaLaunchArguments216.Passed("vfxpendingview"))NinjutsuMod.Settings.newNinjutsuVisuals215=!boot;
                if(NinjutsuSystem.NinjaLaunchArguments216.Passed("vfxwriteenabled")){NinjutsuMod.Settings.newNinjutsuVisuals215=true;NinjutsuMod.Instance.WriteSettings();}
                Log.Message($"[VfxIntegrationQA] COMPLETE startup={(boot?"ON":"OFF")}; pending={VfxMod.PendingRestart}; {passed} checks passed.");
                File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath,"integration-"+(boot?"on":"off")+".txt"),"PASS startup="+boot+" pending="+VfxMod.PendingRestart);
                Completed=true;if(!NinjutsuSystem.NinjaLaunchArguments216.Passed("windflowtest"))Find.TickManager.Pause();Find.Selector.ClearSelection();Find.Selector.Select(caster);CameraJumper.TryJump(at,map);
                if(NinjutsuSystem.NinjaLaunchArguments216.Passed("vfxpendingview"))Find.WindowStack.Add(new Dialog_ModSettings(NinjutsuMod.Instance));
            }
            catch(Exception e){NinjutsuMod.Settings.newNinjutsuVisuals215=boot;Find.TickManager.Pause();Log.Error("[VfxIntegrationQA] FAILED "+e);}
        }
        void Check(bool value,string label){if(!value)throw new Exception(label);passed++;Log.Message("[VfxIntegrationQA] PASS "+label);}
    }
}
