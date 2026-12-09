using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Practice and the saved 1..5 selection remain permanent/base values.
    public static class BeastNinjutsuBoost
    {
        [ThreadStatic] private static Frame current;
        private sealed class Frame : IDisposable
        {
            internal Pawn pawn; internal string ability; internal NinjutsuCastSnapshot snapshot; internal Frame previous;
            public void Dispose() { current = previous; }
        }
        internal static NinjutsuCastSnapshot Current(Pawn pawn, string id) =>
            current != null && current.pawn == pawn && current.ability == id ? current.snapshot : null;
        public static bool Applies(string id) => NinjutsuGrowth.Included(id) &&
            EdoBodyRules.OrdinaryNinjutsu(id) && !NinjutsuGrowth.Taijutsu(id) && !NinjutsuGrowth.Mental(id);
        public static int Bonus(Pawn pawn, string id) => Current(pawn,id)?.bonus ??
            (Applies(id) && pawn != null && !pawn.Dead && !EdoTenseiUtility.InfiniteChakra(pawn) &&
             JinchurikiHost.Available(pawn) > 0f ? 3 : 0);
        public static float Mastery(Pawn pawn, string id) => Current(pawn,id)?.mastery ??
            (Bonus(pawn,id) > 0 ? (NinjutsuCastLevel.Level(pawn,id)-1)/4f : MasteryUtility.Value(pawn,id));
        public static NinjutsuCastSnapshot Capture(Pawn pawn, string id) => Current(pawn,id) ?? new NinjutsuCastSnapshot
        { level=NinjutsuCastLevel.Level(pawn,id), bonus=Bonus(pawn,id), mastery=Mastery(pawn,id) };
        public static IDisposable Enter(Pawn pawn, string id, NinjutsuCastSnapshot snapshot)
        {
            var frame = new Frame { pawn=pawn, ability=id, snapshot=snapshot ?? Capture(pawn,id), previous=current };
            current=frame; return frame;
        }
        public static Action Preserve(Pawn pawn, string id, Action effect)
        {
            var snapshot=Capture(pawn,id);
            return () => { using(Enter(pawn,id,snapshot)) effect(); };
        }
        public static string Detail(Pawn pawn, string id) => Bonus(pawn,id)>0
            ? "\n"+NinjaLocalization.T("NBB_CastBoostDetail",NinjutsuCastLevel.BaseLevel(pawn,id),NinjutsuCastLevel.Level(pawn,id)) : "";
    }

    public sealed class NinjutsuChargedSnapshot : IExposable
    {
        public Pawn pawn; public string ability; public NinjutsuCastSnapshot snapshot;
        public void ExposeData()
        {
            Scribe_References.Look(ref pawn,"pawn");Scribe_Values.Look(ref ability,"ability");
            Scribe_Deep.Look(ref snapshot,"snapshot");
        }
    }
    public sealed class NinjutsuCastSnapshot : IExposable
    {
        public int level, bonus; public float mastery;
        public void ExposeData()
        {
            Scribe_Values.Look(ref level,"level"); Scribe_Values.Look(ref bonus,"bonus"); Scribe_Values.Look(ref mastery,"mastery");
        }
    }

    public class BeastNinjutsuProjectile : Projectile
    {
        public NinjutsuCastSnapshot snapshot;
        public float wallDamageScale=1f;
        [NonSerialized] public bool wallPierced;
        private int repulsionRevision;
        public int RepulsionRevision => repulsionRevision;
        public bool Approaching(IntVec3 cell)
        {
            Vector3 target = cell.ToVector3Shifted() - ExactPosition;
            target.y = 0f;
            return target.sqrMagnitude < .25f || Vector3.Dot(destination - origin, target) > 0f;
        }

        public bool TryRepel(ElementalRepulsion pulse)
        {
            if (!Spawned || landed || (int)ElementalPressure.ProjectileNature(this) < 0) return false;
            Vector3 current = ExactPosition;
            current.y = 0f;
            if (!pulse.PushAt(current, destination - origin, out var direction, .75f)) return false;
            IntVec3 landing = ElementalRepulsion.Landing(Map, current, direction, Mathf.Max(2f, pulse.Distance));
            if (!landing.IsValid) return false;
            // Retarget the same projectile to keep its appearance, damage,
            // launcher, beast chakra snapshot and impact behavior.
            origin = current;
            destination = landing.ToVector3Shifted();
            destination.y = 0f;
            usedTarget = intendedTarget = new LocalTargetInfo(landing);
            targetCoverDef = null;
            HitFlags = ProjectileHitFlags.All;
            ticksToImpact = lifetime = Mathf.Max(1, Mathf.CeilToInt(StartingTicksToImpact));
            Position = current.ToIntVec3();
            repulsionRevision++;
            return true;
        }
        public static string Ability(string projectile) => projectile == "NS_GreatFireballProjectile" ? "NS_GreatFireball" :
            projectile == "NS_WaterBulletProjectile" ? "NS_WaterBullet" : projectile == "NS_PhoenixFireProjectile" ? "NS_PhoenixFire" :
            projectile == "NS_EarthBulletProjectile" ? "NS_EarthBullet" : projectile == "NS_RasenshurikenProjectile" ? "NS_Rasenshuriken" : "";
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref snapshot,"beastNinjutsuSnapshot");
            Scribe_Values.Look(ref wallDamageScale,"wallDamageScale204",1f);
            Scribe_Values.Look(ref repulsionRevision,"elementalRepulsionRevision238");
        }
    }
    [HarmonyPatch]
    internal static class BeastNinjutsuProjectileScope
    {
        private static IEnumerable<MethodBase> TargetMethods() => typeof(BeastNinjutsuBoost).Assembly.GetTypes()
            .Where(t=>t!=typeof(BeastNinjutsuProjectile) && typeof(BeastNinjutsuProjectile).IsAssignableFrom(t))
            .SelectMany(t=>t.GetMethods(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly))
            .Where(m=>m.Name=="Tick" || m.Name=="Impact" || m.Name=="DrawAt");
        private static void Prefix(BeastNinjutsuProjectile __instance, out IDisposable __state)
        { __state=BeastNinjutsuBoost.Enter(__instance.Launcher as Pawn,BeastNinjutsuProjectile.Ability(__instance.def.defName),__instance.snapshot); }
        private static void Finalizer(IDisposable __state) { __state?.Dispose(); }
    }

    // Resolve before payment, including a cast which consumes the last beast chakra.
    // Finalizers also restore the outer frame when another mod throws during Apply.
    [HarmonyPatch]
    internal static class BeastNinjutsuApplySnapshot
    {
        private static IEnumerable<MethodBase> TargetMethods() => typeof(BeastNinjutsuBoost).Assembly.GetTypes()
            .Where(t=>!t.IsAbstract && typeof(CompAbilityEffect).IsAssignableFrom(t))
            .Select(t=>AccessTools.DeclaredMethod(t,"Apply",new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)}))
            .Where(m=>m!=null);
        private static void Prefix(CompAbilityEffect __instance, out IDisposable __state)
        { __state=BeastNinjutsuBoost.Enter(__instance.parent.pawn,__instance.parent.def.defName,null); }
        private static void Finalizer(IDisposable __state) { __state?.Dispose(); }
    }
}
