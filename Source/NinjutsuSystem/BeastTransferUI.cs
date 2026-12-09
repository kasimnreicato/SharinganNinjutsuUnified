using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class Recipe_GentleBeastTransfer : Recipe_Surgery
    {
        public override bool AvailableOnNow(Thing thing,BodyPartRecord part=null)=>thing is Pawn p&&GentleBeastTransfer.Living(p)&&GentleBeastTransfer.Bindings(p).Any();
        public override AcceptanceReport AvailableReport(Thing thing,BodyPartRecord part=null)
        {
            if(!AvailableOnNow(thing,part))return false;
            return GentleBeastTransfer.Busy((Pawn)thing)?new AcceptanceReport(NinjaLocalization.T("NBT_Busy")):AcceptanceReport.WasAccepted;
        }
    }
    [HarmonyPatch(typeof(HealthCardUtility),"GenerateSurgeryOption")]
    internal static class BeastTransferSurgeryMenu
    {
        private static bool Prefix(Pawn pawn,RecipeDef recipe,AcceptanceReport report,ref FloatMenuOption __result)
        {
            if(recipe.defName!=BeastTransferRules.Recipe)return true;
            __result=new FloatMenuOption(recipe.LabelCap,report.Accepted?(Action)(()=>Find.WindowStack.Add(new Dialog_BeastTransfer(pawn))):null);
            if(!report.Accepted)__result.tooltip=report.Reason;return false;
        }
    }
    public sealed class Dialog_BeastTransfer : Window
    {
        private readonly Map map;private Pawn donor,vessel,sealer,selectedBeast;private Building_Bed bed;
        public override Vector2 InitialSize=>new Vector2(920,660);
        public Dialog_BeastTransfer(Pawn selected)
        {
            map=selected.Map;donor=selected;forcePause=true;absorbInputAroundWindow=true;doCloseX=true;
            selectedBeast=GentleBeastTransfer.PreferredBinding(donor)?.beast;
            bed=GentleBeastTransfer.Beds(map,donor).OrderBy(b=>(b.Position-donor.Position).LengthHorizontalSquared).FirstOrDefault();
        }
        private void SelectPawn(Rect rect,string role,Pawn selected,IEnumerable<Pawn> options,Action<Pawn> choose)
        {
            Widgets.DrawMenuSection(rect);Widgets.Label(new Rect(rect.x+12,rect.y+8,rect.width-24,24),NinjaLocalization.T(role));
            if(selected!=null)Widgets.ThingIcon(new Rect(rect.x+12,rect.y+34,55,55),selected);
            if(Widgets.ButtonText(new Rect(rect.x+76,rect.y+40,rect.width-88,42),selected?.LabelShort??NinjaLocalization.T("NBT_Select")))
            {
                var list=options.OrderByDescending(p=>role=="NBT_Sealer"?GentleBeastTransfer.Chance(p):0).Select(p=>
                    new FloatMenuOption(p.LabelShort+(role=="NBT_Sealer"?"  "+GentleBeastTransfer.Chance(p).ToStringPercent():""),()=>choose(p))).ToList();
                if(list.Count==0)list.Add(new FloatMenuOption(NinjaLocalization.T("NBT_NoneAvailable"),null));Find.WindowStack.Add(new FloatMenu(list));
            }
        }
        public override void DoWindowContents(Rect rect)
        {
            Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,rect.width,36),NinjaLocalization.T("NBT_Title"));Text.Font=GameFont.Small;
            Widgets.Label(new Rect(0,42,rect.width,45),NinjaLocalization.T("NBT_Intro"));float left=rect.width*.54f;
            SelectPawn(new Rect(0,98,left-12,100),"NBT_Donor",donor,GentleBeastTransfer.Donors(map),p=>
                {donor=p;selectedBeast=GentleBeastTransfer.PreferredBinding(p)?.beast;if(vessel==p)vessel=null;if(sealer==p)sealer=null;bed=GentleBeastTransfer.Beds(map,p).FirstOrDefault();});
            SelectPawn(new Rect(0,210,left-12,100),"NBT_Vessel",vessel,GentleBeastTransfer.Vessels(map,donor),p=>{vessel=p;if(sealer==p)sealer=null;});
            SelectPawn(new Rect(0,322,left-12,100),"NBT_Sealer",sealer,GentleBeastTransfer.Sealers(map,donor,vessel),p=>sealer=p);
            Widgets.Label(new Rect(0,438,80,28),NinjaLocalization.T("NBT_Bed"));
            if(Widgets.ButtonText(new Rect(90,432,left-102,38),bed?.LabelShort??NinjaLocalization.T("NBT_Select")))
            {
                var list=GentleBeastTransfer.Beds(map,donor).Select(b=>new FloatMenuOption(b.LabelShort+" ("+b.Position.x+", "+b.Position.z+")",()=>bed=b)).ToList();
                if(list.Count==0)list.Add(new FloatMenuOption(NinjaLocalization.T("NBT_NoMedicalBed"),null));Find.WindowStack.Add(new FloatMenu(list));
            }
            var record=GentleBeastTransfer.FindBinding(donor,selectedBeast);
            float cost=BeastTransferRules.Cost(record?.tails??0)*Mathf.Max(0,NinjutsuBalance.S.chakraCost);
            Widgets.DrawMenuSection(new Rect(left,98,rect.width-left,372));
            string beastLabel=record==null?NinjaLocalization.T("NBT_Select"):JinchurikiHost.BindingLabel(donor,record);
            if(Widgets.ButtonText(new Rect(left+14,110,rect.width-left-28,42),NinjaLocalization.T("NBT_Beast",beastLabel)))
            {
                var list=GentleBeastTransfer.Bindings(donor).OrderBy(r=>r.tails).Select(r=>
                {
                    Pawn beast=r.beast;
                    return new FloatMenuOption(JinchurikiHost.BindingLabel(donor,r),()=>selectedBeast=beast);
                }).ToList();
                if(list.Count==0)list.Add(new FloatMenuOption(NinjaLocalization.T("NBT_NoneAvailable"),null));
                Find.WindowStack.Add(new FloatMenu(list));
            }
            Widgets.Label(new Rect(left+14,165,rect.width-left-28,88),NinjaLocalization.T("NBT_Estimate",sealer==null?"—":GentleBeastTransfer.Chance(sealer).ToStringPercent(),record==null?"—":cost.ToString("F0"),BeastTransferRules.ChannelTicks.ToStringTicksToPeriod()));
            Widgets.Label(new Rect(left+14,262,rect.width-left-28,78),NinjaLocalization.T("NBT_Factors",GentleBeastTransfer.Intellect(sealer),NinjaAttributes.NinjutsuLevel(sealer)));
            Widgets.Label(new Rect(left+14,349,rect.width-left-28,110),NinjaLocalization.T("NBT_Consequences"));
            string issue=GentleBeastTransfer.ValidateSelected(donor,vessel,sealer,bed,selectedBeast);
            GUI.color=issue==null?Color.green:Color.yellow;Widgets.Label(new Rect(0,488,rect.width,46),issue??NinjaLocalization.T("NBT_Ready"));GUI.color=Color.white;
            Widgets.Label(new Rect(0,538,rect.width-240,42),NinjaLocalization.T("NBT_Warning"));
            if(Widgets.ButtonText(new Rect(rect.width-220,540,220,42),NinjaLocalization.T("NBT_Begin"),true,true,issue==null))
                if(GentleBeastTransfer.Component(map).BeginSelected(donor,vessel,sealer,bed,selectedBeast))Close();
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    internal static class BeastTransferCancelGizmo
    {
        private static void Postfix(Pawn __instance,ref IEnumerable<Gizmo> __result)
        {
            var owner=GentleBeastTransfer.Component(__instance.Map);var s=owner?.For(__instance);if(s==null)return;
            var cancel=new Command_Action{defaultLabel=NinjaLocalization.T("NBT_Cancel"),defaultDesc=NinjaLocalization.T("NBT_Status",
                NinjaLocalization.T(s.PatientReady(s.donor)?"NBT_AtPlace":"NBT_Walking"),NinjaLocalization.T(s.PatientReady(s.vessel)?"NBT_AtPlace":"NBT_Walking"),
                NinjaLocalization.T(s.sealer.Position==s.sealerCell?"NBT_AtPlace":"NBT_Walking"),(s.elapsed/(float)BeastTransferRules.ChannelTicks).ToStringPercent())+"\n\n"+NinjaLocalization.T("NBT_Warning"),
                icon=TexCommand.DesirePower,action=()=>owner.Interrupted(s.id)};
            __result=__result.Concat(new[]{cancel});
        }
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class BeastTransferDamageInterrupt
    {
        private static void Postfix(Thing __instance,DamageWorker.DamageResult __result)
        {
            if(!(__instance is Pawn p)||__result==null||__result.totalDamageDealt<=0)return;
            var owner=GentleBeastTransfer.Component(p.Map);var s=owner?.For(p);
            if(s?.phase==BeastTransferPhase.Channeling)owner.Interrupted(s.id);
        }
    }
}
