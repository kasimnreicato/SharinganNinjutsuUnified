using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using LudeonTK;

namespace NinjutsuSystem
{
    public static class NinjaDebugCommands
    {
        public static Func<Pawn,bool> RefillOcular;
        public static Func<Pawn,bool> CompleteSusanoo;
        public static bool EnterCompleteSusanoo(Pawn pawn)=>Prefs.DevMode&&Usable(pawn)&&CompleteSusanoo?.Invoke(pawn)==true;
        private static string T(string id,params object[] args)=>NinjaLocalization.T("NCD_"+id,args);
        public static bool Usable(Pawn pawn)=>pawn?.health?.hediffSet!=null&&!pawn.Dead&&!pawn.Destroyed&&pawn.RaceProps?.Humanlike==true;
        private static List<Pawn> Selected()=>Find.Selector?.SelectedObjects.OfType<Pawn>().Where(Usable).Distinct().ToList()??new List<Pawn>();
        private static void Run(Func<Pawn,bool> operation)
        {
            if(!Prefs.DevMode)return;
            var selected=Selected();if(selected.Count==0){Messages.Message(T("SelectPawn"),MessageTypeDefOf.RejectInput,false);return;}
            int done=selected.Count(operation);Messages.Message(T("Done",done,selected.Count),MessageTypeDefOf.TaskCompletion,false);
        }
        internal static HediffComp_Chakra Chakra(Pawn pawn,bool grant=false)
        {
            if(!Usable(pawn))return null;
            var affinity=ChakraAffinityUtility.Ensure(pawn);
            if(grant&&affinity!=null)
            {
                affinity.noChakra=false;
                if(affinity.primary<0){affinity.primary=0;if(!affinity.innate.Contains(0))affinity.innate.Add(0);}
            }
            ChakraUtility.Ensure(pawn);return ChakraUtility.Comp(pawn);
        }
        public static bool RestoreChakra(Pawn pawn)
        {
            var c=Chakra(pawn);if(c==null)return false;c.chakra=c.Maximum;c.naturalEnergy=c.NaturalEnergyMaximum;return true;
        }
        public static bool RestoreBody(Pawn pawn)
        {if(!Usable(pawn))return false;var body=TaijutsuUtility.Ensure(pawn);if(body==null)return false;body.stamina=body.Maximum;return true;}
        public static bool RestoreEyes(Pawn pawn)=>Usable(pawn)&&RefillOcular?.Invoke(pawn)==true;
        public static bool RestoreBeast(Pawn pawn)
        {
            if(!Usable(pawn))return false;
            bool restored=false;
            foreach(var r in JinchurikiHost.Records(pawn))
            {
                r.reservoir.Initialize(r.tails);
                r.reservoir.bond.recharging=false;
                r.reservoir.energy=r.reservoir.Capacity(r.tails);
                restored=true;
            }
            return restored;
        }
        public static bool RestoreAll(Pawn pawn)
        {bool a=RestoreChakra(pawn),b=RestoreBody(pawn),c=RestoreEyes(pawn),d=RestoreBeast(pawn);return a||b||c||d;}
        public static bool AddChakra(Pawn pawn,float amount)
        {
            if(!ValidNumber(amount))return false;var c=Chakra(pawn,true);if(c==null)return false;
            c.DebugCapacity(c.TrainedCapacity+amount);c.chakra=c.Maximum;return true;
        }
        public static bool AddBody(Pawn pawn,float amount)
        {
            if(!Usable(pawn)||!ValidNumber(amount))return false;var b=TaijutsuUtility.Ensure(pawn);if(b==null)return false;
            b.strength=Mathf.Min(10000000,b.strength+amount);b.agility=Mathf.Min(10000000,b.agility+amount);b.endurance=Mathf.Min(10000000,b.endurance+amount);
            b.stamina=b.Maximum;TaijutsuUtility.Unlock(pawn);return true;
        }
        public static bool ValidNumber(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value)&&value>=0&&value<=10000000;
        public static bool SetParameters(Pawn pawn,float trained,float chakra,float natural,float strength,float agility,float endurance,float ninjutsu,float knowledge)
        {
            if(!Usable(pawn)||new[]{trained,chakra,natural,strength,agility,endurance,ninjutsu,knowledge}.Any(v=>!ValidNumber(v)))return false;
            var c=Chakra(pawn,trained>0||chakra>0||natural>0||knowledge>0||ninjutsu>0);var b=TaijutsuUtility.Ensure(pawn);if(b==null)return false;
            c?.DebugCapacity(trained);b.strength=strength;b.agility=agility;b.endurance=endurance;
            if(c!=null)c.natureMastery=Mathf.Min(NinjaAttributes.MaxLevel,ninjutsu)*NinjaAttributes.PointsPerLevel;c?.SetKnowledgeLevel(knowledge);
            if(c!=null){c.chakra=Mathf.Clamp(chakra,0,c.Maximum);c.naturalEnergy=Mathf.Clamp(natural,0,c.NaturalEnergyMaximum);}
            b.stamina=Mathf.Min(b.stamina,b.Maximum);
            TaijutsuUtility.Unlock(pawn);return true;
        }
        public static bool UnlockNatures(Pawn pawn)
        {
            var c=Chakra(pawn,true);if(c==null)return false;var a=ChakraAffinityUtility.Get(pawn);for(int i=0;i<5;i++)a.Unlock((ChakraNature)i,false);return true;
        }
        public static bool Learnable(string id)=>id!=null&&(id.StartsWith("NS_",StringComparison.Ordinal)&&!TaijutsuUtility.IsSkill(id)||id=="SC_FlyingRaijinMark");
        public static bool LearnAll(Pawn pawn)
        {
            if(!Usable(pawn)||pawn.abilities==null||!UnlockNatures(pawn))return false;
            var c=ChakraUtility.Comp(pawn);
            foreach(var def in DefDatabase<AbilityDef>.AllDefsListForReading.Where(d=>Learnable(d.defName)&&CloneCreationRules.Allowed(pawn,d.defName)))
            {c.DebugLearn(def.defName);pawn.abilities.GainAbility(def);}
            EightGatesTrainingUtility.Ensure(pawn);return true;
        }
        public static bool MasterKnown(Pawn pawn)
        {
            if(!Usable(pawn)||pawn.abilities==null)return false;
            var c=ChakraUtility.Comp(pawn);var levels=(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game));
            foreach(var a in pawn.abilities.AllAbilitiesForReading.Where(a=>a.def.defName.StartsWith("NS_")||a.def.defName.StartsWith("SC_")).ToList())
            {
                if(c!=null)c.DebugMaster(a.def.defName);else (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuPractice>(Current.Game)).DebugMaster(pawn,a.def.defName);
                if(NinjutsuCastLevel.Applies(a.def.defName))levels.Set(pawn,a.def.defName,5);
            }
            RasenganMastery.Sync(pawn);return true;
        }
        public static bool MaxBond(Pawn pawn)
        {
            if(!Usable(pawn))return false;var r=JinchurikiHost.Record(pawn);if(r==null)return false;
            var bond=r.reservoir.bond??(r.reservoir.bond=new BeastBondState());bond.Bind(pawn);
            bond.sealedTicks=Math.Max(bond.sealedTicks,BeastBondState.BondDays*BeastBondState.Day);bond.trust=100;bond.conversations=Math.Max(30,bond.conversations);bond.announcedStage=2;
            r.reservoir.rage=0;r.reservoir.ClearBondedRampage();return true;
        }
        public static bool ResetCooldowns(Pawn pawn)
        {if(!Usable(pawn)||pawn.abilities==null)return false;foreach(var a in pawn.abilities.AllAbilitiesForReading.Where(a=>a.def.defName.StartsWith("NS_")||a.def.defName.StartsWith("SC_")))a.ResetCooldown();return true;}

        [DebugAction("Ninjutsu","忍者参数面板 / Ninja parameter panel",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void OpenPanel()
        {
            if(!Prefs.DevMode)return;var selected=Selected();
            if(selected.Count==0){Messages.Message(T("SelectPawn"),MessageTypeDefOf.RejectInput,false);return;}
            if(selected.Count==1){Find.WindowStack.Add(new Window_NinjaDebug(selected[0]));return;}
            Find.WindowStack.Add(new FloatMenu(selected.Select(p=>new FloatMenuOption(p.LabelShortCap,()=>Find.WindowStack.Add(new Window_NinjaDebug(p)))).ToList()));
        }
        [DebugAction("Ninjutsu","须佐能乎进入满级阶段 / Enter complete Susanoo",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void Susanoo()=>Run(EnterCompleteSusanoo);
        [DebugAction("Ninjutsu","全部资源回满 / Refill all resources",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void Full()=>Run(RestoreAll);
        [DebugAction("Ninjutsu","查克拉回满 / Refill chakra",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void FullChakra()=>Run(RestoreChakra);
        [DebugAction("Ninjutsu","体力回满 / Refill stamina",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void FullBody()=>Run(RestoreBody);
        [DebugAction("Ninjutsu","瞳力回满 / Refill ocular power",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void FullEyes()=>Run(RestoreEyes);
        [DebugAction("Ninjutsu","尾兽查克拉回满 / Refill beast chakra",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void FullBeast()=>Run(RestoreBeast);
        [DebugAction("Ninjutsu","查克拉上限增加1000 / Chakra capacity +1000",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void BoostChakra()=>Run(p=>AddChakra(p,1000));
        [DebugAction("Ninjutsu","体术三项各增加100 / Body attributes +100",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void BoostBody()=>Run(p=>AddBody(p,100));
        [DebugAction("Ninjutsu","已学忍术满级 / Master known jutsu",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void Master()=>Run(MasterKnown);
        [DebugAction("Ninjutsu","学习所有忍术 / Learn all ninjutsu",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void Learn()=>Run(LearnAll);
        [DebugAction("Ninjutsu","尾兽好感与羁绊拉满 / Max beast bond",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void Bond()=>Run(MaxBond);
        [DebugAction("Ninjutsu","忍术冷却清零 / Reset jutsu cooldowns",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void Cooldowns()=>Run(ResetCooldowns);
        [DebugAction("Ninjutsu","解锁五种查克拉性质 / Unlock five natures",allowedGameStates=AllowedGameStates.PlayingOnMap)] public static void Natures()=>Run(UnlockNatures);
        [DebugAction("Ninjutsu","赋予融合血统 / Grant fused bloodline",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void GrantFusedBloodline()
        {
            if(!Prefs.DevMode)return;
            var selected=Selected();
            if(selected.Count==0){Messages.Message(T("SelectPawn"),MessageTypeDefOf.RejectInput,false);return;}
            var options=new List<FloatMenuOption>();
            foreach(var kind in NinjaBloodlineRules.FusedKinds)
            {
                var captured=kind;
                string label=DefDatabase<GeneDef>.GetNamedSilentFail(NinjaBloodlineRules.DefName(kind))?.LabelCap.ToString()??kind.ToString();
                options.Add(new FloatMenuOption(label,()=>{
                    int done=selected.Count(p=>BloodlineFusionRules.GrantBloodline(p,captured));
                    Messages.Message(T("Done",done,selected.Count),MessageTypeDefOf.TaskCompletion,false);
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }

    public sealed class Window_NinjaDebug : Window
    {
        private readonly Pawn pawn;private readonly float[] values=new float[8];private readonly string[] buffers=new string[8];
        public override Vector2 InitialSize=>new Vector2(730,755);
        private static string T(string key)=>NinjaLocalization.T("NCD_"+key);
        public Window_NinjaDebug(Pawn pawn)
        {this.pawn=pawn;forcePause=true;doCloseButton=true;absorbInputAroundWindow=true;closeOnClickedOutside=true;Read();}
        private void Read()
        {
            var c=ChakraUtility.Comp(pawn);var b=TaijutsuUtility.Get(pawn);
            float[] source={c?.TrainedCapacity??0,c?.chakra??0,c?.naturalEnergy??0,b?.strength??0,b?.agility??0,b?.endurance??0,NinjaAttributes.NinjutsuRating(pawn),NinjaAttributes.KnowledgePoints(pawn) / NinjaAttributes.PointsPerLevel};
            for(int i=0;i<8;i++){values[i]=source[i];buffers[i]=values[i].ToString(System.Globalization.CultureInfo.InvariantCulture);}
        }
        private void Act(Func<Pawn,bool> operation)
        {bool success=operation(pawn);Messages.Message(NinjaLocalization.T(success?"NCD_Applied":"NCD_Unavailable"),success?MessageTypeDefOf.TaskCompletion:MessageTypeDefOf.RejectInput,false);Read();}
        public override void DoWindowContents(Rect rect)
        {
            if(!Prefs.DevMode||!NinjaDebugCommands.Usable(pawn)){Close();return;}
            Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,rect.width,32),T("Title")+" — "+pawn.LabelShortCap);Text.Font=GameFont.Small;
            var c=ChakraUtility.Comp(pawn);var b=TaijutsuUtility.Get(pawn);
            Widgets.Label(new Rect(0,38,rect.width,44),NinjaLocalization.T("NCD_Resources",c?.chakra??0,c?.Maximum??0,b?.stamina??0,b?.Maximum??0));
            string[] labels={"Capacity","Chakra","Natural","Strength","Agility","Endurance","Control","Intellect"};float y=84;
            for(int i=0;i<8;i++,y+=31)
            {
                Widgets.Label(new Rect(0,y,rect.width-190,28),T(labels[i]));
                Widgets.TextFieldNumeric(new Rect(rect.width-180,y,180,27),ref values[i],ref buffers[i],0,i>=6?20:10000000);
            }
            if(Widgets.ButtonText(new Rect(0,y+4,rect.width,30),T("Apply")))Act(p=>NinjaDebugCommands.SetParameters(p,values[0],values[1],values[2],values[3],values[4],values[5],values[6],values[7]));y+=46;
            var actions=new[]{Tuple.Create("Full",(Func<Pawn,bool>)NinjaDebugCommands.RestoreAll),Tuple.Create("Eyes",(Func<Pawn,bool>)NinjaDebugCommands.RestoreEyes),
                Tuple.Create("AddChakra",(Func<Pawn,bool>)(p=>NinjaDebugCommands.AddChakra(p,1000))),Tuple.Create("AddBody",(Func<Pawn,bool>)(p=>NinjaDebugCommands.AddBody(p,100))),
                Tuple.Create("Learn",(Func<Pawn,bool>)NinjaDebugCommands.LearnAll),Tuple.Create("Master",(Func<Pawn,bool>)NinjaDebugCommands.MasterKnown),
                Tuple.Create("Bond",(Func<Pawn,bool>)NinjaDebugCommands.MaxBond),Tuple.Create("Beast",(Func<Pawn,bool>)NinjaDebugCommands.RestoreBeast),
                Tuple.Create("Cooldowns",(Func<Pawn,bool>)NinjaDebugCommands.ResetCooldowns),Tuple.Create("Natures",(Func<Pawn,bool>)NinjaDebugCommands.UnlockNatures),Tuple.Create("Susanoo",(Func<Pawn,bool>)NinjaDebugCommands.EnterCompleteSusanoo)};
            float width=(rect.width-10)/2;
            for(int i=0;i<actions.Length;i++)if(Widgets.ButtonText(new Rect(i%2*(width+10),y+i/2*34,width,29),T(actions[i].Item1)))Act(actions[i].Item2);
            Widgets.Label(new Rect(0,y+209,rect.width,48),T("Hint"));
        }
    }
}
