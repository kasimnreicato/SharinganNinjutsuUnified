using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    internal static class HyugaPalmSuppression
    {
        internal static MapComponent_HyugaPalmSuppression Get(Map map) => map==null?null:
            NinjaMapComponents225.Get<MapComponent_HyugaPalmSuppression>(map);
        internal static bool Active(Pawn pawn) => pawn?.Spawned==true&&!pawn.Dead&&Get(pawn.Map)?.Active(pawn)==true;
        internal static bool Offensive(Verb verb) => verb?.verbProps?.violent==true ||
            verb?.verbProps?.IsMeleeAttack==true || verb?.verbProps?.defaultProjectile!=null ||
            verb is Verb_CastAbility cast&&cast.Ability?.def?.hostile==true;
        internal static void Interrupt(Pawn victim)
        {
            NinjutsuCastState.ForceInterrupt(victim);
            if(victim.stances?.curStance is Stance_Busy busy&&Offensive(busy.verb))
            {
                busy.verb.Reset();
                victim.stances.CancelBusyStanceSoft();
            }
            var job=victim.CurJob;
            bool attack=job?.def==JobDefOf.AttackMelee||job?.def==JobDefOf.AttackStatic||
                job?.ability?.def?.hostile==true||Offensive(job?.verbToUse);
            if(!attack)return;
            job.verbToUse?.Reset();job.ability?.verb?.Reset();
            victim.stances?.CancelBusyStanceSoft();
            victim.jobs?.EndCurrentJob(JobCondition.InterruptForced,true);
        }
    }

    public sealed class MapComponent_HyugaPalmSuppression : MapComponent
    {
        private readonly Dictionary<Pawn,HashSet<Pawn>> attackers=new();
        private readonly List<Pawn> expired=new();
        public MapComponent_HyugaPalmSuppression(Map map):base(map){}
        internal void Register(Pawn caster,Pawn victim)
        {
            if(caster?.Map!=map||victim?.Map!=map)return;
            if(!attackers.TryGetValue(victim,out var group))attackers.Add(victim,group=new HashSet<Pawn>());
            if(group.Add(caster))HyugaPalmSuppression.Interrupt(victim);
        }
        internal void Remove(Pawn caster,Pawn victim)
        {
            if(victim==null||!attackers.TryGetValue(victim,out var group))return;
            group.Remove(caster);if(group.Count==0)attackers.Remove(victim);
        }
        internal bool Active(Pawn victim)
        {
            if(!attackers.TryGetValue(victim,out var group))return false;
            foreach(var caster in group)
            {
                var chain=HyugaTaijutsu.Status(caster,HyugaTaijutsu.ChainDef)?.TryGetComp<HediffComp_HyugaChain>();
                if(chain?.Pressures(victim)==true)return true;
            }
            return false;
        }
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            foreach(var pawn in map.mapPawns.AllPawnsSpawned)
                HyugaTaijutsu.Status(pawn,HyugaTaijutsu.ChainDef)?.TryGetComp<HediffComp_HyugaChain>()?.RegisterPressure();
        }
        public override void MapComponentTick()
        {
            if(Find.TickManager.TicksGame%30!=0)return;
            expired.Clear();
            foreach(var victim in attackers.Keys)if(!Active(victim))expired.Add(victim);
            foreach(var victim in expired)attackers.Remove(victim);
        }
        public override void MapRemoved(){attackers.Clear();expired.Clear();}
    }

    [HarmonyPatch]
    internal static class HyugaSuppressionVerbStart
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(Verb).GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(m=>m.Name==nameof(Verb.TryStartCastOn)&&m.GetParameters().FirstOrDefault()?.ParameterType==typeof(LocalTargetInfo));
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Verb __instance,ref bool __result)
        {
            if(!HyugaPalmSuppression.Offensive(__instance)||!HyugaPalmSuppression.Active(__instance.CasterPawn))return true;
            __result=false;return false;
        }
    }
    [HarmonyPatch(typeof(Verb),"TryCastNextBurstShot")]
    internal static class HyugaSuppressionBurst
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Verb __instance)
        {
            if(!HyugaPalmSuppression.Offensive(__instance)||!HyugaPalmSuppression.Active(__instance.CasterPawn))return true;
            __instance.Reset();return false;
        }
    }
    [HarmonyPatch(typeof(Pawn_MeleeVerbs),nameof(Pawn_MeleeVerbs.TryMeleeAttack))]
    internal static class HyugaSuppressionMelee
    {
        private static readonly AccessTools.FieldRef<Pawn_MeleeVerbs,Pawn> PawnField=AccessTools.FieldRefAccess<Pawn_MeleeVerbs,Pawn>("pawn");
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Pawn_MeleeVerbs __instance,ref bool __result)
        {
            if(!HyugaPalmSuppression.Active(PawnField(__instance)))return true;
            __result=false;return false;
        }
    }
    [HarmonyPatch(typeof(Ability),nameof(Ability.Activate),new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)})]
    internal static class HyugaSuppressionAbility
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Ability __instance,ref bool __result)
        {
            if(__instance.def?.hostile!=true||!HyugaPalmSuppression.Active(__instance.pawn))return true;
            __result=false;return false;
        }
    }
}
