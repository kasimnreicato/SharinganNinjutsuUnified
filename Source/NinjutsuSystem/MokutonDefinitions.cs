using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public enum WoodArt { Buddha, Forest, FlowerForest, Dragon, Clone, DomeWall, Hands, Cutting, Burial, House, Houses, Creation, Golem, MaskShield, BeastSuppress, Cage, GreatForest, SilentBind, RegrowForest, Growth, Bridge, Fence, Repair, Sense, BuddhaAssault }
    public sealed class WoodArtDef : Def
    {
        public WoodArt art;
        public string branch;
        public NinjutsuGrade grade=NinjutsuGrade.B;
        public float costFraction=.2f, learningRequired=5000f, range=25f, radius=5f, damage=20f, health=300f, duration=1200f;
        public int cooldown=900, maxCount=1,effectInterval=30;
        public float fireDamageFactor=1.5f;
        public float coneAngle=55f,dotDamage=3f,drainFraction=.01f,maxDrainFraction=.1f;
        public int treeGrowthTicks=150,routeUnitLength=8,baseTreeCount=60;
        public float repairHealth=200f,repairMaxFraction=.5f;public bool optionalLifeArt;
        public List<float> repairLevels=new List<float>{1f,2f,4f,7f,12f};
        public List<float> plantGrowthLevels=new List<float>{.25f,.4f,.6f,.8f,1f};
        public List<float> treeHealthLevels=new List<float>{1f,1.15f,1.3f,1.5f,1.75f};
        public List<float> senseIntervalLevels=new List<float>{1f,.85f,.7f,.55f,.4f};
        public List<float> sizeLevels=new List<float>{1f,1.05f,1.1f,1.2f,1.3f};
        public int dotInterval=60,maxDotHits=8,attackCharges=3,assaultWaves=6;
        public int meleeInterval=75;public float meleeRadius=4f,assaultShake=.45f;
        public float sageDamage=1.3f,sageRadius=1.15f,sageHealth=1.2f,beastMultiplier=2f,susanooMultiplier=3f,armoredSusanooMultiplier=8f;
        public List<float> chargeLevels=new List<float>{1f,.92f,.84f,.76f,.65f};
        public bool requiresSage, lifeArt, sustainCaster=true;
        public string iconPath="Things/Items/HashiramaCells", entityTexture="Things/Building/Mokuton/Roots";
        public List<float> costLevels=new List<float>{1f,.95f,.9f,.85f,.8f};
        public List<float> powerLevels=new List<float>{1f,1.2f,1.45f,1.75f,2.1f};
        public List<float> radiusLevels=new List<float>{1f,1.1f,1.2f,1.35f,1.5f};
        public List<float> durationLevels=new List<float>{1f,1.2f,1.5f,1.8f,2.2f};
        public float At(List<float> values,int level)=>values==null||values.Count==0?1f:values[Mathf.Clamp(level-1,0,values.Count-1)];
    }
    public sealed class WoodRulesDef : Def
    {
        public float cellsCapacity=1.7f,cellsRecovery=1.5f,cellsHealing=3f, dragonDrain=.01f, creationWoodCost=.005f;
        public int maxClones=5,maxGiants=2,maxCreationCount=200,forestTreeLimit=160,pollenFadeTicks=180;
        public float maxForestRadius=18f;
    }
    public sealed class MokutonOriginExtension : DefModExtension
    { public bool innateWoodRelease; public bool grantWaterAndEarth=true; }
    public static class Mokuton
    {
        public const string Cells="SC_HashiramaCellsHediff", State="NS_MokutonBloodline", Native="NS_NativeMokuton";
        public static WoodArtDef Art(string id)=>string.IsNullOrEmpty(id)?null:DefDatabase<WoodArtDef>.GetNamedSilentFail(id);
        public static WoodRulesDef Rules=>DefDatabase<WoodRulesDef>.GetNamedSilentFail("NS_MokutonRules")??Fallback;
        private static readonly WoodRulesDef Fallback=new WoodRulesDef();
        public static bool HasCells(Pawn pawn)=>pawn?.health?.hediffSet?.hediffs.Exists(h=>h.def.defName==Cells)==true;
        public static bool NativeTalent(Pawn pawn)=>pawn?.health?.hediffSet?.hediffs.Exists(h=>h.def.defName==Native)==true||
            NinjaBloodlines.HasNativeMokutonBloodline(pawn)||
            pawn?.kindDef?.GetModExtension<MokutonOriginExtension>()?.innateWoodRelease==true||pawn?.def?.GetModExtension<MokutonOriginExtension>()?.innateWoodRelease==true;
        public static bool Eligible(Pawn pawn,out string reason)
        {
            reason=null;
            if(pawn?.health==null){reason="MW_NoPawn".Translate();return false;}
            if(NativeTalent(pawn))return true;
            var affinity=ChakraAffinityUtility.Get(pawn);
            if(affinity==null||!affinity.Knows(ChakraNature.Water)||!affinity.Knows(ChakraNature.Earth))
            {reason="MW_RequireNatures".Translate();return false;}
            if(!HasCells(pawn)&&!NinjaBloodlines.HasHashiramaCompat(pawn)){reason="MW_RequireCells".Translate();return false;}
            return true;
        }
        public static int Level(Pawn pawn,string id)=>1+NinjutsuGrowth.Stage(ChakraUtility.Comp(pawn)?.Mastery(id=="NS_WoodBuddhaAssault"?"NS_WoodBuddha":id)??0f);
        public static QualityCategory Quality(int level)=>new[]{QualityCategory.Normal,QualityCategory.Good,QualityCategory.Excellent,QualityCategory.Masterwork,QualityCategory.Legendary}[Mathf.Clamp(level-1,0,4)];
        public static float CapacityFactor(Pawn pawn)=>HasCells(pawn)?Config.CellsCapacity:1f;
        public static float RecoveryFactor(Pawn pawn)=>HasCells(pawn)?Config.CellsRecovery:1f;
        public static MokutonSettings Config=>NinjutsuMod.Settings?.mokuton??DefaultSettings;
        private static readonly MokutonSettings DefaultSettings=new MokutonSettings();
        private static readonly HashSet<Pawn> Refreshing=new HashSet<Pawn>();
        public static void Refresh(Pawn pawn)
        {
            if(pawn?.health?.hediffSet==null||!Refreshing.Add(pawn))return;
            try
            {
                if(NativeTalent(pawn))
                {
                    var extension=pawn.kindDef?.GetModExtension<MokutonOriginExtension>()??pawn.def.GetModExtension<MokutonOriginExtension>();
                    if(extension?.grantWaterAndEarth!=false)
                    {var affinity=ChakraAffinityUtility.Ensure(pawn);if(affinity!=null){affinity.noChakra=false;affinity.Unlock(ChakraNature.Water,false);affinity.Unlock(ChakraNature.Earth,false);ChakraUtility.Ensure(pawn);}}
                }
                if(!Eligible(pawn,out _))return;
                var def=DefDatabase<HediffDef>.GetNamedSilentFail(State);
                if(def!=null&&!pawn.health.hediffSet.HasHediff(def))pawn.health.AddHediff(def);
            }
            finally{Refreshing.Remove(pawn);}
        }
    }
    public sealed class HediffCompProperties_Mokuton : HediffCompProperties
    { public HediffCompProperties_Mokuton(){compClass=typeof(HediffComp_Mokuton);} }
    public sealed class HediffComp_Mokuton : HediffComp
    {
        public override string CompLabelInBracketsExtra=>Mokuton.Eligible(parent.pawn,out _)?"MW_Active".Translate().ToString():"MW_Inactive".Translate().ToString();
        public override string CompTipStringExtra=>Mokuton.Eligible(parent.pawn,out string reason)?"MW_BloodlineHelp".Translate().ToString():reason;
        public override void CompPostTick(ref float severityAdjustment){if(parent.pawn.IsHashIntervalTick(600))Mokuton.Refresh(parent.pawn);}
        public override void CompExposeData(){base.CompExposeData();if(Scribe.mode==LoadSaveMode.PostLoadInit)LongEventHandler.ExecuteWhenFinished(()=>Mokuton.Refresh(parent.pawn));}
    }
}
