using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    internal static class EmotionalEvolution214
    {
        internal static bool Severe(float health,float injuries) => health<=.7f || injuries>=20f;
        internal static bool CloseEnough(int opinion,float distanceSquared,bool sameMap) => sameMap&&opinion>=80&&distanceSquared<=400f;
        internal static bool NearbyFriend(Pawn observer,Pawn other) => observer!=null&&other!=null&&observer!=other&&
            observer.Spawned&&other.Spawned&&!observer.Dead&&
            CloseEnough(observer.relations?.OpinionOf(other)??-100,observer.Position.DistanceToSquared(other.Position),observer.Map==other.Map);
        internal static void Evolve(Pawn pawn,string tier,string reason)
        {
            if(pawn?.health?.hediffSet==null||pawn.Dead||NinjutsuSystem.CloneTacticsPolicy.IsClone(pawn))return;
            foreach(var eye in pawn.health.hediffSet.hediffs.Where(h=>h.def.defName==tier&&h.Part!=null).ToList())
                SharinganEvolution.TryEvolve(pawn,eye,reason);
        }
        internal static void Trauma(Pawn pawn) => Evolve(pawn,"SC_TripleTomoeHediff",NinjutsuSystem.NinjaLocalization.T("NE214_InnerTrauma"));
        internal static void Injury(Pawn victim,float actualDamage)
        {
            if(actualDamage<=0||victim?.Spawned!=true||victim.Dead||
                !Severe(victim.health.summaryHealth.SummaryHealthPercent,
                    victim.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h=>h.Severity)))return;
            foreach(var witness in victim.Map.mapPawns.AllPawnsSpawned)
                if(NearbyFriend(witness,victim))Evolve(witness,"SC_SingleTomoeHediff",NinjutsuSystem.NinjaLocalization.T("NE214_FriendInjured",victim.LabelShort));
        }
    }
    [HarmonyPatch(typeof(Pawn_HealthTracker),nameof(Pawn_HealthTracker.PostApplyDamage))]
    static class SharinganInjuryEvolution214
    {
        static void Postfix(Pawn ___pawn,float totalDamageDealt) => EmotionalEvolution214.Injury(___pawn,totalDamageDealt);
    }
    [HarmonyPatch(typeof(MentalStateHandler),nameof(MentalStateHandler.TryStartMentalState))]
    static class SharinganMentalEvolution214
    {
        static void Postfix(Pawn ___pawn,bool __result){if(__result)EmotionalEvolution214.Trauma(___pawn);}
    }
    [HarmonyPatch]
    static class SharinganPsychicShockEvolution214
    {
        static IEnumerable<MethodBase> TargetMethods() => typeof(Pawn_HealthTracker).GetMethods(BindingFlags.Public|BindingFlags.Instance)
            .Where(m=>m.Name==nameof(Pawn_HealthTracker.AddHediff)&&m.GetParameters().Length>0&&m.GetParameters()[0].ParameterType==typeof(Hediff));
        static void Postfix(Pawn ___pawn,Hediff __0)
        {if(__0?.def?.defName=="PsychicShock"&&___pawn.health.hediffSet.hediffs.Contains(__0))EmotionalEvolution214.Trauma(___pawn);}
    }
}
