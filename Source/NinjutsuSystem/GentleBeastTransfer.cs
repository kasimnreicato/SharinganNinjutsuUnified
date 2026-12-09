using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public enum BeastTransferPhase { Preparing, Channeling, Releasing, Succeeded, Failed, Cancelled }
    public static class BeastTransferRules
    {
        public const string Recipe="NS_GentleBeastTransfer",OperatorJob="NS_BeastTransferChannel",PatientJob="NS_BeastTransferPatient";
        public const string Weakness="NS_BeastTransferWeakness",Shock="NS_BeastTransferShock",ShockMemory="NS_BeastTransferTrauma";
        public const int ChannelTicks=18000,SetupTicks=6000,WeaknessTicks=300000,ShockTicks=60000;
        public const float MentalRampageChance=.05f;
        public static float Success(int intellect,int control)=>Mathf.Clamp(.35f+Mathf.Clamp(intellect,0,20)*.013f+Mathf.Clamp(control,0,20)*.019f,.35f,.99f);
        public static float Cost(int tails)=>1000+(BeastHostProfiles.Get(tails)?.Capacity??0)*.4f;
        public static bool Dangerous(BeastTransferPhase phase)=>phase==BeastTransferPhase.Channeling||phase==BeastTransferPhase.Releasing;
        public static bool Finished(BeastTransferPhase phase)=>phase>=BeastTransferPhase.Succeeded;
        public static float Due(float total,int elapsed)=>total*(.1f+.9f*Mathf.Clamp01(elapsed/(float)ChannelTicks));
    }
    public static class GentleBeastTransfer
    {
        internal static MapComponent_BeastTransfer Component(Map map)=>(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_BeastTransfer>(map));
        public static bool Living(Pawn p)=>p?.Spawned==true&&!p.Dead&&p.RaceProps.Humanlike&&!CloneTacticsPolicy.IsClone(p)&&
            (p.Faction==Faction.OfPlayer||p.HostFaction==Faction.OfPlayer);
        public static bool KnowsSeal(Pawn p)=>p?.abilities?.AllAbilitiesForReading.Any(a=>a.def.defName==SealingRules.Eight)==true;
        public static int Intellect(Pawn p)=>NinjaAttributes.Knowledge(p);
        public static float Chance(Pawn p)=>BeastTransferRules.Success(Intellect(p),NinjaAttributes.NinjutsuLevel(p));
        public static float PersonalChakra(Pawn p)=>!Puppets227.IsSixPaths(p)&&EdoTenseiUtility.InfiniteChakra(p)?float.MaxValue/100:ChakraUtility.PaymentComp(p)?.chakra??0;
        public static bool Spend(Pawn p,float amount)
        {
            if(float.IsNaN(amount)||float.IsInfinity(amount)||amount<0||PersonalChakra(p)+.001f<amount)return false;
            if(!Puppets227.IsSixPaths(p)&&EdoTenseiUtility.InfiniteChakra(p))return true;
            return ChakraUtility.PaymentComp(p)?.Spend(amount)+.001f>=amount;
        }
        public static bool Busy(Pawn p)=>Component(p?.Map)?.For(p)!=null;
        public static IEnumerable<Pawn> Donors(Map map)=>map.mapPawns.AllPawnsSpawned.Where(p=>Living(p)&&Bindings(p).Any()&&!Busy(p));
        public static IEnumerable<Pawn> Vessels(Map map,Pawn donor)=>map.mapPawns.AllPawnsSpawned.Where(p=>p!=donor&&Living(p)&&!p.InMentalState&&!Busy(p));
        internal static IEnumerable<TailedBeastRecord> Bindings(Pawn donor)=>UniqueTailedBeastSealProvider.ExtractableBindings(donor);
        internal static TailedBeastRecord PreferredBinding(Pawn donor)
        {
            var selected=TailedBeasts.Registry?.ForHost(donor);
            return Bindings(donor).OrderBy(r=>r!=selected).ThenBy(r=>r.tails).FirstOrDefault();
        }
        internal static TailedBeastRecord FindBinding(Pawn donor,Pawn expected)
        {
            var record=TailedBeasts.Registry?.RegisteredBinding(donor,expected);
            return JinchurikiHost.IsSealed(donor,record)?record:null;
        }
        public static IEnumerable<Pawn> Sealers(Map map,Pawn donor,Pawn vessel)=>map.mapPawns.AllPawnsSpawned.Where(p=>p!=donor&&p!=vessel&&Living(p)&&p.Faction==Faction.OfPlayer&&!p.IsPrisoner&&
            !p.Downed&&!p.InMentalState&&KnowsSeal(p)&&!Busy(p));
        internal static bool RitualBed(Pawn donor,Building_Bed bed)=>donor?.Spawned==true&&bed?.Spawned==true&&donor.Map==bed.Map&&bed.Medical&&
            bed.ForPrisoners==donor.IsPrisonerOfColony&&bed.ForSlaves==donor.IsSlaveOfColony&&!bed.IsBurning()&&
            RestUtility.CanUseBedEver(donor,bed.def)&&!bed.CompAssignableToPawn.IdeoligionForbids(donor);
        public static IEnumerable<Building_Bed> Beds(Map map,Pawn donor)=>map.listerBuildings.allBuildingsColonist.OfType<Building_Bed>().Where(b=>
            RitualBed(donor,b)&&
            Enumerable.Range(0,b.SleepingSlotsCount).All(i=>b.GetCurOccupant(i)==null||b.GetCurOccupant(i)==donor));
        internal static bool ReadyActor(Pawn p)=>Living(p)&&!p.InMentalState&&p.stances?.stunner?.Stunned!=true;
        internal static bool VesselCell(Pawn donor,Pawn vessel,Building_Bed bed,out IntVec3 cell)
        {
            cell=IntVec3.Invalid;
            if(vessel.Downed)
            {if(vessel.InBed()&&vessel.Position.InHorDistOf(bed.Position,3))cell=vessel.Position;return cell.IsValid;}
            foreach(IntVec3 at in GenAdj.CellsAdjacent8Way(bed).OrderBy(c=>(c-vessel.Position).LengthHorizontalSquared))
                if(at.InBounds(bed.Map)&&at.Standable(bed.Map)&&at.GetFirstPawn(bed.Map)!=donor&&
                    (at.GetFirstPawn(bed.Map)==null||at.GetFirstPawn(bed.Map)==vessel)&&vessel.CanReserveAndReach(at,PathEndMode.OnCell,Danger.Some))
                {cell=at;return true;}
            return false;
        }
        internal static bool OperatorCell(Pawn sealer,Building_Bed bed,IntVec3 vesselCell,out IntVec3 cell)
        {
            cell=IntVec3.Invalid;if(sealer?.Spawned!=true||bed?.Spawned!=true||sealer.Map!=bed.Map)return false;
            foreach(var at in GenAdj.CellsAdjacent8Way(bed).OrderBy(c=>(c-sealer.Position).LengthHorizontalSquared))
                if(at!=vesselCell&&at.InBounds(bed.Map)&&at.Standable(bed.Map)&&
                    (at.GetFirstPawn(bed.Map)==null||at.GetFirstPawn(bed.Map)==sealer)&&sealer.CanReserveAndReach(at,PathEndMode.OnCell,Danger.Some))
                {cell=at;return true;}
            return false;
        }
        internal static bool CanOrder(Pawn p)=>p?.jobs!=null&&p.jobs.IsCurrentJobPlayerInterruptible()&&p.CurJob?.def.forceCompleteBeforeNextJob!=true;
        public static string Validate(Pawn donor,Pawn vessel,Pawn sealer,Building_Bed bed) =>
            ValidateSelected(donor,vessel,sealer,bed,TailedBeasts.Registry?.ForHost(donor)?.beast);
        internal static string ValidateSelected(Pawn donor,Pawn vessel,Pawn sealer,Building_Bed bed,Pawn expected)
        {
            var binding=FindBinding(donor,expected);
            if(!Living(donor)||binding==null)return NinjaLocalization.T("NBT_DonorInvalid");
            if(!Living(vessel)||vessel==donor||vessel.Map!=donor.Map)return NinjaLocalization.T("NBT_VesselInvalid");
            if(!ReadyActor(sealer)||sealer.Downed||sealer==donor||sealer==vessel||sealer.Map!=donor.Map||!KnowsSeal(sealer)||sealer.IsPrisoner||
                SealingArts.Blocked(sealer,SealingRules.Eight,out _))return NinjaLocalization.T("NBT_SealerInvalid");
            if(!ReadyActor(donor)||!ReadyActor(vessel))return NinjaLocalization.T("NBT_ParticipantsUnfit");
            foreach(var p in new[]{donor,vessel,sealer})if(!p.Downed&&!CanOrder(p))return NinjaLocalization.T("NBT_Uninterruptible",p.LabelShort);
            if(Busy(donor)||Busy(vessel)||Busy(sealer))return NinjaLocalization.T("NBT_Busy");
            if(bed?.Spawned!=true||bed.Map!=donor.Map||!Beds(donor.Map,donor).Contains(bed))return NinjaLocalization.T("NBT_BedInvalid");
            if(donor.Downed&&donor.CurrentBed()!=bed)return NinjaLocalization.T("NBT_MoveDonor");
            if(!donor.Downed&&!donor.CanReserveAndReach(bed,PathEndMode.OnCell,Danger.Some,bed.SleepingSlotsCount))return NinjaLocalization.T("NBT_Unreachable");
            if(!VesselCell(donor,vessel,bed,out var vesselAt)||!OperatorCell(sealer,bed,vesselAt,out _))return NinjaLocalization.T("NBT_Unreachable");
            float cost=BeastTransferRules.Cost(binding.tails)*Mathf.Max(0,NinjutsuBalance.S.chakraCost);
            if(PersonalChakra(sealer)+.001f<cost)return NinjaLocalization.T("NBT_NotEnoughChakra",cost.ToString("F0"));
            return null;
        }
        public static bool Transfer(Pawn donor,Pawn vessel,Pawn expected)
        {
            return Living(donor)&&Living(vessel)&&donor.Map==vessel.Map&&
                TailedBeasts.Registry?.TransferRegistered(donor,vessel,FindBinding(donor,expected))==true;
        }
        internal static void SuccessfulAftermath(Pawn donor,Pawn vessel)
        {Status(donor,BeastTransferRules.Weakness);ClearSuccessfulShock(vessel);}
        internal static void ClearSuccessfulShock(Pawn vessel)
        {
            if(vessel?.health?.hediffSet==null)return;
            foreach(var h in vessel.health.hediffSet.hediffs.Where(h=>h.def?.defName==BeastTransferRules.Shock).ToList())vessel.health.RemoveHediff(h);
            var thought=DefDatabase<ThoughtDef>.GetNamedSilentFail(BeastTransferRules.ShockMemory);
            if(thought!=null)vessel.needs?.mood?.thoughts?.memories?.RemoveMemoriesOfDef(thought);
        }
        internal static void Aftermath(Pawn donor,Pawn vessel,bool mentalRoll)
        {
            Status(donor,BeastTransferRules.Weakness);Status(vessel,BeastTransferRules.Shock);
            if(vessel?.Dead==false)
            {
                ThoughtDef memory=DefDatabase<ThoughtDef>.GetNamedSilentFail(BeastTransferRules.ShockMemory);
                if(memory!=null)vessel.needs?.mood?.thoughts?.memories?.TryGainMemory(memory);
                if(mentalRoll)vessel.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.Berserk,forced:true,forceWake:true);
            }
        }
        private static void Status(Pawn pawn,string id)
        {
            if(pawn==null||pawn.Dead)return;var def=DefDatabase<HediffDef>.GetNamedSilentFail(id);if(def==null)return;
            var old=pawn.health.hediffSet.GetFirstHediffOfDef(def);if(old!=null)pawn.health.RemoveHediff(old);
            pawn.health.AddHediff(def); // Temporary penalties only: no injury, organ damage or execution.
        }
    }
    public sealed class BeastTransferSession : IExposable
    {
        public int id,created,elapsed,nextReleaseTry;public float cost,spent,chance;
        public Pawn donor,vessel,sealer,beast;public Building_Bed bed;public IntVec3 vesselCell;public IntVec3 sealerCell=IntVec3.Invalid;
        public string problem;
        public BeastTransferPhase phase;
        public bool Active=>!BeastTransferRules.Finished(phase);
        public bool Contains(Pawn p)=>p!=null&&(p==donor||p==vessel||p==sealer);
        public bool PatientReady(Pawn p)=>p==donor?p.InBed()&&p.CurrentBed()==bed:
            p.Position==vesselCell&&(p.Downed?p.InBed():p.CurJobDef?.defName==BeastTransferRules.PatientJob);
        public void ExposeData()
        {
            Scribe_Values.Look(ref id,"id");Scribe_Values.Look(ref created,"created");Scribe_Values.Look(ref elapsed,"elapsed");
            Scribe_Values.Look(ref nextReleaseTry,"nextReleaseTry");
            Scribe_Values.Look(ref cost,"cost");Scribe_Values.Look(ref spent,"spent");Scribe_Values.Look(ref chance,"chance");
            Scribe_References.Look(ref donor,"donor");Scribe_References.Look(ref vessel,"vessel");Scribe_References.Look(ref sealer,"sealer");
            Scribe_References.Look(ref beast,"beast");Scribe_References.Look(ref bed,"bed");Scribe_Values.Look(ref vesselCell,"vesselCell");
            Scribe_Values.Look(ref sealerCell,"sealerCell",IntVec3.Invalid);Scribe_Values.Look(ref problem,"problem");
            Scribe_Values.Look(ref phase,"phase",BeastTransferPhase.Preparing);
        }
    }
}
