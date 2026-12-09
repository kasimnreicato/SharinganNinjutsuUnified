using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class ShadowCloneCombatUtility
    {
        public const string AutomaticJobTag = "NS_ShadowCloneAutomaticCombat";
        private static readonly HashSet<string> Attacks = new HashSet<string>
        {
            "NS_GreatFireball", "NS_PhoenixFire", "NS_FlameBullet",
            "NS_WindBreakthrough", "NS_WindBlades", "NS_VacuumBullets", "NS_GreatVacuumBullet", "NS_SlashingDance",
            "NS_Chidori", "NS_GroundLightning", "NS_Raikiri", "NS_FalseDarkness", "NS_LightningPulse",
            "NS_EarthBullet", "NS_EarthFlowSurge", "NS_EarthPrisonArt",
            "NS_WaterBullet", "NS_WaterCuttingWave", "NS_WaterWildWave", "NS_WaterPrisonArt",
            "NS_GreatFireAnnihilation", "NS_FireDragonFlame", "NS_GreatFireDestruction",
            "NS_GreatWaterfall", "NS_EarthBoulder", "NS_FourPillarBind", "NS_Kirin"
        };
        private static readonly AccessTools.FieldRef<Pawn_JobTracker, Pawn> JobPawn =
            AccessTools.FieldRefAccess<Pawn_JobTracker, Pawn>("pawn");
        private static Pawn automaticQueuePawn;
        private static Pawn_JobTracker protectedJobs;
        private static readonly HashSet<int> syncing = new HashSet<int>();
        public static bool QueuingAutomaticCast => automaticQueuePawn != null;
        internal static bool ProtectingJob(Pawn_JobTracker jobs) => jobs == protectedJobs;

        public static Pawn Source(Pawn clone) => Marker(clone)?.Source;
        private static HediffComp_ShadowClone Marker(Pawn clone)
        {
            List<Hediff> hediffs = clone?.health?.hediffSet?.hediffs;
            if (hediffs != null)
                for (int i = 0; i < hediffs.Count; i++)
                {
                    HediffComp_ShadowClone marker = hediffs[i].TryGetComp<HediffComp_ShadowClone>();
                    if (marker != null) return marker;
                }
            return null;
        }
        public static bool Managed(Pawn clone) => clone?.Faction == Faction.OfPlayer && Marker(clone) != null;
        public static bool IsAutomaticJob(Job job) => job?.dutyTag == AutomaticJobTag;
        public static bool IsCombatJob(Job job) => job != null &&
            (job.ability != null || job.def == JobDefOf.AttackMelee || job.def == JobDefOf.AttackStatic ||
             job.def == JobDefOf.UseVerbOnThing || job.def == JobDefOf.UseVerbOnThingStatic ||
             job.def == JobDefOf.Wait_Combat || job.def == JobDefOf.Hunt);
        private static bool ManualCombat(Job job) => job?.playerForced == true && !IsAutomaticJob(job) && IsCombatJob(job);
        public static bool AutomaticCombatAllowed(Pawn clone)
        {
            Pawn source = Source(clone);
            return Managed(clone) && clone.Spawned && !clone.Dead && !clone.Downed &&
                source?.Spawned == true && !source.Dead && source.Map == clone.Map && clone.Drafted && DraftedAutoCasting.Enabled(clone);
        }
        public static bool SuppressAutomaticAttack(Pawn clone) => clone?.Faction == Faction.OfPlayer && CloneTacticsPolicy.IsClone(clone) &&
            (!clone.Drafted || !DraftedAutoCasting.Enabled(clone) || !AutomaticCombatStrategy.AutomaticReady(clone)) &&
            !ManualCombat(clone.CurJob) && !(clone.Spawned && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(clone.Map)).ManualBusy(clone));

        public static void SyncDraftState(Pawn clone)
        {
            Pawn source = Source(clone);
            if (!Managed(clone) || clone?.Spawned != true || clone.Dead || clone.drafter == null ||
                source?.Spawned != true || source.Dead || source.Map != clone.Map || !syncing.Add(clone.thingIDNumber)) return;
            try
            {
                var draftState = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone);
                bool desired = draftState.manualDraft < 0 ? source.Drafted : draftState.manualDraft == 1;
                if (clone.Drafted != desired)
                {
                    // Vanilla Drafted's setter clears every queued job and ends the
                    // current job. Keep explicit orders, and keep work on undrafting.
                    JobQueue saved = clone.jobs?.CaptureAndClearJobQueue();
                    Pawn_JobTracker previousProtected = protectedJobs;
                    Job current = clone.CurJob;
                    if ((current?.playerForced == true && !IsAutomaticJob(current)) || (!desired && !IsCombatJob(current)))
                        protectedJobs = clone.jobs;
                    try { clone.drafter.Drafted = desired; }
                    finally { protectedJobs = previousProtected; }
                    if (saved != null)
                        foreach (QueuedJob queued in saved)
                            if (!IsAutomaticJob(queued.job) && (queued.job.playerForced || !IsCombatJob(queued.job)) &&
                                queued.job.TryMakePreToilReservations(clone, false))
                                clone.jobs.jobQueue.EnqueueLast(queued.job, queued.tag);
                            else clone.ClearReservationsForJob(queued.job);
                }
                if (!desired) StopAutomaticCombat(clone);
            }
            finally { syncing.Remove(clone.thingIDNumber); }
        }

        public static void SourceDraftChanged(Pawn source)
        {
            if (source?.Spawned != true || source.Dead || source.Faction != Faction.OfPlayer) return;
            foreach (Pawn clone in source.Map.mapPawns.AllPawnsSpawned.Where(p => p != source && Source(p) == source).ToList())
            {
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone).manualDraft = -1;
                SyncDraftState(clone);
            }
        }

        internal static void NoteDraftChange(Pawn pawn)
        {
            if (pawn?.Spawned != true || !Managed(pawn) || syncing.Contains(pawn.thingIDNumber)) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(pawn.Map)).StateFor(pawn).manualDraft = pawn.Drafted ? 1 : 0;
        }

        private static void StopAutomaticCombat(Pawn clone)
        {
            if (clone.jobs == null) return;
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone);
            if (state.pendingAutomaticAbility != null) CancelAutomaticCharge(clone, state, true);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(clone.Map)).CancelAutomatic(clone);
            clone.jobs.jobQueue.RemoveAll(clone, j => IsAutomaticJob(j) || (!j.playerForced && IsCombatJob(j)));
            Job job = clone.CurJob;
            if (IsAutomaticJob(job) || (job != null && !job.playerForced && IsCombatJob(job)))
                clone.jobs.EndCurrentJob(JobCondition.InterruptForced, true);
            if (clone.mindState != null && !ManualCombat(clone.CurJob)) clone.mindState.enemyTarget = null;
        }

        private static bool ReadyForDecision(Pawn clone)
        {
            if (clone.jobs == null || clone.InMentalState || clone.stances?.FullBodyBusy == true ||
                clone.stances?.stunner?.Stunned == true || FiveElementUtility.Restrained(clone) ||
                clone.jobs.jobQueue.Count > 0 || NinjutsuCastFeedback.TryGet(clone, out _, out _) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(clone.Map)).Busy(clone) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(clone.Map)).Busy(clone)) return false;
            Job job = clone.CurJob;
            if (job == null) return true;
            if (IsAutomaticJob(job)) return false; // Let this attack finish, including its warmup.
            if (job.playerForced) return false;
            return job.def == JobDefOf.Wait_Combat || job.def == JobDefOf.Wait || job.def.isIdle;
        }

        public static bool IsAttackAbility(string id) => id != null && Attacks.Contains(id);
        internal static float AttackRange(Ability ability)
        {
            if (ability.def.defName == "NS_SlashingDance") return 6f * MasteryUtility.RangeFactor(ability.pawn, ability.def.defName);
            return Mathf.Max(0f, ability.verb.EffectiveRange);
        }

        public static bool TryChooseAttack(Pawn clone, Pawn enemy, out Ability chosen, out LocalTargetInfo aim)
        {
            return ShadowCloneTactics.TryChoose(clone, new[] { enemy }, out chosen, out aim);
        }

        public static bool TryChooseAttack(Pawn clone, out Ability chosen, out LocalTargetInfo aim) =>
            ShadowCloneTactics.TryChoose(clone, clone?.Map?.mapPawns?.AllPawnsSpawned, out chosen, out aim);

        internal static bool AttackReady(Ability ability) => ability != null && DraftedAutoCasting.Allows(ability.pawn,ability.def.defName) && ability.CanCast &&
            !ability.GizmoDisabled(out _) && ability.CanQueueCast;

        internal static bool CanAim(Pawn clone, Pawn enemy, Ability ability, out LocalTargetInfo target)
        {
            target = LocalTargetInfo.Invalid;
            if (!ValidEnemy(clone, enemy) || !AutomaticCombatStrategy.AllowsAt(clone, ability.def.defName, enemy) || clone.Position.DistanceTo(enemy.Position) > AttackRange(ability) + .05f ||
                !FriendlyCastSafe(clone, enemy, ability)) return false;
            target = ability.def.defName == "NS_SlashingDance" ? new LocalTargetInfo(clone) : new LocalTargetInfo(enemy);
            if (!ability.verb.ValidateTarget(target, false))
            {
                if (!ability.verb.targetParams.canTargetLocations) return false;
                target = new LocalTargetInfo(enemy.Position);
                if (!ability.verb.ValidateTarget(target, false)) return false;
            }
            if (!ability.CanApplyOn(target) || !ability.verb.CanHitTarget(target)) return false;
            LocalTargetInfo validated = target;
            bool compsPermit = ability.EffectComps == null || ability.EffectComps.All(c => c.Valid(validated, false) && c.AICanTargetNow(validated));
            // Autonomous casts must not open a player confirmation window.
            return compsPermit && ability.ConfirmationDialog(target, () => { }) == null;
        }

        internal static bool ValidEnemy(Pawn clone, Pawn enemy) => enemy != null && enemy != clone && enemy.Spawned &&
            enemy.Map == clone.Map && !enemy.Dead && !enemy.Downed && enemy.HostileTo(clone) &&
            !enemy.ThreatDisabled(clone) && !InvisibilityUtility.IsPsychologicallyInvisible(enemy);

        private static bool FriendlyCastSafe(Pawn clone, Pawn enemy, Ability ability)
        {
            // Every friendly pawn is protected for shadow clone ninjutsu. Avoid
            // rescanning the entire squad for every possible ability/target pair.
            if (ShadowCloneNinjutsuSafety.IsShadowClone(clone)) return true;
            string id = ability.def.defName;
            float factor = MasteryUtility.RangeFactor(clone, id);
            float radius = 0f;
            float corridorWidth = 0f;
            float coneRange = 0f, coneDot = 0f;
            switch (id)
            {
                case "NS_GreatFireball": radius = NinjutsuGrowth.FireballRadius(clone) + .5f; break;
                case "NS_PhoenixFire": radius = 3f * factor; break;
                case "NS_FlameBullet": radius = 4f * factor; break;
                case "NS_EarthBullet": radius = 1.45f * factor; break;
                case "NS_WaterBullet": radius = 1.35f * factor; break;
                case "NS_GroundLightning": radius = 7.5f * factor; break;
                case "NS_GreatFireDestruction": radius = FireWindArts.GreatFireDestructionBaseRadius * factor + .8f; break;
                case "NS_GreatVacuumBullet": radius = 6f * factor; corridorWidth = Mathf.Clamp(2.5f * factor, 2.5f, 4.5f); break;
                case "NS_EarthBoulder": radius = 4.5f * factor + .5f; break;
                case "NS_FourPillarBind": radius = 3.2f * factor; break;
                case "NS_Kirin": radius = 9.5f * factor; break;
                case "NS_GreatWaterfall": radius = MapComponent_EarthWaterArts.WaterRadius(clone, id); corridorWidth = Mathf.Max(2.2f, radius * .65f); break;
                case "NS_Rasenshuriken": radius = 5.5f * factor; break;
                case "NS_Swamp": radius = 4.5f * factor; break;
                case "NS_WaterShockwave": radius = 5.5f * factor; break;
                case "NS_SlashingDance": coneRange = 6.2f * factor; coneDot = -1f; break;
                case "NS_EarthFlowSurge": coneRange = 3.4f * factor; coneDot = .55f; break;
                case "NS_WaterWildWave": coneRange = Mathf.Min(24f * factor, clone.Position.DistanceTo(enemy.Position) + 1f); coneDot = .68f; break;
                case "NS_FalseDarkness": coneRange = LightningArts.FalseDarknessLength(clone, enemy.Position); coneDot = LightningArts.FalseDarknessConeDot; break;
                case "NS_GreatFireAnnihilation": corridorWidth = NinjutsuGrowth.EffectRadius(clone, id, 4.5f); break;
                case "NS_FireDragonFlame": corridorWidth = 1.5f * factor; break;
                case "NS_WindBreakthrough": corridorWidth = 3.5f * factor; break;
                case "NS_VacuumBullets": corridorWidth = -1f; break; // dynamic width
            }
            if (radius <= 0f && corridorWidth == 0f && coneRange <= 0f) return true;
            Vector3 origin = clone.Position.ToVector3();
            Vector3 direction = (enemy.Position - clone.Position).ToVector3();
            direction.y = 0f;
            float length = direction.magnitude;
            if (length > .01f) direction /= length;
            else direction = clone.Rotation.FacingCell.ToVector3();

            foreach (Pawn ally in clone.Map.mapPawns.AllPawnsSpawned)
            {
                if (ally == clone || ally.Dead || ally.Faction != clone.Faction) continue;
                if (ShadowCloneNinjutsuSafety.Protects(clone, ally)) continue;
                if (radius > 0f && ally.Position.DistanceTo(enemy.Position) <= radius) return false;
                Vector3 offset = ally.Position.ToVector3() - origin;
                offset.y = 0f;
                float dist = offset.magnitude;
                if (coneRange > 0f && dist <= coneRange && (coneDot <= -1f || dist < .1f || Vector3.Dot(offset / dist, direction) >= coneDot))
                    return false;
                if (corridorWidth != 0f)
                {
                    float forward = Vector3.Dot(offset, direction);
                    float maxForward = id == "NS_FireDragonFlame" ? 60f * factor : length + 1.2f;
                    if (forward < 0f || forward > maxForward) continue;
                    float sideways = (offset - direction * forward).magnitude;
                    float limit = corridorWidth < 0f ? FireWindArts.VacuumRadius(forward) + .7f : corridorWidth;
                    if (sideways <= limit) return false;
                }
            }
            return true;
        }

        public static void Tick(Pawn clone)
        {
            if (!Managed(clone) || clone?.Spawned != true || clone.Dead) return;
            SyncDraftState(clone);
            if (!AutomaticCombatAllowed(clone)) { StopAutomaticCombat(clone); return; }
            AutomaticCombatStrategy.Tick(clone);
        }

        internal static bool QueueAutomaticAbility(Pawn clone, Ability ability, LocalTargetInfo target)
        {
            if (!DraftedAutoCasting.Allows(clone, ability.def.defName) || !CloneTacticsPolicy.Allows(clone, ability)) return false;
            if (target.Pawn != null && target.Pawn != clone && !AutomaticCombatStrategy.AllowsAt(clone, ability.def.defName, target.Pawn)) return false;
            Pawn previous = automaticQueuePawn;
            automaticQueuePawn = clone;
            try { ability.QueueCastingJob(target, LocalTargetInfo.Invalid); }
            finally { automaticQueuePawn = previous; }
            bool queued = false;
            foreach (Job job in clone.jobs.AllJobs())
                if (IsAutomaticJob(job) && job.ability == ability)
                { job.playerForced = false; queued = true; }
            return queued || (FlyingRaijinComboRules.Sphere(ability.def.defName) && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(clone.Map)).Busy(clone));
        }

        internal static bool TryCloseCombat(Pawn clone, ShadowCloneCombatState state, int now)
        {
            Pawn enemy = ShadowCloneTargetCoordinator.Preferred(clone, clone.Map.mapPawns.AllPawnsSpawned)
                .FirstOrDefault(p => clone.Position.DistanceTo(p.Position) <= (AutomaticCombatStrategy.Style(clone) == AutomaticCombatStyle.Melee ? 40f : 3f));
            return enemy != null && AutomaticCombatStrategy.TryMeleeAction(clone, state, enemy, now);
        }

        internal static bool TryFallback(Pawn clone, Pawn enemy)
        {
            Verb verb = clone.TryGetAttackVerb(enemy, false, false);
            if (verb == null) return false;
            Job job;
            if (AutomaticCombatStrategy.Style(clone) == AutomaticCombatStyle.Melee || verb.IsMeleeAttack)
            {
                if (AutomaticCombatStrategy.Style(clone) != AutomaticCombatStyle.Balanced && AutomaticCombatStrategy.Style(clone) != AutomaticCombatStyle.Melee && clone.Position.DistanceTo(enemy.Position) > 1.6f) return false;
                if(ShadowCloneMovement.TryMeleeApproach(clone,enemy))return true;
                if (clone.Position.DistanceTo(enemy.Position) > 40f || !clone.CanReach(enemy, PathEndMode.Touch, Danger.Deadly)) return false;
                job = JobMaker.MakeJob(JobDefOf.AttackMelee, enemy);
                job.maxNumMeleeAttacks = 1;
            }
            else
            {
                if (!verb.CanHitTarget(enemy)) return false;
                job = JobMaker.MakeJob(JobDefOf.AttackStatic, enemy);
                job.verbToUse = verb;
                job.maxNumStaticAttacks = 1;
            }
            job.dutyTag = AutomaticJobTag; job.playerForced = false;
            job.expiryInterval = job.def == JobDefOf.AttackMelee ? 900 : 120; job.checkOverrideOnExpire = true;
            clone.jobs.StartJob(job, JobCondition.InterruptForced);
            ShadowCloneTargetCoordinator.Assign(clone, enemy);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone).castsSinceMove++;
            return true;
        }

        internal static void MarkAutomaticJob(Ability ability, Job job)
        { if (job != null && automaticQueuePawn == ability.pawn) { job.dutyTag = AutomaticJobTag; job.playerForced = false; } }
        internal static void ManualOrder(Pawn_JobTracker jobs, Job job)
        {
            Pawn pawn = JobPawn(jobs);
            if (automaticQueuePawn == pawn || pawn?.Faction != Faction.OfPlayer || IsAutomaticJob(job)) return;
            if (pawn?.Spawned != true) return;
            if (job?.def == JobDefOf.Goto && ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).CanMove(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(pawn.Map)).Busy(pawn))) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(pawn.Map)).Cancel(pawn);
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(pawn.Map)).StateFor(pawn);
            CancelAutomaticCharge(pawn, state);
        }

        internal static void CancelAutomaticCharge(Pawn pawn, ShadowCloneCombatState state, bool automaticOnly = false)
        {
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(pawn.Map)).Cancel(pawn, automaticOnly);
            if (automaticOnly) (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).CancelAutomatic(pawn);
            else (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).Cancel(pawn);
            string oldAbility = state.pendingAutomaticAbility;
            if (oldAbility != null)
            {
                // Remove this exact charge before queuing the new manual job.
                // A time-based damage/interrupt mark would also abort its successor.
                // The saved ID still identifies it before load-time UI feedback returns.
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(pawn.Map)).Cancel(pawn, oldAbility);
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(pawn.Map)).Cancel(pawn, oldAbility);
            }
            state.pendingAutomaticAbility = null;
            state.pendingTeleportCell = IntVec3.Invalid;
            state.reservedMoveCell = IntVec3.Invalid; state.reservedMoveUntil = 0;
        }
    }

    public partial class MapComponent_NinjutsuEffects
    {
        public bool Cancel(Pawn pawn, string expectedAbility)
        {
            if (pawn == null || string.IsNullOrEmpty(expectedAbility)) return false;
            bool removed = delayedCasts.RemoveAll(c => c.caster == pawn && c.ability == expectedAbility) > 0;
            string kind = expectedAbility == "NS_Chidori" ? "chidori" :
                expectedAbility == "NS_GroundLightning" ? "groundLightning" : null;
            if (kind != null)
                for (int i = elementalCharges.Count - 1; i >= 0; i--)
                {
                    var charge = elementalCharges[i];
                    if (charge.caster != pawn || charge.kind != kind) continue;
                    if (charge.visual?.Destroyed == false) charge.visual.Destroy(DestroyMode.Vanish);
                    elementalCharges.RemoveAt(i); removed = true;
                }
            if (removed && NinjutsuCastFeedback.CurrentAbility(pawn) == expectedAbility)
                NinjutsuCastFeedback.EndCustom(pawn, false);
            return removed;
        }
    }

    public sealed class ShadowCloneCombatState : IExposable
    {
        public Pawn clone;
        public Pawn assignedTarget;
        public int targetAssignedTick = -100000;
        public int nextDecisionTick, nextMoveTick;
        public int manualDraft = -1; // -1 follows source, 0/1 is an individual order
        public int lastAutomaticCastTick = -100000;
        public bool repositionDue = true;
        public bool initialSpreadDone;
        public int lastTacticalMoveTick = -100000, castsSinceMove, spreadSlot = -1, reservedMoveUntil;
        public IntVec3 reservedMoveCell = IntVec3.Invalid;
        public IntVec3 pendingTeleportCell = IntVec3.Invalid;
        public List<int> recentNatures = new List<int>();
        public string lastAbility, pendingAutomaticAbility;
        public void ExposeData()
        {
            Scribe_References.Look(ref clone, "clone");
            Scribe_Values.Look(ref manualDraft, "manualDraft", -1);
            Scribe_References.Look(ref assignedTarget, "assignedTarget");
            Scribe_Values.Look(ref targetAssignedTick, "targetAssignedTick", -100000);
            Scribe_Values.Look(ref nextDecisionTick, "nextDecisionTick", 0);
            Scribe_Values.Look(ref nextMoveTick, "nextMoveTick", 0);
            Scribe_Values.Look(ref lastAutomaticCastTick, "lastAutomaticCastTick", -100000);
            Scribe_Values.Look(ref repositionDue, "repositionDue", false);
            Scribe_Values.Look(ref initialSpreadDone, "initialSpreadDone", false);
            Scribe_Values.Look(ref lastTacticalMoveTick, "lastTacticalMoveTick", -100000);
            Scribe_Values.Look(ref castsSinceMove, "castsSinceMove", 0);
            Scribe_Values.Look(ref spreadSlot, "spreadSlot", -1);
            Scribe_Values.Look(ref reservedMoveUntil, "reservedMoveUntil", 0);
            Scribe_Values.Look(ref reservedMoveCell, "reservedMoveCell", IntVec3.Invalid);
            Scribe_Values.Look(ref pendingTeleportCell, "pendingTeleportCell", IntVec3.Invalid);
            Scribe_Collections.Look(ref recentNatures, "recentNatures", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && recentNatures == null) recentNatures = new List<int>();
            Scribe_Values.Look(ref lastAbility, "lastAbility");
            Scribe_Values.Look(ref pendingAutomaticAbility, "pendingAutomaticAbility");
        }
    }

    public class MapComponent_ShadowCloneCombat : MapComponent
    {
        private List<ShadowCloneCombatState> states = new List<ShadowCloneCombatState>();
        private readonly Dictionary<int, ShadowCloneCombatState> stateLookup = new Dictionary<int, ShadowCloneCombatState>();
        public MapComponent_ShadowCloneCombat(Map map) : base(map) { }
        public Dictionary<int, int> RecentNaturePressure(Pawn clone)
        {
            var counts = new Dictionary<int, int>();
            Pawn source = CloneTacticsPolicy.Source(clone);
            if(source==null)return counts;
            int now = Find.TickManager.TicksGame;
            foreach (ShadowCloneCombatState state in states)
            {
                if (state.clone == clone || state.clone?.Spawned != true || state.clone.Map != map ||
                    now - state.lastAutomaticCastTick > 180 || CloneTacticsPolicy.Source(state.clone) != source) continue;
                int nature = (int)NatureUtility.NatureOf(state.lastAbility);
                if (nature < 0 || nature > 4) continue;
                counts.TryGetValue(nature, out int used); counts[nature] = used + 1;
            }
            return counts;
        }
        public ShadowCloneCombatState StateFor(Pawn clone)
        {
            if (stateLookup.TryGetValue(clone.thingIDNumber, out ShadowCloneCombatState state) && state.clone == clone) return state;
            state = states.FirstOrDefault(s => s.clone == clone);
            if (state == null) { state = new ShadowCloneCombatState { clone = clone }; states.Add(state); }
            stateLookup[clone.thingIDNumber] = state;
            return state;
        }
        public override void MapComponentTick()
        {
            int tick = Find.TickManager.TicksGame;
            if (tick % 30 != 0) return;
            foreach (Pawn clone in map.mapPawns.AllPawnsSpawned.Where(ShadowCloneCombatUtility.Managed).ToList())
                ShadowCloneCombatUtility.Tick(clone);
            if (tick % 600 == 0)
            {
                states.RemoveAll(s => s.clone == null || s.clone.Destroyed || s.clone.Dead || s.clone.MapHeld != map);
                foreach (int id in stateLookup.Where(p => !states.Contains(p.Value)).Select(p => p.Key).ToList()) stateLookup.Remove(id);
            }
        }
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_Collections.Look(ref states, "shadowCloneCombatStates", LookMode.Deep);
            if (states == null) states = new List<ShadowCloneCombatState>();
            if (Scribe.mode == LoadSaveMode.PostLoadInit) stateLookup.Clear();
        }
    }

    [HarmonyPatch(typeof(Pawn_DraftController), "set_Drafted")]
    internal static class ShadowCloneSourceDraftPatch
    {
        private static void Prefix(Pawn_DraftController __instance, bool value, out bool __state) => __state = __instance.Drafted != value;
        private static void Postfix(Pawn_DraftController __instance, bool __state)
        {
            if (!__state) return;
            ShadowCloneCombatUtility.NoteDraftChange(__instance.pawn);
            ShadowCloneCombatUtility.SourceDraftChanged(__instance.pawn);
        }
    }

    [HarmonyPatch]
    internal static class ShadowCloneNoAutoUndraftPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods() =>
            typeof(AutoUndrafter).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                .Where(m => m.Name.StartsWith("AutoUndraftTick", StringComparison.Ordinal));
        private static bool Prefix(Pawn ___pawn) => !(___pawn?.Faction == Faction.OfPlayer && CloneTacticsPolicy.IsClone(___pawn));
    }

    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.IsCurrentJobPlayerInterruptible))]
    internal static class ShadowCloneProtectedDraftJobPatch
    { private static void Postfix(Pawn_JobTracker __instance, ref bool __result) { if (ShadowCloneCombatUtility.ProtectingJob(__instance)) __result = false; } }

    [HarmonyPatch(typeof(Ability), nameof(Ability.GetJob), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    internal static class ShadowCloneAutomaticAbilityJobPatch
    { private static void Postfix(Ability __instance, Job __result) => ShadowCloneCombatUtility.MarkAutomaticJob(__instance, __result); }

    [HarmonyPatch(typeof(Pawn_JobTracker), nameof(Pawn_JobTracker.TryTakeOrderedJob))]
    internal static class ShadowCloneManualOrderPatch
    { private static void Prefix(Pawn_JobTracker __instance, Job job) => ShadowCloneCombatUtility.ManualOrder(__instance, job); }

    [HarmonyPatch(typeof(JobGiver_AIFightEnemy), "TryGiveJob")]
    internal static class ShadowCloneUndraftedEnemySearchPatch
    { private static bool Prefix(Pawn pawn, ref Job __result) { if (!ShadowCloneCombatUtility.SuppressAutomaticAttack(pawn)) return true; __result = null; return false; } }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.TryStartAttack))]
    internal static class ShadowCloneUndraftedRangedAttackPatch
    { private static bool Prefix(Pawn __instance, ref bool __result) { if (!ShadowCloneCombatUtility.SuppressAutomaticAttack(__instance)) return true; __result = false; return false; } }

    [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryMeleeAttack))]
    internal static class ShadowCloneUndraftedMeleeAttackPatch
    { private static bool Prefix(Pawn ___pawn, ref bool __result) { if (!ShadowCloneCombatUtility.SuppressAutomaticAttack(___pawn)) return true; __result = false; return false; } }
}
