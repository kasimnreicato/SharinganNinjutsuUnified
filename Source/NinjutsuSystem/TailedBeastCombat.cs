using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace NinjutsuSystem
{
    public sealed class CompProperties_TailedBeastCombat : CompProperties
    { public CompProperties_TailedBeastCombat() { compClass = typeof(CompTailedBeastCombat); } }

    public sealed class CompTailedBeastCombat : ThingComp
    {
        public const float Range = 38f, RoarRadius = 10f;
        public const int ShotCooldown = 240, RoarCooldown = 900, ChargeTicks = 45;
        private const int BombChargeTicks = 180;
        private const int BombCooldown = 1800;
        private const int InterruptedBombCooldown = 240;
        private int nextShot, nextRoar, fireAt = -1, roarUntil = -1;
        private Thing pendingTarget;
        private int bombFireAt = -1, nextBomb;
        private IntVec3 bombAim = IntVec3.Invalid;
        private Thing bombTarget;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref nextShot, "beastNextAirShot");
            Scribe_Values.Look(ref nextRoar, "beastNextRoar");
            Scribe_Values.Look(ref fireAt, "beastAirFireAt", -1);
            Scribe_Values.Look(ref roarUntil, "beastRoarUntil", -1);
            Scribe_References.Look(ref pendingTarget, "beastAirTarget");
            Scribe_Values.Look(ref bombFireAt, "wildBeastBombFireAt", -1);
            Scribe_Values.Look(ref nextBomb, "wildBeastNextBomb");
            Scribe_Values.Look(ref bombAim, "wildBeastBombAim", IntVec3.Invalid);
            Scribe_References.Look(ref bombTarget, "wildBeastBombTarget");
        }

        public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
        {
            if (parent is Pawn pawn && bombFireAt >= 0)
                FinishBomb(pawn, map, Find.TickManager?.TicksGame ?? 0, interrupted: true);
            pendingTarget = null;
            fireAt = -1;
            base.PostDeSpawn(map, mode);
        }
        public static bool CanAct(Pawn pawn) => pawn?.Spawned == true && !pawn.Dead && !pawn.Downed &&
            pawn.Awake() && pawn.stances?.stunner?.Stunned != true&&!WoodAdvanced.Suppressed(pawn)&&!WoodBindings.BlocksAttack(pawn);
        private static bool IsEnemy(Pawn beast, Thing target, bool controlled, bool rampaging)
        {
            if (target == null || target == beast || !target.Spawned || target.Map != beast.Map ||
                target.Destroyed || (target is Pawn p && (p.Dead || p.Downed || TailedBeasts.IsUnique(p)))) return false;
            if (controlled && target.Faction == beast.Faction) return false;
            if (target.HostileTo(beast)) return true;
            // A rampaging wild beast attacks living creatures. A controlled beast
            // can also follow an explicit attack order against a neutral target.
            if (!controlled && rampaging && target is Pawn) return true;
            return controlled && (beast.CurJobDef == JobDefOf.AttackMelee || beast.CurJobDef == JobDefOf.AttackStatic) &&
                beast.CurJob.targetA.Thing == target;
        }
        private static bool Visible(Pawn pawn, Thing target, float range) => target != null &&
            pawn.Position.InHorDistOf(target.Position, range) && GenSight.LineOfSight(pawn.Position, target.Position, pawn.Map);
        private Thing FindEnemy(Pawn pawn, bool controlled, bool rampaging)
        {
            Thing ordered = pawn.CurJob?.targetA.Thing;
            if (IsEnemy(pawn, ordered, controlled, rampaging) && Visible(pawn, ordered, Range)) return ordered;
            Thing current = pawn.mindState?.enemyTarget;
            if (IsEnemy(pawn, current, controlled, rampaging) && Visible(pawn, current, Range)) return current;
            return pawn.Map.mapPawns.AllPawnsSpawned.Where(p => IsEnemy(pawn,p,controlled,rampaging) && Visible(pawn,p,Range))
                .OrderBy(p => p.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
        }
        public override void CompTick()
        {
            if (!(parent is Pawn pawn)) return;
            int now = Find.TickManager.TicksGame;
            if (!CanAct(pawn))
            {
                pendingTarget = null;
                fireAt = -1;
                if (bombFireAt >= 0) FinishBomb(pawn, pawn.Map, now, interrupted: true);
                return;
            }
            bool controlled = TailedBeastGameplay.Control(pawn) != null;
            bool rampaging = pawn.MentalStateDef == MentalStateDefOf.ManhunterPermanent || pawn.MentalStateDef == MentalStateDefOf.Manhunter;
            if (roarUntil > now && pawn.IsHashIntervalTick(6))
                WindFlowVisual.PressureBall(pawn.DrawPos, Vector3.forward, pawn.Map,
                    Mathf.Lerp(1f,RoarRadius,1f-(roarUntil-now)/36f));
            if (bombFireAt >= 0)
            {
                TickBomb(pawn, controlled, rampaging, now);
                return;
            }
            if (fireAt >= 0)
            {
                if (!IsEnemy(pawn,pendingTarget,controlled,rampaging) || !Visible(pawn,pendingTarget,Range))
                { pendingTarget = null; fireAt = -1; return; }
                Vector3 direction = (pendingTarget.DrawPos-pawn.DrawPos).Yto0().normalized;
                if (pawn.IsHashIntervalTick(9))
                    WindFlowVisual.PressureBall(pawn.DrawPos+direction*1.3f,direction,pawn.Map,.7f);
                if (now < fireAt) return;
                ThingDef def = DefDatabase<ThingDef>.GetNamed("NS_TailedBeastAirBullet");
                Projectile projectile = (Projectile)GenSpawn.Spawn(def,pawn.Position,pawn.Map);
                projectile.Launch(pawn,pawn.DrawPos,pendingTarget,pendingTarget,ProjectileHitFlags.All,controlled);
                WindFlowVisual.AirCannon(pawn.DrawPos+direction,direction,pawn.Map,1.6f);
                pendingTarget = null; fireAt = -1; nextShot = now+ShotCooldown;
                return;
            }
            if (!pawn.IsHashIntervalTick(30)) return;
            if (now >= nextBomb && TryBeginBomb(pawn, controlled, rampaging, now)) return;
            if (now < nextShot && now < nextRoar) return;
            Thing enemy = FindEnemy(pawn,controlled,rampaging);
            if (enemy == null) return;
            if (now >= nextRoar)
            {
                Roar(pawn,controlled,rampaging);
                nextRoar = now+RoarCooldown; roarUntil = now+36;
            }
            if (now >= nextShot && !pawn.Position.InHorDistOf(enemy.Position,5f))
            { pendingTarget = enemy; fireAt = now+ChargeTicks; }
        }
        private static void Roar(Pawn pawn, bool controlled, bool rampaging)
        {
            DefDatabase<SoundDef>.GetNamedSilentFail("Pawn_Thrumbo_Angry")?.PlayOneShot(new TargetInfo(pawn.Position,pawn.Map));
            GenClamor.DoClamor(pawn,RoarRadius,ClamorDefOf.Impact);
            foreach (Pawn target in pawn.Map.mapPawns.AllPawnsSpawned.ToList())
                if (IsEnemy(pawn,target,controlled,rampaging) && Visible(pawn,target,RoarRadius))
                    target.stances?.stunner?.StunFor(90,pawn,false);
        }

        private static bool CanUseBomb(Pawn pawn, bool controlled) =>
            !controlled && pawn.Faction != Faction.OfPlayer &&
            !BeastSignatureTransformed.Has(pawn, BeastSignatureTransformed.SandSeal);

        private static bool BombEnemy(Pawn pawn, Thing target, bool rampaging) =>
            IsEnemy(pawn, target, false, rampaging) &&
            (target.HostileTo(pawn) || rampaging && target is Pawn other && other.RaceProps.Humanlike);

        private static bool SafeBombAim(Pawn pawn, IntVec3 aim, float radius)
        {
            Map map = pawn.Map;
            float minimum = BeastBombTuning.MinimumDistance(radius);
            return aim.InBounds(map) && pawn.Position.DistanceToSquared(aim) >= minimum * minimum &&
                pawn.Position.InHorDistOf(aim, BeastBombTuning.Range) && GenSight.LineOfSight(pawn.Position, aim, map);
        }

        private bool TryBeginBomb(Pawn pawn, bool controlled, bool rampaging, int now)
        {
            if (!CanUseBomb(pawn, controlled)) return false;
            var profile = BeastHostProfiles.Get(TailedBeasts.Number(pawn));
            if (profile == null) return false;

            bool UsableTarget(Thing target) =>
                BombEnemy(pawn, target, rampaging) && SafeBombAim(pawn, target.Position, profile.BombRadius);
            Thing target = pawn.CurJob?.targetA.Thing;
            if (!UsableTarget(target)) target = pawn.mindState?.enemyTarget;
            if (!UsableTarget(target))
                target = pawn.Map.mapPawns.AllPawnsSpawned.Where(UsableTarget)
                    .OrderBy(other => other.Position.DistanceToSquared(pawn.Position)).FirstOrDefault();
            if (target == null) return false;

            bombTarget = target;
            bombAim = target.Position;
            bombFireAt = now + BombChargeTicks;
            pawn.pather?.StopDead();
            NinjutsuStageAudio.BeginCharge(pawn, "NBH_Bomb");
            return true;
        }

        private void TickBomb(Pawn pawn, bool controlled, bool rampaging, int now)
        {
            Map map = pawn.Map;
            var profile = BeastHostProfiles.Get(TailedBeasts.Number(pawn));
            if (profile == null || !CanUseBomb(pawn, controlled) || !BombEnemy(pawn, bombTarget, rampaging) ||
                !SafeBombAim(pawn, bombAim, profile.BombRadius))
            {
                FinishBomb(pawn, map, now, interrupted: true);
                return;
            }

            pawn.pather?.StopDead();
            pawn.rotationTracker.FaceCell(bombAim);
            int started = bombFireAt - BombChargeTicks;
            NinjutsuStageAudio.Progress(pawn, (now - started) / (float)BombChargeTicks);
            NinjaMapComponents225.Get<MapComponent_BeastBombVisuals>(map)?.TrackWildCharge(
                pawn, bombAim, profile.BombDiameter, profile.BombRadius, started, BombChargeTicks);
            if (now < bombFireAt) return;

            var def = DefDatabase<ThingDef>.GetNamed(BeastBombDefNames.For(profile.Tails));
            var projectile = (Projectile)GenSpawn.Spawn(def, pawn.Position, map);
            var aim = new LocalTargetInfo(bombAim);
            projectile.Launch(pawn, JinchurikiHost.BombMuzzle(pawn, bombAim, profile.BombDiameter), aim, aim,
                ProjectileHitFlags.IntendedTarget | ProjectileHitFlags.NonTargetWorld);
            if (!NinjutsuStageAudio.LegacyRelease(pawn, "NBH_Bomb"))
                DefDatabase<SoundDef>.GetNamedSilentFail("SC_ShinraTenseiSound")?.PlayOneShot(new TargetInfo(pawn.Position, map));
            FinishBomb(pawn, map, now, interrupted: false);
        }

        private void FinishBomb(Pawn pawn, Map map, int now, bool interrupted)
        {
            bombFireAt = -1;
            bombAim = IntVec3.Invalid;
            bombTarget = null;
            nextBomb = now + (interrupted ? InterruptedBombCooldown : BombCooldown);
            NinjaMapComponents225.Get<MapComponent_BeastBombVisuals>(map)?.StopWildCharge(pawn);
            NinjutsuStageAudio.EndCharge(pawn, interrupted);
        }
    }

    // Native projectile flight, collision, shields, damage and Scribe are retained.
    // Only the vacuum-air trail and impact animation are specialized here.
    public sealed class Projectile_TailedBeastAirBullet : Bullet
    {
        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (Destroyed || Map == null || !this.IsHashIntervalTick(4)) return;
            WindFlowVisual.AirCannon(ExactPosition,(destination-origin).Yto0().normalized,Map,1.6f);
        }
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            Map map = Map;
            Vector3 position = ExactPosition;
            Vector3 direction = (destination-origin).Yto0().normalized;
            base.Impact(hitThing,blockedByShield);
            if (map != null) WindFlowVisual.PressureBall(position,direction,map,2f);
        }
    }
}
