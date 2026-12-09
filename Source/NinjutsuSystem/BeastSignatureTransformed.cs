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
    internal static class BeastSignatureTransformed
    {
        internal const string SandRoot = "NS_BeastSignatureSandRoot";
        internal const string SandSeal = "NS_BeastSignatureSandSeal";
        internal const string BlueBurn = "NS_BeastSignatureBlueBurn";
        internal const string LavaSlow = "NS_BeastSignatureLavaSlow";
        internal const string AcidArmor = "NS_BeastSignatureAcidArmor";
        internal const string PowderAim = "NS_BeastSignaturePowderAim";
        internal const string InkSlow = "NS_BeastSignatureInkSlow";
        internal const string BoilSpeed = "NS_BeastSignatureBoilSpeed";
        internal const float BreathRange = 24f;
        internal const float BreathHalfAngle = 42.5f;
        internal const float RushRange = 36f;
        private const int SandRootTicks = 480;
        private const int SandSealTicks = 300;

        internal static bool CanUse(Pawn caster, int tail, LocalTargetInfo target)
        {
            Map map = caster?.Map;
            if (map == null || !target.IsValid || !target.Cell.InBounds(map)) return false;
            if (target.HasThing && (!target.Thing.Spawned || target.Thing.Map != map)) return false;

            switch (tail)
            {
                case 1: return caster.Position.InHorDistOf(target.Cell, 24f);
                case 2: return target.Cell != caster.Position && caster.Position.InHorDistOf(target.Cell, BreathRange);
                case 3: return target.Cell != caster.Position;
                case 4: return caster.Position.InHorDistOf(target.Cell, 28f);
                case 5:
                    return Enemy(caster, target.Pawn) && caster.Position.InHorDistOf(target.Cell, RushRange) &&
                        caster.jobs != null && !Has(caster, SandRoot) && caster.CanReach(target, PathEndMode.Touch, Danger.Deadly);
                case 6: return caster.Position.InHorDistOf(target.Cell, 22f);
                case 7: return caster.Position.InHorDistOf(target.Cell, 32f);
                case 8: return caster.Position.InHorDistOf(target.Cell, 10f) && DecoyCell(map, target.Cell);
                case 9: return Enemy(caster, target.Pawn) && caster.Position.InHorDistOf(target.Cell, 20f);
                default: return false;
            }
        }

        internal static bool Cast(Pawn caster, int tail, LocalTargetInfo target, float paid)
        {
            if (!CanUse(caster, tail, target)) return false;
            Map map = caster.Map;
            IntVec3 cell = target.Cell;
            var state = NinjaMapComponents225.Get<MapComponent_BeastSignatureFull>(map);
            if (state == null) return false;
            if (tail != 3 && tail != 5 && tail != 7) BeastSignatureVfx.Cast(caster, cell, tail, true);

            switch (tail)
            {
                case 1:
                    foreach (Pawn victim in BeastSignatureEffects.Enemies(caster, cell, 8f))
                    {
                        if (!Enemy(caster, victim)) continue;
                        BindWithSand(victim);
                    }
                    BeastSignatureVfx.Impact(map, cell.ToVector3Shifted(), 1, true, 2.35f);
                    break;
                case 2:
                    state.StartBreath(caster, Direction(caster.Position, cell));
                    break;
                case 3:
                    state.StartShield(caster, Direction(caster.Position, cell));
                    break;
                case 4:
                    state.AddZone(FullBeastFieldKind.Lava, caster, cell);
                    break;
                case 5:
                    if (ReachabilityImmediate.CanReachImmediate(caster, target, PathEndMode.Touch))
                    {
                        BeastSignatureVfx.Cast(caster, cell, tail, true);
                        FinishRush(caster, target.Pawn);
                        return true;
                    }
                    var rush = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_BeastSignatureBoilRush"), target);
                    rush.locomotionUrgency = LocomotionUrgency.Sprint;
                    rush.playerForced = caster.Faction == Faction.OfPlayer;
                    caster.jobs.StartJob(rush, JobCondition.InterruptForced);
                    return caster.CurJob == rush;
                case 6:
                    state.AddZone(FullBeastFieldKind.Acid, caster, cell);
                    break;
                case 7:
                    var shotDef = DefDatabase<ThingDef>.GetNamed("NS_BeastSignaturePowderProjectile");
                    var projectile = (Projectile_BeastSignaturePowder)GenSpawn.Spawn(shotDef, caster.Position, map);
                    projectile.Launch(caster, caster.DrawPos, target, target,
                        ProjectileHitFlags.IntendedTarget | ProjectileHitFlags.NonTargetWorld);
                    projectile.StartWake();
                    break;
                case 8:
                    var decoy = (Building_BeastSignatureInkDecoy)ThingMaker.MakeThing(
                        DefDatabase<ThingDef>.GetNamed("NS_BeastSignatureInkDecoy"));
                    decoy.Initialize(caster);
                    GenSpawn.Spawn(decoy, cell, map, WipeMode.VanishOrMoveAside);
                    break;
                case 9:
                    state.AddClaw(caster, target.Pawn);
                    break;
            }
            return true;
        }

        internal static bool Enemy(Pawn caster, Pawn target) => BeastSignatureEffects.Hostile(caster, target);

        internal static bool Has(Pawn pawn, string status)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(status);
            return def != null && pawn?.health?.hediffSet?.GetFirstHediffOfDef(def) is Hediff effect && !effect.ShouldRemove;
        }

        internal static void Apply(Pawn pawn, string status, int ticks)
        {
            if (pawn?.health == null || pawn.Dead || pawn.Destroyed) return;
            HediffDef def = DefDatabase<HediffDef>.GetNamed(status);
            Hediff effect = pawn.health.hediffSet.GetFirstHediffOfDef(def) ?? pawn.health.AddHediff(def);
            var timer = effect.TryGetComp<HediffComp_Disappears>();
            if (timer != null) timer.ticksToDisappear = Math.Max(timer.ticksToDisappear, ticks);
        }

        internal static void Remove(Pawn pawn, string status)
        {
            var def = DefDatabase<HediffDef>.GetNamedSilentFail(status);
            if (def != null && pawn?.health?.hediffSet?.GetFirstHediffOfDef(def) is Hediff effect)
                pawn.health.RemoveHediff(effect);
        }

        private static void BindWithSand(Pawn victim)
        {
            Apply(victim, SandRoot, SandRootTicks);
            Apply(victim, SandSeal, SandSealTicks);
            BeastSignatureVfx.Binding(victim, SandRootTicks);
            string chakraCast = victim.CurJob?.ability?.def?.defName ?? NinjutsuCastFeedback.CurrentAbility(victim);
            if (SealingRules.Blocked(chakraCast, ChakraAffinityUtility.IsTaijutsu(chakraCast), false, true, false, false))
            {
                NinjutsuCastState.ForceInterrupt(victim);
                if (victim.CurJob?.ability != null) victim.jobs.EndCurrentJob(JobCondition.InterruptForced, false);
            }
            TailedBeastReservoir beast = JinchurikiHost.Record(victim)?.reservoir;
            if (beast?.queuedBombs > 0)
            {
                beast.CancelAttack();
                beast.nextBombTick = Math.Max(beast.nextBombTick, Find.TickManager.TicksGame + SandSealTicks);
                NinjutsuStageAudio.EndCharge(victim, true);
            }
        }

        internal static Vector3 Direction(IntVec3 from, IntVec3 to) => (to - from).ToVector3().Yto0().normalized;

        internal static List<Pawn> Cone(Pawn caster, Vector3 direction, float radius, float halfAngle)
        {
            float threshold = Mathf.Cos(halfAngle * Mathf.Deg2Rad);
            return BeastSignatureEffects.Enemies(caster, caster.Position, radius)
                .Where(pawn => Enemy(caster, pawn) && Vector3.Dot(direction, Direction(caster.Position, pawn.Position)) >= threshold &&
                    GenSight.LineOfSight(caster.Position, pawn.Position, caster.Map, true)).ToList();
        }

        internal static void FinishRush(Pawn caster, Pawn target)
        {
            if (!Enemy(caster, target) || !ReachabilityImmediate.CanReachImmediate(caster, target, PathEndMode.Touch))
                return;

            Map map = caster.Map;
            IntVec3 impact = target.Position;
            var splash = BeastSignatureEffects.Enemies(caster, impact, 6f)
                .Where(pawn => pawn != target && Enemy(caster, pawn) && GenSight.LineOfSight(impact, pawn.Position, map, true))
                .ToList();
            BeastSignatureEffects.Damage(caster, target, DamageDefOf.Blunt, 245f);
            if (target.Spawned && !target.Dead) target.stances?.stunner?.StunFor(180, caster, false);
            foreach (Pawn victim in splash)
            {
                BeastSignatureEffects.Damage(caster, victim, DamageDefOf.Blunt, 120f);
                if (victim.Spawned && !victim.Dead) BeastSignatureEffects.Knockback(caster, victim, 5);
            }
            BeastSignatureVfx.Impact(map, impact.ToVector3Shifted(), 5, true, 1.7f);
        }

        private static bool DecoyCell(Map map, IntVec3 cell) => cell.Standable(map) &&
            !cell.Fogged(map) && cell.GetEdifice(map) == null &&
            !cell.GetThingList(map).Any(thing => thing is Pawn || thing is Building || thing is Blueprint || thing is Frame);
    }

    public sealed class JobDriver_BeastSignatureBoilRush : JobDriver
    {
        private int deadline;
        private bool redrawTrail;

        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => pawn.Downed || BeastSignatureTransformed.Has(pawn, BeastSignatureTransformed.SandRoot) ||
                !BeastSignatureTransformed.Enemy(pawn, job.targetA.Pawn) ||
                pawn.stances?.stunner?.Stunned == true ||
                (deadline != 0 && Find.TickManager.TicksGame >= deadline));
            AddFinishAction(_ =>
            {
                BeastSignatureTransformed.Remove(pawn, BeastSignatureTransformed.BoilSpeed);
                BeastSignatureVfx.Stop(pawn, 5, true, BeastSignatureMotion.Trail);
            });
            yield return Toils_General.Do(() =>
            {
                deadline = Find.TickManager.TicksGame + 300;
                BeastSignatureTransformed.Apply(pawn, BeastSignatureTransformed.BoilSpeed, 300);
                BeastSignatureVfx.Trail(pawn, 5, true, 300);
            });
            Toil move = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            move.tickAction += () =>
            {
                if (!redrawTrail) return;
                redrawTrail = false;
                int ticksLeft = deadline - Find.TickManager.TicksGame;
                if (ticksLeft > 0) BeastSignatureVfx.Trail(pawn, 5, true, ticksLeft);
            };
            yield return move;
            yield return Toils_General.Do(() => BeastSignatureTransformed.FinishRush(pawn, job.targetA.Pawn));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref deadline, "deadline");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) redrawTrail = true;
        }
    }

    public enum FullBeastFieldKind { BlueBurn, Lava, Acid, Powder, Claw, Breath }

    public sealed class FullBeastField : IExposable
    {
        internal FullBeastFieldKind kind;
        internal Pawn caster;
        internal Pawn victim;
        internal IntVec3 cell;
        internal Vector3 direction;
        internal HashSet<int> hit;
        internal int starts;
        internal int until;
        internal int nextPulse;
        internal int nextStatus;
        internal int nextVisual;

        public void ExposeData()
        {
            Scribe_Values.Look(ref kind, "kind");
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref victim, "victim");
            Scribe_Values.Look(ref cell, "cell");
            Scribe_Values.Look(ref direction, "direction");
            if (kind == FullBeastFieldKind.Breath) Scribe_Collections.Look(ref hit, "hit", LookMode.Value);
            Scribe_Values.Look(ref starts, "starts");
            Scribe_Values.Look(ref until, "until");
            Scribe_Values.Look(ref nextPulse, "nextPulse");
            Scribe_Values.Look(ref nextStatus, "nextStatus");
            Scribe_Values.Look(ref nextVisual, "nextVisual");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) nextVisual = 0;
        }
    }

    public sealed class FullBeastShell : IExposable
    {
        internal Pawn caster;
        internal Vector3 direction;
        internal int until;
        internal float health;
        internal bool redraw = true;

        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref direction, "direction");
            Scribe_Values.Look(ref until, "until");
            Scribe_Values.Look(ref health, "health");
        }
    }

    public sealed class MapComponent_BeastSignatureFull : MapComponent
    {
        private const float ShieldRadius = 2.1f;
        private const float ShieldArc = 160f;
        private static readonly float ShieldHalfArcCosine = Mathf.Cos(ShieldArc * .5f * Mathf.Deg2Rad);
        private const int ShieldTicks = 600;
        private const int BlueBurnTicks = 360;
        private List<FullBeastField> fields = new List<FullBeastField>();
        private List<FullBeastShell> shells = new List<FullBeastShell>();

        public MapComponent_BeastSignatureFull(Map map) : base(map) { }

        internal bool HasShells => shells.Count != 0;

        internal void StartBreath(Pawn caster, Vector3 direction)
        {
            int now = Find.TickManager.TicksGame;
            fields.Add(new FullBeastField
            {
                kind = FullBeastFieldKind.Breath, caster = caster, cell = caster.Position, direction = direction,
                starts = now, until = now + 28, nextPulse = now, hit = new HashSet<int>()
            });
        }

        internal void AddBurn(Pawn caster, Pawn victim)
        {
            int now = Find.TickManager.TicksGame;
            var effect = fields.FirstOrDefault(item => item.kind == FullBeastFieldKind.BlueBurn && item.victim == victim);
            if (effect == null)
            {
                effect = new FullBeastField { kind = FullBeastFieldKind.BlueBurn, victim = victim, nextPulse = now + 60 };
                fields.Add(effect);
            }
            effect.caster = caster;
            effect.until = now + BlueBurnTicks;
        }

        internal void AddClaw(Pawn caster, Pawn victim)
        {
            int impact = Find.TickManager.TicksGame + 15;
            fields.Add(new FullBeastField
            { kind = FullBeastFieldKind.Claw, caster = caster, victim = victim, cell = victim.Position, starts = impact, until = impact });
        }

        internal void AddZone(FullBeastFieldKind kind, Pawn caster, IntVec3 cell)
        {
            int starts = Find.TickManager.TicksGame + (kind == FullBeastFieldKind.Lava ? 48 : 0);
            fields.Add(new FullBeastField
            {
                kind = kind, caster = caster, cell = cell, starts = starts,
                until = starts + (kind == FullBeastFieldKind.Acid ? 720 : 600), nextPulse = starts + 60,
                nextStatus = starts, nextVisual = starts
            });
        }

        internal void StartShield(Pawn caster, Vector3 direction)
        {
            shells.RemoveAll(shell => shell.caster == caster);
            shells.Add(new FullBeastShell
            { caster = caster, direction = direction, until = Find.TickManager.TicksGame + ShieldTicks, health = 850f, redraw = false });
            BeastSignatureVfx.Shield(caster, 3, true, ShieldTicks, ShieldRadius, ShieldArc, direction);
        }

        internal bool Intercept(Thing shot, Thing launcher, float damage, Vector3 from, Vector3 to,
            float maxHeight = float.PositiveInfinity)
        {
            if (!HasShells || launcher == null || shot.Destroyed || damage <= 0f ||
                float.IsNaN(damage) || float.IsInfinity(damage)) return false;
            FullBeastShell winner = null;
            float earliest = float.PositiveInfinity;
            int now = Find.TickManager.TicksGame;

            foreach (FullBeastShell shell in shells)
            {
                Pawn caster = shell.caster;
                if (shell.health <= 0f || now >= shell.until || caster?.Map != map || caster.Dead || !launcher.HostileTo(caster)) continue;
                Vector3 center = caster.DrawPos.Yto0();
                if (!Contact(center, shell.direction, from.Yto0(), to.Yto0(), out float time) || time >= earliest) continue;
                if (Mathf.Lerp(from.y, to.y, time) > maxHeight) continue;
                IntVec3 fromCell = from.ToIntVec3();
                if (!fromCell.InBounds(map) || !GenSight.LineOfSight(fromCell, caster.Position, map, true)) continue;
                earliest = time;
                winner = shell;
            }

            if (winner == null) return false;
            winner.health = Mathf.Max(0f, winner.health - damage);
            BeastSignatureVfx.Impact(map, Vector3.Lerp(from, to, earliest), 3, true, .55f);
            shot.Destroy(DestroyMode.Vanish);
            return true;
        }

        private static bool Contact(Vector3 center, Vector3 direction, Vector3 from, Vector3 to, out float time)
        {
            Vector3 start = from - center;
            Vector3 delta = to - from;
            float a = delta.sqrMagnitude;
            float b = Vector3.Dot(start, delta);
            float c = start.sqrMagnitude - ShieldRadius * ShieldRadius;
            time = 0f;
            if (a < .00001f || b >= 0f) return false;
            if (c > 0f)
            {
                float discriminant = b * b - a * c;
                if (discriminant < 0f) return false;
                time = (-b - Mathf.Sqrt(discriminant)) / a;
                if (time < 0f || time > 1f) return false;
            }
            return Vector3.Dot(direction, (start + delta * time).normalized) >= ShieldHalfArcCosine;
        }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            for (int i = fields.Count - 1; i >= 0; i--)
                if (!TickField(fields[i], now)) fields.RemoveAt(i);

            for (int i = shells.Count - 1; i >= 0; i--)
            {
                FullBeastShell shell = shells[i];
                Pawn caster = shell.caster;
                if (caster?.Map != map || caster.Dead)
                {
                    BeastSignatureVfx.Stop(caster, 3, true, BeastSignatureMotion.Shield);
                    shells.RemoveAt(i);
                    continue;
                }
                if (now >= shell.until || shell.health <= 0f)
                {
                    BeastSignatureVfx.Stop(caster, 3, true, BeastSignatureMotion.Shield);
                    shells.RemoveAt(i);
                    ReleaseWave(shell);
                    continue;
                }
                if (shell.redraw)
                {
                    shell.redraw = false;
                    BeastSignatureVfx.Shield(caster, 3, true, shell.until - now, ShieldRadius, ShieldArc, shell.direction);
                }
            }
        }

        private void ReleaseWave(FullBeastShell shell)
        {
            Pawn caster = shell.caster;
            const float reach = 10f;
            Vector3 end = caster.DrawPos + shell.direction * reach;
            end.x = Mathf.Clamp(end.x, .5f, map.Size.x - .5f);
            end.z = Mathf.Clamp(end.z, .5f, map.Size.z - .5f);
            BeastSignatureVfx.Wave(caster, end, 3, true, 6f);
            foreach (Pawn victim in BeastSignatureTransformed.Cone(caster, shell.direction, reach, ShieldArc * .5f))
            {
                BeastSignatureEffects.Damage(caster, victim, DamageDefOf.Blunt, 110f);
                if (victim.Spawned && !victim.Dead) BeastSignatureEffects.Knockback(caster, victim, 6);
            }
        }

        private bool TickField(FullBeastField field, int now)
        {
            Pawn caster = field.caster;
            if (caster == null || now < field.starts) return caster != null;
            if (field.kind == FullBeastFieldKind.Breath) return TickBreath(field, now);
            if (field.kind == FullBeastFieldKind.BlueBurn)
            {
                Pawn victim = field.victim;
                if (victim?.Map != map || !BeastSignatureTransformed.Enemy(caster, victim) || now > field.until) return false;
                if (now < field.nextPulse) return true;
                field.nextPulse += 60;
                BeastSignatureEffects.Damage(caster, victim, DamageDefOf.Burn, 22f);
                if (victim.Spawned) BeastSignatureVfx.Impact(map, victim.DrawPos, 2, true, .37f);
                return now < field.until;
            }
            if (field.kind == FullBeastFieldKind.Claw)
            {
                Pawn victim = field.victim;
                if (victim?.Map == map && BeastSignatureTransformed.Enemy(caster, victim) &&
                    victim.Position.InHorDistOf(field.cell, 2f) && caster.Position.InHorDistOf(victim.Position, 20f) &&
                    GenSight.LineOfSight(caster.Position, victim.Position, map, true))
                {
                    ReleaseClaw(caster, victim);
                }
                return false;
            }

            if (!field.cell.InBounds(map) || now > field.until) return false;
            bool lava = field.kind == FullBeastFieldKind.Lava;
            bool powder = field.kind == FullBeastFieldKind.Powder;
            bool ignite = lava && now == field.starts;
            bool pulse = !powder && now >= field.nextPulse;
            bool refresh = now < field.until && now >= field.nextStatus;
            float radius = powder ? 9f : 8f;
            int tail = lava ? 4 : powder ? 7 : 6;

            if (now >= field.nextVisual)
            {
                BeastSignatureVfx.Area(map, field.cell, tail, radius, field.until - now);
                if (ignite) BeastSignatureVfx.Impact(map, field.cell.ToVector3Shifted(), tail, true, 1.42f);
                field.nextVisual = now + 40;
            }

            if (ignite || pulse || refresh)
            {
                if (pulse) field.nextPulse = now + 60;
                if (refresh) field.nextStatus = now + 15;
                int statusTicks = Math.Min(16, field.until - now);
                var nearby = GenRadial.RadialDistinctThingsAround(field.cell, map, radius, true).ToList();
                foreach (Thing thing in nearby)
                {
                    if (!thing.Spawned || thing.Destroyed) continue;
                    if (thing is Pawn pawn)
                    {
                        if (powder)
                        {
                            if (refresh) BeastSignatureTransformed.Apply(pawn, BeastSignatureTransformed.PowderAim, statusTicks);
                            continue;
                        }
                        if (!BeastSignatureTransformed.Enemy(caster, pawn)) continue;
                        if (refresh) BeastSignatureTransformed.Apply(pawn,
                            lava ? BeastSignatureTransformed.LavaSlow : BeastSignatureTransformed.AcidArmor, statusTicks);
                        if (ignite || pulse)
                            BeastSignatureEffects.Damage(caster, pawn, lava ? DamageDefOf.Burn : DamageDefOf.AcidBurn,
                                ignite ? 225f : lava ? 26f : 22f);
                    }
                    else if (!lava && !powder && pulse && NinjutsuWalls204.Blocks(thing))
                    {
                        BeastSignatureEffects.Damage(caster, thing, DamageDefOf.AcidBurn, 20f);
                    }
                }
            }

            return now < field.until;
        }

        private void ReleaseClaw(Pawn caster, Pawn victim)
        {
            IntVec3 center = victim.Position;
            Vector3 impact = victim.DrawPos;
            var nearby = BeastSignatureEffects.Enemies(caster, center, 5f);
            BeastSignatureEffects.Damage(caster, victim, DamageDefOf.Blunt, 330f);
            if (victim.Spawned && !victim.Dead) BeastSignatureEffects.Knockback(caster, victim, 10);
            foreach (Pawn other in nearby)
            {
                if (other == victim || !GenSight.LineOfSight(center, other.Position, map, true)) continue;
                BeastSignatureEffects.Damage(caster, other, DamageDefOf.Blunt, 155f);
                if (other.Spawned && !other.Dead) BeastSignatureEffects.Knockback(caster, other, 5);
            }
            WindFlowVisual.PressureBall(impact, BeastSignatureTransformed.Direction(caster.Position, center), map, 5f);
            BeastSignatureVfx.Impact(map, impact, 9, true, 1.8f);
        }

        private bool TickBreath(FullBeastField field, int now)
        {
            if (field.caster.Map != map || now > field.until) return false;
            if (now < field.nextPulse && now < field.until) return true;
            field.nextPulse = now + 4;

            float front = Mathf.SmoothStep(2f, BeastSignatureTransformed.BreathRange, (now - field.starts + 2f) / 30f);
            float edge = Mathf.Cos(BeastSignatureTransformed.BreathHalfAngle * Mathf.Deg2Rad);
            field.hit ??= new HashSet<int>();
            foreach (Pawn victim in BeastSignatureEffects.Enemies(field.caster, field.cell, front))
            {
                if (field.hit.Contains(victim.thingIDNumber) ||
                    Vector3.Dot(field.direction, BeastSignatureTransformed.Direction(field.cell, victim.Position)) < edge ||
                    !GenSight.LineOfSight(field.cell, victim.Position, map, true)) continue;
                field.hit.Add(victim.thingIDNumber);
                BeastSignatureTransformed.Apply(victim, BeastSignatureTransformed.BlueBurn, BlueBurnTicks + 1);
                AddBurn(field.caster, victim);
                BeastSignatureEffects.Damage(field.caster, victim, DamageDefOf.Burn, 145f);
                if (victim.Spawned) BeastSignatureVfx.Impact(map, victim.DrawPos, 2, true, .62f);
            }
            return now < field.until;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref fields, "beastSignatureFullFields", LookMode.Deep);
            Scribe_Collections.Look(ref shells, "beastSignatureFullShells", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                fields ??= new List<FullBeastField>();
                shells ??= new List<FullBeastShell>();
            }
        }
    }

    public sealed class Projectile_BeastSignaturePowder : Bullet
    {
        private bool wake;

        internal void StartWake()
        {
            wake = true;
            BeastSignatureVfx.PowderWake(this);
        }

        protected override void TickInterval(int delta)
        {
            if (!wake && Spawned) StartWake();
            base.TickInterval(delta);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Pawn caster = Launcher as Pawn;
            IntVec3 cell = hitThing?.Position ?? Position;
            if (caster != null && map != null && cell.InBounds(map) && !blockedByShield)
            {
                if (hitThing != null && (!(hitThing is Pawn victim) || BeastSignatureTransformed.Enemy(caster, victim)))
                    BeastSignatureEffects.Damage(caster, hitThing, DamageDefOf.Blunt, DamageAmount);
                NinjaMapComponents225.Get<MapComponent_BeastSignatureFull>(map).AddZone(FullBeastFieldKind.Powder, caster, cell);
                BeastSignatureVfx.Impact(map, cell.ToVector3Shifted(), 7, true, .85f);
            }
            Destroy(DestroyMode.Vanish);
        }
    }

    public sealed class Building_BeastSignatureInkDecoy : Building, IAttackTarget
    {
        private const int Lifetime = 720;
        private Pawn caster;
        private int until;
        private bool popped;
        private int nextVeil;

        Thing IAttackTarget.Thing => this;
        public LocalTargetInfo TargetCurrentlyAimingAt => LocalTargetInfo.Invalid;
        public float TargetPriorityFactor => 12f;
        public bool ThreatDisabled(IAttackTargetSearcher searcher) => !Spawned || Destroyed || popped;
        protected override int MinTickIntervalRate => 1;
        protected override int MaxTickIntervalRate => 1;

        internal void Initialize(Pawn owner)
        {
            caster = owner;
            until = Find.TickManager.TicksGame + Lifetime;
            SetFactionDirect(owner.Faction);
        }

        public override void SpawnSetup(Map map, bool respawningAfterLoad)
        {
            base.SpawnSetup(map, respawningAfterLoad);
            if (until == 0) until = Find.TickManager.TicksGame + Lifetime;
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!Spawned) return;
            int now = Find.TickManager.TicksGame;
            if (now >= until) Destroy(DestroyMode.Vanish);
            else if (now >= nextVeil)
            {
                BeastSignatureVfx.InkField(Map, Position, until - now);
                nextVeil = now + 40;
            }
        }

        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            if (popped || Destroyed) return;
            popped = true;
            if (Spawned)
            {
                BeastSignatureVfx.StopInk(Map, Position);
                foreach (Pawn victim in GenRadial.RadialDistinctThingsAround(Position, Map, 7f, true)
                    .OfType<Pawn>().Where(pawn => BeastSignatureTransformed.Enemy(caster, pawn)).ToList())
                    BeastSignatureTransformed.Apply(victim, BeastSignatureTransformed.InkSlow, 480);
                BeastSignatureVfx.Impact(Map, DrawPos, 8, true, 1.85f);
            }
            base.Destroy(mode);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref until, "until");
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.PatherTick))]
    internal static class BeastSignatureSandMovementPatch
    {
        private static bool Prefix(Pawn_PathFollower __instance, Pawn ___pawn) =>
            !__instance.Moving || !BeastSignatureTransformed.Has(___pawn, BeastSignatureTransformed.SandRoot);
    }

    [HarmonyPatch(typeof(SealingArts), nameof(SealingArts.Blocked))]
    internal static class BeastSignatureSandSealingPatch
    {
        private static void Postfix(Pawn pawn, string ability, ref string reason, ref bool __result)
        {
            if (__result || !SealingRules.Blocked(ability, ChakraAffinityUtility.IsTaijutsu(ability), false, true, false, false) ||
                !BeastSignatureTransformed.Has(pawn, BeastSignatureTransformed.SandSeal)) return;
            __result = true;
            reason = NinjaLocalization.T("NSE_Sealed");
        }
    }

    [HarmonyPatch(typeof(JinchurikiHost), nameof(JinchurikiHost.BeginBombShots))]
    internal static class BeastSignatureSandBombPatch
    {
        private static bool Prefix(Pawn pawn, ref bool __result)
        {
            if (!BeastSignatureTransformed.Has(pawn, BeastSignatureTransformed.SandSeal)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Projectile), "CheckForFreeInterceptBetween")]
    internal static class BeastSignatureShellInterceptPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Projectile __instance, Vector3 __0, Vector3 __1, ref bool __result)
        {
            var state = NinjaMapComponents225.Get<MapComponent_BeastSignatureFull>(__instance.Map);
            if (state?.HasShells != true || !state.Intercept(__instance, __instance.Launcher, __instance.DamageAmount, __0, __1))
                return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class BeastSignatureCombatExtendedShellPatch
    {
        private static readonly Type ProjectileType = AccessTools.TypeByName("CombatExtended.ProjectileCE");
        private static readonly MethodInfo Collision = ProjectileType == null ? null :
            AccessTools.DeclaredMethod(ProjectileType, "CheckForCollisionBetween", Type.EmptyTypes);
        private static readonly FieldInfo Launcher = ProjectileType == null ? null : AccessTools.Field(ProjectileType, "launcher");
        private static readonly FieldInfo Previous = ProjectileType == null ? null : AccessTools.Field(ProjectileType, "LastPos");
        private static readonly PropertyInfo Exact = ProjectileType == null ? null : AccessTools.Property(ProjectileType, "ExactPosition");
        private static readonly PropertyInfo Damage = ProjectileType == null ? null : AccessTools.Property(ProjectileType, "DamageAmount");

        private static bool Prepare() => Collision?.ReturnType == typeof(bool) && Launcher?.FieldType == typeof(Thing) &&
            Previous?.FieldType == typeof(Vector3) && Exact?.PropertyType == typeof(Vector3) &&
            Damage?.PropertyType == typeof(float);

        private static MethodBase TargetMethod() => Collision;

        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Thing __instance, Thing ___launcher, Vector3 ___LastPos, ref bool __result)
        {
            var state = NinjaMapComponents225.Get<MapComponent_BeastSignatureFull>(__instance.Map);
            if (state?.HasShells != true || ___launcher == null || __instance.Destroyed) return true;
            float damage = (float)Damage.GetValue(__instance);
            Vector3 next = (Vector3)Exact.GetValue(__instance);
            if (!state.Intercept(__instance, ___launcher, damage, ___LastPos, next, maxHeight: 3f)) return true;
            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(ArmorUtility), "ApplyArmor")]
    internal static class BeastSignatureFoamArmorPatch
    {
        private static void Prefix(ref float armorRating, Thing armorThing, ref DamageDef damageDef, Pawn pawn)
        {
            StatDef armor = damageDef?.armorCategory?.armorRatingStat;
            if (armorThing is Apparel && (armor == StatDefOf.ArmorRating_Sharp || armor == StatDefOf.ArmorRating_Blunt) &&
                BeastSignatureTransformed.Has(pawn, BeastSignatureTransformed.AcidArmor))
                armorRating = Mathf.Max(0f, armorRating - .60f);
        }
    }
}
