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
    public sealed class MentorBond175 : IExposable
    {
        public Pawn student, teacher;
        public bool automatic = true;
        public int lastDay = -1;
        public string art;
        public void ExposeData()
        {
            Scribe_References.Look(ref student,"student"); Scribe_References.Look(ref teacher,"teacher");
            Scribe_Values.Look(ref automatic,"automatic",true); Scribe_Values.Look(ref lastDay,"lastDay",-1);
            Scribe_Values.Look(ref art,"art");
        }
    }
    public sealed class GameComponent_Mentors175 : GameComponent
    {
        public List<MentorBond175> bonds = new List<MentorBond175>();
        public GameComponent_Mentors175(Game game) { }
        public static GameComponent_Mentors175 Current => (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_Mentors175>(Verse.Current.Game));
        public MentorBond175 Bond(Pawn p) => bonds.FirstOrDefault(b=>b.student==p);
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref bonds,"ninjaMentors175",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit) { bonds ??= new List<MentorBond175>(); bonds.RemoveAll(b=>b?.student==null||b.teacher==null); }
        }
        public override void GameComponentTick()
        {
            if(Find.TickManager.TicksGame%600!=0)return;
            foreach(var b in bonds.ToList())
                if(b.automatic && b.lastDay!=Find.TickManager.TicksGame/60000 && NinjaTrainingWork185.AutoMentorCandidate(b.student) && NinjaTrainingWork185.AutoMentorCandidate(b.teacher) && Rand.Chance(.10f))
                    MentorTraining175.StartAutomatic(b,out _);
        }
    }
    public static class MentorTraining175
    {
        public const string JobName="NS_MentorTraining175";
        public static string T(string k,params object[] args)=>NinjaLocalization.T("NMT_"+k,args);
        public static bool Has(Pawn p,string trait)=>p?.story?.traits?.HasTrait(DefDatabase<TraitDef>.GetNamedSilentFail(trait))==true;
        public static float Talent(Pawn p)=>Has(p,"NS_Genius175")?1.5f:1f;
        public static int Endurance(Pawn p)=>Has(p,"NS_HardWorker175")?3:1;
        public static bool Eligible(Pawn p)=>p?.Spawned==true && p.IsColonistPlayerControlled && !p.Dead && !p.Downed && !p.Drafted && !p.InMentalState && !p.health.hediffSet.hediffs.Any(h=>h.TryGetComp<HediffComp_ShadowClone>()!=null) && p.health.capacities.CapableOf(PawnCapacityDefOf.Moving) && (p.needs?.food?.CurLevelPercentage??1f)>.25f && (p.needs?.rest?.CurLevelPercentage??1f)>.25f;
        public static bool Idle(Pawn p)=>Eligible(p) && (p.CurJob==null || new[]{"Wait_Wander","GotoWander","SocialRelax","NS_ChakraTraining","NS_TaijutsuTraining"}.Contains(p.CurJob.def.defName));
        public static bool IsSession(Pawn p)=>p?.CurJob?.def.defName==JobName;
        public static bool Practising(Pawn p)=>IsSession(p) && p.pather?.Moving!=true && p.Position==p.CurJob.targetA.Cell && p.CurJob.targetB.Pawn?.Position==p.CurJob.targetB.Pawn.CurJob?.targetA.Cell;
        public static float FoodFactor(Pawn p)
        {
            if(p?.Spawned!=true||p.pather?.Moving==true||p.Downed)return 1f;
            if(Practising(p))return Sparring(p)?2f:1.5f;
            if(p.CurJob?.def.defName=="NS_ChakraTraining" && p.Position==p.CurJob.targetA.Cell)return 1.5f;
            if(p.CurJob?.def.defName=="NS_TaijutsuTraining" && p.CurJob.targetA.Thing!=null && p.Position.AdjacentTo8WayOrInside(p.CurJob.targetA.Thing.Position))return 2f;
            return 1f;
        }
        public static bool Sparring(Pawn p)=>((Find.TickManager.TicksGame-p.CurJob.startTick)/600)%2==1;
        // Keep the old public name for compatibility. Selection includes every
        // ninja technique the teacher knows; attributes gate learning, not choice.
        public static bool Ordinary(string name)=>!string.IsNullOrEmpty(name)&&name!=RemovedSlashingDance.Id&&
            (NinjutsuLearning.All.Contains(name)||name.StartsWith("NS_")||name.StartsWith("SC_"));
        public static IEnumerable<AbilityDef> Teachable(Pawn teacher,Pawn student)=>teacher?.abilities?.AllAbilitiesForReading
            .Select(a=>a.def).Where(d=>Ordinary(d.defName)
                && student?.abilities!=null && student.abilities.GetAbility(d)==null)
            .OrderBy(d=>d.label) ?? Enumerable.Empty<AbilityDef>();
        public static bool Bind(Pawn student,Pawn teacher)
        {
            var state=GameComponent_Mentors175.Current;
            if(state==null||student==teacher||student?.Faction!=Faction.OfPlayer||teacher?.Faction!=Faction.OfPlayer||!Teachable(teacher,student).Any()||state.bonds.Count(b=>b.teacher==teacher)>=2)return false;
            for(Pawn ancestor=teacher;ancestor!=null;ancestor=state.Bond(ancestor)?.teacher)if(ancestor==student)return false;
            Stop(student);state.bonds.RemoveAll(b=>b.student==student);state.bonds.Add(new MentorBond175{student=student,teacher=teacher});return true;
        }
        public static void Stop(Pawn p)
        {
            if(!IsSession(p))return;
            Pawn other=p.CurJob.targetB.Pawn;
            p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            if(IsSession(other)&&other.CurJob.targetB.Pawn==p)other.jobs.EndCurrentJob(JobCondition.InterruptForced);
        }
        public static bool Safe(Pawn p)=>Eligible(p)&&!p.Map.mapPawns.AllPawnsSpawned.Any(e=>e!=p&&!e.Downed&&!e.Dead&&e.HostileTo(p)&&e.Position.DistanceToSquared(p.Position)<1600);
        public static bool Start(MentorBond175 b,out string reason)=>StartSession(b,out reason,false);
        public static bool StartAutomatic(MentorBond175 b,out string reason)=>StartSession(b,out reason,true);
        private static bool StartSession(MentorBond175 b,out string reason,bool automatic)
        {
            reason=T("Unavailable");var s=b?.student;var t=b?.teacher;
            if(automatic&&(!NinjaTrainingWork185.AutoMentorCandidate(s)||!NinjaTrainingWork185.AutoMentorCandidate(t)))return false;
            if(!Safe(s)||!Safe(t)||s.Map!=t.Map||IsSession(s)||IsSession(t)||b.lastDay==Find.TickManager.TicksGame/60000)return false;
            var choices=Teachable(t,s).ToList(); if(!choices.Any(d=>d.defName==b.art))b.art=choices.FirstOrDefault()?.defName;
            if(!CanTrain(s))return false;
            foreach(var c in GenRadial.RadialCellsAround(t.Position,24,true).Where(c=>c.DistanceToSquared(t.Position)>=64).InRandomOrder())
            {
                var other=c+new IntVec3(4,0,0);var map=s.Map;
                if(!CellSafe(c,s)||!CellSafe(other,t)||!s.CanReach(c,PathEndMode.OnCell,Danger.None)||!t.CanReach(other,PathEndMode.OnCell,Danger.None)||!GenSight.LineOfSight(c,other,map))continue;
                var def=DefDatabase<JobDef>.GetNamed(JobName);
                var sj=JobMaker.MakeJob(def,c,t);var tj=JobMaker.MakeJob(def,other,s);
                if(automatic)
                {
                    sj.workGiverDef=s.CurJob.workGiverDef;tj.workGiverDef=t.CurJob.workGiverDef;
                    s.jobs.StartJob(sj,JobCondition.InterruptForced);t.jobs.StartJob(tj,JobCondition.InterruptForced);
                }
                else {s.jobs.TryTakeOrderedJob(sj);t.jobs.TryTakeOrderedJob(tj);}
                if(!IsSession(s)||!IsSession(t)){Stop(s);Stop(t);return false;}
                b.lastDay=Find.TickManager.TicksGame/60000;reason=null;return true;
            }
            reason=T("NoPlace");return false;
        }
        public static bool CellSafe(IntVec3 c,Pawn p)=>c.InBounds(p.Map)&&c.Standable(p.Map)&&!c.Fogged(p.Map)&&!c.Roofed(p.Map)&&!c.IsForbidden(p)&&!c.GetThingList(p.Map).Any(t=>t is Fire)&&p.Map.mapTemperature.OutdoorTemp>-10&&p.Map.mapTemperature.OutdoorTemp<40;
        static readonly Dictionary<string,float> requirements=new Dictionary<string,float>();
        public static float Required(string art)
        {
            if(requirements.TryGetValue(art,out float value))return value;
            var props=DefDatabase<ThingDef>.AllDefsListForReading.SelectMany(d=>d.GetCompProperties<CompProperties_Book>()?.doers?.Cast<object>()??Enumerable.Empty<object>()).OfType<BookOutcomeProperties_LearnNinjutsu>().FirstOrDefault(p=>p.abilityDef==art);
            return requirements[art]=props?.learningRequired??FiveElementCatalog.Get(art)?.Learning??2500f;
        }
        public static bool CanTrain(Pawn pawn)=>MentorSkillTraining.NextBranch(pawn,GameComponent_Mentors175.Current?.Bond(pawn)?.art)>=0;
        public static void Reward(Pawn p)
        {
            var b=GameComponent_Mentors175.Current?.Bond(p);if(b==null||!Practising(p))return;
            var c=ChakraUtility.Comp(p);if(c==null||c.chakra<=c.Maximum*.1f)return;
            var body=DailyTraining.Body(p);int branch=MentorSkillTraining.NextBranch(p,b.art);
            if(branch<0)return;
            if(DailyTraining.ChakraCategory(branch))c.TrainBranchTick(branch);else body.TrainTick(branch-1);
            if(b.art!=null&&MentorSkillTraining.Ready(p,b.art,out _)&&Teachable(b.teacher,p).Any(d=>d.defName==b.art))
            {
                float progress=c.Learn(b.art,.8f);if(progress>=Required(b.art))p.abilities.GainAbility(DefDatabase<AbilityDef>.GetNamed(b.art));
            }
        }
        // Visual-only practice: never execute an Ability, projectile, explosion or damage call.
        public static void Visual(Pawn p,Pawn other)
        {
            if(!p.IsHashIntervalTick(90))return;
            p.rotationTracker.FaceTarget(other);
            if(Sparring(p))p.Drawer.Notify_MeleeAttackOn(other);
            var mid=Vector3.Lerp(p.DrawPos,other.DrawPos,.5f);
            FleckMaker.Static(p.DrawPos,p.Map,FleckDefOf.PsycastAreaEffect,.4f);
            FleckMaker.Static(mid,p.Map,FleckDefOf.ExplosionFlash,.25f);
        }
        public static void Draw(Rect area,Pawn pawn,ref Vector2 scroll)
        {
            var state=GameComponent_Mentors175.Current;if(state==null)return;
            Rect view=new Rect(0,0,area.width-20,Mathf.Max(area.height,550+state.bonds.Count(b=>b.teacher==pawn)*48));
            Widgets.BeginScrollView(area,ref scroll,view);
            try
            {
                float y=0;var b=state.Bond(pawn);
                Widgets.Label(new Rect(0,y,view.width,28),T("Title"));y+=34;
                string trait=Has(pawn,"NS_Genius175")?T("Genius"):Has(pawn,"NS_HardWorker175")?T("Worker"):T("Normal");
                Widgets.Label(new Rect(0,y,view.width,28),trait+" · "+T("Quota",NinjaResearch156.TrainingLimit(pawn)));y+=32;
                Widgets.Label(new Rect(0,y,view.width,28),T("Teacher",b?.teacher?.LabelShort??T("None")));y+=34;
                if(Widgets.ButtonText(new Rect(0,y,180,28),T("Choose")))
                {
                    var options=pawn.Map.mapPawns.FreeColonistsSpawned.Where(p=>p!=pawn&&Teachable(p,pawn).Any()).Select(p=>new FloatMenuOption(p.LabelShort+" · "+T("Arts",Teachable(p,pawn).Count()),()=>{if(!Bind(pawn,p))Messages.Message(T("BindFail"),MessageTypeDefOf.RejectInput,false);})).ToList();
                    if(options.Count==0)options.Add(new FloatMenuOption(T("NoTeacher"),null));Find.WindowStack.Add(new FloatMenu(options));
                }
                if(b!=null&&Widgets.ButtonText(new Rect(190,y,140,28),T("Unbind"))){Stop(pawn);state.bonds.Remove(b);b=null;} y+=40;
                if(b!=null)
                {
                    bool auto=b.automatic;Widgets.CheckboxLabeled(new Rect(0,y,view.width,28),T("Auto"),ref auto);b.automatic=auto;y+=36;
                    var art=DefDatabase<AbilityDef>.GetNamedSilentFail(b.art??"");
                    float progress=art==null?0:Mathf.Clamp01((ChakraUtility.Comp(pawn)?.Progress(b.art)??0)/Required(b.art));
                    Widgets.Label(new Rect(0,y,view.width,28),T("Teaching",art?.LabelCap.ToString()??T("Basics"),progress.ToString("P0")));y+=34;
                    Widgets.Label(new Rect(0,y,view.width,56),MentorSkillTraining.Status(pawn,b.art));y+=62;
                    if(Widgets.ButtonText(new Rect(0,y,180,28),T("ChooseArt"))){var list=Teachable(b.teacher,pawn).Select(d=>new FloatMenuOption(d.LabelCap,()=>b.art=d.defName)).ToList();if(list.Count==0)list.Add(new FloatMenuOption(T("Basics"),null));Find.WindowStack.Add(new FloatMenu(list));}
                    y+=36;
                    if(Widgets.ButtonText(new Rect(0,y,180,28),IsSession(pawn)?T("Stop"):T("Start"))){if(IsSession(pawn))Stop(pawn);else if(!Start(b,out string why))Messages.Message(why,MessageTypeDefOf.RejectInput,false);}y+=38;
                    Widgets.Label(new Rect(0,y,view.width,48),IsSession(pawn)?T("Active"):b.lastDay==Find.TickManager.TicksGame/60000?T("Done"):T("Waiting"));y+=52;
                }
                Widgets.Label(new Rect(0,y,view.width,28),T("Students"));y+=30;
                foreach(var pupil in state.bonds.Where(x=>x.teacher==pawn)){Widgets.Label(new Rect(0,y,view.width,28),pupil.student.LabelShort);y+=32;}
                Widgets.Label(new Rect(0,y,view.width,110),T("Help"));
            }
            finally{Widgets.EndScrollView();}
        }
    }
    public sealed class JobDriver_MentorTraining175 : JobDriver
    {
        int practiceTicks;
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref practiceTicks,"practiceTicks175");}
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(()=>job.workGiverDef?.workType==NinjaTrainingWork185.Type&&NinjaTrainingWork185.ShouldStop(pawn,job));
            this.FailOn(()=>!MentorTraining175.Eligible(pawn)||job.targetB.Pawn?.Spawned!=true||pawn.Map!=job.targetB.Pawn.Map||
                (Find.TickManager.TicksGame>job.startTick+3&&(!MentorTraining175.IsSession(job.targetB.Pawn)||job.targetB.Pawn.CurJob.targetB.Pawn!=pawn)));
            yield return Toils_Goto.GotoCell(TargetIndex.A,PathEndMode.OnCell);
            var train=new Toil{defaultCompleteMode=ToilCompleteMode.Never};
            train.tickAction=()=>
            {
                if(pawn.IsHashIntervalTick(60)&&(!MentorTraining175.Safe(pawn)||!MentorTraining175.CellSafe(pawn.Position,pawn))){EndJobWith(JobCondition.Incompletable);return;}
                if(!MentorTraining175.Practising(pawn)){if(Find.TickManager.TicksGame-job.startTick>2500)EndJobWith(JobCondition.Incompletable);return;}
                var c=ChakraUtility.Comp(pawn);if(c==null||c.chakra<=c.Maximum*.1f){EndJobWith(JobCondition.Succeeded);return;}
                c.chakra=Mathf.Max(c.Maximum*.1f,c.chakra-.0008f);
                if(GameComponent_Mentors175.Current?.Bond(pawn)!=null&&!MentorTraining175.CanTrain(pawn)){EndJobWith(JobCondition.Succeeded);return;}
                pawn.rotationTracker.FaceTarget(job.targetB.Pawn);MentorTraining175.Reward(pawn);MentorTraining175.Visual(pawn,job.targetB.Pawn);
                if(++practiceTicks>=5000)EndJobWith(JobCondition.Succeeded);
            };
            yield return train;
        }
    }
    [HarmonyPatch(typeof(Need_Food),nameof(Need_Food.FoodFallPerTickAssumingCategory))]
    public static class TrainingFood175
    {
        public static void Postfix(Pawn ___pawn,ref float __result)
        {__result*=MentorTraining175.FoodFactor(___pawn);}
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class MentorRealDamage175
    {
        public static void Prefix(Thing __instance,DamageInfo __0)
        {if(__0.Amount>0&&__instance is Pawn pawn&&MentorTraining175.IsSession(pawn))MentorTraining175.Stop(pawn);}
    }
}
