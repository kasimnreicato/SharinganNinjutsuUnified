using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // Optional hero modules identify temporary bodies without a circular
    // assembly reference. The permanent, recruitable Naruto does not implement it.
    public interface ITemporaryNinjaClone { }

    public static class CloneSocialPolicy
    {
        public static bool IsClone(Pawn pawn)=>pawn is ITemporaryNinjaClone||CloneCreationRules.IsTemporaryClone(pawn);
        internal static bool BlocksSocial(Pawn pawn)=>IsClone(pawn)&&!CloneCreationRules.IsWoodClone(pawn);
        public static bool BlockPair(Pawn first,Pawn second)=>BlocksSocial(first)||BlocksSocial(second);
        internal static bool BlocksFamily(Pawn first,Pawn second)=>IsClone(first)||IsClone(second);
        internal static bool FunctionalAnimalInteraction(InteractionDef interaction)=>interaction?.defName=="TrainAttempt"||interaction?.defName=="TameAttempt";
        internal static bool RomanticInteraction(InteractionDef interaction)=>
            interaction?.defName=="RomanceAttempt"||interaction?.defName=="MarriageProposal";
        internal static bool BlockInteraction(Pawn first,Pawn second,InteractionDef interaction)=>
            RomanticInteraction(interaction)&&BlocksFamily(first,second)||
            BlockPair(first,second)&&!FunctionalAnimalInteraction(interaction)&&
            !(interaction?.defName=="Trade"&&!BlocksSocial(first)&&second?.trader?.CanTradeNow==true);
        internal static bool Romantic(PawnRelationDef relation)=>relation==PawnRelationDefOf.Lover||
            relation==PawnRelationDefOf.Fiance||relation==PawnRelationDefOf.Spouse;
        internal static string Reason=>"NS_CloneNoReproduction".Translate();
    }

    [HarmonyPatch]
    internal static class CloneSocialEligibility
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(SocialInteractionUtility).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static)
            .Where(m=>(m.Name=="CanInitiateInteraction"||m.Name=="CanReceiveInteraction")&&m.ReturnType==typeof(bool)&&
                m.GetParameters().Length==2&&m.GetParameters()[0].ParameterType==typeof(Pawn)&&m.GetParameters()[1].ParameterType==typeof(InteractionDef));
        private static bool Prefix(Pawn __0,InteractionDef __1,MethodBase __originalMethod,ref bool __result)
        {
            if(CloneSocialPolicy.RomanticInteraction(__1)&&CloneSocialPolicy.IsClone(__0))
            {__result=false;return false;}
            if(!CloneSocialPolicy.BlocksSocial(__0)||CloneSocialPolicy.FunctionalAnimalInteraction(__1)||
                (__originalMethod.Name=="CanReceiveInteraction"&&__1?.defName=="Trade"&&__0.trader?.CanTradeNow==true))return true;
            __result=false;return false;
        }
    }
    [HarmonyPatch]
    internal static class CloneSocialInteraction
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(Pawn_InteractionsTracker).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(m=>(m.Name=="CanInteractNowWith"||m.Name=="TryInteractWith")&&m.GetParameters().Length==2);
        private static bool Prefix(Pawn ___pawn,Pawn __0,InteractionDef __1,ref bool __result)
        {if(!CloneSocialPolicy.BlockInteraction(___pawn,__0,__1))return true;__result=false;return false;}
    }
    [HarmonyPatch(typeof(Pawn_InteractionsTracker),"TryInteractRandomly")]
    internal static class CloneRandomSocial
    {
        private static bool Prefix(Pawn ___pawn,ref bool __result)
        {if(!CloneSocialPolicy.BlocksSocial(___pawn))return true;__result=false;return false;}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.WorkTagIsDisabled))]
    internal static class CloneSocialWorkTag
    {
        private static bool Prefix(Pawn __instance,WorkTags __0,ref bool __result)
        {if((__0&WorkTags.Social)==0||!CloneSocialPolicy.BlocksSocial(__instance))return true;__result=true;return false;}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.WorkTypeIsDisabled))]
    internal static class CloneSocialWorkType
    {
        private static bool Prefix(Pawn __instance,WorkTypeDef __0,ref bool __result)
        {if(__0==null||(__0.workTags&WorkTags.Social)==0||!CloneSocialPolicy.BlocksSocial(__instance))return true;__result=true;return false;}
    }
    [HarmonyPatch(typeof(Pawn_InteractionsTracker),"SocialFightPossible")]
    internal static class CloneSocialFight
    {
        private static bool Prefix(Pawn ___pawn,Pawn __0,ref bool __result)
        {if(!CloneSocialPolicy.BlockPair(___pawn,__0))return true;__result=false;return false;}
    }
    [HarmonyPatch(typeof(Pawn_InteractionsTracker),"StartSocialFight")]
    internal static class CloneDirectSocialFight
    {private static bool Prefix(Pawn ___pawn,Pawn __0)=>!CloneSocialPolicy.BlockPair(___pawn,__0);}

    [HarmonyPatch]
    internal static class CloneRomanceWeights
    {
        private static IEnumerable<MethodBase> TargetMethods()=>new[]{typeof(InteractionWorker_RomanceAttempt),typeof(InteractionWorker_MarriageProposal)}
            .SelectMany(t=>t.GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
            .Where(m=>m.ReturnType==typeof(float)&&(m.Name=="RandomSelectionWeight"||m.Name=="SuccessChance"||m.Name=="AcceptanceChance")&&
                m.GetParameters().Length>=2&&m.GetParameters()[0].ParameterType==typeof(Pawn)&&m.GetParameters()[1].ParameterType==typeof(Pawn));
        private static bool Prefix(Pawn __0,Pawn __1,ref float __result)
        {if(!CloneSocialPolicy.BlocksFamily(__0,__1))return true;__result=0;return false;}
    }
    [HarmonyPatch]
    internal static class CloneDirectRomance
    {
        private static IEnumerable<MethodBase> TargetMethods()=>new[]{typeof(InteractionWorker_RomanceAttempt),typeof(InteractionWorker_MarriageProposal)}
            .Select(t=>AccessTools.Method(t,"Interacted"));
        private static bool Prefix(Pawn __0,Pawn __1,ref string __3,ref string __4,ref LetterDef __5,ref LookTargets __6)
        {
            if(!CloneSocialPolicy.BlocksFamily(__0,__1))return true;
            __3=null;__4=null;__5=null;__6=null;return false;
        }
    }
    [HarmonyPatch(typeof(Pawn_RelationsTracker),nameof(Pawn_RelationsTracker.AddDirectRelation))]
    internal static class CloneRomanticRelation
    {
        private static bool Prefix(Pawn ___pawn,PawnRelationDef __0,Pawn __1)=>
            !CloneSocialPolicy.Romantic(__0)||!CloneSocialPolicy.BlocksFamily(___pawn,__1);
    }
    [HarmonyPatch(typeof(Pawn_RelationsTracker),nameof(Pawn_RelationsTracker.SecondaryLovinChanceFactor))]
    internal static class CloneLovinAttraction
    {
        private static bool Prefix(Pawn ___pawn,Pawn __0,ref float __result)
        {if(!CloneSocialPolicy.BlocksFamily(___pawn,__0))return true;__result=0;return false;}
    }
    [HarmonyPatch(typeof(JobGiver_DoLovin),"TryGiveJob")]
    internal static class CloneLovinJobGiver
    {
        private static bool Prefix(Pawn __0,ref Job __result)
        {if(!CloneSocialPolicy.IsClone(__0))return true;__result=null;return false;}
    }
    [HarmonyPatch]
    internal static class CloneLovinJobStart
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(JobDriver_Lovin).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(m=>(m.Name=="TryMakePreToilReservations"||m.Name=="CanBeginNowWhileLyingDown")&&m.DeclaringType==typeof(JobDriver_Lovin));
        private static bool Prefix(Pawn ___pawn,Job ___job,ref bool __result)
        {if(!CloneSocialPolicy.BlocksFamily(___pawn,___job?.targetA.Pawn))return true;__result=false;return false;}
    }
    // Covers an already running lovin Job loaded from an older save too.
    [HarmonyPatch]
    internal static class CloneLoadedLovinJob
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(JobDriver).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(m=>m.Name=="DriverTick"||m.Name=="DriverTickInterval");
        private static bool Prefix(JobDriver __instance,Pawn ___pawn,Job ___job)
        {
            var work=___job?.workGiverDef?.workType;
            bool socialWork=work!=null&&(work.workTags&WorkTags.Social)!=0;
            bool trade=___job?.def==JobDefOf.TradeWithPawn;
            bool lovin=__instance is JobDriver_Lovin;
            if(!lovin&&!socialWork&&!trade)return true;
            bool prohibited=lovin?CloneSocialPolicy.BlocksFamily(___pawn,___job?.targetA.Pawn):CloneSocialPolicy.BlocksSocial(___pawn);
            if(!prohibited)return true;
            ___pawn.jobs?.EndCurrentJob(JobCondition.Incompletable);return false;
        }
    }
    [HarmonyPatch(typeof(JobDriver_TradeWithPawn),nameof(JobDriver_TradeWithPawn.TryMakePreToilReservations))]
    internal static class CloneCannotNegotiate
    {
        private static bool Prefix(Pawn ___pawn,ref bool __result)
        {if(!CloneSocialPolicy.BlocksSocial(___pawn))return true;__result=false;return false;}
    }
    [HarmonyPatch(typeof(PregnancyUtility),nameof(PregnancyUtility.CanEverProduceChild))]
    internal static class CloneReproductionEligibility
    {
        private static bool Prefix(Pawn __0,Pawn __1,ref AcceptanceReport __result)
        {if(!CloneSocialPolicy.BlocksFamily(__0,__1))return true;__result=CloneSocialPolicy.Reason;return false;}
    }
    [HarmonyPatch]
    internal static class ClonePregnancyChance
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(PregnancyUtility).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static)
            .Where(m=>m.Name.StartsWith("PregnancyChance",StringComparison.Ordinal)&&m.ReturnType==typeof(float)&&m.GetParameters().Any(p=>p.ParameterType==typeof(Pawn)));
        private static bool Prefix(object[] __args,ref float __result)
        {if(!__args.OfType<Pawn>().Any(CloneSocialPolicy.IsClone))return true;__result=0;return false;}
    }
    public sealed class StatPart_CloneFertility:StatPart
    {
        public override void TransformValue(StatRequest req,ref float val)
        {if(req.Thing is Pawn pawn&&CloneSocialPolicy.IsClone(pawn))val=0;}
        public override string ExplanationPart(StatRequest req)=>req.Thing is Pawn pawn&&CloneSocialPolicy.IsClone(pawn)?CloneSocialPolicy.Reason:null;
    }
    [StaticConstructorOnStartup]
    internal static class CloneFertilityRegistration
    {
        static CloneFertilityRegistration()
        {
            var fertility=DefDatabase<StatDef>.GetNamedSilentFail("Fertility");if(fertility==null)return;
            fertility.parts=fertility.parts??new List<StatPart>();
            if(!fertility.parts.Any(p=>p is StatPart_CloneFertility))
                fertility.parts.Add(new StatPart_CloneFertility{parentStat=fertility,priority=9999});
        }
    }
}
