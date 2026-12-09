using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    /// <summary>六道傀儡的接敌节点，也负责在长工作途中周期性检查敌情。</summary>
    public sealed class PuppetSixCombat240 : JobGiver_AIFightEnemy
    {
        private const int ScanInterval = 45;
        private static readonly string[] autoArts =
        {
            "SC_ShriRaTensei", "NS_EarthBullet", "NS_WaterBullet", "NS_WindBlades",
            "NS_LightningPulse", "NS_FlameBullet"
        };

        protected override bool DisableAbilityVerbs => true;

        private static bool AttackMode(Pawn pawn) => pawn.playerSettings?.hostilityResponse == HostilityResponseMode.Attack;

        internal static void Tick(Pawn pawn)
        {
            if (!pawn.IsHashIntervalTick(ScanInterval) || pawn.Drafted || !PuppetBehaviour228.CanAutomate(pawn) ||
                FinishingHandSigns(pawn)) return;
            var profile = Puppets227.Profile(pawn);
            var current = pawn.CurJob;
            if (current?.playerForced == true || pawn.jobs.jobQueue.Count != 0) return;

            Thing target = FindThreat(pawn, profile);
            if (current?.jobGiver is PuppetSixCombat240 combat)
            {
                if (target == null)
                    pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
                else if (current.ability == null && TryCast(pawn, target) is Job cast)
                    combat.StartCombatJob(pawn, cast);
                else if ((current.def == JobDefOf.AttackMelee && current.targetA.Thing != target) ||
                    (current.def == JobDefOf.Wait_Combat && pawn.TryGetAttackVerb(target)?.CanHitTarget(target) != true))
                    combat.StartCombatJob(pawn, combat.BuildCombatJob(pawn, target));
                return;
            }

            if (target != null && current?.ability == null && CombatNode(pawn.thinker.MainThinkTree) is PuppetSixCombat240 node)
                node.StartCombatJob(pawn, node.BuildCombatJob(pawn, target));
        }

        protected override Job TryGiveJob(Pawn pawn)
        {
            if (pawn.Drafted || !PuppetBehaviour228.CanAutomate(pawn)) return null;
            // 五行术的结印在原版施放工作结束后继续，由地图组件推进。
            if (FinishingHandSigns(pawn)) return JobMaker.MakeJob(JobDefOf.Wait_Combat, 30);
            Thing target = FindThreat(pawn, Puppets227.Profile(pawn));
            return target == null ? null : BuildCombatJob(pawn, target);
        }

        private static bool FinishingHandSigns(Pawn pawn) =>
            NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(pawn.Map)?.Busy(pawn) == true;

        private static PuppetSixCombat240 CombatNode(ThinkTreeDef tree)
        {
            foreach (ThinkNode node in tree.thinkRoot.subNodes)
                if (node is PuppetSixCombat240 combat) return combat;
            return null;
        }

        private void StartCombatJob(Pawn pawn, Job job)
        {
            if (job == null) return;
            pawn.jobs.StartJob(job, JobCondition.InterruptForced, this, thinkTree: pawn.thinker.MainThinkTree);
        }

        private static Thing FindThreat(Pawn pawn, HediffComp_Puppet227 profile)
        {
            if (!AttackMode(pawn))
                return pawn.mindState.enemyTarget = null;

            Thing target = pawn.mindState.enemyTarget;
            if (!IsThreat(pawn, target)) target = null;
            int now = Find.TickManager.TicksGame;
            if (now >= profile.nextSixTargetSearch)
            {
                profile.nextSixTargetSearch = now + ScanInterval;
                // 不要求先看见敌人，沿用原版对迷雾、敌对状态和可达性的判断。
                const TargetScanFlags flags = TargetScanFlags.NeedThreat | TargetScanFlags.NeedAutoTargetable |
                    TargetScanFlags.NeedReachableIfCantHitFromMyPos;
                if (target == null || !pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly))
                    target = pawn.Map.attackTargetsCache.GetPotentialTargetsFor(pawn).Count == 0 ? null :
                        AttackTargetFinder.BestAttackTarget(pawn, flags, t => IsThreat(pawn, t), maxDist: 9999f)?.Thing;
            }
            return pawn.mindState.enemyTarget = target;
        }

        private static bool IsThreat(Pawn pawn, Thing target) => target?.Spawned == true && target.Map == pawn.Map &&
            target.HostileTo(pawn) && !ShadowCloneNinjutsuSafety.Protects(pawn, target) &&
            target is IAttackTarget attackTarget && !attackTarget.ThreatDisabled(pawn) &&
            (!(target is Pawn enemy) || (!enemy.Downed && !enemy.Dead && !enemy.IsPsychologicallyInvisible()));

        private Job BuildCombatJob(Pawn pawn, Thing target)
        {
            Job job = TryCast(pawn, target) ?? base.TryGiveJob(pawn);
            // 如果远程武器找不到射击位但能走到敌人身边，继续追击。
            if (job == null && pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly))
                job = MeleeAttackJob(pawn, target);
            return job;
        }

        // 使用同一次索敌的结果，避免原版战斗节点再次搜索并用视线条件丢掉远处目标。
        protected override void UpdateEnemyTarget(Pawn pawn) { }

        protected override bool TryFindShootingPosition(Pawn pawn, out IntVec3 dest, Verb verbToUse = null)
        {
            var target = pawn.mindState.enemyTarget;
            Verb verb = verbToUse ?? pawn.TryGetAttackVerb(target);
            dest = IntVec3.Invalid;
            return verb != null && CastPositionFinder.TryFindCastPosition(new CastPositionRequest
            {
                caster = pawn,
                target = target,
                verb = verb,
                maxRangeFromTarget = verb.verbProps.range
            }, out dest);
        }

        private static Job TryCast(Pawn pawn, Thing enemy)
        {
            if (pawn.abilities == null || pawn.Position.DistanceToSquared(enemy.Position) > 50 * 50 ||
                !GenSight.LineOfSight(pawn.Position, enemy.Position, pawn.Map, true)) return null;
            foreach (string name in autoArts)
            {
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(name);
                Ability ability = def == null ? null : pawn.abilities.GetAbility(def);
                if (ability == null || !ability.CanCast || !ability.CanQueueCast ||
                    !DraftedAutoCasting.Allows(pawn, name)) continue;
                if (ability.GizmoDisabled(out string reason) && !EnemyBattleAI161.BlockedOnlyByUndraftedGizmo(ability, reason))
                    continue;

                LocalTargetInfo aim = name == "SC_ShriRaTensei" ? new LocalTargetInfo(enemy.Position) : new LocalTargetInfo(enemy);
                if (!ability.verb.ValidateTarget(aim, false))
                {
                    if (!ability.verb.targetParams.canTargetLocations) continue;
                    aim = enemy.Position;
                    if (!ability.verb.ValidateTarget(aim, false)) continue;
                }
                if (!ability.verb.CanHitTarget(aim) ||
                    !ability.CanApplyOn(aim) || ability.ConfirmationDialog(aim, () => { }) != null) continue;
                if (ability.EffectComps?.Exists(comp => !comp.Valid(aim, false) || !comp.AICanTargetNow(aim)) == true)
                    continue;
                return ability.GetJob(aim, aim);
            }
            return null;
        }
    }

    /// <summary>调用原版工作扫描、优先级和预留规则。时间表不参与六道傀儡的工作选择。</summary>
    public sealed class JobGiver_PuppetSixWork240 : JobGiver_Work
    {
        public override ThinkResult TryIssueJobPackage(Pawn pawn, JobIssueParams jobParams)
        {
            if (pawn.Drafted || pawn.workSettings == null || !PuppetBehaviour228.CanAutomate(pawn))
                return ThinkResult.NoJob;
            pawn.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
            return base.TryIssueJobPackage(pawn, jobParams);
        }
    }
}
