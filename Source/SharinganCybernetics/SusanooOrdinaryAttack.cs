using HarmonyLib;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // Melee uses the active form's native MeleeDamageFactor stat. Apply the same
    // bonus to ordinary weapon projectiles, excluding ability projectiles.
    [HarmonyPatch(typeof(Projectile), "get_DamageAmount")]
    internal static class SusanooOrdinaryRangedAttack
    {
        private static void Postfix(Projectile __instance, ref int __result)
        {
            if (!(__instance.Launcher is Pawn pawn) || __instance.EquipmentDef?.IsWeapon != true ||
                __instance.def.defName.StartsWith("NS_") || __instance.def.defName.StartsWith("SC_") ||
                __instance.EquipmentDef.defName.StartsWith("NS_") || __instance.EquipmentDef.defName.StartsWith("SC_")) return;
            float factor = 1f;
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs)
            {
                int form=SusanooForms.Index(hediff.def.defName);
                if(form>=0)factor=Mathf.Max(factor,SusanooForms.Attacks[form]);
            }
            if (factor > 1f) __result = Mathf.RoundToInt(__result * factor);
        }
    }
}
