using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    public static class NinjaEnemyOcular147
    {
        // A generated enemy keeps this choice for its whole identity; no load rerolls.
        public static MangekyoTechnique Technique(int identity)
        {
            unchecked
            {
                uint x = (uint)identity ^ 0x62D9A743u;
                x ^= x >> 16; x *= 0x7FEB352Du; x ^= x >> 15;
                return (x & 1) == 0 ? MangekyoTechnique.Amaterasu : MangekyoTechnique.Tsukuyomi;
            }
        }
        public static bool CanOpen(Pawn pawn) =>
            pawn?.health?.hediffSet?.hediffs.Count(h => h.def.defName == "SC_MangekyoHediff" ||
                h.def.defName == "SC_EternalMangekyoHediff" || h.def.defName == "SC_RinneganHediff") >= 1 &&
            SusanooForms.Active(pawn) == null;

        public static bool TryOpen(Pawn pawn)
        {
            if (!NinjaClanPawns.Ready(pawn, false) || !CanOpen(pawn)) return false;
            var reserve = OcularPowerUtility.Comp(pawn);
            int now = Find.TickManager.TicksGame;
            if (reserve == null || now < reserve.enemySusanooRetryAt) return false;
            // Hostility, visibility and actual sight distinguish engagement from a nearby neutral visitor.
            if (!pawn.Map.mapPawns.AllPawnsSpawned.Any(e => NinjaClanPawns.Enemy(pawn, e) &&
                pawn.Position.DistanceToSquared(e.Position) <= 1600f &&
                GenSight.LineOfSight(pawn.Position, e.Position, pawn.Map, true))) return false;
            var def = DefDatabase<AbilityDef>.GetNamedSilentFail("SC_Susanoo");
            if (def == null) return false;
            SharinganAbilityUtility.Sync(pawn);
            Ability ability = pawn.abilities.GetAbility(def);
            if (!NinjutsuSystem.EnemyBattleAI161.Usable(ability) ||
                !OcularPowerUtility.CanPay(pawn, .15f, false)) return false;
            LocalTargetInfo self = pawn;
            if (!ability.verb.ValidateTarget(self, false) || !ability.verb.CanHitTarget(self) ||
                !ability.CanApplyOn(self) || ability.EffectComps?.Any(c => !c.Valid(self, false)) == true) return false;
            Job cast = ability.GetJob(self, LocalTargetInfo.Invalid);
            if (cast == null) return false;
            cast.expiryInterval = 900; cast.checkOverrideOnExpire = true; cast.playerForced = false;
            // The ordinary ability activation pays its real cost. This saved NPC-only
            // retry limit prevents shield breaks or interrupted warmups from spamming reopen.
            reserve.enemySusanooRetryAt = now + 1800;
            pawn.jobs.StartJob(cast, JobCondition.InterruptForced);
            var marker = NinjaClanPawns.Training(pawn);
            if (marker != null) { marker.nextCastTick = now + 120; marker.lastAbility = def.defName; }
            return true;
        }
    }
}
