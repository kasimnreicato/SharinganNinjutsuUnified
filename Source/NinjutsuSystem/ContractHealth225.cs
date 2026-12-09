using System.Runtime.CompilerServices;
using HarmonyLib;
using Verse;

namespace NinjutsuSystem
{
    internal static class ContractHealth225
    {
        internal sealed class State{public State(){}internal volatile bool dirty=true;internal bool fatal;internal int checkedAt;}
        static readonly ConditionalWeakTable<Pawn,State> states=new ConditionalWeakTable<Pawn,State>();
        internal static bool Fatal(Pawn pawn)
        {
            var state=states.GetOrCreateValue(pawn);int now=AnimalContracts166.Now;
            // Native Kill interception still sets fatalPending immediately.
            // Unchanged health needs no repeated organ/capacity scan. Retain a
            // one-second fallback for other mods with time-dependent conditions.
            if(state.dirty||now<state.checkedAt||now-state.checkedAt>=60)
            {state.fatal=AnimalContracts166.Fatal(pawn);state.dirty=false;state.checkedAt=now;}
            return state.fatal;
        }
        internal static void Dirty(Pawn pawn){if(pawn!=null&&states.TryGetValue(pawn,out var state))state.dirty=true;}
    }
    [HarmonyPatch(typeof(HediffSet),nameof(HediffSet.DirtyCache))]
    internal static class ContractHealthChanged225
    {static void Postfix(HediffSet __instance){ContractHealth225.Dirty(__instance.pawn);SummonGrowth166.Invalidate(__instance.pawn);Puppets227.Invalidate(__instance.pawn);}}
}
