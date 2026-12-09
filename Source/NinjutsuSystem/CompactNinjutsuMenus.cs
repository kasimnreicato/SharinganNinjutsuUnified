using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class CompactNinjutsuMenus
    {
        internal static string Category(string id)
        {
            if(string.IsNullOrEmpty(id))return null;
            if(Mokuton.Art(id)!=null)return "Wood";
            if(SealingRules.IsSeal(id)||id==EdoTenseiRules.Ability||id==EdoBodyRules.ReleaseId)return "Sealing";
            if(id.StartsWith("SC_FlyingRaijin")||id==FlyingRaijinComboRules.AbilityId)return "Space";
            if(ChakraAffinityUtility.IsTaijutsu(id))return "Body";
            if(id.StartsWith("NS_")&&!NatureUtility.TryNatureOf(id,out _)||id=="SC_WoodClone")return "Basic";
            return null;
        }
        internal static IEnumerable<Gizmo> Fold(List<Gizmo> result)
        {
            var groups=new Dictionary<string,List<Command>>();int first=result.Count;
            for(int i=result.Count-1;i>=0;i--)
            {
                if(!(result[i] is Command command))continue;
                Ability ability=(command as Command_Ability)?.Ability ?? (command as Command_EdoTensei)?.Art ?? (command as Command_EdoRelease)?.Art;
                string category=Category(ability?.def?.defName);if(category==null)continue;
                if(CommonCloneSelection.AppliesTo(ability.pawn)&&!CommonCloneSelection.Includes(ability.def))
                {result.RemoveAt(i);continue;}
                if(!groups.TryGetValue(category,out List<Command> list))groups[category]=list=new List<Command>();
                list.Insert(0,command);result.RemoveAt(i);first=i;
            }
            foreach(string key in new[]{"Basic","Space","Body","Sealing","Wood"})
                if(groups.TryGetValue(key,out List<Command> list))result.Insert(first++,new Command_CompactNinjutsuMenu(key,list));
            return result;
        }
    }
    public sealed class Command_CompactNinjutsuMenu : Command
    {
        private readonly string category;
        private readonly List<Command> commands;
        public Command_CompactNinjutsuMenu(string category,List<Command> commands)
        {
            this.category=category;this.commands=commands;alsoClickIfOtherInGroupClicked=false;
            defaultLabel=NinjaLocalization.T("EDR_Category"+category);icon=commands[0].icon;
            UpdateDescription();
        }
        private void UpdateDescription()=>defaultDesc=NinjaLocalization.T("EDR_CategoryHelp")+"\n"+
            string.Join("\n",commands.Select(c=>"· "+c.defaultLabel).Distinct());
        public override bool GroupsWith(Gizmo other)=>other is Command_CompactNinjutsuMenu menu && menu.category==category;
        public override bool InheritInteractionsFrom(Gizmo other)=>false;
        public override void MergeWith(Gizmo other)
        {if(other is Command_CompactNinjutsuMenu menu){commands.AddRange(menu.commands.Where(c=>!commands.Contains(c)));UpdateDescription();}}
        public List<FloatMenuOption> BuildOptions()
        {
            var options=new List<FloatMenuOption>();var seen=new HashSet<AbilityDef>();
            foreach(Command original in commands)
            {
                if(original is Command_Ability abilityCommand)
                {
                    Ability ability=abilityCommand.Ability;
                    if(!seen.Add(ability.def)||!CommonCloneSelection.Includes(ability.def))continue;
                    List<Ability> selected=NinjutsuGroupCastUtility.SelectedAbilities(ability);
                    var ready=selected.Where(a=>NinjutsuGroupCastUtility.Ready(a,out _)).ToList();
                    Ability representative=ready.FirstOrDefault()??ability;
                    var command=new Command_NinjutsuGroupCast(representative,representative.pawn);
                    bool dismiss=ShadowCloneRules.IsCloneAbility(ability.def.defName)&&ShadowCloneRules.HasDismissible(ability.pawn) ||
                        ability.def.defName=="NS_WaterClone"&&WaterCloneUtility.HasDismissible(ability.pawn);
                    string label=ability.def.LabelCap;
                    if(selected.Count>1)label+=NinjaLocalization.T("NAR_D24783ADBD4F",ready.Count,selected.Count);
                    else if(ability.OnCooldown&&!dismiss)label+=NinjaLocalization.T("NAR_D81C41FBBBEA",Mathf.CeilToInt(ability.CooldownTicksRemaining/60f));
                    var option=new FloatMenuOption(label,()=>command.ProcessInput(Event.current));
                    if(ready.Count==0&&!dismiss)
                    {option.Disabled=true;NinjutsuGroupCastUtility.Ready(representative,out string reason);option.tooltip=NinjaTooltip167.Signal(reason??NinjaLocalization.T("NAR_9FB89412DAAB"));}
                    else option.tooltip=NinjaTooltip167.Signal(ability.def.description);
                    options.Add(option);
                }
                else
                {
                    Command chosen=original;
                    string label=chosen.defaultLabel;
                    Pawn owner=(chosen as Command_EdoTensei)?.Art.pawn??(chosen as Command_EdoRelease)?.Art.pawn;
                    if(owner!=null&&commands.Count(c=>c.GetType()==chosen.GetType())>1)label+=" — "+owner.LabelShort;
                    if(chosen is Command_Toggle toggle)label=(toggle.isActive()?"✓ ":"○ ")+label;
                    var option=new FloatMenuOption(label,()=>chosen.ProcessInput(Event.current));
                    if(chosen.Disabled){option.Disabled=true;option.tooltip=NinjaTooltip167.Signal(chosen.disabledReason);}
                    else option.tooltip=NinjaTooltip167.Signal(chosen.defaultDesc);
                    options.Add(option);
                }
            }
            return options;
        }
        public override void ProcessInput(Event ev)
        {base.ProcessInput(ev);Find.WindowStack.Add(new FloatMenu(BuildOptions()));}
    }
}
