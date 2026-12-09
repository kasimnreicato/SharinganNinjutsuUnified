using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    [StaticConstructorOnStartup]
    public static class SealedScrollLibrary214
    {
        public const string BuildingId="NS_SealedScrollLibrary",JobId="NS_StudySealedScroll",WorkId="NS_SealedScrollStudyWork";
        public static bool Eligible(string ability) => !string.IsNullOrEmpty(ability)&&!SealingRules.IsSeal(ability)&&
            !ChakraAffinityUtility.IsTaijutsu(ability)&&ability!="NS_SageMode"&&NinjaRankUtility.Grade(ability)<=NinjutsuGrade.A&&NatureUtility.TryNatureOf(ability,out _);
        public static bool Eligible(ThingDef def) => Eligible(ScrollText214.Learning(def)?.abilityDef);
        static SealedScrollLibrary214()
        {
            var d=DefDatabase<ThingDef>.GetNamedSilentFail(BuildingId);if(d?.building?.fixedStorageSettings==null)return;
            var filter=d.building.fixedStorageSettings.filter;filter.SetDisallowAll();
            foreach(var scroll in DefDatabase<ThingDef>.AllDefsListForReading.Where(Eligible))filter.SetAllow(scroll,true);
            d.building.defaultStorageSettings.filter.CopyAllowancesFrom(filter);
        }
        public static Building_SealedScrollLibrary214 Owner(Book b) => b?.ParentHolder as Building_SealedScrollLibrary214;
        public static bool CanStudy(Building_SealedScrollLibrary214 library,Book book,Pawn p,out string reason)
        {
            reason=null;
            if(library?.Spawned!=true||p?.Spawned!=true||p.Map!=library.Map||p.Downed||p.Drafted||p.InMentalState||
                !library.HeldBooks.Contains(book)||!Eligible(book?.def)||CloneTacticsPolicy.IsClone(p)||library.IsForbidden(p))
            {reason=NinjaLocalization.T("NE214_LibraryUnavailable");return false;}
            if(!p.CanReach(library,PathEndMode.Touch,Danger.None))
            {reason=NinjaLocalization.T("NE214_LibraryUnreachable");return false;}
            return NinjutsuManualScroll.CanStudy(book,p,out reason);
        }
        public static void Start(Building_SealedScrollLibrary214 library,Book book,Pawn p)
        {
            if(!CanStudy(library,book,p,out string reason))
            {if(reason!=null)Messages.Message(reason,p,MessageTypeDefOf.RejectInput,false);return;}
            var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(JobId),library,book);
            job.playerForced=true;job.checkOverrideOnExpire=false;p.jobs.TryTakeOrderedJob(job,JobTag.Misc);
        }
        public static bool Authorized(bool forced,string workGiver)=>forced||workGiver==WorkId;
        public static bool Session(Pawn p,Book b) => p?.CurJob?.def?.defName==JobId&&Authorized(p.CurJob.playerForced,p.CurJob.workGiverDef?.defName)&&
            p.CurJob.targetB.Thing==b&&p.CurJob.targetA.Thing==Owner(b)&&Owner(b)?.Spawned==true;
    }
    public sealed class WorkGiver_SealedScrollStudy214 : WorkGiver_Scanner
    {
        public override ThingRequest PotentialWorkThingRequest=>ThingRequest.ForDef(DefDatabase<ThingDef>.GetNamed(SealedScrollLibrary214.BuildingId));
        public override PathEndMode PathEndMode=>PathEndMode.Touch;
        public override Danger MaxPathDanger(Pawn pawn)=>Danger.None;
        public override bool ShouldSkip(Pawn pawn,bool forced=false)=>!NinjaTrainingWork185.CanWork(pawn);
        static Book Choose(Pawn p,Thing t,bool forced)
        {
            if(!(t is Building_SealedScrollLibrary214 b)||!NinjaTrainingWork185.CanWork(p)||
                !b.Position.InAllowedArea(p)||b.Position.Fogged(p.Map)||!p.CanReserve(b,4,0,null,forced))return null;
            return b.HeldBooks.Where(book=>SealedScrollLibrary214.CanStudy(b,book,p,out _))
                .OrderByDescending(book=>ChakraUtility.Comp(p)?.Progress(ScrollText214.Learning(book.def)?.abilityDef)??0)
                .ThenBy(book=>NinjaRankUtility.Grade(ScrollText214.Learning(book.def)?.abilityDef))
                .ThenBy(book=>book.thingIDNumber).FirstOrDefault();
        }
        public override bool HasJobOnThing(Pawn p,Thing t,bool forced=false)=>Choose(p,t,forced)!=null;
        public override Job JobOnThing(Pawn p,Thing t,bool forced=false)
        {
            Book book=Choose(p,t,forced);if(book==null)return null;
            var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(SealedScrollLibrary214.JobId),t,book);
            job.workGiverDef=def;job.expiryInterval=600;job.checkOverrideOnExpire=true;return job;
        }
    }
    public sealed class Building_SealedScrollLibrary214 : Building_Bookcase
    {
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            yield return new Command_Action {defaultLabel=NinjaLocalization.T("NE214_LibraryStudy"),
                defaultDesc=NinjaLocalization.T("NE214_LibraryHelp"),icon=ContentFinder<Texture2D>.Get("Things/Item/Book/Schematic/Schematic",false)??TexButton.Info,
                action=()=>Find.WindowStack.Add(new Window_SealedScrollLibrary214(this))};
        }
    }
    public sealed class Window_SealedScrollLibrary214 : Window
    {
        readonly Building_SealedScrollLibrary214 library;Vector2 scroll;
        public Window_SealedScrollLibrary214(Building_SealedScrollLibrary214 b){library=b;doCloseX=true;}
        public override Vector2 InitialSize=>new Vector2(630,530);
        public override void DoWindowContents(Rect r)
        {
            if(library?.Spawned!=true){Close();return;}
            Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,r.width-32,35),library.LabelCap);Text.Font=GameFont.Small;
            Widgets.Label(new Rect(0,43,r.width,65),NinjaLocalization.T("NE214_LibraryHelp"));
            var books=library.HeldBooks.Where(b=>SealedScrollLibrary214.Eligible(b.def)).ToList();
            Rect view=new Rect(0,115,r.width,r.height-115),inner=new Rect(0,0,r.width-18,Mathf.Max(view.height,books.Count*56));
            Widgets.BeginScrollView(view,ref scroll,inner);
            for(int i=0;i<books.Count;i++)
            {
                Book book=books[i];Rect row=new Rect(0,i*56,inner.width,52);if(i%2==0)Widgets.DrawLightHighlight(row);
                Widgets.ThingIcon(new Rect(4,row.y+7,36,36),book);
                var label = new Rect(46,row.y+8,row.width-176,40);
                Widgets.Label(label,book.LabelCap);
                if (Mouse.IsOver(label)) NinjaTooltip167.Region(label, book.DescriptionDetailed);
                if(Widgets.ButtonText(new Rect(row.xMax-124,row.y+9,120,34),NinjaLocalization.T("NE214_SelectStudent")))
                {
                    var options=library.Map.mapPawns.FreeColonistsSpawned.Where(p=>!CloneTacticsPolicy.IsClone(p)).Select(p=>
                    {
                        bool can=SealedScrollLibrary214.CanStudy(library,book,p,out string why);
                        return new FloatMenuOption(p.LabelShort,can?(System.Action)(()=>{SealedScrollLibrary214.Start(library,book,p);Close();}):null)
                        {
                            tooltip = NinjaTooltip167.Signal(NinjutsuManualScroll.StudyDetails(book, p, can ? null : why))
                        };
                    }).ToList();
                    if(options.Count>0)Find.WindowStack.Add(new FloatMenu(options));
                }
            }
            if(books.Count==0)Widgets.Label(new Rect(0,0,inner.width,70),NinjaLocalization.T("NE214_LibraryEmpty"));
            Widgets.EndScrollView();
        }
    }
    public sealed class JobDriver_SealedScrollStudy214 : JobDriver
    {
        Building_SealedScrollLibrary214 Library=>job.targetA.Thing as Building_SealedScrollLibrary214;
        Book Book=>job.targetB.Thing as Book;
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,4,0,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
            this.FailOn(()=>Book==null||Library==null||!Library.HeldBooks.Contains(Book)||!SealedScrollLibrary214.Eligible(Book.def));
            yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
            var study=new Toil {defaultCompleteMode=ToilCompleteMode.Never};
            study.tickIntervalAction=delta=>
            {
                var outcome=NinjutsuManualScroll.Outcome(Book);var ability=DefDatabase<AbilityDef>.GetNamedSilentFail(outcome?.Props.abilityDef);
                if(ability!=null&&pawn.abilities?.GetAbility(ability)!=null){EndJobWith(JobCondition.Succeeded);return;}
                if(NinjaTrainingWork185.ShouldStop(pawn,job)||!SealedScrollLibrary214.CanStudy(Library,Book,pawn,out _)||
                    (pawn.needs?.food?.CurLevelPercentage??1)<.2f||(pawn.needs?.rest?.CurLevelPercentage??1)<.2f)
                {EndJobWith(JobCondition.InterruptForced);return;}
                pawn.rotationTracker.FaceTarget(job.targetA);
                Book.OnBookReadTick(pawn,delta,BookUtility.GetReadingBonus(pawn));
                pawn.GainComfortFromCellIfPossible(delta);
                pawn.skills?.Learn(SkillDefOf.Intellectual,.1f*delta);
                if(ability!=null&&pawn.abilities?.GetAbility(ability)!=null)EndJobWith(JobCondition.Succeeded);
            };
            yield return study;
        }
    }
}
