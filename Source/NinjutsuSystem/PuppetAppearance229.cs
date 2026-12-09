using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    /// <summary>使用独立的傀儡PawnKind，身体直接使用原种族Def，保留HAR头身、尾巴、耳朵、发型及服装接口。</summary>
    [StaticConstructorOnStartup]
    public static class PuppetAppearance229
    {
        const string Prefix="NS_PuppetKind_";
        static readonly Dictionary<ThingDef,PawnKindDef> kinds=new Dictionary<ThingDef,PawnKindDef>();
        static readonly MethodInfo Copy=AccessTools.Method(typeof(object),"MemberwiseClone");
        static PuppetAppearance229()
        {
            foreach(var race in Sources.ToArray())Kind(race);
            var speed=StatDefOf.MoveSpeed;speed.parts??=new List<StatPart>();
            if(!speed.parts.Any(p=>p is StatPart_PuppetSpeed229))speed.parts.Add(new StatPart_PuppetSpeed229{parentStat=speed});
        }
        public static IEnumerable<ThingDef> Sources=>DefDatabase<ThingDef>.AllDefsListForReading
            .Where(d=>d.race?.Humanlike==true&&d.race.body!=null&&d.defName!="NS_PuppetMechanismRace"&&DefDatabase<PawnKindDef>.AllDefsListForReading.Any(k=>k.race==d))
            .OrderBy(d=>d==ThingDefOf.Human?0:1).ThenBy(d=>d.label);
        public static bool IsKind(PawnKindDef kind)=>kind?.defName=="NS_PuppetFrame227"||kind?.defName?.StartsWith(Prefix,StringComparison.Ordinal)==true;
        public static PawnKindDef Kind(ThingDef race)
        {
            if(race?.race?.Humanlike!=true||race.defName=="NS_PuppetMechanismRace")race=ThingDefOf.Human;
            if(kinds.TryGetValue(race,out var result))return result;
            var template=DefDatabase<PawnKindDef>.GetNamed("NS_PuppetFrame227");
            if(race==ThingDefOf.Human){kinds[race]=template;return template;}
            string name=Prefix+race.defName+"_Frame";result=DefDatabase<PawnKindDef>.GetNamedSilentFail(name);
            if(result==null)
            {
                result=(PawnKindDef)Copy.Invoke(template,null);result.defName=name;result.label="机关傀儡（"+race.LabelCap+"）";result.race=race;result.shortHash=0;
                DefGenerator.AddImpliedDef(result);
                // 有些版本在静态构造前已经分配短哈希；维护原版的占用集合，避免与其他生成Def冲突。
                if(template.shortHash!=0)
                {
                    var occupied=new HashSet<ushort>(DefDatabase<PawnKindDef>.AllDefsListForReading.Select(d=>d.shortHash));
                    ushort h=(ushort)(GenText.StableStringHash(name)%65535);while(h==0||occupied.Contains(h))h++;result.shortHash=h;
                    var table=AccessTools.Field(typeof(ShortHashGiver),"takenHashesPerDeftype")?.GetValue(null) as Dictionary<Type,HashSet<ushort>>;
                    if(table!=null&&table.TryGetValue(typeof(PawnKindDef),out var set))set.Add(h);
                    AccessTools.Method(typeof(DefDatabase<PawnKindDef>),"InitializeShortHashDictionary")?.Invoke(null,null);
                }
            }
            kinds[race]=result;return result;
        }
        public static void RestoreNative(Pawn p,bool fresh)
        {
            var data=Puppets227.Profile(p);if(data==null)return;
            bool old=p.def.defName=="NS_PuppetMechanismRace";
            Map map=p.Map;IntVec3 cell=p.Position;Rot4 rot=p.Rotation;bool respawn=old&&p.Spawned;
            if(respawn)p.DeSpawn();if(old)p.def=ThingDefOf.Human;
            if(old)PawnComponentsUtility.CreateInitialComponents(p);
            p.kindDef=Kind(p.def);
            if(old||data.appearanceVersion229<1&&!fresh)
            {
                if(p.gender==Gender.None&&p.RaceProps.hasGenders)p.gender=(p.thingIDNumber&1)==0?Gender.Female:Gender.Male;
                if(p.story!=null&&p.def==ThingDefOf.Human)
                {
                    p.story.bodyType=p.gender==Gender.Female?BodyTypeDefOf.Female:BodyTypeDefOf.Male;
                    p.story.headType=DefDatabase<HeadTypeDef>.GetNamed(p.gender==Gender.Female?"Female_AverageNormal":"Male_AverageNormal");
                    p.story.hairDef=PawnStyleItemChooser.RandomHairFor(p);
                }
            }
            // 228曾移除人工框架的脸部动画组件。只补回缺少的原种族组件，已有组件与存档数据不重建。
            if(p.AllComps!=null)foreach(var props in p.def.comps??new List<CompProperties>())
                if(!p.AllComps.Any(c=>c.GetType()==props.compClass))
                {var comp=(ThingComp)Activator.CreateInstance(props.compClass);comp.parent=p;comp.Initialize(props);p.AllComps.Add(comp);if(p.Spawned)comp.PostSpawnSetup(true);}
            data.appearanceVersion229=1;
            if(respawn)GenSpawn.Spawn(p,cell,map,rot);
        }
        public static void MirrorSpeed(Pawn p,ref float value)
        {
            var d=Puppets227.Profile(p);if(d?.online!=true||d.master==null||d.master==p||Puppets227.Profile(d.master)!=null)return;
            value=d.master.GetStatValue(StatDefOf.MoveSpeed);
        }
    }
    // 在最终值层同步：包含主人的基因、装备、伤势、负重与其他模组修正，不能仅抄写基础MoveSpeed。
    [HarmonyPatch(typeof(StatWorker),nameof(StatWorker.GetValue),new[]{typeof(StatRequest),typeof(bool)})]
    public static class PuppetSpeedRequest229
    {static void Postfix(StatDef ___stat,StatRequest req,ref float __result){if(___stat==StatDefOf.MoveSpeed&&req.Thing is Pawn p)PuppetAppearance229.MirrorSpeed(p,ref __result);}}
    [HarmonyPatch]
    public static class PuppetSpeedCached229
    {
        static IEnumerable<MethodBase> TargetMethods()=>AccessTools.GetDeclaredMethods(typeof(StatWorker)).Where(m=>m.Name==nameof(StatWorker.GetValue)&&m.ReturnType==typeof(float)&&m.GetParameters().FirstOrDefault()?.ParameterType==typeof(Thing));
        static void Postfix(StatDef ___stat,Thing __0,ref float __result){if(___stat==StatDefOf.MoveSpeed&&__0 is Pawn p)PuppetAppearance229.MirrorSpeed(p,ref __result);}
    }
    public sealed class StatPart_PuppetSpeed229:StatPart
    {
        public override void TransformValue(StatRequest req,ref float val){}
        public override string ExplanationPart(StatRequest req)
        {var d=Puppets227.Profile(req.Thing as Pawn);return d?.online==true&&d.master!=null?"最终移动速度同步傀儡师："+d.master.LabelShort+"（"+d.master.GetStatValue(StatDefOf.MoveSpeed).ToString("0.##")+"格/秒）":null;}
    }
    [HarmonyPatch(typeof(Pawn_GeneTracker),"get_XenotypeLabel")]
    public static class PuppetIdentity229
    {static void Postfix(Pawn ___pawn,ref string __result){if(PuppetBehaviour228.Artificial(___pawn))__result="机关傀儡 · "+___pawn.def.LabelCap;}}
    // 身体使用原种族后，仍不能被原版/种族生成器选作新人物的亲属。
    [HarmonyPatch]
    public static class PuppetRelationCandidates229
    {
        static IEnumerable<MethodBase> TargetMethods()=>typeof(PawnRelationWorker).Assembly.GetTypes().Where(t=>typeof(PawnRelationWorker).IsAssignableFrom(t)).SelectMany(AccessTools.GetDeclaredMethods)
            .Where(m=>m.Name=="GenerationChance"&&m.ReturnType==typeof(float)&&m.GetParameters().Length>=2&&m.GetParameters()[0].ParameterType==typeof(Pawn)&&m.GetParameters()[1].ParameterType==typeof(Pawn));
        static bool Prefix(Pawn __0,Pawn __1,ref float __result){if(Puppets227.Profile(__0)==null&&Puppets227.Profile(__1)==null)return true;__result=0;return false;}
    }
    [HarmonyPatch(typeof(Pawn_RelationsTracker),nameof(Pawn_RelationsTracker.AddDirectRelation),new[]{typeof(PawnRelationDef),typeof(Pawn)})]
    public static class PuppetNoNewRelations229
    {static bool Prefix(Pawn ___pawn,Pawn otherPawn)=>Puppets227.Profile(___pawn)==null&&Puppets227.Profile(otherPawn)==null;}
}
