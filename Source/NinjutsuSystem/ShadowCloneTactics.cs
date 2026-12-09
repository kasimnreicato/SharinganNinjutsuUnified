using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    /// <summary>Dry combat decisions; job ownership and manual order protection stay in ShadowCloneCombatUtility.</summary>
    public static class ShadowCloneTactics
    {
        public const int CrowdThreshold = 3;
        private const int NearestAnchors = 4, ClusterAnchors = 12, BucketSize = 8;
        public static float ActualCost(Pawn clone, Ability ability) => ability == null ? float.MaxValue :
            MasteryUtility.ActualCost(clone, ability.def.defName);
        public static int AffinityRank(Pawn clone, Ability ability)
        {
            HediffComp_ChakraAffinity affinity = ChakraAffinityUtility.Get(clone);
            return affinity != null && ability != null && NatureUtility.TryNatureOf(ability.def.defName, out ChakraNature nature) &&
                affinity.innate.Contains((int)nature) ? 0 : 1;
        }
        private static int PrimaryRank(Pawn clone, Ability ability) =>
            ChakraAffinityUtility.Get(clone)?.primary == (int)NatureUtility.NatureOf(ability.def.defName) ? 0 : 1;

        public static bool TryChoose(Pawn clone, IEnumerable<Pawn> enemies, out Ability chosen, out LocalTargetInfo aim)
        {
            chosen = null; aim = LocalTargetInfo.Invalid;
            if (clone?.abilities == null) return false;
            var levels = (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game));
            var previous = clone.abilities.AllAbilitiesForReading.Where(a => NinjutsuCastLevel.Applies(a.def.defName))
                .ToDictionary(a => a.def.defName, a => levels.Level(clone, a.def.defName));
            int selectedLevel = 5;
            bool result;
            try
            {
                foreach (string id in previous.Keys) levels.Set(clone, id, 5);
                result = TryChooseLevels(clone, enemies, out chosen, out aim, out selectedLevel);
            }
            finally { foreach (var pair in previous) levels.Set(clone, pair.Key, pair.Value); }
            if (result && NinjutsuCastLevel.Applies(chosen.def.defName)) levels.Set(clone, chosen.def.defName, selectedLevel);
            return result;
        }

        private static bool TryChooseLevels(Pawn clone, IEnumerable<Pawn> enemies, out Ability chosen, out LocalTargetInfo aim, out int selectedLevel)
        {
            chosen = null; aim = LocalTargetInfo.Invalid; selectedLevel = 5;
            if (!AutomaticCombatStrategy.AutomaticReady(clone) || clone.abilities == null) return false;
            List<Ability> abilities = clone.abilities.AllAbilitiesForReading.Where(a =>
                ShadowCloneCombatUtility.IsAttackAbility(a.def.defName) && ShadowCloneCombatUtility.AttackReady(a) && CloneTacticsPolicy.Allows(clone,a)).ToList();
            if (abilities.Count == 0) return false;
            float maximumAimRange = abilities.Max(ShadowCloneCombatUtility.AttackRange);
            float radius = maximumAimRange +
                12f * abilities.Max(a => MasteryUtility.RangeFactor(clone, a.def.defName));
            var snapshot = new Snapshot(clone, CloneTacticsPolicy.Preferred(clone,enemies), radius);
            if (snapshot.Enemies.Count == 0) return false;
            List<Pawn> singleTargets = ShadowCloneTargetCoordinator.Preferred(clone, clone.Map.mapPawns.AllPawnsSpawned);
            ShadowCloneCombatState state = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).StateFor(clone);
            string lastAbility = state.lastAbility;
            bool rotateNature = state.recentNatures.Count >= 2 &&
                state.recentNatures[state.recentNatures.Count - 1] == state.recentNatures[state.recentNatures.Count - 2];
            var squadPressure = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(clone.Map)).RecentNaturePressure(clone);
            var anchorsByRange = new Dictionary<float, List<Pawn>>();
            Candidate best = null;
            bool areaAllowed = ShadowCloneAreaCoordinator.CanUseArea(clone);
            var pool = ChakraUtility.PaymentComp(clone);
            float chakraRatio = (pool != null && pool.Maximum > 0.01f) ? Mathf.Clamp01(pool.chakra / pool.Maximum) : 1f;
            float nearestEnemyDist = snapshot.Enemies.Min(e => clone.Position.DistanceTo(e.Position));
            foreach (Ability ability in abilities)
            {
                int maximumLevel = NinjutsuCastLevel.Applies(ability.def.defName)
                    ? NinjutsuGrowth.Stage(MasteryUtility.Value(clone, ability.def.defName)) + 1 : 1;
                if (CloneTacticsPolicy.Mode(clone) == CloneBattleTactic.Economy) maximumLevel = Mathf.Min(2, maximumLevel);
                else if (chakraRatio < 0.25f) maximumLevel = Mathf.Min(2, maximumLevel);
                else if (chakraRatio < 0.45f) maximumLevel = Mathf.Min(3, maximumLevel);
                for (int level = 1; level <= maximumLevel; level++)
                {
                if (NinjutsuCastLevel.Applies(ability.def.defName))
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game)).Set(clone, ability.def.defName, level);
                bool area = ShadowCloneAreaCoordinator.IsArea(ability.def.defName);
                if (area && !areaAllowed) continue;
                float cost = ActualCost(clone, ability);
                int affinity = AffinityRank(clone, ability), primary = PrimaryRank(clone, ability);
                int nature = (int)NatureUtility.NatureOf(ability.def.defName);
                squadPressure.TryGetValue(nature, out int squadReuse);
                int natureReuse = squadReuse + (rotateNature ? state.recentNatures.Count(n => n == nature) : 0);
                // Distant groups must not consume the bounded target slots of a
                // short-range technique. Hit counting still uses the full snapshot.
                float aimRange = ShadowCloneCombatUtility.AttackRange(ability);
                if (!anchorsByRange.TryGetValue(aimRange, out List<Pawn> anchors))
                {
                    anchors = Anchors(snapshot.Enemies.Where(p => clone.Position.DistanceTo(p.Position) <= aimRange + .05f).ToList(), clone.Position);
                    anchorsByRange[aimRange] = anchors;
                }
                IEnumerable<Pawn> candidates = area ? anchors : singleTargets.Where(p => snapshot.Enemies.Contains(p) &&
                    clone.Position.DistanceTo(p.Position) <= aimRange + .05f).Take(NearestAnchors + ClusterAnchors);
                float warmup = ability.verb?.WarmupTime ?? 0f;
                var artSpec = FiveElementCatalog.Get(ability.def.defName);
                float chargeSec = warmup + (artSpec != null ? artSpec.ChargeTicks / 60f : 0f);
                foreach (Pawn anchor in candidates)
                {
                    if (!area && !singleTargets.Contains(anchor)) continue;
                    if (!ShadowCloneCombatUtility.CanAim(clone, anchor, ability, out LocalTargetInfo target)) continue;
                    int hitCount = Count(snapshot, ability, target);
                    // A self-centered or narrow directional technique must actually cover a hostile.
                    if (hitCount == 0) continue;
                    if (area && hitCount < CrowdThreshold) continue;
                    float targetHp = anchor.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
                    bool toughTarget = anchor.RaceProps?.IsMechanoid == true || anchor.CurJob?.ability != null ||
                        anchor.GetStatValue(StatDefOf.ArmorRating_Sharp) >= 0.45f;
                    float tacticalScore = ScoreCandidate(
                        clone, anchor, hitCount, area, level, cost, chakraRatio,
                        targetHp, toughTarget, chargeSec, nearestEnemyDist,
                        affinity, primary, natureReuse, ability.def.defName == lastAbility);
                    var candidate = new Candidate { Ability = ability, Aim = target, Hits = hitCount,
                        Cost = cost, Affinity = affinity, Primary = primary,
                        TargetPriority = area ? 0 : singleTargets.IndexOf(anchor),
                        NatureReuse = natureReuse,
                        Level = level, Priority=AutomaticCombatStrategy.Priority(clone,ability.def.defName),
                        Oversize = Mathf.Max(0f, aimRange - clone.Position.DistanceTo(anchor.Position) * 1.5f - 3f),
                        Distance = clone.Position.DistanceToSquared(anchor.Position),
                        Repeats = ability.def.defName == lastAbility ? 1 : 0, TargetId = anchor.thingIDNumber,
                        TacticalScore = tacticalScore };
                    if (Better(candidate, best)) best = candidate;
                    if (ability.def.defName == "NS_SlashingDance") break; // All legal anchors have the same self target.
                }
                }
            }
            if (best == null) return false;
            chosen = best.Ability; aim = best.Aim; selectedLevel = best.Level; return true;
        }

        public static float ScoreCandidate(Pawn caster, Pawn anchor, int hits, bool area, int level, float cost,
            float chakraRatio, float targetHp, bool toughTarget, float chargeSec, float nearestEnemyDist,
            int affinity, int primary, int natureReuse, bool repeats)
        {
            float score = 0f;
            // Crowd coverage & anchor threat value.
            score += hits * (area ? 22f : 14f);
            score += AutomaticCombatStrategy.ThreatScore(caster, anchor) * 0.45f;
            // Match cast intensity to target durability: save chakra on wounded single targets, scale up for tough/crowded foes.
            bool singleWounded = hits == 1 && targetHp < 0.42f;
            if (singleWounded)
            {
                score += 10f; // Finisher value
                score -= Mathf.Max(0f, cost - 18f) * 0.9f;
                score -= (level - 1) * 9f;
            }
            else if (toughTarget || hits >= CrowdThreshold)
            {
                score += (level - 1) * (chakraRatio >= 0.50f ? 6.5f : 2.5f);
            }
            else
            {
                // Ordinary single target: moderate cost/level efficiency.
                score -= (level - 1) * (chakraRatio < 0.50f ? 6f : 2.5f);
            }
            // Dynamic chakra economy penalty.
            float costWeight = chakraRatio < 0.30f ? 0.85f : chakraRatio < 0.60f ? 0.38f : 0.16f;
            score -= cost * costWeight;
            // Cast-time safety when enemies are closing into melee.
            if (nearestEnemyDist <= 5.5f && chargeSec > 0.7f)
                score -= (chargeSec - 0.7f) * 18f;
            // Affinity & nature diversity.
            if (affinity == 0) score += 8f;
            if (primary == 0) score += 4f;
            score -= natureReuse * 5f;
            if (repeats) score -= 3f;
            return score;
        }

        public static int PredictedHitCount(Pawn clone, Ability ability, LocalTargetInfo aim, IEnumerable<Pawn> enemies = null)
        {
            if (clone?.Spawned != true || ability == null || !aim.IsValid) return 0;
            var snapshot = new Snapshot(clone, enemies ?? clone.Map.mapPawns.AllPawnsSpawned, float.MaxValue);
            return Count(snapshot, ability, aim);
        }

        private static bool Better(Candidate candidate, Candidate best)
        {
            if (best == null) return true;
            if (candidate.Priority != best.Priority) return candidate.Priority > best.Priority;
            bool crowd = candidate.Hits >= CrowdThreshold, previousCrowd = best.Hits >= CrowdThreshold;
            if (crowd != previousCrowd) return crowd;
            if (Mathf.Abs(candidate.TacticalScore - best.TacticalScore) > 1.5f) return candidate.TacticalScore > best.TacticalScore;
            if (!crowd && candidate.TargetPriority != best.TargetPriority) return candidate.TargetPriority < best.TargetPriority;
            if (!crowd && Mathf.Abs(candidate.Oversize - best.Oversize) > 3f) return candidate.Oversize < best.Oversize;
            if (candidate.NatureReuse != best.NatureReuse) return candidate.NatureReuse < best.NatureReuse;
            if (crowd && candidate.Hits != best.Hits) return candidate.Hits > best.Hits;
            if (candidate.Ability == best.Ability && candidate.Level != best.Level) return candidate.Level < best.Level;
            if (candidate.Affinity != best.Affinity) return candidate.Affinity < best.Affinity;
            if (Mathf.Abs(candidate.Cost - best.Cost) > .001f) return candidate.Cost < best.Cost;
            if (candidate.Primary != best.Primary) return candidate.Primary < best.Primary;
            if (candidate.Distance != best.Distance) return candidate.Distance < best.Distance;
            if (candidate.Repeats != best.Repeats) return candidate.Repeats < best.Repeats;
            int id = string.CompareOrdinal(candidate.Ability.def.defName, best.Ability.def.defName);
            return id != 0 ? id < 0 : candidate.TargetId < best.TargetId;
        }

        internal static List<Pawn> Anchors(List<Pawn> enemies, IntVec3 origin)
        {
            // Neighborhood counts use spatial buckets rather than an all-pairs distance/LOS pass.
            var buckets = new Dictionary<IntVec3, int>();
            foreach (Pawn pawn in enemies)
            {
                IntVec3 key = Bucket(pawn.Position);
                buckets.TryGetValue(key, out int count); buckets[key] = count + 1;
            }
            var density = new Dictionary<IntVec3, int>();
            foreach (IntVec3 key in buckets.Keys)
            {
                int count = 0;
                for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++)
                    if (buckets.TryGetValue(key + new IntVec3(x, 0, z), out int local)) count += local;
                density[key] = count;
            }
            var nearest = enemies.OrderBy(p => origin.DistanceToSquared(p.Position)).ThenBy(p => p.thingIDNumber);
            List<Pawn> result = nearest.Take(NearestAnchors).ToList();
            foreach (Pawn pawn in enemies.OrderByDescending(p => density[Bucket(p.Position)])
                .ThenBy(p => origin.DistanceToSquared(p.Position)).ThenBy(p => p.thingIDNumber))
            {
                if (!result.Contains(pawn)) result.Add(pawn);
                if (result.Count >= NearestAnchors + ClusterAnchors) break;
            }
            return result;
        }
        private static IntVec3 Bucket(IntVec3 position) => new IntVec3(position.x / BucketSize, 0, position.z / BucketSize);

        private static int Count(Snapshot snapshot, Ability ability, LocalTargetInfo aim)
        {
            string id = ability.def.defName;
            // Chain lightning's incidental hops are not guaranteed area coverage.
            if (id == "NS_GroundLightning" || id == "NS_Chidori" || id == "NS_Raikiri" || id == "NS_LightningPulse" ||
                id == "NS_EarthPrisonArt" || id == "NS_WaterPrisonArt" || id == "NS_WaterCuttingWave" ||
                id == "NS_WaterBullet" || id == "NS_FlameBullet" || id == "NS_WindBlades")
                return snapshot.Enemies.Any(p => aim.HasThing ? aim.Thing == p : aim.Cell == p.Position) ? 1 : 0;
            float factor = MasteryUtility.RangeFactor(snapshot.Clone, id), mastery = MasteryUtility.Value(snapshot.Clone, id);
            Vector3 origin = snapshot.Clone.Position.ToVector3(), destination = aim.Cell.ToVector3();
            Vector3 direction = destination - origin; direction.y = 0f;
            float length = direction.magnitude;
            if (length > .01f) direction /= length;
            else direction = snapshot.Clone.Rotation.FacingCell.ToVector3();
            float radius = 0f;
            float falseDarknessLength = id == "NS_FalseDarkness" ? LightningArts.FalseDarknessLength(snapshot.Clone, aim.Cell) : 0f;
            float fireLength = id == "NS_GreatFireAnnihilation" ? Mathf.Min(NinjutsuRangeUtility.Current(snapshot.Clone, id), length) : 0f;
            float fireWidth = id == "NS_GreatFireAnnihilation" ? NinjutsuGrowth.EffectRadius(snapshot.Clone, id, 9f) : 0f;
            float waveLength = id == "NS_WindBreakthrough" ? ability.verb.EffectiveRange : 0f;
            switch (id)
            {
                case "NS_GreatFireball": radius = NinjutsuGrowth.FireballRadius(snapshot.Clone); break;
                // Count the guaranteed center volley footprint, not random projectile spread.
                case "NS_PhoenixFire": radius = 1.45f * factor; break;
                case "NS_EarthBullet": radius = 1.45f * factor; break;
                case "NS_GreatFireDestruction": radius = FireWindArts.GreatFireDestructionBaseRadius * factor * Mathf.Lerp(1f, .6f, Mathf.Clamp01(snapshot.Clone.Map.weatherManager.RainRate)); break;
                case "NS_GreatVacuumBullet": radius = 6f * factor; break;
                case "NS_EarthBoulder": radius = 4.5f * factor; break;
                case "NS_FourPillarBind": radius = 3.1f * factor; break;
                case "NS_Kirin": radius = 9f * factor; break;
                case "NS_GreatWaterfall": radius = MapComponent_EarthWaterArts.WaterRadius(snapshot.Clone, id); break;
            }
            int hits = 0;
            foreach (Pawn enemy in snapshot.Enemies)
            {
                Vector3 offset = enemy.Position.ToVector3() - origin;
                float forward = Vector3.Dot(offset, direction), sideways = (offset - direction * forward).magnitude;
                bool covered = radius > 0f && enemy.Position.DistanceTo(aim.Cell) <= radius && snapshot.BlastVisible(aim.Cell, enemy.Position);
                switch (id)
                {
                    case "NS_SlashingDance": covered = offset.magnitude <= 6f * factor; break;
                    case "NS_EarthFlowSurge": covered = offset.magnitude <= 3f * factor + .2f && Cone(offset, direction, .5735764f); break;
                    case "NS_WaterWildWave": covered = offset.magnitude <= Mathf.Min(24f * factor, length) && Cone(offset, direction, .7071068f); break;
                    case "NS_FalseDarkness": covered = offset.magnitude <= falseDarknessLength && Cone(offset, direction, LightningArts.FalseDarknessConeDot); break;
                    case "NS_GreatFireAnnihilation":
                        covered = forward >= .5f && forward <= fireLength && sideways <= FireStreamCells.HalfWidth(forward,fireLength,fireWidth); break;
                    case "NS_FireDragonFlame": covered = forward >= 0f && forward <= 60f * factor && sideways <= 1.2f * factor; break;
                    case "NS_WindBreakthrough":
                        int half = Mathf.Max(1, Mathf.RoundToInt(Mathf.Clamp(1 + Mathf.FloorToInt(forward / Mathf.Max(1f, factor) / 3f), 1, 12) * factor));
                        covered = forward >= 1f && forward <= waveLength && sideways <= half; break;
                    case "NS_VacuumBullets": covered = VacuumCovers(offset, direction, length, factor); break;
                    case "NS_GreatVacuumBullet":
                        covered |= forward >= 0f && forward <= length && sideways <= Mathf.Clamp(2.5f * factor, 2.5f, 4.5f); break;
                    case "NS_GreatWaterfall":
                        covered |= forward >= 0f && forward <= length && sideways <= Mathf.Lerp(1.5f, radius, length <= 0f ? 1f : forward / length); break;
                    default:
                        if (radius <= 0f) covered = aim.Thing == enemy || aim.Cell == enemy.Position;
                        break;
                }
                if (covered) hits++;
            }
            return hits;
        }
        private static bool Cone(Vector3 offset, Vector3 direction, float dot) =>
            offset.sqrMagnitude <= .01f || Vector3.Dot(offset.normalized, direction) >= dot;

        private static bool VacuumCovers(Vector3 offset, Vector3 direction, float length, float factor)
        {
            float forward = Vector3.Dot(offset, direction);
            return forward >= -.5f && forward <= length + .5f &&
                (offset - direction * forward).magnitude <= .95f;
        }

        private sealed class Candidate
        {
            public Ability Ability; public LocalTargetInfo Aim;
            public float Cost, Distance, Oversize, TacticalScore;
            public int Priority;
            public int Hits, Affinity, Primary, Repeats, TargetId, NatureReuse, TargetPriority, Level;
        }
        private sealed class Snapshot
        {
            public readonly Pawn Clone;
            public readonly List<Pawn> Enemies;
            private readonly Dictionary<IntVec3, Dictionary<IntVec3, bool>> blastVisibility = new Dictionary<IntVec3, Dictionary<IntVec3, bool>>();
            public Snapshot(Pawn clone, IEnumerable<Pawn> enemies, float radius)
            {
                Clone = clone;
                Enemies = (enemies ?? Enumerable.Empty<Pawn>()).Where(p => ShadowCloneCombatUtility.ValidEnemy(clone, p) &&
                    clone.Position.DistanceTo(p.Position) <= radius && GenSight.LineOfSight(clone.Position, p.Position, clone.Map)).Distinct().ToList();
            }
            public bool BlastVisible(IntVec3 center, IntVec3 cell)
            {
                if (!blastVisibility.TryGetValue(center, out Dictionary<IntVec3, bool> cache))
                    blastVisibility[center] = cache = new Dictionary<IntVec3, bool>();
                if (!cache.TryGetValue(cell, out bool visible))
                    cache[cell] = visible = GenSight.LineOfSight(center, cell, Clone.Map);
                return visible;
            }
        }
    }
}
