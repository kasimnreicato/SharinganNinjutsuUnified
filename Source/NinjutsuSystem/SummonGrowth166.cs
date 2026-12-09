using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class CompProperties_ContractGrowth166:HediffCompProperties
    {public CompProperties_ContractGrowth166(){compClass=typeof(HediffComp_ContractGrowth166);}}

    /// <summary>沿用旧Hediff类名与存档键，品阶、等级、经验、主人随原动物保存，无逐Tick组件。</summary>
    public sealed class HediffComp_ContractGrowth166:HediffComp
    {
        public int level=1,combatDay=-1;
        public float experience,combatToday;
        public AnimalTier tier;
        public bool tierAssigned226;
        public bool contractBound226;
        public float ratingScore226;
        public Pawn master;
        public float Next=>SummonTiers226.RequiredExperience(level);
        public void Assign(Pawn owner)
        {
            if(owner==null){Unbind();return;}
            float previous=tierAssigned226&&(contractBound226||master!=null)?SummonTiers226.Get(tier).healthFactor:1f;
            if(!tierAssigned226){tier=SummonTiers226.Evaluate(Pawn,out ratingScore226);tierAssigned226=true;}
            master=owner;contractBound226=true;
            float next=master!=null?SummonTiers226.Get(tier).healthFactor:1f;
            // 生命加成覆盖整个契约期，防止回收时最大生命骤降把动物杀死。
            // 首次加入契约同步放大既有伤势，保持受伤比例，避免重复签约免费治疗。
            if(next>previous)RescaleInjuries(next/previous);
            Pawn?.health?.hediffSet.DirtyCache();
        }
        public void Unbind()
        {
            if(!contractBound226&&master==null)return;
            float factor=tierAssigned226?SummonTiers226.Get(tier).healthFactor:1f;
            // 先缩小伤势，再移除生命倍率，避免解除契约造成一次瞬间致死检查。
            if(factor>1)RescaleInjuries(1f/factor);
            master=null;contractBound226=false;Pawn?.health?.hediffSet.DirtyCache();
        }
        void RescaleInjuries(float ratio)
        {
            if(Pawn?.health?.hediffSet==null||Math.Abs(ratio-1)<.00001f)return;
            var list=Pawn.health.hediffSet.hediffs;
            for(int i=list.Count-1;i>=0;i--)if(list[i] is Hediff_Injury injury)injury.Severity*=ratio;
        }
        public void AddExperience(float value,bool combat)
        {
            int maximum=SummonTiers226.MaximumLevel;
            if(!SummonTiers226.Positive(value)||level>=maximum)return;
            if(combat)
            {
                int day=AnimalContracts166.Now/60000;if(combatDay!=day){combatDay=day;combatToday=0;}
                float cap=SummonTiers226.Config.combatExperiencePerDay;
                if(SummonTiers226.Positive(cap))value=Math.Min(value,Math.Max(0,cap-combatToday));
                combatToday+=value;
            }
            experience=Math.Min(1e12f,experience+value);int previous=level;
            while(level<maximum&&experience>=Next){experience-=Next;level++;}
            if(level==maximum)experience=0;
            // 仅升级时刷新属性和绘制缓存，微量经验不会反复重建贴图。
            if(level!=previous){Pawn?.health?.hediffSet.DirtyCache();Pawn?.Drawer?.renderer?.SetAllGraphicsDirty();}
        }
        public override string CompLabelInBracketsExtra=>(tierAssigned226?tier+" · ":"")+"Lv."+level;
        public override string CompDescriptionExtra=>AnimalContracts166.T("TierDetails226",tier.ToString(),level,
            SummonGrowth166.Factor(Pawn,"damage").ToString("0.##"),SummonGrowth166.Factor(Pawn,"health").ToString("0.##"),
            SummonGrowth166.Factor(Pawn,"speed").ToString("0.###"),(SummonTiers226.Fraction(tier)*100).ToString("0.#"),master?.LabelShort??"—");
        public override void CompExposeData()
        {
            base.CompExposeData();Scribe_Values.Look(ref level,"level",1);Scribe_Values.Look(ref experience,"experience");
            Scribe_Values.Look(ref combatDay,"combatDay",-1);Scribe_Values.Look(ref combatToday,"combatToday");
            Scribe_Values.Look(ref tier,"animalTier226",AnimalTier.D);Scribe_Values.Look(ref tierAssigned226,"tierAssigned226");
            Scribe_Values.Look(ref ratingScore226,"ratingScore226");Scribe_References.Look(ref master,"master226");
            // 独立于引用保存绑定状态：主人引用失效时，仍能先安全换算伤势再归还动物。
            Scribe_Values.Look(ref contractBound226,"contractBound226");
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                level=Mathf.Clamp(level,1,SummonTiers226.MaximumLevel);
                if(!SummonTiers226.Nonnegative(experience))experience=0;
                experience=Math.Min(experience,1e12f);
                if(!SummonTiers226.Nonnegative(combatToday))combatToday=0;
                if(!Enum.IsDefined(typeof(AnimalTier),tier)){tier=AnimalTier.D;tierAssigned226=false;}
                if(master!=null)contractBound226=true;
                // 旧档的主人对应关系由契约GameComponent加载完成后统一补齐。
                SummonGrowth166.Invalidate(Pawn);
            }
        }
        public override void CompPostPostAdd(DamageInfo? dinfo){base.CompPostPostAdd(dinfo);SummonGrowth166.Invalidate(Pawn);}
        public override void CompPostPostRemoved(){base.CompPostPostRemoved();SummonGrowth166.Invalidate(Pawn);}
    }

    public static class SummonGrowth166
    {
        sealed class Cached{internal HediffComp_ContractGrowth166 value;}
        static readonly ConditionalWeakTable<Pawn,Cached> cache=new ConditionalWeakTable<Pawn,Cached>();
        static readonly ConditionalWeakTable<Pawn,Cached>.CreateValueCallback scan=Scan;
        static Cached Scan(Pawn pawn)
        {
            var result=new Cached();var list=pawn.health?.hediffSet?.hediffs;
            if(list!=null)for(int i=0;i<list.Count;i++)if((result.value=list[i].TryGetComp<HediffComp_ContractGrowth166>())!=null)break;
            return result;
        }
        /// <summary>包含无组件的负缓存；普通动物属性查询不会反复创建LINQ枚举。</summary>
        public static HediffComp_ContractGrowth166 Comp(Pawn pawn)=>pawn?.RaceProps?.Animal==true?cache.GetValue(pawn,scan).value:null;
        internal static void Invalidate(Pawn pawn){if(pawn!=null)cache.Remove(pawn);}
        public static void Ensure(Pawn pawn)
        {
            if(pawn?.health==null||pawn.RaceProps?.Animal!=true)return;
            if(Comp(pawn)==null)pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NS_ContractGrowth166"));
        }
        public static void Bind(AnimalContract166 c)
        {if(c?.animal==null)return;Ensure(c.animal);Comp(c.animal)?.Assign(c.owner);}
        public static int Level(Pawn pawn)=>Comp(pawn)?.level??1;
        public static AnimalTier Tier(Pawn pawn)=>Comp(pawn)?.tier??AnimalTier.D;
        public static string Description(Pawn pawn)
        {
            var c=Comp(pawn);return c==null?"":AnimalContracts166.T("TierGrowthLine226",c.tier.ToString(),c.level,
                c.level>=SummonTiers226.MaximumLevel?"MAX":c.experience.ToString("0")+"/"+c.Next.ToString("0"),
                (SummonTiers226.Fraction(c.tier)*100).ToString("0.#"));
        }
        public static float Factor(Pawn pawn,string kind)
        {
            var c=Comp(pawn);if(c==null)return 1f;var s=NinjutsuBalance.S;
            float perLevel=kind=="damage"?s.contractDamagePerLevel:kind=="speed"?s.contractSpeedPerLevel:s.contractHealthPerLevel;
            float growth=1+Math.Max(0,c.level-1)*perLevel;
            if(!c.tierAssigned226||kind=="speed")return growth;
            if(kind=="health"?!c.contractBound226&&c.master==null&&!AnimalContracts166.Marked(pawn):!AnimalContracts166.Marked(pawn))return growth;
            var rule=SummonTiers226.Get(c.tier);return growth*(kind=="damage"?rule.attackFactor:rule.healthFactor);
        }
        public static float DrawScale(Pawn pawn)
        {var c=Comp(pawn);return c?.tierAssigned226==true&&AnimalContracts166.Marked(pawn)?SummonTiers226.Get(c.tier).drawScale:1f;}
        public static float BodyScale(Pawn pawn)
        {var c=Comp(pawn);return c?.tierAssigned226==true&&AnimalContracts166.Marked(pawn)?SummonTiers226.Get(c.tier).bodyScale:1f;}
        static void Slider(Listing_Standard l,string key,ref float value,float min,float max,bool percent=true)
        {l.Label(AnimalContracts166.T(key)+"："+(percent?(value*100).ToString("0.0")+"%":value.ToString("0.0")));value=l.Slider(value,min,max);}
        public static void Settings(Listing_Standard l)
        {
            var s=NinjutsuBalance.S;l.Label(AnimalContracts166.T("TierGrowthHelp226",SummonTiers226.MaximumLevel,SummonTiers226.Config.combatExperiencePerDay));l.GapLine();
            Slider(l,"DamageGrowth",ref s.contractDamagePerLevel,0,.15f);Slider(l,"HealthGrowth",ref s.contractHealthPerLevel,0,.15f);Slider(l,"SpeedGrowth",ref s.contractSpeedPerLevel,0,.03f);
            Slider(l,"TimeExperience",ref s.contractTimeExperience,0,200,false);Slider(l,"CombatExperience",ref s.contractCombatExperience,0,2,false);
        }
    }
    public sealed class StatPart_ContractGrowth166:StatPart
    {
        public string kind="damage";
        public override void TransformValue(StatRequest req,ref float val){if(req.Thing is Pawn p&&p.RaceProps.Animal)val*=SummonGrowth166.Factor(p,kind);}
        public override string ExplanationPart(StatRequest req)=>req.Thing is Pawn p&&SummonGrowth166.Comp(p)!=null?AnimalContracts166.T("GrowthStat",SummonGrowth166.Level(p),(SummonGrowth166.Factor(p,kind)*100).ToString("0")):null;
    }
    [HarmonyPatch(typeof(Pawn),"get_HealthScale")]
    public static class ContractHealthGrowth166
    {public static void Postfix(Pawn __instance,ref float __result){if(__instance?.RaceProps.Animal==true)__result*=SummonGrowth166.Factor(__instance,"health");}}
    [HarmonyPatch(typeof(Pawn),"get_BodySize")]
    public static class ContractBodySize226
    {public static void Postfix(Pawn __instance,ref float __result){if(__instance?.RaceProps.Animal==true)__result*=SummonGrowth166.BodyScale(__instance);}}

    /// <summary>在统一伤害入口增强近战/投射物/能力；不再增强MeleeDamageFactor，避免近战双倍乘算。</summary>
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class ContractAttackPower226
    {
        public static void Prefix(Thing __instance,ref DamageInfo dinfo,out HediffComp_ContractGrowth166 __state)
        {
            // 伤害前保存敌对归属：致命命中可能直接销毁目标，伤害后再查会丢失经验。
            __state=dinfo.Instigator is Pawn source&&__instance is Pawn victim?ContractBattleGrowth166.Combatant(source,victim):null;
            if(dinfo.Amount<=0||dinfo.Def?.harmsHealth!=true||!(dinfo.Instigator is Pawn a)||a==__instance||a.RaceProps?.Animal!=true||SummonGrowth166.Comp(a)==null)return;
            dinfo.SetAmount(dinfo.Amount*SummonGrowth166.Factor(a,"damage"));
        }
        public static void Postfix(DamageWorker.DamageResult __result,HediffComp_ContractGrowth166 __state)
        {
            if(__state!=null&&__result!=null&&__result.totalDamageDealt>0)
                __state.AddExperience(SummonTiers226.Config.hitExperience+__result.totalDamageDealt*NinjutsuBalance.S.contractCombatExperience,true);
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.PostApplyDamage))]
    public static class ContractBattleGrowth166
    {
        internal static HediffComp_ContractGrowth166 Combatant(Pawn a,Pawn victim)
        {
            if(a?.Spawned!=true||a.Dead||a.RaceProps.Animal!=true||!AnimalContracts166.Marked(a)||victim==null)return null;
            var c=GameComponent_AnimalContracts166.Current?.Find(a);
            return c?.owner!=null&&!c.owner.Dead&&!c.owner.Destroyed&&victim.HostileTo(c.owner)?SummonGrowth166.Comp(a):null;
        }
        public static void Postfix(Pawn __instance,DamageInfo dinfo,float totalDamageDealt)
        {
            if(__instance.RaceProps.Animal&&AnimalContracts166.Marked(__instance))
            {
                var c=GameComponent_AnimalContracts166.Current?.Find(__instance);
                if(c!=null&&AnimalContracts166.Fatal(__instance))c.fatalPending=true;
            }
        }
    }
    /// <summary>仅当此次Kill确实使活敌人死亡才奖励；重复Kill、友伤和通灵兽撤退不奖励击杀。</summary>
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]
    public static class ContractKillExperience226
    {
        public struct Credit {internal HediffComp_ContractGrowth166 growth;internal float value;}
        public static void Prefix(Pawn __instance,DamageInfo? dinfo,out Credit __state)
        {
            __state=default;
            if(__instance.Dead||!(dinfo?.Instigator is Pawn a)||a.RaceProps.Animal!=true)return;
            __state.growth=ContractBattleGrowth166.Combatant(a,__instance);
            if(__state.growth!=null){var c=SummonTiers226.Config;__state.value=c.killExperience+Math.Max(0,__instance.kindDef?.combatPower??0)*c.killCombatPowerWeight;}
        }
        public static void Postfix(Pawn __instance,Credit __state)
        {if(__instance.Dead)__state.growth?.AddExperience(__state.value,true);}
    }
}
