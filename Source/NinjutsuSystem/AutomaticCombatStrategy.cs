using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class AutomaticCombatStrategy
    {
        public static AutomaticCombatStyle Style(Pawn pawn)
        {
            var plan = CloneTacticsPolicy.Plan(pawn);
            bool clone = CloneTacticsPolicy.IsClone(pawn);
            return AutomaticCombatRules.Effective(clone ? plan.cloneStyle : plan.pawnStyle,
                clone && plan.tactic == CloneBattleTactic.Melee);
        }

        public static AutomaticAttackKind Kind(string id)
        {
            var wood=Mokuton.Art(id);if(wood!=null&&!wood.lifeArt&&wood.art!=WoodArt.DomeWall&&wood.art!=WoodArt.MaskShield&&wood.art!=WoodArt.Clone)return AutomaticAttackKind.Ranged;
            if (ShadowCloneMeleeTactics.BuffFor(id) != null) return AutomaticAttackKind.Enhancement;
            if (TaijutsuUtility.IsSkill(id)) return AutomaticAttackKind.Taijutsu;
            if (id == "NS_Chidori" || id == "NS_Raikiri") return AutomaticAttackKind.Thrust;
            return ShadowCloneCombatUtility.IsAttackAbility(id) ? AutomaticAttackKind.Ranged : AutomaticAttackKind.Other;
        }

        public static int Priority(Pawn pawn, string id) => CloneTacticsPolicy.Plan(pawn).Priority(id, !CloneTacticsPolicy.IsClone(pawn));
        public static bool Allows(Pawn pawn, string id) => Priority(pawn, id) != 0 && AutomaticCombatRules.Allows(Style(pawn), Kind(id));
        public static bool AllowsAt(Pawn pawn, string id, Pawn enemy) => enemy != null &&
            Allows(pawn, id) && AutomaticCombatRules.AllowsAt(Style(pawn), Kind(id), pawn.Position.DistanceTo(enemy.Position));

        public static bool AutomaticReady(Pawn pawn)
        {
            if (pawn == null || pawn.Faction != Faction.OfPlayer || pawn.Spawned != true || !pawn.Drafted || pawn.Dead || pawn.Downed || !DraftedAutoCasting.Enabled(pawn)) return false;
            Pawn source = CloneTacticsPolicy.Source(pawn);
            return source == null || source.Spawned && !source.Dead && source.Map == pawn.Map;
        }

        public static bool ReadyForDecision(Pawn pawn)
        {
            if (!AutomaticReady(pawn) || pawn.jobs == null || pawn.InMentalState || pawn.stances.FullBodyBusy ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).Busy(pawn) ||
                pawn.stances.stunner.Stunned || FiveElementUtility.Restrained(pawn) || pawn.jobs.jobQueue.Count > 0 ||
                NinjutsuCastFeedback.TryGet(pawn, out _, out _) || (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(pawn.Map)).Busy(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).Busy(pawn)) return false;
            Job job = pawn.CurJob;
            if (job == null) return true;
            if (job.playerForced || ShadowCloneCombatUtility.IsAutomaticJob(job)) return false;
            return job.def == JobDefOf.Wait_Combat || job.def == JobDefOf.Wait || job.def.isIdle;
        }

        internal static float AvailableRange(Pawn pawn, Pawn enemy)
        {
            float range = 0f;
            Verb weapon = pawn.TryGetAttackVerb(enemy, false, false);
            if (weapon != null && !weapon.IsMeleeAttack) range = weapon.EffectiveRange;
            foreach (Ability ability in pawn.abilities?.AllAbilitiesForReading ?? new List<Ability>())
                if (Kind(ability.def.defName) == AutomaticAttackKind.Ranged && CloneTacticsPolicy.Allows(pawn, ability) &&
                    ShadowCloneCombatUtility.AttackReady(ability)) range = Mathf.Max(range, ShadowCloneCombatUtility.AttackRange(ability));
            return range;
        }

        internal static bool WantsMelee(Pawn pawn, Pawn enemy) => Style(pawn) == AutomaticCombatStyle.Melee ||
            Style(pawn) == AutomaticCombatStyle.Balanced && AvailableRange(pawn, enemy) <= 3f;

        /// <summary>Tactical threat score for prioritizing dangerous, casting, or low-HP targets.</summary>
        public static float ThreatScore(Pawn actor, Pawn enemy)
        {
            if (actor == null || enemy == null) return 0f;
            float dist = actor.Position.DistanceTo(enemy.Position);
            float score = Mathf.Max(0f, 55f - dist * 1.15f);
            // Active enemy ability casters / ninjas are high-priority interrupts.
            if (enemy.CurJob?.ability != null) score += 28f;
            else if (enemy.abilities?.AllAbilitiesForReading?.Any(a => a?.def?.defName != null && (a.def.defName.StartsWith("NS_") || a.def.defName.StartsWith("SC_"))) == true)
                score += 12f;
            // Enemies actively targeting this actor or the clone's source pose immediate danger.
            Pawn source = CloneTacticsPolicy.Source(actor);
            Thing enemyTarget = enemy.CurJob?.targetA.Thing ?? enemy.mindState?.enemyTarget;
            if (enemyTarget == actor || (source != null && enemyTarget == source)) score += 16f;
            else if (enemyTarget is Pawn ally && ally.Faction == actor.Faction) score += 6f;
            // High-DPS weapons / explosives / mechanoids.
            ThingWithComps weapon = enemy.equipment?.Primary;
            if (weapon?.def?.IsRangedWeapon == true)
            {
                score += 10f;
                var verb = weapon.def.Verbs?.FirstOrDefault();
                if (verb?.defaultProjectile?.projectile?.explosionRadius > 0.5f) score += 16f;
            }
            if (enemy.RaceProps?.IsMechanoid == true) score += 10f;
            // Low-HP finisher bonus so AI eliminates wounded enemies cleanly instead of spreading chip damage.
            float hp = enemy.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
            if (hp < 0.45f) score += (0.45f - hp) * 32f;
            // Immediate melee threat proximity spike.
            if (dist <= 4.5f) score += (5f - dist) * 5f;
            return score;
        }

        private static float ChakraRatio(Pawn pawn)
        {
            var pool = ChakraUtility.PaymentComp(pawn);
            if (pool == null || pool.Maximum <= 0.01f) return 1f;
            return Mathf.Clamp01(pool.chakra / pool.Maximum);
        }

        private static bool TryDefensiveOrSupport(Pawn pawn, ShadowCloneCombatState state, List<Pawn> enemies, int now)
        {
            if (pawn?.abilities == null || enemies == null || enemies.Count == 0) return false;
            if (!AutomaticCombatRules.CastReady(now, state.lastAutomaticCastTick, false)) return false;
            float hp = pawn.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
            float chakraPct = ChakraRatio(pawn);
            Pawn nearest = enemies.OrderBy(e => pawn.Position.DistanceToSquared(e.Position)).FirstOrDefault();
            float nearestDist = nearest == null ? 999f : pawn.Position.DistanceTo(nearest.Position);

            // 1. Emergency Mystical Palm healing for wounded self or adjacent non-clone ally when not in contact melee.
            if (nearestDist > 3.5f && chakraPct >= 0.15f)
            {
                Ability heal = pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail("NS_MysticalPalm"));
                if (heal != null && ShadowCloneCombatUtility.AttackReady(heal) && Allows(pawn, heal.def.defName))
                {
                    Pawn patient = null;
                    if (hp < 0.70f || (pawn.health?.hediffSet?.BleedRateTotal ?? 0f) > 0.15f)
                        patient = pawn;
                    else
                    {
                        patient = pawn.Map.mapPawns.AllPawnsSpawned
                            .Where(p => p != pawn && p.Faction == pawn.Faction && !p.Dead && !CloneTacticsPolicy.IsClone(p) &&
                                pawn.Position.DistanceTo(p.Position) <= 3f &&
                                ((p.health?.summaryHealth?.SummaryHealthPercent ?? 1f) < 0.65f || (p.health?.hediffSet?.BleedRateTotal ?? 0f) > 0.25f))
                            .OrderBy(p => p.health?.summaryHealth?.SummaryHealthPercent ?? 1f)
                            .FirstOrDefault();
                    }
                    if (patient != null)
                    {
                        var healAim = new LocalTargetInfo(patient);
                        if (heal.CanApplyOn(healAim) && heal.verb.ValidateTarget(healAim, false) && heal.verb.CanHitTarget(healAim) &&
                            heal.ConfirmationDialog(healAim, () => { }) == null &&
                            Queue(pawn, state, heal, healAim, nearest, now))
                            return true;
                    }
                }
            }

            // 2. Smart combat buff activation (Lightning Chakra Mode / Sage Mode) when healthy chakra & facing real threats.
            int nearbyEnemies = enemies.Count(e => pawn.Position.DistanceTo(e.Position) <= 26f);
            bool heavyThreat = nearbyEnemies >= 2 || enemies.Any(e => pawn.Position.DistanceTo(e.Position) <= 22f &&
                (e.RaceProps?.IsMechanoid == true || e.CurJob?.ability != null));
            if (heavyThreat && chakraPct >= 0.55f)
            {
                foreach (var pair in new[] { ("NS_LightningChakraMode", "NS_LightningChakraModeActive"), ("NS_SageMode", "NS_SageModeActive") })
                {
                    if (pawn.health.hediffSet.hediffs.Any(h => h.def.defName == pair.Item2)) continue;
                    Ability buff = pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(pair.Item1));
                    if (buff == null || !ShadowCloneCombatUtility.AttackReady(buff) || !Allows(pawn, pair.Item1)) continue;
                    var selfAim = new LocalTargetInfo(pawn);
                    if (buff.CanApplyOn(selfAim) && buff.verb.ValidateTarget(selfAim, false) &&
                        buff.ConfirmationDialog(selfAim, () => { }) == null &&
                        Queue(pawn, state, buff, selfAim, nearest, now))
                        return true;
                }
            }

            // 3. Emergency defensive barrier when wounded or targeted by multiple ranged foes.
            int rangedPress = enemies.Count(e => pawn.Position.DistanceTo(e.Position) <= 24f &&
                e.equipment?.Primary?.def?.IsRangedWeapon == true &&
                GenSight.LineOfSight(e.Position, pawn.Position, pawn.Map));
            if ((hp < 0.72f || rangedPress >= 2) && nearestDist > 4f && chakraPct >= 0.30f)
            {
                Pawn rangedThreat = enemies.FirstOrDefault(e => e.equipment?.Primary?.def?.IsRangedWeapon == true &&
                    pawn.Position.DistanceTo(e.Position) <= 24f && GenSight.LineOfSight(e.Position, pawn.Position, pawn.Map)) ?? nearest;
                if (rangedThreat != null)
                {
                    Vector3 dir = (rangedThreat.Position - pawn.Position).ToVector3().Yto0().normalized;
                    IntVec3 shieldCell = (pawn.Position.ToVector3() + dir * 2.2f).ToIntVec3();
                    if (shieldCell.InBounds(pawn.Map) && shieldCell.Standable(pawn.Map) && shieldCell.GetFirstPawn(pawn.Map) == null)
                    {
                        foreach (string wallId in new[] { "NS_WoodDomeWall", "NS_WaterWall", "NS_EarthWall" })
                        {
                            Ability wall = pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(wallId));
                            if (wall == null || !ShadowCloneCombatUtility.AttackReady(wall) || !Allows(pawn, wallId)) continue;
                            var wallAim = new LocalTargetInfo(shieldCell);
                            if (wall.CanApplyOn(wallAim) && wall.verb.ValidateTarget(wallAim, false) && wall.verb.CanHitTarget(wallAim) &&
                                wall.ConfirmationDialog(wallAim, () => { }) == null &&
                                Queue(pawn, state, wall, wallAim, rangedThreat, now))
                                return true;
                        }
                    }
                }
            }

            return false;
        }

        public static void Tick(Pawn pawn)
        {
            if (!ReadyForDecision(pawn)) return;
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(pawn.Map)).StateFor(pawn);
            int now = Find.TickManager.TicksGame;
            if (now < state.nextDecisionTick) return;
            state.nextDecisionTick = now + 45;
            state.pendingAutomaticAbility = null;
            if(state.pendingTeleportCell.IsValid&&ShadowCloneMovement.TryFinishPending(pawn,state))return;
            if ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_CloneTeamBattle>(pawn.Map)).Waiting(pawn) || CloneTacticsPolicy.ReturnToGuard(pawn)) return;
            var enemies = CloneTacticsPolicy.IsClone(pawn)
                ? ShadowCloneTargetCoordinator.Preferred(pawn, pawn.Map.mapPawns.AllPawnsSpawned)
                : CloneTacticsPolicy.Preferred(pawn, pawn.Map.mapPawns.AllPawnsSpawned);
            enemies = enemies.Where(e => pawn.Position.DistanceTo(e.Position) <= 60f).ToList();
            Pawn enemy = enemies.FirstOrDefault();
            if (enemy == null) return;
            ShadowCloneTargetCoordinator.Assign(pawn, enemy);
            AutomaticCombatStyle style = Style(pawn);
            float distance = pawn.Position.DistanceTo(enemy.Position);
            if (TryDefensiveOrSupport(pawn, state, enemies, now)) return;
            if (FlyingRaijinCombo.TryAutomatic(pawn,enemy,state,now)) return;
            if(AutomaticCombatRules.CastReady(now,state.lastAutomaticCastTick,false)&&WoodTactics.TryChoose(pawn,enemies,out var wood,out var woodAim)&&Queue(pawn,state,wood,woodAim,enemy,now))return;
            bool followup = TaijutsuUtility.Get(pawn)?.meleeAttacksRemaining > 0 || pawn.health.hediffSet.hediffs.Any(h => !h.ShouldRemove && ShadowCloneMeleeTactics.IsEnhancement(h.def.defName));
            bool melee = WantsMelee(pawn, enemy) || style == AutomaticCombatStyle.Balanced && followup && distance <= 10f;

            // A melee strategy commits before formation, squad volleys or ranged selection.
            if (melee)
            {
                if (TryMeleeAction(pawn, state, enemy, now)) return;
                TryMove(pawn, state, enemy, true);
                return;
            }
            // Retreat comes before casting for ranged tactics; a blocked escape falls back to contact melee.
            if (TryMove(pawn, state, enemy)) return;
            if (distance <= 3f)
            {
                TryMeleeAction(pawn, state, enemy, now);
                return;
            }
            if (CloneTacticsPolicy.IsClone(pawn) && state.pendingTeleportCell.IsValid && ShadowCloneMovement.TryMove(pawn, state)) return;
            if (CloneTacticsPolicy.IsClone(pawn) && style == AutomaticCombatStyle.Balanced && CloneTeamPolicy.TryPosition(pawn)) return;
            if (AutomaticCombatRules.CastReady(now, state.lastAutomaticCastTick, false))
            {
                if (CloneTacticsPolicy.IsClone(pawn) && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_CloneTeamBattle>(pawn.Map)).TryVolley(pawn)) return;
                if (ShadowCloneTactics.TryChoose(pawn, enemies, out Ability attack, out LocalTargetInfo aim) &&
                    Queue(pawn, state, attack, aim, enemy, now)) return;
            }
            // Weapon attacks fill spell cooldowns instead of continually casting jutsu.
            if (ShadowCloneCombatUtility.TryFallback(pawn, enemy)) return;
            if (style == AutomaticCombatStyle.Balanced && CloneTacticsPolicy.IsClone(pawn)) CloneCombatMovement.TryMove(pawn);
        }

        internal static bool Queue(Pawn pawn, ShadowCloneCombatState state, Ability ability, LocalTargetInfo aim, Pawn enemy, int now)
        {
            if (!ShadowCloneCombatUtility.QueueAutomaticAbility(pawn, ability, aim)) return false;
            state.lastAbility = ability.def.defName;
            state.pendingAutomaticAbility = ability.def.defName;
            state.lastAutomaticCastTick = now;
            state.castsSinceMove++;
            ShadowCloneAreaCoordinator.Queued(pawn, ability.def.defName);
            ShadowCloneTargetCoordinator.Assign(pawn, aim.Pawn != pawn ? aim.Pawn ?? enemy : enemy);
            state.recentNatures.Add((int)NatureUtility.NatureOf(ability.def.defName));
            if (state.recentNatures.Count > 20) state.recentNatures.RemoveAt(0);
            return true;
        }

        internal static bool TryMeleeAction(Pawn pawn, ShadowCloneCombatState state, Pawn enemy, int now)
        {
            float distance = pawn.Position.DistanceTo(enemy.Position);
            if(ShadowCloneMovement.TryMeleeApproach(pawn,enemy))return true;
            if (!pawn.CanReach(enemy, PathEndMode.Touch, Danger.Deadly)) return false;
            bool enhanced = pawn.health.hediffSet.hediffs.Any(h => !h.ShouldRemove && ShadowCloneMeleeTactics.IsEnhancement(h.def.defName));
            var body = TaijutsuUtility.Get(pawn);
            bool followup = enhanced || body?.meleeAttacksRemaining > 0;
            if (AutomaticCombatRules.CastReady(now, state.lastAutomaticCastTick, followup))
            {
                var abilities = (pawn.abilities?.AllAbilitiesForReading ?? new List<Ability>())
                    .Where(a => (Kind(a.def.defName) == AutomaticAttackKind.Enhancement || Kind(a.def.defName) == AutomaticAttackKind.Taijutsu ||
                        Kind(a.def.defName) == AutomaticAttackKind.Thrust) && AllowsAt(pawn, a.def.defName, enemy) &&
                        CloneTacticsPolicy.Allows(pawn, a) && ShadowCloneCombatUtility.AttackReady(a))
                    .OrderByDescending(a => Priority(pawn, a.def.defName))
                    .ThenBy(a => Kind(a.def.defName) == AutomaticAttackKind.Enhancement ? 0 : 1)
                    .ThenBy(a => ShadowCloneTactics.AffinityRank(pawn, a)).ThenBy(a => MasteryUtility.ActualCost(pawn, a.def.defName));
                foreach (Ability ability in abilities)
                {
                    LocalTargetInfo aim;
                    if (Kind(ability.def.defName) == AutomaticAttackKind.Enhancement)
                    {
                        aim = new LocalTargetInfo(pawn);
                        if (!ability.CanApplyOn(aim) || !ability.verb.ValidateTarget(aim, false) ||
                            ability.EffectComps?.Any(c => !c.Valid(aim, false) || !c.AICanTargetNow(aim)) == true ||
                            ability.ConfirmationDialog(aim, () => { }) != null) continue;
                    }
                    else if (!ShadowCloneCombatUtility.CanAim(pawn, enemy, ability, out aim)) continue;
                    if (Queue(pawn, state, ability, aim, enemy, now)) return true;
                }
            }
            if (distance > 40f) return false;
            var job = JobMaker.MakeJob(JobDefOf.AttackMelee, enemy);
            job.maxNumMeleeAttacks = 1; job.expiryInterval = 900; job.checkOverrideOnExpire = true;
            job.dutyTag = ShadowCloneCombatUtility.AutomaticJobTag;
            pawn.jobs.StartJob(job, JobCondition.InterruptForced);
            return true;
        }

        internal static bool TryMove(Pawn pawn, ShadowCloneCombatState state, Pawn enemy, bool force = false)
        {
            int now = Find.TickManager.TicksGame;
            if (now < state.nextMoveTick || pawn.CurJob?.playerForced == true || pawn.jobs.jobQueue.Count > 0 ||
                pawn.stances.FullBodyBusy || NinjutsuCastFeedback.TryGet(pawn, out _, out _)) return false;
            AutomaticCombatStyle style = Style(pawn);
            bool melee = WantsMelee(pawn, enemy);
            float range = AvailableRange(pawn, enemy);
            if (!melee && range <= 3f) return false;
            var plan = CloneTacticsPolicy.Plan(pawn);
            float desired = melee ? 1.5f : AutomaticCombatRules.DesiredRange(range, CloneTacticsPolicy.IsClone(pawn) ? plan.cloneRange : plan.pawnRange);
            float distance = pawn.Position.DistanceTo(enemy.Position);
            float hp = pawn.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
            bool injuredRetreat = !melee && hp < 0.50f && distance < Mathf.Max(6f, desired * 0.85f);
            bool retreat = !melee && (AutomaticCombatRules.Retreat(style, distance, desired) || injuredRetreat);
            bool blocked = !GenSight.LineOfSight(pawn.Position, enemy.Position, pawn.Map);
            bool approach = distance > range * .9f;
            bool flank = style == AutomaticCombatStyle.Skirmish && state.castsSinceMove >= 2;
            bool danger = CloneCombatMovement.DangerAt(pawn, pawn.Position) >= 12f;
            if (!force && !retreat && !approach && !blocked && !flank && !danger) return false;
            Vector3 bearing = (pawn.Position - enemy.Position).ToVector3().normalized;
            if (bearing.sqrMagnitude < .1f) bearing = Vector3.back;
            if (flank) bearing = Quaternion.AngleAxis(state.repositionDue ? 30f : -30f, Vector3.up) * bearing;
            Vector3 goal = enemy.Position.ToVector3() + bearing * desired;
            var cells = GenRadial.RadialCellsAround(pawn.Position, 12f, false)
                .Concat(GenRadial.RadialCellsAround(goal.ToIntVec3(), 4f, true)).Distinct();
            IntVec3 best = IntVec3.Invalid; float bestScore = float.MinValue;
            foreach (IntVec3 cell in cells)
            {
                if (!cell.InBounds(pawn.Map) || !WaterCloneUtility.Standable(pawn,cell) || cell.GetFirstPawn(pawn.Map) != null ||
                    cell.GetThingList(pawn.Map).Any(t => t is Fire) || !pawn.CanReach(cell, PathEndMode.OnCell, Danger.None)) continue;
                float d = cell.DistanceTo(enemy.Position);
                if (retreat && d <= distance + 2f || !melee && d <= 3f) continue;
                float value = -Vector3.Distance(cell.ToVector3(), goal) * 2f - cell.DistanceTo(pawn.Position) * .25f -
                    CloneCombatMovement.DangerAt(pawn, cell) * 4f;
                if (GenSight.LineOfSight(cell, enemy.Position, pawn.Map)) value += 8f;
                if (!melee && d > range * .9f) value -= 20f;
                if (!melee)
                {
                    // Prefer adjacent tactical cover when fighting at range.
                    for (int dirIdx = 0; dirIdx < 4; dirIdx++)
                    {
                        IntVec3 adj = cell + GenAdj.CardinalDirections[dirIdx];
                        if (adj.InBounds(pawn.Map) && adj.GetCover(pawn.Map) is Thing cov && cov.def.fillPercent >= 0.4f)
                        { value += 4.5f; break; }
                    }
                }
                if (CloneTacticsPolicy.IsClone(pawn))
                {
                    float separation = pawn.Map.mapPawns.AllPawnsSpawned.Where(p => p != pawn && CloneTacticsPolicy.Source(p) == CloneTacticsPolicy.Source(pawn))
                        .Select(p => p.Position.DistanceTo(cell)).DefaultIfEmpty(8f).Min();
                    value += Mathf.Min(6f, separation);
                }
                if (value > bestScore) { bestScore = value; best = cell; }
            }
            if (!best.IsValid || best.DistanceTo(pawn.Position) < 2f) return false;
            if(ShadowCloneMovement.TryPreferredTeleport(pawn,best,danger||blocked||flank))return true;
            var job = JobMaker.MakeJob(JobDefOf.Goto, best);
            job.dutyTag = ShadowCloneCombatUtility.AutomaticJobTag; job.expiryInterval = 360; job.checkOverrideOnExpire = true;
            pawn.jobs.StartJob(job, JobCondition.InterruptForced);
            state.nextMoveTick = now + 120; state.castsSinceMove = 0; state.repositionDue = !state.repositionDue;
            state.initialSpreadDone = true;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_CloneMobility>(pawn.Map)).Record(pawn, enemy);
            return true;
        }

        public static void Changed(Pawn source,bool? forClones=null)
        {
            if (source?.Map == null) return;
            if(forClones!=false)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_CloneTeamBattle>(source.Map)).CancelFor(source);
            foreach (Pawn pawn in source.Map.mapPawns.AllPawnsSpawned.Where(p => (p == source || CloneTacticsPolicy.Source(p) == source) && (!forClones.HasValue || CloneTacticsPolicy.IsClone(p) == forClones.Value)))
            {
                var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(source.Map)).StateFor(pawn);
                ShadowCloneCombatUtility.CancelAutomaticCharge(pawn, state);
                pawn.jobs?.jobQueue.RemoveAll(pawn, ShadowCloneCombatUtility.IsAutomaticJob);
                if (ShadowCloneCombatUtility.IsAutomaticJob(pawn.CurJob)) pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, true);
                state.nextDecisionTick = state.nextMoveTick = 0;
                state.castsSinceMove = 0;
            }
        }

        internal static void Monitor(Pawn pawn)
        {
            if (!AutomaticReady(pawn) || pawn.InMentalState || pawn.stances.FullBodyBusy || pawn.stances.stunner.Stunned ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).Busy(pawn) ||
                FiveElementUtility.Restrained(pawn) || pawn.jobs.jobQueue.Count > 0 || pawn.CurJob?.ability != null ||
                NinjutsuCastFeedback.TryGet(pawn, out _, out _) || !ShadowCloneCombatUtility.IsAutomaticJob(pawn.CurJob)) return;
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(pawn.Map)).StateFor(pawn);
            Pawn enemy = pawn.CurJob.targetA.Pawn ?? state.assignedTarget;
            if (!ShadowCloneCombatUtility.ValidEnemy(pawn, enemy)) return;
            if(pawn.CurJob.def==JobDefOf.AttackMelee)
            {ShadowCloneMovement.TryMeleeApproach(pawn,enemy);return;}
            if(pawn.CurJob.def==JobDefOf.Goto&&ShadowCloneMovement.TryPreferredTeleport(pawn,pawn.CurJob.targetA.Cell,
                CloneCombatMovement.DangerAt(pawn,pawn.Position)>=12f))return;
            if (Style(pawn) != AutomaticCombatStyle.Balanced && Style(pawn) != AutomaticCombatStyle.Melee)
                TryMove(pawn, state, enemy);
        }
    }
}
