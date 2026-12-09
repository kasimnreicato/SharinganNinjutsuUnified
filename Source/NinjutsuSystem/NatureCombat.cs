using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class NatureCombat
    {
        // A volley keeps the same elemental contest for each pawn it strikes.
        private static readonly Dictionary<long, bool> Negated = new Dictionary<long, bool>();
        private static readonly Dictionary<long, int> PushedAt = new Dictionary<long, int>();
        private static int lastCleanup;
        private static readonly AccessTools.StructFieldRef<DamageInfo,float> ArmorPenetration=AccessTools.StructFieldRefAccess<DamageInfo,float>("armorPenetrationInt");
        public static bool Hit(Thing target, DamageInfo info, ChakraNature nature, int volley = 0)
            => Hit(target, info, nature, volley, true);
        public static bool Hit(Thing target, DamageInfo info, ChakraNature nature, int volley, bool applyControlEffects)
        {
            if (target == null || target.Destroyed || ElementalLootProtection.IsLoot(target)) return false;
            if (!NinjutsuWalls204.BeforeDamage(target,ref info,out var wallHit)) return false;
            if(target is Pawn evader&&NinjutsuAvoidance205.BeforeDamage?.Invoke(evader)==true)return false;
            Pawn defender = target as Pawn;
            Pawn caster = info.Instigator as Pawn;
            if (ShadowCloneNinjutsuSafety.Protects(caster, target)) return false;
            if(target.Spawned)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(target.Map)).SteamContact(nature,target.Position);
            if (!ElementalPressure.StatusContest(caster, nature, defender)) return false;
            if (target.Spawned && (nature == ChakraNature.Water
                ? !FiveElementUtility.Extinguish(target.Position, target.Map, caster)
                : nature == ChakraNature.Wind ? !ElementalPressure.Wind(caster, target.Position, target.Map)
                : !ElementalPressure.Touch(caster, nature, target.Position, target.Map, nature == ChakraNature.Fire ? 10 : 60))) return false;
            HediffComp_ChakraAffinity affinity = ChakraAffinityUtility.Get(defender);
            float factor = affinity == null || affinity.HasNoChakra || affinity.primary < 0 ? 1f :
                ChakraAffinityRules.Counter((int)nature, affinity.primary);
            // Superior chakra can defeat an unfavorable affinity; it cannot
            // be randomly erased after winning that power comparison.
            if (factor == .5f && defender != null && ElementalPressure.Overcomes(
                ElementalPressure.Strength(caster, nature), nature,
                ElementalPressure.DefenseStrength(defender, (ChakraNature)affinity.primary), (ChakraNature)affinity.primary)) factor = 1f;
            if (factor == .5f)
            {
                long key = ((long)(volley == 0 ? Find.TickManager.TicksGame : volley) << 32) | (uint)target.thingIDNumber;
                if (!Negated.TryGetValue(key, out bool failed))
                { failed = Rand.Chance(.5f*(1f-ChakraTrainingRules.ResistanceBypass(caster,nature))); Negated[key] = failed; }
                if (failed)
                {
                    if (target.Spawned) FleckMaker.ThrowDustPuff(target.DrawPos, target.Map, .5f);
                    return false;
                }
            }
            float resistance=factor==.5f?ChakraTrainingRules.ResistanceBypass(caster,nature):0f;
            float trainedFactor=factor==1.5f?factor*ChakraTrainingRules.CounterFactor(caster,nature):Mathf.Lerp(factor,1f,resistance);
            info.SetAmount(info.Amount * trainedFactor);
            ArmorPenetration(ref info)+=ChakraTrainingRules.ArmorPenetration(caster,nature);
            FiveElementUtility.Interact(target, nature, ref info);
            if (factor == 1.5f && defender?.apparel != null)
                foreach (CompShield shield in defender.apparel.WornApparel.Select(a => a.TryGetComp<CompShield>()).Where(c => c != null))
                    if (shield.ShieldState == ShieldState.Active) AccessTools.Method(typeof(CompShield), "Break")?.Invoke(shield, null);
            using(NinjutsuAsh.Begin())using(NinjutsuWalls204.Direct())
                NinjutsuWalls204.AfterDamage(wallHit,ShadowCloneNinjutsuSafety.Hit(target, info));
            if (applyControlEffects && factor == 1.5f && defender != null && NinjutsuCastFeedback.CurrentAbility(defender) != null)
                NinjutsuCastState.ForceInterrupt(defender);
            if (applyControlEffects && factor == 1.5f && defender?.Spawned == true && caster?.Spawned == true &&
                defender.Map == caster.Map && !FiveElementUtility.Restrained(defender))
            {
                long key = ((long)caster.thingIDNumber << 32) | (uint)defender.thingIDNumber;
                int now = Find.TickManager.TicksGame;
                if (!PushedAt.TryGetValue(key, out int prior) || now - prior > 20)
                {
                    PushedAt[key] = now;
                    IntVec3 away = defender.Position - caster.Position;
                    IntVec3 cell = defender.Position + new IntVec3(Math.Sign(away.x), 0, Math.Sign(away.z));
                    if (cell.InBounds(defender.Map) && cell.Walkable(defender.Map) && cell.GetFirstPawn(defender.Map) == null)
                    { NinjaKnockbackMovement.Move(defender, cell); }
                    if (nature == ChakraNature.Fire) NinjutsuGroundFire.TryIgniteNative(defender.Position, defender.Map, caster, 1.3f);
                }
            }
            if (Find.TickManager.TicksGame - lastCleanup > 6000)
            { Negated.Clear(); PushedAt.Clear(); lastCleanup = Find.TickManager.TicksGame; }
            return true;
        }
    }
    public static class NinjutsuAvoidance205
    {
        public static Func<Pawn,bool> BeforeDamage;
    }
}
