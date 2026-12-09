using System;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // Only mouse candidate discovery may ignore cast range. The native command
    // then leaves this scope before queuing its real approach/cast job.
    internal static class HyugaTargeting
    {
        [ThreadStatic] internal static Verb_HyugaApproach MouseSource;
        internal static bool Targeted(Ability a)=>a?.def?.defName==HyugaTaijutsu.Palm||
            a?.def?.defName==HyugaTaijutsu.OneHundredTwentyEight||a?.def?.defName==HyugaTaijutsu.AirPalm;
    }

    [HarmonyPatch(typeof(Ability),"get_verb")]
    internal static class HyugaSavedVerbMigration
    {
        [ThreadStatic] private static bool rebuilding;
        private static readonly AccessTools.FieldRef<Ability,VerbTracker> Tracker=AccessTools.FieldRefAccess<Ability,VerbTracker>("verbTracker");
        private static readonly AccessTools.FieldRef<Verb_CastAbility,Ability> Owner=AccessTools.FieldRefAccess<Verb_CastAbility,Ability>("ability");
        private static void Postfix(Ability __instance,ref Verb __result)
        {
            if(rebuilding||!HyugaTargeting.Targeted(__instance))return;
            if(__result is Verb_HyugaApproach restored)
            {
                // Cross-reference loading can replace a saved verb after the
                // ability's initial binding pass. A correct type alone does not
                // imply the new instance still has its owning ability/caster.
                Owner(restored)=__instance;
                restored.caster=__instance.pawn;
                return;
            }
            var tracker=Tracker(__instance);
            if(tracker==null)return;
            rebuilding=true;
            try
            {
                var old=__result;
                __instance.def.verbProperties.verbClass=typeof(Verb_HyugaApproach);
                tracker.InitVerbsFromZero();
                __result=tracker.PrimaryVerb;
                if(__result is Verb_CastAbility cast)Owner(cast)=__instance;
                if(__result!=null)__result.caster=__instance.pawn;
                var pawn=__instance.pawn;
                if(pawn?.CurJob?.verbToUse==old)pawn.CurJob.verbToUse=__result;
                if(pawn?.stances?.curStance is Stance_Busy busy&&busy.verb==old)busy.verb=__result;
            }
            finally{rebuilding=false;}
        }
    }

    public sealed class Verb_HyugaApproach : Verb_CastAbility
    {
        public override bool ValidateTarget(LocalTargetInfo target,bool showMessages=true)
        {
            if(!ApproachCasting.TargetExists(Ability,target)||
                !targetParams.CanTarget(target.ToTargetInfo(CasterPawn.Map)))return false;
            foreach(var effect in Ability.EffectComps)
                if(!effect.Valid(target,showMessages))return false;
            return Ability.CanApplyOn(target);
        }
        public override bool CanHitTarget(LocalTargetInfo target)=>
            ReferenceEquals(HyugaTargeting.MouseSource,this)?ValidateTarget(target,false):base.CanHitTarget(target);
    }

    [HarmonyPatch(typeof(Targeter),"CurrentTargetUnderMouse")]
    internal static class HyugaMouseTargetScope
    {
        private static void Prefix(ITargetingSource ___targetingSource,out Verb_HyugaApproach __state)
        {
            __state=HyugaTargeting.MouseSource;
            HyugaTargeting.MouseSource=___targetingSource as Verb_HyugaApproach;
        }
        private static void Postfix(Verb_HyugaApproach __state)=>HyugaTargeting.MouseSource=__state;
        private static Exception Finalizer(Exception __exception,Verb_HyugaApproach __state)
        {HyugaTargeting.MouseSource=__state;return __exception;}
    }
}
