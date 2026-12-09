using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public enum NinjaBloodline
    {
        None = 0,
        Uchiha = 1,
        Uzumaki = 2,
        Senju = 3,
        Hyuga = 4,
        RikudoFate = 5,
        SenjuUzumaki = 6,
        UchihaUzumaki = 7,
        YinYangEyes = 8,
        JoganVessel = 9,
        SageByakugan = 10,
        OtsutsukiAtavism = 11
    }

    public static class NinjaBloodlineRules
    {
        public const string Uchiha = "NS_UchihaBloodline", Uzumaki = "NS_UzumakiBloodline", Senju = "NS_SenjuBloodline", Hyuga = "NS_HyugaByakugan";
        public const string RikudoFate = "NS_Bloodline_RikudoFate";
        public const string SenjuUzumaki = "NS_Bloodline_SenjuUzumaki";
        public const string UchihaUzumaki = "NS_Bloodline_UchihaUzumaki";
        public const string YinYangEyes = "NS_Bloodline_YinYangEyes";
        public const string JoganVessel = "NS_Bloodline_JoganVessel";
        public const string SageByakugan = "NS_Bloodline_SageByakugan";
        public const string OtsutsukiAtavism = "NS_Bloodline_Otsutsuki";
        public const float MinAwakeningAge = 4f;
        public const float MaxAwakeningAge = 15f;
        public const float AwakeningAge = MinAwakeningAge;

        public static readonly NinjaBloodline[] FusedKinds =
        {
            NinjaBloodline.RikudoFate,
            NinjaBloodline.SenjuUzumaki,
            NinjaBloodline.UchihaUzumaki,
            NinjaBloodline.YinYangEyes,
            NinjaBloodline.JoganVessel,
            NinjaBloodline.SageByakugan,
            NinjaBloodline.OtsutsukiAtavism
        };

        public static bool IsFused(NinjaBloodline kind) => (int)kind >= (int)NinjaBloodline.RikudoFate;

        public static NinjaBloodline Kind(string name)
        {
            switch (name)
            {
                case Uchiha: return NinjaBloodline.Uchiha;
                case Uzumaki: return NinjaBloodline.Uzumaki;
                case Senju: return NinjaBloodline.Senju;
                case Hyuga: return NinjaBloodline.Hyuga;
                case RikudoFate: return NinjaBloodline.RikudoFate;
                case SenjuUzumaki: return NinjaBloodline.SenjuUzumaki;
                case UchihaUzumaki: return NinjaBloodline.UchihaUzumaki;
                case YinYangEyes: return NinjaBloodline.YinYangEyes;
                case JoganVessel: return NinjaBloodline.JoganVessel;
                case SageByakugan: return NinjaBloodline.SageByakugan;
                case OtsutsukiAtavism: return NinjaBloodline.OtsutsukiAtavism;
                default: return NinjaBloodline.None;
            }
        }

        // Retained for binary compatibility with external assemblies (SpecialHeroes).
        public static float Bonus(bool uzumaki, bool senju) => (uzumaki ? 1000 : 0) + (senju ? 3000 : 0);
        public static float Recovery(bool uzumaki, bool senju) => senju ? 6 : uzumaki ? 4 : 1;
        public static float Vitality(bool uzumaki, bool senju) => (uzumaki ? 2.5f : 1) * (senju ? 4 : 1);

        public static float Bonus(NinjaBloodline kind)
        {
            switch (kind)
            {
                case NinjaBloodline.Uzumaki: return 1000f;
                case NinjaBloodline.Senju: return 3000f;
                case NinjaBloodline.RikudoFate: return 2000f;
                case NinjaBloodline.SenjuUzumaki: return 3500f;
                case NinjaBloodline.UchihaUzumaki: return 1200f;
                case NinjaBloodline.YinYangEyes: return 600f;
                case NinjaBloodline.JoganVessel: return 1000f;
                case NinjaBloodline.SageByakugan: return 2200f;
                case NinjaBloodline.OtsutsukiAtavism: return 5000f;
                default: return 0f;
            }
        }

        public static float Recovery(NinjaBloodline kind)
        {
            switch (kind)
            {
                case NinjaBloodline.Uzumaki: return 4f;
                case NinjaBloodline.Senju: return 6f;
                case NinjaBloodline.RikudoFate: return 5f;
                case NinjaBloodline.SenjuUzumaki: return 7f;
                case NinjaBloodline.UchihaUzumaki: return 4f;
                case NinjaBloodline.YinYangEyes: return 2.5f;
                case NinjaBloodline.JoganVessel: return 4f;
                case NinjaBloodline.SageByakugan: return 5f;
                case NinjaBloodline.OtsutsukiAtavism: return 8f;
                default: return 1f;
            }
        }

        public static float Vitality(NinjaBloodline kind)
        {
            switch (kind)
            {
                case NinjaBloodline.Uzumaki: return 2.5f;
                case NinjaBloodline.Senju: return 4f;
                case NinjaBloodline.RikudoFate: return 3f;
                case NinjaBloodline.SenjuUzumaki: return 4.5f;
                case NinjaBloodline.UchihaUzumaki: return 2.5f;
                case NinjaBloodline.YinYangEyes: return 1.5f;
                case NinjaBloodline.JoganVessel: return 2.5f;
                case NinjaBloodline.SageByakugan: return 3.5f;
                case NinjaBloodline.OtsutsukiAtavism: return 5f;
                default: return 1f;
            }
        }

        public static NinjaBloodline Natural(float roll) => roll >= 0 && roll < .002f ? NinjaBloodline.Senju :
            roll >= .002f && roll < .01f ? NinjaBloodline.Uzumaki : roll >= .01f && roll < .03f ? NinjaBloodline.Uchiha : NinjaBloodline.None;

        public static string DefName(NinjaBloodline kind)
        {
            switch (kind)
            {
                case NinjaBloodline.Senju: return Senju;
                case NinjaBloodline.Uzumaki: return Uzumaki;
                case NinjaBloodline.Uchiha: return Uchiha;
                case NinjaBloodline.Hyuga: return Hyuga;
                case NinjaBloodline.RikudoFate: return RikudoFate;
                case NinjaBloodline.SenjuUzumaki: return SenjuUzumaki;
                case NinjaBloodline.UchihaUzumaki: return UchihaUzumaki;
                case NinjaBloodline.YinYangEyes: return YinYangEyes;
                case NinjaBloodline.JoganVessel: return JoganVessel;
                case NinjaBloodline.SageByakugan: return SageByakugan;
                case NinjaBloodline.OtsutsukiAtavism: return OtsutsukiAtavism;
                default: return null;
            }
        }

        public static float RollAwakeningAge() => Rand.Range(MinAwakeningAge, MaxAwakeningAge);
        public static bool MayAwaken(float age, bool active, bool already) => active && !already && age >= AwakeningAge;
        public static bool MayAwaken(float age, bool active, bool already, float targetAge) =>
            active && !already && age >= Mathf.Clamp(targetAge, MinAwakeningAge, MaxAwakeningAge);

        public static void RestrictSelection(List<GeneDef> genes)
        {
            if (genes == null) return;
            var chosen = genes.FirstOrDefault(g => Kind(g?.defName) != NinjaBloodline.None);
            if (chosen != null) genes.RemoveAll(g => g != chosen && Kind(g?.defName) != NinjaBloodline.None);
        }
    }

    public static class NinjaBloodlines
    {
        public static bool Has(Pawn pawn, string name, bool inheritClone = true)
        {
            if (inheritClone) pawn = CloneTacticsPolicy.Source(pawn) ?? pawn;
            var list = pawn?.genes?.GenesListForReading; if (list == null) return false;
            Gene winner = null; NinjaBloodline highest = NinjaBloodline.None;
            for (int i = 0; i < list.Count; i++)
            {
                var kind = NinjaBloodlineRules.Kind(list[i].def.defName);
                if (kind > highest && list[i].Active) { highest = kind; winner = list[i]; }
            }
            return winner?.def.defName == name;
        }

        public static NinjaBloodline ActiveKind(Pawn pawn, bool inheritClone = true)
        {
            if (inheritClone) pawn = CloneTacticsPolicy.Source(pawn) ?? pawn;
            var genes = pawn?.genes?.GenesListForReading; var highest = NinjaBloodline.None;
            if (genes != null) for (int i = 0; i < genes.Count; i++)
                { var kind = NinjaBloodlineRules.Kind(genes[i].def.defName); if (kind > highest && genes[i].Active) highest = kind; }
            return highest;
        }

        public static bool ProvidesChakra(Pawn p) => ActiveKind(p) != NinjaBloodline.None;
        public static float CapacityBonus(Pawn p) => NinjaBloodlineRules.Bonus(ActiveKind(p));
        public static float RecoveryFactor(Pawn p) => NinjaBloodlineRules.Recovery(ActiveKind(p));
        public static float Vitality(Pawn p) => CloneTacticsPolicy.IsClone(p) ? 1f : NinjaBloodlineRules.Vitality(ActiveKind(p, false));

        // ── Cross-system heritage & fusion capability queries ──
        public static bool HasUchihaHeritage(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.Uchiha:
                case NinjaBloodline.RikudoFate:
                case NinjaBloodline.UchihaUzumaki:
                case NinjaBloodline.YinYangEyes:
                case NinjaBloodline.OtsutsukiAtavism:
                    return true;
                default:
                    return Has(p, NinjaBloodlineRules.Uchiha);
            }
        }

        public static bool HasUzumakiHeritage(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.Uzumaki:
                case NinjaBloodline.SenjuUzumaki:
                case NinjaBloodline.UchihaUzumaki:
                case NinjaBloodline.JoganVessel:
                case NinjaBloodline.OtsutsukiAtavism:
                    return true;
                default:
                    return Has(p, NinjaBloodlineRules.Uzumaki);
            }
        }

        public static bool HasByakuganHeritage(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.Hyuga:
                case NinjaBloodline.YinYangEyes:
                case NinjaBloodline.JoganVessel:
                case NinjaBloodline.SageByakugan:
                case NinjaBloodline.OtsutsukiAtavism:
                    return true;
                default:
                    return false;
            }
        }

        public static bool HasNativeMokutonBloodline(Pawn p)
        {
            var kind = ActiveKind(p);
            return kind == NinjaBloodline.SenjuUzumaki || kind == NinjaBloodline.OtsutsukiAtavism;
        }

        public static bool HasHashiramaCompat(Pawn p)
        {
            var kind = ActiveKind(p);
            return kind == NinjaBloodline.RikudoFate || kind == NinjaBloodline.SenjuUzumaki || kind == NinjaBloodline.OtsutsukiAtavism;
        }

        public static float OcularCostFactor(Pawn p)
        {
            var kind = ActiveKind(p);
            if (kind == NinjaBloodline.OtsutsukiAtavism) return .4f;
            return HasUchihaHeritage(p) ? .5f : 1f;
        }

        public static float OcularCapacityFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism: return 1.5f;
                case NinjaBloodline.UchihaUzumaki: return 1.35f;
                case NinjaBloodline.RikudoFate: return 1.2f;
                default: return 1f;
            }
        }

        public static float OcularRecoveryFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism: return 2.0f;
                case NinjaBloodline.UchihaUzumaki:
                case NinjaBloodline.RikudoFate: return 1.5f;
                default: return 1f;
            }
        }

        public static float OcularStrainFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism: return .35f;
                case NinjaBloodline.UchihaUzumaki: return .5f;
                case NinjaBloodline.RikudoFate: return .7f;
                default: return 1f;
            }
        }

        public static float SageIntakeFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism: return 1.8f;
                case NinjaBloodline.SenjuUzumaki: return 1.6f;
                case NinjaBloodline.RikudoFate:
                case NinjaBloodline.SageByakugan: return 1.25f;
                default: return 1f;
            }
        }

        public static float RampageBuildupFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism: return .4f;
                case NinjaBloodline.UchihaUzumaki: return .5f;
                case NinjaBloodline.RikudoFate:
                case NinjaBloodline.SenjuUzumaki: return .7f;
                default: return 1f;
            }
        }

        public static float ByakuganRadiusFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism:
                case NinjaBloodline.JoganVessel: return 1.35f;
                case NinjaBloodline.YinYangEyes:
                case NinjaBloodline.SageByakugan: return 1.2f;
                default: return 1f;
            }
        }

        public static float ByakuganCostFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism:
                case NinjaBloodline.JoganVessel: return .5f;
                case NinjaBloodline.SageByakugan: return .75f;
                default: return 1f;
            }
        }

        public static float HyugaDamageFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism:
                case NinjaBloodline.SageByakugan: return 1.35f;
                case NinjaBloodline.JoganVessel: return 1.25f;
                case NinjaBloodline.YinYangEyes: return 1.15f;
                default: return 1f;
            }
        }

        public static bool CanPierceStealth(Pawn p)
        {
            var kind = ActiveKind(p);
            return (kind == NinjaBloodline.JoganVessel || kind == NinjaBloodline.OtsutsukiAtavism) &&
                p?.Dead == false && !p.Downed && p.health?.capacities?.CapableOf(PawnCapacityDefOf.Sight) == true;
        }

        public static float ElementalLearningFactor(Pawn p)
        {
            switch (ActiveKind(p))
            {
                case NinjaBloodline.OtsutsukiAtavism: return 1.5f;
                case NinjaBloodline.RikudoFate:
                case NinjaBloodline.SenjuUzumaki: return 1.2f;
                default: return 1f;
            }
        }

        public static float GateDrainFactor(Pawn p)
        {
            var kind = ActiveKind(p);
            return kind == NinjaBloodline.SageByakugan || kind == NinjaBloodline.OtsutsukiAtavism ? .7f : 1f;
        }

        internal static void EnsureChakra(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null || pawn.skills == null || !ProvidesChakra(pawn)) return;
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            if (affinity != null && affinity.primary < 0)
            {
                var kind = ActiveKind(pawn);
                affinity.primary = kind == NinjaBloodline.Uchiha || kind == NinjaBloodline.RikudoFate ||
                    kind == NinjaBloodline.UchihaUzumaki || kind == NinjaBloodline.YinYangEyes ? 0
                    : kind == NinjaBloodline.Uzumaki || kind == NinjaBloodline.SenjuUzumaki ? 4
                    : kind == NinjaBloodline.Hyuga || kind == NinjaBloodline.JoganVessel || kind == NinjaBloodline.SageByakugan ? (int)ChakraNature.Wind
                    : 3;
                if (!affinity.innate.Contains(affinity.primary)) affinity.innate.Add(affinity.primary);
            }
            ChakraUtility.Ensure(pawn);
        }

        public static bool CanAwakenEye(Pawn pawn, BodyPartRecord part)
        {
            if (part == null || part.def?.tags?.Any(t => t.defName == "SightSource") != true || pawn.health.hediffSet.PartIsMissing(part)) return false;
            return !pawn.health.hediffSet.hediffs.Any(h => h.Part == part && (h is Hediff_AddedPart || OcularChakraCapacity.EyeBonus(h.def.defName) > 0 || h.def.defName == "SC_ByakuganHediff"));
        }

        public static int Awaken(Pawn pawn) => AwakenEyeHediff(pawn, "SC_SingleTomoeHediff", "NBG_Awakened");

        public static int AwakenByakugan(Pawn pawn, string messageKey = "NBF_AwakenedByakugan") =>
            AwakenEyeHediff(pawn, "SC_ByakuganHediff", messageKey);

        public static int AwakenHeterochromatic(Pawn pawn)
        {
            if (pawn?.Dead != false || CloneTacticsPolicy.IsClone(pawn) || Puppets227.Profile(pawn) != null) return 0;
            var sharingan = DefDatabase<HediffDef>.GetNamedSilentFail("SC_SingleTomoeHediff");
            var byakugan = DefDatabase<HediffDef>.GetNamedSilentFail("SC_ByakuganHediff");
            if (sharingan == null && byakugan == null) return 0;

            var eyes = pawn.RaceProps.body.AllParts.Where(p => CanAwakenEye(pawn, p)).Take(2).ToList();
            if (eyes.Count == 0) return 0;

            bool hasSharingan = pawn.health.hediffSet.hediffs.Any(h => OcularChakraCapacity.EyeBonus(h.def.defName) > 0);
            bool hasByakugan = pawn.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_ByakuganHediff");
            int count = 0;
            for (int i = 0; i < eyes.Count; i++)
            {
                HediffDef chosen;
                if (!hasSharingan && sharingan != null) { chosen = sharingan; hasSharingan = true; }
                else if (!hasByakugan && byakugan != null) { chosen = byakugan; hasByakugan = true; }
                else chosen = (i == 0 ? sharingan : byakugan) ?? sharingan ?? byakugan;
                if (chosen == null) continue;
                pawn.health.AddHediff(chosen, eyes[i]);
                count++;
            }
            if (count > 0)
            {
                EnsureChakra(pawn);
                if (pawn.Spawned)
                {
                    pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                    if (pawn.Faction == Faction.OfPlayer)
                        Messages.Message(NinjaLocalization.T("NBF_AwakenedTwinEyes", pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
                }
            }
            return count;
        }

        private static int AwakenEyeHediff(Pawn pawn, string hediffDefName, string messageKey)
        {
            if (pawn?.Dead != false || CloneTacticsPolicy.IsClone(pawn) || Puppets227.Profile(pawn) != null) return 0;
            var def = DefDatabase<HediffDef>.GetNamedSilentFail(hediffDefName); if (def == null) return 0;
            int count = 0;
            foreach (var eye in pawn.RaceProps.body.AllParts.Where(p => CanAwakenEye(pawn, p)).Take(2).ToList())
            { pawn.health.AddHediff(def, eye); count++; }
            if (count > 0)
            {
                EnsureChakra(pawn);
                if (pawn.Spawned)
                {
                    pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                    if (pawn.Faction == Faction.OfPlayer && !string.IsNullOrEmpty(messageKey))
                        Messages.Message(NinjaLocalization.T(messageKey, pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent, false);
                }
            }
            return count;
        }

        public static int AwakenForBloodline(Pawn pawn, NinjaBloodline kind)
        {
            switch (kind)
            {
                case NinjaBloodline.Uchiha:
                case NinjaBloodline.RikudoFate:
                case NinjaBloodline.UchihaUzumaki:
                    return Awaken(pawn);
                case NinjaBloodline.Hyuga:
                case NinjaBloodline.JoganVessel:
                case NinjaBloodline.SageByakugan:
                    return AwakenByakugan(pawn);
                case NinjaBloodline.YinYangEyes:
                case NinjaBloodline.OtsutsukiAtavism:
                    return AwakenHeterochromatic(pawn);
                default:
                    return 0;
            }
        }
    }

    public sealed class Gene_NinjaBloodline : Gene
    {
        private bool awakened; private int nextRegrowth = -1, lastPulse = -1;
        private float awakeningAge = -1f;

        public float AwakeningAge => awakeningAge > 0f ? awakeningAge : (awakeningAge = NinjaBloodlineRules.RollAwakeningAge());

        public override void PostAdd()
        {
            base.PostAdd();
            if (awakeningAge < 0f) awakeningAge = NinjaBloodlineRules.RollAwakeningAge();
            if (Active)
            {
                NinjaBloodlines.EnsureChakra(pawn);
                Mokuton.Refresh(pawn);
            }
        }

        public override void PostRemove()
        {
            base.PostRemove();
            var c = ChakraUtility.Comp(pawn); if (c != null) c.chakra = Mathf.Min(c.chakra, c.Maximum);
            if (pawn?.Spawned == true) ChakraUtility.Ensure(pawn);
        }

        public override void Tick() { base.Tick(); Pulse(1); }
        public override void TickInterval(int delta) { base.TickInterval(delta); Pulse(delta); }

        private void Pulse(int delta)
        {
            if (!Active || !NinjaBloodlines.Has(pawn, def.defName, false) || pawn?.Dead != false || Find.TickManager == null || CloneTacticsPolicy.IsClone(pawn)) return;
            int now = Find.TickManager.TicksGame;
            if (lastPulse == now || !pawn.IsHashIntervalTick(60, delta)) return; lastPulse = now;
            if (pawn.IsHashIntervalTick(600, delta))
            {
                NinjaBloodlines.EnsureChakra(pawn);
                Mokuton.Refresh(pawn);
            }
            var kind = NinjaBloodlineRules.Kind(def.defName);

            // Eye awakening between ages 4 and 15 for base & fused eye bloodlines
            if (awakeningAge < 0f) awakeningAge = NinjaBloodlineRules.RollAwakeningAge();
            if (NinjaBloodlineRules.MayAwaken(pawn.ageTracker.AgeBiologicalYearsFloat, Active, awakened, awakeningAge))
            {
                bool eyeKind = kind == NinjaBloodline.Uchiha || kind == NinjaBloodline.RikudoFate ||
                    kind == NinjaBloodline.UchihaUzumaki || kind == NinjaBloodline.YinYangEyes ||
                    kind == NinjaBloodline.JoganVessel || kind == NinjaBloodline.SageByakugan ||
                    kind == NinjaBloodline.OtsutsukiAtavism;
                if (eyeKind)
                {
                    int added = NinjaBloodlines.AwakenForBloodline(pawn, kind);
                    awakened = added > 0 || pawn.health.hediffSet.hediffs.Any(h =>
                        OcularChakraCapacity.EyeBonus(h.def.defName) > 0 || h.def.defName == "SC_ByakuganHediff");
                }
            }

            // Wound healing & limb regeneration for Senju-family & Otsutsuki bloodlines
            int woundCount = 0;
            float healPerWound = 0f;
            bool regrowLimb = false;
            switch (kind)
            {
                case NinjaBloodline.Senju:
                case NinjaBloodline.SenjuUzumaki:
                case NinjaBloodline.OtsutsukiAtavism:
                    woundCount = 6; healPerWound = 2f; regrowLimb = true;
                    break;
                case NinjaBloodline.SageByakugan:
                    woundCount = 4; healPerWound = 1.5f;
                    break;
                case NinjaBloodline.RikudoFate:
                    woundCount = 3; healPerWound = 1.2f;
                    break;
            }
            if (woundCount <= 0) return;

            foreach (var injury in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(h => h.Severity > 0).OrderByDescending(h => h.Severity).Take(woundCount).ToList())
                injury.Heal(healPerWound);

            if (!regrowLimb) return;
            if (nextRegrowth < 0) nextRegrowth = now + 60000;
            if (now < nextRegrowth) return; nextRegrowth = now + 60000;
            var missing = pawn.health.hediffSet.GetMissingPartsCommonAncestors().Where(h => h.Part != null).OrderBy(h => h.Part.coverageAbs).FirstOrDefault();
            if (missing != null) pawn.health.RestorePart(missing.Part, missing, true);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref awakened, "ninjaBloodlineAwakened");
            Scribe_Values.Look(ref nextRegrowth, "ninjaBloodlineRegrowth", -1);
            Scribe_Values.Look(ref awakeningAge, "ninjaBloodlineAwakeningAge", -1f);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) lastPulse = -1;
        }
    }

    [HarmonyPatch(typeof(Pawn), "get_HealthScale")]
    internal static class NinjaBloodlineVitalityPatch
    { private static void Postfix(Pawn __instance, ref float __result) => __result *= NinjaBloodlines.Vitality(__instance); }

    [HarmonyPatch(typeof(Dialog_CreateXenotype), "OnGenesChanged")]
    internal static class NinjaBloodlineSelectionPatch
    {
        private static void Prefix(List<GeneDef> ___selectedGenes) => NinjaBloodlineRules.RestrictSelection(___selectedGenes);
    }

    [HarmonyPatch(typeof(PawnGenerator), "GenerateNewPawnInternal")]
    internal static class NinjaBloodlineGenerationPatch
    {
        private static void Postfix(Pawn __result, PawnGenerationRequest __0)
        {
            if (!ModsConfig.BiotechActive || __result?.genes == null || __result.Dead || !__result.RaceProps.Humanlike ||
                __0.Context != PawnGenerationContext.NonPlayer || __0.AllowedDevelopmentalStages.Newborn() || __result.Faction?.def?.isPlayer == true ||
                __0.ForcedCustomXenotype != null || __0.ForcedEndogenes?.Count > 0 || __0.ForcedXenogenes?.Count > 0 ||
                __result.genes.Xenotype != XenotypeDefOf.Baseliner || __result.genes.GenesListForReading.Any(g => NinjaBloodlineRules.Kind(g.def.defName) != NinjaBloodline.None)) return;
            string name = NinjaBloodlineRules.DefName(NinjaBloodlineRules.Natural(Rand.Value)); if (name == null) return;
            var def = DefDatabase<GeneDef>.GetNamedSilentFail(name); if (def != null) __result.genes.AddGene(def, false);
        }
    }
}
