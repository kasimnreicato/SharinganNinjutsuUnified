using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    // The original pawn is deep-saved once inside a non-traded inventory item.
    // It is not a second generated pawn, a corpse or a ticking world pawn.
    public sealed class BountyCustody:ThingWithComps,IThingHolder,ISuspendableThingHolder
    {
        private ThingOwner<Pawn> contents;
        public bool IsContentsSuspended=>true;
        public Pawn Captive=>contents.Count>0?contents[0]:null;
        public BountyCustody(){contents=new ThingOwner<Pawn>(this,false,LookMode.Deep);}
        public ThingOwner GetDirectlyHeldThings()=>contents;
        public void GetChildHolders(List<IThingHolder> children)=>ThingOwnerUtility.AppendThingHoldersFromThings(children,contents);
        public bool Store(Pawn p)=>p!=null&&!p.Dead&&!p.Spawned&&p.holdingOwner==null&&Captive==null&&contents.TryAdd(p,false);
        public Pawn Detach(){var p=Captive;if(p!=null)contents.Remove(p);return p;}
        public override string LabelNoCount=>Captive==null?base.LabelNoCount:base.LabelNoCount+" ["+Captive.LabelShortCap+"]";
        public override string GetInspectString()=>base.GetInspectString()+"\n"+(Captive==null?"NBC_EmptyCustody".Translate():"NBC_CustodyHelp".Translate(Captive.LabelShortCap));
        public override void ExposeData()
        {
            base.ExposeData();Scribe_Deep.Look(ref contents,"escortedCaptive",this);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)contents=contents??new ThingOwner<Pawn>(this,false,LookMode.Deep);
        }
        public bool Release(Pawn by)
        {
            var p=Captive;var map=by?.Map;
            if(p==null||map==null||MapHeld!=map)return false;
            var cell=GenRadial.RadialCellsAround(by.Position,4f,true).Where(c=>c.InBounds(map)&&c.Standable(map)&&!c.Fogged(map)&&c.GetFirstPawn(map)==null)
                .DefaultIfEmpty(IntVec3.Invalid).First();
            if(!cell.IsValid)return false;
            contents.Remove(p);
            // Old packages may not have retained guest status. Set it before
            // SpawnSetup registers the pawn in the colony's prisoner lists.
            try{if(p.guest!=null&&!p.IsPrisonerOfColony)p.guest.SetGuestStatus(Faction.OfPlayer,GuestStatus.Prisoner);GenSpawn.Spawn(p,cell,map,WipeMode.VanishOrMoveAside);}
            catch{if(p.Spawned)p.DeSpawn();contents.TryAdd(p,false);return false;}
            Destroy(DestroyMode.Vanish);return true;
        }
        public bool PlaceInPrison(Pawn by)
        {
            var captive=Captive;
            if(captive==null||by?.Spawned!=true||!by.IsColonistPlayerControlled||by.Dead||by.Downed||by.InMentalState||by.Faction!=Faction.OfPlayer||MapHeld!=by.Map)return false;
            var bed=RestUtility.FindBedFor(captive,by,checkSocialProperness:false,ignoreOtherReservations:false,guestStatus:GuestStatus.Prisoner);
            if(bed==null||!by.CanReserveAndReach(bed,PathEndMode.Touch,Danger.Deadly))
            {Messages.Message("NBC_NoPrisonBed".Translate(),MessageTypeDefOf.RejectInput,false);return false;}
            if(!Release(by))return false;
            captive.guest?.SetGuestStatus(Faction.OfPlayer,GuestStatus.Prisoner);
            var job=JobMaker.MakeJob(JobDefOf.TakeWoundedPrisonerToBed,captive,bed);job.count=1;
            by.jobs.TryTakeOrderedJob(job);
            return true;
        }
        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach(var x in base.GetFloatMenuOptions(selPawn))yield return x;
            if(Captive!=null&&selPawn?.Faction==Faction.OfPlayer)
            {
                yield return new FloatMenuOption("NBC_PlaceCustody".Translate(Captive.LabelShortCap),()=>PlaceInPrison(selPawn));
                yield return new FloatMenuOption("NBC_ReleaseCustody".Translate(),()=>Release(selPawn));
            }
        }
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {
            var map=MapHeld;var cell=PositionHeld;var p=Detach();
            // Destroying or losing the inventory marker never deletes a pawn.
            if(p!=null)
            {
                if(map!=null&&cell.InBounds(map))GenPlace.TryPlaceThing(p,cell,map,ThingPlaceMode.Near);
                if(!p.Spawned)Find.WorldPawns.PassToWorld(p,PawnDiscardDecideMode.KeepForever);
            }
            base.Destroy(mode);
        }
    }
    public static class BountyCapture
    {
        public static BountyCustody Holder(Pawn p)=>p?.ParentHolder as BountyCustody;
        public static bool InCustody(Pawn p)=>p!=null&&!p.Dead&&Holder(p)?.Captive==p;
        public static bool CanCapture(Pawn actor,Pawn target)=>actor?.Spawned==true&&actor.Faction==Faction.OfPlayer&&
            !actor.Dead&&!actor.Downed&&actor.IsColonistPlayerControlled&&!actor.InMentalState&&actor.inventory!=null&&target?.Spawned==true&&target.Map==actor.Map&&
            target.Downed&&!target.Dead&&target.RaceProps.Humanlike&&target.Faction!=Faction.OfPlayer&&!target.IsPrisonerOfColony;
        public static bool AtBoard(Pawn p,Map map)=>p!=null&&!p.Dead&&
            (p.IsPrisonerOfColony&&p.Spawned&&p.Map==map||InCustody(p)&&Holder(p).MapHeld==map);
        public static bool Capture(Pawn actor,Pawn target)
        {
            if(!CanCapture(actor,target))return false;
            var def=DefDatabase<ThingDef>.GetNamedSilentFail("NS_BountyCustody");if(def==null)return false;
            var item=(BountyCustody)ThingMaker.MakeThing(def);
            if(!actor.inventory.innerContainer.TryAdd(item,false)){item.Destroy();return false;}
            Map map=target.Map;IntVec3 pos=target.Position;
            try
            {
                target.guest.CapturedBy(Faction.OfPlayer,actor);
                target.DeSpawn();
                if(!item.Store(target))throw new InvalidOperationException("Captive holder transfer failed.");
            }
            catch(Exception e)
            {
                if(!target.Spawned&&!InCustody(target))GenSpawn.Spawn(target,pos,map,WipeMode.VanishOrMoveAside);
                item.Destroy();Log.Warning("[NinjutsuSystem] Captive preserved: "+e.Message);return false;
            }
            foreach(var c in GameComponent_NinjaBounties.Current?.contracts.Where(c=>c.Open&&c.targets.Contains(target))??Enumerable.Empty<BountyContract>())
                GameComponent_NinjaBounties.Current.Check(c);
            return true;
        }
        public static void HandOver(Pawn p,Faction issuer)
        {
            var holder=Holder(p);
            holder?.Detach();
            if(p.ParentHolder is Pawn_CarryTracker carry)carry.innerContainer.Remove(p);
            if(p.Spawned)p.DeSpawn();
            p.guest?.SetGuestStatus(null);p.SetFaction(issuer??Faction.OfAncients);
            Find.WorldPawns.PassToWorld(p,PawnDiscardDecideMode.KeepForever);
            if(holder!=null&&!holder.Destroyed)holder.Destroy(DestroyMode.Vanish);
        }
    }
    public sealed class JobDriver_BountyCapture:JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            AddEndCondition(()=>BountyCapture.CanCapture(pawn,job.targetA.Pawn)?JobCondition.Ongoing:JobCondition.Incompletable);
            yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
            var bind=Toils_General.Wait(60,TargetIndex.A);bind.WithProgressBarToilDelay(TargetIndex.A);yield return bind;
            yield return Toils_General.Do(()=>{EndJobWith(BountyCapture.Capture(pawn,job.targetA.Pawn)?JobCondition.Succeeded:JobCondition.Incompletable);});
        }
    }
    public static class BountyCaptureMenu
    {
        public static FloatMenuOption Option(Pawn actor,Pawn target)
        {
            if(!BountyCapture.CanCapture(actor,target)||!actor.CanReserveAndReach(target,PathEndMode.Touch,Danger.Deadly))return null;
            return new FloatMenuOption("NBC_CaptureCarry".Translate(target.LabelShortCap),()=>
                actor.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_BountyCapture"),target)));
        }

    }
    // Label the native option, preserving its action, validations and every
    // unrelated menu option. In particular never replace JobDefOf.Capture.
    public static class CustodyMenuLabels182
    {
        public static void Rename(FloatMenuOption option,Pawn target)
        {
            if(option==null||target==null)return;
            string original="Capture".Translate(target.LabelCap,target).ToString().StripTags(),replacement="NBC_CaptureToBed182".Translate(target.LabelCap);
            if(option.Label.StartsWith(original,StringComparison.Ordinal))option.Label=replacement+option.Label.Substring(original.Length);
            else {string cannot="CannotCapture".Translate();if(option.Label.StartsWith(cannot,StringComparison.Ordinal))option.Label="NBC_CannotCaptureToBed182".Translate()+option.Label.Substring(cannot.Length);}
        }
    }
    // The provider-based capture menu exists in both supported 1.6 and 1.7.
    [HarmonyPatch(typeof(FloatMenuOptionProvider_CapturePawn),"GetSingleOptionFor",new[]{typeof(Pawn),typeof(FloatMenuContext)})]
    public static class CaptureToBedLabel182
    { public static void Postfix(Pawn clickedPawn,ref FloatMenuOption __result)=>CustodyMenuLabels182.Rename(__result,clickedPawn); }
#if !RIMWORLD_1_7
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetFloatMenuOptions))]
    public static class BountyCapturePawnMenu
    {
        public static void Postfix(Pawn __instance,Pawn selPawn,ref IEnumerable<FloatMenuOption> __result)
        {
            var option=BountyCaptureMenu.Option(selPawn,__instance);
            if(option!=null)__result=(__result??Enumerable.Empty<FloatMenuOption>()).Concat(new[]{option});
        }
    }
#else
    // Native 1.7 providers are isolated by the game's own per-provider guard.
    public sealed class FloatMenuOptionProvider_BountyCapture:FloatMenuOptionProvider
    {
        protected override bool Drafted=>true;
        protected override bool Undrafted=>true;
        protected override bool Multiselect=>true;
        public override IEnumerable<FloatMenuOption> GetOptionsFor(Pawn clickedPawn,FloatMenuContext context)
        {
            var option=context.ValidSelectedPawns.Select(p=>BountyCaptureMenu.Option(p,clickedPawn)).FirstOrDefault(o=>o!=null);
            if(option!=null)yield return option;
        }
    }
#endif
    // Native Capture must remain a native prison-bed job. Portable field
    // custody is only created by the explicitly selected separate menu action.
    public sealed class Command_PlaceCustody174:Command_Action
    {
        public Command_PlaceCustody174(Pawn actor)
        {
            defaultLabel="NBC_PlaceCustodyCommand".Translate();
            defaultDesc="NBC_PlaceCustodyDesc".Translate();
            icon=DefDatabase<ThingDef>.GetNamed("NS_BountyCustody").uiIcon;
            action=()=>{
                var options=new List<FloatMenuOption>();
                foreach(var h in actor.inventory?.innerContainer.OfType<BountyCustody>().Where(h=>h.Captive!=null)??Enumerable.Empty<BountyCustody>())
                {
                    options.Add(new FloatMenuOption("NBC_PlaceCustody".Translate(h.Captive.LabelShortCap),()=>h.PlaceInPrison(actor)));
                    options.Add(new FloatMenuOption("NBC_UnpackNamed182".Translate(h.Captive.LabelShortCap),()=>h.Release(actor)));
                }
                if(options?.Count>0)Find.WindowStack.Add(new FloatMenu(options));
            };
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    public static class BountyCustodyPlacement174
    {
        public static void Postfix(Pawn __instance,ref IEnumerable<Gizmo> __result)
        {
            if(__instance?.Spawned!=true||!__instance.IsColonistPlayerControlled||__instance.Dead||__instance.Downed||__instance.InMentalState||
                __instance.inventory?.innerContainer.OfType<BountyCustody>().Any(h=>h.Captive!=null)!=true)return;
            __result=(__result??Enumerable.Empty<Gizmo>()).Concat(new Gizmo[]{new Command_PlaceCustody174(__instance)});
        }
    }
    [HarmonyPatch]
    public static class BountyCustodyHealth
    {
        public static IEnumerable<MethodBase> TargetMethods()=>typeof(Pawn_HealthTracker).GetMethods()
            .Where(m=>m.Name=="HealthTick"||m.Name=="HealthTickInterval");
        public static bool Prefix(Pawn_HealthTracker __instance)=>!BountyCapture.InCustody(__instance.hediffSet.pawn);
    }
}
