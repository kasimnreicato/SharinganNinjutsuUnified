using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    // The solver replaces the six release payloads together. The enclosing
    // ability still owns learning, charge, chakra payment and cooldown.
    internal static class FlowBridge
    {
        internal static bool Enabled=>VfxMod.Settings!=null&&VfxMod.Settings.fireFlow;
        internal static void Install()
        {
            var harmony=new Harmony("codex.ninjavfx.flow.test");
            Hook(harmony,typeof(MapComponent_NinjutsuEffects),"StartGreatFireball",nameof(Ball));
            Hook(harmony,typeof(MapComponent_NinjutsuEffects),"StartPhoenixFire",nameof(Phoenix));
            Hook(harmony,typeof(MapComponent_NinjutsuEffects),"StartGreatFireAnnihilation",nameof(Sea));
            Hook(harmony,typeof(FireWindArts),"Cast",nameof(FireWind));
            harmony.Patch(AccessTools.Method(typeof(Pawn),"GetGizmos"),postfix:new HarmonyMethod(typeof(FlowBridge),nameof(Gizmos)));
            Log.Message("[FireFlow] flow-owned collision, damage and ignition ready; 5 hooks; legacy six-fire payloads bypassed.");
        }
        static void Hook(Harmony h,Type type,string method,string prefix)
        {
            MethodInfo target=AccessTools.DeclaredMethod(type,method);
            if(target==null)throw new MissingMethodException(type.FullName,method);
            h.Patch(target,prefix:new HarmonyMethod(typeof(FlowBridge),prefix));
        }
        static bool Start(Pawn pawn,string id,IntVec3 target)
        {
            if(!Enabled||pawn?.Spawned!=true||!target.InBounds(pawn.Map))return true;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<FlowMap>(pawn.Map)).Begin(pawn,id,target.ToVector3Shifted(),NinjutsuCastLevel.Level(pawn,id));return false;
        }
        static bool Ball(Pawn caster,IntVec3 target)=>Start(caster,"NS_GreatFireball",target);
        static bool Phoenix(Pawn caster,IntVec3 target)=>Start(caster,"NS_PhoenixFire",target);
        static bool Sea(Pawn caster,IntVec3 target)=>Start(caster,"NS_GreatFireAnnihilation",target);
        static bool FireWind(Pawn caster,string ability,LocalTargetInfo target)
        {return ability!="NS_FlameBullet"&&ability!="NS_FireDragonFlame"&&ability!="NS_GreatFireDestruction"||Start(caster,ability,target.Cell);}
        static IEnumerable<Gizmo> Append(Pawn pawn,IEnumerable<Gizmo> previous)
        {
            foreach(var g in previous)yield return g;
            if(VfxMod.Testing&&pawn?.Spawned==true&&pawn.IsColonistPlayerControlled)yield return new Command_Action{defaultLabel="火遁试验台",defaultDesc="切换六种流体火遁与1至5级大小，选择落点无伤害试播。",icon=BaseContent.WhiteTex,action=()=>Find.WindowStack.Add(new FireFlowWindow(pawn))};
        }
        static void Gizmos(Pawn __instance,ref IEnumerable<Gizmo> __result){__result=Append(__instance,__result);}
    }
}
