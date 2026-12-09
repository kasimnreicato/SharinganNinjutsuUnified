using System;
using HarmonyLib;
using RimWorld;
using Verse;
namespace NinjutsuSystem
{
    internal static class RemovedSlashingDance
    {
        internal const string Id="NS_SlashingDance";
        internal static void Remove(Pawn_AbilityTracker tracker)
        {
            AbilityDef def=DefDatabase<AbilityDef>.GetNamedSilentFail(Id);
            if(def!=null&&tracker?.GetAbility(def)!=null)tracker.RemoveAbility(def);
        }
    }
    [HarmonyPatch(typeof(Pawn_AbilityTracker),nameof(Pawn_AbilityTracker.GainAbility))]
    internal static class SlashingDanceGrantRemoval
    { private static bool Prefix(AbilityDef def)=>def?.defName!=RemovedSlashingDance.Id; }
    [HarmonyPatch(typeof(Pawn_AbilityTracker),nameof(Pawn_AbilityTracker.ExposeData))]
    internal static class SlashingDanceSaveRemoval
    { private static void Postfix(Pawn_AbilityTracker __instance){if(Scribe.mode==LoadSaveMode.PostLoadInit)RemovedSlashingDance.Remove(__instance);} }
    [HarmonyPatch(typeof(NinjutsuLearning),nameof(NinjutsuLearning.Sync))]
    internal static class SlashingDanceSyncRemoval
    { private static void Prefix(Pawn pawn)=>RemovedSlashingDance.Remove(pawn?.abilities); }
    [HarmonyPatch(typeof(Ability),nameof(Ability.Activate),new Type[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)})]
    internal static class SlashingDanceCastRemoval
    { private static bool Prefix(Ability __instance,ref bool __result){if(__instance.def.defName!=RemovedSlashingDance.Id)return true;__result=false;return false;} }
    public sealed class GameComponent_SlashingDanceRemoval:GameComponent
    {
        public GameComponent_SlashingDanceRemoval(Game game){}
        public override void FinalizeInit(){base.FinalizeInit();foreach(Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)RemovedSlashingDance.Remove(pawn.abilities);}
    }
}
