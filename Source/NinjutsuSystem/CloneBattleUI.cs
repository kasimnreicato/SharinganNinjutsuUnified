using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public static class CloneBattleUI
    {
        private static string T(string key,params object[] args)=>NinjaLocalization.T("NCT_"+key,args);
        public static void Draw(Pawn pawn,Rect rect,ref Vector2 scroll)
        {
            Pawn source=CloneTacticsPolicy.Source(pawn)??pawn;var plan=CloneTacticsPolicy.Plan(source);
            var arts=CombatAbilityCatalog.Known(source,pawn);
            float width=rect.width-20;Widgets.BeginScrollView(rect,ref scroll,new Rect(0,0,width,1094+arts.Count*38));float y=0;
            DrawStrategy(source,plan,false,width,ref y);
            DrawStrategy(source,plan,true,width,ref y);
            Widgets.Label(new Rect(0,y,width,26),T("Formation"));y+=32;
            int i=0;foreach(CloneBattleTactic mode in Enum.GetValues(typeof(CloneBattleTactic)))
            {
                Rect b=new Rect(i%4*(width/4),y+i/4*36,width/4-6,30);
                if(Widgets.ButtonText(b,T(mode.ToString())))
                {if(mode==CloneBattleTactic.Focus)CloneTacticsPolicy.SelectFocus(source);else CloneTacticsPolicy.Set(source,mode,null);}
                if(plan.tactic==mode)Widgets.DrawHighlightSelected(b);i++;
            }
            y+=76;Widgets.Label(new Rect(0,y,width,26),T("Spacing",plan.spacing.ToString("0")));y+=28;
            plan.spacing=Widgets.HorizontalSlider(new Rect(0,y,width,22),plan.spacing,10,36);y+=36;
            Widgets.CheckboxLabeled(new Rect(0,y,width,28),T("Cooperative"),ref plan.cooperative);y+=36;
            Widgets.Label(new Rect(0,y,180,26),T("TeamSize"));
            for(int n=2;n<=4;n++){Rect b=new Rect(180+(n-2)*80,y,72,28);if(Widgets.ButtonText(b,n.ToString()))plan.teamSize=n;if(plan.teamSize==n)Widgets.DrawHighlightSelected(b);}y+=40;
            for(int c=0;c<3;c++){Rect b=new Rect(c*width/3,y,width/3-6,30);if(Widgets.ButtonText(b,T("Combination"+c)))plan.combination=c;if(plan.combination==c)Widgets.DrawHighlightSelected(b);}y+=40;
            Widgets.Label(new Rect(0,y,width,60),T("TeamHelp"));y+=68;
            Widgets.Label(new Rect(0,y,width,26),T("Priority"));y+=32;
            Widgets.Label(new Rect(width-316,y,150,26),NinjaLocalization.T("NAC_SelfColumn"));
            Widgets.Label(new Rect(width-158,y,150,26),NinjaLocalization.T("NAC_CloneColumn"));y+=30;
            NinjaTooltip167.Region(new Rect(0,y-62,width,26),NinjaLocalization.T("NAC_PriorityHelp"));
            CombatAbilityCategory? category=null;
            foreach(var art in arts)
            {
                if(category!=art.Category)
                {category=art.Category;Widgets.Label(new Rect(0,y,width,26),NinjaLocalization.T("NAC_Category"+category));y+=32;}
                Rect label=new Rect(0,y,width-325,30);
                Widgets.Label(label,art.def.LabelCap);
                string help=art.def.description??string.Empty;
                string id=art.def.defName;
                if(id=="SC_FlyingRaijinMark"||id=="SC_FlyingRaijinBlink"||id=="NS_BodyFlicker")
                    help+="\n\n"+NinjaLocalization.T("NAC_MovementPriorityHelp");
                else if(id==FlyingRaijinComboRules.AbilityId)
                    help+="\n\n"+NinjaLocalization.T("NRC_Priority");
                else if(AutomaticCombatStrategy.Kind(id)==AutomaticAttackKind.Other)
                    help+="\n\n"+NinjaLocalization.T("NAC_ConditionalAbility");
                NinjaTooltip167.Region(label,help);
                for(int column=0;column<2;column++)
                {
                    bool self=column==0;int priority=plan.Priority(art.def.defName,self);
                    if(!(self?art.selfKnown:art.cloneKnown))
                    {Widgets.Label(new Rect(width-316+column*158,y,150,30),NinjaLocalization.T("NAC_NotLearned"));continue;}
                    if(Widgets.ButtonText(new Rect(width-316+column*158,y,150,30),T("Priority"+priority)))
                    {plan.SetPriority(art.def.defName,(priority+1)%4,self);AutomaticCombatStrategy.Changed(source,!self);}
                }
                y+=38;
            }
            Widgets.EndScrollView();
        }
        private static void DrawStrategy(Pawn source,CloneBattlePlan plan,bool clones,float width,ref float y)
        {
            Widgets.Label(new Rect(0,y,width,26),NinjaLocalization.T(clones?"NAC_CloneStrategy":"NAC_SelfStrategy"));y+=30;
            bool enabled = clones ? NinjutsuBalance.S.autoShadowNinjutsu || NinjutsuBalance.S.autoShadowTaijutsu || NinjutsuBalance.S.autoWoodNinjutsu || NinjutsuBalance.S.autoWoodTaijutsu :
                NinjutsuBalance.S.autoPawnNinjutsu || NinjutsuBalance.S.autoPawnTaijutsu;
            Widgets.Label(new Rect(0,y,width,28),NinjaLocalization.T(enabled ? "NAC_EnabledStatus" : "NAC_DisabledStatus"));y+=32;
            int i=0;
            foreach(AutomaticCombatStyle style in Enum.GetValues(typeof(AutomaticCombatStyle)))
            {
                Rect button=new Rect(i*width/5,y,width/5-5,30);
                if(Widgets.ButtonText(button,NinjaLocalization.T("NAC_Style"+style)))
                {plan.SelectStyle(style,clones);AutomaticCombatStrategy.Changed(source,clones);}
                NinjaTooltip167.Region(button,NinjaLocalization.T("NAC_Help"+style));i++;
            }
            bool forced=clones&&plan.tactic==CloneBattleTactic.Melee;
            AutomaticCombatStyle selected=forced?AutomaticCombatStyle.Melee:clones?plan.cloneStyle:plan.pawnStyle;
            Widgets.DrawHighlightSelected(new Rect((int)selected*width/5,y,width/5-5,30));
            y+=36;
            Widgets.Label(new Rect(0,y,width,50),NinjaLocalization.T(forced?"NAC_ForcedMelee":"NAC_Help"+selected));y+=54;
            float range=clones?plan.cloneRange:plan.pawnRange;
            Widgets.Label(new Rect(0,y,width*.53f,28),NinjaLocalization.T("NAC_PreferredRange",range.ToString("0")));
            float updated=Mathf.Round(Widgets.HorizontalSlider(new Rect(width*.54f,y+4,width*.46f,22),range,8,28));
            if(Mathf.Abs(updated-range)>.01f){if(clones)plan.cloneRange=updated;else plan.pawnRange=updated;AutomaticCombatStrategy.Changed(source,clones);}
            NinjaTooltip167.Region(new Rect(0,y,width,28),NinjaLocalization.T("NAC_RangeHelp"));y+=44;
        }
    }
}
