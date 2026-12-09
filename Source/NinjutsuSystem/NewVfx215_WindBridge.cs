using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    internal static class WindBridge
    {
        internal static bool Enabled=>VfxMod.Settings?.windFlow==true;
        static WindCast rasenContext;
        static readonly FieldInfo pressureIndex=AccessTools.Field(typeof(MapComponent_ElementalPressure),"index"),rasenOwner=AccessTools.Field(typeof(RasenshurikenField),"launcher"),rasenAge=AccessTools.Field(typeof(RasenshurikenField),"age");
        internal static float NativeFireStrength(Map map,IntVec3 cell,float size)
        {
            var records=pressureIndex?.GetValue((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map))) as Dictionary<IntVec3,ElementalPressureRecord>;
            if(records!=null&&records.TryGetValue(cell,out var r)&&r.nature==ChakraNature.Fire&&r.expires>Find.TickManager.TicksGame)return Math.Max(1,r.strength)*Math.Max(.2f,size);
            return Math.Max(1,size*40);
        }
        internal static void Install()
        {
            var h=new Harmony("codex.ninjavfx.wind");
            Hook(h,typeof(MapComponent_NinjutsuEffects),"StartWindWave",new[]{typeof(Pawn),typeof(IntVec3)},nameof(Blast));
            Hook(h,typeof(FireWindArts),"Cast",new[]{typeof(Pawn),typeof(string),typeof(LocalTargetInfo)},nameof(Cast));
            h.Patch(Required(typeof(RasenshurikenField),"SetLauncher",new[]{typeof(Pawn)}),postfix:new HarmonyMethod(typeof(WindBridge),nameof(Rasen)));
            h.Patch(Required(typeof(RasenshurikenField),"Tick",Type.EmptyTypes),prefix:new HarmonyMethod(typeof(WindBridge),nameof(RasenPre)),finalizer:new HarmonyMethod(typeof(WindBridge),nameof(RasenFinally)));
            Hook(h,typeof(ElementalPressure),"Wind",new[]{typeof(Pawn),typeof(IntVec3),typeof(Map)},nameof(LegacyWind));
            foreach(var sig in new[]{new[]{typeof(Thing),typeof(DamageInfo),typeof(ChakraNature),typeof(int)},new[]{typeof(Thing),typeof(DamageInfo),typeof(ChakraNature),typeof(int),typeof(bool)}})h.Patch(Required(typeof(NatureCombat),"Hit",sig),prefix:new HarmonyMethod(typeof(WindBridge),nameof(RasenDamage)));
            h.Patch(Required(typeof(NatureCombat),"Hit",new[]{typeof(Thing),typeof(DamageInfo),typeof(ChakraNature),typeof(int),typeof(bool)}),prefix:new HarmonyMethod(typeof(WindBridge),nameof(RasenControl)));
            h.Patch(Required(typeof(Pawn),"GetGizmos",Type.EmptyTypes),postfix:new HarmonyMethod(typeof(WindBridge),nameof(Gizmos)));
            Log.Message("[WindFlow] 2.0.215 ready: 4 remote wind payloads; strength-based fire/water contact; sustained inward Rasenshuriken pressure. Exact patch signatures verified.");
        }
        static MethodInfo Required(Type t,string name,Type[] signature)=>AccessTools.DeclaredMethod(t,name,signature)??throw new MissingMethodException(t.FullName,name);
        static void Hook(Harmony h,Type t,string name,Type[] signature,string prefix)=>h.Patch(Required(t,name,signature),prefix:new HarmonyMethod(typeof(WindBridge),prefix));
        static bool Start(Pawn caster,string id,IntVec3 cell){if(!Enabled||caster?.Spawned!=true||!cell.InBounds(caster.Map))return true;(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(caster.Map)).Begin(caster,id,cell.ToVector3Shifted(),NinjutsuCastLevel.Level(caster,id));return false;}
        static bool Blast(Pawn caster,IntVec3 target)=>Start(caster,"NS_WindBreakthrough",target);
        static bool Cast(Pawn caster,string ability,LocalTargetInfo target)=>!WindFlowMap.Kind(ability,out _)||Start(caster,ability,target.Cell);
        static void Rasen(RasenshurikenField __instance,Pawn pawn){if(Enabled&&__instance.Spawned)(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(__instance.Map)).Burst(pawn,__instance);}
        static void RasenPre(RasenshurikenField __instance,out WindCast __state)
        {
            __state=rasenContext;rasenContext=null;if(!Enabled||!__instance.Spawned)return;var map=(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(__instance.Map));var c=map.FindAttached(__instance);
            if(c==null){map.Burst(rasenOwner?.GetValue(__instance) as Pawn,__instance);c=map.FindAttached(__instance);if(c!=null&&rasenAge?.GetValue(__instance) is int age)c.scene.time=Math.Min(5,age/60f);}
            rasenContext=c;
        }
        static Exception RasenFinally(Exception __exception,WindCast __state){rasenContext=__state;return __exception;}
        static bool LegacyWind(Pawn caster,IntVec3 cell,Map map,ref bool __result){if(!Enabled)return true;__result=rasenContext!=null?rasenContext.At(cell)>.02f:(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(map))?.ContestPoint(caster,cell)==true;return false;}
        static bool RasenDamage(Thing __0,ref bool __result){if(rasenContext==null||__0==null||rasenContext.At(__0.Position)>.02f)return true;__result=false;return false;}
        // The native burst pulls toward its center after a successful hit.
        // Disable the generic elemental-advantage push during that hit, so
        // it cannot push a target away before the inward pull is applied.
        static void RasenControl(ref bool __4){if(rasenContext!=null)__4=false;}
        static IEnumerable<Gizmo> Append(Pawn pawn,IEnumerable<Gizmo> old){foreach(var g in old)yield return g;if(VfxMod.Testing&&pawn?.Spawned==true&&pawn.IsColonistPlayerControlled)yield return new Command_Action{defaultLabel="风遁试验台",defaultDesc="大突破、风刃、真空玉、真空大玉和螺旋手里剑持续向心风压。",icon=BaseContent.WhiteTex,action=()=>Find.WindowStack.Add(new WindFlowWindow(pawn))};}
        static void Gizmos(Pawn __instance,ref IEnumerable<Gizmo> __result)=>__result=Append(__instance,__result);
    }
    public sealed class WindFlowWindow:Window
    {
        readonly Pawn pawn;int selected,level=3;public override Vector2 InitialSize=>new Vector2(490,470);
        public WindFlowWindow(Pawn pawn){this.pawn=pawn;doCloseX=true;draggable=true;forcePause=false;absorbInputAroundWindow=false;}
        public override void DoWindowContents(Rect rect)
        {
            var l=new Listing_Standard();l.Begin(rect);l.Label("风遁流体试验台 2.0.215");if(l.ButtonText("动画质量："+VisualQuality.Name(VfxMod.Settings.quality)))VfxMod.QualityMenu();
            for(int i=0;i<WindFlowMap.Names.Length;i++)if(l.RadioButton(WindFlowMap.Names[i],selected==i))selected=i;
            if(l.ButtonText("忍术等级："+level+"（点击切换）"))level=level%5+1;
            if(l.ButtonText("选择落点 · 无伤害试播"))Select(true);if(l.ButtonText("使用实际忍术"))Select(false);
            if(l.ButtonText("螺旋手里剑风压 · 无伤害试播"))Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=true},t=>{if(pawn?.Spawned==true)(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(pawn.Map)).DemoBurst(pawn,t.Cell.ToVector3Shifted(),level);});
            if(l.ButtonText("清除本地图风遁特效"))(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(pawn?.Map))?.ClearAll();
            l.Label("强风吹灭火、推开水；弱风被对方压制。三档仅调整显示细节。");l.End();
        }
        void Select(bool demo){if(pawn?.Spawned!=true)return;string id=WindFlowMap.Abilities[selected];Close();Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=true,canTargetBuildings=true,canTargetPawns=true},t=>{if(!t.Cell.InBounds(pawn.Map))return;if(demo)(global::NinjutsuSystem.NinjaMapComponents225.Get<WindFlowMap>(pawn.Map)).Begin(pawn,id,t.Cell.ToVector3Shifted(),level,true);else{var a=pawn.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(id));if(a==null){Messages.Message("该角色尚未学会此忍术。",MessageTypeDefOf.RejectInput,false);return;}(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Verse.Current.Game)).Set(pawn,id,level);a.QueueCastingJob(t,t);}});}
    }
}

