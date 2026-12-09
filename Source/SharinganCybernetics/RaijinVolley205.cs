using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    public sealed class Window_RaijinVolley205 : Window
    {
        public readonly Pawn Pawn;
        public readonly List<IntVec3> Cells=new List<IntVec3>();
        bool closed;
        public Window_RaijinVolley205(Pawn pawn)
        {
            Pawn=pawn;doCloseX=true;forcePause=false;absorbInputAroundWindow=false;preventCameraMotion=false;closeOnClickedOutside=false;
        }
        public override Vector2 InitialSize=>new Vector2(380,200);
        public override void WindowUpdate()
        {
            base.WindowUpdate();
            if(closed)return;
            if(!FlyingRaijinTools178.Usable(Pawn)||FlyingRaijinTools178.Count(Pawn)<=0||Find.CurrentMap!=Pawn.Map){Close(false);return;}
            if(!Find.Targeter.IsTargeting)
                Find.Targeter.BeginTargeting(TargetingParameters.ForCell(),target=>
                {
                    if(closed)return;
                    if(Cells.Contains(target.Cell)){Cells.Remove(target.Cell);return;}
                    if(Cells.Count>=FlyingRaijinTools178.Count(Pawn)||!FlyingRaijinTools178.CanThrow(Pawn,target.Cell))
                    {Messages.Message(FlyingRaijinTools178.T("ThrowBlocked"),MessageTypeDefOf.RejectInput,false);return;}
                    Cells.Add(target.Cell);
                },caster:Pawn);
        }
        public override void DoWindowContents(Rect rect)
        {
            Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,rect.width,32),Raijin205.T("Volley"));Text.Font=GameFont.Small;
            Widgets.Label(new Rect(0,38,rect.width,65),Raijin205.T("VolleyHelp",Cells.Count,FlyingRaijinTools178.Count(Pawn)));
            if(Widgets.ButtonText(new Rect(0,112,155,38),Raijin205.T("Launch"))&&Cells.Count>0)
            {
                var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("SC_RaijinVolley205"));
                job.targetQueueA=Cells.Select(c=>new LocalTargetInfo(c)).ToList();
                Pawn.jobs.TryTakeOrderedJob(job,JobTag.Misc);Close(false);
            }
            if(Widgets.ButtonText(new Rect(175,112,155,38),"CancelButton".Translate()))Close(false);
        }
        public override void PostClose(){closed=true;Find.Targeter.StopTargeting();base.PostClose();}
    }
    public sealed class JobDriver_RaijinVolley205 : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(()=>!FlyingRaijinTools178.Usable(pawn)||job.targetQueueA==null||job.targetQueueA.Count>FlyingRaijinTools178.Count(pawn));
            yield return Toils_General.Wait(20);
            yield return Toils_General.Do(()=>{if(!Raijin205.Volley(pawn,job.targetQueueA.Select(t=>t.Cell)))EndJobWith(JobCondition.Incompletable);});
        }
    }
}
