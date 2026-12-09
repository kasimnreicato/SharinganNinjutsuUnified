using NinjutsuSystem;
using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    // Retained Def ID lets old bills load; neither new nor saved bills can fabricate eyes.
    [HarmonyPatch(typeof(RecipeDef), "get_AvailableNow")]
    public static class RetiredSharinganFabrication
    {
        public static bool Prefix(RecipeDef __instance, ref bool __result)
        {
            if (__instance.defName != "SC_MakeSingleTomoeEye") return true;
            __result = false; return false;
        }
    }

    public sealed class CompProperties_HarvestedEye : CompProperties
    { public CompProperties_HarvestedEye() { compClass = typeof(CompHarvestedEye); } }

    public sealed class CompHarvestedEye : CompMangekyoDonor
    {
        private int secondary = -1, strain, awakened = -1;
        private bool recorded;
        internal override bool HasIzanagi => base.HasIzanagi || secondary == (int)MangekyoTechnique.Izanagi;
        protected override string TechniqueSummary => secondary < 0 || secondary == (int)MangekyoTechnique.Izanagi ? base.TechniqueSummary :
            base.TechniqueSummary + "、" + MangekyoTechniqueUtility.Label((MangekyoTechnique)secondary);

        public void Capture(HediffComp_MangekyoTechnique source, Pawn donor, BodyPartRecord part)
        {
            SetDonor(source.OriginPawn ?? donor, source.Technique, source.OriginPartLabel ?? part?.Label,
                source.HasTechnique(MangekyoTechnique.Izanagi));
            secondary = Enum.GetValues(typeof(MangekyoTechnique)).Cast<MangekyoTechnique>()
                .Where(t => t != source.Technique && t != MangekyoTechnique.Izanagi && source.HasTechnique(t))
                .Select(t => (int)t).DefaultIfEmpty(-1).First();
            strain = source.Strain; awakened = source.EternalAwakenTick; recorded = true;
        }
        public void Restore(HediffComp_MangekyoTechnique target)
        {
            if (recorded && target != null)
                target.RestoreHarvested(secondary, strain, awakened);
        }
        public override bool AllowStackWith(Thing other) => false;
        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref secondary, "harvestedSecondary", -1);
            Scribe_Values.Look(ref strain, "harvestedStrain");
            Scribe_Values.Look(ref awakened, "harvestedAwakened", -1);
            Scribe_Values.Look(ref recorded, "harvestedRecorded");
        }
    }

    internal static class EyeItemProvenance242
    {
        internal static void Capture(Thing item, Hediff source)
        {
            item.TryGetComp<CompTripleTomoeProvenance>()?.Capture(source);
            if (source.TryGetComp<HediffComp_MangekyoTechnique>() is HediffComp_MangekyoTechnique mangekyo)
                item.TryGetComp<CompHarvestedEye>()?.Capture(mangekyo, source.pawn, source.Part);
            if (source.TryGetComp<HediffComp_Rinnegan>() is HediffComp_Rinnegan rinnegan)
                item.TryGetComp<CompRinneganData>()?.Capture(rinnegan, source.pawn);
        }
    }

    public static class CorpseEyeHarvest
    {
        public static string ItemName(string hediff) =>
            hediff == "SC_SingleTomoeHediff" ? "SC_SingleTomoeEye" :
            hediff == "SC_DoubleTomoeHediff" ? "SC_DoubleTomoeEye" :
            hediff == "SC_TripleTomoeHediff" ? "SC_TripleTomoeEye" :
            hediff == "SC_MangekyoHediff" ? "SC_MangekyoEye" :
            hediff == "SC_EternalMangekyoHediff" ? "SC_EternalMangekyoEye" :
            hediff == "SC_RinneganHediff" ? "SC_RinneganEye" :
            hediff == Byakugan.Eye ? Byakugan.Item : null;

        public static bool ValidCorpse(Corpse corpse) =>
            corpse != null && !corpse.Destroyed && corpse.InnerPawn?.Dead == true &&
            corpse.InnerPawn.health?.hediffSet != null && corpse.GetRotStage() != RotStage.Dessicated &&
            !NinjutsuSystem.CloneTacticsPolicy.IsClone(corpse.InnerPawn) &&
            !corpse.InnerPawn.health.hediffSet.hediffs.Any(h => h.def.defName == "NS_EdoTenseiMarker");

        private static bool Intact(Pawn pawn, BodyPartRecord part)
        {
            for (BodyPartRecord p = part; p != null; p = p.parent)
                if (pawn.health.hediffSet.PartIsMissing(p)) return false;
            return true;
        }
        public static IEnumerable<Hediff> Eyes(Corpse corpse)
        {
            if (!ValidCorpse(corpse)) return Enumerable.Empty<Hediff>();
            return corpse.InnerPawn.health.hediffSet.hediffs.Where(h =>
                ItemName(h.def.defName) != null && SharinganUtility.IsSightPart(h.Part) &&
                Intact(corpse.InnerPawn, h.Part) && (h.def.defName != Byakugan.Eye || Byakugan.CanHarvest(h))).ToList();
        }

        public static bool CanOrder(Pawn actor, Corpse corpse) =>
            actor?.Spawned == true && !actor.Dead && !actor.Downed && !actor.InMentalState &&
            actor.IsColonistPlayerControlled && actor.inventory != null &&
            !NinjutsuSystem.CloneTacticsPolicy.IsClone(actor) &&
            actor.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation) &&
            corpse?.Spawned == true && corpse.Map == actor.Map && Eyes(corpse).Any();

        public static IEnumerable<FloatMenuOption> Options(Pawn actor, Corpse corpse)
        {
            if (!CanOrder(actor, corpse)) yield break;
            foreach (Hediff eye in Eyes(corpse))
            {
                Hediff selected = eye;
                string required=NinjaResearch156.EyeResearch(eye.def.defName);
                if(required!=null&&!NinjaResearch156.Finished(required)){
                 yield return new FloatMenuOption("SC_HarvestEye146".Translate(eye.Part.Label,eye.Label)+" ("+"NR_RequiresResearch156".Translate((DefDatabase<ResearchProjectDef>.GetNamedSilentFail(required)?.LabelCap.ToString()??required))+")",null);continue;}
                string label = "SC_HarvestEye146".Translate(eye.Part.Label, eye.Label);
                if (!actor.CanReserveAndReach(corpse, PathEndMode.Touch, Danger.Deadly))
                { yield return new FloatMenuOption(label + " (" + "NoPath".Translate() + ")", null); continue; }
                yield return new FloatMenuOption(label, () =>
                {
                    if (!CanOrder(actor, corpse) || !Eyes(corpse).Contains(selected)) return;
                    actor.jobs.TryTakeOrderedJob(CreateJob(corpse, selected));
                });
            }
        }

        public static Job CreateJob(Corpse corpse, Hediff eye)
        {
            Job job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("SC_HarvestCorpseEye"), corpse);
            // MakeDriver creates a fresh driver on start. Job.count is saved even
            // for queued jobs; keep the exact organ identity on the job itself.
            job.count = eye.loadID;
            return job;
        }

        // Reserve the real output in the actor's inventory before changing the corpse.
        public static bool Extract(Pawn actor, Corpse corpse, Hediff eye)
        {
            if (!CanOrder(actor, corpse) || eye == null || !Eyes(corpse).Contains(eye) || !NinjaResearch156.CanHarvest(eye.def.defName)) return false;
            var itemDef = DefDatabase<ThingDef>.GetNamedSilentFail(ItemName(eye.def.defName));
            if (itemDef == null) return false;
            Thing item = ThingMaker.MakeThing(itemDef);
            EyeItemProvenance242.Capture(item, eye);
            if (!actor.inventory.innerContainer.TryAdd(item, false)) { item.Destroy(); return false; }
            BodyPartRecord part = eye.Part;
            try
            {
                corpse.InnerPawn.health.RemoveHediff(eye);
                if (!corpse.InnerPawn.health.hediffSet.PartIsMissing(part))
                    corpse.InnerPawn.health.AddHediff(HediffDefOf.MissingBodyPart, part);
                return true;
            }
            catch
            {
                // If removal failed before consuming the eye, remove the staged output.
                if (corpse.InnerPawn.health.hediffSet.hediffs.Contains(eye)) item.Destroy();
                throw;
            }
        }
    }

    public sealed class JobDriver_HarvestCorpseEye : JobDriver
    {
        public Hediff eye; // legacy active-driver saves
        public Hediff SelectedEye => eye ?? CorpseEyeHarvest.Eyes(job?.targetA.Thing as Corpse)
            .FirstOrDefault(h => job != null && job.count >= 0 && h.loadID == job.count);
        public override void ExposeData() { base.ExposeData(); Scribe_References.Look(ref eye, "harvestEye146"); }
        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            AddEndCondition(() => CorpseEyeHarvest.CanOrder(pawn, job.targetA.Thing as Corpse) &&
                CorpseEyeHarvest.Eyes(job.targetA.Thing as Corpse).Contains(SelectedEye) && NinjaResearch156.CanHarvest(SelectedEye?.def?.defName) ?
                JobCondition.Ongoing : JobCondition.Incompletable);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            Toil work = Toils_General.Wait(600, TargetIndex.A);
            work.WithProgressBarToilDelay(TargetIndex.A); yield return work;
            yield return Toils_General.Do(() => EndJobWith(CorpseEyeHarvest.Extract(pawn, job.targetA.Thing as Corpse, SelectedEye) ?
                JobCondition.Succeeded : JobCondition.Incompletable));
        }
    }

#if RIMWORLD_1_7
    public sealed class FloatMenuOptionProvider_CorpseEyeHarvest : FloatMenuOptionProvider
    {
        protected override bool Drafted => true;
        protected override bool Undrafted => true;
        protected override bool Multiselect => false;
        protected override bool RequiresManipulation => true;
        public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing, FloatMenuContext context) =>
            clickedThing is Corpse corpse ? CorpseEyeHarvest.Options(context.FirstSelectedPawn, corpse) :
            Enumerable.Empty<FloatMenuOption>();
    }
#else
    [HarmonyPatch(typeof(Thing), nameof(Thing.GetFloatMenuOptions))]
    public static class CorpseEyeHarvestMenu16
    {
        public static void Postfix(Thing __instance, Pawn selPawn, ref IEnumerable<FloatMenuOption> __result)
        {
            if (__instance is Corpse corpse)
                __result = (__result ?? Enumerable.Empty<FloatMenuOption>()).Concat(CorpseEyeHarvest.Options(selPawn, corpse));
        }
    }
#endif
}
