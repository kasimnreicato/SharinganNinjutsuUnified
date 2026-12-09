using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public sealed class MapComponent_BeastTransfer : MapComponent
    {
        private List<BeastTransferSession> sessions=new List<BeastTransferSession>();private int nextId=1;
        public MapComponent_BeastTransfer(Map map):base(map){}
        public BeastTransferSession For(Pawn pawn)=>sessions.FirstOrDefault(s=>s.Active&&s.Contains(pawn));
        public BeastTransferSession FindSession(int id)=>sessions.FirstOrDefault(s=>s.id==id);
        public bool Begin(Pawn donor,Pawn vessel,Pawn sealer,Building_Bed bed) =>
            BeginSelected(donor,vessel,sealer,bed,TailedBeasts.Registry?.ForHost(donor)?.beast);
        internal bool BeginSelected(Pawn donor,Pawn vessel,Pawn sealer,Building_Bed bed,Pawn expected)
        {
            string problem=GentleBeastTransfer.ValidateSelected(donor,vessel,sealer,bed,expected);
            if(problem!=null){Messages.Message(problem,donor,MessageTypeDefOf.RejectInput,false);return false;}
            if(!GentleBeastTransfer.VesselCell(donor,vessel,bed,out IntVec3 cell)||!GentleBeastTransfer.OperatorCell(sealer,bed,cell,out IntVec3 operatorCell))return false;
            var record=GentleBeastTransfer.FindBinding(donor,expected);
            if(record==null)return false;
            var session=new BeastTransferSession{id=nextId++,created=Verse.Find.TickManager.TicksGame,donor=donor,vessel=vessel,sealer=sealer,beast=record.beast,bed=bed,vesselCell=cell,
                sealerCell=operatorCell,cost=BeastTransferRules.Cost(record.tails)*Mathf.Max(0,NinjutsuBalance.S.chakraCost),chance=GentleBeastTransfer.Chance(sealer)};
            sessions.Add(session);
            var orders=new List<KeyValuePair<Pawn,Job>>();
            if(!donor.Downed)orders.Add(Order(donor,BeastTransferRules.PatientJob,bed,session.id));
            if(!vessel.Downed)orders.Add(Order(vessel,BeastTransferRules.PatientJob,cell,session.id));
            orders.Add(Order(sealer,BeastTransferRules.OperatorJob,operatorCell,session.id,donor,vessel));
            // Reserve the whole ritual before interrupting anyone. Preparation never opens the seal.
            foreach(var order in orders)
                if(!order.Value.TryMakePreToilReservations(order.Key,false))
                    return RejectStart(session,orders,order.Key,"NBT_ReserveFailed");
            var active=JinchurikiHost.Record(donor);
            if(active!=null)JinchurikiHost.Detach(donor,active);
            foreach(Pawn pawn in new[]{donor,vessel,sealer})if(pawn.drafter!=null)pawn.drafter.Drafted=false;
            foreach(var order in orders)
            {
                order.Key.jobs.ClearQueuedJobs();
                order.Key.jobs.StartJob(order.Value,JobCondition.InterruptForced,tag:JobTag.Misc);
                if(order.Key.CurJob!=order.Value||session.phase!=BeastTransferPhase.Preparing)
                    return RejectStart(session,orders,order.Key,"NBT_StartFailed");
            }
            Messages.Message(NinjaLocalization.T("NBT_Gathering"),bed,MessageTypeDefOf.NeutralEvent,false);return true;
        }
        private bool RejectStart(BeastTransferSession s,List<KeyValuePair<Pawn,Job>> orders,Pawn pawn,string key)
        {
            s.phase=BeastTransferPhase.Cancelled;StopJobs(s);
            foreach(var order in orders)order.Key.ClearReservationsForJob(order.Value);
            sessions.Remove(s);Messages.Message(NinjaLocalization.T(key,pawn.LabelShort),pawn,MessageTypeDefOf.RejectInput,false);return false;
        }
        private static KeyValuePair<Pawn,Job> Order(Pawn pawn,string id,LocalTargetInfo target,int session,Pawn donor=null,Pawn vessel=null)
        {
            var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(id),target);job.count=session;job.playerForced=true;
            if(donor!=null)job.targetB=donor;if(vessel!=null)job.targetC=vessel;
            return new KeyValuePair<Pawn,Job>(pawn,job);
        }
        public void JobEnded(int id,Pawn pawn,JobCondition condition)
        {
            var s=FindSession(id);if(s==null||!s.Active)return;
            s.problem=NinjaLocalization.T("NBT_JobStopped",pawn.LabelShort,condition.ToString());Interrupted(id);
        }
        public void Interrupted(int id)
        {
            var s=FindSession(id);if(s==null||!s.Active)return;
            s.phase=BeastTransferRules.Dangerous(s.phase)?BeastTransferPhase.Releasing:BeastTransferPhase.Cancelled;
            // Job cleanup can call this recursively; actual resolution/other job
            // cleanup is deferred to the map tick, after this job has ended.
        }
        private bool JobsIntact(BeastTransferSession s)=>s.sealer?.CurJobDef?.defName==BeastTransferRules.OperatorJob&&s.sealer.CurJob.count==s.id&&
            (s.donor?.Downed==true||s.donor?.CurJobDef?.defName==BeastTransferRules.PatientJob&&s.donor.CurJob.count==s.id)&&
            (s.vessel?.Downed==true||s.vessel?.CurJobDef?.defName==BeastTransferRules.PatientJob&&s.vessel.CurJob.count==s.id);
        private bool Intact(BeastTransferSession s)=>GentleBeastTransfer.ReadyActor(s.donor)&&GentleBeastTransfer.ReadyActor(s.vessel)&&
            GentleBeastTransfer.ReadyActor(s.sealer)&&!s.sealer.Downed&&s.donor.Map==map&&s.vessel.Map==map&&s.sealer.Map==map&&
            GentleBeastTransfer.RitualBed(s.donor,s.bed)&&GentleBeastTransfer.KnowsSeal(s.sealer)&&
            !SealingArts.Blocked(s.sealer,SealingRules.Eight,out _)&&GentleBeastTransfer.FindBinding(s.donor,s.beast)!=null&&JobsIntact(s);
        public override void MapComponentTick()
        {
            foreach(var s in sessions.ToArray())
            {
                if(BeastTransferRules.Finished(s.phase))
                {StopJobs(s);if(s.phase==BeastTransferPhase.Cancelled&&s.problem!=null)Messages.Message(s.problem,s.donor,MessageTypeDefOf.RejectInput,false);sessions.Remove(s);continue;}
                if(s.phase==BeastTransferPhase.Releasing){Release(s);continue;}
                if(!s.sealerCell.IsValid&&!GentleBeastTransfer.OperatorCell(s.sealer,s.bed,s.vesselCell,out s.sealerCell))
                {s.problem=NinjaLocalization.T("NBT_Unreachable");Interrupted(s.id);continue;}
                if(s.sealer?.CurJobDef?.defName==BeastTransferRules.OperatorJob&&s.sealer.CurJob.count==s.id&&s.sealer.CurJob.targetA.HasThing)
                    s.sealer.CurJob.targetA=s.sealerCell;
                if(!Intact(s)){s.problem=s.problem??NinjaLocalization.T("NBT_SetupInvalid");Interrupted(s.id);continue;}
                if(s.phase==BeastTransferPhase.Preparing)
                {
                    if(Verse.Find.TickManager.TicksGame-s.created>BeastTransferRules.SetupTicks){s.problem=NinjaLocalization.T("NBT_SetupTimeout");Interrupted(s.id);continue;}
                    if(!s.PatientReady(s.donor)||!s.PatientReady(s.vessel)||s.sealer.Position!=s.sealerCell)continue;
                    if(!GentleBeastTransfer.Spend(s.sealer,BeastTransferRules.Due(s.cost,0)))
                    {s.problem=NinjaLocalization.T("NBT_NotEnoughChakra",BeastTransferRules.Due(s.cost,0).ToString("F0"));s.phase=BeastTransferPhase.Cancelled;continue;}
                    s.spent=BeastTransferRules.Due(s.cost,0);s.phase=BeastTransferPhase.Channeling;
                    Messages.Message(NinjaLocalization.T("NBT_ChannelStarted"),s.donor,MessageTypeDefOf.CautionInput,false);
                }
                else
                {
                    if(!s.PatientReady(s.donor)||!s.PatientReady(s.vessel)||s.sealer.Position!=s.sealerCell)
                    {Interrupted(s.id);continue;}
                    s.elapsed++;
                    if(s.elapsed%60==0||s.elapsed>=BeastTransferRules.ChannelTicks)
                    {
                        float wanted=Mathf.Max(0,BeastTransferRules.Due(s.cost,s.elapsed)-s.spent);
                        if(!GentleBeastTransfer.Spend(s.sealer,wanted)){Interrupted(s.id);continue;}
                        s.spent+=wanted;s.sealer.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(1);
                        ChakraUtility.Comp(s.sealer)?.AddNinjutsuTraining(.004d);
                        FleckMaker.ThrowMicroSparks(s.donor.DrawPos,map);FleckMaker.ThrowMicroSparks(s.vessel.DrawPos,map);
                    }
                    if(s.elapsed>=BeastTransferRules.ChannelTicks)
                    {
                        if(Rand.Chance(s.chance)&&GentleBeastTransfer.Transfer(s.donor,s.vessel,s.beast))
                        {
                            s.phase=BeastTransferPhase.Succeeded;StopJobs(s);
                            s.donor.Drawer?.renderer?.SetAllGraphicsDirty();s.vessel.Drawer?.renderer?.SetAllGraphicsDirty();Verse.Find.ColonistBar?.MarkColonistsDirty();
                            GentleBeastTransfer.SuccessfulAftermath(s.donor,s.vessel);
                            Messages.Message(NinjaLocalization.T("NBT_Success",s.donor.LabelShort,s.vessel.LabelShort),s.vessel,MessageTypeDefOf.PositiveEvent,false);
                        }
                        else s.phase=BeastTransferPhase.Releasing;
                    }
                }
            }
        }
        private void Release(BeastTransferSession s)
        {
            if(Verse.Find.TickManager.TicksGame<s.nextReleaseTry)return;
            s.nextReleaseTry=Verse.Find.TickManager.TicksGame+60;StopJobs(s);
            var registry=TailedBeasts.Registry;
            var record=registry?.RegisteredBinding(s.donor,s.beast);
            if(s.beast==null||s.beast.Destroyed||s.beast.Dead||record==null)
            {s.phase=BeastTransferPhase.Failed;StopJobs(s);return;}
            IntVec3 center=s.bed?.Spawned==true?s.bed.Position:s.donor?.PositionHeld??s.vesselCell;
            if(!s.beast.Spawned)
            {
                if(!CellFinder.TryFindRandomCellNear(center,map,12,c=>c.InBounds(map)&&c.Standable(map)&&c.GetFirstPawn(map)==null,out IntVec3 at))
                    return; // Retain the unique world pawn/seal and retry: never discard it.
                if(!registry.ReleaseRegistered(s.donor,record,map,at))return;
            }
            else JinchurikiHost.ClearHost(s.donor,record);
            s.phase=BeastTransferPhase.Failed;StopJobs(s);
            GentleBeastTransfer.Aftermath(s.donor,s.vessel,Rand.Chance(BeastTransferRules.MentalRampageChance));
            TailedBeastGameplay.Enrage(s.beast,s.sealer,taming:true);
            Verse.Find.LetterStack.ReceiveLetter(NinjaLocalization.T("NBT_FailedTitle"),NinjaLocalization.T("NBT_FailedText",s.beast.LabelShort),LetterDefOf.ThreatBig,s.beast);
        }
        private static void StopJobs(BeastTransferSession s)
        {
            foreach(var p in new[]{s.donor,s.vessel,s.sealer})
                if(p?.CurJob!=null&&p.CurJob.count==s.id&&(p.CurJobDef.defName==BeastTransferRules.PatientJob||p.CurJobDef.defName==BeastTransferRules.OperatorJob))
                    p.jobs.EndCurrentJob(JobCondition.Succeeded);
        }
        public override void ExposeData()
        {
            base.ExposeData();Scribe_Collections.Look(ref sessions,"gentleBeastTransfers",LookMode.Deep);Scribe_Values.Look(ref nextId,"gentleBeastTransferNextId",1);
            if(sessions==null)sessions=new List<BeastTransferSession>();
            if(Scribe.mode==LoadSaveMode.PostLoadInit)nextId=Math.Max(nextId,sessions.Count==0?1:sessions.Max(s=>s.id)+1);
        }
    }
    public sealed class JobDriver_BeastTransferPatient : JobDriver
    {
        private MapComponent_BeastTransfer Owner=>GentleBeastTransfer.Component(pawn.Map);
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,job.targetA.Thing is Building_Bed bed?bed.SleepingSlotsCount:1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            var owner=Owner;int id=job.count;AddFinishAction(c=>{if(!pawn.Downed)pawn.jobs.posture=PawnPosture.Standing;owner?.JobEnded(id,pawn,c);});
            AddEndCondition(()=>owner?.FindSession(id)?.Active==true?JobCondition.Ongoing:JobCondition.Succeeded);
            if(job.targetA.Thing is Building_Bed bed)
            {
                // A voluntary ritual does not require sickness, injuries, or a surgery bill.
                // Vanilla GotoBed/LayDown reject healthy pawns in medical beds.
                AddEndCondition(()=>GentleBeastTransfer.RitualBed(pawn,bed)&&
                    Enumerable.Range(0,bed.SleepingSlotsCount).All(i=>bed.GetCurOccupant(i)==null||bed.GetCurOccupant(i)==pawn)
                    ?JobCondition.Ongoing:JobCondition.Incompletable);
                var go=new Toil{defaultCompleteMode=ToilCompleteMode.PatherArrival};
                go.initAction=()=>{var at=RestUtility.GetBedSleepingSlotPosFor(pawn,bed);if(pawn.Position==at)ReadyForNextToil();else pawn.pather.StartPath(at,PathEndMode.OnCell);};
                go.tickAction=()=>{var occupant=bed.GetCurOccupantAt(pawn.pather.Destination.Cell);if(occupant!=null&&occupant!=pawn)pawn.pather.StartPath(RestUtility.GetBedSleepingSlotPosFor(pawn,bed),PathEndMode.OnCell);};
                yield return go;
                var lie=new Toil{defaultCompleteMode=ToilCompleteMode.Never};
                lie.initAction=()=>{pawn.pather.StopDead();pawn.jobs.posture=PawnPosture.LayingInBed;asleep=false;};yield return lie;
            }
            else
            {
                yield return Toils_Goto.GotoCell(TargetIndex.A,PathEndMode.OnCell);
                var wait=new Toil{defaultCompleteMode=ToilCompleteMode.Never};wait.initAction=()=>pawn.pather.StopDead();
                wait.tickAction=()=>{var s=owner?.FindSession(id);if(s?.donor?.Spawned==true)pawn.rotationTracker.FaceTarget(s.donor);};yield return wait;
            }
        }
    }
    public sealed class JobDriver_BeastTransferChannel : JobDriver
    {
        private MapComponent_BeastTransfer Owner=>GentleBeastTransfer.Component(pawn.Map);
        private bool ResolveCell()
        {
            var s=Owner?.FindSession(job.count);if(s==null)return false;
            if(!s.sealerCell.IsValid&&!GentleBeastTransfer.OperatorCell(pawn,s.bed,s.vesselCell,out s.sealerCell))return false;
            // Older saves targeted the bed. Upgrade that target once, including loaded drivers.
            job.targetA=s.sealerCell;return true;
        }
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>ResolveCell()&&pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed)&&
            pawn.Reserve(job.targetB,job,1,-1,null,errorOnFailed)&&pawn.Reserve(job.targetC,job,1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            var owner=Owner;int id=job.count;AddFinishAction(c=>owner?.JobEnded(id,pawn,c));
            this.FailOnDestroyedOrNull(TargetIndex.B);this.FailOnDestroyedOrNull(TargetIndex.C);
            AddEndCondition(()=>owner?.FindSession(id)?.Active==true?JobCondition.Ongoing:JobCondition.Succeeded);
            // Keep the original two-toil layout so saved channel drivers retain their index.
            var go=Toils_Goto.GotoCell(TargetIndex.A,PathEndMode.OnCell);var walk=go.initAction;
            go.initAction=()=>{if(ResolveCell())walk();else EndJobWith(JobCondition.Incompletable);};yield return go;
            var channel=new Toil{defaultCompleteMode=ToilCompleteMode.Never};channel.initAction=()=>pawn.pather.StopDead();
            channel.tickAction=()=>pawn.rotationTracker.FaceTarget(job.targetB);
            channel.WithProgressBar(TargetIndex.B,()=>Mathf.Clamp01((owner?.FindSession(id)?.elapsed??0)/(float)BeastTransferRules.ChannelTicks));yield return channel;
        }
    }
}
