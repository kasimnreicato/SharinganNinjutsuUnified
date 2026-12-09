using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    internal static class ElementalLootProtection
    {
        internal static bool IsLoot(Thing thing)
        {
            if(thing is Corpse)return !NinjutsuBalance.S.allowCorpseDestruction;
            if(NinjutsuDestruction.IsEquipment(thing))return !NinjutsuBalance.S.allowEquipmentDestruction;
            // Keep the existing protection for unrelated ground resources.
            return thing?.Spawned==true&&thing.def.category==ThingCategory.Item;
        }

        internal static bool IsElementalWeapon(ThingDef def)
        {
            var id = def?.defName;
            const string suffix = "Projectile";
            return !string.IsNullOrEmpty(id) && (NatureUtility.TryNatureOf(id, out _) ||
                (id.EndsWith(suffix, StringComparison.Ordinal) &&
                    NatureUtility.TryNatureOf(id.Substring(0, id.Length - suffix.Length), out _)));
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    internal static class ElementalLootDamagePatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Thing __instance, DamageInfo dinfo, ref DamageWorker.DamageResult __result)
        {
            if (!ElementalLootProtection.IsLoot(__instance) ||
                (!ElementalLootProtection.IsElementalWeapon(dinfo.Weapon) &&
                 !(dinfo.Instigator is Explosion explosion &&
                   (ElementalLootProtection.IsElementalWeapon(explosion.projectile) ||
                    ElementalLootProtection.IsElementalWeapon(explosion.weapon))))) return true;
            __result = new DamageWorker.DamageResult();
            return false;
        }
    }

    [HarmonyPatch(typeof(Fire), "DoFireDamage")]
    internal static class ElementalLootFirePatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Fire __instance, Thing __0) =>
            !ElementalLootProtection.IsLoot(__0) || !NinjutsuAsh.Tracked(__instance, __instance.MapHeld);
    }
}