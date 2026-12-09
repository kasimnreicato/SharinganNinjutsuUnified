using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class ChakraMeridian
    {
        // A RimWorld day is 60,000 ticks; two game hours are 5,000 ticks.
        public const int SessionTicks = 10000;
        public const float DailyCapacityGain = 10f;

        // Keep the rounding residue across ticks and saves. Adding 0.001 directly
        // to a float loses daily growth even around 1,000 capacity.
        internal static void AccumulateCapacity(ref float capacity, ref double remainder)
        {
            double exact = capacity + remainder + (double)DailyCapacityGain / SessionTicks;
            capacity = (float)exact;
            remainder = exact - capacity;
        }

        public static bool CanTrain(Pawn pawn, HediffComp_Chakra comp)
        {
            return TrainingUnavailableReason(pawn, comp) == null;
        }

        public static string DraftBlockReason(Pawn pawn)
        {
            // Match the state used by the draft gizmo and the body-training job.
            // Reading the raw controller can disagree with a modded Pawn getter.
            return pawn?.Drafted == true
                ? NinjaLocalization.T("NAR_7215548AEB4E", pawn.LabelShort) : null;
        }

        public static string TrainingUnavailableReason(Pawn pawn, HediffComp_Chakra comp)
        {
            if (pawn?.Spawned != true || pawn.Dead) return NinjutsuSystem.NinjaLocalization.T("NAR_BD63234E86EE");
            if (!pawn.IsColonistPlayerControlled) return NinjutsuSystem.NinjaLocalization.T("NAR_8E4AB42DC5A0");
            if (ChakraAffinityUtility.Get(pawn)?.HasNoChakra == true) return NinjutsuSystem.NinjaLocalization.T("NAR_E9FB6850765A");
            if (comp == null) return NinjutsuSystem.NinjaLocalization.T("NAR_C4F60670D17F");
            string draftReason = DraftBlockReason(pawn);
            if (draftReason != null) return draftReason;
            if (pawn.Downed) return NinjutsuSystem.NinjaLocalization.T("NAR_8AA687D81D4B");
            if (pawn.InMentalState) return NinjutsuSystem.NinjaLocalization.T("NAR_A7A6F0C87A3F");
            if (DailyTraining.NextChakra(pawn)<0) return NinjutsuSystem.NinjaLocalization.T("NAR_689D7B0F72A9");
            if (pawn.needs?.food != null && pawn.needs.food.CurLevelPercentage < 0.25f) return NinjutsuSystem.NinjaLocalization.T("NAR_C3084ACB54F4");
            if (pawn.needs?.rest != null && pawn.needs.rest.CurLevelPercentage < 0.25f) return NinjutsuSystem.NinjaLocalization.T("NAR_1294C45E4D6F");
            return null;
        }

        public static void TrainTick(HediffComp_Chakra comp)
        {
            Pawn pawn = comp.parent.pawn;
            if (pawn.CurJob?.def?.defName != "NS_ChakraTraining") return;
            if (!CanTrain(pawn, comp))
            {
                pawn.jobs.EndCurrentJob(JobCondition.Succeeded);
                return;
            }
            if (pawn.Position != pawn.CurJob.targetA.Cell) return;

            int branch=pawn.CurJob.count;
            if(!DailyTraining.ChakraCategory(branch))pawn.CurJob.count=branch=DailyTraining.NextChakra(pawn);
            if(branch<0||!DailyTraining.Can(pawn,branch)){pawn.jobs.EndCurrentJob(JobCondition.Succeeded);return;}
            comp.TrainBranchTick(branch);
            if (pawn.IsHashIntervalTick(60))
            {
                FleckDef fleck = DefDatabase<FleckDef>.GetNamedSilentFail("PsycastAreaEffect");
                if (fleck != null) FleckMaker.Static(pawn.DrawPos, pawn.Map, fleck, 0.45f);
            }
            if (!DailyTraining.Can(pawn,branch))
                pawn.jobs.EndCurrentJob(JobCondition.Succeeded);
        }
    }

    // The vanilla FromThing float-menu provider calls this for the selected pawn.
    // The saved training nature also determines subsequent automatic idle sessions.
    public class Building_ChakraTrainingSpot : Building
    {
        public string GetTrainingUnavailableReason(Pawn pawn)
            => ChakraTrainingSpotUtility.GetTrainingUnavailableReason(this, pawn);

        public bool TryStartTraining(Pawn pawn, int nature)
            => ChakraTrainingSpotUtility.TryStartTraining(this, pawn, nature);

        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (FloatMenuOption option in base.GetFloatMenuOptions(selPawn)) yield return option;
            foreach (FloatMenuOption option in ChakraTrainingSpotUtility.GetOptions(this, selPawn)) yield return option;
        }
    }

    public static class ChakraTrainingSpotUtility
    {
        public static string GetTrainingUnavailableReason(Thing spot, Pawn pawn)
        {
            string reason = ChakraMeridian.TrainingUnavailableReason(pawn, ChakraUtility.Comp(pawn));
            if (reason != null) return reason;
            if (spot?.Spawned != true || pawn.Map != spot.Map) return NinjutsuSystem.NinjaLocalization.T("NAR_67971E60E489");
            if (spot.IsForbidden(pawn)) return NinjutsuSystem.NinjaLocalization.T("NAR_980B1B2C0BDB");
            if (!pawn.CanReach(spot, PathEndMode.OnCell, Danger.None)) return NinjutsuSystem.NinjaLocalization.T("NAR_E5720B5BDC5D");
            if (!pawn.CanReserve(spot, 1, -1)) return NinjutsuSystem.NinjaLocalization.T("NAR_2AF006628B5E");
            if (ChakraAffinityUtility.Get(pawn) == null) return NinjutsuSystem.NinjaLocalization.T("NAR_24F7FD5165C2");
            return null;
        }

        public static IEnumerable<FloatMenuOption> GetOptions(Thing spot, Pawn selPawn)
        {
            yield return new FloatMenuOption(NinjaLocalization.T("NTR_Title"), () => DailyTraining.Open(selPawn));
            // Achtung builds and merges both draft states. A drafted-only error
            // label is different from the undrafted action, so both would survive
            // its label deduplication. Training belongs to the undrafted menu;
            // TryStartTraining still checks the live state when ordered.
            if (selPawn?.Drafted != false) yield break;
            string reason = GetTrainingUnavailableReason(spot, selPawn);
            foreach(int branch in DailyTraining.ChakraBranches)
            {
                int selected=branch;string blocked=reason;
                if(blocked==null&&!DailyTraining.Can(selPawn,branch))blocked=NinjaLocalization.T("NCT_BudgetDone");
                string label=DailyTraining.Label(branch)+(blocked==null?"":"："+blocked);
                yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label,blocked==null?(Action)(()=>TryStartTraining(spot,selPawn,-1,selected)):null),selPawn,spot);
            }
            HediffComp_ChakraAffinity profile = ChakraAffinityUtility.Get(selPawn);
            if (profile == null || profile.HasNoChakra) yield break;

            for (int i = 0; i < 5; i++)
            {
                ChakraNature nature = (ChakraNature)i;
                if (profile.Knows(nature)) continue;
                string natureReason = reason;
                if(natureReason==null&&!DailyTraining.Can(selPawn,5))natureReason=NinjaLocalization.T("NCT_BudgetDone");
                if (natureReason == null && !profile.CanStudy(nature))
                    natureReason = NinjutsuSystem.NinjaLocalization.T("NAR_FB1779071D39", ChakraAffinityRules.RequiredNinjutsu(profile.KnownCount), profile.NinjutsuLevel);
                yield return TrainingOption(spot, selPawn, i, NinjutsuSystem.NinjaLocalization.T("NAR_1F8E19B12AB8", NatureUtility.Label(nature)), natureReason);
            }
        }

        private static FloatMenuOption TrainingOption(Thing spot, Pawn pawn, int nature, string label, string reason)
        {
            Action action = reason == null ? (Action)(() => TryStartTraining(spot, pawn, nature)) : null;
            if (reason != null) label += "：" + reason;
            FloatMenuOption option = new FloatMenuOption(label, action);
            return FloatMenuUtility.DecoratePrioritizedTask(option, pawn, spot);
        }

        public static bool TryStartTraining(Thing spot, Pawn pawn, int nature, int branch = -1)
        {
            string reason = GetTrainingUnavailableReason(spot, pawn);
            HediffComp_ChakraAffinity profile = ChakraAffinityUtility.Get(pawn);
            if (reason == null && (nature < -1 || nature > 4)) reason = NinjutsuSystem.NinjaLocalization.T("NAR_85899F108574");
            if (reason == null && nature >= 0 && !profile.CanStudy((ChakraNature)nature))
                reason = profile.Knows((ChakraNature)nature) ? NinjutsuSystem.NinjaLocalization.T("NAR_BE20C88BBC03") :
                    NinjutsuSystem.NinjaLocalization.T("NAR_4813857E2434", ChakraAffinityRules.RequiredNinjutsu(profile.KnownCount));
            if (reason != null)
            {
                Messages.Message(reason, spot, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            JobDef training = DefDatabase<JobDef>.GetNamedSilentFail("NS_ChakraTraining");
            if(branch<0)branch=nature>=0?5:DailyTraining.NextChakra(pawn);
            if(!DailyTraining.ChakraCategory(branch)||!DailyTraining.Can(pawn,branch))return false;
            if(training==null)return false;
            Job task=JobMaker.MakeJob(training,spot);task.count=branch;
            if(training==null||!pawn.jobs.TryTakeOrderedJob(task,JobTag.Misc))return false;
            ChakraUtility.Comp(pawn).trainingBranch=branch;
            profile.trainingNature = nature;
            return true;
        }
    }

    // Scribe honors a valid saved Class="Building" even when thingClass changed.
    // Keep those existing spots intact and add only their missing menu entries.
    [HarmonyPatch(typeof(Thing), nameof(Thing.GetFloatMenuOptions))]
    public static class LegacyChakraTrainingSpotMenuPatch
    {
        public static void Postfix(Thing __instance, Pawn selPawn, ref IEnumerable<FloatMenuOption> __result)
        {
            if (__instance?.GetType() == typeof(Building) && __instance.def?.defName == "NS_ChakraTrainingSpot")
                __result = __result.Concat(ChakraTrainingSpotUtility.GetOptions(__instance, selPawn));
        }
    }

    // Retained for old serialized/modded think-tree references. Automatic
    // training now belongs exclusively to the native work-priority system.
    public class JobGiver_ChakraTraining : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            return null;
        }
    }

    public class JobDriver_ChakraTraining : JobDriver
    {
        public override bool IsContinuation(Job other) => other?.def == job.def && other.targetA == job.targetA
            && other.count == job.count && other.workGiverDef == job.workGiverDef;
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => NinjaTrainingWork185.ShouldStop(pawn, job));
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.OnCell);
            var train = Toils_General.Wait(ChakraMeridian.SessionTicks);
            train.tickAction = () =>
            {
                NinjaTrainingRecreation.RecoverPsyfocus(pawn);
                NinjaTrainingRecreation.GainJoy(pawn, job);
            };
            yield return train;
        }
    }
}
