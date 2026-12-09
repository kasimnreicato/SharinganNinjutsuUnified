using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class MokutonSettings : IExposable
    {
        public float damage=1f,cost=1f,health=1f,duration=1f,cellsCapacity=-1f,cellsRecovery=-1f,cellsHealing=-1f,dragonDrain=-1f,creationCoefficient=-1f;
        public int maxClones=-1,maxGiants=-1,maxCreationCount=-1,forestTreeLimit=-1,visualQuality=1;
        public float forestRadius=-1f,pollenDuration=1f;
        public bool cloneWork=true,lifeArts=true,npcAI=true;
        public float CellsCapacity=>cellsCapacity<0f?Mokuton.Rules.cellsCapacity:cellsCapacity;
        public float CellsRecovery=>cellsRecovery<0f?Mokuton.Rules.cellsRecovery:cellsRecovery;
        public float CellsHealing=>cellsHealing<0f?Mokuton.Rules.cellsHealing:cellsHealing;
        public float DragonDrain=>dragonDrain<0f?Mokuton.Rules.dragonDrain:dragonDrain;
        public float CreationCoefficient=>creationCoefficient<0f?Mokuton.Rules.creationWoodCost:creationCoefficient;
        public int MaxClones=>maxClones<0?Mokuton.Rules.maxClones:maxClones;
        public int MaxGiants=>maxGiants<0?Mokuton.Rules.maxGiants:maxGiants;
        public int MaxCreationCount=>maxCreationCount<0?Mokuton.Rules.maxCreationCount:maxCreationCount;
        public int ForestTreeLimit=>forestTreeLimit<0?Mokuton.Rules.forestTreeLimit:forestTreeLimit;
        public float ForestRadius=>forestRadius<0?Mokuton.Rules.maxForestRadius:forestRadius;
        public void ExposeData()
        {
            Scribe_Values.Look(ref damage,"damage",1f);Scribe_Values.Look(ref cost,"cost",1f);Scribe_Values.Look(ref health,"health",1f);Scribe_Values.Look(ref duration,"duration",1f);
            Scribe_Values.Look(ref cellsCapacity,"cellsCapacity",-1f);Scribe_Values.Look(ref cellsRecovery,"cellsRecovery",-1f);Scribe_Values.Look(ref cellsHealing,"cellsHealing",-1f);
            Scribe_Values.Look(ref dragonDrain,"dragonDrain",-1f);Scribe_Values.Look(ref creationCoefficient,"creationCoefficient",-1f);
            Scribe_Values.Look(ref maxClones,"maxClones",-1);Scribe_Values.Look(ref maxGiants,"maxGiants",-1);Scribe_Values.Look(ref maxCreationCount,"maxCreationCount",-1);Scribe_Values.Look(ref forestTreeLimit,"forestTreeLimit",-1);
            Scribe_Values.Look(ref forestRadius,"forestRadius",-1f);Scribe_Values.Look(ref pollenDuration,"pollenDuration",1f);Scribe_Values.Look(ref visualQuality,"visualQuality",1);
            Scribe_Values.Look(ref cloneWork,"cloneWork",true);Scribe_Values.Look(ref lifeArts,"lifeArts",true);Scribe_Values.Look(ref npcAI,"npcAI",true);
        }
        public void Draw(Listing_Standard l)
        {
            l.Label("MW_SettingsHelp".Translate());
            NinjutsuMod.SettingSection(l,"NUI_WoodBalance");
            Slider(l,"MW_Damage",ref damage,.1f,5f);Slider(l,"MW_Cost",ref cost,.1f,2f);Slider(l,"MW_Health",ref health,.1f,5f);Slider(l,"MW_Duration",ref duration,.1f,5f);
            l.GapLine();NinjutsuMod.SettingSection(l,"NUI_WoodCells");
            Override(l,"MW_CellsCapacity",ref cellsCapacity,CellsCapacity,1f,5f);Override(l,"MW_CellsRecovery",ref cellsRecovery,CellsRecovery,1f,5f);Override(l,"MW_CellsHealing",ref cellsHealing,CellsHealing,1f,10f);
            l.GapLine();NinjutsuMod.SettingSection(l,"NUI_WoodSummons");
            Integer(l,"MW_CloneLimit",ref maxClones,MaxClones,1,20);Integer(l,"MW_GiantLimit",ref maxGiants,MaxGiants,1,5);
            l.CheckboxLabeled("MW_CloneWork".Translate(),ref cloneWork);
            l.GapLine();NinjutsuMod.SettingSection(l,"NUI_WoodField");
            Override(l,"MW_ForestRadius",ref forestRadius,ForestRadius,3f,24f);Integer(l,"MW_TreeLimit",ref forestTreeLimit,ForestTreeLimit,10,300);
            Slider(l,"MW_PollenDuration",ref pollenDuration,.25f,3f);Override(l,"MW_DragonDrain",ref dragonDrain,DragonDrain,.001f,.05f);
            l.GapLine();NinjutsuMod.SettingSection(l,"NUI_WoodProduction");
            Override(l,"MW_CreationCost",ref creationCoefficient,CreationCoefficient,.001f,.02f);Integer(l,"MW_CreationLimit",ref maxCreationCount,MaxCreationCount,1,500);
            l.CheckboxLabeled("MW_LifeArts".Translate(),ref lifeArts);
            l.GapLine();
            NinjutsuMod.SettingSection(l,"NUI_WoodAIAndEffects");
            l.CheckboxLabeled("MW_NpcAI".Translate(),ref npcAI);
            l.Label("MW_VisualQuality".Translate()+": "+visualQuality);visualQuality=Mathf.RoundToInt(l.Slider(visualQuality,0,2));
        }
        private static void Slider(Listing_Standard l,string key,ref float value,float min,float max){l.Label(key.Translate()+": "+value.ToString("0.###"));value=l.Slider(value,min,max);}
        private static void Override(Listing_Standard l,string key,ref float value,float actual,float min,float max){float next=actual;Slider(l,key,ref next,min,max);if(!Mathf.Approximately(next,actual))value=next;}
        private static void Integer(Listing_Standard l,string key,ref int value,int actual,int min,int max){l.Label(key.Translate()+": "+actual);int next=Mathf.RoundToInt(l.Slider(actual,min,max));if(next!=actual)value=next;}
    }
}
