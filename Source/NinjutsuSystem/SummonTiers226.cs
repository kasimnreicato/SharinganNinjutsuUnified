using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    /// <summary>品阶在签约时确定；成长不改变保存的品阶。</summary>
    public enum AnimalTier { D, C, B, A, S, SS, SSS }
    /// <summary>由XML配置的单品阶属性。</summary>
    public sealed class SummonTierRule226
    {
        public AnimalTier tier;
        public float minimumScore;
        public float attackFactor=1f, healthFactor=1f, drawScale=1f, bodyScale=1f;
        public float chakraFraction=.02f;
    }
    /// <summary>全局评级和经验曲线；评级只在签约/迁移时计算。</summary>
    public sealed class SummonTierConfigDef226 : Def
    {
        public List<SummonTierRule226> tiers=new List<SummonTierRule226>();
        public int maximumLevel=100;
        public float experienceBase=100f, experienceStep=25f, experienceExponent=1f;
        public float hitExperience=1f, killExperience=50f, killCombatPowerWeight=.1f;
        public float combatExperiencePerDay=2000f;
        public float combatPowerWeight=1f, meleeDpsWeight=6f, bodySizeWeight=30f;
        public float marketValueRootWeight=2f, rangedAbilityScore=100f;
        Dictionary<AnimalTier,SummonTierRule226> rules;
        /// <summary>XML列表只转换一次；属性热点按品阶字典读取，不反复遍历配置。</summary>
        public IReadOnlyDictionary<AnimalTier,SummonTierRule226> TierRules
        {
            get
            {
                if(rules==null)
                {
                    rules=new Dictionary<AnimalTier,SummonTierRule226>();
                    if(tiers!=null)foreach(var rule in tiers)if(rule!=null)rules[rule.tier]=rule;
                }
                return rules;
            }
        }
        public override void ResolveReferences(){base.ResolveReferences();rules=null;}
        public override IEnumerable<string> ConfigErrors()
        {
            foreach(string error in base.ConfigErrors())yield return error;
            if(maximumLevel<1||maximumLevel>1000)yield return "maximumLevel必须为1至1000";
            var seen=new HashSet<AnimalTier>();
            if(tiers!=null)foreach(var r in tiers)
            {
                if(r==null||!Enum.IsDefined(typeof(AnimalTier),r.tier)||!seen.Add(r.tier)){yield return "品阶缺失、重复或不合法";continue;}
                if(!SummonTiers226.Positive(r.attackFactor)||!SummonTiers226.Positive(r.healthFactor)||!SummonTiers226.Positive(r.drawScale)||!SummonTiers226.Positive(r.bodyScale)||!SummonTiers226.Positive(r.chakraFraction)||r.chakraFraction>1||!SummonTiers226.Nonnegative(r.minimumScore))yield return "品阶倍率、阈值或消耗不合法: "+r.tier;
            }
            if(seen.Count!=7)yield return "必须配置全部七个品阶";
            if(!SummonTiers226.Positive(experienceBase)||!SummonTiers226.Nonnegative(experienceStep)||!SummonTiers226.Positive(experienceExponent))yield return "经验曲线参数必须有限且合法";
        }
    }
    /// <summary>可附加在动物ThingDef/PawnKindDef上。fixedTier=-1为自动评级，0至6为D至SSS。</summary>
    public sealed class SummonTierExtension226 : DefModExtension
    {public int fixedTier=-1;public float extraScore;}

    public static class SummonTiers226
    {
        static readonly SummonTierRule226[] fallback={
            Rule(AnimalTier.D,0,1,.02f,1,1),Rule(AnimalTier.C,70,1.5f,.04f,1,1),
            Rule(AnimalTier.B,160,2.2f,.06f,1,1),Rule(AnimalTier.A,300,3.3f,.08f,1,1),
            Rule(AnimalTier.S,500,4.8f,.10f,1.25f,1.10f),Rule(AnimalTier.SS,1100,7f,.15f,1.375f,1.20f),
            Rule(AnimalTier.SSS,2200,10f,.20f,1.5f,1.30f)};
        static readonly SummonTierConfigDef226 defaults=new SummonTierConfigDef226();
        static SummonTierRule226 Rule(AnimalTier tier,float score,float factor,float cost,float draw,float body)
            =>new SummonTierRule226{tier=tier,minimumScore=score,attackFactor=factor,healthFactor=factor,chakraFraction=cost,drawScale=draw,bodyScale=body};
        public static bool Positive(float x)=>x>0&&!float.IsNaN(x)&&!float.IsInfinity(x);
        public static bool Nonnegative(float x)=>x>=0&&!float.IsNaN(x)&&!float.IsInfinity(x);
        public static SummonTierConfigDef226 Config=>DefDatabase<SummonTierConfigDef226>.GetNamedSilentFail("NS_SummonTiers226")??defaults;
        public static int MaximumLevel=>Mathf.Clamp(Config.maximumLevel,1,1000);
        public static SummonTierRule226 Get(AnimalTier tier)
        {
            int index=Mathf.Clamp((int)tier,0,6);
            if(Config.TierRules.TryGetValue((AnimalTier)index,out var r)&&r.attackFactor>=1&&r.healthFactor>=1&&r.drawScale>=1&&r.bodyScale>=1&&
               Positive(r.attackFactor)&&Positive(r.healthFactor)&&Positive(r.drawScale)&&Positive(r.bodyScale)&&Positive(r.chakraFraction)&&r.chakraFraction<=1&&Nonnegative(r.minimumScore))return r;
            return fallback[index];
        }
        /// <summary>不使用增强后的BodySize、DPS或市场Stat，避免重新签约时评级自我放大。</summary>
        public static AnimalTier Evaluate(Pawn animal,out float score)
        {
            score=0;if(animal?.RaceProps?.Animal!=true)return AnimalTier.D;
            var cfg=Config;var ext=animal.kindDef?.GetModExtension<SummonTierExtension226>()??animal.def.GetModExtension<SummonTierExtension226>();
            float power=Math.Max(0,animal.kindDef?.combatPower??0),dps=0,weight=0;
            var tools=animal.def.tools;
            if(tools!=null)foreach(var tool in tools)
            {
                if(tool==null||!Positive(tool.cooldownTime)||!Positive(tool.chanceFactor)||!Nonnegative(tool.power))continue;
                dps+=tool.power/tool.cooldownTime*tool.chanceFactor;weight+=tool.chanceFactor;
            }
            if(weight>0)dps/=weight;
            float body=Math.Max(0,animal.RaceProps.baseBodySize),market=animal.def.GetStatValueAbstract(StatDefOf.MarketValue);
            float special=0;var verbs=animal.def.Verbs;
            if(verbs!=null)foreach(var verb in verbs)if(verb!=null&&verb.range>3&&verb.defaultProjectile!=null){special=cfg.rangedAbilityScore;break;}
            score=Math.Max(power*cfg.combatPowerWeight,dps*cfg.meleeDpsWeight+body*cfg.bodySizeWeight)+(float)Math.Sqrt(Math.Max(0,market))*cfg.marketValueRootWeight+special+(ext?.extraScore??0);
            if(!Nonnegative(score))score=0;
            if(ext!=null&&ext.fixedTier>=0&&ext.fixedTier<=6)return (AnimalTier)ext.fixedTier;
            AnimalTier result=AnimalTier.D;for(int i=1;i<=6;i++)if(score>=Get((AnimalTier)i).minimumScore)result=(AnimalTier)i;
            return result;
        }
        /// <summary>下一级经验曲线；double中间值与上限避免溢出。</summary>
        public static float RequiredExperience(int level)
        {
            var c=Config;double value=(c.experienceBase+c.experienceStep*Math.Max(0,level-1))*Math.Pow(Math.Max(1,level),c.experienceExponent-1f);
            return double.IsNaN(value)||value<1?100f:(float)Math.Min(1e9,value);
        }
        public static float Fraction(AnimalTier tier)=>Mathf.Clamp(Get(tier).chakraFraction,.0001f,1f);
        public static float ChakraCost(Pawn summoner,AnimalTier tier)
        {
            var c=ChakraUtility.PaymentComp(summoner);return c==null||!Positive(c.Maximum)?float.PositiveInfinity:c.Maximum*Fraction(tier);
        }
        public static bool CanConsumeChakraForSummon(Pawn summoner,AnimalTier tier)
        {
            var c=ChakraUtility.PaymentComp(summoner);float cost=ChakraCost(summoner,tier);
            return c!=null&&Positive(cost)&&Nonnegative(c.chakra)&&c.chakra+.0001f>=cost;
        }
        /// <summary>
        /// 以个人查克拉上限计费，从个人当前池扣除；不重复乘全局消耗、不透支或借尾兽池。
        /// 成功部署后才调用本入口，部署前置失败不扣费。
        /// </summary>
        public static bool TryConsumeChakraForSummon(Pawn summoner,AnimalTier tier)
        {
            if(!CanConsumeChakraForSummon(summoner,tier))return false;
            var c=ChakraUtility.PaymentComp(summoner);float cost=ChakraCost(summoner,tier);
            c.Spend(cost);SageModeUtility.SpendNaturalEnergyForNinjutsu(summoner,cost);return true;
        }
    }
}
