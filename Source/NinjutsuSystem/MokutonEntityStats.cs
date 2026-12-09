using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public sealed class StatPart_WoodConstructHealth : StatPart
    {
        public override void TransformValue(StatRequest req,ref float val)
        {var comp=req.Thing?.TryGetComp<CompWoodConstruct>();if(comp?.maxHealth>0&&!(req.Thing is Pawn))val=comp.maxHealth;}
        public override string ExplanationPart(StatRequest req)=>req.Thing?.TryGetComp<CompWoodConstruct>()!=null?"MW_ConstructHealth".Translate().ToString():null;
    }
    [StaticConstructorOnStartup]
    public static class MokutonEntityStats
    {
        static MokutonEntityStats()
        {if(StatDefOf.MaxHitPoints.parts==null)StatDefOf.MaxHitPoints.parts=new System.Collections.Generic.List<StatPart>();StatDefOf.MaxHitPoints.parts.Add(new StatPart_WoodConstructHealth{parentStat=StatDefOf.MaxHitPoints});}
    }
    [HarmonyPatch(typeof(Pawn),"get_HealthScale")]
    internal static class MokutonPawnHealth
    {static void Postfix(Pawn __instance,ref float __result){var comp=__instance.TryGetComp<CompWoodConstruct>();if(comp?.maxHealth>0)__result=comp.maxHealth/UnityEngine.Mathf.Max(1,System.Linq.Enumerable.Sum(__instance.RaceProps.body.AllParts,p=>p.def.hitPoints));}}
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class MokutonFireVulnerability
    {
        static void Prefix(Thing __instance,ref DamageInfo dinfo)
        {var comp=__instance.TryGetComp<CompWoodConstruct>();if(comp==null)return;if(dinfo.Def==DamageDefOf.Flame||dinfo.Def?.defName?.Contains("Amaterasu")==true)dinfo.SetAmount(dinfo.Amount*(comp.Art?.fireDamageFactor??1.5f));}
    }
}
