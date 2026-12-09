using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public sealed class Hediff_IzanagiReserveEye : HediffWithComps
    {
        internal ThingDef SourceEye;
        public override string LabelInBrackets => SourceEye?.label ?? base.LabelInBrackets;
        public override bool TryMergeWith(Hediff other) => false;

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref SourceEye, "izanagiReserveSourceEye");
        }
    }

    internal static class IzanagiReserveEyes
    {
        internal const string Ready = "SC_IzanagiReserveEye";
        internal const string Blind = "SC_IzanagiBlindReserveEye";
        internal static bool Accepts(ThingDef eye) => eye?.defName == "SC_TripleTomoeEye";

        internal static void Add(Pawn pawn, BodyPartRecord torso, ThingDef sourceEye, HediffDef reserveDef)
        {
            var implant = (Hediff_IzanagiReserveEye)HediffMaker.MakeHediff(reserveDef, pawn, torso);
            implant.SourceEye = sourceEye;
            pawn.health.AddHediff(implant, torso);
        }

        internal static bool TryConsume(Pawn pawn)
        {
            var ready = pawn.health.hediffSet.hediffs.OfType<Hediff_IzanagiReserveEye>()
                .FirstOrDefault(eye => eye.def.defName == Ready && eye.Part != null &&
                    !pawn.health.hediffSet.PartIsMissing(eye.Part));
            HediffDef blind = DefDatabase<HediffDef>.GetNamedSilentFail(Blind);
            if (ready == null || blind == null) return false;

            Add(pawn, ready.Part, ready.SourceEye, blind);
            pawn.health.RemoveHediff(ready);
            return true;
        }
    }

    public sealed class Recipe_InstallIzanagiReserveEye : Recipe_Surgery
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            return pawn.health.hediffSet.GetNotMissingParts().Where(part => part.def.defName == "Torso");
        }

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer, List<Thing> ingredients, Bill bill)
        {
            ThingDef eye = ingredients.Select(thing => thing.def).FirstOrDefault(IzanagiReserveEyes.Accepts);
            if (eye == null || part?.def.defName != "Torso" || pawn.health.hediffSet.PartIsMissing(part))
                return;
            if (billDoer != null && CheckSurgeryFail(billDoer, pawn, ingredients, part, bill))
                return;

            IzanagiReserveEyes.Add(pawn, part, eye, recipe.addsHediff);
        }
    }
}