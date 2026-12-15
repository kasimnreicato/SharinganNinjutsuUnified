using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class NinjutsuManualScroll
    {
        public static BookOutcomeDoer_LearnNinjutsu Outcome(Book book)=>book?.TryGetComp<CompBook>()?.Doers?.OfType<BookOutcomeDoer_LearnNinjutsu>().FirstOrDefault();
        public static bool IsScroll(Thing thing)=>thing is Book && ScrollText214.Learning(thing.def)!=null;
        public const string StudyJob = "NS_StudyNinjutsuScroll";
        public static bool ReadingJob(Pawn pawn) => pawn?.CurJob?.def == JobDefOf.Reading || pawn?.CurJob?.def?.defName == StudyJob || pawn?.CurJob?.def?.defName == SealedScrollLibrary214.JobId;
        public static bool IsManual(Pawn pawn,Book book)=>book!=null&&!book.Destroyed&&ReadingJob(pawn)&&((pawn.CurJob.playerForced&&pawn.CurJob.targetA.Thing==book)||SealedScrollLibrary214.Session(pawn,book));
        public static void Start(Book book, Pawn pawn)
        {
            if(SealedScrollLibrary214.Owner(book) is Building_SealedScrollLibrary214 library){SealedScrollLibrary214.Start(library,book,pawn);return;}
            if (!CanStudy(book,pawn,out string reason))
            { if (!string.IsNullOrEmpty(reason)) Messages.Message(reason,pawn,MessageTypeDefOf.RejectInput,false); return; }
            var job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(StudyJob),book);
            job.playerForced = true;
            job.checkOverrideOnExpire = false;
            pawn.jobs.TryTakeOrderedJob(job,JobTag.Misc);
        }
        public static bool CanStudy(Book book,Pawn pawn,out string reason)
        {
            reason=null;var outcome=Outcome(book);
            if(pawn?.IsColonistPlayerControlled!=true||CloneTacticsPolicy.IsClone(pawn)||outcome==null){reason="NS_ScrollManualOnly".Translate();return false;}
            if(!BookUtility.CanReadBook(book,pawn,out reason))return false;
            if(!NinjaRankUtility.CanLearn(pawn,outcome.Props.abilityDef,out reason))return false;
            var def=DefDatabase<AbilityDef>.GetNamedSilentFail(outcome.Props.abilityDef);
            if(def==null){reason="NS_ScrollManualOnly".Translate();return false;}
            if(pawn.abilities?.GetAbility(def)!=null){reason="NS_ScrollAlreadyLearned".Translate();return false;}
            return true;
        }
        public static FloatMenuOption Menu(Book book,Pawn pawn)
        {
            bool allowed=CanStudy(book,pawn,out string reason);
            return new FloatMenuOption("NS_ScrollStudy".Translate(book.Label), allowed ? (Action)(() => Start(book,pawn)) : null)
            {
                Disabled = !allowed,
                iconThing = book,
                tooltip = NinjaTooltip167.Signal(StudyDetails(book, pawn, allowed ? null : reason))
            };
        }

        internal static string StudyDetails(Book book, Pawn pawn, string blockedReason)
        {
            string details = Outcome(book)?.GetBenefitsString(pawn);
            return string.IsNullOrEmpty(blockedReason) ? details : blockedReason + "\n\n" + details;
        }

        internal static FloatMenuOption ConditionsMenu(Book book, Pawn pawn)
        {
            string label = NinjaLocalization.T("NS_ScrollViewLearning", book.LabelCap);
            return new FloatMenuOption(label, () =>
            {
                CanStudy(book, pawn, out string reason);
                Find.WindowStack.Add(new Dialog_MessageBox(StudyDetails(book, pawn, reason), title: book.LabelCap));
            }) { iconThing = book };
        }
        public static void Consume(Book book)
        {
            if(book==null||book.Destroyed||book.stackCount<=0)return;
            if(SealedScrollLibrary214.Owner(book)?.Spawned==true&&SealedScrollLibrary214.Eligible(book.def))return;
            var learned=book.SplitOff(1);learned?.Destroy(DestroyMode.Vanish);
        }
    }
    [HarmonyPatch(typeof(Book), nameof(Book.GetFloatMenuOptions))]
    static class ScrollStudyMenu
    {
        static void Postfix(Book __instance, Pawn __0, ref System.Collections.Generic.IEnumerable<FloatMenuOption> __result)
        {
            if (NinjutsuManualScroll.IsScroll(__instance))
                __result = ScrollOptions(__instance, __0, __result);
        }

        private static System.Collections.Generic.IEnumerable<FloatMenuOption> ScrollOptions(
            Book book, Pawn pawn, System.Collections.Generic.IEnumerable<FloatMenuOption> options)
        {
            yield return NinjutsuManualScroll.Menu(book, pawn);
            yield return NinjutsuManualScroll.ConditionsMenu(book, pawn);
            foreach (var option in options.Skip(1)) yield return option;
        }
    }

    // Random recreational reading must never select a ninjutsu scroll.
    [HarmonyPatch(typeof(Book),nameof(Book.PawnReadNow))]
    public static class NinjutsuScrollOrderedReading
    {
        public static bool Prefix(Book __instance,Pawn pawn)
        { if (!NinjutsuManualScroll.IsScroll(__instance)) return true; NinjutsuManualScroll.Start(__instance,pawn); return false; }
    }
    [HarmonyPatch(typeof(BookUtility),"IsValidBook")]
    public static class NinjutsuScrollRecreation
    {public static bool Prefix(Thing __0,ref bool __result){if(!NinjutsuManualScroll.IsScroll(__0))return true;__result=false;return false;}}
    [HarmonyPatch(typeof(Book),nameof(Book.OnBookReadTick))]
    public static class NinjutsuScrollRead
    {
        public static bool Prefix(Book __instance,Pawn __0,out string __state)
        {
            __state=null;if(!NinjutsuManualScroll.IsScroll(__instance))return true;
            if(!NinjutsuManualScroll.IsManual(__0,__instance)||!NinjutsuManualScroll.CanStudy(__instance,__0,out _))
            {
                if(NinjutsuManualScroll.ReadingJob(__0)&&__0.CurJob.targetA.Thing==__instance)__0.jobs.EndCurrentJob(JobCondition.Incompletable);
                return false;
            }
            __state=NinjutsuManualScroll.Outcome(__instance).Props.abilityDef;return true;
        }
        // Run after all learning callbacks (including paired Flying Raijin unlocks).
        public static void Postfix(Book __instance,Pawn __0,string __state)
        {
            if(__state!=null&&__0?.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(__state))!=null)
            {NinjutsuManualScroll.Consume(__instance);if(NinjutsuManualScroll.ReadingJob(__0)&&__0.CurJob.targetA.Thing==__instance)__0.jobs.EndCurrentJob(JobCondition.Succeeded);}
        }
    }

    // Keep the native carrying, sitting, reading visuals and cleanup, but use a
    // study session instead of a recreational 5000-tick job with work overrides.
    public sealed class JobDriver_StudyNinjutsuScroll : JobDriver_Reading
    {
        static readonly AccessTools.FieldRef<JobDriver_Reading,bool> ReadingFlag=AccessTools.FieldRefAccess<JobDriver_Reading,bool>("isReading");
        protected override System.Collections.Generic.IEnumerable<Toil> MakeNewToils()
        {
            foreach (var toil in base.MakeNewToils())
            {
                if (toil.debugName == "Reading")
                {
                    toil.defaultCompleteMode = ToilCompleteMode.Never;
                    toil.tickIntervalAction = delta => StudyTick(delta);
                    toil.tickAction = null;
                }
                yield return toil;
            }
        }
        void StudyTick(int delta)
        {
            if (Book == null || Book.Destroyed || !NinjutsuManualScroll.CanStudy(Book,pawn,out string reason))
            { EndJobWith(JobCondition.Incompletable); return; }
            if ((pawn.needs?.food?.CurLevelPercentage ?? 1f) < .2f || (pawn.needs?.rest?.CurLevelPercentage ?? 1f) < .2f)
            { EndJobWith(JobCondition.InterruptForced); return; }
            if (job.targetB.IsValid) pawn.rotationTracker.FaceCell(job.targetB.Cell);
            else if(Book.Spawned) pawn.rotationTracker.FaceCell(Book.Position);
            else if(pawn.Rotation==Rot4.North) pawn.Rotation=Rot4.South;
            ReadingFlag(this)=true;
            Book.OnBookReadTick(pawn,delta,BookUtility.GetReadingBonus(pawn));
            pawn.GainComfortFromCellIfPossible(delta);
            pawn.skills?.Learn(SkillDefOf.Intellectual,.1f*delta);
        }
    }
}
