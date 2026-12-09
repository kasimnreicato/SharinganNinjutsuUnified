using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    /// <summary>The host spends a common balance. Each beast retains its saved contribution.</summary>
    public static class JinchurikiChakraPool
    {
        public static float Current(Pawn pawn)
        {
            float total = 0f;
            foreach (var record in JinchurikiHost.Records(pawn))
                total += Stored(record.reservoir);
            return total;
        }

        public static float Capacity(Pawn pawn)
        {
            float total = 0f;
            foreach (var record in JinchurikiHost.Records(pawn))
                if (record.reservoir?.bond != null) total += record.reservoir.Capacity(record.tails);
            return total;
        }

        public static float RecoveryPerSecond(Pawn pawn)
        {
            var active = JinchurikiHost.Record(pawn)?.reservoir;
            if (active == null || active.borrowing || active.bond.mode != BeastChakraMode.Off ||
                active.bond.Transitioning) return 0f;
            float total = 0f;
            foreach (var record in JinchurikiHost.Records(pawn))
                if (record.reservoir?.bond != null) total += record.reservoir.RecoveryPerSecond(record.tails);
            return total;
        }

        public static float PairedAvailable(Pawn pawn) =>
            JinchurikiHost.CloakStage(pawn) < 1 ? 0f :
                Mathf.Min(Spendable(pawn), Mathf.Max(0f, ChakraUtility.Comp(pawn)?.chakra ?? 0f));

        public static float Spendable(Pawn pawn)
        {
            float total = 0f;
            foreach (var record in JinchurikiHost.Records(pawn))
                total += Usable(record.reservoir);
            return total;
        }

        private static float Stored(TailedBeastReservoir state)
        {
            float current = state?.energy ?? 0f;
            return current > 0f && !float.IsInfinity(current) ? current : 0f;
        }

        private static float Usable(TailedBeastReservoir state) =>
            state?.bond?.recharging == false ? Stored(state) : 0f;

        internal static bool UsesSharedPool(TailedBeastReservoir state, out Pawn pawn)
        {
            pawn = state.bond?.partner;
            return pawn != null && ReferenceEquals(JinchurikiHost.Record(pawn)?.reservoir, state);
        }

        internal static float Withdraw(Pawn pawn, TailedBeastReservoir active, int tails,
            float amount, int tick, bool reckless)
        {
            // Debit the active beast first. Only the remainder travels down
            // the roster, keeping consumption deterministic on saves and transfers.
            float left = amount - active.Withdraw(tails, Mathf.Min(Usable(active), amount), tick, reckless, pooled: true);
            if (left > 0f)
            {
                foreach (var record in JinchurikiHost.Records(pawn))
                {
                    var contributor = record.reservoir;
                    if (contributor == null || ReferenceEquals(contributor, active)) continue;
                    left -= contributor.Withdraw(record.tails, Mathf.Min(Usable(contributor), left),
                        tick, reckless, pooled: true);
                    if (left <= 0f) break;
                }
            }
            float spent = amount - left;
            if (spent > 0f)
            {
                active.lastDrawTick = tick;
                if (!reckless && !active.rampaging)
                    active.AddChakraRage(spent / Mathf.Max(1f, Capacity(pawn)) * 80f + spent * .01f, tick);
            }
            if (Spendable(pawn) <= .0001f)
            {
                active.bond.Exhaust();
                active.borrowing = false;
            }
            return spent;
        }

        internal static Snapshot Capture(Pawn pawn) => new Snapshot(pawn);

        internal sealed class Snapshot
        {
            private readonly HediffComp_Chakra chakra;
            private readonly float personal;
            private readonly List<Contribution> contributions = new List<Contribution>();

            internal Snapshot(Pawn pawn)
            {
                chakra = ChakraUtility.Comp(pawn);
                personal = chakra?.chakra ?? 0f;
                foreach (var binding in JinchurikiHost.Records(pawn))
                    if (binding.reservoir?.bond != null) contributions.Add(new Contribution(binding.reservoir));
            }

            internal void Restore()
            {
                if (chakra != null) chakra.chakra = personal;
                foreach (var contribution in contributions) contribution.Restore();
            }
        }

        private readonly struct Contribution
        {
            private readonly TailedBeastReservoir state;
            private readonly float energy, rage;
            private readonly int lastDraw, transitionTick;
            private readonly bool borrowing, fatigue, recharge, cloak, transformed, transitionCommitted, transitionLarge;
            private readonly BeastChakraMode mode;
            private readonly BeastFormTransition transition;

            internal Contribution(TailedBeastReservoir state)
            {
                this.state = state;
                energy = state.energy;
                rage = state.rage;
                lastDraw = state.lastDrawTick;
                borrowing = state.borrowing;
                var bond = state.bond;
                fatigue = bond.recoveryFatigue230;
                recharge = bond.recharging;
                cloak = bond.cloak;
                transformed = bond.transformed;
                mode = bond.mode;
                transition = bond.transition;
                transitionTick = bond.transitionTick;
                transitionCommitted = bond.transitionCommitted;
                transitionLarge = bond.transitionLarge;
            }

            internal void Restore()
            {
                state.energy = energy;
                state.rage = rage;
                state.lastDrawTick = lastDraw;
                state.borrowing = borrowing;
                var bond = state.bond;
                bond.recoveryFatigue230 = fatigue;
                bond.recharging = recharge;
                bond.cloak = cloak;
                bond.transformed = transformed;
                bond.mode = mode;
                bond.transition = transition;
                bond.transitionTick = transitionTick;
                bond.transitionCommitted = transitionCommitted;
                bond.transitionLarge = transitionLarge;
            }
        }
    }
}
