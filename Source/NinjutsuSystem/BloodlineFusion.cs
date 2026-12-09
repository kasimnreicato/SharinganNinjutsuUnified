using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [Flags]
    public enum BloodlineRoot
    {
        None = 0,
        Uchiha = 1,
        Uzumaki = 2,
        Senju = 4,
        Hyuga = 8
    }

    public static class BloodlineFusionRules
    {
        public const string RecessiveUchiha = "NS_Recessive_Uchiha";
        public const string RecessiveUzumaki = "NS_Recessive_Uzumaki";
        public const string RecessiveSenju = "NS_Recessive_Senju";
        public const string RecessiveHyuga = "NS_Recessive_Hyuga";

        private static readonly BloodlineRoot[] SingleRoots =
        {
            BloodlineRoot.Uchiha,
            BloodlineRoot.Uzumaki,
            BloodlineRoot.Senju,
            BloodlineRoot.Hyuga
        };

        public static BloodlineRoot RecessiveKind(string defName)
        {
            switch (defName)
            {
                case RecessiveUchiha: return BloodlineRoot.Uchiha;
                case RecessiveUzumaki: return BloodlineRoot.Uzumaki;
                case RecessiveSenju: return BloodlineRoot.Senju;
                case RecessiveHyuga: return BloodlineRoot.Hyuga;
                default: return BloodlineRoot.None;
            }
        }

        public static string RecessiveDefName(BloodlineRoot root)
        {
            switch (root)
            {
                case BloodlineRoot.Uchiha: return RecessiveUchiha;
                case BloodlineRoot.Uzumaki: return RecessiveUzumaki;
                case BloodlineRoot.Senju: return RecessiveSenju;
                case BloodlineRoot.Hyuga: return RecessiveHyuga;
                default: return null;
            }
        }

        public static BloodlineRoot Roots(NinjaBloodline kind)
        {
            switch (kind)
            {
                case NinjaBloodline.Uchiha: return BloodlineRoot.Uchiha;
                case NinjaBloodline.Uzumaki: return BloodlineRoot.Uzumaki;
                case NinjaBloodline.Senju: return BloodlineRoot.Senju;
                case NinjaBloodline.Hyuga: return BloodlineRoot.Hyuga;
                case NinjaBloodline.RikudoFate: return BloodlineRoot.Uchiha | BloodlineRoot.Senju;
                case NinjaBloodline.SenjuUzumaki: return BloodlineRoot.Senju | BloodlineRoot.Uzumaki;
                case NinjaBloodline.UchihaUzumaki: return BloodlineRoot.Uchiha | BloodlineRoot.Uzumaki;
                case NinjaBloodline.YinYangEyes: return BloodlineRoot.Uchiha | BloodlineRoot.Hyuga;
                case NinjaBloodline.JoganVessel: return BloodlineRoot.Hyuga | BloodlineRoot.Uzumaki;
                case NinjaBloodline.SageByakugan: return BloodlineRoot.Hyuga | BloodlineRoot.Senju;
                case NinjaBloodline.OtsutsukiAtavism:
                    return BloodlineRoot.Uchiha | BloodlineRoot.Uzumaki | BloodlineRoot.Senju | BloodlineRoot.Hyuga;
                default: return BloodlineRoot.None;
            }
        }

        public static bool CanOtsutsuki(BloodlineRoot combined) =>
            (combined & BloodlineRoot.Uchiha) != 0 &&
            (combined & BloodlineRoot.Hyuga) != 0 &&
            ((combined & BloodlineRoot.Senju) != 0 || (combined & BloodlineRoot.Uzumaki) != 0);

        public static NinjaBloodline PairFusion(BloodlineRoot a, BloodlineRoot b)
        {
            if (a == BloodlineRoot.None || b == BloodlineRoot.None || a == b) return NinjaBloodline.None;
            BloodlineRoot pair = a | b;
            if (pair == (BloodlineRoot.Uchiha | BloodlineRoot.Senju)) return NinjaBloodline.RikudoFate;
            if (pair == (BloodlineRoot.Senju | BloodlineRoot.Uzumaki)) return NinjaBloodline.SenjuUzumaki;
            if (pair == (BloodlineRoot.Uchiha | BloodlineRoot.Uzumaki)) return NinjaBloodline.UchihaUzumaki;
            if (pair == (BloodlineRoot.Uchiha | BloodlineRoot.Hyuga)) return NinjaBloodline.YinYangEyes;
            if (pair == (BloodlineRoot.Hyuga | BloodlineRoot.Uzumaki)) return NinjaBloodline.JoganVessel;
            if (pair == (BloodlineRoot.Hyuga | BloodlineRoot.Senju)) return NinjaBloodline.SageByakugan;
            return NinjaBloodline.None;
        }

        public static void InspectParent(Pawn pawn, out BloodlineRoot activeRoots, out BloodlineRoot allRoots)
        {
            activeRoots = BloodlineRoot.None;
            allRoots = BloodlineRoot.None;
            var genes = pawn?.genes?.GenesListForReading;
            if (genes == null) return;
            for (int i = 0; i < genes.Count; i++)
            {
                var gene = genes[i];
                if (gene?.def == null) continue;
                var kind = NinjaBloodlineRules.Kind(gene.def.defName);
                if (kind != NinjaBloodline.None)
                {
                    BloodlineRoot r = Roots(kind);
                    allRoots |= r;
                    if (gene.Active) activeRoots |= r;
                    continue;
                }
                BloodlineRoot rec = RecessiveKind(gene.def.defName);
                if (rec != BloodlineRoot.None) allRoots |= rec;
            }
        }

        private static List<BloodlineRoot> ExpandRoots(BloodlineRoot mask)
        {
            var list = new List<BloodlineRoot>(4);
            for (int i = 0; i < SingleRoots.Length; i++)
                if ((mask & SingleRoots[i]) != 0) list.Add(SingleRoots[i]);
            return list;
        }

        // Pure deterministic/testable core resolver used both by Biotech pregnancy hook and unit checks.
        public static NinjaBloodline ResolveOutcome(
            BloodlineRoot fatherActive, BloodlineRoot fatherAll,
            BloodlineRoot motherActive, BloodlineRoot motherAll,
            float tier2Chance, float tier3Chance,
            float rollTier3, float rollTier2, Func<int, int> pickIndex,
            out BloodlineRoot recessiveGrant)
        {
            recessiveGrant = BloodlineRoot.None;
            if (fatherAll == BloodlineRoot.None || motherAll == BloodlineRoot.None)
                return NinjaBloodline.None;

            BloodlineRoot combined = fatherAll | motherAll;
            bool distinctParents = combined != fatherAll && combined != motherAll;

            // 1. Tier-3 Otsutsuki Atavism: requires Uchiha + Hyuga + (Senju or Uzumaki)
            //    contributed across both parents (or one Otsutsuki parent paired with another lineage).
            if (CanOtsutsuki(combined) &&
                (distinctParents ||
                 (CanOtsutsuki(fatherActive) && motherAll != BloodlineRoot.None) ||
                 (CanOtsutsuki(motherActive) && fatherAll != BloodlineRoot.None)))
            {
                if (tier3Chance > 0f && rollTier3 < tier3Chance)
                    return NinjaBloodline.OtsutsukiAtavism;
            }

            if (!distinctParents) return NinjaBloodline.None;

            // 2. Tier-2 Pairwise Fusion: pick one single root from father and a different single root from mother,
            //    preferring active bloodlines over recessive carriers.
            var fPool = ExpandRoots(fatherActive != BloodlineRoot.None ? fatherActive : fatherAll);
            var mPool = ExpandRoots(motherActive != BloodlineRoot.None ? motherActive : motherAll);
            var pairs = new List<NinjaBloodline>(8);
            foreach (var fr in fPool)
            foreach (var mr in mPool)
            {
                var fused = PairFusion(fr, mr);
                if (fused != NinjaBloodline.None && !pairs.Contains(fused)) pairs.Add(fused);
            }
            if (pairs.Count == 0)
            {
                // Fallback to include recessive carriers from both sides
                foreach (var fr in ExpandRoots(fatherAll))
                foreach (var mr in ExpandRoots(motherAll))
                {
                    var fused = PairFusion(fr, mr);
                    if (fused != NinjaBloodline.None && !pairs.Contains(fused)) pairs.Add(fused);
                }
            }

            if (pairs.Count > 0 && tier2Chance > 0f && rollTier2 < tier2Chance)
            {
                int chosen = pairs.Count == 1 ? 0 : Math.Abs(pickIndex(pairs.Count)) % pairs.Count;
                return pairs[chosen];
            }

            // 3. No fusion triggered: offer a single recessive carrier root from the opposing parent.
            var candidates = ExpandRoots(combined);
            if (candidates.Count > 0)
            {
                int chosen = candidates.Count == 1 ? 0 : Math.Abs(pickIndex(candidates.Count)) % candidates.Count;
                recessiveGrant = candidates[chosen];
            }
            return NinjaBloodline.None;
        }

        internal static void ApplyToInheritedGenes(Pawn father, Pawn mother, List<GeneDef> genes)
        {
            if (!ModsConfig.BiotechActive || genes == null || (father == null && mother == null)) return;
            InspectParent(father, out var fActive, out var fAll);
            InspectParent(mother, out var mActive, out var mAll);
            if (fAll == BloodlineRoot.None && mAll == BloodlineRoot.None) return;

            var settings = NinjutsuBalance.S;
            NinjaBloodline fused = ResolveOutcome(
                fActive, fAll, mActive, mAll,
                Mathf.Clamp01(settings.bloodlineFusionChance),
                Mathf.Clamp01(settings.otsutsukiFusionChance),
                Rand.Value, Rand.Value,
                count => Rand.Range(0, count),
                out BloodlineRoot recessiveCandidate);

            if (fused != NinjaBloodline.None)
            {
                string defName = NinjaBloodlineRules.DefName(fused);
                GeneDef fusedDef = defName == null ? null : DefDatabase<GeneDef>.GetNamedSilentFail(defName);
                if (fusedDef != null)
                {
                    BloodlineRoot covered = Roots(fused);
                    genes.RemoveAll(g => g != null && (
                        NinjaBloodlineRules.Kind(g.defName) != NinjaBloodline.None ||
                        (RecessiveKind(g.defName) & covered) != 0));
                    genes.Add(fusedDef);
                    return;
                }
            }

            // Ensure at most one dominant ninja bloodline gene in the inherited set.
            NinjaBloodline dominant = NinjaBloodline.None;
            GeneDef dominantDef = null;
            foreach (var g in genes)
            {
                if (g == null) continue;
                var k = NinjaBloodlineRules.Kind(g.defName);
                if (k != NinjaBloodline.None && k > dominant)
                {
                    dominant = k;
                    dominantDef = g;
                }
            }
            if (dominantDef != null)
            {
                BloodlineRoot covered = Roots(dominant);
                genes.RemoveAll(g => g != null && (
                    (NinjaBloodlineRules.Kind(g.defName) != NinjaBloodline.None && g != dominantDef) ||
                    (RecessiveKind(g.defName) & covered) != 0));
            }

            // Optionally attach an unexpressed recessive bloodline carrier from the other parent
            // so the next generation can trigger cross-generation fusion or Otsutsuki atavism.
            if (settings.keepRecessiveBloodlines && fAll != BloodlineRoot.None && mAll != BloodlineRoot.None)
            {
                BloodlineRoot dominantRoots = Roots(dominant);
                BloodlineRoot missing = (fAll | mAll) & ~dominantRoots;
                if (missing != BloodlineRoot.None && Rand.Chance(.65f))
                {
                    BloodlineRoot pick = (recessiveCandidate & missing) != 0
                        ? recessiveCandidate
                        : ExpandRoots(missing)[0];
                    string recName = RecessiveDefName(pick);
                    GeneDef recDef = recName == null ? null : DefDatabase<GeneDef>.GetNamedSilentFail(recName);
                    if (recDef != null && !genes.Contains(recDef))
                        genes.Add(recDef);
                }
            }
        }

        public static bool GrantBloodline(Pawn pawn, NinjaBloodline kind)
        {
            if (!ModsConfig.BiotechActive || pawn?.genes == null || pawn.Dead || !pawn.RaceProps.Humanlike) return false;
            string defName = NinjaBloodlineRules.DefName(kind);
            GeneDef def = defName == null ? null : DefDatabase<GeneDef>.GetNamedSilentFail(defName);
            if (def == null) return false;

            foreach (var g in pawn.genes.GenesListForReading
                .Where(x => x?.def != null && (
                    NinjaBloodlineRules.Kind(x.def.defName) != NinjaBloodline.None ||
                    RecessiveKind(x.def.defName) != BloodlineRoot.None))
                .ToList())
                pawn.genes.RemoveGene(g);

            pawn.genes.AddGene(def, false);
            NinjaBloodlines.EnsureChakra(pawn);
            Mokuton.Refresh(pawn);
            if (pawn.ageTracker.AgeBiologicalYearsFloat >= NinjaBloodlineRules.MaxAwakeningAge)
                NinjaBloodlines.AwakenForBloodline(pawn, kind);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            return true;
        }
    }

    [HarmonyPatch(typeof(PregnancyUtility), nameof(PregnancyUtility.GetInheritedGenes),
        new[] { typeof(Pawn), typeof(Pawn), typeof(bool) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Out })]
    internal static class BloodlineFusionInheritancePatch
    {
        private static void Postfix(Pawn father, Pawn mother, List<GeneDef> __result)
        {
            BloodlineFusionRules.ApplyToInheritedGenes(father, mother, __result);
        }
    }

    [HarmonyPatch(typeof(PregnancyUtility), nameof(PregnancyUtility.ApplyBirthOutcome))]
    internal static class BloodlineFusionBirthNoticePatch
    {
        private static void Postfix(Thing __result, Pawn geneticMother, Pawn father)
        {
            if (!ModsConfig.BiotechActive || !(__result is Pawn baby) || baby.Dead || baby.Faction != Faction.OfPlayer)
                return;
            var kind = NinjaBloodlines.ActiveKind(baby, false);
            if (!NinjaBloodlineRules.IsFused(kind)) return;

            string geneLabel = DefDatabase<GeneDef>.GetNamedSilentFail(NinjaBloodlineRules.DefName(kind))?.LabelCap.ToString() ?? kind.ToString();
            string fatherName = father?.LabelShort ?? NinjaLocalization.T("NBF_UnknownParent");
            string motherName = geneticMother?.LabelShort ?? NinjaLocalization.T("NBF_UnknownParent");
            bool ultimate = kind == NinjaBloodline.OtsutsukiAtavism;
            string title = NinjaLocalization.T(ultimate ? "NBF_OtsutsukiLetterTitle" : "NBF_FusionLetterTitle", geneLabel);
            string body = NinjaLocalization.T(ultimate ? "NBF_OtsutsukiLetterBody" : "NBF_FusionLetterBody",
                baby.LabelShort, motherName, fatherName, geneLabel);
            Find.LetterStack?.ReceiveLetter(title, body, LetterDefOf.PositiveEvent, baby);
        }
    }
}
