using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public sealed class GameComponent_AutoBodyFlicker : GameComponent
    {
        private List<Pawn> enabled = new List<Pawn>();
        public GameComponent_AutoBodyFlicker(Game game) { }
        internal static GameComponent_AutoBodyFlicker Current =>
            NinjaMapComponents225.Get<GameComponent_AutoBodyFlicker>(Verse.Current.Game);
        internal void Toggle(Pawn pawn)
        {
            if (!enabled.Remove(pawn)) enabled.Add(pawn);
        }
        internal bool Enabled(Pawn pawn) => enabled.Contains(pawn);
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref enabled, "autoBodyFlicker", LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) enabled ??= new List<Pawn>();
        }
        public override void GameComponentTick()
        {
            if (GenTicks.TicksGame % 30 != 0) return;
            enabled.RemoveAll(p => p == null || p.Destroyed || p.Dead);
            foreach (var pawn in enabled)
                if (pawn.pather?.Moving == true) AutoBodyFlicker.TryStep(pawn);
        }
    }

    [StaticConstructorOnStartup]
    internal static class AutoBodyFlicker
    {
        internal const string Id = "NS_BodyFlicker";
        internal const float Reserve = .5f;
        private static readonly AccessTools.FieldRef<Pawn_PathFollower, PawnPath> Path =
            AccessTools.FieldRefAccess<Pawn_PathFollower, PawnPath>("curPath");
        private static readonly AccessTools.FieldRef<Pawn_PathFollower, PathEndMode> EndMode =
            AccessTools.FieldRefAccess<Pawn_PathFollower, PathEndMode>("peMode");

        static AutoBodyFlicker()
        {
            var def = DefDatabase<AbilityDef>.GetNamedSilentFail(Id);
            if (def != null)
            {
                def.displayGizmoWhileUndrafted = true;
                def.disableGizmoWhileUndrafted = false;
            }
            NinjaCommandDeck163.SkillOptions186 += Menu;
        }

        internal static IEnumerable<FloatMenuOption> Menu(Pawn pawn, string id)
        {
            var settings = GameComponent_AutoBodyFlicker.Current;
            if (id != Id || settings == null || pawn?.Faction != Faction.OfPlayer) yield break;
            yield return new FloatMenuOption(NinjaLocalization.T(settings.Enabled(pawn)
                ? "NS_AutoFlickerOff" : "NS_AutoFlickerOn"), () => settings.Toggle(pawn))
            {
                tooltip = NinjaTooltip167.Signal(NinjaLocalization.T("NS_AutoFlickerHelp"))
            };
        }

        internal static bool Landing(Pawn pawn, IntVec3 cell)
        {
            Map map = pawn?.Map;
            return map != null && cell.InBounds(map) && cell != pawn.Position && !cell.Fogged(map) &&
                WaterCloneUtility.Standable(pawn, cell) && cell.GetFirstPawn(map) == null &&
                GenSight.LineOfSight(pawn.Position, cell, map);
        }

        internal static bool CanAfford(Pawn pawn, float cost)
        {
            var chakra = ChakraUtility.Comp(pawn);
            return chakra != null && chakra.chakra > chakra.Maximum * Reserve &&
                ChakraUtility.CanPayWithReserve(pawn, cost, Reserve);
        }

        internal static IntVec3 FindLanding(Pawn pawn, PawnPath path, float range)
        {
            if (path == null || !path.Found || range < 5f) return IntVec3.Invalid;
            var map = pawn.Map;
            IntVec3 landing = IntVec3.Invalid;
            int count = Mathf.Min(path.NodesLeftCount, Mathf.CeilToInt(range * 2f));
            for (int i = 0; i < count; i++)
            {
                IntVec3 cell = path.Peek(i);
                if (!cell.InBounds(map) || !cell.InAllowedArea(pawn) || !cell.InHorDistOf(pawn.Position, range)) break;
                if (cell.DistanceToSquared(pawn.Position) < 25 || !Landing(pawn, cell) ||
                    cell.GetDangerFor(pawn, map) == Danger.Deadly || cell.GetThingList(map).Any(t => t is Fire))
                    continue;
                landing = cell;
            }
            return landing;
        }

        internal static bool TryStep(Pawn pawn)
        {
            if (pawn?.Spawned != true || !pawn.IsColonistPlayerControlled || pawn.Drafted ||
                pawn.Downed || pawn.InMentalState || pawn.stances.FullBodyBusy ||
                FiveElementUtility.Restrained(pawn) || NinjutsuCastState.Interrupted(pawn) ||
                CloneCreationRules.IsTemporaryClone(pawn) || pawn.CurJob is not Job job ||
                job.ability != null || pawn.pather.Moving != true) return false;
            Map map = pawn.Map;
            if (NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(map)?.Busy(pawn) == true ||
                NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(map)?.Busy(pawn) == true ||
                NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(map)?.Preparing(pawn) == true)
                return false;
            var def = DefDatabase<AbilityDef>.GetNamedSilentFail(Id);
            var ability = def == null ? null : pawn.abilities?.GetAbility(def);
            if (ability == null || ability.OnCooldown || !ability.CanCast || !ChakraAffinityUtility.Allowed(pawn, Id, out _)) return false;
            var props = def.comps.OfType<CompProperties_Ninjutsu>().FirstOrDefault();
            if (props == null) return false;
            float cost = NatureUtility.Cost(pawn, Id, props.chakraCost);
            if (!CanAfford(pawn, cost)) return false;

            LocalTargetInfo target = pawn.pather.Destination;
            PathEndMode mode = EndMode(pawn.pather);
            if (mode == PathEndMode.None || !target.IsValid || !target.Cell.InBounds(map) ||
                (target.HasThing && (!target.Thing.Spawned || target.Thing.Map != map))) return false;
            IntVec3 landing = FindLanding(pawn, Path(pawn.pather), NinjutsuRangeUtility.Current(pawn, Id));
            if (!landing.IsValid || !ChakraUtility.TrySpendWithReserve(pawn, cost, Reserve)) return false;

            NinjutsuBalance.ConfigureCooldown(ability);
            ability.StartCooldown(def.cooldownTicksRange.min);
            ChakraUtility.Comp(pawn)?.RecordUse(Id);
            Move(pawn, landing);
            if (pawn.CurJob == job && pawn.Map == map && (!target.HasThing || target.Thing.Spawned))
                pawn.pather.StartPath(target, mode);
            return true;
        }

        internal static void Move(Pawn pawn, IntVec3 cell)
        {
            FleckMaker.ThrowDustPuff(pawn.DrawPos, pawn.Map, 1f);
            pawn.pather.StopDead();
            pawn.Position = cell;
            pawn.Notify_Teleported(false, true);
            FleckMaker.ThrowDustPuff(pawn.DrawPos, pawn.Map, 1f);
        }
    }
}