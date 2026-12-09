using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class BeastSignatureSkills
    {
        private enum TargetKind { Self, Cell, GroundOrEnemy, Enemy, Ally }

        private sealed class Skill
        {
            internal readonly int Tail, Cooldown;
            internal readonly float Cost, Range;
            internal readonly bool Transformed;
            internal readonly TargetKind Target;
            internal string Key => $"NSBS_{(Transformed ? "Beast" : "Cloak")}{Tail}";

            internal Skill(int tail, bool transformed, float cost, int seconds, float range, TargetKind target)
            {
                Tail = tail;
                Transformed = transformed;
                Cost = cost;
                Cooldown = seconds * 60;
                Range = range;
                Target = target;
            }
        }

        private static readonly Skill[] Cloak =
        {
            new Skill(1, false, 50, 14, 0, TargetKind.Self),
            new Skill(2, false, 35, 6, 6, TargetKind.GroundOrEnemy),
            new Skill(3, false, 40, 9, 0, TargetKind.Self),
            new Skill(4, false, 55, 12, 0, TargetKind.Self),
            new Skill(5, false, 35, 6, 6, TargetKind.Cell),
            new Skill(6, false, 40, 7, 14, TargetKind.Enemy),
            new Skill(7, false, 45, 9, 10, TargetKind.Cell),
            new Skill(8, false, 65, 12, 12, TargetKind.Ally),
            new Skill(9, false, 35, 12, 12, TargetKind.Ally),
        };

        private static readonly Skill[] Beast =
        {
            new Skill(1, true, 110, 16, 24, TargetKind.Cell),
            new Skill(2, true, 105, 12, BeastSignatureTransformed.BreathRange, TargetKind.GroundOrEnemy),
            new Skill(3, true, 100, 15, 7, TargetKind.GroundOrEnemy),
            new Skill(4, true, 140, 18, 28, TargetKind.Cell),
            new Skill(5, true, 90, 12, BeastSignatureTransformed.RushRange, TargetKind.Enemy),
            new Skill(6, true, 120, 15, 22, TargetKind.Cell),
            new Skill(7, true, 80, 10, 32, TargetKind.GroundOrEnemy),
            new Skill(8, true, 130, 18, 10, TargetKind.Cell),
            new Skill(9, true, 145, 14, 20, TargetKind.Enemy),
        };

        private static Skill GetSkill(int tail, bool transformed) =>
            tail >= 1 && tail <= 9 ? (transformed ? Beast : Cloak)[tail - 1] : null;

        private static bool CorrectForm(Pawn pawn, TailedBeastRecord record, Skill skill) =>
            skill != null && pawn?.RaceProps?.Humanlike == true && record?.tails == skill.Tail &&
            record.reservoir.bond.mode == BeastChakraMode.Beast &&
            record.reservoir.bond.Stage >= 2 && !record.reservoir.bond.Transitioning &&
            record.reservoir.bond.transformed == skill.Transformed;

        internal static bool ActiveForm(Pawn pawn, bool transformed)
        {
            TailedBeastRecord record = JinchurikiHost.Record(pawn);
            return CorrectForm(pawn, record, GetSkill(record?.tails ?? 0, transformed));
        }

        private static string Blocked(Pawn pawn, TailedBeastRecord record, Skill skill)
        {
            if (!CorrectForm(pawn, record, skill)) return "NSBS_WrongForm";
            if (!JinchurikiHost.Ready(pawn) || pawn.InMentalState || JinchurikiHost.Suppressed(pawn) ||
                SealingArts.Blocked(pawn, "NS_BeastSignature", out _) ||
                WoodBindings.BlocksAttack(pawn) || record.reservoir.rampaging)
                return "NBH_NotReady";
            int next = skill.Transformed ? record.reservoir.nextBeastSignatureTick : record.reservoir.nextCloakSignatureTick;
            if (Find.TickManager.TicksGame < next) return "NSBS_Cooling";
            if (record.reservoir.PairedAvailable < skill.Cost) return "NSBS_NotEnough";
            return null;
        }

        private static bool TargetAllowed(Pawn pawn, Skill skill, LocalTargetInfo target)
        {
            if (!target.IsValid || pawn.Map == null || !target.Cell.InBounds(pawn.Map) ||
                (target.HasThing && (!target.Thing.Spawned || target.Thing.Map != pawn.Map)) ||
                !pawn.Position.InHorDistOf(target.Cell, skill.Range))
                return false;

            bool targetAllowed;
            switch (skill.Target)
            {
                case TargetKind.Self:
                    targetAllowed = target.Pawn == pawn;
                    break;
                case TargetKind.Ally:
                    targetAllowed = target.Pawn != pawn && target.Pawn?.Dead == false &&
                        BeastSignatureEffects.Allies(pawn, target.Pawn) &&
                        GenSight.LineOfSight(pawn.Position, target.Cell, pawn.Map);
                    break;
                case TargetKind.Enemy:
                    targetAllowed = BeastSignatureEffects.Hostile(pawn, target.Pawn) &&
                        ((skill.Transformed && skill.Tail == 5) || GenSight.LineOfSight(pawn.Position, target.Cell, pawn.Map));
                    break;
                default:
                    targetAllowed = target.Cell != pawn.Position &&
                        (!target.HasThing || (skill.Target == TargetKind.GroundOrEnemy &&
                            BeastSignatureEffects.Hostile(pawn, target.Pawn)));
                    break;
            }

            return targetAllowed && (skill.Transformed
                ? BeastSignatureTransformed.CanUse(pawn, skill.Tail, target)
                : BeastSignatureCloak.CanUse(pawn, skill.Tail, target));
        }

        private static float Cost(Skill skill, TailedBeastRecord record, LocalTargetInfo target)
        {
            if (skill.Transformed || skill.Tail != 9) return skill.Cost;
            var chakra = ChakraUtility.Comp(target.Pawn);
            float missing = chakra == null ? 0 : Mathf.Max(0, chakra.Maximum - chakra.chakra);
            return skill.Cost + Mathf.Min(150f, missing, Mathf.Max(0, record.reservoir.PairedAvailable - skill.Cost));
        }

        internal static bool TryCast(Pawn pawn, int tail, bool transformed, LocalTargetInfo target, out string failure)
        {
            Skill skill = GetSkill(tail, transformed);
            TailedBeastRecord record = JinchurikiHost.Record(pawn);
            failure = Blocked(pawn, record, skill);
            if (failure != null) return false;
            if (!TargetAllowed(pawn, skill, target))
            {
                failure = "NSBS_InvalidTarget";
                return false;
            }
            float paid = Cost(skill, record, target);
            TailedBeastReservoir reservoir = record.reservoir;
            var debit = JinchurikiChakraPool.Capture(pawn);
            if (!JinchurikiHost.Draw(pawn, paid))
            {
                debit.Restore();
                failure = "NSBS_NotEnough";
                return false;
            }

            bool cast = transformed
                ? BeastSignatureTransformed.Cast(pawn, tail, target, paid)
                : BeastSignatureCloak.Cast(pawn, tail, target, paid);
            if (!cast)
            {
                debit.Restore();
                failure = "NSBS_InvalidTarget";
                return false;
            }

            int ready = Find.TickManager.TicksGame + skill.Cooldown;
            if (transformed) reservoir.nextBeastSignatureTick = ready;
            else reservoir.nextCloakSignatureTick = ready;
            return true;
        }

        internal static Command CommandFor(Pawn pawn, TailedBeastRecord record, Texture2D icon)
        {
            Skill skill = GetSkill(record.tails, record.reservoir.bond.transformed);
            if (!CorrectForm(pawn, record, skill)) return null;

            string cost = !skill.Transformed && skill.Tail == 9
                ? NinjaLocalization.T("NSBS_SupportCost") : skill.Cost.ToString("0");
            string desc = NinjaLocalization.T(skill.Key + "Help") + "\n" +
                NinjaLocalization.T("NSBS_Numbers", cost, skill.Cooldown / 60);
            if (skill.Range > 0) desc += "\n" + NinjaLocalization.T("NSBS_Range", skill.Range);

            void CastAt(LocalTargetInfo target)
            {
                if (!TryCast(pawn, skill.Tail, skill.Transformed, target, out string reason))
                    Messages.Message(NinjaLocalization.T(reason), pawn, MessageTypeDefOf.RejectInput, false);
            }

            var command = new Command_Action
            {
                defaultLabel = NinjaLocalization.T(skill.Key),
                defaultDesc = desc,
                icon = icon,
                action = () =>
                {
                    if (skill.Target == TargetKind.Self)
                    {
                        CastAt(pawn);
                        return;
                    }
                    var parameters = new TargetingParameters
                    {
                        canTargetSelf = false,
                        canTargetPawns = skill.Target != TargetKind.Cell,
                        canTargetBuildings = false,
                        canTargetLocations = skill.Target == TargetKind.Cell || skill.Target == TargetKind.GroundOrEnemy,
                    };
                    Find.Targeter.BeginTargeting(parameters, CastAt, target =>
                    {
                        Vector3 center = pawn.Position.ToVector3Shifted();
                        center.y = AltitudeLayer.MetaOverlays.AltitudeFor();
                        GenDraw.DrawCircleOutline(center, skill.Range);
                        if (target.IsValid) GenDraw.DrawTargetHighlight(target);
                    }, target => Blocked(pawn, JinchurikiHost.Record(pawn), skill) == null &&
                        TargetAllowed(pawn, skill, target), pawn, null, icon, true, null, null);
                }
            };
            string blocked = Blocked(pawn, record, skill);
            if (blocked != null) command.Disable(NinjaLocalization.T(blocked));
            return command;
        }
    }

    internal static class BeastSignatureEffects
    {
        internal static bool Allies(Pawn caster, Pawn target)
        {
            Faction faction = caster?.Faction;
            return faction != null && target?.Faction != null &&
                (faction == target.Faction || faction.RelationKindWith(target.Faction) == FactionRelationKind.Ally);
        }

        internal static bool Hostile(Pawn caster, Pawn target) =>
            caster != null && target?.Spawned == true && target != caster && !target.Dead &&
            target.Map == caster.Map && target.HostileTo(caster) &&
            !ShadowCloneNinjutsuSafety.Protects(caster, target);

        internal static IEnumerable<Pawn> Enemies(Pawn caster, IntVec3 cell, float radius) =>
            GenRadial.RadialDistinctThingsAround(cell, caster.Map, radius, true)
                .OfType<Pawn>().Where(p => Hostile(caster, p)).ToArray();

        internal static void Damage(Pawn caster, Thing target, DamageDef damage, float amount, float armor = 0f)
        {
            if (target?.Spawned != true || target.Destroyed || amount <= 0f ||
                (target is Pawn pawn && !Hostile(caster, pawn))) return;
            // The spell decides collision. The existing damage scope still applies
            // ninja target multipliers and the destruction settings.
            using (NinjutsuWalls204.Push(caster))
            using (NinjutsuWalls204.Direct())
                ShadowCloneNinjutsuSafety.Hit(target, new DamageInfo(damage, amount, armor, -1, caster));
        }

        internal static void Knockback(Pawn caster, Pawn target, int cells)
        {
            if (!Hostile(caster, target) || cells <= 0) return;
            Map map = target.Map;
            IntVec3 start = target.Position, end = start;
            Vector3 direction = (start - caster.Position).ToVector3().normalized;
            if (direction.sqrMagnitude < .01f) return;
            for (int i = 1; i <= cells; i++)
            {
                IntVec3 cell = start + new IntVec3(Mathf.RoundToInt(direction.x * i), 0, Mathf.RoundToInt(direction.z * i));
                if (cell == end) continue;
                if (!cell.InBounds(map) || !cell.Standable(map) || NinjutsuWalls204.Blocks(cell.GetEdifice(map)) ||
                    cell.GetFirstPawn(map) != null) break;
                if (cell.x != end.x && cell.z != end.z &&
                    (!new IntVec3(end.x, 0, cell.z).Standable(map) || !new IntVec3(cell.x, 0, end.z).Standable(map)))
                    break;
                end = cell;
            }
            if (end != start) NinjaKnockbackMovement.Move(target, end);
        }
    }
}
