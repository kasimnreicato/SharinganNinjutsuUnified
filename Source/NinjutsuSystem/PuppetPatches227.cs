using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    [HarmonyPatch(typeof(Pawn_NeedsTracker),"ShouldHaveNeed")]
    public static class PuppetNeeds227
    {static bool Prefix(Pawn ___pawn,ref bool __result){if(Puppets227.Profile(___pawn)==null)return true;__result=false;return false;}}
    // 部分生活模组在ShouldHaveNeed的后置补丁中重新允许饮水/卫生需求。
    // 只在傀儡需求重建结束时清除，并重新绑定原版的直接字段；不对全体Pawn轮询。
    [HarmonyPatch(typeof(Pawn_NeedsTracker),nameof(Pawn_NeedsTracker.AddOrRemoveNeedsAsAppropriate))]
    public static class PuppetNeedsFinalize227
    {
        [HarmonyPriority(Priority.Last)]static void Postfix(Pawn_NeedsTracker __instance,Pawn ___pawn)
        {if(Puppets227.Profile(___pawn)!=null)Puppets227.RemoveNeeds(___pawn);}
    }
    [HarmonyPatch(typeof(MentalBreaker),"get_CanDoRandomMentalBreaks")]
    public static class PuppetMentalBreak227
    {static void Postfix(Pawn ___pawn,ref bool __result){if(Puppets227.Profile(___pawn)!=null)__result=false;}}
    [HarmonyPatch(typeof(MentalStateHandler),nameof(MentalStateHandler.TryStartMentalState))]
    public static class PuppetNoMentalState227
    {static bool Prefix(Pawn ___pawn,ref bool __result){if(Puppets227.Profile(___pawn)==null)return true;__result=false;return false;}}
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.WorkTagIsDisabled))]
    public static class PuppetWorkTags227
    {static void Postfix(Pawn __instance,WorkTags __0,ref bool __result){var d=Puppets227.Profile(__instance);if(d!=null)__result=d.tier==PuppetTier227.SixPaths&&d.master!=null?d.master.WorkTagIsDisabled(__0):false;}}
    // 模板是最终技能等级，不能再叠加来源种族的基因技能偏移；六道同步时已读取主人的最终等级。
    [HarmonyPatch(typeof(SkillRecord),"get_Aptitude")]
    public static class PuppetSkillAptitude227
    {static void Postfix(SkillRecord __instance,ref int __result){var d=Puppets227.Profile(__instance.Pawn);if(d!=null)__result=d.tier==PuppetTier227.SixPaths&&d.master!=null&&Puppets227.Profile(d.master)==null?d.master.skills.GetSkill(__instance.def).Aptitude:0;}}
    [HarmonyPatch(typeof(SkillRecord),"get_TotallyDisabled")]
    public static class PuppetSkillDisabled227
    {static void Postfix(SkillRecord __instance,ref bool __result){var d=Puppets227.Profile(__instance.Pawn);if(d!=null)__result=d.tier==PuppetTier227.SixPaths&&d.master!=null?d.master.skills.GetSkill(__instance.def).TotallyDisabled:false;}}
    [HarmonyPatch(typeof(SkillRecord),"get_PermanentlyDisabled")]
    public static class PuppetSkillPermanent227
    {static void Postfix(SkillRecord __instance,ref bool __result){var d=Puppets227.Profile(__instance.Pawn);if(d!=null)__result=d.tier==PuppetTier227.SixPaths&&d.master!=null?d.master.skills.GetSkill(__instance.def).PermanentlyDisabled:false;}}
    [HarmonyPatch(typeof(Pawn),"get_HealthScale")]
    public static class PuppetHealth227
    {static void Postfix(Pawn __instance,ref float __result){if(Puppets227.Profile(__instance)!=null)__result*=Puppets227.HealthFactor(__instance);}}
    [HarmonyPatch(typeof(Pawn_PathFollower),nameof(Pawn_PathFollower.StartPath))]
    public static class PuppetRange227
    {
        static bool Prefix(Pawn ___pawn,LocalTargetInfo dest)
        {
            var d=Puppets227.Profile(___pawn);if(d==null)return true;
            if(!d.online||!Puppets227.InRange(d.master,dest.Cell,___pawn.Map,d.tier)){___pawn.pather.StopDead();d.reason="移动目标超出操控范围";return false;}return true;
        }
    }
    // 工作扫描时即剔除控制半径外的资源/工作点，避免自动接取永远走不到的任务。
    [HarmonyPatch]
    public static class PuppetReachability227
    {
        static IEnumerable<MethodBase> TargetMethods()=>AccessTools.GetDeclaredMethods(typeof(ReachabilityUtility)).Where(m=>m.Name==nameof(ReachabilityUtility.CanReach));
        static bool Prefix(Pawn pawn,LocalTargetInfo dest,ref bool __result)
        {var d=Puppets227.Profile(pawn);if(d==null||d.online&&Puppets227.InRange(d.master,dest.Cell,pawn.Map,d.tier))return true;__result=false;return false;}
    }
    [HarmonyPatch(typeof(Pawn_JobTracker),nameof(Pawn_JobTracker.StartJob))]
    public static class PuppetOfflineJobs227
    {static bool Prefix(Pawn ___pawn){var d=Puppets227.Profile(___pawn);return d==null||d.online||d.packing;}}
    [HarmonyPatch(typeof(Ability),"get_CanCast")]
    public static class PuppetCast227
    {static void Postfix(Ability __instance,ref AcceptanceReport __result){var d=Puppets227.Profile(__instance.pawn);if(d!=null&&!d.online)__result="傀儡未连接主人";}}
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]
    public static class PuppetKill227
    {
        [HarmonyPriority(Priority.First)]static bool Prefix(Pawn __instance)
        {var d=Puppets227.Profile(__instance);if(d==null||d.discarding)return true;d.pendingBreak=true;return false;}
        static void Postfix(Pawn __instance){GameComponent_Puppets227.Current?.MasterChanged(__instance);}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.PostApplyDamage))]
    public static class PuppetDamage227
    {static void Postfix(Pawn __instance){var d=Puppets227.Profile(__instance);if(d!=null&&!d.packing&&AnimalContracts166.Fatal(__instance))d.pendingBreak=true;GameComponent_Puppets227.Current?.MasterChanged(__instance);}}
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class PuppetOrganDamage227
    {
        static void Prefix(Thing __instance,out List<Hediff> __state)
        {
            __state=null;if(!(__instance is Pawn p)||Puppets227.Profile(p)==null)return;
            __state=p.health.hediffSet.hediffs.Where(h=>h.Part!=null&&h.def.defName.StartsWith("SC_")&&!(h is Hediff_Injury)&&!(h is Hediff_MissingPart)).ToList();
        }
        static void Postfix(Thing __instance,List<Hediff> __state)
        {
            if(__state==null||!(__instance is Pawn p))return;var d=Puppets227.Profile(p);if(d==null)return;
            foreach(var h in __state)if(!p.health.hediffSet.hediffs.Contains(h)&&!d.repairOrgans.Contains(h))d.repairOrgans.Add(h);
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Destroy))]
    public static class PuppetDestroyed227
    {static bool Prefix(Pawn __instance){var d=Puppets227.Profile(__instance);if(d==null||d.discarding)return true;d.pendingBreak=true;return false;}}
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.DropAndForbidEverything))]
    public static class PuppetKeepEquipment227
    {static bool Prefix(Pawn __instance)=>Puppets227.Profile(__instance)==null;}
    [HarmonyPatch]
    public static class PuppetKeepPrimary227
    {
        static IEnumerable<MethodBase> TargetMethods()=>AccessTools.GetDeclaredMethods(typeof(Pawn_EquipmentTracker)).Where(m=>m.ReturnType==typeof(bool)&&(m.Name=="TryDropEquipment"||m.Name=="TryTransferEquipmentToContainer"));
        static bool Prefix(Pawn ___pawn,ref bool __result)
        {if(!PuppetGear235.Locked(___pawn))return true;__result=false;return false;}
    }
    [HarmonyPatch(typeof(Pawn_EquipmentTracker),nameof(Pawn_EquipmentTracker.DestroyEquipment))]
    public static class PuppetNoGearDestruction227
    {static bool Prefix(Pawn ___pawn){var d=Puppets227.Profile(___pawn);return d==null||d.discarding||d.online&&!d.pendingBreak&&___pawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation);}}
    [HarmonyPatch(typeof(Pawn_HealthTracker),"MakeDowned")]
    public static class PuppeteerDown227
    {static void Postfix(Pawn ___pawn)=>GameComponent_Puppets227.Current?.MasterChanged(___pawn);}
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.DeSpawn))]
    public static class PuppeteerLeave227
    {
        static void Prefix(Pawn __instance, DestroyMode mode)
        {
            bool travelling = mode == DestroyMode.Vanish && __instance.Spawned &&
                !__instance.Dead && PuppetMasterDestroy232.Current != __instance;
            GameComponent_Puppets227.Current?.BeforeMasterLeaves(__instance, travelling);
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.Destroy))]
    internal static class PuppetMasterDestroy232
    {
        [ThreadStatic] internal static Pawn Current;

        static void Prefix(Pawn __instance, out Pawn __state)
        {
            __state = Current;
            Current = __instance;
        }

        static void Finalizer(Pawn __state) => Current = __state;
    }
    [HarmonyPatch(typeof(CaravanFormingUtility),nameof(CaravanFormingUtility.AllSendablePawns))]
    public static class PuppetCaravan227
    {static void Postfix(ref List<Pawn> __result){__result.RemoveAll(p=>Puppets227.Profile(p)!=null);}}
    [HarmonyPatch(typeof(HediffComp_Chakra),"get_Maximum")]
    public static class PuppetChakraMirror227
    {static void Postfix(HediffComp_Chakra __instance,ref float __result){var d=Puppets227.Profile(__instance.parent.pawn);if(d?.tier==PuppetTier227.SixPaths&&d.master!=null&&Puppets227.Profile(d.master)==null){var c=ChakraUtility.Comp(d.master);if(c!=null)__result=c.Maximum;}}}
    [HarmonyPatch(typeof(Pawn_AbilityTracker),nameof(Pawn_AbilityTracker.GainAbility))]
    public static class PuppeteerLearn227
    {
        static void Postfix(Pawn ___pawn,AbilityDef def)
        {if(def.defName=="NS_PuppetControl227"&&Puppets227.Profile(___pawn)==null&&Puppets227.Operator(___pawn)==null)___pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("NS_Puppeteer227"));}
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    public static class PuppetMasterCommands227
    {
        static void Postfix(Pawn __instance,ref IEnumerable<Gizmo> __result){if(Puppets227.Qualified(__instance)&&__instance.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_PuppetControl227"))==null)__result=__result.Concat(new[]{new Command_Action{icon=PuppetBehaviour228.Icon("Control"),defaultLabel="傀儡操控",action=()=>Puppets227.Open(__instance)}});}
    }
    public sealed class CompProperties_PuppetCommand227:CompProperties_AbilityEffect
    {public CompProperties_PuppetCommand227(){compClass=typeof(CompAbilityEffect_PuppetCommand227);}}
    public sealed class CompAbilityEffect_PuppetCommand227:CompAbilityEffect
    {public override void Apply(LocalTargetInfo target,LocalTargetInfo dest){base.Apply(target,dest);Puppets227.Open(parent.pawn);}}
    public sealed class CompProperties_PuppetPath227:CompProperties_AbilityEffect
    {public string kind;public CompProperties_PuppetPath227(){compClass=typeof(CompAbilityEffect_PuppetPath227);}}
    public sealed class CompAbilityEffect_PuppetPath227:CompAbilityEffect
    {
        new CompProperties_PuppetPath227 Props=>(CompProperties_PuppetPath227)props;
        static AnimalContract166 AnimalReady(Pawn master){var s=GameComponent_AnimalContracts166.Current;return s?.contracts.FirstOrDefault(c=>c.owner==master&&c.animal!=null&&!c.animal.Dead&&!c.animal.Destroyed&&!c.fatalPending&&s.Holds(c.animal)&&c.recoverUntil<=AnimalContracts166.Now);}
        public override bool GizmoDisabled(out string reason){var d=Puppets227.Profile(parent.pawn);reason="需要已连接的六道傀儡";if(d?.tier!=PuppetTier227.SixPaths||!d.online)return true;reason="主人没有可用的通灵契约兽";var animal=Props.kind=="animal"?AnimalReady(d.master):null;if(Props.kind=="animal"&&animal==null)return true;reason="查克拉不足";if(Props.kind=="animal"?!SummonTiers226.CanConsumeChakraForSummon(parent.pawn,SummonGrowth166.Tier(animal.animal)):!ChakraUtility.CanPay(parent.pawn,20))return true;reason=null;return false;}
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false)
        {if(Props.kind!="naraka")return base.Valid(target,throwMessages);var p=target.Pawn;bool valid=p?.Spawned==true&&p.Faction==parent.pawn.Faction&&Puppets227.Profile(p)!=null&&!Puppets227.Profile(p).pendingBreak;if(!valid&&throwMessages)Messages.Message("需要同阵营未损毁的傀儡",MessageTypeDefOf.RejectInput,false);return valid;}
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        {
            base.Apply(target,dest);Pawn caster=parent.pawn;var d=Puppets227.Profile(caster);if(d?.online!=true)return;
            if(Props.kind=="animal")
            {
                var contract=AnimalReady(d.master);var state=GameComponent_AnimalContracts166.Current;
                if(contract==null||!SummonTiers226.CanConsumeChakraForSummon(caster,SummonGrowth166.Tier(contract.animal)))return;
                if(state.Deploy(contract,caster.Map,caster.Position,true)&&!SummonTiers226.TryConsumeChakraForSummon(caster,SummonGrowth166.Tier(contract.animal)))state.Store(contract,false);
                return;
            }
            if(Props.kind=="naraka"&&!Valid(target))return;
            if(!ChakraUtility.TrySpend(caster,20))return;
            if(Props.kind=="asura")
            {var shot=(Projectile)GenSpawn.Spawn(DefDatabase<ThingDef>.GetNamed("NS_PuppetAsuraProjectile"),caster.Position,caster.Map);shot.Launch(caster,caster.DrawPos,target,target,ProjectileHitFlags.All);}
            else if(Props.kind=="preta")
            {int count=0;foreach(var p in caster.Map.listerThings.ThingsInGroup(ThingRequestGroup.Projectile).ToList())if(p.Position.InHorDistOf(caster.Position,7)&&p is Projectile shot&&shot.Launcher!=null&&shot.Launcher.HostileTo(caster)){p.Destroy();count++;}var c=ChakraUtility.PaymentComp(caster);c.chakra=Math.Min(c.Maximum,c.chakra+count*5);FleckMaker.Static(caster.Position,caster.Map,FleckDefOf.PsycastAreaEffect,7);}
            else if(Props.kind=="naraka")
            {if(target.Pawn is Pawn p&&Puppets227.Profile(p)!=null)foreach(var wound in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())wound.Heal(12);}
        }
    }
}
