using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // A direct cast has no queued job/warmup to be cancelled by a stun or
    // stagger. Only Flying Raijin uses this path; other abilities keep their
    // normal control, charge and cooldown rules.
    public sealed class Ability_RaijinInstant206 : Ability
    {
        public Ability_RaijinInstant206(){}
        public Ability_RaijinInstant206(Pawn pawn):base(pawn){}
        public Ability_RaijinInstant206(Pawn pawn,AbilityDef def):base(pawn,def){}
        public Ability_RaijinInstant206(Pawn pawn,Precept precept):base(pawn,precept){}
        public Ability_RaijinInstant206(Pawn pawn,Precept precept,AbilityDef def):base(pawn,precept,def){}
        bool Ready(out string reason)
        {
            ResetCooldown();
            if(pawn?.Spawned!=true||pawn.Dead||pawn.Downed||pawn.InMentalState)
            {reason=NinjaLocalization.T("NAR_B8E93AAF900D");return false;}
            if(!FlyingRaijinLearning.CanUse(pawn,out reason))return false;
            if(!ChakraUtility.CanPay(pawn,FlyingRaijinUtility.BlinkChakraCost))
            {reason=NinjaLocalization.T("NAR_AE0C2ADC3983")+FlyingRaijinUtility.BlinkChakraCost.ToString("F0")+NinjaLocalization.T("NAR_E7AC9F92CCAA");return false;}
            reason=null;return true;
        }
        public override AcceptanceReport CanCast=>Ready(out var reason)?AcceptanceReport.WasAccepted:new AcceptanceReport(reason);
        public override bool CanQueueCast=>Ready(out _);
        public override bool GizmoDisabled(out string reason)=>!Ready(out reason);
        public override void QueueCastingJob(LocalTargetInfo target,LocalTargetInfo destination)
        {
            if(!Ready(out _)||!CanApplyOn(target))return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RaijinCombat205>(pawn.Map)).Cancel(pawn);
            Activate(target,destination);
        }
        public override bool Activate(LocalTargetInfo target,LocalTargetInfo destination)
        {
            if(!Ready(out _)||!CanApplyOn(target))return false;
            var effect=EffectComps.OfType<CompAbilityEffect_FlyingRaijinBlink>().FirstOrDefault();
            if(effect==null)return false;
            var before=pawn.Position;float chakra=(ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f);
            effect.Apply(target,destination);ResetCooldown();
            return pawn.Position!=before||(ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f)<chakra;
        }
    }
    [HarmonyPatch(typeof(Ability),nameof(Ability.StartCooldown))]
    static class Raijin206NoCooldown
    {
        static bool Prefix(Ability __instance)
        {if(__instance.def?.defName!=FlyingRaijinLearning.Blink)return true;__instance.ResetCooldown();return false;}
    }
    [HarmonyPatch(typeof(Verb_MeleeAttack),"TryCastShot")]
    static class Raijin206Strike
    {
        static void Postfix(Verb_MeleeAttack __instance,bool __result)
        {
            var pawn=__instance.CasterPawn;
            var s=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RaijinCombat205>(pawn?.Map))?.State(pawn);
            if(__result&&s?.stage==4&&__instance.CurrentTarget.Thing==s.target)s.hit=true;
        }
    }
}
