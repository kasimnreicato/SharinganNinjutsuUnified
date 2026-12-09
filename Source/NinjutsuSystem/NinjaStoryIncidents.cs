using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public sealed class IncidentWorker_NinjaSupplies : IncidentWorker
    {
        internal static readonly string[] Scrolls = { "NS_ScrollWaterWalking", "NS_ScrollTransformation", "NS_ScrollGreatFireball", "NS_ScrollWaterBullet", "NS_ScrollBodyFlicker", "NS_ScrollMysticalPalm" };
        protected override bool CanFireNowSub(IncidentParms parms) => parms.target is Map map && map.IsPlayerHome && map.mapPawns.FreeColonistsSpawned.Any() && Scrolls.Any(n => DefDatabase<ThingDef>.GetNamedSilentFail(n) != null);
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            if (!CanFireNowSub(parms)) return false;
            var map = (Map)parms.target;
            var kinds = Scrolls.Select(n => DefDatabase<ThingDef>.GetNamedSilentFail(n)).Where(d => d != null).ToList();
            IntVec3 cell = DropCellFinder.TradeDropSpot(map);
            if (!cell.IsValid) return false;
            var gifts = new List<Thing> { ThingMaker.MakeThing(kinds.RandomElement()), ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial) };
            gifts[1].stackCount = 4;
            DropPodUtility.DropThingsNear(cell, map, gifts);
            SendStandardLetter(NinjaLocalization.T("NSO_SuppliesTitle"), NinjaLocalization.T("NSO_SuppliesText"), LetterDefOf.PositiveEvent, parms, new TargetInfo(cell, map));
            return true;
        }
    }

    public sealed class IncidentWorker_NinjaMentor : IncidentWorker
    {
        private static List<Pawn> Candidates(Map map) => map.mapPawns.FreeColonistsSpawned
            .Where(p => !p.Dead && !p.Downed && !CloneTacticsPolicy.IsClone(p) && ChakraUtility.Comp(p) != null).ToList();
        protected override bool CanFireNowSub(IncidentParms parms) => parms.target is Map map && map.IsPlayerHome && Candidates(map).Count > 0;
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            if (!CanFireNowSub(parms)) return false;
            Pawn pupil = Candidates((Map)parms.target).RandomElement();
            var chakra = ChakraUtility.Comp(pupil);
            chakra.DebugCapacity(chakra.TrainedCapacity + 10f);
            ChakraUtility.Comp(pupil)?.AddNinjutsuTraining(2d);
            SendStandardLetter(NinjaLocalization.T("NSO_MentorTitle"), NinjaLocalization.T("NSO_MentorText", pupil.LabelShort), LetterDefOf.PositiveEvent, parms, pupil);
            return true;
        }
    }

    // Only this custom incident prepares ninja attackers. Ordinary faction raids
    // continue to use the game's original worker and pawn generation rules.
    public sealed class IncidentWorker_NinjaRaid : IncidentWorker_RaidEnemy
    {
        public override bool FactionCanBeGroupSource(Faction faction, IncidentParms parms, bool desperate = false) =>
            faction?.def.humanlikeFaction == true && base.FactionCanBeGroupSource(faction, parms, desperate);
        protected override void PostProcessSpawnedPawns(IncidentParms parms, List<Pawn> pawns)
        {
            base.PostProcessSpawnedPawns(parms, pawns);
            foreach (Pawn pawn in pawns.Where(p => p.RaceProps.Humanlike).Take(6))
            {
                NinjaOriginUtility.Prepare(pawn, 120f, 6, 5, true);
                NinjaWardrobe197.OutfitRaider(pawn);
                (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjaRaiders>(Current.Game)).Register(pawn);
            }
        }
        protected override void ResolveRaidPoints(IncidentParms parms)
        {
            base.ResolveRaidPoints(parms);
            parms.points *= .75f; // Account for the added chakra techniques.
        }
        protected override string GetLetterLabel(IncidentParms parms) => NinjaLocalization.T("NSO_RaidTitle");
        protected override string GetLetterText(IncidentParms parms, List<Pawn> pawns) => NinjaLocalization.T("NSO_RaidText") + "\n\n" + base.GetLetterText(parms, pawns);
    }

    public sealed class GameComponent_NinjaRaiders : GameComponent
    {
        private List<Pawn> raiders = new List<Pawn>();
        private int cursor;
        public GameComponent_NinjaRaiders(Game game) { }
        public void Register(Pawn pawn) { if (pawn != null && !raiders.Contains(pawn)) raiders.Add(pawn); }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref raiders, "ninjaIncidentRaiders", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) raiders = raiders ?? new List<Pawn>();
        }
        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 120 != 0 || raiders.Count == 0) return;
            raiders.RemoveAll(p => p == null || p.Dead || p.Destroyed || p.IsPrisoner ||
                p.Faction == null || !p.Faction.HostileTo(Faction.OfPlayer) || !p.Spawned && p.ParentHolder is RimWorld.Planet.WorldPawns);
            if (raiders.Count == 0) return;
            int count = System.Math.Min(12, raiders.Count);
            for (int i = 0; i < count; i++)
            {
                if (cursor >= raiders.Count) cursor = 0;
                Pawn pawn = raiders[cursor++];
                if (EnemyInfiltration154.Handle(pawn)) continue;
                if (!pawn.Spawned || pawn.Downed || pawn.InMentalState || pawn.jobs == null ||
                    pawn.stances?.curStance is Stance_Busy || pawn.CurJob?.ability != null) continue;
                var affinity = ChakraAffinityUtility.Get(pawn);
                var ability = pawn.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(NinjaOriginRules.ElementAbility(affinity?.primary ?? 0)));
                if (ability?.CanCast != true || !ability.CanQueueCast || ability.GizmoDisabled(out _)) continue;
                foreach (Pawn enemy in pawn.Map.mapPawns.FreeColonistsSpawned.Where(p => !p.Downed && !p.Dead && p.HostileTo(pawn))
                    .OrderBy(p => p.Position.DistanceToSquared(pawn.Position)).Take(8))
                {
                    LocalTargetInfo target = enemy;
                    if (!ability.verb.ValidateTarget(target, false)) target = enemy.Position;
                    if (!ability.verb.ValidateTarget(target, false) || !ability.verb.CanHitTarget(target) || !ability.CanApplyOn(target) ||
                        ability.EffectComps?.Any(c => !c.Valid(target, false) || !c.AICanTargetNow(target)) == true ||
                        ability.ConfirmationDialog(target, () => { }) != null || !EnemyCastPacing155.CanUse(pawn,ability.def)) continue;
                    // NPC casts must not use the player's multi-selection or
                    // ordered-job queue. Return to the raid lord after casting.
                    Job cast = ability.GetJob(target, LocalTargetInfo.Invalid);
                    cast.expiryInterval = 900;
                    cast.checkOverrideOnExpire = true;
                    pawn.jobs.StartJob(cast, JobCondition.InterruptForced);
                    EnemyCastPacing155.Queued(pawn,ability.def);
                    break;
                }
            }
        }
    }
}
