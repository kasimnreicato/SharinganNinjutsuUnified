using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    internal static class ByakuganMarks
    {
        internal const float DamageBonus = 1.5f, FacingSpeed = 1.2f, MaxBulletDodge = .7f;
        internal static bool Active(Pawn caster) => caster?.Spawned == true && !caster.Dead && !caster.Downed &&
            HyugaTaijutsu.HasMode(caster) && Byakugan.EyeCount(caster) > 0 && !ChakraUtility.IsFullySealed(caster);

        internal static bool IsMarked(Pawn caster, Pawn target) => Active(caster) && target?.Spawned == true &&
            target != caster && !target.Dead && !target.Downed && target.Map == caster.Map &&
            target.HostileTo(caster) && target.Position.InHorDistOf(caster.Position, Byakugan.Radius(caster)) &&
            !target.Position.Fogged(caster.Map);

        internal static List<Pawn> Targets(Pawn caster)
        {
            var state = HyugaTaijutsu.Status(caster, HyugaTaijutsu.ActiveDef)?.TryGetComp<HediffComp_ByakuganMode>();
            if (state == null) return null;
            int now = Find.TickManager.TicksGame;
            if (now < state.markTick || now - state.markTick >= 15)
            {
                state.marked.Clear();
                if (Active(caster)) foreach (var pawn in caster.Map.mapPawns.AllPawnsSpawned)
                    if (IsMarked(caster, pawn)) state.marked.Add(pawn);
                state.markTick = now;
            }
            return state.marked;
        }

        internal static bool Facing(Pawn caster)
        {
            if (!Active(caster)) return false;
            var targets = Targets(caster);
            if (targets == null) return false;
            Vector3 forward = caster.Rotation.FacingCell.ToVector3();
            foreach (var target in targets)
            {
                if (!IsMarked(caster, target)) continue;
                Vector3 direction = (target.Position - caster.Position).ToVector3().normalized;
                if (Vector3.Dot(forward, direction) >= .7071067f) return true;
            }
            return false;
        }

        internal static float DamageFactor(Pawn caster, Pawn target) => IsMarked(caster, target) ? DamageBonus : 1f;
        internal static float DodgeChance(Pawn defender)
        {
            var body = TaijutsuUtility.Get(defender);
            if (body == null) return 0f;
            float sum = NinjaAttributes.DisplayLevel(body.endurance) + NinjaAttributes.DisplayLevel(body.agility) +
                NinjaAttributes.DisplayLevel(body.strength);
            return MaxBulletDodge * Mathf.Clamp01(sum / (NinjaAttributes.MaxLevel * 3f));
        }

    }

    public sealed class MapComponent_ByakuganMarks : MapComponent
    {
        private readonly HashSet<Pawn> drawn = new HashSet<Pawn>();
        private Material material;
        public MapComponent_ByakuganMarks(Map map) : base(map) { }
        public override void MapComponentDraw()
        {
            if (Find.CurrentMap != map) return;
            drawn.Clear();
            foreach (var caster in map.mapPawns.AllPawnsSpawned)
            {
                if (caster.Faction != Faction.OfPlayer || !ByakuganMarks.Active(caster)) continue;
                var targets = ByakuganMarks.Targets(caster); if (targets == null) continue;
                foreach (var target in targets)
                {
                    if (!ByakuganMarks.IsMarked(caster, target) || !drawn.Add(target)) continue;
                    if (material == null) material = MaterialPool.MatFrom("Things/Mote/ByakuganContact",
                        ShaderDatabase.TransparentPostLight, new Color(.3f, .75f, 1f, .9f));
                    Vector3 at = target.DrawPos + Vector3.forward * .8f;
                    at.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                    Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(at, Quaternion.identity,
                        new Vector3(.65f, 1f, .65f)), material, 0);
                }
            }
        }
    }

    [HarmonyPatch(typeof(StatExtension), nameof(StatExtension.GetStatValue))]
    internal static class ByakuganFacingStats
    {
        [HarmonyPriority(Priority.Last - 20)]
        private static void Postfix(Thing thing, StatDef stat, ref float __result)
        {
            bool movement = stat == StatDefOf.MoveSpeed;
            bool attack = stat == StatDefOf.MeleeCooldownFactor || stat.defName == "RangedCooldownFactor" ||
                stat == StatDefOf.AimingDelayFactor;
            if ((!movement && !attack) || !ByakuganMarks.Facing(thing as Pawn)) return;
            __result *= movement ? ByakuganMarks.FacingSpeed : 1f / ByakuganMarks.FacingSpeed;
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    internal static class ByakuganMarkedDamage
    {
        [HarmonyPriority(Priority.Last - 20)]
        private static void Prefix(Thing __instance, ref DamageInfo dinfo)
        {
            if (dinfo.Amount <= 0f || dinfo.Def?.harmsHealth != true || !(__instance is Pawn target) ||
                !(dinfo.Instigator is Pawn caster) || !dinfo.Def.ExternalViolenceFor(target)) return;
            dinfo.SetAmount(dinfo.Amount * ByakuganMarks.DamageFactor(caster, target));
        }
    }

    [HarmonyPatch]
    internal static class ByakuganBulletDodge
    {
        private sealed class Attempts
        {
            internal readonly HashSet<Pawn> defenders = new HashSet<Pawn>();
            public Attempts() { }
        }
        private static readonly ConditionalWeakTable<Projectile, Attempts> attempts = new ConditionalWeakTable<Projectile, Attempts>();
        private static IEnumerable<MethodBase> TargetMethods() => new[] { typeof(Projectile) }
            .Concat(GenTypes.AllSubclasses(typeof(Projectile))).SelectMany(RinneganProjectileImpactGuardPatch.ImpactMethods);

        internal static bool BulletLike(Projectile shot) => shot?.def?.projectile != null &&
            shot.def.projectile.explosionRadius <= 0f && !shot.def.projectile.flyOverhead &&
            (shot is Bullet || shot.def.projectile.damageDef == DamageDefOf.Bullet);

        internal static bool Eligible(Projectile shot, Pawn defender) => BulletLike(shot) &&
            shot.Launcher is Pawn shooter && ByakuganMarks.IsMarked(defender, shooter);

        internal static bool TryDodge(Projectile shot, Pawn defender)
        {
            if (shot?.Spawned != true || shot.Destroyed || defender?.stances?.stunner?.Stunned == true ||
                !Eligible(shot, defender)) return false;
            if (!attempts.GetOrCreateValue(shot).defenders.Add(defender)) return false;
            float chance = ByakuganMarks.DodgeChance(defender);
            if (chance <= 0f || !Rand.Chance(chance)) return false;
            var map = shot.Map;
            shot.Destroy(DestroyMode.Vanish);
            FleckMaker.Static(defender.DrawPos, map, DefDatabase<FleckDef>.GetNamed("SC_ByakuganContact"), .45f);
            return true;
        }

        [HarmonyPriority(Priority.First - 20)]
        private static bool Prefix(Projectile __instance, Thing __0) =>
            !(__0 is Pawn defender) || !TryDodge(__instance, defender);
    }
}
