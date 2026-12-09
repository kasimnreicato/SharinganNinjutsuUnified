using System;
using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using HarmonyLib;

namespace SharinganCybernetics
{
    public enum HyugaMove { Mode, Palm, AirPalm, TwinLions, Rotation, OneHundredTwentyEight }

    [HarmonyPatch(typeof(ApproachCasting),nameof(ApproachCasting.Applies))]
    internal static class HyugaApproachCasting
    {
        private static void Postfix(Ability ability,ref bool __result)
        {
            string id=ability?.def?.defName;
            if(id==HyugaTaijutsu.Palm||id==HyugaTaijutsu.OneHundredTwentyEight||id==HyugaTaijutsu.AirPalm)
                __result=true;
        }
    }

    internal static class HyugaPalmSequence
    {
        private static readonly int[] NormalPalms={2,2,4,8,16,32};
        private static readonly int[] EnhancedPalms={2,2,4,8,16,32,64};
        private static readonly int[] NormalIntervals={12,10,8,6,4,2};
        private static readonly int[] EnhancedIntervals={12,10,8,6,4,3,2};
        internal static int[] Counts(bool enhanced)=>enhanced?EnhancedPalms:NormalPalms;
        internal static int Total(bool enhanced)=>enhanced?128:64;
        internal static int Interval(int stage,bool enhanced) =>
            (enhanced?EnhancedIntervals:NormalIntervals)[Mathf.Clamp(stage,0,Counts(enhanced).Length-1)];
        internal static int End(int stage,bool enhanced)
        {
            var Palms=Counts(enhanced);
            int total=0;for(int i=0;i<=stage&&i<Palms.Length;i++)total+=Palms[i];return total;
        }
        internal static bool Boundary(int landed,bool enhanced)
        {
            var Palms=Counts(enhanced);
            for(int i=0;i<Palms.Length;i++)if(landed==End(i,enhanced))return true;return false;
        }
        internal static int Stage(int landed,bool enhanced)
        {
            var Palms=Counts(enhanced);
            for(int i=0;i<Palms.Length;i++)if(landed<End(i,enhanced))return i;return Palms.Length;
        }
    }

    internal static class HyugaTaijutsu
    {
        internal const string Palm = "SC_HyugaEightTrigramsPalm";
        internal const string AirPalm = "SC_HyugaAirPalm";
        internal const string TwinLions = "SC_HyugaTwinLions";
        internal const string Rotation = "SC_HyugaRotation";
        internal const string OneHundredTwentyEight = "SC_Hyuga128Palms";
        internal const string ActiveDef = "SC_ByakuganModeActive";
        internal const string SealedDef = "SC_HyugaSealedPoints";
        internal const string GuardDef = "SC_HyugaRotationGuard";
        internal const string ChainDef = "SC_HyugaPalmChain";
        internal const string LionsDef = "SC_HyugaTwinLionsActive";
        internal const string PinDef = "SC_HyugaPinnedPoints";
        internal const string PointDamageDef="SC_HyugaPressurePoint";
        internal const float ModeDrain = 2f;

        internal static readonly string[] Ids = { Byakugan.Mode, Palm, AirPalm, TwinLions, Rotation, OneHundredTwentyEight };
        internal static readonly (int Body, int Speed, int Strength)[] Gates =
        {
            (2, 2, 1), (5, 4, 3), (8, 6, 6), (11, 9, 10), (13, 12, 10), (17, 16, 15)
        };
        internal static readonly (float Chakra, float Stamina)[] Costs =
        {
            (Byakugan.ChakraCost, 0f), (25f, 22f), (20f, 18f), (28f, 26f), (35f, 28f), (50f, 44f)
        };

        internal static bool HasMode(Pawn pawn) => Status(pawn, ActiveDef) != null;
        internal static Hediff Status(Pawn pawn, string name) =>
            pawn?.health?.hediffSet?.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed(name));

        internal static bool Meets(HediffComp_Taijutsu body, int index)
        {
            var gate = Gates[index];
            return body != null && NinjaAttributes.DisplayLevel(body.endurance) >= gate.Body &&
                NinjaAttributes.DisplayLevel(body.agility) >= gate.Speed &&
                NinjaAttributes.DisplayLevel(body.strength) >= gate.Strength;
        }

        internal static string Requirement(int index)
        {
            var gate = Gates[index];
            return "NS_HyugaGate".Translate(gate.Body, gate.Speed, gate.Strength);
        }

        internal static string RequirementList(Pawn pawn)
        {
            var lines = new List<string> { "NS_HyugaTraining".Translate() };
            var body = TaijutsuUtility.Get(pawn);
            for (int i = 0; i < Ids.Length; i++)
            {
                var def = DefDatabase<AbilityDef>.GetNamedSilentFail(Ids[i]);
                if (def == null) continue;
                lines.Add((Meets(body, i) ? "✓ " : "") + def.LabelCap + " · " + Requirement(i));
            }
            return string.Join("\n", lines);
        }

        internal static bool HasTarget(Pawn caster, Pawn target, float range, bool lineOfSight, bool allowDowned = false)
        {
            return target != null && target != caster && caster.Spawned && target.Spawned &&
                !target.Dead && (allowDowned || !target.Downed) && target.Map == caster.Map &&
                target.Position.DistanceToSquared(caster.Position) <= range * range &&
                !HiddenMist.Blocks(caster, target) &&
                (!lineOfSight || GenSight.LineOfSight(caster.Position, target.Position, caster.Map));
        }

        internal static void Open(Pawn caster)
        {
            var active = caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed(ActiveDef));
            UpdateModeStrength(caster, active);
            var marks = Byakugan.ContactCells(caster);
            if (caster.Faction != Faction.OfPlayer) return;
            Messages.Message("NS_ByakuganSignals".Translate(marks.Count), caster, MessageTypeDefOf.NeutralEvent, false);
        }

        internal static void UpdateModeStrength(Pawn pawn, Hediff active)
        {
            float stage = Byakugan.EyeCount(pawn) >= 2 ? 2f : 1f;
            if (active.Severity != stage) active.Severity = stage;
        }

        internal static void Strike(Pawn caster, Pawn target, float damage, int sealTicks)
        {
            if (target.Dead) return;
            target.TakeDamage(new DamageInfo(DefDatabase<DamageDef>.GetNamed(PointDamageDef),
                damage * NinjaBloodlines.HyugaDamageFactor(caster) * Mathf.Clamp(caster.GetStatValue(StatDefOf.MeleeDamageFactor),.1f,1.5f), .10f, instigator: caster));
            if (sealTicks > 0) Seal(target, sealTicks);
            HyugaVisuals.PointSound(target);
        }

        internal static bool Pinned(Pawn pawn)=>Status(pawn,PinDef)!=null;
        internal static void Pin(Pawn pawn,int ticks)
        {
            if(pawn?.Dead!=false)return;
            var pin=Status(pawn,PinDef)??pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed(PinDef));
            pin.TryGetComp<HediffComp_Disappears>().ticksToDisappear=ticks;
        }

        internal static void Seal(Pawn target, int ticks)
        {
            if (target.Dead || ChakraUtility.Comp(target) == null) return;
            var seal = Status(target, SealedDef) ?? target.health.AddHediff(DefDatabase<HediffDef>.GetNamed(SealedDef));
            if (seal.TryGetComp<HediffComp_Disappears>() is HediffComp_Disappears timer)
                timer.ticksToDisappear = Math.Max(timer.ticksToDisappear, ticks);
            NinjutsuCastState.ForceInterrupt(target);
        }

        internal static void AirStrike(Pawn caster, Pawn target)
        {
            var projectile = (Projectile_HyugaAirPalm)GenSpawn.Spawn(DefDatabase<ThingDef>.GetNamed("SC_HyugaAirPalmProjectile"), caster.Position, caster.Map);
            projectile.SetCaster(caster);
            projectile.Launch(caster, caster.Position.ToVector3Shifted(), target, target, ProjectileHitFlags.IntendedTarget);
        }

        internal static void Push(Pawn caster, Pawn target, int steps)
        {
            if (target?.Spawned != true || target.Dead || target.Map != caster.Map) return;
            PushFrom(caster.Position, target, steps);
        }

        internal static void PushFrom(IntVec3 origin, Pawn target, int steps, int slideTicks = 8)
        {
            if (target?.Spawned != true || target.Dead) return;
            var offset = target.Position - origin;
            if (offset == IntVec3.Zero) return;
            int x = Math.Sign(offset.x), z = Math.Sign(offset.z);
            if (Math.Abs(offset.x) > 2*Math.Abs(offset.z)) z = 0;
            if (Math.Abs(offset.z) > 2*Math.Abs(offset.x)) x = 0;
            var map = target.Map;
            var cell = target.Position;
            for (int i = 0; i < steps; i++)
            {
                var next = cell + new IntVec3(x, 0, z);
                if (!next.InBounds(map) || !next.Standable(map) || next.GetFirstPawn(map) != null) break;
                if (x != 0 && z != 0 &&
                    (!new IntVec3(next.x, 0, cell.z).Standable(map) || !new IntVec3(cell.x, 0, next.z).Standable(map))) break;
                cell = next;
            }
            if (cell != target.Position) HyugaMotion.Move(target, cell, slideTicks);
        }

        internal static void StartChain(Pawn caster, Pawn target, bool stronger)
        {
            var chain = caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed(ChainDef));
            chain.TryGetComp<HediffComp_HyugaChain>().Begin(target, stronger);
        }
    }

    public sealed class CompProperties_HyugaMove : CompProperties_AbilityEffect
    {
        public HyugaMove move;
        public CompProperties_HyugaMove() { compClass = typeof(CompAbilityEffect_HyugaMove); }
    }

    public sealed class CompAbilityEffect_HyugaMove : CompAbilityEffect
    {
        private HyugaMove Move => ((CompProperties_HyugaMove)props).move;
        private bool Self => Move == HyugaMove.Mode || Move == HyugaMove.Rotation || Move == HyugaMove.TwinLions;
        private float Range => Move == HyugaMove.AirPalm ? 10f : 1.9f;

        private string Blocked(Pawn pawn)
        {
            if (pawn?.Spawned != true) return "NS_ByakuganNoEye".Translate();
            bool active = HyugaTaijutsu.HasMode(pawn);
            if (Move == HyugaMove.Mode && active) return null;
            if (Byakugan.EyeCount(pawn) == 0) return "NS_ByakuganNoEye".Translate();
            int index = (int)Move;
            var body = TaijutsuUtility.Get(pawn);
            if (!HyugaTaijutsu.Meets(body, index)) return HyugaTaijutsu.Requirement(index);
            if (Move != HyugaMove.Mode && !active) return "NS_HyugaModeRequired".Translate();
            if (HyugaTaijutsu.Status(pawn, HyugaTaijutsu.ChainDef) != null ||
                HyugaTaijutsu.Status(pawn, HyugaTaijutsu.GuardDef) != null) return "NS_HyugaBusy".Translate();
            if (ChakraUtility.IsFullySealed(pawn)) return "NS_HyugaFullySealed".Translate();
            var cost = HyugaTaijutsu.Costs[index];
            float chakraCost = cost.Chakra * NinjaBloodlines.ByakuganCostFactor(pawn);
            if (!ChakraUtility.CanPay(pawn, chakraCost)) return "NS_HyugaChakra".Translate(chakraCost);
            return cost.Stamina > 0f && body.stamina + .001f < cost.Stamina
                ? "NS_HyugaStamina".Translate(cost.Stamina).ToString() : null;
        }

        public override bool GizmoDisabled(out string reason)
        {
            reason = Blocked(parent.pawn);
            return reason != null || base.GizmoDisabled(out reason);
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            string reason = Blocked(parent.pawn);
            if (reason == null && !Self && (!HyugaTaijutsu.HasTarget(parent.pawn, target.Pawn, float.MaxValue, false)||
                !HyugaTaijutsu.HasTarget(parent.pawn,target.Pawn,Range,true)&&!parent.pawn.CanReach(target,PathEndMode.Touch,Danger.Deadly)))
                reason = "NS_HyugaTarget".Translate();
            if (reason == null) return base.Valid(target, throwMessages);
            if (throwMessages) Messages.Message(reason, parent.pawn, MessageTypeDefOf.RejectInput, false);
            return false;
        }

        public override bool AICanTargetNow(LocalTargetInfo target) => Self?Valid(target):
            HyugaTaijutsu.HasTarget(parent.pawn,target.Pawn,Range,true)&&Valid(target);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            if (Move == HyugaMove.Mode && HyugaTaijutsu.Status(caster, HyugaTaijutsu.ActiveDef) is Hediff current)
            {
                caster.health.RemoveHediff(current);
                return;
            }
            if (Blocked(caster) != null || (!Self && !HyugaTaijutsu.HasTarget(caster, target.Pawn, Range, true))) return;
            var cost = HyugaTaijutsu.Costs[(int)Move];
            if (!ChakraUtility.TrySpend(caster, cost.Chakra * NinjaBloodlines.ByakuganCostFactor(caster))) return;
            if (cost.Stamina > 0f) TaijutsuUtility.Get(caster).Spend(cost.Stamina);
            base.Apply(target, dest);
            switch (Move)
            {
                case HyugaMove.Mode:
                    HyugaTaijutsu.Open(caster);
                    break;
                case HyugaMove.Palm:
                    HyugaTaijutsu.StartChain(caster, target.Pawn, false);
                    break;
                case HyugaMove.AirPalm:
                    HyugaTaijutsu.AirStrike(caster, target.Pawn);
                    break;
                case HyugaMove.TwinLions:
                    caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed(HyugaTaijutsu.LionsDef));
                    break;
                case HyugaMove.Rotation:
                    caster.pather.StopDead();
                    caster.health.AddHediff(DefDatabase<HediffDef>.GetNamed(HyugaTaijutsu.GuardDef));
                    break;
                case HyugaMove.OneHundredTwentyEight:
                    HyugaTaijutsu.StartChain(caster, target.Pawn, true);
                    break;
            }
        }
    }

    public sealed class HediffCompProperties_ByakuganMode : HediffCompProperties
    {
        public HediffCompProperties_ByakuganMode() { compClass = typeof(HediffComp_ByakuganMode); }
    }

    public sealed class HediffComp_ByakuganMode : HediffComp
    {
        internal readonly List<Pawn> marked = new List<Pawn>();
        internal int markTick = -999999;
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (Pawn?.Spawned != true || Pawn.Downed || Pawn.Dead || Byakugan.EyeCount(Pawn) == 0 ||
                !HyugaTaijutsu.Meets(TaijutsuUtility.Get(Pawn), 0))
            {
                Pawn?.health.RemoveHediff(parent);
                return;
            }
            if (!Pawn.IsHashIntervalTick(60)) return;
            if (!ChakraUtility.TrySpend(Pawn, HyugaTaijutsu.ModeDrain * NinjaBloodlines.ByakuganCostFactor(Pawn)))
            {
                Pawn.health.RemoveHediff(parent);
                return;
            }
            HyugaTaijutsu.UpdateModeStrength(Pawn, parent);
        }
    }

    public sealed class HediffCompProperties_HyugaChain : HediffCompProperties
    {
        public HediffCompProperties_HyugaChain() { compClass = typeof(HediffComp_HyugaChain); }
    }

    public sealed class HediffComp_HyugaChain : HediffComp
    {
        private Pawn target;
        private int remaining;
        private int landed;
        private int nextTick;
        private bool enhanced;
        private bool started;
        private IntVec3 lastChaseCell = IntVec3.Invalid;
        private int preparedTick=-1;
        private int sequenceVersion=4;
        private Map pressureMap;
        private int stage;
        private int stageLanded;
        private float injuryCarry;

        internal DamageWorker.DamageResult ApplyPointDamage(Pawn victim,DamageInfo dinfo)
        {
            if(victim!=target)return new DamageWorker.DamageResult();
            injuryCarry+=Mathf.Clamp(dinfo.Amount,0f,.2f*ByakuganMarks.DamageFactor(Pawn,victim));
            int whole=Mathf.FloorToInt(injuryCarry+.0001f);
            if(whole==0)return new DamageWorker.DamageResult();
            injuryCarry=Mathf.Max(0,injuryCarry-whole);
            return DamageDefOf.Blunt.Worker.Apply(new DamageInfo(DamageDefOf.Blunt,whole,.1f,instigator:Pawn),victim);
        }

        internal void Begin(Pawn victim, bool stronger)
        {
            target = victim;
            enhanced = stronger;
            remaining = HyugaPalmSequence.Total(enhanced);
            stage=0;
            stageLanded=0;injuryCarry=0;
            nextTick = Find.TickManager.TicksGame + 1;
            RegisterPressure();
        }
        internal bool Pressures(Pawn victim)=>target==victim&&remaining>0&&CanContinue()&&
            Pawn.Position.DistanceToSquared(victim.Position)<=6.25f;
        internal void RegisterPressure()
        {
            if(Pawn?.Spawned!=true||target?.Spawned!=true||Pawn.Map!=target.Map)return;
            if(pressureMap!=Pawn.Map)HyugaPalmSuppression.Get(pressureMap)?.Remove(Pawn,target);
            pressureMap=Pawn.Map;
            HyugaPalmSuppression.Get(pressureMap)?.Register(Pawn,target);
        }
        public override void CompPostPostRemoved()
        {
            HyugaPalmSuppression.Get(pressureMap)?.Remove(Pawn,target);
            base.CompPostPostRemoved();
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref target, "hyugaChainTarget");
            Scribe_Values.Look(ref remaining, "hyugaChainRemaining");
            Scribe_Values.Look(ref nextTick, "hyugaChainTick");
            Scribe_Values.Look(ref enhanced, "hyugaChainEnhanced", true);
            Scribe_Values.Look(ref landed, "hyugaChainLanded");
            Scribe_Values.Look(ref started, "hyugaChainStarted");
            Scribe_Values.Look(ref lastChaseCell, "hyugaChainChaseCell", IntVec3.Invalid);
            Scribe_Values.Look(ref sequenceVersion,"hyugaChainSequence",0);
            Scribe_Values.Look(ref stage,"hyugaChainStage");
            Scribe_Values.Look(ref stageLanded,"hyugaStageLanded");
            Scribe_Values.Look(ref injuryCarry,"hyugaPointDamageCarry");
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&sequenceVersion<4)
            {
                landed=Mathf.Clamp(landed,0,HyugaPalmSequence.Total(enhanced));
                remaining=HyugaPalmSequence.Total(enhanced)-landed;
                stage=HyugaPalmSequence.Stage(landed,enhanced);
                stageLanded=stage>=HyugaPalmSequence.Counts(enhanced).Length?0:
                    landed-(stage==0?0:HyugaPalmSequence.End(stage-1,enhanced));
                nextTick=(Find.TickManager?.TicksGame??nextTick)+30;
                preparedTick=-1;
                sequenceVersion=4;
            }
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            int now = Find.TickManager.TicksGame;
            if (remaining <= 0 || !CanContinue())
            {
                Finish();
                return;
            }
            RegisterPressure();
            if (!started && now >= nextTick)
            {
                if (Pawn.CurJob?.ability != null && Pawn.stances?.FullBodyBusy == true) return;
                started = true;
                var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("SC_HyugaPursuit"), target);
                job.playerForced = Pawn.Faction == Faction.OfPlayer;
                Pawn.jobs.StartJob(job, JobCondition.InterruptForced);
            }
            if (started && Pawn.CurJobDef?.defName != "SC_HyugaPursuit") Finish();
        }

        private bool CanContinue() => Pawn?.Spawned == true && !Pawn.Downed && !Pawn.Dead &&
            !Pawn.stances.stunner.Stunned && !ChakraUtility.IsFullySealed(Pawn) &&
            HyugaTaijutsu.HasMode(Pawn) && Byakugan.EyeCount(Pawn) > 0 &&
            target?.Spawned == true && !target.Dead && target.Map == Pawn.Map && !HiddenMist.Blocks(Pawn, target);

        internal void Advance()
        {
            if (remaining<=0||!CanContinue()) { Finish(); return; }
            int now = Find.TickManager.TicksGame;
            if (HyugaMotion.Sliding(Pawn) || HyugaMotion.Sliding(target)) return;
            if (!HyugaTaijutsu.HasTarget(Pawn, target, 1.5f, true, true))
            {
                preparedTick=-1;
                if (Pawn.pather.Moving && lastChaseCell == target.Position) return;
                lastChaseCell = target.Position;
                if (!Pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly)) { Finish(); return; }
                Pawn.pather.StartPath(target, PathEndMode.Touch);
                return;
            }
            if (Pawn.pather.Moving) Pawn.pather.StopDead();
            if(preparedTick!=nextTick)
            {
                if(now<nextTick-HyugaPalmStroke.ContactTicks)return;
                if(now>=nextTick)nextTick=now+HyugaPalmStroke.ContactTicks;
                PreparePalm();
            }
            if (now < nextTick) return;
            Pawn.rotationTracker.FaceTarget(target);
            int interval=HyugaPalmSequence.Interval(stage,enhanced);
            if(ByakuganMarks.Facing(Pawn)) interval=Mathf.Max(HyugaPalmStroke.ContactTicks,
                Mathf.RoundToInt(interval/ByakuganMarks.FacingSpeed));
            nextTick = now + interval;
            preparedTick=-1;
            int quota=HyugaPalmSequence.Counts(enhanced)[stage];
            remaining--;landed++;stageLanded++;
            HyugaTaijutsu.Strike(Pawn, target, (enhanced?16f:12f)/HyugaPalmSequence.Total(enhanced), enhanced ? 3600 : 1800);
            HyugaTaijutsu.Pin(target,72);
            if(stageLanded<quota&&!target.Dead)
            {
                // At top speed the next hand starts immediately after contact,
                // preserving a real two-tick flight without delaying the cadence.
                if(interval<=HyugaPalmStroke.ContactTicks)PreparePalm();
                return;
            }
            MoteMaker.ThrowText(target.DrawPos+Vector3.forward*.6f,target.Map,$"{stage+1}/{HyugaPalmSequence.Counts(enhanced).Length} · {quota}",Color.cyan,1.15f);
            stage++;stageLanded=0;
            nextTick=now+(enhanced?30:42);
            if (!target.Dead)
            {
                var oldTarget = target.Position;
                int duration = 14;
                HyugaTaijutsu.PushFrom(Pawn.Position, target, 2, duration);
                HyugaMotion.Follow(Pawn, target, oldTarget, duration);
                lastChaseCell = IntVec3.Invalid;
            }
            if (remaining == 0 || target.Dead) Finish();
        }

        private void PreparePalm()
        {
            Pawn.Drawer.Notify_MeleeAttackOn(target);
            HyugaMotion.Punch(Pawn,target,Math.Min(4,HyugaPalmSequence.Interval(stage,enhanced)));
            HyugaVisuals.Get(Pawn)?.Palm(Pawn,target,landed+1,nextTick-HyugaPalmStroke.ContactTicks);
            preparedTick=nextTick;
        }

        private void Finish()
        {
            Pawn.health.RemoveHediff(parent);
            if (Pawn.CurJobDef?.defName == "SC_HyugaPursuit")
                Pawn.jobs.EndCurrentJob(JobCondition.Succeeded);
        }
    }

    public sealed class DamageWorker_HyugaPressurePoint : DamageWorker
    {
        public override DamageResult Apply(DamageInfo dinfo,Thing victim)
        {
            var caster=dinfo.Instigator as Pawn;
            var chain=HyugaTaijutsu.Status(caster,HyugaTaijutsu.ChainDef)?.TryGetComp<HediffComp_HyugaChain>();
            return victim is Pawn pawn&&chain!=null?chain.ApplyPointDamage(pawn,dinfo):new DamageResult();
        }
    }

    public sealed class JobDriver_HyugaPursuit : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;

        protected override IEnumerable<Toil> MakeNewToils()
        {
            var fight = ToilMaker.MakeToil("PursueAndStrike");
            fight.defaultCompleteMode = ToilCompleteMode.Never;
            fight.tickAction = () =>
            {
                var chain = HyugaTaijutsu.Status(pawn, HyugaTaijutsu.ChainDef)?.TryGetComp<HediffComp_HyugaChain>();
                if (chain == null) EndJobWith(JobCondition.Incompletable);
                else chain.Advance();
            };
            yield return fight;
        }
    }
}
