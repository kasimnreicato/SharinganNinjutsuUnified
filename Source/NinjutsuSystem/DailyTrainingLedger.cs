using System;
using System.Collections.Generic;
using System.Linq;
namespace NinjutsuSystem
{
    public static class DailyTrainingLedger
    {
        public static void Expand(List<int> allocation,List<double> spent)
        { while(allocation.Count<DailyTraining.Count)allocation.Add(0);while(spent.Count<DailyTraining.Count)spent.Add(0d); }
        public static double Remaining(List<int> allocation,List<double> spent,int category)
        { return category<0||category>=DailyTraining.Count?0d:Math.Max(0d,Math.Min(allocation[category]-spent[category],10d-spent.Sum())); }
    }
}
