using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
using UnityEngine;

namespace NinjutsuSystem
{
    public sealed class WoodBindingLink : IExposable
    {
        public Thing source;public WoodBindFlags flags;
        public void ExposeData(){Scribe_References.Look(ref source,"source");Scribe_Values.Look(ref flags,"flags");}
    }
    public sealed class CompProperties_WoodBinding : HediffCompProperties
    {public CompProperties_WoodBinding(){compClass=typeof(HediffComp_WoodBinding);}}
    public sealed class HediffComp_WoodBinding : HediffComp
    {
        public List<WoodBindingLink> links=new List<WoodBindingLink>();
        private bool checkedLinks;
        public WoodBindFlags Flags
        {get{WoodBindFlags flags=0;foreach(var link in links)if(Active(link))flags|=link.flags;return flags;}}
        private bool Active(WoodBindingLink link)=>link.source?.Spawned==true&&!link.source.Destroyed&&parent.pawn.Spawned&&link.source.Map==parent.pawn.Map;
        public override bool CompShouldRemove=>checkedLinks&&links.Count==0;
        public override void CompPostTick(ref float severityAdjustment)
        {if(!parent.pawn.IsHashIntervalTick(15))return;checkedLinks=true;links.RemoveAll(link=>!Active(link));if(links.Count==0&&parent.pawn.Spawned&&!parent.pawn.Dead&&parent.pawn.CurJob!=null)parent.pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,false);}
        public override void CompExposeData(){base.CompExposeData();Scribe_Collections.Look(ref links,"woodLinks",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit)links??=new List<WoodBindingLink>();}
    }
    public sealed class CompProperties_WoodPollen : HediffCompProperties
    {public CompProperties_WoodPollen(){compClass=typeof(HediffComp_WoodPollen);}}
    public sealed class HediffComp_WoodPollen : HediffComp
    {
        public int expiresAt;
        public override void CompPostPostAdd(DamageInfo? dinfo){base.CompPostPostAdd(dinfo);Refresh();}
        public override bool CompShouldRemove=>Find.TickManager.TicksGame>=expiresAt;
        public void Refresh()=>expiresAt=Find.TickManager.TicksGame+Mathf.Max(1,Mokuton.Rules.pollenFadeTicks);
        public override void CompPostTick(ref float severityAdjustment)
        {if(parent.pawn.IsHashIntervalTick(15))parent.Severity=Mathf.Clamp01((expiresAt-Find.TickManager.TicksGame)/(float)Mathf.Max(1,Mokuton.Rules.pollenFadeTicks));}
        public override void CompExposeData(){base.CompExposeData();Scribe_Values.Look(ref expiresAt,"woodPollenExpires");}
    }
    public static class WoodBindings
    {
        public static HediffComp_WoodBinding Binding(Pawn p)
        {var def=DefDatabase<HediffDef>.GetNamedSilentFail("NS_MokutonBinding");return def==null?null:p?.health?.hediffSet?.GetFirstHediffOfDef(def)?.TryGetComp<HediffComp_WoodBinding>();}
        public static bool Has(Pawn p,WoodBindFlags flags)=>((Binding(p)?.Flags??WoodBindFlags.None)&flags)!=WoodBindFlags.None;
        public static bool BlocksMovement(Pawn p)=>Has(p,WoodBindFlags.Movement);
        public static bool BlocksAttack(Pawn p)=>Has(p,WoodBindFlags.Attacks);
        public static bool BlocksChakra(Pawn p)=>Has(p,WoodBindFlags.Chakra);
        public static void Attach(Pawn p,Thing source,WoodBindFlags flags)
        {
            if(p?.health==null||source?.Spawned!=true)return;
            var comp=Binding(p)??p.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NS_MokutonBinding")).TryGetComp<HediffComp_WoodBinding>();
            var link=comp.links.FirstOrDefault(l=>l.source==source);if(link==null)comp.links.Add(new WoodBindingLink{source=source,flags=flags});else link.flags|=flags;
            if((flags&WoodBindFlags.Movement)!=0)p.pather?.StopDead();
            if((flags&WoodBindFlags.Attacks)!=0)p.stances?.CancelBusyStanceHard();
        }
        public static void Detach(Pawn p,Thing source)
        {
            var comp=Binding(p);if(comp==null)return;comp.links.RemoveAll(l=>l.source==source||l.source==null||l.source.Destroyed);
            if(comp.links.Count==0){p.health.RemoveHediff(comp.parent);if(p.Spawned&&!p.Dead&&!p.Destroyed&&p.CurJob!=null)p.jobs.EndCurrentJob(JobCondition.InterruptForced,false);}
        }
        public static bool Pollen(Pawn p,Pawn caster)
        {
            if(p==null||p==caster||p.Dead||!p.RaceProps.IsFlesh||p.RaceProps.IsMechanoid||
                !p.health.capacities.CapableOf(PawnCapacityDefOf.Breathing))return false;
            var def=DefDatabase<HediffDef>.GetNamed("NS_MokutonPollen");var h=p.health.hediffSet.GetFirstHediffOfDef(def)??p.health.AddHediff(def);
            h.Severity=1f;h.TryGetComp<HediffComp_WoodPollen>().Refresh();return true;
        }
    }
    [HarmonyPatch(typeof(Pawn_PathFollower),nameof(Pawn_PathFollower.StartPath))]
    internal static class MokutonMovementGate
    {static bool Prefix(Pawn ___pawn)=>!WoodBindings.BlocksMovement(___pawn);}
    [HarmonyPatch(typeof(Verb),nameof(Verb.TryStartCastOn),new[]{typeof(LocalTargetInfo),typeof(bool),typeof(bool),typeof(bool),typeof(bool)})]
    internal static class MokutonAttackGate
    {static bool Prefix(Verb __instance,ref bool __result){if(!WoodBindings.BlocksAttack(__instance.CasterPawn))return true;__result=false;return false;}}
    [HarmonyPatch(typeof(Verb),"TryCastNextBurstShot")]
    internal static class MokutonBurstGate
    {static bool Prefix(Verb __instance)=>!WoodBindings.BlocksAttack(__instance.CasterPawn);}
}
