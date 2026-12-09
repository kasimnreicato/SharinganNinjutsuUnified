using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    // 分开追踪影分身忍术与傀儡伤害来源，傀儡的普通武器也受友伤保护。
    public static class ShadowCloneNinjutsuSafety
    {
        [ThreadStatic] private static SafetyScope current;
        private sealed class SafetyScope : IDisposable
        {
            internal readonly Pawn caster;
            internal readonly Faction faction;
            internal readonly Faction puppetFaction;
            private readonly SafetyScope previous;
            internal SafetyScope(Pawn pawn, Faction owner, Faction puppetOwner)
            { caster = pawn; faction = owner; puppetFaction = puppetOwner; previous = current; current = this; }
            public void Dispose() { current = previous; }
        }

        internal static bool ExplicitDamage=>current?.caster!=null;
        public static bool IsShadowClone(Pawn pawn) => pawn?.health?.hediffSet?.hediffs
            .Any(h => h.TryGetComp<HediffComp_ShadowClone>() != null) == true;

        public static bool Protects(Pawn caster, Thing target)
        {
            if (ProtectsPuppetCombat(caster, target)) return true;
            if (!IsShadowClone(caster)) return false;
            Pawn pawn = ProtectedPawn(target);
            if (pawn == null) return false;
            if (pawn == caster || ShadowCloneCombatUtility.Source(caster) == pawn) return true;
            return Friendly(caster.Faction, pawn);
        }

        private static Pawn ProtectedPawn(Thing target) => target as Pawn ?? (target as Apparel)?.Wearer;
        private static bool Friendly(Faction faction, Faction other) => faction != null && other != null &&
            (faction == other || faction.RelationKindWith(other) == FactionRelationKind.Ally);
        private static bool Friendly(Faction faction, Pawn pawn) => Friendly(faction, pawn?.Faction);
        private static Faction TargetFaction(Thing target) => target is Building ? target.Faction : ProtectedPawn(target)?.Faction;

        private static Thing CombatSource(Thing source)
        {
            for (int depth = 0; depth < 8; depth++)
            {
                Thing original = source is Projectile projectile ? projectile.Launcher :
                    source is Explosion explosion ? explosion.instigator : (source as Fire)?.instigator;
                if (original == null || original == source) break;
                source = original;
            }
            return source;
        }

        private static bool ProtectsPuppetCombat(Thing source, Thing target)
        {
            if (source == null || target == null) return false;
            var pawn = ProtectedPawn(target);
            if (pawn == null && !(target is Building)) return false;
            var victim = Puppets227.Profile(pawn);
            var attacker = Puppets227.Profile(source as Pawn);
            return (victim != null && (source == victim.master || Friendly(pawn.Faction, source.Faction))) ||
                (attacker != null && (target == source || pawn != null && (pawn == source || pawn == attacker.master) ||
                    Friendly(source.Faction, TargetFaction(target))));
        }

        public static IDisposable Begin(Pawn caster) => new SafetyScope(caster,
            IsShadowClone(caster) ? caster.Faction : null, Puppets227.Profile(caster) != null ? caster.Faction : null);

        internal static IDisposable BeginFire(Fire fire) => BeginFireSource(fire);

        internal static Faction FireFaction(Thing source, int depth = 0)
        {
            if (source == null || depth > 8) return null;
            Faction recorded = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneFireSafety>(source.MapHeld))?.FactionFor(source);
            if (recorded != null) return recorded;
            if (source is Projectile projectile) return FireFaction(projectile.Launcher, depth + 1);
            return null;
        }

        internal static Faction CreatingFireFaction(Thing source) => FireFaction(source) ?? current?.faction;
        private static Faction PuppetFireFaction(Thing source)
        {
            if (source == null) return null;
            if ((source is Fire || source is Projectile || source is Explosion) &&
                NinjaMapComponents225.Get<MapComponent_ShadowCloneFireSafety>(source.MapHeld)?.PuppetFactionFor(source) is Faction stored)
                return stored;
            Pawn caster = CombatSource(source) as Pawn;
            return Puppets227.Profile(caster) != null ? caster.Faction : null;
        }

        internal static Faction CreatingPuppetFireFaction(Thing source) => PuppetFireFaction(source) ?? current?.puppetFaction;
        internal static IDisposable BeginFireSource(Thing source) => new SafetyScope(null, FireFaction(source), CreatingPuppetFireFaction(source));
        internal static void RegisterFireSource(Thing fire, Thing source)
        {
            NinjaMapComponents225.Get<MapComponent_ShadowCloneFireSafety>(fire?.MapHeld)
                ?.Register(fire, CreatingFireFaction(source), CreatingPuppetFireFaction(source));
        }

        internal static void RegisterExplosion(Explosion explosion)
        {
            Faction faction = CreatingFireFaction(explosion.instigator);
            string name = explosion.weapon?.defName ?? explosion.projectile?.defName;
            if (faction == null && name != null && (name.StartsWith("NS_", StringComparison.Ordinal) ||
                name.StartsWith("SC_", StringComparison.Ordinal)) && IsShadowClone(explosion.instigator as Pawn))
                faction = explosion.instigator.Faction;
            NinjaMapComponents225.Get<MapComponent_ShadowCloneFireSafety>(explosion.MapHeld)
                ?.Register(explosion, faction, CreatingPuppetFireFaction(explosion.instigator));
        }
        internal static bool ProtectsFire(Fire fire, Thing target) =>
            ProtectsPuppetCombat(CombatSource(fire), target) || Friendly(PuppetFireFaction(fire), TargetFaction(target)) ||
            Friendly(FireFaction(fire), ProtectedPawn(target));
        internal static bool ProtectsFireAttachment(Thing source, Thing target) =>
            ProtectsPuppetCombat(CombatSource(source), target) || Friendly(CreatingPuppetFireFaction(source), TargetFaction(target)) ||
            Friendly(CreatingFireFaction(source), ProtectedPawn(target));

        public static bool TryProtectDamage(Thing target, DamageInfo info)
        {
            Pawn pawn = ProtectedPawn(target);
            if (pawn == null && !(target is Building)) return false;
            Thing source = info.Instigator;
            if (ProtectsPuppetCombat(CombatSource(source), target) ||
                Friendly(current?.puppetFaction, TargetFaction(target)) ||
                (source is Fire || source is Projectile || source is Explosion) &&
                Friendly(PuppetFireFaction(source), TargetFaction(target))) return true;
            if (pawn == null) return false;
            if (current != null && (Protects(current.caster, target) || Friendly(current.faction, pawn))) return true;
            if (Friendly(FireFaction(info.Instigator), pawn)) return true;
            string weapon = info.Weapon?.defName;
            return weapon != null && (weapon.StartsWith("NS_", StringComparison.Ordinal) ||
                weapon.StartsWith("SC_", StringComparison.Ordinal)) && Protects(info.Instigator as Pawn, target);
        }

        public static DamageWorker.DamageResult Hit(Thing target, DamageInfo info)
        {
            if (target == null || target.Destroyed || Protects(info.Instigator as Pawn, target))
                return new DamageWorker.DamageResult();
            using (Begin(info.Instigator as Pawn)) return target.TakeDamage(info);
        }

        public static List<Thing> ExplosionIgnored(Pawn caster, Map map) => map == null || (!IsShadowClone(caster) && Puppets227.Profile(caster) == null)
            ? new List<Thing>() : map.mapPawns.AllPawnsSpawned.Where(p => Protects(caster, p)).Cast<Thing>().ToList();
    }

    // Fire IDs and their faction survive saves; spread only inherits marked ninja fire.
    public class MapComponent_ShadowCloneFireSafety : MapComponent
    {
        private Dictionary<int, Faction> fireFactions = new Dictionary<int, Faction>();
        private List<int> fireFactionKeys;
        private List<Faction> fireFactionValues;
        private Dictionary<int, Faction> puppetFactions = new Dictionary<int, Faction>();
        private List<int> puppetFactionKeys;
        private List<Faction> puppetFactionValues;
        public MapComponent_ShadowCloneFireSafety(Map map) : base(map) { }
        public Faction FactionFor(Thing fire) => fire != null && fireFactions.TryGetValue(fire.thingIDNumber, out Faction f) ? f : null;
        internal Faction PuppetFactionFor(Thing fire) => puppetFactions.TryGetValue(fire.thingIDNumber, out Faction faction) ? faction : null;
        public void Register(Thing fire, Faction faction) => Register(fire, faction, null);
        internal void Register(Thing fire, Faction faction, Faction puppetFaction)
        {
            if (fire == null) return;
            int id = fire.thingIDNumber;
            if (faction != null && !fireFactions.ContainsKey(id)) fireFactions.Add(id, faction);
            if (puppetFaction != null && !puppetFactions.ContainsKey(id)) puppetFactions.Add(id, puppetFaction);
        }
        public override void MapComponentTick()
        {
            if (Find.TickManager.TicksGame % 600 != 0 || (fireFactions.Count == 0 && puppetFactions.Count == 0)) return;
            HashSet<int> alive = new HashSet<int>(map.listerThings.AllThings.Select(t => t.thingIDNumber));
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
                if (pawn.GetAttachment(ThingDefOf.Fire) is Fire attached) alive.Add(attached.thingIDNumber);
            foreach (int id in fireFactions.Keys.Where(id => !alive.Contains(id)).ToList()) fireFactions.Remove(id);
            foreach (int id in puppetFactions.Keys.Where(id => !alive.Contains(id)).ToList()) puppetFactions.Remove(id);
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref fireFactions, "shadowCloneNinjutsuFireFactions", LookMode.Value, LookMode.Reference,
                ref fireFactionKeys, ref fireFactionValues);
            Scribe_Collections.Look(ref puppetFactions, "puppetFireFactions240", LookMode.Value, LookMode.Reference,
                ref puppetFactionKeys, ref puppetFactionValues);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                fireFactions ??= new Dictionary<int, Faction>();
                puppetFactions ??= new Dictionary<int, Faction>();
            }
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    internal static class ShadowCloneNinjutsuDamagePatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Thing __instance, DamageInfo dinfo, ref DamageWorker.DamageResult __result)
        {
            if (!ShadowCloneNinjutsuSafety.TryProtectDamage(__instance, dinfo)) return true;
            __result = new DamageWorker.DamageResult(); return false;
        }
    }

    [HarmonyPatch(typeof(Fire), "DoFireDamage")]
    internal static class ShadowCloneNativeFireDamagePatch
    {
        private static bool Prefix(Fire __instance, Thing targ, out IDisposable __state)
        {
            __state = null;
            if (ShadowCloneNinjutsuSafety.ProtectsFire(__instance, targ)) return false;
            __state = ShadowCloneNinjutsuSafety.BeginFire(__instance); return true;
        }
        private static Exception Finalizer(Exception __exception, IDisposable __state)
        { __state?.Dispose(); return __exception; }
    }

    [HarmonyPatch(typeof(Fire), "TickInterval")]
    internal static class ShadowCloneNativeFireTickPatch
    {
        private static void Prefix(Fire __instance, out IDisposable __state)
        { __state = ShadowCloneNinjutsuSafety.BeginFire(__instance); }
        private static Exception Finalizer(Exception __exception, IDisposable __state)
        { __state?.Dispose(); return __exception; }
    }

    [HarmonyPatch(typeof(Fire), "TrySpread")]
    internal static class ShadowCloneNativeFireSpreadPatch
    {
        private static void Prefix(Fire __instance, out IDisposable __state)
        { __state = ShadowCloneNinjutsuSafety.BeginFire(__instance); }
        private static Exception Finalizer(Exception __exception, IDisposable __state)
        { __state?.Dispose(); return __exception; }
    }

    [HarmonyPatch(typeof(FireUtility), nameof(FireUtility.TryAttachFire))]
    internal static class ShadowCloneNativeFireAttachPatch
    {
        private static bool Prefix(Thing t, Thing instigator, out Fire __state)
        {
            __state = t?.GetAttachment(ThingDefOf.Fire) as Fire;
            return !ShadowCloneNinjutsuSafety.ProtectsFireAttachment(instigator, t);
        }
        private static void Postfix(Thing t, Thing instigator, Fire __state)
        {
            Fire fire = t?.GetAttachment(ThingDefOf.Fire) as Fire;
            if (fire != null && __state == null) ShadowCloneNinjutsuSafety.RegisterFireSource(fire, instigator);
        }
    }

    [HarmonyPatch(typeof(FireUtility), nameof(FireUtility.TryStartFireIn))]
    internal static class ShadowCloneNativeFireStartPatch
    {
        private static bool Prefix(IntVec3 c, Map map, Thing instigator, out Fire __state)
        {
            __state = null;
            if (map == null || !c.InBounds(map)) return true;
            if (ShadowCloneNinjutsuSafety.CreatingPuppetFireFaction(instigator) is Faction source &&
                c.GetEdifice(map) is Building building && building.Faction is Faction owner &&
                (source == owner || source.RelationKindWith(owner) == FactionRelationKind.Ally)) return false;
            __state = c.GetFirstThing<Fire>(map);
            return true;
        }
        private static void Postfix(IntVec3 c, Map map, Thing instigator, bool __result, Fire __state)
        {
            if (!__result || __state != null || map == null || !c.InBounds(map)) return;
            ShadowCloneNinjutsuSafety.RegisterFireSource(c.GetFirstThing<Fire>(map), instigator);
        }
    }

    [HarmonyPatch(typeof(Projectile), nameof(Projectile.Launch), new Type[] { typeof(Thing), typeof(UnityEngine.Vector3),
        typeof(LocalTargetInfo), typeof(LocalTargetInfo), typeof(ProjectileHitFlags), typeof(bool), typeof(Thing), typeof(ThingDef) })]
    internal static class ShadowCloneFireSparkLaunchPatch
    {
        private static void Postfix(Projectile __instance, Thing launcher)
        {
            if (__instance is Spark) ShadowCloneNinjutsuSafety.RegisterFireSource(__instance, launcher);
        }
    }

    [HarmonyPatch(typeof(Spark), "Impact")]
    internal static class ShadowCloneFireSparkImpactPatch
    {
        private static void Prefix(Spark __instance, out IDisposable __state)
        { __state = ShadowCloneNinjutsuSafety.BeginFireSource(__instance); }
        private static Exception Finalizer(Exception __exception, IDisposable __state)
        { __state?.Dispose(); return __exception; }
    }

    [HarmonyPatch(typeof(Explosion), nameof(Explosion.StartExplosion))]
    internal static class ShadowCloneNinjutsuExplosionStartPatch
    {
        private static void Prefix(Explosion __instance) => ShadowCloneNinjutsuSafety.RegisterExplosion(__instance);
    }

    [HarmonyPatch(typeof(Explosion), "AffectCell")]
    internal static class ShadowCloneNinjutsuExplosionCellPatch
    {
        private static void Prefix(Explosion __instance, out IDisposable __state)
        { __state = ShadowCloneNinjutsuSafety.BeginFireSource(__instance); }
        private static Exception Finalizer(Exception __exception, IDisposable __state)
        { __state?.Dispose(); return __exception; }
    }
}
