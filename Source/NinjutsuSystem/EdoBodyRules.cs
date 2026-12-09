using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    internal static class EdoBodyRules
    {
        internal const string ReleaseId="NS_EdoTenseiRelease";
        // SC_ ocular techniques are exempt; wood cloning and Flying Raijin are ninjutsu.
        internal static bool OrdinaryNinjutsu(string id)=>!string.IsNullOrEmpty(id) && !ChakraAffinityUtility.IsTaijutsu(id) &&
            (id.StartsWith("NS_",StringComparison.Ordinal) || id=="SC_WoodClone" || id=="SC_WoodReleaseForest" || id.StartsWith("SC_FlyingRaijin",StringComparison.Ordinal));
        internal static int MaximumLevel(Pawn pawn,string id)=>EdoTenseiUtility.InfiniteChakra(pawn)&&OrdinaryNinjutsu(id)?3:5;
        internal static float DamageFactor(Pawn pawn,string id)=>EdoTenseiUtility.InfiniteChakra(pawn)&&OrdinaryNinjutsu(id)?.6f:1f;
        internal static void FillNeeds(Pawn pawn)
        { if(pawn?.needs!=null)foreach(Need need in pawn.needs.AllNeeds)need.CurLevel=need.MaxLevel; }
        internal static void EnsureReleaseAbility(Pawn pawn)
        {
            if(pawn?.abilities==null)return;
            AbilityDef def=DefDatabase<AbilityDef>.GetNamedSilentFail(ReleaseId);
            if(def==null)return;
            bool eligible=EdoTenseiUtility.IsBound(pawn) || pawn.abilities.AllAbilitiesForReading.Any(a=>a.def.defName==EdoTenseiRules.Ability);
            if(eligible && pawn.abilities.GetAbility(def)==null)pawn.abilities.GainAbility(def);
            else if(!eligible && pawn.abilities.GetAbility(def)!=null)pawn.abilities.RemoveAbility(def);
        }
        internal static bool CanRelease(Pawn caster,Pawn body)=>caster?.Spawned==true && !caster.Dead && !caster.Downed &&
            body?.Spawned==true && !body.Dead && body.Map==caster.Map && EdoTenseiUtility.IsBound(body) &&
            caster.Position.InHorDistOf(body.Position,EdoTenseiRules.RitualRange);
        internal static bool CanRecall(Pawn caster,Pawn body)=>caster?.Spawned==true && !caster.Dead && !caster.Downed &&
            body?.Spawned==true && !body.Dead && body.Map==caster.Map && body!=caster &&
            EdoTenseiUtility.Comp(body) is HediffComp_EdoTensei comp && comp.Caster==caster && !comp.Uncontrolled && !comp.Releasing &&
            body.Position.InHorDistOf(caster.Position,EdoTenseiRules.SummonRange);
        internal static bool Recall(Pawn caster,Pawn body)
        {
            if(!CanRecall(caster,body))return false;
            GameComponent_EdoArchive archive=(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_EdoArchive>(Current.Game));
            Map map=body.Map;IntVec3 cell=body.Position;Rot4 rotation=body.Rotation;
            NinjutsuCastState.ForceInterrupt(body);
            if(body.drafter!=null)body.drafter.Drafted=false;
            body.jobs?.EndCurrentJob(JobCondition.InterruptForced);
            body.pather?.StopDead();
            body.DeSpawn();
            bool stored=false;
            try { stored=archive.Store(caster,body); }
            finally { if(!stored && !body.Spawned && !body.Destroyed)GenSpawn.Spawn(body,cell,map,rotation); }
            if(!stored)return false;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(map)).Unbind(body);
            EdoTenseiVisuals.Sink(cell,map);
            Find.ColonistBar?.MarkColonistsDirty();
            Messages.Message(NinjaLocalization.T("EDR_Recalled",body.LabelShort),caster,MessageTypeDefOf.PositiveEvent,false);
            return true;
        }
        internal static bool Release(Pawn caster,Pawn body)
        {
            if(!CanRelease(caster,body))return false;
            HediffComp_EdoTensei comp=EdoTenseiUtility.Comp(body);
            Faction livingFaction=comp.Caster?.Faction??Faction.OfPlayer;
            EdoTenseiUtility.Regenerate(body);
            comp.MarkReleasing();
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(body.Map)).Unbind(body);
            NinjutsuCastState.ForceInterrupt(body);
            // Remove the immortality marker before native death, so the original body produces a corpse.
            foreach(Hediff hediff in body.health.hediffSet.hediffs.Where(h=>h.def.defName==EdoTenseiRules.Marker ||
                h.def.defName==EdoTenseiRules.OutOfControl || h.def.defName==EdoTenseiRules.Slumber).ToList())body.health.RemoveHediff(hediff);
            EdoTenseiVisuals.Collapse(body);
            if(caster==body)
            {
                body.mindState?.mentalStateHandler?.CurState?.RecoverFromState();
                body.SetFaction(livingFaction);
                HediffComp_Chakra chakra=ChakraUtility.Comp(body);
                if(chakra!=null){chakra.chakra=Mathf.Min(chakra.chakra,chakra.Maximum);chakra.naturalEnergy=Mathf.Min(chakra.naturalEnergy,chakra.NaturalEnergyMaximum);}
                body.Drawer?.renderer?.SetAllGraphicsDirty();
            }
            else body.Kill(null);
            Find.ColonistBar?.MarkColonistsDirty();
            Messages.Message(NinjaLocalization.T(caster==body?"EDR_Living":"EDR_SoulReleased",body.LabelShort),
                body.Corpse as Thing??body,MessageTypeDefOf.PositiveEvent,false);
            return true;
        }
    }

    public sealed class CompProperties_EdoRelease : CompProperties_AbilityEffect
    { public CompProperties_EdoRelease(){compClass=typeof(CompAbilityEffect_EdoRelease);} }
    public sealed class CompAbilityEffect_EdoRelease : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false)
        {
            bool valid=EdoBodyRules.CanRelease(parent.pawn,target.Pawn);
            if(!valid&&throwMessages)Messages.Message(NinjaLocalization.T("EDR_NeedBody"),parent.pawn,MessageTypeDefOf.RejectInput,false);
            return valid;
        }
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        { if(!EdoBodyRules.Release(parent.pawn,target.Pawn))parent.ResetCooldown(); }
    }

    public sealed class Command_EdoRelease : Command_Action
    {
        internal Ability Art {get;}
        public Command_EdoRelease(Ability ability,Pawn pawn)
        {
            Art=ability;defaultLabel=ability.def.LabelCap;defaultDesc=ability.def.description;icon=ability.def.uiIcon;
            action=()=>
            {
                bool ready=pawn.Spawned&&!pawn.Dead&&!pawn.Downed&&!pawn.InMentalState&&!ability.OnCooldown;
                var target=new FloatMenuOption(NinjaLocalization.T("EDR_ReleaseOther"),ready?(System.Action)(()=>Find.Targeter.BeginTargeting(
                    new TargetingParameters{canTargetPawns=true,canTargetSelf=false,canTargetHumans=true,canTargetAnimals=true,
                        canTargetBuildings=false,canTargetLocations=false,mapObjectTargetsMustBeAutoAttackable=false,
                        validator=t=>t.Thing is Pawn body && body!=pawn && EdoBodyRules.CanRelease(pawn,body)},
                    t=>ability.QueueCastingJob(t,LocalTargetInfo.Invalid))):null);
                var self=new FloatMenuOption(NinjaLocalization.T("EDR_ReleaseSelf"),ready&&EdoTenseiUtility.IsBound(pawn)?
                    (System.Action)(()=>ability.QueueCastingJob(pawn,LocalTargetInfo.Invalid)):null);
                Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>{target,self}));
            };
        }
        public override bool GroupsWith(Gizmo other)=>false;
    }

    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    internal static class EdoReleaseKnowledgePatch
    { private static void Prefix(Pawn __instance)=>EdoBodyRules.EnsureReleaseAbility(__instance); }

    // Keep every existing need full and stop interval effects, including recreation and modded needs.
    [HarmonyPatch]
    internal static class EdoNeedsTickPatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(string name in new[]{"NeedsTrackerTickInterval","NeedsTrackerTick"})
            {MethodInfo method=AccessTools.DeclaredMethod(typeof(Pawn_NeedsTracker),name,name.EndsWith("Interval")?new[]{typeof(int)}:Type.EmptyTypes);if(method!=null)yield return method;}
        }
        private static bool Prefix(Pawn ___pawn)
        {if(!EdoTenseiUtility.InfiniteChakra(___pawn))return true;EdoBodyRules.FillNeeds(___pawn);return false;}
    }
    [HarmonyPatch(typeof(Need),"get_CurLevel")]
    internal static class EdoNeedReadPatch
    {private static void Postfix(Need __instance,Pawn ___pawn,ref float __result){if(EdoTenseiUtility.InfiniteChakra(___pawn))__result=__instance.MaxLevel;} }
    [HarmonyPatch(typeof(Need),"set_CurLevel")]
    internal static class EdoNeedWritePatch
    {private static void Prefix(Need __instance,Pawn ___pawn,ref float value){if(EdoTenseiUtility.InfiniteChakra(___pawn))value=__instance.MaxLevel;} }
    [HarmonyPatch(typeof(Thing),"set_HitPoints")]
    internal static class EdoApparelDurabilityPatch
    {
        private static void Prefix(Thing __instance,ref int value)
        {if(__instance is Apparel apparel && EdoTenseiUtility.InfiniteChakra(apparel.Wearer) && apparel.def.useHitPoints)value=apparel.MaxHitPoints;}
    }
}
