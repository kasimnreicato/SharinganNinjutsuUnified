using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace SharinganCybernetics
{
    public sealed class KamuiLocalFeud : IExposable
    {
        public Faction first,second;
        public void ExposeData(){Scribe_References.Look(ref first,"first");Scribe_References.Look(ref second,"second");}
        internal bool Matches(Faction a,Faction b)=>(a==first&&b==second)||(a==second&&b==first);
    }
    public sealed class MapComponent_KamuiLocalHostility : MapComponent
    {
        private List<KamuiLocalFeud> feuds=new List<KamuiLocalFeud>();
        public MapComponent_KamuiLocalHostility(Map map):base(map){}
        internal bool Hostile(Faction a,Faction b)=>a!=null&&b!=null&&a!=b&&feuds.Any(f=>f.Matches(a,b));
        internal void Register(Thing victim,DamageInfo info)
        {
            Thing attacker=info.Instigator;
            if(!KamuiDimensionUtility.IsDimension(map)||attacker?.MapHeld!=map||victim?.MapHeld!=map||
                attacker.Faction==null||victim.Faction==null||attacker.Faction==victim.Faction||
                info.Amount<=0||info.Def?.ExternalViolenceFor(victim)!=true)return;
            if(!Hostile(attacker.Faction,victim.Faction))
                feuds.Add(new KamuiLocalFeud{first=attacker.Faction,second=victim.Faction});
            if(victim is Pawn pawn&&pawn.mindState!=null&&pawn.Faction.def?.isPlayer!=true&&!pawn.Downed&&!pawn.Dead)
                pawn.mindState.enemyTarget=attacker;
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref feuds,"kamuiLocalFeuds",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
                feuds=(feuds??new List<KamuiLocalFeud>()).Where(f=>f?.first!=null&&f.second!=null&&f.first!=f.second).ToList();
        }
    }
    internal static class KamuiDiplomacyIsolation
    {
        [ThreadStatic] private static bool isolated;
        internal static bool Active=>isolated;
        internal static bool Enter(Thing subject)
        {
            bool previous=isolated;Map map=subject?.MapHeld;
            if(map!=null)isolated=KamuiDimensionUtility.IsDimension(map);
            return previous;
        }
        internal static void Restore(bool previous)=>isolated=previous;
        internal static bool IsolatedTarget(GlobalTargetInfo? target)=>target.HasValue&&
            KamuiDimensionUtility.IsDimension(target.Value.Map);
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    internal static class KamuiDamageIsolationScope
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Thing __instance,DamageInfo dinfo,out bool? __state)
        {
            __state=KamuiDiplomacyIsolation.Enter(__instance);
            if(KamuiDiplomacyIsolation.Active&&__instance.MapHeld!=null)
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiLocalHostility>(__instance.MapHeld))?.Register(__instance,dinfo);
        }
        private static Exception Finalizer(Exception __exception,bool? __state)
        {if(__state.HasValue)KamuiDiplomacyIsolation.Restore(__state.Value);return __exception;}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]
    internal static class KamuiKillIsolationScope
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(Pawn __instance,out bool? __state)=>__state=KamuiDiplomacyIsolation.Enter(__instance);
        private static Exception Finalizer(Exception __exception,bool? __state)
        {if(__state.HasValue)KamuiDiplomacyIsolation.Restore(__state.Value);return __exception;}
    }
    [HarmonyPatch(typeof(Faction),nameof(Faction.TryAffectGoodwillWith))]
    internal static class KamuiGoodwillIsolationPatch
    {
        private static bool Prefix(GlobalTargetInfo? lookTarget,ref bool __result)
        {
            if(!KamuiDiplomacyIsolation.Active&&!KamuiDiplomacyIsolation.IsolatedTarget(lookTarget))return true;
            __result=false;return false;
        }
    }
    [HarmonyPatch(typeof(Faction),nameof(Faction.SetRelationDirect))]
    internal static class KamuiRelationIsolationPatch
    {private static bool Prefix()=>!KamuiDiplomacyIsolation.Active;}

    [HarmonyPatch(typeof(GenHostility),nameof(GenHostility.HostileTo),new[]{typeof(Thing),typeof(Thing)})]
    internal static class KamuiLocalHostilityPatch
    {
        private static void Postfix(Thing a,Thing b,ref bool __result)
        {
            if(__result||a?.Spawned!=true||b?.Spawned!=true||a.Map!=b.Map||!KamuiDimensionUtility.IsDimension(a.Map))return;
            __result=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiLocalHostility>(a.Map))?.Hostile(a.Faction,b.Faction)==true;
        }
    }
}
