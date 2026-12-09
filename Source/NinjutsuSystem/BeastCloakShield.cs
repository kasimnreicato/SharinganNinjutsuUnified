using System;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class BeastCloakShield
    {
        public static float Absorb(Pawn pawn,ref DamageInfo info)
        {
            if(pawn?.Dead!=false||info.Def==null||!info.Def.harmsHealth||!info.Def.ExternalViolenceFor(pawn)||
                info.Amount<=0||float.IsNaN(info.Amount)||float.IsInfinity(info.Amount))return 0;
            var record=JinchurikiHost.Record(pawn);
            var pool=record?.reservoir;var bond=pool?.bond;
            if(bond==null||bond.mode!=BeastChakraMode.Beast||!bond.cloak||bond.recharging||
                pool.rampaging||JinchurikiHost.Suppressed(pawn))return 0;
            float used=pool.Draw(record.tails,info.Amount,Find.TickManager.TicksGame);
            if(used<=0)return 0;
            info.SetAmount(Mathf.Max(0,info.Amount-used));
            if(bond.mode==BeastChakraMode.Off)BeastBondGameplay.Exhausted(pawn);
            return used;
        }
    }
}
