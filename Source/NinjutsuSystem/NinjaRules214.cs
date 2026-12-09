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
    public static class NinjaRules214
    {
        public static float OcularCost(bool uchiha) => uchiha ? .5f : 1f;
        public static int SealRequirement(int original, bool uzumaki) => uzumaki ? (original + 1) / 2 : original;
        public static bool Sharingan(string id) => id == "SC_SingleTomoeHediff" || id == "SC_DoubleTomoeHediff" ||
            id == "SC_TripleTomoeHediff" || id == "SC_MangekyoHediff" || id == "SC_EternalMangekyoHediff";
        public static bool ForeignEye(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null || NinjaBloodlines.HasUchihaHeritage(pawn)) return false;
            var eyes = pawn.health.hediffSet.hediffs;
            for (int i=0;i<eyes.Count;i++) if (Sharingan(eyes[i].def.defName)) return true;
            return false;
        }
        public static float CapacityFactor(Pawn pawn) => ForeignEye(pawn) ? .7f : 1f;
        public static bool SealAffinity(Pawn pawn,string ability) => SealingRules.IsSeal(ability) && NinjaBloodlines.HasUzumakiHeritage(pawn);
        public static int RequiredProficiency(Pawn pawn,string ability) => SealRequirement(NinjaRankUtility.RequiredProficiency(NinjaRankUtility.Grade(ability)),SealAffinity(pawn,ability));
        public static int RequiredKnowledge(Pawn pawn,string ability) => SealRequirement(NinjaRankUtility.RequiredKnowledge(NinjaRankUtility.Grade(ability)),SealAffinity(pawn,ability));
        public static float SealWarmup(Pawn pawn,string ability) => SealAffinity(pawn,ability) ? 1f/1.25f : 1f;
        public static bool ArtDamage(DamageInfo info) => NinjutsuNonlethal.IsArtDamage(info) || NinjutsuAsh.Active || NinjutsuWalls204.Active ||
            IsModDef(info.Weapon?.defName) || IsModDef(info.Def?.defName);
        static bool IsModDef(string id) => id != null && (id.StartsWith("NS_",StringComparison.Ordinal)||id.StartsWith("SC_",StringComparison.Ordinal));
        public static float DamageFactor(bool building,bool human,bool mech,bool allowBuilding,float buildings,float people,float machines) =>
            building ? (allowBuilding ? buildings : 0f) : mech ? machines : human ? people : 1f;
        public static float DamageFactor(Thing target)
        {
            if(!NinjutsuDestruction.Allows(target))return 0f;
            var s=NinjutsuBalance.S;var p=target as Pawn;
            return DamageFactor(target is Building,p?.RaceProps?.Humanlike==true,p?.RaceProps?.IsMechanoid==true,
                s.allowBuildingDamage214,s.buildingDamage214,s.humanDamage214,s.mechDamage214);
        }
        public static bool AutoTalk(Pawn p) => BeastBondGameplay.State(p)?.autoTalk214 == true &&
            BeastBondGameplay.CanTalk(p) && NinjaTrainingWork185.Healthy(p) && p.CurJob?.playerForced!=true &&
            p.timetable?.CurrentAssignment != TimeAssignmentDefOf.Sleep &&
            !p.Map.mapPawns.AllPawnsSpawned.Any(enemy=>enemy!=p&&!enemy.Dead&&!enemy.Downed&&enemy.HostileTo(p)&&enemy.Position.InHorDistOf(p.Position,20f));
    }
    public sealed class ThoughtWorker_ForeignSharingan214 : ThoughtWorker
    {
        protected override ThoughtState CurrentStateInternal(Pawn p) => NinjaRules214.ForeignEye(p) ? ThoughtState.ActiveAtStage(0) : ThoughtState.Inactive;
    }
    // One target-specific adjustment at the native damage entry. Existing overall
    // damage scaling remains intact; ordinary attacks from other mods are untouched.
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class NinjaTargetDamage214
    {
        [HarmonyPriority(Priority.Last)]
        public static bool Prefix(Thing __instance,ref DamageInfo dinfo,ref DamageWorker.DamageResult __result)
        {
            if (dinfo.Amount<=0f || !NinjaRules214.ArtDamage(dinfo) || dinfo.Instigator==__instance) return true;
            // Armor wear can use a non-health DamageDef, including under CE.
            if(!NinjutsuDestruction.Allows(__instance)){__result=new DamageWorker.DamageResult();return false;}
            if(dinfo.Def?.harmsHealth!=true)return true;
            float factor=NinjaRules214.DamageFactor(__instance);
            if (factor<=0f) { __result=new DamageWorker.DamageResult();return false; }
            dinfo.SetAmount(dinfo.Amount*factor);return true;
        }
    }
    // Fire may lose its original caster in the native periodic burning call.
    [HarmonyPatch(typeof(Fire),"DoFireDamage")]
    static class NinjaBurnDamage214
    {
        static void Prefix(Fire __instance,out IDisposable __state) =>
            __state=NinjutsuNonlethal.Marked(__instance) ? NinjutsuNonlethal.Begin() : null;
        static Exception Finalizer(Exception __exception,IDisposable __state){__state?.Dispose();return __exception;}
    }
    [HarmonyPatch]
    static class NinjaAutomaticBeastTalk214
    {
        static IEnumerable<MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(JobGiver_Idle), "TryGiveJob");
            yield return AccessTools.Method(typeof(JobGiver_Wander), "TryGiveJob");
        }

        static void Postfix(ThinkNode_JobGiver __instance, Pawn pawn, ref Job __result)
        {
            // The vanilla colonist idle branch normally asks for a colony wander job.
            if (__instance is JobGiver_Wander && !(__instance is JobGiver_WanderColony)) return;
            if (pawn.IsColonistPlayerControlled && NinjaRules214.AutoTalk(pawn))
                __result = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_BeastCommunication"), pawn);
        }
    }
}
