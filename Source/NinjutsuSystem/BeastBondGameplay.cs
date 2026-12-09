using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace NinjutsuSystem
{
    public static class BeastBondGameplay
    {
        public static BeastBondState State(Pawn pawn)=>JinchurikiHost.Record(pawn)?.reservoir.bond;
        public static bool IsTransformed(Pawn pawn)=>pawn?.Spawned==true&&!pawn.Dead&&!pawn.Downed&&State(pawn)?.transformed==true;
        public static float Physical(Pawn pawn)
        {
            var reservoir=JinchurikiHost.Record(pawn)?.reservoir;
            return reservoir?.RampageTails>0?JinchurikiRampage.Physical(reservoir.RampageTails):reservoir?.bond.Physical??1;
        }
        public static float Ninjutsu(Pawn pawn,string id)
        {
            if(ChakraAffinityUtility.IsTaijutsu(id))return 1;
            var reservoir=JinchurikiHost.Record(pawn)?.reservoir;
            return reservoir?.RampageTails>0?JinchurikiRampage.Ninjutsu(reservoir.RampageTails):reservoir?.bond.Ninjutsu??1;
        }
        public static bool CanBomb(Pawn pawn)=>!WoodAdvanced.Suppressed(pawn)&&State(pawn) is BeastBondState bond&&bond.Stage>=2&&bond.mode==BeastChakraMode.Beast&&!bond.Transitioning;
        public static bool CanTalk(Pawn pawn)=>JinchurikiHost.Ready(pawn)&&!pawn.Drafted&&!pawn.InMentalState&&
            !JinchurikiHost.Suppressed(pawn)&&JinchurikiHost.Record(pawn) is TailedBeastRecord r&&!r.reservoir.rampaging&&
            r.reservoir.bond.CanTalk(Find.TickManager.TicksGame);
        public static bool BeginTalk(Pawn pawn)
        {
            if(!CanTalk(pawn))return false;
            Job job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_BeastCommunication"),pawn);
            pawn.jobs.TryTakeOrderedJob(job,JobTag.Misc);return true;
        }
        public static void Progress(TailedBeastRecord r)
        {
            if(!JinchurikiHost.IsSealed(r.host,r))return;
            r.reservoir.bond??=new BeastBondState();var bond=r.reservoir.bond;bond.Bind(r.host);
            if(r.host.Dead){bond.Stop();r.reservoir.borrowing=false;r.reservoir.CancelAttack();return;}
            bond.Progress(60);
            if(bond.Stage>bond.announcedStage)
            {
                bond.announcedStage=bond.Stage;r.reservoir.Initialize(r.tails);
                Messages.Message(NinjaLocalization.T(bond.Stage==1?"NBB_Recognition":"NBB_Bonded",r.host.LabelShort,r.beast.LabelShort),
                    r.host,MessageTypeDefOf.PositiveEvent,false);
            }
            if((bond.mode!=BeastChakraMode.Off||bond.Transitioning)&&(!r.host.Spawned||r.host.Downed||r.reservoir.rampaging||
                r.host.InMentalState||JinchurikiHost.Suppressed(r.host)))Stop(r.host,r);
        }
        public static bool Start(Pawn pawn,BeastChakraMode wanted)
        {
            var r=JinchurikiHost.Record(pawn);
            if(r==null||!JinchurikiHost.Ready(pawn)||pawn.InMentalState||r.reservoir.rampaging||JinchurikiHost.Suppressed(pawn)||
                !r.reservoir.bond.BeginMode(wanted,JinchurikiChakraPool.Spendable(pawn)))return false;
            r.reservoir.CancelAttack();
            if(pawn.CurJobDef?.defName=="NS_BeastCommunication")pawn.jobs.EndCurrentJob(JobCondition.InterruptForced);
            Changed(pawn);return true;
        }
        public static void Stop(Pawn pawn,TailedBeastRecord record=null)
        {
            var r=record??JinchurikiHost.Record(pawn);if(r==null)return;
            r.reservoir.bond.Stop();r.reservoir.borrowing=false;r.reservoir.CancelAttack();Changed(pawn);
        }
        public static void Exhausted(Pawn pawn)
        {Changed(pawn);if(pawn.Spawned)Messages.Message(NinjaLocalization.T("NBB_Exhausted"),pawn,MessageTypeDefOf.NeutralEvent,false);}
        public static bool Transform(Pawn pawn)
        {
            var r=JinchurikiHost.Record(pawn);
            if(r==null||!JinchurikiHost.Ready(pawn)||pawn.InMentalState||JinchurikiHost.Suppressed(pawn)||
                !r.reservoir.bond.BeginManifestation())return false;
            r.reservoir.CancelAttack();Changed(pawn);return true;
        }
        public static void TickTransition(Pawn pawn,TailedBeastRecord r)
        {
            var b=r.reservoir.bond;if(!b.Transitioning)return;
            if(!JinchurikiHost.Ready(pawn)||pawn.InMentalState||r.reservoir.rampaging||JinchurikiHost.Suppressed(pawn))
            {Stop(pawn,r);return;}
            if(b.TickTransition(JinchurikiChakraPool.Spendable(pawn)))
            {r.reservoir.Initialize(r.tails);r.reservoir.borrowing=b.mode!=BeastChakraMode.Off;Changed(pawn);}
        }
        public static bool CanSupport(Pawn pawn)
        {var r=JinchurikiHost.Record(pawn);return r?.tails==9&&r.reservoir.bond.Stage>=1&&!r.reservoir.bond.Transitioning;}
        private static void Changed(Pawn pawn)
        {pawn?.Drawer?.renderer?.SetAllGraphicsDirty();Find.ColonistBar?.MarkColonistsDirty();}
        public static string Description(Pawn pawn)
        {
            var r=JinchurikiHost.Record(pawn);if(r==null)return "";var b=r.reservoir.bond;
            return NinjaLocalization.T("NBB_Status",b.sealedTicks/(float)BeastBondState.Day,b.trust,b.conversations,
                NinjaLocalization.T(b.Stage==2?"NBB_BondName":b.Stage==1?"NBB_RecognitionName":"NBB_Untrusted"))+
                (b.Stage<2?"\n"+NinjaLocalization.T(b.Stage==0?"NBB_NextRecognition":"NBB_NextBond"):"")+
                (b.recharging?"\n"+NinjaLocalization.T("NBB_Recharging"):"")+
                (b.mode!=BeastChakraMode.Off?"\n"+NinjaLocalization.T("NBB_ModeStats",b.Physical,b.Ninjutsu,b.Speed,b.DrainPerSecond):"");
        }
        public static IEnumerable<Gizmo> Commands(Pawn pawn)
        {
            var r=JinchurikiHost.Record(pawn);if(r==null||pawn.Faction!=Faction.OfPlayer)yield break;
            if(pawn.Dead||pawn.InMentalState||r.reservoir.rampaging)yield break;
            var b=r.reservoir.bond;
            Texture2D icon=TexButton.Info;
            string description=Description(pawn);
            Command_Action Make(string key,Action action)=>new Command_Action{defaultLabel=NinjaLocalization.T(key),
                defaultDesc=description,icon=icon,action=action};
            yield return new Command_Toggle { defaultLabel=NinjaLocalization.T("NE214_AutoTalk"),
                defaultDesc=NinjaLocalization.T("NE214_AutoTalkHelp"),icon=icon,isActive=()=>b.autoTalk214,
                toggleAction=()=>b.autoTalk214=!b.autoTalk214 };
            var talk=Make("NBB_Talk",()=>BeginTalk(pawn));
            if(!CanTalk(pawn))talk.Disable(NinjaLocalization.T("NBB_TalkUnavailable"));yield return talk;
            var early=Make(r.tails==9?"NBB_KuramaMode":"NBB_ChakraMode",()=>Start(pawn,BeastChakraMode.Chakra));
            if(b.mode==BeastChakraMode.Chakra)early.defaultLabel="✓ "+early.defaultLabel;
            float sharedEnergy=JinchurikiChakraPool.Spendable(pawn);
            if(b.Transitioning||!JinchurikiHost.Ready(pawn)||JinchurikiHost.Suppressed(pawn)||!b.CanStart(BeastChakraMode.Chakra,sharedEnergy))early.Disable(NinjaLocalization.T("NBB_EarlyLocked"));yield return early;
            var advanced=Make("NBB_BeastMode",()=>Start(pawn,BeastChakraMode.Beast));
            if(b.mode==BeastChakraMode.Beast)advanced.defaultLabel="✓ "+advanced.defaultLabel;
            if(b.Transitioning||!JinchurikiHost.Ready(pawn)||JinchurikiHost.Suppressed(pawn)||!b.CanStart(BeastChakraMode.Beast,sharedEnergy))advanced.Disable(NinjaLocalization.T("NBB_AdvancedLocked"));yield return advanced;
            var transform=Make(b.transformed?"NBB_Return":"NBB_Transform",()=>Transform(pawn));
            if(b.Stage<2||b.mode!=BeastChakraMode.Beast||b.Transitioning||!JinchurikiHost.Ready(pawn)||JinchurikiHost.Suppressed(pawn))
                transform.Disable(NinjaLocalization.T(b.Transitioning?"NBB_Transforming":"NBB_RequireBeast"));
            yield return transform;
            if(b.transformed)
                yield return Make("NBB_Melee",()=>Find.Targeter.BeginTargeting(new TargetingParameters{
                    canTargetPawns=true,canTargetBuildings=true,canTargetLocations=false,canTargetSelf=false,
                    validator=t=>t.Thing!=null&&t.Thing!=pawn&&t.Thing.Spawned&&t.Thing.Map==pawn.Map},
                    t=>pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.AttackMelee,t),JobTag.Misc)));
            if(b.mode!=BeastChakraMode.Off||b.Transitioning)yield return Make("NBB_Stop",()=>Stop(pawn));
            yield return Make("NBB_Progress",()=>Find.WindowStack.Add(new Dialog_MessageBox(Description(pawn))));
        }
        internal static void Sweep(Pawn pawn,Thing target)
        {
            if(!IsTransformed(pawn)||target?.Spawned!=true||target.Map!=pawn.Map)return;
            const float radius = 6f;
            IntVec3 center = target.Position;
            foreach (Pawn victim in BeastSignatureEffects.Enemies(pawn, center, radius))
                if (victim != target && GenSight.LineOfSight(center, victim.Position, pawn.Map, true))
                    BeastSignatureEffects.Damage(pawn, victim, DamageDefOf.Blunt, 150f * NinjutsuBalance.S.damage, .5f);
            WindFlowVisual.PressureBall(target.DrawPos,Vector3.forward,pawn.Map,radius);
        }
    }
    public sealed class JobDriver_BeastCommunication : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOn(()=>!BeastBondGameplay.CanTalk(pawn));
            Toil wait=Toils_General.Wait(BeastBondState.TalkTicks);
            wait.initAction=()=>pawn.pather?.StopDead();
            wait.WithProgressBar(TargetIndex.A,()=>1f-ticksLeftThisToil/(float)BeastBondState.TalkTicks,true);
            yield return wait;
            Toil finish=new Toil{defaultCompleteMode=ToilCompleteMode.Instant};
            finish.initAction=()=>
            {
                var r=JinchurikiHost.Record(pawn);
                if(r?.reservoir.bond.CompleteTalk(Find.TickManager.TicksGame)==true)
                    Messages.Message(NinjaLocalization.T("NBB_TalkDone",r.beast.LabelShort,r.reservoir.bond.trust),pawn,MessageTypeDefOf.PositiveEvent,false);
            };
            yield return finish;
        }
    }
    [HarmonyPatch(typeof(StatExtension),nameof(StatExtension.GetStatValue))]
    internal static class BeastBondStatPatch
    {
        private static void Postfix(Thing thing,StatDef stat,ref float __result)
        {
            if(!(thing is Pawn pawn))return;
            if(stat!=StatDefOf.MoveSpeed&&stat!=StatDefOf.IncomingDamageFactor&&stat!=StatDefOf.MeleeDamageFactor)return;
            var reservoir=JinchurikiHost.Record(pawn)?.reservoir;if(reservoir==null)return;
            var state=reservoir.bond;
            int tails=reservoir.RampageTails;
            if(stat==StatDefOf.MoveSpeed)__result*=tails>0?JinchurikiRampage.Speed(tails):state.Speed;
            if(stat==StatDefOf.IncomingDamageFactor)__result*=tails>0?JinchurikiRampage.Incoming(tails):state.Incoming;
            if(stat==StatDefOf.MeleeDamageFactor&&TaijutsuUtility.Get(pawn)==null)
                __result*=tails>0?JinchurikiRampage.Physical(tails):state.Physical;
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.TryGetAttackVerb),new[]{typeof(Thing),typeof(bool),typeof(bool)})]
    internal static class BeastBondAttackVerbPatch
    {
        private static bool Prefix(Pawn __instance,Thing target,ref Verb __result)
        {
            if(!BeastBondGameplay.IsTransformed(__instance))return true;
            __result=__instance.meleeVerbs?.TryGetMeleeVerb(target);return false;
        }
    }
}
