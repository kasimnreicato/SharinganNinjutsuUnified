using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class MentorSkillTraining
    {
        // Techniques with their own physical gates register the same requirements
        // here, so teaching and their normal unlock path share one source of truth.
        public static readonly Dictionary<string,Func<Pawn,int[]>> CustomGoals=new Dictionary<string,Func<Pawn,int[]>>();

        public static int[] Goals(Pawn pawn,string art)
        {
            if(CustomGoals.TryGetValue(art??"",out var custom))return custom(pawn);
            var goals=new int[DailyTraining.Count];
            if(string.IsNullOrEmpty(art))return goals;
            if(ChakraAffinityUtility.IsTaijutsu(art))
            {
                if(TaijutsuUtility.TryGetLearningRequirement(art,out var physical))
                {goals[3]=physical.body;goals[physical.speed?2:1]=physical.secondary;}
            }
            else
            {
                goals[BasicGenjutsu.IsTechnique(art)?DailyTraining.Genjutsu:5]=NinjaRules214.RequiredProficiency(pawn,art);
                goals[DailyTraining.Knowledge]=NinjaRules214.RequiredKnowledge(pawn,art);
                var affinity=ChakraAffinityUtility.Get(pawn);
                if(affinity!=null&&NatureUtility.TryNatureOf(art,out var nature)&&!affinity.Knows(nature))
                    goals[5]=Math.Max(goals[5],ChakraAffinityRules.RequiredNinjutsu(affinity.KnownCount));
            }
            return goals;
        }

        public static float[] Levels(Pawn pawn)
        {
            var body=DailyTraining.Body(pawn);var chakra=ChakraUtility.Comp(pawn);
            return new[]{chakra?.TrainedCapacity??0,body?.strength??0,body?.agility??0,body?.endurance??0,
                chakra?.sealControl??0,chakra?.natureMastery??0,NinjaAttributes.GenjutsuPoints(pawn),NinjaAttributes.KnowledgePoints(pawn)}
                .Select(NinjaAttributes.DisplayLevel).ToArray();
        }

        public static bool Ready(Pawn pawn,string art,out string reason)
        {
            var goals=Goals(pawn,art);var levels=Levels(pawn);
            if(Enumerable.Range(0,DailyTraining.Count).Any(i=>levels[i]<goals[i]))
            {reason=MentorTraining175.T("PrepareAttributes",Missing(goals,levels));return false;}
            if(!ChakraAffinityUtility.Allowed(pawn,art,out reason))return false;
            if(CustomGoals.ContainsKey(art??"")){reason=null;return true;}
            return NinjaRankUtility.CanLearn(pawn,art,out reason);
        }

        private static string Missing(int[] goals,float[] levels)=>string.Join(" · ",
            Enumerable.Range(0,DailyTraining.Count).Where(i=>levels[i]<goals[i])
                .Select(i=>DailyTraining.Label(i)+" "+levels[i].ToString("0.##")+"/"+goals[i]));

        public static string Status(Pawn pawn,string art)
        {
            if(string.IsNullOrEmpty(art))return MentorTraining175.T("Basics");
            return Ready(pawn,art,out var reason)?MentorTraining175.T("LearnTechnique"):reason;
        }

        private static bool Reserve(Pawn pawn,int category)
        {
            if(DailyTraining.Can(pawn,category))return true;
            if(DailyTraining.ChakraCategory(category)&&ChakraAffinityUtility.Get(pawn)?.HasNoChakra==true)return false;
            var body=DailyTraining.Body(pawn);
            var plan=new List<int>(body.dailyAllocation);
            // Move only unused whole slots. The saved spent ledger is never
            // reset or refunded, including when switching the selected art.
            foreach(int donor in DailyTraining.Order.Where(i=>i!=category)
                .OrderByDescending(i=>plan[i]-body.dailySpent[i]))
            {
                while(!NinjaResearch156.CanAllocate(pawn,plan,category)&&
                    plan[donor]>(int)Math.Ceiling(Math.Max(0,body.dailySpent[donor]-1e-7)))plan[donor]--;
            }
            if(!NinjaResearch156.CanAllocate(pawn,plan,category))return false;
            plan[category]++;body.dailyAllocation=plan;
            return DailyTraining.Can(pawn,category);
        }

        public static int NextBranch(Pawn pawn,string art)
        {
            var body=DailyTraining.Body(pawn);if(body==null)return -1;body.PrepareTraining();
            if(string.IsNullOrEmpty(art))return DailyTraining.Order.Where(i=>DailyTraining.Can(pawn,i)).DefaultIfEmpty(-1).First();
            var goals=Goals(pawn,art);var levels=Levels(pawn);
            var missing=Enumerable.Range(0,DailyTraining.Count).Where(i=>levels[i]<goals[i])
                .OrderBy(i=>levels[i]/goals[i]).ToArray();
            if(missing.Length>0)
            {
                foreach(int category in missing)if(Reserve(pawn,category))return category;
                return -1;
            }
            var affinity=ChakraAffinityUtility.Get(pawn);
            if(affinity!=null&&NatureUtility.TryNatureOf(art,out var nature)&&!affinity.Knows(nature)&&affinity.CanStudy(nature))
            {affinity.trainingNature=(int)nature;return Reserve(pawn,5)?5:-1;}
            foreach(int category in DailyTraining.Order.Where(i=>goals[i]>0))if(Reserve(pawn,category))return category;
            return DailyTraining.Order.Where(i=>DailyTraining.Can(pawn,i)).DefaultIfEmpty(-1).First();
        }
    }
}
