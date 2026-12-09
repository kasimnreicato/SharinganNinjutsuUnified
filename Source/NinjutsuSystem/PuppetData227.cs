using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public enum PuppetTier227 { Basic, Intermediate, Human, SixPaths }
    public enum PuppetPath227 { Deva, Asura, Human, Animal, Preta, Naraka }
    public sealed class PuppetConfigDef227:Def
    {
        public int maximumLevel=20;public float experiencePerDay=300f;
        public float woodArmorFactor=1f,steelArmorFactor=1f,plasteelArmorFactor=1f,sixArmorFactor=1.25f;
        public float baseHealth=1.25f;public List<string> rinneganGenes=new List<string>{"SC_Rinnegan","Rinnegan"};
    }
    public sealed class PuppetRecipe227:DefModExtension
    {public PuppetTier227 tier;public bool repair,upgrade;public bool corpse;}
    public sealed class PuppetVesselProperties227:DefModExtension
    {public PuppetTier227 tier;public bool broken;}
    public sealed class CompProperties_Puppeteer227:HediffCompProperties
    {public CompProperties_Puppeteer227(){compClass=typeof(HediffComp_Puppeteer227);}}
    public sealed class HediffComp_Puppeteer227:HediffComp
    {
        public int level=1;public float experience;
        public int Capacity=>6+(level>=7?2:0)+(level>=14?2:0)+(level>=20?2:0);
        public float Next=>100+25*(level-1);
        public void Earn(float xp){if(xp<=0||float.IsNaN(xp)||float.IsInfinity(xp))return;experience+=xp;while(level<Puppets227.Config.maximumLevel&&experience>=Next){experience-=Next;level++;}if(level>=Puppets227.Config.maximumLevel)experience=0;}
        public override string CompLabelInBracketsExtra=>"Lv."+level+" · "+Capacity+"点";
        public override string CompDescriptionExtra=>"操控容量："+Capacity+"点。初/中/高级占2/3/6点；六道为独立6席。经验 "+experience.ToString("0")+"/"+Next+"\n傀儡每击杀一个敌对目标，傀儡师获得 "+Puppets227.KillExperience233.ToString("0")+" 点经验。";
        public override void CompExposeData(){base.CompExposeData();Scribe_Values.Look(ref level,"level",1);Scribe_Values.Look(ref experience,"experience");if(Scribe.mode==LoadSaveMode.PostLoadInit){level=Mathf.Clamp(level,1,20);if(float.IsNaN(experience)||float.IsInfinity(experience)||experience<0)experience=0;}}
    }
    public sealed class CompProperties_Puppet227:HediffCompProperties
    {public CompProperties_Puppet227(){compClass=typeof(HediffComp_Puppet227);}}
    /// <summary>资料随原Pawn序列化。卷轴和损坏件只转移实例，不复制眼睛、能力、装备或人物数据。</summary>
    public sealed class HediffComp_Puppet227:HediffComp
    {
        public PuppetTier227 tier;public PuppetPath227 path;public Pawn master;public ThingDef material;
        public bool wanted,online,pendingBreak,discarding;internal bool packing,pullAttempted230;
        internal int nextSixTargetSearch;
        public int activatedAt,nextSync;public int presentationVersion,appearanceVersion229;internal int nextFollow;internal IntVec3 lastMasterPosition=IntVec3.Invalid;public string reason="未绑定",sourceName,sourceId;public Faction sourceFaction;
        public List<AbilityDef> mirrored=new List<AbilityDef>();public List<AbilityDef> inherited=new List<AbilityDef>();
        // 被损坏部位移除的特异器官独立保存在这里；仍在身上的器官不重复深存档。
        public List<Hediff> repairOrgans=new List<Hediff>();
        public override string CompLabelInBracketsExtra=>Puppets227.TierName(tier)+" · "+(online?"已连线":reason);
        public override string CompDescriptionExtra=>"主人："+(master?.LabelShort??"未绑定")+"\n材质："+(material?.LabelCap??"无")+"\n"+(tier==PuppetTier227.SixPaths?"阴阳黑棒无线接收 · "+Puppets227.PathName(path):"查克拉线半径："+Puppets227.Range(tier)+"格")+"\n来源："+(sourceName??"机关构架")+"\n"+(online?"正在接受操控":reason);
        public override void CompPostPostAdd(DamageInfo? dinfo){base.CompPostPostAdd(dinfo);Puppets227.Invalidate(Pawn);Puppets227.EnsureDrawComp(Pawn);GameComponent_Puppets227.Current?.Register(Pawn);}
        public override void CompPostPostRemoved(){Puppets227.Invalidate(Pawn);base.CompPostPostRemoved();}
        public override void CompExposeData()
        {
            base.CompExposeData();Scribe_Values.Look(ref tier,"tier");Scribe_Values.Look(ref path,"path");Scribe_References.Look(ref master,"master");Scribe_Defs.Look(ref material,"material");
            Scribe_Values.Look(ref wanted,"wanted");Scribe_Values.Look(ref pendingBreak,"pendingBreak");Scribe_Values.Look(ref activatedAt,"activatedAt");Scribe_Values.Look(ref presentationVersion,"puppetPresentationVersion228");Scribe_Values.Look(ref appearanceVersion229,"puppetNativeAppearance229");
            Scribe_Values.Look(ref sourceName,"sourceName");Scribe_Values.Look(ref sourceId,"sourceId");Scribe_References.Look(ref sourceFaction,"sourceFaction");Scribe_Collections.Look(ref mirrored,"mirroredAbilities",LookMode.Def);Scribe_Collections.Look(ref inherited,"inheritedAbilities",LookMode.Def);
            Scribe_Collections.Look(ref repairOrgans,"damagedSpecialOrgans227",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.ResolvingCrossRefs||Scribe.mode==LoadSaveMode.PostLoadInit){repairOrgans??=new List<Hediff>();repairOrgans.RemoveAll(h=>h?.def==null);foreach(var h in repairOrgans)h.pawn=Pawn;}
            if(Scribe.mode==LoadSaveMode.PostLoadInit){mirrored??=new List<AbilityDef>();inherited??=new List<AbilityDef>();mirrored.RemoveAll(a=>a==null);inherited.RemoveAll(a=>a==null);tier=(PuppetTier227)Mathf.Clamp((int)tier,0,3);path=(PuppetPath227)Mathf.Clamp((int)path,0,5);online=false;nextSync=0;Puppets227.Invalidate(Pawn);Puppets227.EnsureDrawComp(Pawn);}
        }
    }
    public static class Puppets227
    {
        sealed class Entry{internal HediffComp_Puppet227 value;}
        static readonly ConditionalWeakTable<Pawn,Entry> cache=new ConditionalWeakTable<Pawn,Entry>();
        static readonly ConditionalWeakTable<Pawn,Entry>.CreateValueCallback scan=Scan;
        static Entry Scan(Pawn p){var e=new Entry();var hs=p.health?.hediffSet?.hediffs;if(hs!=null)for(int i=0;i<hs.Count;i++)if((e.value=hs[i].TryGetComp<HediffComp_Puppet227>())!=null)break;return e;}
        public static HediffComp_Puppet227 Profile(Pawn p)=>p==null?null:cache.GetValue(p,scan).value;
        internal static void Invalidate(Pawn p){if(p!=null)cache.Remove(p);}
        static readonly PuppetConfigDef227 fallback=new PuppetConfigDef227();
        public static PuppetConfigDef227 Config=>DefDatabase<PuppetConfigDef227>.GetNamedSilentFail("NS_PuppetConfig227")??fallback;
        public static HediffComp_Puppeteer227 Operator(Pawn p)=>p?.health?.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_Puppeteer227"))?.TryGetComp<HediffComp_Puppeteer227>();
        public const float KillExperience233 = 100f;

        public static HediffComp_Puppeteer227 OperatorForHostileKill(Pawn puppet, Pawn victim)
        {
            var master = Profile(puppet)?.master;
            if (master == null || master.Dead || master.Destroyed || master.Faction != Faction.OfPlayer ||
                puppet.Faction != master.Faction || victim == null || victim == puppet || !victim.HostileTo(master))
                return null;
            return Operator(master);
        }
        public static bool Qualified(Pawn p)=>p?.Faction==Faction.OfPlayer&&p.RaceProps.Humanlike&&Profile(p)==null&&(Operator(p)!=null||p.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_PuppetControl227"))!=null);
        public static bool HasRinnegan(Pawn p)
        {
            if(p?.health?.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("SC_RinneganHediff"))==true)return true;
            return p?.genes?.GenesListForReading.Any(g=>g.Active&&(Config.rinneganGenes.Contains(g.def.defName)||g.def.defName.IndexOf("Rinnegan",StringComparison.OrdinalIgnoreCase)>=0))==true;
        }
        public static bool SixReceiver(Pawn p){var d=Profile(p);return d?.tier==PuppetTier227.SixPaths&&d.master!=null&&HasRinnegan(d.master);}
        public static bool IsSixPaths(Pawn pawn) => Profile(pawn)?.tier == PuppetTier227.SixPaths;
        /// <summary>只有同图在线的六道能经黑棒调用主人的资源。其他角色使用自己的池。</summary>
        public static Pawn ResourceOwner(Pawn caster)
        {
            var link = Profile(caster);
            if (link?.tier != PuppetTier227.SixPaths) return caster;
            Pawn master = link.master;
            return link.online && caster.Spawned && master?.Spawned == true && !master.Dead &&
                !master.Downed && !master.InMentalState && caster.Map == master.Map ? master : null;
        }
        public static string TierName(PuppetTier227 t)=>t==PuppetTier227.Basic?"初级":t==PuppetTier227.Intermediate?"中级":t==PuppetTier227.Human?"高级人傀儡":"六道傀儡";
        public static string PathName(PuppetPath227 p)=>new[]{"天道","修罗道","人间道","畜生道","饿鬼道","地狱道"}[(int)p];
        public static int Cost(PuppetTier227 t)=>t==PuppetTier227.Basic?2:t==PuppetTier227.Intermediate?3:t==PuppetTier227.Human?6:0;
        public static bool TierAllowed(Pawn master,PuppetTier227 tier)=>tier==PuppetTier227.Basic||tier==PuppetTier227.SixPaths||(Operator(master)?.level??1)>=(tier==PuppetTier227.Intermediate?7:14);
        public static int Range(PuppetTier227 t)=>t==PuppetTier227.Basic?10:t==PuppetTier227.Intermediate?15:t==PuppetTier227.Human?25:int.MaxValue;
        public static bool InRange(Pawn owner,IntVec3 position,Map map,PuppetTier227 tier)=>owner?.Spawned==true&&owner.Map==map&&(tier==PuppetTier227.SixPaths||owner.Position.DistanceToSquared(position)<=Range(tier)*Range(tier));
        public static bool Ready(Pawn p)=>Qualified(p)&&p.Spawned&&!p.Dead&&!p.Downed&&!p.InMentalState&&p.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness)>.15f;
        public static void EnsureDrawComp(Pawn p){if(p?.AllComps!=null&&!p.AllComps.Any(c=>c is CompPuppetLink)){var c=new CompPuppetLink{parent=p};c.Initialize(new CompProperties{compClass=typeof(CompPuppetLink)});p.AllComps.Add(c);}}
        public static void Shutdown(Pawn p,string reason)
        {
            var d=Profile(p);if(d==null)return;d.reason=reason;
            var def=DefDatabase<HediffDef>.GetNamed("NS_PuppetShutdown227");
            if(d.online||!p.health.hediffSet.HasHediff(def)){d.online=false;p.jobs?.StopAll();p.pather?.StopDead();if(p.drafter!=null)p.drafter.Drafted=false;if(!p.health.hediffSet.HasHediff(def))p.health.AddHediff(def);}
        }
        public static void Online(Pawn p)
        {
            var d=Profile(p);if(d==null)return;var h=p.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_PuppetShutdown227"));
            d.online=true;d.reason="已连线";if(h!=null)p.health.RemoveHediff(h);
        }
        public static HediffComp_Puppet227 Make(Pawn p,PuppetTier227 tier,ThingDef material)
        {
            var def=DefDatabase<HediffDef>.GetNamed("NS_PuppetBody227");var h=p.health.hediffSet.GetFirstHediffOfDef(def)??p.health.AddHediff(def);var d=h.TryGetComp<HediffComp_Puppet227>();d.tier=tier;d.material=material;if(d.inherited.Count==0&&p.abilities!=null)d.inherited=p.abilities.AllAbilitiesForReading.Select(a=>a.def).ToList();
            if(tier==PuppetTier227.SixPaths&&d.presentationVersion==0&&p.playerSettings!=null)
            {
                p.playerSettings.hostilityResponse=HostilityResponseMode.Attack;
                d.presentationVersion=1;
            }
            p.needs?.AddOrRemoveNeedsAsAppropriate();RemoveNeeds(p);p.workSettings?.EnableAndInitialize();p.mindState?.mentalStateHandler?.Reset();EnsureDrawComp(p);GameComponent_Puppets227.Current?.Register(p);Shutdown(p,"未激活");return d;
        }
        public static void RemoveNeeds(Pawn p)
        {
            if(p?.needs==null||p.needs.AllNeeds.Count==0)return;
            foreach(var need in p.needs.AllNeeds.ToArray())need.OnNeedRemoved();
            p.needs.AllNeeds.Clear();p.needs.MiscNeeds.Clear();p.needs.BindDirectNeedFields();
        }
        public static void Template(Pawn p,PuppetTier227 tier)
        {
            if(tier==PuppetTier227.SixPaths)return;int combat=tier==PuppetTier227.Basic?5:tier==PuppetTier227.Intermediate?10:15,other=tier==PuppetTier227.Basic?0:tier==PuppetTier227.Intermediate?5:10;
            if(p.skills!=null)foreach(var skill in p.skills.skills){skill.Level=skill.def==SkillDefOf.Melee||skill.def==SkillDefOf.Shooting?combat:other;skill.passion=Passion.None;skill.xpSinceLastLevel=0;}
        }
        public static float Armor(Pawn p,StatDef stat)
        {
            var d=Profile(p);if(d==null)return 0;var material=d.material??ThingDefOf.Steel;var s=stat==StatDefOf.ArmorRating_Sharp?StatDefOf.StuffPower_Armor_Sharp:stat==StatDefOf.ArmorRating_Blunt?StatDefOf.StuffPower_Armor_Blunt:StatDefOf.StuffPower_Armor_Heat;
            float f=d.tier==PuppetTier227.Basic?Config.woodArmorFactor:d.tier==PuppetTier227.Intermediate?Config.steelArmorFactor:d.tier==PuppetTier227.Human?Config.plasteelArmorFactor:Config.sixArmorFactor;
            float armor=material.GetStatValueAbstract(s)*f;
            return float.IsNaN(armor)||float.IsInfinity(armor)?0:Mathf.Max(0,armor);
        }
        public static float HealthFactor(Pawn p)
        {
            var d=Profile(p);if(d==null)return 1;float factor=1;var stats=d.material?.stuffProps?.statFactors;if(stats!=null)foreach(var s in stats)if(s.stat==StatDefOf.MaxHitPoints){factor=s.value;break;}
            float health=factor*Config.baseHealth;
            return float.IsNaN(health)||float.IsInfinity(health)||health<=0?1f:health;
        }
        /// <summary>修复保留原眼部和能力对象；只恢复结构损伤，绝不重生成Pawn。</summary>
        public static void RestoreStructure(Pawn p)
        {
            var keep=p.health.hediffSet.hediffs.Where(h=>!(h is Hediff_Injury)&&!(h is Hediff_MissingPart)&&h.def.defName!="NS_PuppetShutdown227").ToList();
            var data=Profile(p);if(data!=null)keep.AddRange(data.repairOrgans);
            foreach(var h in p.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().ToList())p.health.RestorePart(h.Part,checkStateChange:false);
            foreach(var h in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())h.Heal(h.Severity);
            foreach(var h in keep)if(!p.health.hediffSet.hediffs.Contains(h))p.health.AddHediff(h,h.Part);
            data?.repairOrgans.RemoveAll(h=>p.health.hediffSet.hediffs.Contains(h));
            p.health.hediffSet.DirtyCache();
        }
        public static void Open(Pawn master)=>Find.WindowStack.Add(new Window_Puppets227(master));
    }
    public sealed class StatPart_PuppetArmor227:StatPart
    {
        public override void TransformValue(StatRequest req,ref float val){if(req.Thing is Pawn p&&Puppets227.Profile(p)!=null)val+=Puppets227.Armor(p,parentStat);}
        public override string ExplanationPart(StatRequest req)=>req.Thing is Pawn p&&Puppets227.Profile(p)!=null?"傀儡材质防护：+"+Puppets227.Armor(p,parentStat).ToStringPercent():null;
    }
}
