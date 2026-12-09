using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public class HediffCompProperties_HashiramaRegeneration : HediffCompProperties
    {
        public HediffCompProperties_HashiramaRegeneration() =>
            compClass = typeof(HediffComp_HashiramaRegeneration);
    }

    public class HediffComp_HashiramaRegeneration : HediffComp
    {
        private int nextRegrowTick;

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            if (SharinganModEntry.Settings?.enableAutomaticRinnegan != false)
                RinneganAwakening.TryAwakenAll(parent.pawn);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn == null || pawn.Dead) return;

            if (pawn.IsHashIntervalTick(120))
                RinneganAwakening.TryAwakenAll(pawn);

            if (pawn.IsHashIntervalTick(60))
            {
                foreach (Hediff_Injury injury in pawn.health.hediffSet.hediffs
                    .OfType<Hediff_Injury>().Where(i => i.Severity > 0f).ToList())
                {
                    injury.Heal(SharinganModEntry.Settings?.hashiramaHealing ?? 1.5f);
                }
            }

            if (Find.TickManager.TicksGame >= nextRegrowTick)
            {
                Hediff_MissingPart missing = pawn.health.hediffSet
                    .GetMissingPartsCommonAncestors()
                    .Where(part => part?.Part != null && part.Part != parent.Part)
                    .OrderBy(part => part.Part.coverageAbs)
                    .FirstOrDefault();
                if (missing != null)
                {
                    pawn.health.RestorePart(missing.Part, missing, true);
                    Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_113D59DCE629", pawn.LabelShort, missing.Part.Label),
                        pawn, MessageTypeDefOf.PositiveEvent, false);
                }
                nextRegrowTick = Find.TickManager.TicksGame + 60000;
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref nextRegrowTick, "hashiramaNextRegrowTick", 0);
        }

        public override string CompTipStringExtra =>
            NinjutsuSystem.NinjaLocalization.T("NAR_A68891419CDC", (SharinganModEntry.Settings?.hashiramaHealing ?? 1.5f));
    }

    public class Recipe_InstallHashiramaCells : Recipe_InstallArtificialBodyPart
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            if (pawn.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_HashiramaCellsHediff"))
                return Enumerable.Empty<BodyPartRecord>();
            return pawn.RaceProps.body.AllParts.Where(part =>
                part.def.defName == "Torso" ||
                (part.def.tags != null && part.def.tags.Contains(BodyPartTagDefOf.BloodPumpingSource)));
        }

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer,
            List<Thing> ingredients, Bill bill)
        {
            if (pawn.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_HashiramaCellsHediff")) return;
            pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_HashiramaCellsHediff"));
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_B29757915E93", pawn.LabelShort), pawn,
                MessageTypeDefOf.PositiveEvent, false);
        }
    }
}
