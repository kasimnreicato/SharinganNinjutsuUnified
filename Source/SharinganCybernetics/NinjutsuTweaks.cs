using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // ────────────────────────────────────────────────────────────────
    // 忍术系统体验调整
    //   ① 自然能量耗尽时隐藏仙人能量条（充能后重新出现）
    //   ② 抑制忍术 DLL 的"自然能量耗尽，仙人模式已解除"提示消息
    //   ③ 风遁·螺旋手里剑反噬：施术者承受同量级伤害，但保证不致命
    // ────────────────────────────────────────────────────────────────

    /// <summary>① 自然能量为 0 时，从 Gizmo 列表中移除仙人能量条。</summary>
    [HarmonyPatch(typeof(Pawn), "GetGizmos")]
    public static class NaturalEnergyGizmoFilterPatch
    {
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || __result == null) return;
            HediffComp_Chakra chakra = ChakraUtility.Comp(__instance);
            if (chakra == null || chakra.naturalEnergy > 0.001f) return;
            __result = __result.Where(gizmo => !(gizmo is Gizmo_NaturalEnergy));
        }
    }

    /// <summary>② 拦截 Messages.Message 的 string 重载，吞掉仙人模式耗尽提示。</summary>
    [HarmonyPatch]
    public static class SageExhaustMessageSuppressPatch
    {
        private const string SuppressedKeyword = "自然能量耗尽";

        public static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodInfo method in typeof(Messages).GetMethods(
                BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name != "Message") continue;
                ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length >= 1 && parameters[0].ParameterType == typeof(string))
                    yield return method;
            }
        }

        public static bool Prefix(object[] __args)
        {
            if (__args != null && __args.Length > 0
                && __args[0] is string text
                && (text.Contains(SuppressedKeyword)
                    || (text.Contains("ran out of natural energy") && text.Contains("Sage Mode ended"))))
            {
                return false; // 不显示该消息
            }
            return true;
        }
    }

    /// <summary>
    /// ③ 螺旋手里剑反噬补丁：切割领域展开期间，施术者置身领域中同样被风刃切割，
    /// 但按健康线钳制，保证不致命。（原作中鸣人被自己的术反噬的设定）
    /// </summary>
    [HarmonyPatch(typeof(RasenshurikenField), "Tick")]
    public static class RasenshurikenBacklashPatch
    {
        // 领域作用半径（贴图 5.5 对应约 2.75 格，取 3.2 覆盖边缘）
        private const float FieldRadius = 3.2f;
        // 每 0.5 秒判定一次，单次伤害
        private const int CheckIntervalTicks = 30;
        private const float DamagePerPulse = 8f;
        // 保底健康线：低于此线反噬不再叠加，确保不致命
        private const float MinHealthPercent = 0.30f;

        private static readonly FieldInfo LauncherField =
            AccessTools.Field(typeof(RasenshurikenField), "launcher");

        public static void Postfix(RasenshurikenField __instance)
        {
            if (__instance == null || !__instance.Spawned || __instance.Map == null) return;
            if (Find.TickManager.TicksGame % CheckIntervalTicks != 0) return;

            Pawn launcher = LauncherField?.GetValue(__instance) as Pawn;
            if (launcher == null || launcher.Dead || launcher.Map != __instance.Map) return;
            if (launcher.health == null) return;
            if (launcher.Position.DistanceTo(__instance.Position) > FieldRadius) return;

            // 按当前健康钳制：接近保底健康线时停止反噬，保证不致命
            float percent = launcher.health.summaryHealth.SummaryHealthPercent;
            if (percent <= MinHealthPercent + 0.02f) return;

            launcher.TakeDamage(new DamageInfo(DamageDefOf.Cut, DamagePerPulse, 0.2f, -1f, null));
        }
    }
}
