using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    /// <summary>
    /// 瞳术技能收纳 UI（通用分组引擎）。
    /// 拦截 Pawn.GetGizmos，把写轮眼 / 万花筒 / 轮回眼三档技能的原生 Command_Ability
    /// 分别收进对应图标；点击图标弹出 FloatMenu，选中条目后透传点击事件给原生 gizmo，
    /// 因此冷却、禁用、启灵门槛、目标选择等逻辑完全沿用原版实现，施放代码零改动。
    /// 扩展分组：在 AbilityGroupUtility.Groups 里加一条组定义即可。
    /// </summary>
    internal static class AbilityGroupUtility
    {
        internal sealed class GroupDef
        {
            public string Label;
            public string IconPath;
            public HashSet<string> AbilityNames;
        }

        internal static readonly GroupDef[] Groups =
        {
            new GroupDef
            {
                Label = NinjutsuSystem.NinjaLocalization.T("NAR_A820F33191B4"),
                IconPath = "UI/Abilities/SharinganInsight",
                AbilityNames = new HashSet<string>
                {
                    "SC_InsightMode",
                    "SC_InsightModeDual",
                    "SC_SharinganGenjutsu",
                    "SC_SharinganGenjutsuDual",
                    "SC_HypnosisEye",
                    "SC_HypnosisEyeDual"
                }
            },
            new GroupDef
            {
                Label = NinjutsuSystem.NinjaLocalization.T("NAR_6345909A3012"),
                IconPath = "UI/Abilities/Mangekyo",
                AbilityNames = new HashSet<string>
                {
                    "SC_Kotoamatsukami",
                    "SC_Tsukuyomi",
                    "SC_KamuiIntangibility",
                    "SC_KamuiWarp",
                    "SC_KamuiTransport", "SC_KamuiPortal",
                    "SC_KamuiRelease",
                    "SC_Amaterasu",
                    "SC_Izanagi",
                    "SC_Susanoo"
                }
            },
            new GroupDef
            {
                Label = NinjutsuSystem.NinjaLocalization.T("NAR_0E1A6F3F9A2E"),
                IconPath = "UI/Abilities/Rinnegan",
                AbilityNames = new HashSet<string>
                {
                    "SC_ShriRaTensei",
                    "SC_SuperShinraTensei",
                    "SC_TengaiShinsei",
                    "SC_ShriRaGuard",
                    "SC_BanshoTenin",
                    "SC_ChibakuTensei",
                    "SC_Amenotejikara",
                    "SC_RinneTensei",
                    "SC_NingendoSoulExtract"
                }
            }
        };
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    internal static class SharinganAbilityGroupPatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance?.Faction != Faction.OfPlayer || __result == null) return;
            __result = Collect(__instance,__result);
        }
        internal static List<Gizmo> Collect(Pawn pawn, IEnumerable<Gizmo> source)
        {
            var gizmos = source.Where(g => !(g is Command_Ability old && old.Ability?.def?.defName == "SC_KamuiTravel")).ToList();
            // Append the mark commands here, before folding, so Harmony postfix order
            // cannot leak them out as separate pawn gizmos.
            if (pawn?.Spawned == true && KamuiDimensionUtility.IsDimension(pawn.Map) && KamuiDimensionUtility.HasKamui(pawn))
                gizmos.AddRange((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiEnvironment>(pawn.Map)).MarkerCommands(pawn));
            if(NinjutsuSystem.NinjaCommandDeck163.Enabled(pawn))return gizmos;
            var grouped = new Dictionary<AbilityGroupUtility.GroupDef,List<Command>>();
            int insertAt = -1;
            for (int i = gizmos.Count - 1; i >= 0; i--)
            {
                if (!(gizmos[i] is Command command)) continue;
                var group = command is Command_KamuiArrivalMark ? AbilityGroupUtility.Groups[1] :
                    command is Command_Ability ability ? AbilityGroupUtility.Groups.FirstOrDefault(g => g.AbilityNames.Contains(ability.Ability?.def?.defName ?? "")) : null;
                if (group == null) continue;
                if (!grouped.TryGetValue(group,out var list)) grouped[group] = list = new List<Command>();
                list.Insert(0,command); gizmos.RemoveAt(i); insertAt = i;
            }
            int position = insertAt < 0 ? gizmos.Count : Math.Min(insertAt,gizmos.Count);
            foreach (var group in AbilityGroupUtility.Groups)
                if (grouped.TryGetValue(group,out var commands)) gizmos.Insert(position++,new Command_AbilityGroup(group,commands));
            return gizmos;
        }
    }

    internal class Command_AbilityGroup : Command
    {
        private readonly AbilityGroupUtility.GroupDef group;
        private readonly List<Command> inner;
        internal static bool IsKamui(Command command) => command is Command_KamuiArrivalMark ||
            command is Command_Ability ability && ability.Ability?.def?.defName?.StartsWith("SC_Kamui",StringComparison.Ordinal) == true;
        public Command_AbilityGroup(AbilityGroupUtility.GroupDef groupDef, List<Command> commands)
        {
            group = groupDef; inner = commands;
            defaultLabel = group.Label;
            defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_98F666012292",group.Label) +
                string.Join("\n",commands.Select(c => "· "+c.LabelCap));
            icon = ContentFinder<Texture2D>.Get(group.IconPath);
        }
        internal List<FloatMenuOption> Options(bool kamuiOnly)
        {
            var options = new List<FloatMenuOption>();
            bool kamuiAdded = false;
            foreach (Command command in inner)
            {
                bool kamui = IsKamui(command);
                if (kamuiOnly && !kamui) continue;
                if (!kamuiOnly && kamui)
                {
                    if (!kamuiAdded)
                    {
                        kamuiAdded = true;
                        options.Add(new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("SC_KamuiSubmenu")+"  ›",
                            () => Find.WindowStack.Add(new FloatMenu(Options(true)))));
                    }
                    continue;
                }
                options.Add(Option(command));
            }
            return options;
        }
        private static FloatMenuOption Option(Command command)
        {
            var ability = (command as Command_Ability)?.Ability;
            // Closing an existing gate is immediate and does not open a placement cursor.
            var open = ability?.def?.defName == "SC_KamuiPortal" ? GameComponent_KamuiPortals.Instance?.For(ability.pawn) : null;
            if (open != null)
                return new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("SC_KamuiClosePortal"),
                    () => { KamuiCastVisuals.Eye(ability.pawn); GameComponent_KamuiPortals.Instance?.Close(open); });
            string label = command.LabelCap;
            if (ability?.OnCooldown == true)
                label += NinjutsuSystem.NinjaLocalization.T("NAR_D555DC58F3F6",Mathf.CeilToInt(ability.CooldownTicksRemaining/60f));
            var option = new FloatMenuOption(label,() => command.ProcessInput(Event.current));
            if (command.Disabled)
            {
                option.Disabled = true;
                option.tooltip = NinjutsuSystem.NinjaTooltip167.Signal(string.IsNullOrEmpty(command.disabledReason)
                    ? NinjutsuSystem.NinjaLocalization.T("NAR_9FB89412DAAB") : command.disabledReason);
            }
            else
            {
                string description = ability?.def?.description ?? command.defaultDesc;
                if (!string.IsNullOrEmpty(description)) option.tooltip = NinjutsuSystem.NinjaTooltip167.Signal(description);
            }
            return option;
        }
        public override void ProcessInput(Event ev)
        { base.ProcessInput(ev); Find.WindowStack.Add(new FloatMenu(Options(false))); }
    }
}
