using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    internal static class PuppetGear235
    {
        internal static bool Locked(Pawn pawn) => Puppets227.Profile(pawn) is { discarding: false };

        internal static bool LockedIn(Thing item, ThingOwner container)
        {
            var holder = container?.Owner;
            if (holder is Pawn_ApparelTracker || holder is Pawn_EquipmentTracker ||
                holder is Pawn_InventoryTracker && (item is Apparel || item?.def.IsWeapon == true))
                return Locked(holder.ParentHolder as Pawn);
            return false;
        }

        internal static bool WouldReplace(Pawn pawn, Thing incoming)
        {
            if (incoming == null || !Locked(pawn))
                return false;
            if (incoming is Apparel apparel)
                return pawn.apparel != null && apparel.Wearer != pawn &&
                    !pawn.apparel.CanWearWithoutDroppingAnything(apparel.def);
            var primary = pawn.equipment?.Primary;
            return incoming.def.equipmentType == EquipmentType.Primary && primary != null && primary != incoming;
        }

        internal static bool BlockedJob(JobDriver driver)
        {
            if (driver is JobDriver_ForceTargetWear)
                return WouldReplace(driver.job.targetA.Pawn, driver.job.targetB.Thing);
            if (driver is JobDriver_UseOutfitStand)
                return Locked(driver.pawn) &&
                    (driver.pawn.apparel?.WornApparelCount > 0 || driver.pawn.equipment?.AllEquipmentListForReading.Count > 0);
            return WouldReplace(driver.pawn, driver.job.targetA.Thing);
        }
    }

    // 装备和衣物仍属于同一个傀儡实例。拦截转移的底层入口，也覆盖晋升时进入背包的装备。
    [HarmonyPatch(typeof(ThingOwner), nameof(ThingOwner.TryTransferToContainer),
        new[] { typeof(Thing), typeof(ThingOwner), typeof(int), typeof(Thing), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    internal static class PuppetGearTransfer235
    {
        static bool Prefix(ThingOwner __instance, Thing __0, ThingOwner __1, ref Thing __3, ref int __result)
        {
            if (__instance == __1 || !PuppetGear235.LockedIn(__0, __instance))
                return true;
            __3 = null;
            __result = 0;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class PuppetGearDrop235
    {
        internal static MethodBase DropMethod(int resultIndex) => AccessTools.GetDeclaredMethods(typeof(ThingOwner))
            .Single(m => m.Name == nameof(ThingOwner.TryDrop) && m.GetParameters().Length > resultIndex &&
                m.GetParameters()[1].ParameterType == typeof(IntVec3) &&
                m.GetParameters()[resultIndex].ParameterType == typeof(Thing).MakeByRefType());

        static MethodBase TargetMethod() => DropMethod(4);

        internal static bool CheckDrop(ThingOwner holder, Thing item, ref Thing dropped, ref bool result)
        {
            if (!PuppetGear235.LockedIn(item, holder))
                return true;
            dropped = null;
            result = false;
            return false;
        }

        static bool Prefix(ThingOwner __instance, Thing __0, ref Thing __4, ref bool __result) =>
            CheckDrop(__instance, __0, ref __4, ref __result);
    }

    [HarmonyPatch]
    internal static class PuppetGearDropCount235
    {
        static MethodBase TargetMethod() => PuppetGearDrop235.DropMethod(5);

        static bool Prefix(ThingOwner __instance, Thing __0, ref Thing __5, ref bool __result) =>
            PuppetGearDrop235.CheckDrop(__instance, __0, ref __5, ref __result);
    }

    [HarmonyPatch]
    internal static class PuppetGearRemove235
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Remove));
            yield return AccessTools.Method(typeof(Pawn_EquipmentTracker), nameof(Pawn_EquipmentTracker.Remove));
        }

        static bool Prefix(Pawn ___pawn, Thing __0) => __0 == null || __0.Destroyed ||
            PocketBombs156.Bomb(__0) || !PuppetGear235.Locked(___pawn);
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Strip))]
    internal static class PuppetStrip235
    {
        static bool Prefix(Pawn __instance) => !PuppetGear235.Locked(__instance);
    }

    [HarmonyPatch(typeof(StrippableUtility), nameof(StrippableUtility.CanBeStrippedByColony))]
    internal static class PuppetStripMenu235
    {
        static void Postfix(Thing th, ref bool __result)
        {
            if (__result && PuppetGear235.Locked((th as Corpse)?.InnerPawn ?? th as Pawn))
                __result = false;
        }
    }

    [HarmonyPatch(typeof(ITab_Pawn_Gear), "InterfaceDrop")]
    internal static class PuppetGearDropMenu235
    {
        static bool Prefix(Thing __0)
        {
            if (!PuppetGear235.LockedIn(__0, __0?.holdingOwner))
                return true;
            Messages.Message(NinjaLocalization.T("NS_PuppetGearLocked235"), MessageTypeDefOf.RejectInput, false);
            return false;
        }
    }

    [HarmonyPatch(typeof(EquipmentUtility), nameof(EquipmentUtility.CanEquip),
        new[] { typeof(Thing), typeof(Pawn), typeof(string), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out, ArgumentType.Normal })]
    internal static class PuppetGearEquipMenu235
    {
        static bool Prefix(Thing __0, Pawn __1, ref string __2, ref bool __result)
        {
            if (!PuppetGear235.WouldReplace(__1, __0))
                return true;
            __2 = NinjaLocalization.T("NS_PuppetGearLocked235");
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn_ApparelTracker), nameof(Pawn_ApparelTracker.Wear))]
    internal static class PuppetGearWear235
    {
        static bool Prefix(Pawn ___pawn, Apparel __0) => !PuppetGear235.WouldReplace(___pawn, __0);
    }

    // 已排队或从旧档读出的换装工作也要检查，在原版取走新装备前终止。
    [HarmonyPatch]
    internal static class PuppetGearJobs235
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(JobDriver_Equip), "MakeNewToils");
            yield return AccessTools.Method(typeof(JobDriver_Wear), "MakeNewToils");
            yield return AccessTools.Method(typeof(JobDriver_ForceTargetWear), "MakeNewToils");
            yield return AccessTools.Method(typeof(JobDriver_UseOutfitStand), "MakeNewToils");
        }

        static void Prefix(JobDriver __instance) => __instance.AddFailCondition(() => PuppetGear235.BlockedJob(__instance));
    }
}
