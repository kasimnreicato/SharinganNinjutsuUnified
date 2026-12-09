using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class FlyingRaijinCombo
    {
        // Implemented by the eye module, which owns the saved shared mark network.
        public static Func<Pawn, bool> Learned;
        public static Func<Pawn, Pawn, bool> HasTargetMark;
        public static Func<Pawn, IntVec3, bool> Teleport;
        internal static Ability Art(Pawn pawn, string id) => pawn?.abilities?.AllAbilitiesForReading.FirstOrDefault(a => a.def.defName == id);
        public static bool Unlocked(Pawn pawn) => Learned?.Invoke(pawn) == true &&
            Art(pawn, "SC_FlyingRaijinMark") != null && Art(pawn, "SC_FlyingRaijinBlink") != null && Art(pawn, "NS_Rasengan") != null;
        public static void Sync(Pawn pawn)
        {
            if (pawn?.abilities == null || pawn.Destroyed) return;
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(FlyingRaijinComboRules.AbilityId);
            if (def == null) return;
            Ability old = pawn.abilities.GetAbility(def);
            if (Unlocked(pawn)) { if (old == null) pawn.abilities.GainAbility(def); }
            else if (old != null) pawn.abilities.RemoveAbility(def);
        }
        internal static bool Safe(Pawn pawn, IntVec3 cell) => cell.InBounds(pawn.Map) && WaterCloneUtility.Standable(pawn,cell) &&
            (cell.GetFirstPawn(pawn.Map) == null || cell.GetFirstPawn(pawn.Map) == pawn) && !cell.GetThingList(pawn.Map).Any(t => t is Fire);
        internal static bool CanUse(Ability art, LocalTargetInfo aim, bool automatic)
        {
            if (art == null || !art.CanCast || art.GizmoDisabled(out _) || !art.CanApplyOn(aim) ||
                !art.verb.ValidateTarget(aim, false) || !art.verb.CanHitTarget(aim) ||
                art.EffectComps?.Any(c => !c.Valid(aim, false)) == true || art.ConfirmationDialog(aim, () => { }) != null) return false;
            return !automatic || DraftedAutoCasting.Allows(art.pawn, art.def.defName) && AutomaticCombatStrategy.Priority(art.pawn, art.def.defName) > 0;
        }
        internal static Ability Sphere(Pawn pawn, bool automatic)
        {
            Ability small = Art(pawn, "NS_Rasengan"), large = Art(pawn, "NS_OdamaRasengan");
            LocalTargetInfo self = new LocalTargetInfo(pawn);
            bool smallReady = CanUse(small, self, automatic) && FlyingRaijinComboRules.Budget(ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f, MasteryUtility.ActualCost(pawn, "NS_Rasengan"), NinjutsuBalance.S.chakraCost);
            bool largeReady = CanUse(large, self, automatic) && FlyingRaijinComboRules.Budget(ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f, MasteryUtility.ActualCost(pawn, "NS_OdamaRasengan"), NinjutsuBalance.S.chakraCost);
            bool preferLarge = FlyingRaijinComboRules.PreferLarge(smallReady, largeReady,
                automatic ? AutomaticCombatStrategy.Priority(pawn, "NS_Rasengan") : 1,
                automatic ? AutomaticCombatStrategy.Priority(pawn, "NS_OdamaRasengan") : 1);
            return preferLarge ? large : smallReady ? small : null;
        }
        public static bool Available(Pawn pawn, bool automatic, out string reason)
        {
            reason = null;
            if (!Unlocked(pawn) || Teleport == null || HasTargetMark == null) { reason = NinjaLocalization.T("NRC_Requires"); return false; }
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed || pawn.InMentalState || FiveElementUtility.Restrained(pawn) || pawn.stances?.stunner?.Stunned == true)
            { reason = NinjaLocalization.T("NRC_Unavailable"); return false; }
            if (!pawn.Drafted || pawn.WorkTagIsDisabled(WorkTags.Violent) || pawn.kindDef?.canMeleeAttack != true)
            { reason = NinjaLocalization.T("NRC_Combat"); return false; }
            if ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).Busy(pawn)) { reason = NinjaLocalization.T("NRC_Busy"); return false; }
            if (automatic && (!AutomaticCombatStrategy.AutomaticReady(pawn) || !FlyingRaijinComboRules.AutomaticStyle(AutomaticCombatStrategy.Style(pawn)) ||
                !FlyingRaijinComboRules.LinkedPriorities(AutomaticCombatStrategy.Priority(pawn, FlyingRaijinComboRules.AbilityId),
                    AutomaticCombatStrategy.Priority(pawn, "SC_FlyingRaijinMark"), AutomaticCombatStrategy.Priority(pawn, "SC_FlyingRaijinBlink"), 1) ||
                !DraftedAutoCasting.Allows(pawn, FlyingRaijinComboRules.AbilityId))) return false;
            Ability mark = Art(pawn, "SC_FlyingRaijinMark"), blink = Art(pawn, "SC_FlyingRaijinBlink");
            if (mark == null || blink == null || !mark.CanCast || !blink.CanCast || mark.GizmoDisabled(out reason) || blink.GizmoDisabled(out reason)) return false;
            if (Sphere(pawn, automatic) == null) { reason = NinjaLocalization.T("NRC_Resources"); return false; }
            return true;
        }
        internal static bool TargetReady(Pawn pawn, Pawn enemy, bool automatic) => ShadowCloneCombatUtility.ValidEnemy(pawn, enemy) &&
            !ShadowCloneNinjutsuSafety.Protects(pawn, enemy) && (HasTargetMark?.Invoke(pawn, enemy) == true || CanUse(Art(pawn, "SC_FlyingRaijinMark"), new LocalTargetInfo(enemy), automatic));
        internal static bool TryAutomatic(Pawn pawn, Pawn enemy, ShadowCloneCombatState state, int now)
        {
            if (!Available(pawn, true, out _) || !AutomaticCombatRules.CastReady(now, state.lastAutomaticCastTick, false)) return false;
            int priority = AutomaticCombatStrategy.Priority(pawn, FlyingRaijinComboRules.AbilityId);
            if (pawn.abilities.AllAbilitiesForReading.Any(a => a.def.defName != FlyingRaijinComboRules.AbilityId &&
                AutomaticCombatStrategy.Kind(a.def.defName) != AutomaticAttackKind.Other && AutomaticCombatStrategy.Priority(pawn, a.def.defName) > priority &&
                CloneTacticsPolicy.Allows(pawn, a) && ShadowCloneCombatUtility.AttackReady(a) &&
                (AutomaticCombatStrategy.Kind(a.def.defName) == AutomaticAttackKind.Enhancement ? pawn.Position.DistanceTo(enemy.Position) <= 10f : ShadowCloneCombatUtility.CanAim(pawn, enemy, a, out _)))) return false;
            if (!(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).Start(pawn, enemy, true)) return false;
            state.lastAutomaticCastTick = now; state.lastAbility = state.pendingAutomaticAbility = FlyingRaijinComboRules.AbilityId;
            state.pendingTeleportCell = IntVec3.Invalid;
            return true;
        }
    }

    public class CompProperties_FlyingRaijinCombo : CompProperties_AbilityEffect
    { public CompProperties_FlyingRaijinCombo() { compClass = typeof(CompAbilityEffect_FlyingRaijinCombo); } }
    public class CompAbilityEffect_FlyingRaijinCombo : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason) => !FlyingRaijinCombo.Available(parent.pawn, false, out reason);
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            bool valid = target.Pawn != null && FlyingRaijinCombo.TargetReady(parent.pawn, target.Pawn, false);
            if (!valid && throwMessages) Messages.Message(NinjaLocalization.T("NRC_Target"), parent.pawn, MessageTypeDefOf.RejectInput, false);
            return valid;
        }
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (target.Pawn != null) (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(parent.pawn.Map)).Start(parent.pawn, target.Pawn, false);
        }
        public override bool AICanTargetNow(LocalTargetInfo target) => false; // The shared combat policy owns this sequence.
        public override string ExtraTooltipPart()
        {
            Ability sphere = FlyingRaijinCombo.Sphere(parent.pawn, false);
            return NinjaLocalization.T("NRC_Cost", ((sphere == null ? MasteryUtility.ActualCost(parent.pawn, "NS_Rasengan") : MasteryUtility.ActualCost(parent.pawn, sphere.def.defName)) +
                FlyingRaijinComboRules.BlinkCost * NinjutsuBalance.S.chakraCost).ToString("0.#"));
        }
    }

    public sealed class FlyingRaijinComboState : IExposable
    {
        public Pawn caster, target;
        public IntVec3 returnCell;
        public string sphereId;
        public int stage, ticks, totalTicks;
        public bool automatic;
        internal bool feedback;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster"); Scribe_References.Look(ref target, "target");
            Scribe_Values.Look(ref returnCell, "returnCell", IntVec3.Invalid); Scribe_Values.Look(ref sphereId, "sphere");
            Scribe_Values.Look(ref stage, "stage"); Scribe_Values.Look(ref ticks, "ticks"); Scribe_Values.Look(ref totalTicks, "totalTicks");
            Scribe_Values.Look(ref automatic, "automatic");
        }
    }
    public sealed class MapComponent_FlyingRaijinCombo : MapComponent
    {
        private List<FlyingRaijinComboState> sequences = new List<FlyingRaijinComboState>();
        private MapComponent_NinjaPawnTickSchedule tickSchedule;
        public MapComponent_FlyingRaijinCombo(Map map) : base(map) { }
        public bool Busy(Pawn pawn) => sequences.Any(s => s.caster == pawn);
        public bool ManualBusy(Pawn pawn) => sequences.Any(s => s.caster == pawn && !s.automatic);
        public bool CanMove(Pawn pawn) => sequences.Any(s => s.caster == pawn && FlyingRaijinComboRules.MobileStage(s.stage));
        public bool SphereProgress(Pawn pawn, out string id, out float progress)
        {
            var sequence = sequences.FirstOrDefault(s => s.caster == pawn && s.stage == 2);
            id = sequence?.sphereId; progress = sequence == null ? 0f : Mathf.Clamp01(1f - sequence.ticks / (float)Mathf.Max(1, sequence.totalTicks));
            return sequence != null;
        }
        public void CancelAutomatic(Pawn pawn)
        { foreach (var sequence in sequences.Where(s => s.caster == pawn && s.automatic).ToList()) Finish(sequence); }
        public bool Start(Pawn pawn, Pawn enemy, bool automatic)
        {
            if (!FlyingRaijinCombo.Available(pawn, automatic, out _) || !FlyingRaijinCombo.TargetReady(pawn, enemy, automatic)) return false;
            Ability sphere = FlyingRaijinCombo.Sphere(pawn, automatic);
            var sequence = new FlyingRaijinComboState { caster = pawn, target = enemy, sphereId = sphere.def.defName, automatic = automatic };
            sequences.Add(sequence); Stage(sequence, FlyingRaijinCombo.HasTargetMark(pawn, enemy) ? 2 : 1); return true;
        }
        private void Stage(FlyingRaijinComboState sequence, int stage)
        {
            sequence.stage = stage;
            Ability ability = FlyingRaijinCombo.Art(sequence.caster, stage == 2 ? sequence.sphereId : "SC_FlyingRaijinMark");
            sequence.totalTicks = sequence.ticks = Mathf.Max(1, Mathf.RoundToInt((ability?.verb.WarmupTime ?? .2f) * sequence.caster.GetStatValue(StatDefOf.AimingDelayFactor) * 60f));
            sequence.feedback = false;
        }
        public void Cancel(Pawn pawn)
        {
            foreach (var sequence in sequences.Where(s => s.caster == pawn).ToList()) Finish(sequence);
        }
        private void Finish(FlyingRaijinComboState sequence)
        {
            NinjutsuCastFeedback.EndCustom(sequence.caster, false);
            sequences.Remove(sequence);
            if (sequence.caster == null) return;
            if (sequence.caster.CurJob?.def.defName == "NS_FlyingRaijinComboWait")
                sequence.caster.jobs.EndCurrentJob(JobCondition.Succeeded, true);
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(map)).StateFor(sequence.caster);
            if (state.pendingAutomaticAbility == FlyingRaijinComboRules.AbilityId) state.pendingAutomaticAbility = null;
            state.nextDecisionTick = Find.TickManager.TicksGame + 60;
        }
        private bool Continue(FlyingRaijinComboState sequence)
        {
            Pawn pawn = sequence.caster;
            if (pawn?.Spawned != true || pawn.Map != map || pawn.Dead || pawn.Downed || !pawn.Drafted || pawn.InMentalState || pawn.stances.stunner.Stunned ||
                FiveElementUtility.Restrained(pawn) || NinjutsuCastState.Interrupted(pawn) || !FlyingRaijinCombo.Unlocked(pawn) ||
                (sequence.stage < 3 && !FlyingRaijinCombo.TargetReady(pawn, sequence.target, sequence.automatic))) return false;
            if (pawn.CurJob?.playerForced == true && pawn.CurJob.ability?.def.defName != FlyingRaijinComboRules.AbilityId &&
                !(sequence.stage >= 2 && pawn.CurJob.def == JobDefOf.Goto)) return false;
            if (!sequence.automatic) return true;
            return AutomaticCombatStrategy.AutomaticReady(pawn) && FlyingRaijinComboRules.AutomaticStyle(AutomaticCombatStrategy.Style(pawn)) &&
                DraftedAutoCasting.Allows(pawn, FlyingRaijinComboRules.AbilityId) &&
                FlyingRaijinComboRules.LinkedPriorities(AutomaticCombatStrategy.Priority(pawn, FlyingRaijinComboRules.AbilityId),
                    AutomaticCombatStrategy.Priority(pawn, "SC_FlyingRaijinMark"), AutomaticCombatStrategy.Priority(pawn, "SC_FlyingRaijinBlink"),
                    AutomaticCombatStrategy.Priority(pawn, sequence.sphereId));
        }
        public override void MapComponentTick()
        {
            var due = (tickSchedule ?? (tickSchedule = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjaPawnTickSchedule>(map)))).DueNow();
            for (int i = 0; i < due.Count; i++)
            {
                Pawn pawn = due[i];
                if (pawn.IsHashIntervalTick(600)) FlyingRaijinCombo.Sync(pawn);
            }
            if (sequences.Count == 0) return;
            foreach (var sequence in sequences.ToList())
            {
                if (!Continue(sequence)) { Finish(sequence); continue; }
                Pawn pawn = sequence.caster;
                if (!FlyingRaijinComboRules.MobileStage(sequence.stage)) pawn.pather.StopDead();
                // A plain wait prevents vanilla weapon auto-fire during the linked charge.
                if (!FlyingRaijinComboRules.MobileStage(sequence.stage) && pawn.CurJob?.ability?.def.defName != FlyingRaijinComboRules.AbilityId && pawn.CurJob?.def.defName != "NS_FlyingRaijinComboWait")
                {
                    Job hold = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_FlyingRaijinComboWait"));
                    hold.dutyTag = ShadowCloneCombatUtility.AutomaticJobTag; hold.expiryInterval = 900; hold.checkOverrideOnExpire = false;
                    pawn.jobs.StartJob(hold, JobCondition.InterruptForced);
                }
                if (sequence.stage >= 3)
                {
                    try { if (FlyingRaijinComboRules.AdvanceVisible(sequence, () => Strike(sequence))) Finish(sequence); }
                    catch { Finish(sequence); throw; }
                    continue;
                }
                if (!sequence.feedback) { NinjutsuCastFeedback.BeginCustom(pawn, sequence.stage == 2 ? sequence.sphereId : "SC_FlyingRaijinMark"); sequence.feedback = true; }
                NinjutsuCastFeedback.UpdateCustom(pawn, 1f - sequence.ticks / (float)Mathf.Max(1, sequence.totalTicks));
                if (--sequence.ticks > 0) continue;
                Ability art = FlyingRaijinCombo.Art(pawn, sequence.stage == 2 ? sequence.sphereId : "SC_FlyingRaijinMark");
                LocalTargetInfo aim = sequence.stage == 1 ? new LocalTargetInfo(sequence.target) : new LocalTargetInfo(pawn);
                if (sequence.stage == 1 && FlyingRaijinCombo.HasTargetMark(pawn, sequence.target))
                { Stage(sequence, sequence.stage + 1); continue; }
                if (!FlyingRaijinCombo.CanUse(art, aim, sequence.automatic) || (sequence.stage == 2 &&
                    !FlyingRaijinComboRules.Budget(ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f, MasteryUtility.ActualCost(pawn, sequence.sphereId), NinjutsuBalance.S.chakraCost)))
                { Finish(sequence); continue; }
                if (!art.Activate(aim, LocalTargetInfo.Invalid)) { Finish(sequence); continue; }
                if (sequence.stage < 2) { Stage(sequence, sequence.stage + 1); continue; }
                NinjutsuCastFeedback.EndCustom(pawn, false);
                if (!Enter(sequence)) Finish(sequence);
            }
        }
        private bool Enter(FlyingRaijinComboState sequence)
        {
            Pawn pawn = sequence.caster, enemy = sequence.target;
            bool large = sequence.sphereId == "NS_OdamaRasengan";
            if (RasenganMastery.Ready(pawn, large) == null || FlyingRaijinCombo.HasTargetMark(pawn, enemy) != true) return false;
            IntVec3 landing = GenRadial.RadialCellsAround(enemy.Position, 1.5f, false).Where(c => FlyingRaijinCombo.Safe(pawn, c) && GenSight.LineOfSight(c, enemy.Position, map))
                .OrderBy(c => c.DistanceToSquared(pawn.Position)).DefaultIfEmpty(IntVec3.Invalid).First();
            Verb melee = pawn.meleeVerbs.TryGetMeleeVerb(enemy);
            if (!landing.IsValid || melee == null || melee.WarmupTime > 0f || pawn.stances.FullBodyBusy ||
                !FlyingRaijinCombo.CanUse(FlyingRaijinCombo.Art(pawn, "SC_FlyingRaijinBlink"), new LocalTargetInfo(landing), sequence.automatic) ||
                (ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f) + .001f < FlyingRaijinComboRules.BlinkCost * NinjutsuBalance.S.chakraCost) return false;
            if (!ChakraUtility.TrySpend(pawn, FlyingRaijinComboRules.BlinkCost) || !FlyingRaijinCombo.Teleport(pawn, landing)) return false;
            NinjutsuStageAudio.Release(pawn,"NS_FlyingRaijinSecondStep");
            sequence.stage = 3; sequence.totalTicks = sequence.ticks = FlyingRaijinComboRules.ArrivalTicks;
            pawn.Rotation = Rot4.FromAngleFlat((enemy.DrawPos - pawn.DrawPos).AngleFlat());
            return true;
        }
        private void Strike(FlyingRaijinComboState sequence)
        {
            Pawn pawn = sequence.caster, enemy = sequence.target;
            if (!ShadowCloneCombatUtility.ValidEnemy(pawn, enemy) || ShadowCloneNinjutsuSafety.Protects(pawn, enemy) ||
                RasenganMastery.Ready(pawn, sequence.sphereId == "NS_OdamaRasengan") == null) return;
            Verb melee = pawn.meleeVerbs.TryGetMeleeVerb(enemy);
            if (melee != null && melee.WarmupTime <= 0f && melee.CanHitTarget(enemy)) {IntVec3 cell=enemy.Position;if(pawn.meleeVerbs.TryMeleeAttack(enemy, melee))NinjutsuStageAudio.Impact(pawn,"NS_FlyingRaijinSecondStep",cell,map);}
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref sequences, "flyingRaijinSecondStep", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                sequences = sequences ?? new List<FlyingRaijinComboState>();
                foreach (var sequence in sequences) if (sequence.stage == 0) sequence.stage = 1;
            }
        }
    }
    public sealed class GameComponent_FlyingRaijinComboUnlock : GameComponent
    {
        public GameComponent_FlyingRaijinComboUnlock(Game game) { }
        public override void LoadedGame()
        {
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive) FlyingRaijinCombo.Sync(pawn);
        }
    }
    public sealed class JobDriver_FlyingRaijinComboWait : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            Toil hold = ToilMaker.MakeToil("FlyingRaijinComboCharge");
            hold.initAction = () => { if (!(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).CanMove(pawn)) pawn.pather.StopDead(); };
            hold.tickAction = () =>
            {
                if (!(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).CanMove(pawn)) pawn.pather.StopDead();
                if (!(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).Busy(pawn)) ReadyForNextToil();
            };
            hold.defaultCompleteMode = ToilCompleteMode.Never;
            yield return hold;
        }
    }
}

