using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class HiddenMist
    {
        public const string Ability = "NS_HiddenMist";
        public const string Scroll = "NS_ScrollHiddenMist";
        public const int DurationTicks = 1200;

        public static float Radius(int level) => 6 + Mathf.Clamp(level, 1, 5);
        public static float Radius(Pawn pawn) => Radius(NinjutsuCastLevel.Level(pawn, Ability));

        public static void Cast(Pawn caster) =>
            NinjaMapComponents225.Get<MapComponent_HiddenMist>(caster.Map).Create(caster, Radius(caster));

        public static bool Blocks(Thing observer, Thing target)
        {
            if (observer?.Spawned != true || !(target is Pawn pawn) || pawn == observer || pawn.Map != observer.Map)
                return false;
            if (observer is Pawn watcher && NinjaBloodlines.CanPierceStealth(watcher))
                return false;
            if (observer.Faction != null && observer.Faction == pawn.Faction) return false;
            return pawn.Map.GetComponent<MapComponent_HiddenMist>()?.Conceals(pawn, observer.Faction, observer) == true;
        }

        public static bool HiddenFromPlayer(Pawn pawn) => pawn?.Spawned == true && pawn.Faction != Faction.OfPlayer &&
            pawn.Map.GetComponent<MapComponent_HiddenMist>()?.Conceals(pawn, Faction.OfPlayer, null) == true;
    }

    public sealed class HiddenMistCloud : IExposable
    {
        internal const int ExpansionTicks = 120;
        private const int FadeTicks = 105;
        internal const float WindRadius = 1.5f;
        internal IntVec3 center;
        internal Pawn caster;
        internal Faction faction;
        internal float radius;
        internal int born, expires;
        internal HashSet<IntVec3> cleared = new HashSet<IntVec3>();

        internal bool Friendly(Faction other, Thing observer) =>
            (caster != null && observer == caster) ||
            (faction != null && other != null && (faction == other || faction.RelationKindWith(other) == FactionRelationKind.Ally));

        internal float Reach(int now)
        {
            float advance = 1f - Mathf.Pow(1f - Mathf.Clamp01((now - born) / (float)ExpansionTicks), 2.15f);
            return radius * Mathf.Lerp(.08f, 1f, advance);
        }

        internal float Opacity(int now)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - born) / 75f)) *
                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((expires - now) / (float)FadeTicks));
        }

        internal bool Covers(IntVec3 cell, int now)
        {
            if (now >= expires || cleared.Contains(cell) || !cell.InHorDistOf(center, radius)) return false;
            if (now - born >= ExpansionTicks && expires - now >= FadeTicks) return true;
            return cell.InHorDistOf(center, Reach(now)) && Opacity(now) > .16f;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref center, "center");
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref faction, "faction");
            Scribe_Values.Look(ref radius, "radius");
            Scribe_Values.Look(ref born, "born");
            Scribe_Values.Look(ref expires, "expires");
            Scribe_Collections.Look(ref cleared, "windClearedCells", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) cleared ??= new HashSet<IntVec3>();
        }
    }

    public sealed class MapComponent_HiddenMist : MapComponent
    {
        private List<HiddenMistCloud> clouds = new List<HiddenMistCloud>();
        private readonly Dictionary<HiddenMistCloud, HiddenMistVisual> visuals = new Dictionary<HiddenMistCloud, HiddenMistVisual>();
        private static int Now => Find.TickManager.TicksGame;
        internal bool HasClouds => clouds.Count != 0;

        public MapComponent_HiddenMist(Map map) : base(map) { }

        internal void Create(Pawn caster, float radius)
        {
            clouds.Add(new HiddenMistCloud
            {
                caster = caster, faction = caster.Faction, center = caster.Position, radius = radius,
                born = Now, expires = Now + HiddenMist.DurationTicks
            });
        }

        internal bool Conceals(Pawn target, Faction observerFaction, Thing observer)
        {
            if (!HasClouds) return false;
            int now = Now;
            foreach (HiddenMistCloud cloud in clouds)
                if (cloud.Covers(target.Position, now) && cloud.Friendly(target.Faction, target) &&
                    !cloud.Friendly(observerFaction, observer))
                    return true;
            return false;
        }

        public bool InFriendlyMist(Pawn pawn)
        {
            if (!HasClouds) return false;
            int now = Now;
            foreach (HiddenMistCloud cloud in clouds)
                if (cloud.Covers(pawn.Position, now) && cloud.Friendly(pawn.Faction, pawn))
                    return true;
            return false;
        }

        public void Disperse(IntVec3 cell)
        {
            if (!HasClouds) return;
            int now = Now;
            foreach (HiddenMistCloud cloud in clouds)
            {
                if (now >= cloud.expires) continue;
                float reach = cloud.Reach(now);
                if (!cell.InHorDistOf(cloud.center, reach + HiddenMistCloud.WindRadius)) continue;
                foreach (IntVec3 swept in GenRadial.RadialCellsAround(cell, HiddenMistCloud.WindRadius, true))
                    if (swept.InBounds(map) && swept.InHorDistOf(cloud.center, reach))
                        cloud.cleared.Add(swept);
            }
        }

        public override void MapComponentTick()
        {
            if (!HasClouds) return;
            int now = Now;
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                HiddenMistCloud cloud = clouds[i];
                if (now < cloud.expires) continue;
                if (visuals.TryGetValue(cloud, out HiddenMistVisual visual))
                {
                    visual.Dispose();
                    visuals.Remove(cloud);
                }
                clouds.RemoveAt(i);
            }
            if (HasClouds && now % 6 == 0) DropConcealedTargets();
        }

        private void DropConcealedTargets()
        {
            var pawns = map.mapPawns.AllPawnsSpawned;
            for (int index = pawns.Count - 1; index >= 0; index--)
            {
                Pawn observer = pawns[index];
                var mind = observer.mindState;
                if (HiddenMist.Blocks(observer, mind?.enemyTarget)) mind.enemyTarget = null;

                Job job = observer.CurJob;
                if (job == null || !(job.ability != null || job.def == JobDefOf.AttackMelee ||
                    job.def == JobDefOf.AttackStatic || job.verbToUse?.verbProps?.IsMeleeAttack == true ||
                    job.verbToUse?.verbProps?.defaultProjectile != null)) continue;
                if (!HiddenMist.Blocks(observer, job.targetA.Thing) &&
                    !HiddenMist.Blocks(observer, job.targetB.Thing)) continue;

                NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(map)?.CancelPendingOffense155(observer);
                job.verbToUse?.Reset();
                job.ability?.verb?.Reset();
                observer.stances?.CancelBusyStanceSoft();
                observer.jobs.EndCurrentJob(JobCondition.InterruptForced, true);
            }
        }

        public override void MapComponentUpdate()
        {
            if (!HasClouds || Find.CurrentMap != map) return;
            var selector = Find.Selector;
            for (int i = selector.SelectedObjects.Count - 1; i >= 0; i--)
                if (selector.SelectedObjects[i] is Pawn pawn && HiddenMist.HiddenFromPlayer(pawn))
                    selector.Deselect(pawn);
        }

        public override void MapComponentDraw()
        {
            if (!HasClouds || Find.CurrentMap != map) return;
            CellRect view = Find.CameraDriver.CurrentViewRect.ExpandedBy(12);
            int now = Now;
            foreach (HiddenMistCloud cloud in clouds)
            {
                if (now >= cloud.expires || !view.Contains(cloud.center)) continue;
                if (!visuals.TryGetValue(cloud, out HiddenMistVisual visual))
                    visuals.Add(cloud, visual = new HiddenMistVisual());
                visual.Draw(cloud, now);
            }
        }

        public override void MapRemoved()
        {
            foreach (HiddenMistVisual visual in visuals.Values) visual.Dispose();
            visuals.Clear();
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref clouds, "hiddenMistClouds", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) clouds ??= new List<HiddenMistCloud>();
        }
    }
}