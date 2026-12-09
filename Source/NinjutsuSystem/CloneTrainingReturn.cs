using System;
using System.Collections.Generic;
using System.Linq;
using Verse;

namespace NinjutsuSystem
{
    public interface ICloneTrainingReturn { void SettleTraining(); }

    // Stored on each clone marker rather than a global list of dismissed Pawns.
    // Raw points plus their fractional residue preserve sub-point practice.
    public sealed class CloneTrainingRecord:IExposable
    {
        private List<double> baseline;
        private bool settled;
        public static CloneTrainingRecord Capture(Pawn clone)=>new CloneTrainingRecord{baseline=CloneTrainingPoints.Read(clone).ToList()};
        public void Settle(Pawn clone,Pawn source)
        {
            if(settled)return;settled=true;
            if(baseline==null||baseline.Count!=DailyTraining.Count||source==null||source==clone||source.Destroyed||source.Discarded||CloneSocialPolicy.IsClone(source))return;
            var current=CloneTrainingPoints.Read(clone);var gains=new double[DailyTraining.Count];
            for(int i=0;i<gains.Length;i++)
            {
                double delta=current[i]-baseline[i];
                if(!double.IsNaN(delta)&&!double.IsInfinity(delta)&&delta>0)gains[i]=delta;
            }
            ChakraUtility.Comp(source)?.ReceiveCloneTraining(gains);
            TaijutsuUtility.Get(source)?.ReceiveCloneTraining(gains);
        }
        public void ExposeData()
        {
            Scribe_Collections.Look(ref baseline,"initialTrainingPoints",LookMode.Value);
            Scribe_Values.Look(ref settled,"trainingReturned",false);
        }
    }
    public static class CloneTrainingPoints
    {
        public static double[] Read(Pawn pawn)
        {
            var result=new double[DailyTraining.Count];
            ChakraUtility.Comp(pawn)?.ReadCloneTraining(result);
            TaijutsuUtility.Get(pawn)?.ReadCloneTraining(result);
            return result;
        }
        internal static void Settle(Pawn clone)
        {
            if(clone?.health?.hediffSet==null)return;
            foreach(var comp in clone.health.hediffSet.hediffs.OfType<HediffWithComps>()
                .SelectMany(h=>h.comps??new List<HediffComp>()).OfType<ICloneTrainingReturn>().ToArray())comp.SettleTraining();
        }
    }
}
