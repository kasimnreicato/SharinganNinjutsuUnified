using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    /// <summary>傀儡使用专用思考树。只有六道傀儡接取殖民地工作。</summary>
    public static class PuppetBehaviour228
    {
        public static bool Artificial(Pawn p)
        {
            var d=Puppets227.Profile(p);
            return d!=null&&string.IsNullOrEmpty(d.sourceId)&&(d.sourceName=="人工机关构架"||p.def.defName=="NS_PuppetMechanismRace");
        }
        public static Texture2D Icon(string name)=>ContentFinder<Texture2D>.Get("UI/Puppets/"+name);

        /// <summary>只清理人工框架的随机人类信息；尸体的器官、基因和忍术对象不被重建。</summary>
        public static void Normalize(Pawn p,bool fresh=false)
        {
            var d=Puppets227.Profile(p);if(d==null)return;
            if(Artificial(p))
            {
                PuppetAppearance229.RestoreNative(p,fresh);
                p.Name=new NameSingle(Puppets227.TierName(d.tier)+"机关傀儡");
                p.relations?.ClearAllRelations();
                if(p.story!=null){p.story.Childhood=DefDatabase<BackstoryDef>.GetNamed("NS_PuppetAssembly228");p.story.Adulthood=DefDatabase<BackstoryDef>.GetNamed("NS_PuppetService228");}
                if(p.genes!=null)foreach(var gene in p.genes.GenesListForReading.Where(g=>NinjaBloodlineRules.Kind(g.def.defName)!=NinjaBloodline.None).ToList())p.genes.RemoveGene(gene);
                // 仅第一次迁移旧框架时清除生成疤痕，不会在重载时治愈战斗损伤。
                if(fresh||d.presentationVersion<1)
                {
                    Puppets227.RestoreStructure(p);
                    // 永久疤痕的Heal会按原版规则拒绝治疗，首次装配/迁移必须直接移除随机旧伤。
                    foreach(var injury in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())p.health.RemoveHediff(injury);
                }

            }
            if(p.playerSettings!=null&&(d.tier!=PuppetTier227.SixPaths||fresh||d.presentationVersion==0))
                p.playerSettings.hostilityResponse=HostilityResponseMode.Attack;
            d.presentationVersion=1;
            p.Drawer?.renderer?.SetAllGraphicsDirty();Find.ColonistBar?.MarkColonistsDirty();
        }
        public static bool CanAutomate(Pawn p)
        {var d=Puppets227.Profile(p);return d?.online==true&&Puppets227.Ready(d.master)&&!p.Downed;}
        public static bool FollowCell(Pawn p,out IntVec3 cell,bool wander)
        {
            cell=IntVec3.Invalid;var d=Puppets227.Profile(p);if(!CanAutomate(p))return false;
            var owner=d.master;int start=0;
            int count=GenRadial.NumCellsInRadius(4);
            for(int i=0;i<count;i++)
            {
                var offset=GenRadial.RadialPattern[(i+start)%count];int dist=offset.LengthHorizontalSquared;
                if(dist<2||dist>(wander?16:9))continue;
                var c=owner.Position+offset;
                if(c.InBounds(p.Map)&&c.Standable(p.Map)&&!c.IsForbidden(p)&&!c.GetThingList(p.Map).OfType<Pawn>().Any(q=>q!=p)&&p.CanReach(c,PathEndMode.OnCell,Danger.Some))
                {cell=c;return true;}
            }
            return false;
        }
        public static bool Autonomous(Job job)=>job==null||job.def.defName=="NS_PuppetPatrol228"||job.def==JobDefOf.Wait||job.def==JobDefOf.Wait_Combat||job.def==JobDefOf.Wait_Wander;
        public static Job FollowJob(Pawn p,bool wander)
        {
            if(p.Position.DistanceToSquared(Puppets227.Profile(p).master.Position)<=9||!FollowCell(p,out var cell,false))return JobMaker.MakeJob(JobDefOf.Wait_Combat,90);
            var job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_PuppetPatrol228"),cell);
            job.expiryInterval=180;job.checkOverrideOnExpire=true;job.locomotionUrgency=Puppets227.Profile(p)?.master?.pather?.Moving==true?Puppets227.Profile(p).master.CurJob?.locomotionUrgency??LocomotionUrgency.Jog:LocomotionUrgency.Jog;return job;
        }
        /// <summary>只在傀儡的轻量调度点检查主人位移，不能打断玩家下达的攻击或装备命令。</summary>
        public static void FollowMaster(Pawn p,int now)
        {
            var d=Puppets227.Profile(p);if(d==null||!CanAutomate(p)||now<d.nextFollow)return;
            d.nextFollow=now+15;
            d.lastMasterPosition=d.master.Position;
            if(!Autonomous(p.CurJob))return;
            if(p.Position.DistanceToSquared(d.master.Position)<=9)
            {
                if(p.CurJob?.def.defName=="NS_PuppetPatrol228")p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait_Combat,90),JobCondition.InterruptForced);
                return;
            }
            if(p.CurJob?.def.defName=="NS_PuppetPatrol228"&&p.pather.Moving&&p.CurJob.targetA.Cell.DistanceToSquared(d.master.Position)<=9)return;
            p.jobs.StartJob(FollowJob(p,false),JobCondition.InterruptForced);
        }
    }
    public sealed class JobGiver_PuppetPatrol228:ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn p)
        {
            if(!PuppetBehaviour228.CanAutomate(p))return JobMaker.MakeJob(JobDefOf.Wait,90);
            if(p.Drafted)return JobMaker.MakeJob(JobDefOf.Wait_Combat,90);
            return PuppetBehaviour228.FollowJob(p,true);
        }
    }
    // 原版仅给有机生物创建关系/灵能账本，但人形生成器和部分装备模组会无条件读取它们。
    // 为机关体保留空账本以兼容这些接口，实际社交、关系生成和情绪需求仍被专用规则屏蔽。
    [HarmonyPatch(typeof(PawnComponentsUtility),nameof(PawnComponentsUtility.CreateInitialComponents))]
    public static class PuppetCompatibilityTrackers228
    {
        static void Postfix(Pawn pawn)
        {
            if(pawn.def.defName!="NS_PuppetMechanismRace")return;
            if(pawn.relations==null)pawn.relations=new Pawn_RelationsTracker(pawn);
            if(ModsConfig.RoyaltyActive&&pawn.psychicEntropy==null)pawn.psychicEntropy=new Pawn_PsychicEntropyTracker(pawn);
        }
    }
    public sealed class JobGiver_PuppetGuard228:JobGiver_AIFightEnemy
    {
        public JobGiver_PuppetGuard228(){targetAcquireRadius=12;targetKeepRadius=15;}
        protected override Job TryGiveJob(Pawn p)=>PuppetBehaviour228.CanAutomate(p)&&!p.Drafted?base.TryGiveJob(p):null;
        protected override bool ExtraTargetValidator(Pawn p,Thing target)
        {var d=Puppets227.Profile(p);return d!=null&&Puppets227.InRange(d.master,target.Position,p.Map,d.tier)&&base.ExtraTargetValidator(p,target);}
        protected override bool TryFindShootingPosition(Pawn p,out IntVec3 dest,Verb verbToUse=null)
        {
            var d=Puppets227.Profile(p);var target=p.mindState.enemyTarget;var verb=verbToUse??p.TryGetAttackVerb(target);
            dest=IntVec3.Invalid;if(d==null||target==null||verb==null)return false;
            return CastPositionFinder.TryFindCastPosition(new CastPositionRequest{caster=p,target=target,verb=verb,maxRangeFromTarget=verb.verbProps.range,locus=d.master.Position,maxRangeFromLocus=d.tier==PuppetTier227.SixPaths?9999:Puppets227.Range(d.tier)-1,validator=c=>Puppets227.InRange(d.master,c,p.Map,d.tier)},out dest);
        }
    }
    [HarmonyPatch(typeof(Pawn_Thinker),"get_MainThinkTree")]
    public static class PuppetThinkTree228
    {
        static void Postfix(Pawn_Thinker __instance,ref ThinkTreeDef __result)
        {
            var profile=Puppets227.Profile(__instance.pawn);
            if(profile!=null)__result=DefDatabase<ThinkTreeDef>.GetNamed(
                profile.tier==PuppetTier227.SixPaths?"NS_PuppetSixThink240":"NS_PuppetThink228");
        }
    }
    [HarmonyPatch(typeof(Pawn_Thinker),"get_ConstantThinkTree")]
    public static class PuppetConstantTree228
    {static void Postfix(Pawn_Thinker __instance,ref ThinkTreeDef __result){if(Puppets227.Profile(__instance.pawn)!=null)__result=null;}}
    [HarmonyPatch(typeof(PawnUIOverlay),nameof(PawnUIOverlay.DrawPawnGUIOverlay))]
    public static class PuppetNoName228
    {static bool Prefix(Pawn ___pawn)=>Puppets227.Profile(___pawn)==null;}
    [HarmonyPatch(typeof(ShadowCloneBarEntriesPatch),nameof(ShadowCloneBarEntriesPatch.PrepareEntries))]
    public static class PuppetNoColonistPortrait228
    {
        static void Prefix(List<ColonistBar.Entry> entries)
        {
            foreach(var group in entries.GroupBy(e=>e.group).ToList())
            {var members=group.ToList();if(members.All(e=>Puppets227.Profile(e.pawn)!=null)){int i=entries.IndexOf(members[0]);entries[i]=new ColonistBar.Entry(null,members[0].map,members[0].group);}}
            entries.RemoveAll(e=>Puppets227.Profile(e.pawn)!=null);
        }
    }
    [HarmonyPatch(typeof(Pawn_InteractionsTracker),nameof(Pawn_InteractionsTracker.TryInteractWith))]
    public static class PuppetNoSocial228
    {static bool Prefix(Pawn ___pawn,Pawn recipient,ref bool __result){if(Puppets227.Profile(___pawn)==null&&Puppets227.Profile(recipient)==null)return true;__result=false;return false;}}
    [HarmonyPatch(typeof(Pawn_InteractionsTracker),nameof(Pawn_InteractionsTracker.CanInteractNowWith))]
    public static class PuppetNoSocialCandidate228
    {static bool Prefix(Pawn ___pawn,Pawn recipient,ref bool __result){if(Puppets227.Profile(___pawn)==null&&Puppets227.Profile(recipient)==null)return true;__result=false;return false;}}
    [HarmonyPatch(typeof(ThoughtWorker),nameof(ThoughtWorker.CurrentSocialState))]
    public static class PuppetNoSocialThought228
    {static bool Prefix(Pawn p,Pawn otherPawn,ref ThoughtState __result){if(Puppets227.Profile(p)==null&&Puppets227.Profile(otherPawn)==null)return true;__result=ThoughtState.Inactive;return false;}}
    [HarmonyPatch(typeof(ITab_Pawn_Social),"get_IsVisible")]
    public static class PuppetSocialTab228
    {
        static readonly Func<ITab_Pawn_Social,Pawn> Selected=AccessTools.MethodDelegate<Func<ITab_Pawn_Social,Pawn>>(AccessTools.PropertyGetter(typeof(ITab_Pawn_Social),"SelPawnForSocialInfo"));
        static void Postfix(ITab_Pawn_Social __instance,ref bool __result){if(__result&&Puppets227.Profile(Selected(__instance))!=null)__result=false;}
    }
    [HarmonyPatch(typeof(RecipeDef),"get_AvailableNow")]
    public static class PuppetNoManualCraft228
    {static void Postfix(RecipeDef __instance,ref bool __result){if(PuppetChanges230.Retired(__instance.defName))__result=false;}}
    [HarmonyPatch(typeof(Bill_Production),nameof(Bill_Production.ShouldDoNow))]
    public static class PuppetRetiredBill228
    {static void Postfix(Bill_Production __instance,ref bool __result){if(PuppetChanges230.Retired(__instance.recipe?.defName))__result=false;}}
}
