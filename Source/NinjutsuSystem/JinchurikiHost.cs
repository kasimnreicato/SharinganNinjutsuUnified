using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;

namespace NinjutsuSystem
{
    public sealed class Hediff_TailedBeastHost : HediffWithComps
    {
        // World bindings are unique by tail count. The private binding has its own
        // slot, so Naruto can select either Nine-Tails without confusing them.
        internal const int Personal = -1;
        internal int selectedBinding;
        public override HediffStage CurStage => JinchurikiHost.Stage(pawn);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref selectedBinding,"selectedBeastBinding");
        }
    }

    public static class JinchurikiHost
    {
        private static readonly Dictionary<int,HediffStage> stages=new Dictionary<int,HediffStage>();
        internal static int markerMigration;
        public static bool IsSealed(Pawn pawn,TailedBeastRecord record) => pawn?.health?.hediffSet!=null&&
            record!=null&&ReferenceEquals(record.host,pawn)&&record.beast?.health!=null&&!record.beast.Destroyed&&
            !record.beast.Dead&&!record.beast.Spawned&&pawn.health.hediffSet.hediffs.Any(h=>
                h.def?.defName==TailedBeastGameplay.HostStatus&&!h.ShouldRemove);

        // The optional Special Heroes assembly supplies Naruto's privately saved beast.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static TailedBeastRecord PersonalRecord(Pawn pawn) => null;

        private static Hediff_TailedBeastHost Marker(Pawn pawn) =>
            pawn?.health?.hediffSet?.GetFirstHediffOfDef(
                DefDatabase<HediffDef>.GetNamedSilentFail(TailedBeastGameplay.HostStatus)) as Hediff_TailedBeastHost;

        private static IEnumerable<TailedBeastRecord> Bindings(Pawn pawn)
        {
            var personal=PersonalRecord(pawn);
            if(personal!=null)yield return personal;
            var registry=TailedBeasts.Registry;
            if(registry==null)yield break;
            foreach(var record in registry.RecordsForHost(pawn))yield return record;
        }

        public static bool HasAnyBinding(Pawn pawn) => pawn!=null&&Bindings(pawn).Any(IsBoundBeast);

        private static bool IsBoundBeast(TailedBeastRecord record) =>
            record.beast?.health!=null&&!record.beast.Destroyed&&!record.beast.Dead&&!record.beast.Spawned&&
            BeastHostProfiles.Get(record.tails)!=null;

        public static IEnumerable<TailedBeastRecord> Records(Pawn pawn)
        {
            if(Marker(pawn) is not Hediff_TailedBeastHost marker||marker.ShouldRemove||CloneTacticsPolicy.IsClone(pawn))
                yield break;
            foreach(var record in Bindings(pawn))
                if(ReferenceEquals(record.host,pawn)&&IsBoundBeast(record))yield return record;
        }

        public static int CloakStage(Pawn pawn)
        {
            int stage=0;
            foreach(var record in Records(pawn))
            {
                var bond=record.reservoir?.bond;
                if(bond?.partner!=pawn)continue;
                stage=Math.Max(stage,bond.Stage);
                if(stage==2)break;
            }
            return stage;
        }

        private static int Slot(Pawn pawn,TailedBeastRecord record) =>
            ReferenceEquals(PersonalRecord(pawn),record)?Hediff_TailedBeastHost.Personal:record.tails;

        public static TailedBeastRecord Record(Pawn pawn)
        {
            return ActiveRecord(pawn,true);
        }

        // Detachment may already have invalidated the old beast. A raw lookup
        // still identifies which binding owns the pawn's current presentation.
        private static TailedBeastRecord ActiveRecord(Pawn pawn,bool initialize)
        {
            var marker=Marker(pawn);
            if(marker==null||marker.ShouldRemove||CloneTacticsPolicy.IsClone(pawn))return null;
            var personal=PersonalRecord(pawn);
            TailedBeastRecord chosen=null;
            if(marker.selectedBinding!=0)
            {
                chosen=marker.selectedBinding==Hediff_TailedBeastHost.Personal?personal:
                    TailedBeasts.Registry?.Record(marker.selectedBinding);
                if(!ReferenceEquals(chosen?.host,pawn)||initialize&&!IsBoundBeast(chosen))chosen=null;
            }
            chosen??=Records(pawn).FirstOrDefault();
            if(chosen==null||!initialize||Scribe.mode!=LoadSaveMode.Inactive)return chosen;
            marker.selectedBinding=ReferenceEquals(chosen,personal)?Hediff_TailedBeastHost.Personal:chosen.tails;
            BindReservoir(pawn,chosen);
            ClearBondedRampage(pawn,chosen);
            chosen.reservoir.Initialize(chosen.tails);
            return chosen;
        }

        private static void BindReservoir(Pawn pawn,TailedBeastRecord record)
        {
            record.reservoir??=new TailedBeastReservoir();
            record.reservoir.bond??=new BeastBondState();
            record.reservoir.bond.Bind(pawn);
        }

        public static string BindingLabel(Pawn pawn,TailedBeastRecord record)
        {
            if(record==null)return null;
            string label=record.beast?.LabelShort??record.tails.ToString();
            if(PersonalRecord(pawn)==null)return label;
            return NinjaLocalization.T(Slot(pawn,record)==Hediff_TailedBeastHost.Personal?
                "NBH_PersonalBinding":"NBH_WorldBinding",label);
        }

        public static bool CanChangeSelection(Pawn pawn)
        {
            var state=Record(pawn)?.reservoir;
            return pawn?.Spawned==true&&!pawn.Dead&&!pawn.Downed&&!pawn.InMentalState&&
                !GentleBeastTransfer.Busy(pawn)&&pawn.CurJobDef?.defName!="NS_BeastCommunication"&&
                pawn.CurJobDef?.defName!="NS_BeastSignatureBoilRush"&&
                pawn.stances?.curStance is not Stance_Warmup&&
                state!=null&&!state.bond.transformed&&!state.bond.Transitioning&&
                !state.rampaging&&state.queuedBombs==0&&state.rushTarget==null;
        }

        public static bool Select(Pawn pawn,TailedBeastRecord record)
        {
            if(record==null||!Records(pawn).Contains(record))return false;
            var previous=Record(pawn);
            if(previous==record)return true;
            if(!CanChangeSelection(pawn))return false;
            BindReservoir(pawn,record);
            var oldPool=previous.reservoir;
            var newPool=record.reservoir;
            newPool.bond.CarryCloak(oldPool.bond.mode);
            newPool.borrowing=oldPool.borrowing;
            newPool.InheritRagePressure(oldPool);
            oldPool.bond.Stop();
            oldPool.borrowing=false;
            Marker(pawn).selectedBinding=Slot(pawn,record);
            RefreshSelection(pawn);
            return true;
        }

        private static void RefreshSelection(Pawn pawn)
        {
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            Find.ColonistBar?.MarkColonistsDirty();
        }
        public static HediffStage Stage(Pawn pawn)
        {
            var r=Record(pawn);if(r==null)return null;
            if(stages.TryGetValue(r.tails,out var result))return result;
            var p=BeastHostProfiles.Get(r.tails);
            result=new HediffStage { statFactors=new List<StatModifier>(),statOffsets=new List<StatModifier>() };
            result.statFactors.Add(new StatModifier { stat=StatDefOf.MoveSpeed,value=p.Move });
            result.statFactors.Add(new StatModifier { stat=StatDefOf.MeleeDamageFactor,value=p.Melee });
            result.statOffsets.Add(new StatModifier { stat=StatDefOf.ArmorRating_Sharp,value=p.SharpArmor });
            result.statOffsets.Add(new StatModifier { stat=StatDefOf.ArmorRating_Blunt,value=p.BluntArmor });
            if(r.tails==6&&StatDefOf.ToxicResistance!=null)result.statOffsets.Add(new StatModifier { stat=StatDefOf.ToxicResistance,value=.5f });
            if(r.tails==9)result.statOffsets.Add(new StatModifier { stat=StatDefOf.PsychicSensitivity,value=.2f });
            stages[r.tails]=result;return result;
        }
        public static string Description(Pawn pawn)
        {
            var r=Record(pawn);if(r==null)return NinjaLocalization.T("NSTB_NoHost");
            var s=r.reservoir;
            string summary=NinjaLocalization.T("NBH_Summary",BindingLabel(pawn,r),JinchurikiChakraPool.Current(pawn),
                JinchurikiChakraPool.Capacity(pawn),JinchurikiChakraPool.RecoveryPerSecond(pawn),s.rage)+
                "\n"+NinjaLocalization.T("NBH_Profile"+r.tails)+
                (r.tails==8?"\n"+NinjaLocalization.T("NBH_Tails",s.tailCharges):"")+"\n"+NinjaLocalization.T(s.RageEnabled?"NBH_RageHelp":"NBH_RecognizedRageHelp")+"\n\n"+BeastBondGameplay.Description(pawn);
            if(s.rampaging)summary+="\n"+NinjaLocalization.T("NBH_RampageStage",s.RampageTails,r.tails);
            var bindings=Records(pawn).ToList();
            if(bindings.Count>1)summary+="\n\n"+NinjaLocalization.T("NBH_AllBindings",
                string.Join(", ",bindings.Select(beast=>BindingLabel(pawn,beast))));
            return summary;
        }
        public static float Available(Pawn pawn)
        {
            var pool = Record(pawn)?.reservoir;
            return pool != null && pool.borrowing && !pool.rampaging && !Suppressed(pawn)
                ? pool.PairedAvailable : 0f;
        }
        public static float PersonalCost(Pawn pawn,float amount)=>Mathf.Max(0,amount-Mathf.Min(Available(pawn),amount*.5f));
        public static bool TryToggleBorrowing(Pawn pawn)
        {
            var pool = Record(pawn)?.reservoir;
            if (pool == null || pool.bond.CloakStage < 1 || pool.rampaging ||
                pool.bond.mode != BeastChakraMode.Off || pool.bond.Transitioning || Suppressed(pawn)) return false;
            if (!pool.borrowing && pool.PairedAvailable <= 0f) return false;
            pool.borrowing = !pool.borrowing;
            return true;
        }
        public static bool Suppressed(Pawn pawn) => ChakraUtility.IsFullySealed(pawn)||GentleBeastTransfer.Busy(pawn)||SealingArts.Has(pawn,SealingRules.FiveStatus)||
            SealingArts.Has(pawn,SealingRules.EightStatus)||SealingArts.Has(pawn,SealingRules.SoulStatus);
        public static bool CanCover(Pawn pawn,float amount) => amount>=0 && Available(pawn)>0 &&
            Mathf.Max(0,ChakraUtility.Comp(pawn)?.chakra??0)+Available(pawn)+.0001f>=amount;
        public static float SpendAvailable(Pawn pawn,float amount)
        {
            if(amount<=0||float.IsNaN(amount)||float.IsInfinity(amount))return 0;
            var r = Record(pawn);
            if (r == null || !r.reservoir.borrowing || r.reservoir.rampaging || Suppressed(pawn)) return 0f;
            float drawn = r.reservoir.DrawForCast(r.tails, amount, Find.TickManager.TicksGame);
            if (drawn <= 0f) return 0f;
            CheckRage(pawn,r);return drawn;
        }
        public static bool Cover(Pawn pawn,float amount)
        {
            if(!CanCover(pawn,amount))return false;
            float drawn=SpendAvailable(pawn,amount);
            ChakraUtility.Comp(pawn)?.Spend(Mathf.Max(0,amount-drawn));
            SageModeUtility.SpendNaturalEnergyForNinjutsu(pawn,amount);return true;
        }
        public static bool Draw(Pawn pawn,float amount,bool reckless=false)
        {
            var r=Record(pawn);
            if(r==null||Suppressed(pawn)||amount<=0||float.IsNaN(amount)||float.IsInfinity(amount)||
                (!reckless&&r.reservoir.rampaging)||
                (reckless?JinchurikiChakraPool.Spendable(pawn):r.reservoir.PairedAvailable)<amount)return false;
            if (r.reservoir.Draw(r.tails,amount,Find.TickManager.TicksGame,reckless)<amount) return false;
            if(!reckless)CheckRage(pawn,r);return true;
        }
        // Only end a mental state attributed to beast rage. Unrelated breaks stay intact.
        private static void ClearBondedRampage(Pawn pawn,TailedBeastRecord r)
        {
            var s=r.reservoir;if(s.RageEnabled||s.RampageTails>0)return;
            bool wasRampaging=s.rampaging||pawn.health?.hediffSet?.hediffs.Any(h=>h.def?.defName==JinchurikiRampage.HediffName)==true;
            if(!wasRampaging)return;
            if(s.queuedBombs>0)NinjutsuStageAudio.EndCharge(pawn,true);
            s.ClearBondedRampage();
            if(pawn.MentalStateDef==MentalStateDefOf.Berserk)pawn.mindState?.mentalStateHandler?.Reset();
            RemoveStatus(pawn,JinchurikiRampage.HediffName);
        }

        public static int RampageTails(Pawn pawn) => Record(pawn)?.reservoir.RampageTails??0;

        internal static void NotifyRampageDamage(Pawn pawn,float pressure)
        {
            var record=Record(pawn);
            if(record==null||(!record.reservoir.RageEnabled&&!record.reservoir.rampaging))return;
            record.reservoir.AddRage(pressure*NinjaBloodlines.RampageBuildupFactor(pawn),Find.TickManager.TicksGame);
            CheckRage(pawn,record);
        }

        public static bool TryCalmRampage(Pawn pawn)
        {
            var s=Record(pawn)?.reservoir;
            if(s?.rampaging!=true)return false;
            if(s.queuedBombs>0)NinjutsuStageAudio.EndCharge(pawn,true);
            s.EndRampage(Find.TickManager.TicksGame);
            if(pawn.MentalStateDef==MentalStateDefOf.Berserk)
                pawn.mindState.mentalStateHandler.CurState.RecoverFromState();
            RemoveStatus(pawn,JinchurikiRampage.HediffName);
            RefreshSelection(pawn);
            if(pawn.Spawned&&!pawn.Dead)
                Messages.Message(NinjaLocalization.T("NBH_Recovered",pawn.LabelShort),pawn,MessageTypeDefOf.PositiveEvent,false);
            return true;
        }
        private static void CheckRage(Pawn pawn,TailedBeastRecord r)
        {
            if(!pawn.Spawned||pawn.Dead||pawn.Downed||Suppressed(pawn))return;
            if(!r.reservoir.StartRampage(Find.TickManager.TicksGame))return;
            NinjutsuCastState.ForceInterrupt(pawn);pawn.jobs?.StopAll();pawn.pather?.StopDead();
            pawn.mindState?.mentalStateHandler?.Reset();
            pawn.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk,forced:true,forceWake:true);
            AddStatus(pawn,JinchurikiRampage.HediffName);
            RefreshSelection(pawn);
            Messages.Message(NinjaLocalization.T("NBH_Rampage",pawn.LabelShort),pawn,MessageTypeDefOf.ThreatBig,false);
        }
        private static void AddStatus(Pawn pawn,string id)
        {
            var d=DefDatabase<HediffDef>.GetNamedSilentFail(id);
            if(d!=null&&!pawn.health.hediffSet.HasHediff(d))pawn.health.AddHediff(d);
        }
        private static void RemoveStatus(Pawn pawn,string id)
        {
            if(pawn?.health?.hediffSet==null)return;
            foreach(var h in pawn.health.hediffSet.hediffs.Where(h=>h.def.defName==id).ToList())pawn.health.RemoveHediff(h);
        }
        public static void Detach(Pawn pawn,TailedBeastRecord record)
        {
            ResetDetachedBinding(pawn,record,ReferenceEquals(ActiveRecord(pawn,false),record));
        }

        private static void ResetDetachedBinding(Pawn pawn,TailedBeastRecord record,bool wasActive)
        {
            var s=record.reservoir;
            if(wasActive&&s.rampaging&&pawn.health!=null&&pawn.mindState!=null&&pawn.MentalStateDef==MentalStateDefOf.Berserk)
                pawn.mindState.mentalStateHandler.Reset();
            s.bond?.Stop();
            if(s.rampaging)
            {
                if(wasActive&&s.queuedBombs>0)NinjutsuStageAudio.EndCharge(pawn,true);
                s.EndRampage(Find.TickManager?.TicksGame??0);
            }
            else
            {
                s.borrowing=false;s.rage=Mathf.Min(25,s.rage);s.CancelAttack();
            }
            if(wasActive)
            {
                RemoveStatus(pawn,JinchurikiRampage.HediffName);
                RemoveStatus(pawn,"NS_TailedBeastCharge");
            }
        }
        public static void ClearHost(Pawn pawn,TailedBeastRecord record)
        {
            if(pawn==null||record==null||!ReferenceEquals(record.host,pawn))return;
            bool wasActive=ReferenceEquals(ActiveRecord(pawn,false),record);
            // Commit the unlink before removing hediffs: removal callbacks can
            // re-enter, but can never restore this stale host relationship.
            record.host=null;
            ResetDetachedBinding(pawn,record,wasActive);
            if(!HasAnyBinding(pawn))TailedBeastGameplay.RemoveHostStatus(pawn);
            if(wasActive)
            {
                if(Marker(pawn) is Hediff_TailedBeastHost marker)marker.selectedBinding=0;
                RefreshSelection(pawn);
            }
        }
        public static Vector3 BombMuzzle(Pawn pawn,IntVec3 aim,float diameter)
        {
            Vector3 wanted=BeastBombPresentation.ChargeCenter(pawn.DrawPos,pawn.Position,aim,diameter);
            IntVec3 cell=wanted.ToIntVec3();
            return cell.InBounds(pawn.Map)&&GenSight.LineOfSight(pawn.Position,cell,pawn.Map)?wanted:pawn.DrawPos;
        }
        public static float Heal(Pawn pawn,float maximum)
        {
            float healed=0;
            foreach(var injury in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i=>!i.IsPermanent()).OrderByDescending(i=>i.Severity).ToList())
            { float value=Mathf.Min(maximum-healed,injury.Severity);injury.Heal(value);healed+=value;if(healed>=maximum)break; }
            return healed;
        }
        public static bool Ready(Pawn pawn) => pawn?.Spawned==true&&!pawn.Dead&&!pawn.Downed&&pawn.Awake()&&
            pawn.stances?.stunner?.Stunned!=true;
        public static void Tick(Pawn pawn)
        {
            var r=Record(pawn);if(r==null)return;
            var s=r.reservoir;if(pawn.Dead){s.bond.Stop();s.borrowing=false;s.CancelAttack();return;}
            int now=Find.TickManager.TicksGame;
            if(s.rampaging&&pawn.Downed)TryCalmRampage(pawn);
            BeastBondGameplay.TickTransition(pawn,r);
            if(pawn.IsHashIntervalTick(60))
            {
                var personal=PersonalRecord(pawn);
                if(personal!=null)BeastBondGameplay.Progress(personal);
                bool allowRecovery=!s.borrowing&&s.bond.mode==BeastChakraMode.Off&&!s.bond.Transitioning;
                foreach(var other in Records(pawn))
                {
                    if(other==r)continue;
                    BindReservoir(pawn,other);
                    var resting=other.reservoir;
                    resting.borrowing=false;
                    if(resting.bond.mode!=BeastChakraMode.Off||resting.bond.Transitioning)resting.bond.Stop();
                    resting.AdvanceResting(other.tails,60,now,allowRecovery);
                }
                BeastChakraMode prior=s.bond.mode;s.Advance(r.tails,60,now);
                if(prior!=BeastChakraMode.Off&&s.bond.mode==BeastChakraMode.Off)BeastBondGameplay.Exhausted(pawn);
                if(pawn.Spawned)
                {
                    bool lowMood=!pawn.Downed&&pawn.needs?.mood?.CurLevelPercentage<.25f;
                    if(s.AdvanceRampage(r.tails,lowMood,now))
                        Messages.Message(NinjaLocalization.T("NBH_RampageEscalation",pawn.LabelShort,s.RampageTails),pawn,MessageTypeDefOf.ThreatBig,false);
                }
                CheckRage(pawn,r);
                if(r.tails==9)Heal(pawn,2f);
                if(s.rampaging&&pawn.Spawned)
                {
                    if(Ready(pawn)&&pawn.MentalStateDef!=MentalStateDefOf.Berserk)
                    {
                        pawn.mindState?.mentalStateHandler?.Reset();
                        pawn.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk,forced:true,forceWake:true);
                    }
                    AddStatus(pawn,JinchurikiRampage.HediffName);
                }
            }
            if(s.rampaging&&pawn.Spawned&&pawn.IsHashIntervalTick(3))RedSteam(pawn);
            if(!Ready(pawn)||Suppressed(pawn))
            { if(s.queuedBombs>0){NinjutsuStageAudio.EndCharge(pawn,true);s.CancelAttack();s.nextBombTick=now+180;}return; }
            if(s.queuedBombs>0)TickBomb(pawn,r,now);
            else if(s.RampageTails>=4&&now>=s.nextBombTick&&pawn.IsHashIntervalTick(30))
            {
                var p=BeastHostProfiles.Get(r.tails);
                for(int attempt=0;attempt<16;attempt++)
                {
                    float angle=Rand.Range(0f,Mathf.PI*2);
                    float distance=Rand.Range(BeastBombTuning.MinimumDistance(p.BombRadius),BeastBombTuning.Range);
                    IntVec3 cell=(pawn.Position.ToVector3Shifted()+new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*distance).ToIntVec3();
                    if(cell.InBounds(pawn.Map)&&pawn.Position.DistanceTo(cell)>=BeastBombTuning.MinimumDistance(p.BombRadius)&&
                        GenSight.LineOfSight(pawn.Position,cell,pawn.Map))
                    { BeginBomb(pawn,new LocalTargetInfo(cell),true);break; }
                }
            }
            if(s.rushTarget!=null&&(now>s.rushUntil||!s.rushTarget.Spawned||s.rushTarget.Map!=pawn.Map))
            { s.rushTarget=null;RemoveStatus(pawn,"NS_TailedBeastCharge"); }
        }
        private static bool BombTarget(Pawn pawn,LocalTargetInfo target,BeastHostProfile p) =>
            target.IsValid&&target.Cell.InBounds(pawn.Map)&&pawn.Position.DistanceTo(target.Cell)>=BeastBombTuning.MinimumDistance(p.BombRadius)&&
            pawn.Position.InHorDistOf(target.Cell,BeastBombTuning.Range);
        public static bool CanTargetBomb(Pawn pawn,LocalTargetInfo target)
        { var r=Record(pawn);return r!=null&&Ready(pawn)&&BombTarget(pawn,target,BeastHostProfiles.Get(r.tails)); }
        public static bool BeginBomb(Pawn pawn,LocalTargetInfo target,bool reckless=false)
        { return BeginBombShots(pawn,target,BeastHostProfiles.Get(Record(pawn)?.tails??0)?.Volley??1,reckless); }
        public static bool BeginBombShots(Pawn pawn,LocalTargetInfo target,int shots,bool reckless=false)
        {
            var r=Record(pawn);if(r==null||!Ready(pawn)||WoodAdvanced.Suppressed(pawn))return false;
            var s=r.reservoir;var p=BeastHostProfiles.Get(r.tails);int now=Find.TickManager.TicksGame;
            if(reckless?s.RampageTails<4:!BeastBondGameplay.CanBomb(pawn))return false;
            if(s.queuedBombs>0||now<s.nextBombTick||(!reckless&&(s.rampaging||pawn.InMentalState))||
                !BombTarget(pawn,target,p)||!Draw(pawn,p.BombCost,reckless))return false;
            if(!reckless&&s.rampaging)return false;
            s.bombMap=pawn.Map;s.bombCell=target.Cell;s.bombTarget=target.Thing;
            s.queuedBombs=BeastBombTuning.Shots(reckless?s.RampageTails:r.tails,shots);s.bombVolley=s.queuedBombs>1;s.chargeStart=now;s.chargeTotal=BeastBombTuning.ChargeTicks(p.ChargeTicks,s.bond.transformed);s.chargeUntil=now+s.chargeTotal;NinjutsuStageAudio.BeginCharge(pawn,s.bombVolley?"NBH_BombVolley":"NBH_Bomb");return true;
        }
        private static void TickBomb(Pawn pawn,TailedBeastRecord r,int now)
        {
            var s=r.reservoir;var p=BeastHostProfiles.Get(r.tails);
            if(s.bombMap!=pawn.Map||(s.rampaging?s.RampageTails<4:pawn.InMentalState))
            { NinjutsuStageAudio.EndCharge(pawn,true);s.CancelAttack();s.nextBombTick=now+180;return; }
            // Old saves may contain an in-flight one-second charge. Preserve its
            // already paid chakra, but initialize the new visible charge phase.
            if(s.chargeTotal<=0)
            { s.chargeStart=now;s.chargeTotal=BeastBombTuning.ChargeTicks(p.ChargeTicks,s.bond.transformed);s.chargeUntil=now+s.chargeTotal; }
            NinjutsuStageAudio.Progress(pawn,1f-(s.chargeUntil-now)/(float)Math.Max(1,s.chargeTotal));
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_BeastBombVisuals>(pawn.Map))?.TrackCharge(pawn,r);
            if(now<s.chargeUntil)return;
            LocalTargetInfo aim=s.bombTarget?.Spawned==true&&s.bombTarget.Map==pawn.Map?
                new LocalTargetInfo(s.bombTarget):new LocalTargetInfo(s.bombCell);
            if(!BombTarget(pawn,aim,p)) { NinjutsuStageAudio.EndCharge(pawn,true);s.CancelAttack();s.nextBombTick=now+180;return; }
            var defShot=DefDatabase<ThingDef>.GetNamed(BeastBombDefNames.For(r.tails, s.bombVolley));
            var shot=(Projectile_TailedBeastBomb)GenSpawn.Spawn(defShot,pawn.Position,pawn.Map);
            if(s.rampaging)shot.SetRampageDamage(s.RampageTails);
            Vector3 muzzle=BombMuzzle(pawn,aim.Cell,BeastBombTuning.Diameter(p.BombDiameter,s.bombVolley));
            shot.Launch(pawn,muzzle,aim,aim,ProjectileHitFlags.All,!s.rampaging);
            if(!NinjutsuStageAudio.LegacyRelease(pawn,s.bombVolley?"NBH_BombVolley":"NBH_Bomb"))DefDatabase<SoundDef>.GetNamedSilentFail("SC_ShinraTenseiSound")?.PlayOneShot(new TargetInfo(pawn.Position,pawn.Map));
            if(--s.queuedBombs>0&&Draw(pawn,p.BombCost,s.rampaging))
            { if(s.queuedBombs>0){s.chargeStart=now;s.chargeTotal=BeastBombTuning.ChargeTicks(p.ChargeTicks,s.bond.transformed,true);s.chargeUntil=now+s.chargeTotal;NinjutsuStageAudio.BeginCharge(pawn,"NBH_BombVolley");} }
            else { NinjutsuStageAudio.EndCharge(pawn,true);s.CancelAttack();s.nextBombTick=now+180; }
        }
        private static void RedSteam(Pawn pawn)
        {
            var def=DefDatabase<FleckDef>.GetNamedSilentFail("NS_BeastRageSteam");if(def==null)return;
            for(int i=0;i<6;i++)
            {
                Vector3 offset=new Vector3(Rand.Range(-.5f,.5f),0,Rand.Range(-.6f,.6f));
                var puff=FleckMaker.GetDataStatic(pawn.DrawPos+offset,pawn.Map,def,Rand.Range(.65f,1.15f));
                puff.velocityAngle=Rand.Range(0,360);puff.velocitySpeed=Rand.Range(.4f,1.2f);
                pawn.Map.flecks.CreateFleck(puff);
            }
        }
        public static void Support(Pawn source,Pawn target)
        {
            var r=Record(source);var chakra=ChakraUtility.Comp(target);
            if(r?.tails!=9||!BeastBondGameplay.CanSupport(source)||!Ready(source)||source.InMentalState||target==source||target?.Spawned!=true||
                target.Map!=source.Map||source.Faction==null||target.Faction!=source.Faction||chakra==null||
                !source.Position.InHorDistOf(target.Position,12f))return;
            float amount=Mathf.Min(150f,Mathf.Min(r.reservoir.PairedAvailable,Mathf.Max(0,chakra.Maximum-chakra.chakra)));
            if(amount<=0||!Draw(source,amount))return;
            chakra.chakra=Mathf.Min(chakra.Maximum,chakra.chakra+amount);
            Heal(target,2f);FleckMaker.Static(target.Position,target.Map,FleckDefOf.PsycastAreaEffect,1.2f);
        }
        public static void ShedTail(Pawn pawn)
        {
            var r=Record(pawn);if(r?.tails!=8||!Ready(pawn)||pawn.InMentalState)return;
            var s=r.reservoir;int now=Find.TickManager.TicksGame;
            if(s.tailCharges<=0||now<s.nextSpecialTick||!pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>().Any(i=>!i.IsPermanent())||
                !Draw(pawn,160))return;
            s.tailCharges--;s.nextTailTick=now+1200;s.nextSpecialTick=now+600;
            Heal(pawn,80);FleckMaker.ThrowDustPuff(pawn.DrawPos,pawn.Map,2f);
        }
        public static void Rush(Pawn pawn,Pawn target)
        {
            var r=Record(pawn);if(r?.tails!=5||!Ready(pawn)||pawn.InMentalState||target?.Spawned!=true||target.Dead||
                target.Map!=pawn.Map||target==pawn||target.Faction==pawn.Faction||!pawn.Position.InHorDistOf(target.Position,30f))return;
            var s=r.reservoir;int now=Find.TickManager.TicksGame;
            if(now<s.nextSpecialTick||!Draw(pawn,60)||s.rampaging)return;
            AddStatus(pawn,"NS_TailedBeastCharge");s.rushTarget=target;s.rushUntil=now+240;s.nextSpecialTick=now+600;
            pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.AttackMelee,target),JobTag.Misc);
        }
        public static void WindShot(Pawn pawn,LocalTargetInfo target)
        {
            var r=Record(pawn);if(r?.tails!=7||!Ready(pawn)||pawn.InMentalState||!target.IsValid||
                !target.Cell.InBounds(pawn.Map)||!pawn.Position.InHorDistOf(target.Cell,32))return;
            var s=r.reservoir;int now=Find.TickManager.TicksGame;
            if(now<s.nextSpecialTick||!Draw(pawn,35)||s.rampaging)return;
            var shot=(Projectile)GenSpawn.Spawn(DefDatabase<ThingDef>.GetNamed("NS_TailedBeastAirBullet"),pawn.Position,pawn.Map);
            shot.Launch(pawn,pawn.DrawPos,target,target,ProjectileHitFlags.All,true);s.nextSpecialTick=now+180;
        }
        public static void Sense(Pawn pawn)
        {
            if(Record(pawn)?.tails!=9||!Ready(pawn)||pawn.InMentalState||BeastBondGameplay.State(pawn)?.mode==BeastChakraMode.Off)return;
            var enemies=pawn.Map.mapPawns.AllPawnsSpawned.Where(p=>p!=pawn&&!p.Dead&&p.Position.InHorDistOf(pawn.Position,32)&&
                (p.HostileTo(pawn)||p.MentalStateDef==MentalStateDefOf.Berserk||p.MentalStateDef==MentalStateDefOf.ManhunterPermanent)).ToList();
            if(enemies.Count==0) { Messages.Message(NinjaLocalization.T("NBH_NoEvil"),pawn,MessageTypeDefOf.NeutralEvent,false);return; }
            NinjutsuStageAudio.Manual(pawn,"NBH_Sense");
            Find.WindowStack.Add(new FloatMenu(enemies.Select(p=>new FloatMenuOption(p.LabelShort+" ("+
                p.Position.DistanceTo(pawn.Position).ToString("0")+")",()=>CameraJumper.TryJumpAndSelect(p))).ToList()));
        }
    }

    public sealed class Projectile_TailedBeastBomb : Projectile_Explosive
    {
        private float rampageDamageFactor=1f;
        public override int DamageAmount => Mathf.RoundToInt(base.DamageAmount*rampageDamageFactor);

        internal void SetRampageDamage(int tails) => rampageDamageFactor=.45f+.11f*(tails-4);

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref rampageDamageFactor,"rampageDamageFactor",1f);
        }

        protected override void DrawAt(Vector3 drawLoc,bool flip=false)
        { BeastBombVisual.DrawOrb(ExactPosition,def.graphicData.drawSize.x,Find.TickManager.TicksGame); }
        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if(Destroyed||Map==null||!this.IsHashIntervalTick(5))return;
            var d=DefDatabase<FleckDef>.GetNamedSilentFail("NS_BeastBombWake");
            if(d!=null)Map.flecks.CreateFleck(FleckMaker.GetDataStatic(ExactPosition,Map,d,1.2f));
        }
        protected override void Explode()
        {
            Map map=Map;IntVec3 center=Position;float radius=def.projectile.explosionRadius;
            base.Explode();
            if(map!=null&&center.InBounds(map))(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_BeastBombVisuals>(map))?.Blast(center,radius);
        }
    }

    [HarmonyPatch(typeof(Verb_MeleeAttackDamage),"ApplyMeleeDamageToTarget",new[]{typeof(LocalTargetInfo)})]
    public static class JinchurikiMeleePatch
    {
        private static bool applying;
        public static void Postfix(Verb_MeleeAttackDamage __instance,LocalTargetInfo target,DamageWorker.DamageResult __result)
        {
            if(applying||__result==null||__result.totalDamageDealt<=0)return;
            Pawn pawn=__instance.CasterPawn;var r=JinchurikiHost.Record(pawn);
            Thing victim=target.Thing;
            if(r==null||!JinchurikiHost.Ready(pawn)||victim?.Spawned!=true||victim.Map!=pawn.Map||
                ShadowCloneNinjutsuSafety.Protects(pawn,victim))return;
            int now=Find.TickManager.TicksGame;var s=r.reservoir;
            BeastBondGameplay.Sweep(pawn,victim);
            try
            {
                applying=true;
                if(r.tails==2&&now>=s.meleeBurstTick)
                { s.meleeBurstTick=now+60;ShadowCloneNinjutsuSafety.Hit(victim,new DamageInfo(DamageDefOf.Flame,8,.2f,-1,pawn)); }
                else if(r.tails==4&&now>=s.meleeBurstTick)
                { s.meleeBurstTick=now+120;ShadowCloneNinjutsuSafety.Hit(victim,new DamageInfo(DamageDefOf.Blunt,35,.5f,-1,pawn)); }
                else if(r.tails==5&&s.rushTarget==victim&&now<=s.rushUntil)
                {
                    s.rushTarget=null;s.rushUntil=0;
                    foreach(var other in GenRadial.RadialDistinctThingsAround(victim.Position,pawn.Map,2.5f,true).ToList())
                        if(other is Pawn p&&p!=pawn&&p.Spawned&&p.Faction!=pawn.Faction&&!ShadowCloneNinjutsuSafety.Protects(pawn,p))
                        { ShadowCloneNinjutsuSafety.Hit(p,new DamageInfo(DamageDefOf.Blunt,50,.5f,-1,pawn));p.stances?.stunner?.StunFor(90,pawn,false); }
                    WindFlowVisual.PressureBall(victim.DrawPos,Vector3.forward,pawn.Map,2.5f);
                }
            }
            finally { applying=false; }
        }
    }
    [HarmonyPatch(typeof(NatureUtility),nameof(NatureUtility.Power))]
    public static class JinchurikiWindNaturePatch
    {
        public static void Postfix(Pawn pawn,ChakraNature nature,ref float __result)
        { if(nature==ChakraNature.Wind&&JinchurikiHost.Record(pawn)?.tails==7)__result*=1.3f; }
    }
}
