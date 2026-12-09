using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;
namespace SharinganCybernetics
{
    // Physical shell only: never heal actual wounds or grant genjutsu immunity.
    public static class SusanooProtection177
    {
        public static readonly HashSet<string> PhysicalStatuses=new HashSet<string>{"NS_ElementalBurn","NS_ElementalBleeding","NS_ElementalParalysis","NS_CircuitShutdown","NS_EarthPrison","NS_WaterPrison","NS_WaterVortexSlow"};
        public static bool Active(Pawn pawn)=>pawn!=null&&!pawn.Dead&&!pawn.Downed&&SusanooForms.Active(pawn)?.Protecting==true;
        public static void ClearExternalEffects(Pawn pawn)
        {
            if(!Active(pawn))return;
            foreach(var h in pawn.health.hediffSet.hediffs.Where(h=>PhysicalStatuses.Contains(h.def.defName)).ToList())pawn.health.RemoveHediff(h);
            if(pawn.GetAttachment(ThingDefOf.Fire) is Fire fire&&!fire.Destroyed)fire.Destroy(DestroyMode.Vanish);
        }
    }
    [HarmonyPatch(typeof(FiveElementUtility),nameof(FiveElementUtility.AddStatus))]
    public static class SusanooPhysicalStatus177
    {
        public static bool Prefix(Pawn pawn,string defName,ref Hediff __result)
        {if(!SusanooProtection177.Active(pawn)||!SusanooProtection177.PhysicalStatuses.Contains(defName))return true;__result=null;return false;}
    }
    [HarmonyPatch(typeof(NatureCombat),nameof(NatureCombat.Hit),new[]{typeof(Thing),typeof(DamageInfo),typeof(ChakraNature),typeof(int),typeof(bool)})]
    public static class SusanooElementControl177
    {
        public static void Prefix(Thing target,ref bool applyControlEffects,out bool __state)
        {__state=target is Pawn pawn&&SusanooProtection177.Active(pawn);if(__state)applyControlEffects=false;}
        public static void Postfix(bool __state,ref bool __result)
        {if(__state)__result=false;} // No caller-side stun after a shielded elemental impact.
    }
    [HarmonyPatch(typeof(NinjaKnockbackMovement),nameof(NinjaKnockbackMovement.Move))]
    public static class SusanooKnockback177
    {public static bool Prefix(Pawn pawn)=>!SusanooProtection177.Active(pawn);}
    [HarmonyPatch(typeof(FireUtility),nameof(FireUtility.TryAttachFire))]
    public static class SusanooAttachFire177
    {public static bool Prefix(Thing t)=>!(t is Pawn pawn&&SusanooProtection177.Active(pawn));}
    [HarmonyPatch(typeof(FireWindMissile),nameof(FireWindMissile.CarriedThings))]
    public static class SusanooWindCarry177
    {public static void Postfix(ref List<Thing> __result)=>__result=__result.Where(t=>!(t is Pawn pawn&&SusanooProtection177.Active(pawn))).ToList();}
}
