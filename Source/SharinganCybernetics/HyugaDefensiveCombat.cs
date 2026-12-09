using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class Projectile_HyugaAirPalm : Projectile
    {
        private float damage = 28f;

        internal Vector3 FlowDirection
        {
            get {var direction=destination-origin;direction.y=0;return direction.normalized;}
        }

        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            base.SpawnSetup(map,respawningAfterLoad);
            NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_HyugaChakra>(map)?.TrackAirPalm(this);
        }

        // The map's fluid mesh owns both flight and entry; suppress the old sprite.
        protected override void DrawAt(Vector3 drawLoc,bool flip=false) { }

        internal void SetCaster(Pawn caster) => damage *= caster.GetStatValue(StatDefOf.MeleeDamageFactor);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref damage, "hyugaAirPalmDamage", 28f);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            if (!blockedByShield && hitThing != null)
            {
                NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_HyugaChakra>(Map)?.AbsorbAirPalm(this,hitThing);
                HyugaVisuals.PointSound(hitThing as Pawn);
                hitThing.TakeDamage(new DamageInfo(DamageDefOf.Blunt, damage, .22f, instigator: Launcher,
                    weapon: def, intendedTarget: hitThing));
                if (hitThing is Pawn target) HyugaTaijutsu.PushFrom(origin.ToIntVec3(), target, 3);
            }
            base.Impact(hitThing, blockedByShield);
        }
    }

    public sealed class HediffCompProperties_HyugaRotation : HediffCompProperties
    {
        public HediffCompProperties_HyugaRotation() { compClass = typeof(HediffComp_HyugaRotation); }
    }

    public sealed class HediffComp_HyugaRotation : HediffComp
    {
        private Map registeredMap;

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            Register();
            if (Pawn.Spawned) Pulse();
        }

        public override void CompPostPostRemoved()
        {
            HyugaRotation.Remove(registeredMap, Pawn);
            base.CompPostPostRemoved();
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            if (!Pawn.Spawned || Pawn.Dead || Pawn.Downed ||
                !HyugaTaijutsu.HasMode(Pawn) || Byakugan.EyeCount(Pawn) == 0)
            {
                Pawn.health.RemoveHediff(parent);
                return;
            }
            Register();
            if (Pawn.pather.Moving) Pawn.pather.StopDead();
            int now = Find.TickManager.TicksGame;
            Pawn.Rotation = new Rot4(now / 3 % 4);
            if (now % 6 == 0) Pulse();
        }

        private void Register()
        {
            if (Pawn.Spawned) HyugaVisuals.Get(Pawn)?.TrackRotation(Pawn);
            if (registeredMap == Pawn.Map) return;
            HyugaRotation.Remove(registeredMap, Pawn);
            registeredMap = Pawn.Map;
            HyugaRotation.Add(registeredMap, Pawn);
        }

        private void Pulse()
        {
            Pawn guard = Pawn;
            var map = guard.Map;
            // The persistent, growing chakra canopy replaces the instantaneous psycast circles.
            var enemies = GenRadial.RadialDistinctThingsAround(guard.Position, map, HyugaRotation.Radius, false)
                .OfType<Pawn>().Where(enemy => !enemy.Dead && !enemy.Downed && enemy.HostileTo(guard) &&
                    GenSight.LineOfSight(guard.Position, enemy.Position, map)).ToList();
            foreach (Pawn enemy in enemies)
            {
                if (HyugaMotion.Sliding(enemy)) continue;
                HyugaVisuals.Hit(guard, enemy, true);
                HyugaTaijutsu.Push(guard, enemy, 2);
            }
        }
    }

    internal static class HyugaRotation
    {
        internal const float Radius = 2.8f;
        private static readonly ConditionalWeakTable<Map, HashSet<Pawn>> Guards = new();
        private static readonly AccessTools.FieldRef<Projectile, Thing> Equipment =
            AccessTools.FieldRefAccess<Projectile, Thing>("equipment");
        private static readonly AccessTools.FieldRef<Projectile, Vector3> Origin =
            AccessTools.FieldRefAccess<Projectile, Vector3>("origin");
        private static readonly AccessTools.FieldRef<Projectile, Vector3> Destination =
            AccessTools.FieldRefAccess<Projectile, Vector3>("destination");

        internal static bool Active(Pawn pawn) => pawn?.Spawned == true && !pawn.Dead && !pawn.Downed &&
            HyugaTaijutsu.Status(pawn, HyugaTaijutsu.GuardDef) != null;

        internal static void Add(Map map, Pawn pawn)
        {
            if (map != null) Guards.GetOrCreateValue(map).Add(pawn);
        }

        internal static void Remove(Map map, Pawn pawn)
        {
            if (map != null && Guards.TryGetValue(map, out var pawns)) pawns.Remove(pawn);
        }

        internal static bool Deflect(Projectile projectile, Vector3 from, Vector3 to)
        {
            var map = projectile.Map;
            if (map == null || projectile.Destroyed || !Guards.TryGetValue(map, out var pawns) || pawns.Count == 0)
                return false;
            Thing shooter = projectile.Launcher;
            Vector2 start = new Vector2(from.x, from.z), end = new Vector2(to.x, to.z);
            Vector2 segment = end - start;
            Pawn nearest = null;
            float firstContact = float.MaxValue;
            foreach (Pawn guard in pawns)
            {
                if (guard.Map != map || guard == shooter || !Active(guard) ||
                    (shooter?.Faction != null && shooter.Faction == guard.Faction)) continue;
                Vector3 center = guard.Position.ToVector3Shifted();
                Vector2 offset = start - new Vector2(center.x, center.z);
                float outside = offset.sqrMagnitude - Radius * Radius;
                float entry = 0f;
                if (outside > 0f)
                {
                    float lengthSq = segment.sqrMagnitude;
                    if (lengthSq <= .00001f) continue;
                    float projection = Vector2.Dot(offset, segment);
                    float discriminant = projection * projection - lengthSq * outside;
                    if (discriminant < 0f) continue;
                    entry = (-projection - Mathf.Sqrt(discriminant)) / lengthSq;
                    if (entry < 0f || entry > 1f) continue;
                }
                IntVec3 cell = Vector3.Lerp(from, to, entry).ToIntVec3();
                if (entry >= firstContact || !cell.InBounds(map) ||
                    !GenSight.LineOfSight(guard.Position, cell, map)) continue;
                nearest = guard;
                firstContact = entry;
            }
            if (nearest == null) return false;

            Vector3 contact = Vector3.Lerp(from, to, firstContact);
            Vector3 incoming = Destination(projectile) - Origin(projectile);
            incoming.y = 0f;
            var returnPoint = shooter?.Spawned == true && shooter.Map == map && shooter.Position != contact.ToIntVec3()
                ? new LocalTargetInfo(shooter)
                : new LocalTargetInfo(ReverseLanding(map, contact, incoming));
            if (!returnPoint.IsValid)
            {
                projectile.Destroy(DestroyMode.Vanish);
                return true;
            }
            FleckMaker.Static(contact.ToIntVec3(), map, FleckDefOf.PsycastAreaEffect, .9f);
            projectile.Position = contact.ToIntVec3();
            projectile.Launch(nearest, contact, returnPoint, returnPoint,
                returnPoint.HasThing ? ProjectileHitFlags.IntendedTarget : ProjectileHitFlags.All,
                true, Equipment(projectile));
            return true;
        }

        private static IntVec3 ReverseLanding(Map map, Vector3 contact, Vector3 incoming)
        {
            Vector3 reverse = -incoming.normalized;
            for (int distance = 16; distance > 0; distance--)
            {
                IntVec3 cell = (contact + reverse * distance).ToIntVec3();
                if (cell.InBounds(map) && cell != contact.ToIntVec3()) return cell;
            }
            return IntVec3.Invalid;
        }
    }

    [HarmonyPatch(typeof(Projectile), "CheckForFreeInterceptBetween")]
    internal static class HyugaRotationIntercept
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Projectile __instance, Vector3 __0, Vector3 __1, ref bool __result)
        {
            if (!HyugaRotation.Deflect(__instance, __0, __1)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class HyugaRotationImpact
    {
        private static IEnumerable<MethodBase> TargetMethods() =>
            new[] { typeof(Projectile) }.Concat(GenTypes.AllSubclasses(typeof(Projectile)))
                .SelectMany(RinneganProjectileImpactGuardPatch.ImpactMethods);

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Projectile __instance, Thing __0)
        {
            if (!__instance.Spawned || __instance.Destroyed) return false;
            Vector3 from = __instance.ExactPosition;
            Vector3 to = __0 is Pawn pawn ? pawn.Position.ToVector3Shifted() : from;
            return !HyugaRotation.Deflect(__instance, from, to);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    internal static class HyugaCombatDamage
    {
        [ThreadStatic] private static bool returning;

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Thing __instance, DamageInfo dinfo, ref DamageWorker.DamageResult __result)
        {
            if (!(__instance is Pawn guard) || dinfo.Amount <= 0f || dinfo.Instigator == guard ||
                !IsRemoteHit(guard, dinfo) || !HyugaRotation.Active(guard)) return true;

            __result = new DamageWorker.DamageResult { deflected = true };
            Thing attacker = dinfo.Instigator;
            if (!returning && attacker?.Spawned == true && attacker.Map == guard.Map &&
                GenSight.LineOfSight(guard.Position, attacker.Position, guard.Map, skipFirstCell: true))
            {
                returning = true;
                try
                {
                    attacker.TakeDamage(new DamageInfo(dinfo.Def, dinfo.Amount, dinfo.ArmorPenetrationInt,
                        instigator: guard, weapon: dinfo.Weapon, intendedTarget: attacker));
                }
                finally { returning = false; }
            }
            return false;
        }

        private static bool IsRemoteHit(Pawn victim, DamageInfo hit)
        {
            if (hit.Tool != null) return false;
            if (hit.Def.isRanged || hit.Weapon?.IsRangedWeapon == true || hit.Weapon?.projectile != null)
                return true;
            return hit.Def.ExternalViolenceFor(victim) && hit.Instigator?.Spawned == true && hit.Instigator.Map == victim.Map &&
                hit.Instigator.Position.DistanceToSquared(victim.Position) > 4f;
        }

        private static void Postfix(Thing __instance, DamageInfo dinfo, DamageWorker.DamageResult __result)
        {
            if (__result?.totalDamageDealt <= 0f || __result == null || !(__instance is Pawn victim) ||
                !(dinfo.Instigator is Pawn caster) || victim == caster || !caster.Spawned ||
                victim.Map != caster.Map || victim.Position.DistanceToSquared(caster.Position) > 4f ||
                (dinfo.Tool == null && dinfo.Weapon?.IsMeleeWeapon != true) ||
                HyugaTaijutsu.Status(caster, HyugaTaijutsu.LionsDef) == null) return;
            HyugaTaijutsu.Seal(victim, 900);
            HyugaVisuals.Hit(caster, victim, true);
        }
    }
}
