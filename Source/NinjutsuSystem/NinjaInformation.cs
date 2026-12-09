using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [StaticConstructorOnStartup]
    public class Dialog_NinjaInformation : Window
    {
        private readonly Pawn pawn;
        private Vector2 scroll;
        private int tab;
        private string search="";
        private readonly MokutonWindowState woodState=new MokutonWindowState();
        private static readonly Texture2D Fill=SolidColorMaterials.NewSolidColorTexture(new Color(.18f,.58f,.85f));
        private static readonly Texture2D Back=SolidColorMaterials.NewSolidColorTexture(new Color(.05f,.09f,.14f));
        public override Vector2 InitialSize=>new Vector2(780,740);
        public Dialog_NinjaInformation(Pawn pawn) {this.pawn=pawn;doCloseX=true;closeOnClickedOutside=false;absorbInputAroundWindow=false;}
        private static string T(string key,params object[] args)=>NinjaLocalization.T("NUI_"+key,args);
        public override void DoWindowContents(Rect r)
        {
            if(pawn==null)return;
            Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,r.width-165,36),NinjaLocalization.T("NAR_116665B9018D",pawn.LabelShort));Text.Font=GameFont.Small;
            if (Widgets.ButtonText(new Rect(r.width - 149, 2, 110, 29), "NG_Open".Translate())) NinjaGuide.Open(pawn);
            string[] tabs={"Overview","Natures","Body","Techniques","Tactics","Wood"};
            for(int i=0;i<tabs.Length;i++) {Rect b=new Rect(i*r.width/tabs.Length,46,r.width/tabs.Length-5,32);if(Widgets.ButtonText(b,T(tabs[i]))) {tab=i;scroll=Vector2.zero;}if(tab==i)Widgets.DrawHighlightSelected(b);}
            Rect body=new Rect(0,90,r.width,r.height-90);
            if(tab==5)MokutonUI.Draw(pawn,body,woodState);else if(tab==4)CloneBattleUI.Draw(pawn,body,ref scroll);else if(tab==3)DrawMastery(body);else if(tab==2)DrawBody(body);else if(tab==1)DrawNatures(body);else DrawOverview(body);
            Text.Font=GameFont.Small;Text.Anchor=TextAnchor.UpperLeft;
        }
        private void Card(Rect r,string title,string text,string tip=null)
        {
            Widgets.DrawAltRect(r);Widgets.Label(new Rect(r.x+12,r.y+8,r.width-24,26),title);
            Widgets.Label(new Rect(r.x+12,r.y+38,r.width-24,r.height-42),text);
            if(!string.IsNullOrEmpty(tip))NinjaTooltip167.Region(r,tip);
        }
        private static void Bar(Rect r,string label,float progress)
        {
            Widgets.FillableBar(r,Mathf.Clamp01(progress),Fill,Back,false);Text.Anchor=TextAnchor.MiddleCenter;Widgets.Label(r,label);Text.Anchor=TextAnchor.UpperLeft;
        }
        private void DrawOverview(Rect r)
        {
            var affinity=ChakraAffinityUtility.Get(pawn);var chakra=ChakraUtility.Comp(pawn);var body=TaijutsuUtility.Get(pawn);
            Rect outer=r;float contentHeight=1040f;Widgets.BeginScrollView(outer,ref scroll,new Rect(0,0,r.width-18,contentHeight));r=new Rect(0,0,r.width-18,contentHeight);
            float y=r.y;
            NinjaAttributeCards.Draw(new Rect(0, y, r.width, NinjaAttributeCards.Height), pawn, ID);
            y += NinjaAttributeCards.Height + 12f;
            if(chakra!=null && affinity?.HasNoChakra!=true) {
                Bar(new Rect(0,y,r.width,30),T("ChakraValue",chakra.chakra,chakra.Maximum),chakra.chakra/Mathf.Max(1,chakra.Maximum));y+=38;
                Widgets.Label(new Rect(0,y,r.width,26),T("ChakraTraining",chakra.TrainedToday,chakra.RecoveryPerDay));y+=32;
                Card(new Rect(0,y,r.width,154),NinjaLocalization.T("NCT_Title"),ChakraTrainingRules.Summary(pawn, includeTrainingValues: false),NinjaLocalization.T("NCT_Help"));y+=162;
                if(Widgets.ButtonText(new Rect(0,y,r.width,30),NinjaLocalization.T("NTR_Title")))DailyTraining.Open(pawn);y+=38;
                if(SageModeUtility.KnownOrActive(pawn)){Bar(new Rect(0,y,r.width,26),T("NaturalValue",chakra.naturalEnergy,chakra.NaturalEnergyMaximum),chakra.naturalEnergy/Mathf.Max(1,chakra.NaturalEnergyMaximum));y+=34;}
            } else {Widgets.Label(new Rect(0,y,r.width,28),T("NoChakra"));y+=36;}
            if(body!=null){Bar(new Rect(0,y,r.width,30),T("StaminaValue",body.stamina,body.Maximum),body.stamina/body.Maximum);y+=38;}
            string learning=affinity?.HasNoChakra==true
                ? NinjaLocalization.T("NTR_BodyUnlockHelp")
                : T("Skills",NinjaAttributes.NinjutsuLevel(pawn),NinjaAttributes.Knowledge(pawn));
            if(affinity?.HasNoChakra!=true){var max=NinjaRankUtility.MaximumGrade(pawn);learning+="\n"+T("LearnGrade",max);
                if(max<NinjutsuGrade.S){var next=(NinjutsuGrade)((int)max+1);learning+="\n"+T("NextGrade",next,NinjaRankUtility.RequiredProficiency(next),NinjaRankUtility.RequiredKnowledge(next));}}
            Card(new Rect(0,y,r.width,118),T("Learning"),learning,T("LearningHelp"));y+=126;
            string nature=affinity==null||affinity.HasNoChakra?T("NoNature"):T("MainNature",NatureUtility.Label((ChakraNature)affinity.primary))+"\n"+T("KnownNatures",string.Join(" / ",affinity.innate.Concat(affinity.acquired).Select(n=>NatureUtility.Label((ChakraNature)n))));
            Card(new Rect(0,y,r.width,92),T("Natures"),nature,T("NatureHelp"));y+=100;
            int gate=EightGatesTrainingUtility.CurrentGate(pawn);
            Card(new Rect(0,y,r.width,92),T("Gates"),gate==0?T("GateInactive"):T("GateActive",gate,TaijutsuUtility.GateDrain(gate,pawn)),T("GateHelp"));y+=100;
            Text.Font=GameFont.Tiny;Widgets.Label(new Rect(0,y,r.width,42),T("HoverHelp"));Text.Font=GameFont.Small;
            if(Prefs.DevMode && affinity!=null && Widgets.ButtonText(new Rect(0,r.yMax-32,r.width,30),NinjaLocalization.T("NAR_589B6F8C2E5C")))ChakraAffinityCommands.OpenDevelopmentMenu(pawn);
            Widgets.EndScrollView();
        }
        private void DrawNatures(Rect r)
        {
            var a=ChakraAffinityUtility.Get(pawn);
            if(a==null||a.HasNoChakra){Widgets.Label(r,T("NoNature"));return;}
            Widgets.Label(new Rect(0,r.y,r.width,28),T("MainNature",NatureUtility.Label((ChakraNature)a.primary)));
            Widgets.Label(new Rect(0,r.y+32,r.width,30),T("NatureTraining",a.trainingNature<0?NinjaLocalization.T("NCT_MainPractice"):NatureUtility.Label((ChakraNature)a.trainingNature)));
            float y=r.y+76;
            for(int i=0;i<5;i++) {
                var nature=(ChakraNature)i;bool known=a.Knows(nature);bool native=a.innate.Contains(i);a.studies.TryGetValue(i,out float study);
                string title=NatureUtility.Label(nature)+(i==a.primary?" · "+T("Primary"):"");
                string state=known?T(native?"Innate":"Acquired"):T("NatureNeed",ChakraAffinityRules.RequiredNinjutsu(a.KnownCount));
                Rect card=new Rect(0,y,r.width,80);Widgets.DrawAltRect(card);
                Widgets.Label(new Rect(12,y+8,180,26),title);Widgets.Label(new Rect(195,y+8,r.width-207,26),state);
                float progress=known?a.Practice(nature):study/Mathf.Max(1,ChakraAffinityRules.RequiredStudy(a.KnownCount));
                Bar(new Rect(12,y+42,r.width-24,22),T(known?"Practice":"Study",Mathf.Clamp01(progress)*100),progress);
                NinjaTooltip167.Region(card,known?T("NatureStats",ChakraAffinityRules.Cost(native,a.acquired.IndexOf(i),a.Practice(nature)),NatureUtility.Power(pawn,nature)):T("NatureHelp"));y+=88;
            }
            Widgets.Label(new Rect(0,y+8,r.width,48),T("CounterChain"));NinjaTooltip167.Region(new Rect(0,y+8,r.width,48),NinjaLocalization.T("NAR_15C62173F6F2"));
        }
        private void DrawBody(Rect r)
        {
            var b=TaijutsuUtility.Get(pawn);if(b==null)return;
            Bar(new Rect(0,r.y,r.width,28),T("StaminaValue",b.stamina,b.Maximum),b.stamina/b.Maximum);
            Widgets.Label(new Rect(0,r.y+36,r.width-165,48),NinjaLocalization.T("NTR_Used",b.dailySpent.Sum())+"\n"+NinjaLocalization.T("NCT_Directions"));
            NinjaTooltip167.Region(new Rect(0,r.y+36,r.width-165,48),DailyTraining.Summary(pawn));
            if (Widgets.ButtonText(new Rect(r.width-160,r.y+36,160,30),NinjaLocalization.T("NTR_Title"))) DailyTraining.Open(pawn);
            Card(new Rect(0,r.y+92,r.width,88),T("BodyBonus"),T("BodyStats",b.DamageFactor,b.AttackSpeedFactor,b.WalkSpeedFactor,b.DodgeBonus*100),T("BodyHelp"));
            float y=r.y+194;
            for(int i=0;i<TaijutsuUtility.Skills.Length;i++) {
                var def=DefDatabase<AbilityDef>.GetNamedSilentFail(TaijutsuUtility.Skills[i]);bool learned=def!=null&&pawn.abilities?.GetAbility(def)!=null;
                float requirementX = r.width * .38f;
                Widgets.Label(new Rect(12,y,requirementX-18,25),def?.LabelCap??TaijutsuUtility.Skills[i]);
                Widgets.Label(new Rect(requirementX,y,r.width-requirementX-12,25),
                    learned?T("Unlocked"):TaijutsuUtility.LearningRequirement(pawn, TaijutsuUtility.Skills[i]));
                y+=28;
            }
            Widgets.DrawLineHorizontal(0,y+6,r.width);y+=20;
            Widgets.Label(new Rect(0,y,r.width,28),T("GateTable"));y+=30;
            bool gatesLearned = EightGatesTrainingUtility.HasLearned(pawn);
            for(int gate=1;gate<=8;gate++) {
                bool active=EightGatesTrainingUtility.CurrentGate(pawn)==gate;
                string state=!gatesLearned?NinjaLocalization.T("NAR_GatesUnlearned"):active?T("Active"):b.stamina>=TaijutsuUtility.GateRequirements[gate]?T("Available"):T("NotEnough");
                Widgets.Label(new Rect(12,y,110,24),T("GateNumber",gate));Widgets.Label(new Rect(132,y,200,24),T("GateThreshold",TaijutsuUtility.GateRequirements[gate]));GUI.color=!gatesLearned?new Color(.75f,.75f,.75f):active?new Color(.35f,.75f,1f):b.stamina>=TaijutsuUtility.GateRequirements[gate]?new Color(.5f,.85f,.55f):new Color(.75f,.75f,.75f);Widgets.Label(new Rect(345,y,r.width-357,24),state);GUI.color=Color.white;
                NinjaTooltip167.Region(new Rect(0,y,r.width,24),(gatesLearned?string.Empty:NinjaLocalization.T("NAR_GatesNeedLearning")+"\n")+T("GateCosts",TaijutsuUtility.GateRequirements[gate]*.25f,TaijutsuUtility.GateDrain(gate,pawn)));y+=25;
            }
            Text.Font=GameFont.Tiny;Widgets.Label(new Rect(0,y+8,r.width,44),T("DeathGate"));Text.Font=GameFont.Small;
        }
        private void DrawMastery(Rect r)
        {
            search=Widgets.TextField(new Rect(0,r.y,r.width,30),search);
            if(string.IsNullOrEmpty(search)) {Text.Font=GameFont.Tiny;GUI.color=new Color(1,1,1,.45f);Widgets.Label(new Rect(8,r.y+5,r.width-16,22),T("Search"));GUI.color=Color.white;Text.Font=GameFont.Small;}
            Rect outer=new Rect(0,r.y+42,r.width,r.height-42);float width=r.width-18;
            var abilities=(pawn.abilities?.AllAbilitiesForReading??Enumerable.Empty<Ability>()).Where(a=>(a.def.defName.StartsWith("NS_")||a.def.defName.StartsWith("SC_")) && (string.IsNullOrEmpty(search)||a.def.LabelCap.ToString().IndexOf(search,System.StringComparison.OrdinalIgnoreCase)>=0)).OrderBy(a=>a.def.label).ToList();
            Widgets.BeginScrollView(outer,ref scroll,new Rect(0,0,width,Mathf.Max(1,abilities.Count*96)));float y=0;
            foreach(var ability in abilities) {
                string id=ability.def.defName;bool grows=NinjutsuGrowth.Included(id);float value=MasteryUtility.Value(pawn,id);
                Rect row=new Rect(0,y,width,90);Widgets.DrawAltRect(row);
                if(ability.def.uiIcon!=null)GUI.DrawTexture(new Rect(10,y+10,32,32),ability.def.uiIcon);
                Widgets.Label(new Rect(52,y+7,width-64,26),ability.def.LabelCap);
                Text.Font=GameFont.Tiny;Widgets.Label(new Rect(52,y+34,width-64,23),Metrics(ability));Text.Font=GameFont.Small;
                if(grows)Bar(new Rect(52,y+63,width-64,18),MasteryUtility.Rank(value)+" · "+(value*100).ToString("0")+"%",value);
                NinjaTooltip167.Region(row,ability.def.description+(grows?"\n\n"+T("GrowthEffect")+" "+GrowthEffect(id):""));y+=96;
            }
            if(abilities.Count==0)Widgets.Label(new Rect(8,8,width-16,40),T("NoTechniques"));Widgets.EndScrollView();
        }
        private string GrowthEffect(string id)
        {
            if(NinjutsuGrowth.ChargeOnly(id))return T("ChargeGrowth");
            if(NinjutsuGrowth.Mental(id))return T("DurationGrowth",NinjutsuGrowth.Duration(pawn,id));
            if(id=="NS_MysticalPalm")return ResearchHealing156.Description(pawn);
            if(id=="NS_SageMode")return T("SageGrowth",NinjutsuGrowth.SageIntake(pawn));
            if(id=="NS_BodyFlicker")return T("DistanceGrowth");
            return T("AttackGrowth");
        }
        private string Metrics(Ability a)
        {
            string id=a.def.defName;var parts=new List<string>();float cost=MasteryUtility.ActualCost(pawn,id);
            if(TaijutsuUtility.IsSkill(id)) {var comp=a.comps.OfType<CompAbilityEffect_Taijutsu>().FirstOrDefault();if(comp!=null)parts.Add(T("StaminaCost",comp.Cost));}
            else if(cost>0)parts.Add(T("ChakraCost",cost));
            float range=a.verb?.EffectiveRange??0;if(range>1.5f)parts.Add(T("Range",range));
            if(NinjutsuGrowth.Attack(id))parts.Add(T("Power",MasteryUtility.PowerFactor(pawn,id)));
            else if(id=="NS_MysticalPalm")parts.Add(ResearchHealing156.Description(pawn));
            else if(NinjutsuGrowth.Mental(id))parts.Add(T("DurationGrowth",NinjutsuGrowth.Duration(pawn,id)));
            else if(id=="NS_SageMode")parts.Add(T("SageGrowth",NinjutsuGrowth.SageIntake(pawn)));
            float charge=MasteryUtility.ActualChargeSeconds(pawn,id);if(charge>0)parts.Add(T(
                TaijutsuUtility.IsSkill(id)||id=="SC_Asakujaku"||id=="SC_Hirudora"||id=="SC_Sekizo"||id=="SC_NightGuy"
                    ? "BodyCharge" : "Charge",charge));
            float cooldown=MasteryUtility.ActualCooldownSeconds(pawn,id);if(cooldown<=0)cooldown=a.def.cooldownTicksRange.min/60f;if(cooldown>0)parts.Add(T("Cooldown",cooldown));
            if(parts.Count==0)parts.Add(T("SpecialAbility"));return string.Join(" · ",parts);
        }
    }
}
