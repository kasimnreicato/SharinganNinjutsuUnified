using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class FiveElementAbilityMenus
    {
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance?.Faction != Faction.OfPlayer || __result == null) return;
            List<Gizmo> result = __result.ToList();
            if (CommonCloneSelection.AppliesTo(__instance))
                result.RemoveAll(g => g is Command_Ability c && !CommonCloneSelection.Includes(c.Ability?.def));
            int activeGate=EightGatesTrainingUtility.CurrentGate(__instance);
            result.RemoveAll(g=>g is Command_Ability c &&
                EightGatesTrainingUtility.RequiredTechniqueGate(c.Ability?.def?.defName)>activeGate);
            for (int i = 0; i < result.Count; i++)
                if (result[i] is Command_Ability command && !(command is Command_NinjutsuGroupCast) && NinjutsuGroupCastUtility.IsNinjutsu(command.Ability))
                    result[i] = new Command_NinjutsuGroupCast(command);
            if(NinjaCommandDeck163.Enabled(__instance)){__result=result;return;}
            var groups = new Dictionary<ChakraNature, List<Command_Ability>>(); int first = result.Count;
            for (int i = result.Count - 1; i >= 0; i--)
            {
                if (!(result[i] is Command_Ability command) || !NatureUtility.TryNatureOf(command.Ability?.def?.defName, out ChakraNature nature)) continue;
                if (!groups.TryGetValue(nature, out List<Command_Ability> list)) groups[nature] = list = new List<Command_Ability>();
                list.Insert(0, command); result.RemoveAt(i); first = i;
            }
            foreach (ChakraNature nature in new[] { ChakraNature.Fire, ChakraNature.Wind, ChakraNature.Lightning, ChakraNature.Earth, ChakraNature.Water })
                if (groups.TryGetValue(nature, out List<Command_Ability> list)) result.Insert(first++, new Command_FiveElementMenu(nature, list));
            __result = CompactNinjutsuMenus.Fold(result);
        }
    }
    public class Command_FiveElementMenu : Command
    {
        private readonly List<Command_Ability> abilities;
        private readonly ChakraNature nature;
        public Command_FiveElementMenu(ChakraNature nature, List<Command_Ability> commands)
        {
            this.nature = nature; alsoClickIfOtherInGroupClicked = false;
            abilities = commands; defaultLabel = NatureUtility.Label(nature) + NinjutsuSystem.NinjaLocalization.T("NAR_FF4EB4DE624F");
            defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_44199B4FC326") + defaultLabel + NinjutsuSystem.NinjaLocalization.T("NAR_BD5297F881D0") + string.Join("\n", commands.Select(c => "· " + c.Ability.def.LabelCap));
            string path = nature == ChakraNature.Fire ? "UI/Abilities/FireSpew" : nature == ChakraNature.Water ? "UI/Abilities/Waterskip" :
                nature == ChakraNature.Lightning ? "UI/Abilities/Chidori" : nature == ChakraNature.Earth ? "UI/Abilities/PiercingSpine" : "UI/Abilities/WindPressure";
            icon = ContentFinder<Texture2D>.Get(path);
        }
        public override bool GroupsWith(Gizmo other) => other is Command_FiveElementMenu menu && menu.nature == nature;
        public override bool InheritInteractionsFrom(Gizmo other) => false;
        public override void MergeWith(Gizmo other)
        {
            if (!(other is Command_FiveElementMenu menu)) return;
            foreach (Command_Ability command in menu.abilities)
                if (!abilities.Any(c => c.Ability == command.Ability)) abilities.Add(command);
            defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_44199B4FC326") + defaultLabel + NinjutsuSystem.NinjaLocalization.T("NAR_D5AE1BEF2C46") +
                string.Join("\n", abilities.Select(c => c.Ability.def).Distinct().Select(d => "· " + d.LabelCap));
        }
        public List<FloatMenuOption> BuildOptions()
        {
            var options = new List<FloatMenuOption>();
            foreach (Command_Ability original in abilities.GroupBy(c => c.Ability.def).Select(g => g.First()))
            {
                if (!CommonCloneSelection.Includes(original.Ability.def)) continue;
                List<Ability> selected = NinjutsuGroupCastUtility.SelectedAbilities(original.Ability);
                List<Ability> ready = selected.Where(a => NinjutsuGroupCastUtility.Ready(a, out _)).ToList();
                Ability representative = ready.FirstOrDefault() ?? selected.FirstOrDefault() ?? original.Ability;
                Command_NinjutsuGroupCast command = new Command_NinjutsuGroupCast(representative, representative.pawn);
                string label = representative.def.LabelCap;
                if (selected.Count > 1) label += NinjutsuSystem.NinjaLocalization.T("NAR_D24783ADBD4F", ready.Count, selected.Count);
                else if (representative.OnCooldown) label += NinjutsuSystem.NinjaLocalization.T("NAR_D81C41FBBBEA", Mathf.CeilToInt(representative.CooldownTicksRemaining / 60f));
                var option = new FloatMenuOption(label, () => command.ProcessInput(Event.current));
                if (ready.Count == 0) { option.Disabled = true; NinjutsuGroupCastUtility.Ready(representative, out string reason); option.tooltip = NinjaTooltip167.Signal(reason ?? NinjutsuSystem.NinjaLocalization.T("NAR_9FB89412DAAB")); }
                else option.tooltip = NinjaTooltip167.Signal(command.Ability.def.description);
                options.Add(option);
            }
            return options;
        }
        public override void ProcessInput(Event ev)
        {
            base.ProcessInput(ev);
            var options = BuildOptions();
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }
}
