using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // Selection may allow movement; actual hit tests and resource costs stay native.
    public static class ApproachCasting
    {
        [ThreadStatic] public static Ability CheckingTarget;
        public static bool Applies(Ability ability)
        {
            AbilityDef d=ability?.def; string id=d?.defName;
            return id!=null && (id.StartsWith("NS_")||id.StartsWith("SC_")) &&
                d.targetRequired && !d.targetWorldCell && d.verbProperties?.targetable==true &&
                !d.verbProperties.nonInterruptingSelfCast && d.verbProperties.range>0 &&
                (TaijutsuUtility.IsSkill(id)||SealingRules.IsSeal(id)||id=="NS_Chidori"||id=="NS_Raikiri"||id=="SC_NightGuy"||id=="SC_FlyingRaijinMark"||d.verbProperties.range<=8f);
        }
        public static bool TargetExists(Ability a,LocalTargetInfo t)
        {
            Pawn p=a?.pawn;
            return p?.Spawned==true && !p.Dead && !p.Downed && t.IsValid && t.Cell.InBounds(p.Map) &&
                !t.Cell.Fogged(p.Map) && t.Thing!=p &&
                (!t.HasThing || t.Thing.Spawned && t.Thing.Map==p.Map && !t.Thing.Destroyed && t.Pawn?.Dead!=true);
        }
        public static bool ValidDistant(Verb_CastAbility verb,LocalTargetInfo target,bool messages)
        {
            Ability a=verb.Ability;
            if(!TargetExists(a,target)||!verb.targetParams.CanTarget(target.ToTargetInfo(a.pawn.Map)) ||
                !verb.IsApplicableTo(target,messages)) return false;
            Ability old=CheckingTarget;
            try
            {
                CheckingTarget=a;
                foreach(var effect in a.EffectComps)
                    if(!effect.Valid(target,messages))return false;
                return a.CanApplyOn(target);
            }
            finally {CheckingTarget=old;}
        }
        public static bool Ready(Ability a,LocalTargetInfo target)
        {
            if(!TargetExists(a,target)||!a.CanCast)return false;
            foreach(var effect in a.EffectComps)if(effect.GizmoDisabled(out _))return false;
            return a.verb.CanHitTarget(target)&&a.verb.ValidateTarget(target,false)&&a.CanApplyOn(target);
        }
        public static bool TryPosition(Ability a,LocalTargetInfo target,out IntVec3 position)
        {
            position=IntVec3.Invalid;
            if(!TargetExists(a,target))return false;
            Pawn p=a.pawn; Verb verb=a.verb;
            float radius=Mathf.Min(GenRadial.MaxRadialPatternRadius,Mathf.Max(1.5f,verb.EffectiveRange+1f));
            foreach(var cell in GenRadial.RadialCellsAround(target.Cell,radius,true)
                .Where(c=>c.InBounds(p.Map)&&c.Standable(p.Map)&&!c.Fogged(p.Map))
                .OrderBy(c=>c.DistanceToSquared(p.Position)))
            {
                if(!verb.CanHitTargetFrom(cell,target)||!p.CanReach(cell,PathEndMode.OnCell,Danger.Deadly))continue;
                position=cell;return true;
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Verb_CastAbility),nameof(Verb_CastAbility.ValidateTarget))]
    public static class ApproachTargetPatch
    {
        public static bool Prefix(Verb_CastAbility __instance,LocalTargetInfo target,bool showMessages,ref bool __result)
        {
            if(!ApproachCasting.Applies(__instance.Ability)||!ApproachCasting.TargetExists(__instance.Ability,target)||
                __instance.CanHitTarget(target))return true;
            __result=ApproachCasting.ValidDistant(__instance,target,showMessages);
            return false;
        }
    }
    [HarmonyPatch(typeof(Ability),nameof(Ability.GetJob),new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)})]
    public static class ApproachJobPatch
    {
        public static void Postfix(Ability __instance,LocalTargetInfo target,ref Job __result)
        {
            if(__result==null||!ApproachCasting.Applies(__instance)||!ApproachCasting.TargetExists(__instance,target)||
                __instance.verb.CanHitTarget(target))return;
            __result.def=DefDatabase<JobDef>.GetNamed("NS_ApproachCast");
            __result.locomotionUrgency=LocomotionUrgency.Sprint;
        }
    }
    [HarmonyPatch(typeof(Verb_CastAbility),nameof(Verb_CastAbility.OnGUI))]
    public static class ApproachCursorPatch
    {
        public static bool Prefix(Verb_CastAbility __instance,LocalTargetInfo target)
        {
            if(!ApproachCasting.Applies(__instance.Ability)||__instance.CanHitTarget(target)||
                !ApproachCasting.ValidDistant(__instance,target,false))return true;
            GenUI.DrawMouseAttachment(__instance.UIIcon);
            Widgets.MouseAttachedLabel(NinjaLocalization.T("NCD_ApproachCast"));
            return false;
        }
    }
    public sealed class JobDriver_ApproachCast : JobDriver
    {
        private IntVec3 destination=IntVec3.Invalid;
        private int nextPathTick;
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(()=>!ApproachCasting.TargetExists(job.ability,job.targetA)||!job.ability.CanCast);
            Toil approach=ToilMaker.MakeToil();
            approach.defaultCompleteMode=ToilCompleteMode.Never;
            approach.initAction=()=>{nextPathTick=0;destination=IntVec3.Invalid;Step();};
            approach.tickAction=Step;
            yield return approach;
            Toil cast=ToilMaker.MakeToil();
            cast.defaultCompleteMode=ToilCompleteMode.Instant;
            cast.initAction=()=>
            {
                Ability ability=job.ability;LocalTargetInfo target=job.targetA,dest=job.targetB;
                if(!ApproachCasting.Ready(ability,target)){EndJobWith(JobCondition.Incompletable);return;}
                // Re-enter the native cast job only after movement; warmup/cooldown run exactly once.
                Job native=ability.GetJob(target,dest);
                native.playerForced=job.playerForced;
                pawn.jobs.StartJob(native,JobCondition.InterruptForced);
            };
            yield return cast;
        }
        private void Step()
        {
            Ability a=job.ability;LocalTargetInfo target=job.targetA;
            if(!ApproachCasting.TargetExists(a,target)){EndJobWith(JobCondition.Incompletable);return;}
            if(a.verb.CanHitTarget(target))
            {
                pawn.pather.StopDead();
                if(ApproachCasting.Ready(a,target))ReadyForNextToil();
                else EndJobWith(JobCondition.Incompletable);
                return;
            }
            int now=Find.TickManager.TicksGame;
            if(now<nextPathTick)return;
            nextPathTick=now+15;
            if(destination.IsValid&&pawn.pather.Moving&&a.verb.CanHitTargetFrom(destination,target))return;
            if(!ApproachCasting.TryPosition(a,target,out destination))
            {
                Messages.Message(NinjaLocalization.T("NCD_NoCastPath"),pawn,MessageTypeDefOf.RejectInput,false);
                EndJobWith(JobCondition.Incompletable);return;
            }
            pawn.pather.StartPath(destination,PathEndMode.OnCell);
        }
    }
}
