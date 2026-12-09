using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public enum BeastChakraMode { Off, Chakra, Beast }
    public enum BeastFormTransition { None, Chakra, Cloak, Manifest, Human }
    public sealed class BeastBondState : IExposable
    {
        public const int Day=60000, EarlyDays=15, BondDays=45, TalkTicks=2500;
        public Pawn partner;
        public int sealedTicks, conversations, nextTalkTick=-1, announcedStage;
        public float trust;
        public BeastChakraMode mode;
        public bool cloak, transformed, recharging, earlyCycle,recoveryFatigue230;
        public bool autoTalk214=true;
        public BeastFormTransition transition;
        public int transitionTick;
        public bool transitionCommitted, transitionLarge;
        public bool Transitioning=>transition!=BeastFormTransition.None;
        public int TransitionDuration=>transition==BeastFormTransition.Manifest||transition==BeastFormTransition.Human?300:360;
        public float TransitionProgress=>Transitioning?Mathf.Clamp01(transitionTick/(float)TransitionDuration):0;
        public int Stage=>sealedTicks>=BondDays*Day&&trust>=90&&conversations>=30?2:
            sealedTicks>=EarlyDays*Day&&trust>=35&&conversations>=10?1:0;
        public int CloakStage => partner!=null&&Stage<2&&Scribe.mode==LoadSaveMode.Inactive?
            Mathf.Max(Stage,JinchurikiHost.CloakStage(partner)):Stage;
        public void Bind(Pawn host)
        {
            if(partner==host)return;
            partner=host;sealedTicks=conversations=announcedStage=0;trust=0;nextTalkTick=-1;recharging=earlyCycle=false;Stop();
        }
        public void Progress(int ticks)
        {if(ticks>0)sealedTicks=(int)System.Math.Min(int.MaxValue,(long)sealedTicks+ticks);}
        public bool CanTalk(int now)=>!Transitioning&&mode==BeastChakraMode.Off&&(nextTalkTick<0||now>=nextTalkTick);
        public bool CompleteTalk(int now)
        {
            if(!CanTalk(now))return false;
            conversations++;trust=Mathf.Min(100,trust+3.5f);nextTalkTick=now+Day;return true;
        }
        public float Capacity(int tails)
        {var p=BeastHostProfiles.Get(tails);return p==null?0:(Stage==1||earlyCycle?Mathf.Min(1200,p.Capacity*.3f):Stage>=2?p.Capacity*2f:p.Capacity)+BeastHostProfiles.CapacityBonus(tails);}
        public bool CanStart(BeastChakraMode wanted,float energy)=>wanted==BeastChakraMode.Chakra?
            CloakStage>=1&&energy>0:wanted==BeastChakraMode.Beast&&CloakStage>=2&&energy>0;
        public bool Start(BeastChakraMode wanted,float energy)
        {if(!CanStart(wanted,energy))return false;ApplyMode(wanted);CancelTransition();return true;}
        private void ApplyMode(BeastChakraMode wanted)
        {CarryCloak(wanted);earlyCycle=wanted==BeastChakraMode.Chakra&&Stage>=1;}
        internal void CarryCloak(BeastChakraMode wanted)
        {mode=wanted;cloak=wanted==BeastChakraMode.Beast;transformed=false;}
        public bool BeginMode(BeastChakraMode wanted,float energy)
        {
            if(Transitioning||!CanStart(wanted,energy)||mode==wanted&&!transformed)return false;
            transition=wanted==BeastChakraMode.Beast?BeastFormTransition.Cloak:BeastFormTransition.Chakra;
            transitionLarge=transformed;
            transitionTick=0;transitionCommitted=false;return true;
        }
        public bool BeginManifestation()
        {
            if(Transitioning||Stage<2||mode!=BeastChakraMode.Beast)return false;
            transition=transformed?BeastFormTransition.Human:BeastFormTransition.Manifest;
            transitionLarge=true;
            transitionTick=0;transitionCommitted=false;return true;
        }
        // Commit at 60%, while the opaque white/gold core fully covers the body.
        public bool TickTransition(float energy)
        {
            if(!Transitioning)return false;
            if(energy<=0){Stop();return true;}
            transitionTick++;bool changed=false;
            if(!transitionCommitted&&transitionTick>=TransitionDuration*3/5)
            {
                if(transition==BeastFormTransition.Manifest||transition==BeastFormTransition.Human)
                {
                    if(Stage<2||mode!=BeastChakraMode.Beast){CancelTransition();return false;}
                    transformed=transition==BeastFormTransition.Manifest;cloak=true;
                }
                else
                {
                    var wanted=transition==BeastFormTransition.Cloak?BeastChakraMode.Beast:BeastChakraMode.Chakra;
                    if(!CanStart(wanted,energy)){CancelTransition();return false;}
                    ApplyMode(wanted);
                }
                transitionCommitted=true;changed=true;
            }
            if(transitionTick>=TransitionDuration)CancelTransition();
            return changed;
        }
        public void CancelTransition(){transition=BeastFormTransition.None;transitionTick=0;transitionCommitted=transitionLarge=false;}
        public void Stop(){mode=BeastChakraMode.Off;cloak=transformed=false;CancelTransition();}
        public float Physical=>mode==BeastChakraMode.Off?1:transformed?7:mode==BeastChakraMode.Beast?3.3f:1.65f;
        public float Ninjutsu=>mode==BeastChakraMode.Off?1:transformed?4.5f:mode==BeastChakraMode.Beast?2.5f:1.4f;
        public float Speed=>mode==BeastChakraMode.Off?1:transformed?9:mode==BeastChakraMode.Beast?6:3;
        public float Incoming=>mode==BeastChakraMode.Off?1:transformed?.10f:mode==BeastChakraMode.Beast?.4f:.85f;
        public float DrainPerSecond=>mode==BeastChakraMode.Off?0:transformed?30:mode==BeastChakraMode.Beast?12:10;
        public void Exhaust()
        {if(Stage==1||earlyCycle)recharging=true;Stop();}
        public float Recover(int tails,float energy,int ticks)
        {
            float cap=Capacity(tails);energy=Mathf.Clamp(energy,0,cap);
            if(Stage==1||earlyCycle)
            {
                if(energy<=.0001f){recharging=true;Stop();}
                if(recharging)
                {
                    energy=Mathf.Min(cap,energy+cap*ticks/Day*(recoveryFatigue230?.5f:1));
                    if(energy>=cap-.0001f){energy=cap;recharging=false;}
                }
                return energy;
            }
            recharging=false;
            return Mathf.Min(cap,energy+BeastHostProfiles.Get(tails).Recovery*(Stage>=2?3:1)*ticks/60f*(recoveryFatigue230?.5f:1));
        }
        public void ExposeData()
        {
            Scribe_References.Look(ref partner,"partner");Scribe_Values.Look(ref sealedTicks,"sealedTicks");
            Scribe_Values.Look(ref conversations,"conversations");Scribe_Values.Look(ref trust,"trust");
            Scribe_Values.Look(ref autoTalk214,"autoTalk214",true);Scribe_Values.Look(ref nextTalkTick,"nextTalkTick",-1);Scribe_Values.Look(ref announcedStage,"announcedStage");
            Scribe_Values.Look(ref mode,"mode",BeastChakraMode.Off);Scribe_Values.Look(ref cloak,"cloak");
            Scribe_Values.Look(ref transformed,"transformed");Scribe_Values.Look(ref recharging,"recharging");
            Scribe_Values.Look(ref earlyCycle,"earlyCycle");
            Scribe_Values.Look(ref recoveryFatigue230,"beastRecoveryFatigue230");
            Scribe_Values.Look(ref transition,"formTransition",BeastFormTransition.None);
            Scribe_Values.Look(ref transitionTick,"formTransitionTick");
            Scribe_Values.Look(ref transitionCommitted,"formTransitionCommitted");
            Scribe_Values.Look(ref transitionLarge,"formTransitionLarge");
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                trust=Mathf.Clamp(trust,0,100);sealedTicks=System.Math.Max(0,sealedTicks);conversations=System.Math.Max(0,conversations);
                if(mode<BeastChakraMode.Off||mode>BeastChakraMode.Beast)Stop();
                cloak=mode==BeastChakraMode.Beast;if(!cloak)transformed=false;
                if(transformed&&Stage<2)transformed=false;
                if(transition<BeastFormTransition.None||transition>BeastFormTransition.Human||transitionTick<0||transitionTick>=TransitionDuration||
                    (transition==BeastFormTransition.Manifest||transition==BeastFormTransition.Human)&&Stage<2)
                    CancelTransition();
            }
        }
    }
}
