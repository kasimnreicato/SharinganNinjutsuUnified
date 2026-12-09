using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [DefOf]
    internal static class BeastSignatureCloakDefOf
    {
        public static HediffDef NS_BeastSignatureSandArmor = null;
        public static HediffDef NS_BeastSignatureClawBurn = null;
        public static HediffDef NS_BeastSignatureWaterMirror = null;
        public static HediffDef NS_BeastSignatureLavaArmor = null;
        public static HediffDef NS_BeastSignatureSteamStep = null;
        public static HediffDef NS_BeastSignatureAcid = null;
        public static HediffDef NS_BeastSignatureGoldGuard = null;

        static BeastSignatureCloakDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(BeastSignatureCloakDefOf));
    }

    internal static class BeastSignatureCloak
    {
        private const int Second = 60;

        internal static bool CanUse(Pawn caster, int tail, LocalTargetInfo target)
        {
            if (caster?.Spawned != true || !target.IsValid || !target.Cell.InBounds(caster.Map)) return false;
            IntVec3 cell = target.Cell;
            switch (tail)
            {
                case 1:
                case 3:
                case 4:
                    return target.Pawn == caster;
                case 2:
                    return cell != caster.Position && caster.Position.InHorDistOf(cell, 6f);
                case 5:
                    return CanMove(caster, cell, 6f, false);
                case 6:
                    return BeastSignatureEffects.Hostile(caster, target.Pawn) && caster.Position.InHorDistOf(cell, 14f) &&
                        GenSight.LineOfSight(caster.Position, cell, caster.Map);
                case 7:
                    return CanMove(caster, cell, 10f, true);
                case 8:
                    return CanAid(caster, target.Pawn) && RescueLanding(caster, target.Pawn).IsValid;
                case 9:
                    return CanAid(caster, target.Pawn);
                default:
                    return false;
            }
        }

        internal static bool Cast(Pawn caster, int tail, LocalTargetInfo target, float paid)
        {
            if (!CanUse(caster, tail, target)) return false;
            switch (tail)
            {
                case 1:
                    Apply(caster, BeastSignatureCloakDefOf.NS_BeastSignatureSandArmor, 1, 6 * Second, points: 110f);
                    break;
                case 2:
                    return BeginAttack(caster, 2, target, 16);
                case 3:
                    Apply(caster, BeastSignatureCloakDefOf.NS_BeastSignatureWaterMirror, 3, 4 * Second, hits: 1);
                    break;
                case 4:
                    Apply(caster, BeastSignatureCloakDefOf.NS_BeastSignatureLavaArmor, 4, 6 * Second, hits: 3);
                    break;
                case 5:
                    caster.pather?.StopDead();
                    Apply(caster, BeastSignatureCloakDefOf.NS_BeastSignatureSteamStep, 5, 24, destination: target.Cell);
                    break;
                case 6:
                    return BeginAttack(caster, 6, target, 20);
                case 7:
                    BeastSignatureVfx.Cast(caster, target.Cell, tail, false);
                    Move(caster, target.Cell);
                    BeastSignatureVfx.Impact(caster.Map, caster.DrawPos, tail, false);
                    break;
                case 8:
                    Pawn ally = target.Pawn;
                    IntVec3 landing = RescueLanding(caster, ally);
                    if (!landing.IsValid) return false;
                    Vector3 pickup = ally.DrawPos;
                    Move(ally, landing);
                    BeastSignatureVfx.Rescue(caster, pickup, ally.DrawPos);
                    BeastSignatureVfx.Impact(caster.Map, ally.DrawPos, tail, false, .85f);
                    break;
                case 9:
                    GoldSupport(caster, target.Pawn, paid);
                    break;
            }
            return true;
        }

        private static bool CanAid(Pawn caster, Pawn ally) => ally?.Spawned == true && !ally.Dead &&
            ally != caster && ally.Map == caster.Map && BeastSignatureEffects.Allies(caster, ally) &&
            caster.Position.InHorDistOf(ally.Position, 12f) && GenSight.LineOfSight(caster.Position, ally.Position, caster.Map);

        private static bool BeginAttack(Pawn caster, int tail, LocalTargetInfo target, int windup)
        {
            Map map = caster.Map;
            var attacks = NinjaMapComponents225.Get<MapComponent_BeastSignatureCloakAttacks>(map);
            if (attacks == null) return false;
            IntVec3 origin = caster.Position;
            IntVec3 aim = target.Cell;
            IntVec3 visualEnd = aim;
            if (tail == 2)
            {
                Vector3 direction = (aim - origin).ToVector3().normalized;
                var rayEnd = new IntVec3(Mathf.Clamp(origin.x + Mathf.RoundToInt(direction.x * 6f), 0, map.Size.x - 1), 0,
                    Mathf.Clamp(origin.z + Mathf.RoundToInt(direction.z * 6f), 0, map.Size.z - 1));
                visualEnd = origin;
                foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(origin, rayEnd))
                {
                    if (cell == origin) continue;
                    if (!GenSight.LineOfSight(origin, cell, map))
                    {
                        if (visualEnd == origin) visualEnd = cell;
                        break;
                    }
                    visualEnd = cell;
                }
                if (GenSight.LineOfSight(origin, rayEnd, map)) visualEnd = rayEnd;
            }
            attacks.Enqueue(caster, target.Pawn, origin, aim, tail, windup);
            BeastSignatureVfx.Cast(caster, visualEnd, tail, false);
            return true;
        }

        internal static void BlueClaws(Pawn caster, IntVec3 origin, IntVec3 aim)
        {
            Map map = caster.Map;
            Vector3 facing = (aim - origin).ToVector3().normalized;
            foreach (Pawn victim in BeastSignatureEffects.Enemies(caster, origin, 6f))
            {
                Vector3 offset = (victim.Position - origin).ToVector3();
                if (offset.sqrMagnitude < .01f || Vector3.Dot(offset.normalized, facing) < .7071f ||
                    !GenSight.LineOfSight(origin, victim.Position, map)) continue;
                BeastSignatureVfx.Impact(map, victim.DrawPos, 2, false, .75f);
                BeastSignatureEffects.Damage(caster, victim, DamageDefOf.Flame, 36f);
                if (victim.Spawned && !victim.Dead)
                    Apply(victim, BeastSignatureCloakDefOf.NS_BeastSignatureClawBurn, 2, 3 * Second,
                        source: caster, hits: 3, delay: Second);
            }
        }

        internal static void Acid(Pawn caster, Pawn victim, IntVec3 origin, IntVec3 aim)
        {
            if (!BeastSignatureEffects.Hostile(caster, victim) || !aim.InHorDistOf(victim.Position, 1.5f) ||
                !GenSight.LineOfSight(origin, victim.Position, caster.Map))
            {
                BeastSignatureVfx.Impact(caster.Map, aim.ToVector3Shifted(), 6, false, .65f);
                return;
            }
            DamageDef damage = DefDatabase<DamageDef>.GetNamedSilentFail("AcidBurn") ?? DamageDefOf.Burn;
            BeastSignatureVfx.Impact(victim.Map, victim.DrawPos, 6, false, .82f);
            BeastSignatureEffects.Damage(caster, victim, damage, 24f);
            if (victim.Spawned && !victim.Dead)
                Apply(victim, BeastSignatureCloakDefOf.NS_BeastSignatureAcid, 6, 6 * Second);
        }

        private static void GoldSupport(Pawn caster, Pawn ally, float paid)
        {
            BeastSignatureVfx.Cast(caster, ally.Position, 9, false);
            HediffComp_Chakra chakra = ChakraUtility.Comp(ally);
            if (chakra != null)
            {
                float transferred = Mathf.Min(Mathf.Clamp(paid - 35f, 0f, 150f), Mathf.Max(0f, chakra.Maximum - chakra.chakra));
                chakra.chakra += transferred;
            }
            Apply(ally, BeastSignatureCloakDefOf.NS_BeastSignatureGoldGuard, 9, 6 * Second, points: 90f);
        }

        private static IntVec3 RescueLanding(Pawn caster, Pawn ally)
        {
            Map map = caster.Map;
            IntVec3 closest = IntVec3.Invalid;
            int closestDistance = int.MaxValue;
            foreach (IntVec3 offset in GenAdj.AdjacentCells)
            {
                IntVec3 cell = caster.Position + offset;
                if (!OpenGround(ally, cell, true) || cell == ally.Position ||
                    !GenSight.LineOfSight(ally.Position, cell, map) ||
                    !TraversableLine(caster, caster.Position, cell, true)) continue;
                bool hazard = false;
                foreach (Thing thing in cell.GetThingList(map))
                    if (thing is Fire || thing is Building_Trap) { hazard = true; break; }
                if (hazard) continue;
                int distance = cell.DistanceToSquared(ally.Position);
                if (distance >= closestDistance) continue;
                closest = cell;
                closestDistance = distance;
            }
            return closest;
        }

        private static bool CanMove(Pawn pawn, IntVec3 destination, float range, bool leap) =>
            destination != pawn.Position && pawn.Position.InHorDistOf(destination, range) &&
            OpenGround(pawn, destination, true) && TraversableLine(pawn, pawn.Position, destination, leap);

        private static bool OpenGround(Pawn pawn, IntVec3 cell, bool unoccupied)
        {
            Map map = pawn.Map;
            return cell.InBounds(map) && !cell.Fogged(map) && WaterCloneUtility.Standable(pawn, cell) &&
                !(cell.GetEdifice(map) is Building_Door door && !door.Open) &&
                (!unoccupied || cell.GetFirstPawn(map) == null || cell.GetFirstPawn(map) == pawn);
        }

        private static bool AirClear(Map map, IntVec3 cell)
        {
            if (!cell.InBounds(map) || cell.Fogged(map)) return false;
            Building building = cell.GetEdifice(map);
            if (building is Building_Door door) return door.Open;
            return building == null || building.def.building?.isFence == true ||
                !NinjutsuWalls204.Blocks(building);
        }

        private static bool StepClear(Pawn pawn, IntVec3 from, IntVec3 to, bool leap)
        {
            bool Clear(IntVec3 cell, bool requireVacant) => leap ? AirClear(pawn.Map, cell) : OpenGround(pawn, cell, requireVacant);
            return Clear(to, true) && (to.x == from.x || to.z == from.z ||
                (Clear(new IntVec3(from.x, 0, to.z), false) && Clear(new IntVec3(to.x, 0, from.z), false)));
        }

        private static bool TraversableLine(Pawn pawn, IntVec3 origin, IntVec3 destination, bool leap)
        {
            IntVec3 last = origin;
            foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(origin, destination))
            {
                if (cell == last) continue;
                if (!StepClear(pawn, last, cell, leap)) return false;
                last = cell;
            }
            return last == destination || StepClear(pawn, last, destination, leap);
        }

        internal static bool DashStep(Pawn pawn, IntVec3 start, IntVec3 destination)
        {
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed || !pawn.Position.InHorDistOf(destination, 6f) ||
                pawn.Position == destination || pawn.stances?.stunner?.Stunned == true || FiveElementUtility.Restrained(pawn)) return false;
            IntVec3 origin = pawn.Position;
            IntVec3 next = IntVec3.Invalid;
            bool foundOrigin = origin == start;
            foreach (IntVec3 cell in GenSight.PointsOnLineOfSight(start, destination))
            {
                if (cell == origin) { foundOrigin = true; continue; }
                if (foundOrigin) { next = cell; break; }
            }
            if (!foundOrigin) return false;
            if (!next.IsValid) next = destination;
            if (!StepClear(pawn, origin, next, false)) return false;
            Move(pawn, next);
            BeastSignatureVfx.SteamStep(pawn.Map, origin, next);
            if (next != destination) return true;
            BeastSignatureVfx.Impact(pawn.Map, pawn.DrawPos, 5, false, .7f);
            return false;
        }

        private static void Move(Pawn pawn, IntVec3 cell)
        {
            pawn.pather?.StopDead();
            pawn.Position = cell;
            pawn.Notify_Teleported(false, false);
        }

        internal static HediffComp_BeastSignatureCloak Get(Pawn pawn, HediffDef def) =>
            def == null ? null : pawn?.health?.hediffSet?.GetFirstHediffOfDef(def)?.TryGetComp<HediffComp_BeastSignatureCloak>();

        internal static bool Guardable(Pawn pawn, DamageInfo damage) => pawn?.Dead == false && damage.Amount > 0f &&
            !float.IsNaN(damage.Amount) && !float.IsInfinity(damage.Amount) && damage.Def?.harmsHealth == true &&
            damage.Def.ExternalViolenceFor(pawn);

        internal static void AbsorbGuards(Pawn pawn, ref DamageInfo damage)
        {
            Get(pawn, BeastSignatureCloakDefOf.NS_BeastSignatureSandArmor)?.Absorb(ref damage);
            if (damage.Amount > 0f) Get(pawn, BeastSignatureCloakDefOf.NS_BeastSignatureGoldGuard)?.Absorb(ref damage);
        }

        private static void Apply(Pawn pawn, HediffDef def, int tail, int duration, Pawn source = null,
            float points = 0f, int hits = 0, int delay = 0, IntVec3 destination = default)
        {
            var effect = Get(pawn, def) ?? pawn.health.AddHediff(def).TryGetComp<HediffComp_BeastSignatureCloak>();
            effect.Arm(tail, duration, source, points, hits, delay, destination);
        }
    }

    public sealed class MapComponent_BeastSignatureCloakAttacks : MapComponent
    {
        private sealed class Attack : IExposable
        {
            internal Pawn caster, victim;
            internal IntVec3 origin, aim;
            internal int tail, resolveAt;

            public Attack() { }

            public void ExposeData()
            {
                Scribe_References.Look(ref caster, "caster");
                Scribe_References.Look(ref victim, "victim");
                Scribe_Values.Look(ref origin, "origin");
                Scribe_Values.Look(ref aim, "aim");
                Scribe_Values.Look(ref tail, "tail");
                Scribe_Values.Look(ref resolveAt, "resolveAt");
            }
        }

        private List<Attack> pending = new List<Attack>();

        public MapComponent_BeastSignatureCloakAttacks(Map map) : base(map) { }

        internal void Enqueue(Pawn caster, Pawn victim, IntVec3 origin, IntVec3 aim, int tail, int delay)
        {
            pending.Add(new Attack { caster = caster, victim = victim, origin = origin, aim = aim,
                tail = tail, resolveAt = Find.TickManager.TicksGame + delay });
        }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            for (int i = pending.Count - 1; i >= 0; --i)
            {
                Attack attack = pending[i];
                if (attack.resolveAt > now) continue;
                pending.RemoveAt(i);
                if (attack.caster?.Spawned != true || attack.caster.Map != map) continue;
                if (attack.tail == 2) BeastSignatureCloak.BlueClaws(attack.caster, attack.origin, attack.aim);
                else if (attack.tail == 6) BeastSignatureCloak.Acid(attack.caster, attack.victim, attack.origin, attack.aim);
                else if (attack.tail == 4 && BeastSignatureEffects.Hostile(attack.caster, attack.victim))
                {
                    BeastSignatureVfx.Impact(map, attack.victim.DrawPos, 4, false, .8f);
                    BeastSignatureEffects.Damage(attack.caster, attack.victim, DamageDefOf.Flame, 25f);
                }
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref pending, "beastCloakAttacks", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) pending ??= new List<Attack>();
        }
    }

    public sealed class HediffCompProperties_BeastSignatureCloak : HediffCompProperties
    {
        public HediffCompProperties_BeastSignatureCloak() => compClass = typeof(HediffComp_BeastSignatureCloak);
    }

    public sealed class HediffComp_BeastSignatureCloak : HediffComp
    {
        private int tail, expires, nextTick, hits;
        private float points;
        private Pawn source;
        private IntVec3 dashOrigin, destination;
        private Map presentationMap;
        private Pawn lastCounterAttacker;
        private int lastCounterTick = -1;

        private static int Now => Find.TickManager.TicksGame;
        internal bool Active => expires > Now;
        public override bool CompShouldRemove => expires <= Now &&
            (tail != 2 || hits == 0 || parent.pawn.Dead || !parent.pawn.Spawned);

        internal void Arm(int abilityTail, int duration, Pawn caster, float capacity, int charges, int delay, IntVec3 aim)
        {
            StopPresentation();
            tail = abilityTail;
            expires = Now + duration;
            nextTick = Now + delay;
            source = caster;
            points = capacity;
            hits = charges;
            dashOrigin = parent.pawn.Position;
            destination = aim;
            StartPresentation();
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref tail, "signatureTail");
            Scribe_Values.Look(ref expires, "signatureExpires");
            Scribe_Values.Look(ref nextTick, "signatureNextTick");
            Scribe_Values.Look(ref hits, "signatureCharges");
            Scribe_Values.Look(ref points, "signatureShieldPoints");
            Scribe_Values.Look(ref dashOrigin, "signatureDashOrigin");
            Scribe_Values.Look(ref destination, "signatureDestination");
            Scribe_References.Look(ref source, "signatureSource");
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            TickEffect();
        }

#if RIMWORLD_1_7
        public override void CompPostTickInterval(ref float severityAdjustment, int delta)
        {
            base.CompPostTickInterval(ref severityAdjustment, delta);
            TickEffect();
        }
#endif

        private void TickEffect()
        {
            Pawn pawn = parent.pawn;
            if (pawn.Spawned && Active && presentationMap != pawn.Map) StartPresentation();
            if (tail == 2 && Now >= nextTick && hits > 0)
            {
                hits--;
                nextTick += 60;
                if (BeastSignatureEffects.Hostile(source, pawn))
                {
                    BeastSignatureVfx.Impact(pawn.Map, pawn.DrawPos, 2, false, .43f);
                    BeastSignatureEffects.Damage(source, pawn, DamageDefOf.Flame, 6f);
                }
            }
            else if (tail == 5 && Active && Now >= nextTick)
            {
                nextTick = Now + 2;
                if (!BeastSignatureCloak.DashStep(pawn, dashOrigin, destination)) expires = Now;
            }
        }

        public override void CompPostPostRemoved()
        {
            StopPresentation();
            base.CompPostPostRemoved();
        }

        private void StartPresentation()
        {
            Pawn pawn = parent.pawn;
            if (!pawn.Spawned || !Active) return;
            presentationMap = pawn.Map;
            int duration = expires - Now;
            if (tail == 3)
                BeastSignatureVfx.Mirror(pawn, pawn.DrawPos + pawn.Rotation.FacingCell.ToVector3() * .48f, duration);
            else if (tail == 1 || tail == 4 || tail == 9)
                BeastSignatureVfx.Shield(pawn, tail, false, duration);
        }

        private void StopPresentation()
        {
            if (presentationMap == null) return;
            if (tail == 3)
                BeastSignatureVfx.Stop(parent.pawn, tail, false, BeastSignatureMotion.Mirror);
            else if (tail == 1 || tail == 4 || tail == 9)
                BeastSignatureVfx.Stop(parent.pawn, tail, false, BeastSignatureMotion.Shield);
            presentationMap = null;
        }

        private void Break(Vector3 position)
        {
            StopPresentation();
            if (parent.pawn.Spawned) BeastSignatureVfx.Impact(parent.pawn.Map, position, tail, false, 1.1f);
            expires = Now;
        }

        internal void Absorb(ref DamageInfo damage)
        {
            if (!Active || points <= 0f) return;
            float used = Mathf.Min(damage.Amount, points);
            points -= used;
            damage.SetAmount(damage.Amount - used);
            if (points <= .001f) Break(parent.pawn.DrawPos);
        }

        internal bool Intercept(Vector3 contact)
        {
            if (!Active || hits == 0) return false;
            hits = 0;
            Break(contact);
            parent.pawn.health.RemoveHediff(parent);
            return true;
        }

        internal void Counter(Pawn attacker)
        {
            if (!Active || hits <= 0 || (lastCounterAttacker == attacker && lastCounterTick == Now)) return;
            Pawn defender = parent.pawn;
            var attacks = NinjaMapComponents225.Get<MapComponent_BeastSignatureCloakAttacks>(defender.Map);
            if (attacks == null) return;
            lastCounterAttacker = attacker;
            lastCounterTick = Now;
            hits--;
            if (hits == 0) Break(defender.DrawPos);
            // Keep the attacker’s melee verb and damage transaction intact until it returns.
            attacks.Enqueue(defender, attacker, defender.Position, attacker.Position, 4, 1);
        }
    }

    [HarmonyPatch(typeof(BeastCloakShield), nameof(BeastCloakShield.Absorb))]
    internal static class BeastSignatureLegacyCloakGuardPatch
    {
        private static bool Prefix(Pawn pawn, ref DamageInfo info, ref float __result)
        {
            if (!BeastSignatureCloak.Guardable(pawn, info)) return true;
            BeastSignatureLavaArmorPatch.NotifyContact(pawn, info);
            float before = info.Amount;
            BeastSignatureCloak.AbsorbGuards(pawn, ref info);
            if (info.Amount > 0f) return true;
            __result = before;
            return false;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PreApplyDamage))]
    internal static class BeastSignatureShieldsPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Pawn __instance, ref DamageInfo dinfo, ref bool absorbed)
        {
            if (!BeastSignatureCloak.Guardable(__instance, dinfo)) return true;
            BeastSignatureCloak.AbsorbGuards(__instance, ref dinfo);
            if (dinfo.Amount > 0f) return true;
            absorbed = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(Bullet), "Impact", new[] { typeof(Thing), typeof(bool) })]
    internal static class BeastSignatureWaterMirrorPatch
    {
        private static void Prefix(Bullet __instance, ref Thing hitThing, ref bool blockedByShield)
        {
            if (blockedByShield || !(hitThing is Pawn pawn) || pawn.Dead || !pawn.Spawned ||
                __instance.Launcher == pawn || __instance is Projectile_TailedBeastAirBullet ||
                __instance is Projectile_FumaShuriken) return;
            if (!Ordinary(__instance.def)) return;
            var mirror = BeastSignatureCloak.Get(pawn, BeastSignatureCloakDefOf.NS_BeastSignatureWaterMirror);
            if (mirror?.Intercept(__instance.ExactPosition) != true) return;
            // Native Bullet.Impact checks the target independently of blockedByShield.
            // Both arguments must change to route through the no-hit shield impact.
            hitThing = null;
            blockedByShield = true;
        }

        internal static bool Ordinary(ThingDef def)
        {
            var properties = def?.projectile;
            if (properties?.damageDef?.harmsHealth != true || properties.flyOverhead || properties.explosionRadius > 0f) return false;
            if (def.comps != null)
                foreach (CompProperties comp in def.comps)
                    if (comp?.compClass?.Name is "CompExplosive" or "CompExplosiveCE" or "CompFragments") return false;
            return true;
        }
    }

    [HarmonyPatch]
    internal static class BeastSignatureCombatExtendedMirrorPatch
    {
        private static readonly Type ProjectileType = AccessTools.TypeByName("CombatExtended.ProjectileCE");
        private static readonly Type BulletType = AccessTools.TypeByName("CombatExtended.BulletCE");
        private static readonly FieldInfo Launcher = ProjectileType == null ? null : AccessTools.Field(ProjectileType, "launcher");
        private static readonly MethodInfo Impact = BulletType == null ? null : AccessTools.DeclaredMethod(BulletType, "Impact", new[] { typeof(Thing) });

        private static bool Prepare() => Impact != null && Launcher != null;
        private static MethodBase TargetMethod() => Impact;

        private static void Prefix(Thing __instance, ref Thing __0)
        {
            if (!(__0 is Pawn pawn) || !pawn.Spawned || pawn.Dead ||
                !BeastSignatureWaterMirrorPatch.Ordinary(__instance.def)) return;
            var mirror = BeastSignatureCloak.Get(pawn, BeastSignatureCloakDefOf.NS_BeastSignatureWaterMirror);
            if (mirror?.Active == true && Launcher.GetValue(__instance) != pawn && mirror.Intercept(__instance.DrawPos))
                __0 = null;
        }
    }

    [HarmonyPatch(typeof(ArmorUtility), "ApplyArmor")]
    internal static class BeastSignatureAcidArmorPatch
    {
        private static void Prefix(ref float __1, Thing __3, ref DamageDef __4, Pawn __5)
        {
            // Natural armor is adjusted by the hediff. This pass handles the separately
            // evaluated armor values of worn clothing in the native armor pipeline.
            StatDef armor = __4?.armorCategory?.armorRatingStat;
            if (!(__3 is Apparel) || (armor != StatDefOf.ArmorRating_Sharp && armor != StatDefOf.ArmorRating_Blunt)) return;
            if (BeastSignatureCloak.Get(__5, BeastSignatureCloakDefOf.NS_BeastSignatureAcid)?.Active == true)
                __1 = Mathf.Max(0f, __1 - .25f);
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage), new[] { typeof(DamageInfo), typeof(float) })]
    internal static class BeastSignatureLavaArmorPatch
    {
        private static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            if (totalDamageDealt > 0f) NotifyContact(__instance, dinfo);
        }

        internal static void NotifyContact(Pawn defender, DamageInfo damage)
        {
            if (!(damage.Instigator is Pawn attacker)) return;
            var armor = BeastSignatureCloak.Get(defender, BeastSignatureCloakDefOf.NS_BeastSignatureLavaArmor);
            if (armor?.Active != true) return;
            NinjaMeleeScope melee = NinjaMeleeScope.Current;
            bool meleeHit = (melee?.caster == attacker && melee.target == defender) ||
                ((damage.Weapon?.IsMeleeWeapon == true || damage.WeaponBodyPartGroup != null) &&
                attacker.Position.InHorDistOf(defender.Position, 2f));
            if (meleeHit && BeastSignatureEffects.Hostile(defender, attacker)) armor.Counter(attacker);
        }
    }
}
