using System;
using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using System.Runtime.CompilerServices;
using Verse;

namespace SharinganCybernetics
{
    public static class RaijinEvasion208
    {
        // A tactical pause before automatic re-entry, never an ability cooldown:
        // another incoming hit or a player blink can teleport immediately.
        public const int ReengageDelay=30;
        sealed class RecentEvasion
        {
            public RecentEvasion(){}
            public Map map;public IntVec3 origin;public int tick=-999999;
        }
        static readonly ConditionalWeakTable<Pawn,RecentEvasion> Recent=new ConditionalWeakTable<Pawn,RecentEvasion>();
        public static IEnumerable<IntVec3> Destinations(Pawn p)
        {
            var from=p.Position;var recent=Recent.GetOrCreateValue(p);
            var burstOrigin=recent.map==p.Map&&GenTicks.TicksGame-recent.tick<=ReengageDelay?recent.origin:from;
            var legal=AutoFlyingRaijin186.CoordinateCells(p)
                .SelectMany(mark=>GenRadial.RadialCellsAround(mark,2f,true)).Distinct()
                .Where(cell=>cell.DistanceToSquared(from)>=4&&FlyingRaijinUtility.SafeLanding(p,cell,p.Map)&&
                    !cell.Fogged(p.Map)&&(p.Drafted||cell.InAllowedArea(p))).ToList();
            // Several damage packets in one frame must not ping-pong back to
            // the attacked cell. Prefer another legal edge of the same mark.
            var away=legal.Where(cell=>cell.DistanceToSquared(burstOrigin)>=4).ToList();
            return (away.Count>0?away:legal).OrderByDescending(cell=>cell.DistanceToSquared(from));
        }
        public static bool TryBlink(Pawn p,IntVec3 cell)
        {
            var from=p.Position;var chakra=ChakraUtility.PaymentComp(p);float before=chakra?.chakra??0f;
            float cost=AutoFlyingRaijin186.ActualCost(p);
            if(Raijin205.Blink(p,cell)&&p.Spawned&&p.Position.DistanceToSquared(from)>=4)
            {
                var recent=Recent.GetOrCreateValue(p);
                if(recent.map!=p.Map||GenTicks.TicksGame-recent.tick>ReengageDelay){recent.origin=from;recent.map=p.Map;}
                recent.tick=GenTicks.TicksGame;return true;
            }
            // Do not report an avoided hit for an effect-only/cancelled teleport,
            // and refund at most this failed blink's own actual chakra cost.
            if(chakra!=null)chakra.chakra=Math.Min(chakra.Maximum,chakra.chakra+Math.Min(cost,Math.Max(0f,before-chakra.chakra)));
            return false;
        }
    }
}
