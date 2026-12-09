using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    internal static class Byakugan
    {
        internal const string Eye = "SC_ByakuganHediff";
        internal const string Item = "SC_ByakuganEye";
        internal const string GeneDefName = "NS_HyugaByakugan";
        internal const string Mode = "SC_ByakuganMode";
        internal const float ChakraCost = 20f;

        internal static int EyeCount(Pawn pawn)
        {
            var set = pawn?.health?.hediffSet;
            if (set == null || pawn.Dead) return 0;
            return set.hediffs.Where(h => h.def.defName == Eye && SharinganUtility.IsSightPart(h.Part)
                    && Intact(set, h.Part)).Select(h => h.Part).Distinct().Count();
        }

        private static bool Intact(HediffSet set, BodyPartRecord part)
        {
            for (var current = part; current != null; current = current.parent)
                if (set.PartIsMissing(current)) return false;
            return true;
        }

        internal static int Awaken(Pawn pawn)
        {
            if (pawn?.Dead != false || pawn.RaceProps?.Humanlike != true || pawn.health?.hediffSet == null ||
                CloneTacticsPolicy.IsClone(pawn) || Puppets227.Profile(pawn) != null) return 0;
            var def = DefDatabase<HediffDef>.GetNamedSilentFail(Eye);
            if (def == null || pawn.RaceProps.body == null) return 0;

            int limit = 2 - EyeCount(pawn);
            var eyes = pawn.RaceProps.body.AllParts
                .Where(part => NinjaBloodlines.CanAwakenEye(pawn, part) && Intact(pawn.health.hediffSet, part))
                .Take(limit).ToList();
            foreach (var eye in eyes) pawn.health.AddHediff(def, eye);
            return eyes.Count;
        }

        internal static void InitializeClanPawn(Pawn pawn, int role)
        {
            if (CloneTacticsPolicy.IsClone(pawn) || Puppets227.Profile(pawn) != null) return;
            var training = TaijutsuUtility.Ensure(pawn);
            if (training != null)
            {
                var gate = HyugaTaijutsu.Gates[role == 1 ? 4 : role == 2 ? 0 : 1];
                training.endurance = System.Math.Max(training.endurance, gate.Body * NinjaAttributes.PointsPerLevel);
                training.agility = System.Math.Max(training.agility, gate.Speed * NinjaAttributes.PointsPerLevel);
                training.strength = System.Math.Max(training.strength, gate.Strength * NinjaAttributes.PointsPerLevel);
                training.stamina = training.Maximum;
            }
            if (ModsConfig.BiotechActive && pawn.genes != null &&
                DefDatabase<GeneDef>.GetNamedSilentFail(GeneDefName) is GeneDef geneDef)
            {
                var gene = pawn.genes.GenesListForReading.FirstOrDefault(g => g.def == geneDef)
                    ?? pawn.genes.AddGene(geneDef, false);
                (gene as Gene_Byakugan)?.TryAwaken();
                SharinganAbilityUtility.Sync(pawn);
                return;
            }
            Awaken(pawn);
        }

        internal static bool CanHarvest(Hediff eye)
        {
            var pawn = eye?.pawn;
            return pawn != null && eye.def.defName == Eye && SharinganUtility.IsSightPart(eye.Part) &&
                Intact(pawn.health.hediffSet, eye.Part) && !CloneOrganSafety189.IsClone(pawn) &&
                Puppets227.Profile(pawn) == null && eye.TryGetComp<HediffComp_Byakugan>()?.IsTransplanted != true &&
                (NinjaClanPawns.Training(pawn)?.clan == "Hyuga" ||
                 pawn.kindDef?.GetModExtension<NinjaClanPawnExtension>()?.clan == "Hyuga" ||
                 NinjaBloodlines.HasByakuganHeritage(pawn) ||
                 pawn.genes?.GenesListForReading.Any(g => g.def.defName == GeneDefName) == true);
        }

        internal static int Radius(Pawn pawn) => UnityEngine.Mathf.RoundToInt((EyeCount(pawn) >= 2 ? 36 : 24) * NinjaBloodlines.ByakuganRadiusFactor(pawn));

        internal static List<IntVec3> ContactCells(Pawn caster)
        {
            var map = caster.Map;
            float rangeSq = Radius(caster) * Radius(caster);
            return map.mapPawns.AllPawnsSpawned.Where(p => p != caster && !p.Dead && !p.Downed &&
                    p.HostileTo(caster) && p.Position.DistanceToSquared(caster.Position) <= rangeSq &&
                    !p.Position.Fogged(map))
                .Select(p => p.Position).Distinct().ToList();
        }
    }

    public sealed class Gene_Byakugan : Gene
    {
        private bool awakened;
        private int lastCheck = -1;

        public override void PostAdd()
        {
            base.PostAdd();
            TryAwaken();
        }

        public override void Tick()
        {
            base.Tick();
            Check(1);
        }

        public override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            Check(delta);
        }

        private void Check(int delta)
        {
            if (awakened || !Active || pawn?.Dead != false || Find.TickManager == null ||
                !pawn.IsHashIntervalTick(120, delta)) return;
            int now = Find.TickManager.TicksGame;
            if (lastCheck == now) return;
            lastCheck = now;
            TryAwaken();
        }

        internal void TryAwaken()
        {
            if (awakened || !Active || !NinjaBloodlines.Has(pawn, Byakugan.GeneDefName, false) || pawn?.Dead != false || pawn.health?.hediffSet == null ||
                pawn.RaceProps?.Humanlike != true || pawn.ageTracker.AgeBiologicalYearsFloat < 6f ||
                CloneTacticsPolicy.IsClone(pawn) || Puppets227.Profile(pawn) != null) return;
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            if (affinity != null && affinity.primary < 0)
            {
                affinity.primary = (int)ChakraNature.Wind;
                if (!affinity.innate.Contains(affinity.primary)) affinity.innate.Add(affinity.primary);
            }
            ChakraUtility.Ensure(pawn);
            Byakugan.Awaken(pawn);
            awakened = true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref awakened, "byakuganAwakened");
        }
    }

    public sealed class HediffCompProperties_Byakugan : HediffCompProperties
    {
        public HediffCompProperties_Byakugan() { compClass = typeof(HediffComp_Byakugan); }
    }

    public sealed class HediffComp_Byakugan : HediffComp
    {
        internal bool IsTransplanted;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref IsTransplanted, "byakuganTransplanted");
        }

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            SharinganAbilityUtility.Sync(Pawn);
        }

        public override string CompDescriptionExtra => HyugaTaijutsu.RequirementList(Pawn);
    }

    public sealed class Recipe_InstallByakugan : Recipe_InstallSharinganEye
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe) =>
            base.GetPartsToApplyOn(pawn, recipe).Where(p => SharinganUtility.IsSightPart(p) &&
                EyeResearchGate156.CanRemove(pawn, p) &&
                !pawn.health.hediffSet.hediffs.Any(h => h.Part == p && h.def.defName == Byakugan.Eye));

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (!GetPartsToApplyOn(pawn, recipe).Contains(part) || !NinjaResearch156.CanHarvest(Byakugan.Eye)) return;
            base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);
            var eye = pawn.health.hediffSet.hediffs.FirstOrDefault(h => h.Part == part && h.def.defName == Byakugan.Eye);
            if (eye?.TryGetComp<HediffComp_Byakugan>() is HediffComp_Byakugan comp)
                comp.IsTransplanted = true;
        }
    }

    public sealed class Recipe_HarvestByakugan : Recipe_RemoveBodyPart
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe) =>
            base.GetPartsToApplyOn(pawn, recipe).Where(part => pawn.health.hediffSet.hediffs
                .Any(eye => eye.Part == part && Byakugan.CanHarvest(eye)));

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            if (!NinjaResearch156.CanHarvest(Byakugan.Eye) || !GetPartsToApplyOn(pawn, recipe).Contains(part)) return;
            base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);
        }
    }
}
