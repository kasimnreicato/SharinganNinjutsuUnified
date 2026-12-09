using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    // Optional zero-hard-dependency bridge for Combat Extended melee & thrown ninja weapons.
    public static class NinjaWeaponsCECompat
    {
        internal static readonly Type VerbMeleeCEType = AccessTools.TypeByName("CombatExtended.Verb_MeleeAttackCE");
        internal static readonly Type ProjectileCEType = AccessTools.TypeByName("CombatExtended.ProjectileCE");
        internal static readonly Type BulletCEType = AccessTools.TypeByName("CombatExtended.BulletCE");
        internal static readonly Type ExplosiveCEType = AccessTools.TypeByName("CombatExtended.ProjectileCE_Explosive");
        internal static readonly FieldInfo ProjectileLauncherField = ProjectileCEType == null ? null : AccessTools.Field(ProjectileCEType, "launcher");
        internal static readonly FieldInfo ProjectileEquipmentField = ProjectileCEType == null ? null : AccessTools.Field(ProjectileCEType, "equipmentDef");

        public static bool CEActive => VerbMeleeCEType != null || ProjectileCEType != null;
    }

    [HarmonyPatch]
    internal static class NinjaMeleeCEBridgePatch
    {
        private static MethodBase Target =>
            NinjaWeaponsCECompat.VerbMeleeCEType == null
                ? null
                : AccessTools.DeclaredMethod(NinjaWeaponsCECompat.VerbMeleeCEType, "ApplyMeleeDamageToTarget", new[] { typeof(LocalTargetInfo) });

        private static bool Prepare() => Target != null;
        private static MethodBase TargetMethod() => Target;

        private static void Prefix(Verb __instance, LocalTargetInfo target, out NinjaMeleeScope __state)
        {
            __state = new NinjaMeleeScope(__instance, target);
        }

        private static void Postfix(Verb __instance, LocalTargetInfo target, NinjaMeleeScope __state, DamageWorker.DamageResult __result)
        {
            NinjaEndgameMelee.ApplyMeleeEffects(__state, __result);
            if (__result == null || __result.totalDamageDealt <= 0f) return;
            Pawn caster = __instance?.CasterPawn;
            var ext = __instance?.EquipmentSource?.def?.GetModExtension<NinjaWeaponExtension>();
            if (caster == null || target.Thing == caster || ext == null) return;
            if (target.Thing is Pawn victim)
                NinjaWeaponHitPatch.ApplyHit(caster, victim, ext, __result.totalDamageDealt);
            else if (ext.absorbsChakra)
            {
                float amount = MokutonInteractions.Absorb(target.Thing, Math.Min(40f, Math.Max(8f, __result.totalDamageDealt * .7f)));
                var c = ChakraUtility.Comp(caster);
                if (c != null) c.chakra = Math.Min(c.Maximum, c.chakra + amount);
            }
        }

        private static Exception Finalizer(Exception __exception, NinjaMeleeScope __state)
        {
            __state?.Dispose();
            return __exception;
        }
    }

    [HarmonyPatch]
    internal static class NinjaProjectileCEImpactPatch
    {
        internal struct ImpactState
        {
            public string defName;
            public Map map;
            public IntVec3 cell;
            public Thing launcher;
            public ThingDef equipmentDef;
        }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            var yielded = new HashSet<MethodBase>();
            if (NinjaWeaponsCECompat.BulletCEType != null)
            {
                var m = AccessTools.Method(NinjaWeaponsCECompat.BulletCEType, "Impact", new[] { typeof(Thing) });
                if (m != null && yielded.Add(m)) yield return m;
            }
            if (NinjaWeaponsCECompat.ExplosiveCEType != null)
            {
                var m = AccessTools.Method(NinjaWeaponsCECompat.ExplosiveCEType, "Impact", new[] { typeof(Thing) });
                if (m != null && yielded.Add(m)) yield return m;
            }
        }

        private static bool Prepare()
        {
            if (NinjaWeaponsCECompat.ProjectileCEType == null) return false;
            foreach (var _ in TargetMethods()) return true;
            return false;
        }

        private static void Prefix(Thing __instance, out ImpactState __state)
        {
            string id = __instance?.def?.defName;
            if (id != "NS_ProjFumaShuriken_CE" && id != "NS_ProjSmokeBomb_CE" && id != "NS_ProjFlashBomb_CE")
            {
                __state = default;
                return;
            }
            __state = new ImpactState
            {
                defName = id,
                map = __instance.Map,
                cell = __instance.Position,
                launcher = NinjaWeaponsCECompat.ProjectileLauncherField?.GetValue(__instance) as Thing,
                equipmentDef = NinjaWeaponsCECompat.ProjectileEquipmentField?.GetValue(__instance) as ThingDef
            };
        }

        private static void Postfix(Thing hitThing, ImpactState __state)
        {
            if (__state.defName == null || __state.map == null) return;
            switch (__state.defName)
            {
                case "NS_ProjFumaShuriken_CE":
                    Projectile_FumaShuriken.TriggerFumaSplash(__state.map, __state.cell, __state.launcher, hitThing, __state.equipmentDef, 7.5f);
                    break;
                case "NS_ProjSmokeBomb_CE":
                    Projectile_NinjaSmokeBomb.TriggerSmoke(__state.map, __state.cell, __state.launcher);
                    break;
                case "NS_ProjFlashBomb_CE":
                    Projectile_FlashBomb.TriggerFlash(__state.map, __state.cell, __state.launcher);
                    break;
            }
        }
    }
}
