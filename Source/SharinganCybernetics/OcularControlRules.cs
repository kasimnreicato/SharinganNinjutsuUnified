using System;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class Hediff_OcularControlRecovery : HediffWithComps
    {
        public int until;
        public override bool ShouldRemove => base.ShouldRemove || (Find.TickManager != null && Find.TickManager.TicksGame >= until);
        public override void ExposeData() { base.ExposeData();Scribe_Values.Look(ref until,"ocularControlImmuneUntil"); }
        public override string TipStringExtra => "SC_OcularRecoveryRemaining".Translate(Math.Max(0,until-(Find.TickManager?.TicksGame??0)).ToStringTicksToPeriod());
    }

    public static class OcularControlRules
    {
        public const int ImmunityTicks=60000, OrdinaryMaxTicks=600;
        public static int Tier(string id)
        {
            switch(id)
            {
                case "SC_SingleTomoeHediff":return 1;
                case "SC_DoubleTomoeHediff":return 2;
                case "SC_TripleTomoeHediff":return 3;
                case "SC_MangekyoHediff":return 4;
                case "SC_EternalMangekyoHediff":return 5;
                case "SC_RinneganHediff":return 6;
                default:return 0;
            }
        }
        public static int Tier(Pawn pawn)=>pawn?.health?.hediffSet?.hediffs
            .Where(h=>h.Part==null||!pawn.health.hediffSet.PartIsMissing(h.Part))
            .Select(h=>Tier(h.def.defName)).DefaultIfEmpty(0).Max()??0;
        public static bool TierAllows(int caster,int target)=>target<6&&(target==0||caster>=target);
        public static bool IsControl(string id)=>id=="SC_SharinganGenjutsu"||id=="SC_SharinganGenjutsuDual"||
            id=="SC_HypnosisEye"||id=="SC_HypnosisEyeDual"||id=="SC_Tsukuyomi"||id=="SC_Kotoamatsukami";
        internal static bool IsRampageControl(Pawn target,string id) =>
            (id=="SC_SharinganGenjutsu"||id=="SC_SharinganGenjutsuDual") &&
            target?.Spawned==true && !target.Dead && JinchurikiHost.RampageTails(target)>0;

        internal static bool AllowedFor(Pawn caster,Pawn target,string id,bool message=false)
        {
            if(!IsRampageControl(target,id))return Allowed(caster,target,message);
            if(Tier(caster)>=3)return true;
            if(message)Messages.Message(NinjaLocalization.T("NBH_RampageNeedsThreeTomoe"),target,MessageTypeDefOf.RejectInput,false);
            return false;
        }
        public static bool Allowed(Pawn caster,Pawn target,bool message=false)
        {
            string reason=target==null||target.Dead?"SC_OcularInvalid":
                !TierAllows(Tier(caster),Tier(target))?Tier(target)>=6?"SC_OcularRinneganImmune":"SC_OcularTierBlocked":
                target.health.hediffSet.hediffs.OfType<Hediff_OcularControlRecovery>().Any(h=>!h.ShouldRemove)?"SC_OcularRecoveryActive":null;
            if(reason!=null&&message)Messages.Message(reason.Translate(),target??caster,MessageTypeDefOf.RejectInput,false);
            return reason==null;
        }
        public static void Mark(Pawn target)
        {
            if(target?.health?.hediffSet==null)return;
            HediffDef def=DefDatabase<HediffDef>.GetNamedSilentFail("SC_OcularControlRecovery");
            if(def==null)return;
            var h=target.health.hediffSet.GetFirstHediffOfDef(def) as Hediff_OcularControlRecovery;
            if(h==null)h=(Hediff_OcularControlRecovery)HediffMaker.MakeHediff(def,target);
            h.until=(Find.TickManager?.TicksGame??0)+ImmunityTicks;
            if(!target.health.hediffSet.hediffs.Contains(h))target.health.AddHediff(h);
        }
        public static int OrdinaryDuration(Pawn caster,Pawn target,float ticks)=>Mathf.Clamp(
            Mathf.RoundToInt(ticks * NinjaAttributes.GenjutsuStrength(caster, target) * (1f + Math.Max(0, Tier(caster) - Tier(target)) * .15f)),1,OrdinaryMaxTicks);
    }
    public sealed class CompProperties_OcularControlGate : CompProperties_AbilityEffect
    { public CompProperties_OcularControlGate(){compClass=typeof(CompAbilityEffect_OcularControlGate);} }
    public sealed class CompAbilityEffect_OcularControlGate : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false)=>OcularControlRules.AllowedFor(parent.pawn,target.Pawn,parent.def.defName,throwMessages);
        public override bool CanApplyOn(LocalTargetInfo target,LocalTargetInfo dest)=>OcularControlRules.AllowedFor(parent.pawn,target.Pawn,parent.def.defName);
        public override bool AICanTargetNow(LocalTargetInfo target)=>OcularControlRules.AllowedFor(parent.pawn,target.Pawn,parent.def.defName);
    }
    // Upgrade existing ongoing controls once, without extending them. The recovery marker is native saved data.
    public sealed class MapComponent_OcularControlMigration : MapComponent
    {
        public MapComponent_OcularControlMigration(Map map):base(map){}
        public override void MapComponentTick()
        {
            if(Find.TickManager.TicksGame%60!=0)return;
            foreach(Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                var controlled=pawn.health?.hediffSet?.hediffs.Where(h=>h.def.defName=="SC_HypnosisControlled"||h.def.defName.StartsWith("SC_Tsukuyomi")).ToList();
                if(controlled?.Count>0&&!pawn.health.hediffSet.hediffs.OfType<Hediff_OcularControlRecovery>().Any())
                {
                    OcularControlRules.Mark(pawn);
                    foreach(Hediff h in controlled)
                    { var d=h.TryGetComp<HediffComp_Disappears>();if(d!=null)d.ticksToDisappear=Math.Min(d.ticksToDisappear,h.def.defName=="SC_HypnosisControlled"?600:1200); }
                }
            }
        }
    }
}

