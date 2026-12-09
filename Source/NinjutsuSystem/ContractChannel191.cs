using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class ContractChannel191
    {
        public const int Ticks = 180;
        [ThreadStatic] public static bool Completing;
        public static void Complete(AnimalContract166 contract)
        {
            bool previous=Completing;
            try { Completing=true;AnimalContracts166.Summon(contract); }
            finally { Completing=previous; }
        }
        public static bool OrderSummon(AnimalContract166 contract)
        {
            if (!AnimalContracts166.CanSummon(contract,out string reason))
            { Messages.Message(reason,MessageTypeDefOf.RejectInput,false); return false; }
            var def=DefDatabase<JobDef>.GetNamed("NS_SummonAnimal191");
            var pawn=contract.owner;
            if(pawn.CurJobDef==def&&pawn.CurJob.targetA.Pawn==contract.animal)return true;
            pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(def,contract.animal,pawn));
            return pawn.CurJobDef==def;
        }
        public static Toil Charge(Pawn pawn,string audio,string label,Func<float> progress,Action cancel,Func<bool> valid)
        {
            var toil=ToilMaker.MakeToil("ContractChannel191");
            toil.defaultCompleteMode=ToilCompleteMode.Delay;toil.defaultDuration=Ticks;
            toil.initAction=()=>{pawn.pather.StopDead();NinjutsuCastFeedback.BeginCustom(pawn,audio,label);};
            toil.tickAction=()=>
            {
                if(!valid()){cancel();return;}
                NinjutsuCastFeedback.UpdateCustom(pawn,progress());
            };
            toil.WithProgressBarToilDelay(TargetIndex.B);
            toil.AddFinishAction(()=>NinjutsuCastFeedback.EndCustom(pawn,progress()<.999f));
            return toil;
        }
    }
    public sealed class JobDriver_SummonAnimal191:JobDriver
    {
        private AnimalContract166 Contract=>GameComponent_AnimalContracts166.Current?.Find(job.targetA.Pawn);
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            job.SetTarget(TargetIndex.B,pawn);
            yield return ContractChannel191.Charge(pawn,"Contract_Summon191","NAC_Summon191".Translate(),
                ()=>1f-ticksLeftThisToil/(float)ContractChannel191.Ticks,
                ()=>EndJobWith(JobCondition.Incompletable),
                ()=>Contract?.owner==pawn&&AnimalContracts166.CanSummon(Contract,out _)&&pawn.stances?.stunner?.Stunned!=true);
            yield return Toils_General.Do(()=>ContractChannel191.Complete(Contract));
        }
    }
}
