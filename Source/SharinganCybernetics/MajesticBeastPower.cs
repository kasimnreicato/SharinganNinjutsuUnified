using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // Derived from the current, valid mode on every use. No permanent stat, reserve or shield edits.
    internal static class MajesticBeastPower
    {
        internal const float DamageMultiplier=2f, IncomingMultiplier=.5f, MoveMultiplier=7f;
        internal static bool Active(Pawn pawn)=>MajesticSusanoo.Active(pawn);
        internal static bool External(Thing victim,DamageInfo info)=>victim!=null&&info.Def!=null&&
            info.Def.harmsHealth&&info.Def.ExternalViolenceFor(victim)&&info.Amount>0&&
            !float.IsNaN(info.Amount)&&!float.IsInfinity(info.Amount);
        internal static DamageInfo Apply(Thing victim,DamageInfo info)
        {
            if(!External(victim,info))return info;
            float factor=1f;
            // Instigator is the host for melee, sword waves, explosions, beast bombs and species attacks.
            // Each native TakeDamage packet is scaled once; no extra area strike is created here.
            if(info.Instigator is Pawn attacker&&attacker!=victim&&Active(attacker))factor*=DamageMultiplier;
            if(victim is Pawn defender&&Active(defender))factor*=IncomingMultiplier;
            if(factor!=1f)info.SetAmount(info.Amount>float.MaxValue/factor?float.MaxValue:info.Amount*factor);
            return info;
        }
    }

    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage),new[]{typeof(DamageInfo)})]
    internal static class MajesticBeastDamagePatch
    {
        // The existing ocular defense prefix spends beast chakra before Susanoo HP.
        // Reduce the packet before that prefix so both pools gain protection without refilling either.
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Thing __instance,ref DamageInfo dinfo)=>dinfo=MajesticBeastPower.Apply(__instance,dinfo);
    }

    [HarmonyPatch(typeof(StatExtension),nameof(StatExtension.GetStatValue),
        new[]{typeof(Thing),typeof(StatDef),typeof(bool),typeof(int)})]
    internal static class MajesticBeastMovePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Thing thing,StatDef stat,ref float __result)
        {
            if(stat==StatDefOf.MoveSpeed&&thing is Pawn pawn&&MajesticBeastPower.Active(pawn))
                __result*=MajesticBeastPower.MoveMultiplier;
        }
    }

    [HarmonyPatch(typeof(MajesticSusanoo),nameof(MajesticSusanoo.Command))]
    internal static class MajesticBeastCommandDescription
    {
        private static void Postfix(Command_Action __result)
        {if(__result!=null)__result.defaultDesc+="\n\n"+NinjaLocalization.T("SC_MajesticPower");}
    }

    [HarmonyPatch(typeof(HediffComp_SusanooShield),nameof(HediffComp_SusanooShield.CompTipStringExtra),MethodType.Getter)]
    internal static class MajesticBeastShieldDescription
    {
        private static void Postfix(HediffComp_SusanooShield __instance,ref string __result)
        {
            if(MajesticBeastPower.Active(__instance.parent?.pawn))
                __result+="\n"+NinjaLocalization.T("SC_MajesticPower");
        }
    }
}