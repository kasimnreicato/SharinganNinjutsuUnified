using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using HarmonyLib;

namespace NinjutsuSystem
{
    public sealed class GameComponent_EdoSelection : GameComponent
    {
        private Pawn caster;
        private Corpse identity;
        private Ability ability;
        private EdoPreparationMode mode;
        public GameComponent_EdoSelection(Game game) { }
        internal void Queue(Pawn pawn, Corpse corpse, Ability art)
        { QueueMode(pawn,corpse,art,EdoPreparationMode.Direct); }
        internal void QueueMode(Pawn pawn,Corpse corpse,Ability art,EdoPreparationMode selected)
        {caster=pawn;identity=corpse;ability=art;mode=selected;}
        public override void GameComponentUpdate()
        {
            if (caster == null) return;
            Pawn pawn = caster; Corpse corpse = identity; Ability art = ability;
            caster = null; identity = null; ability = null;
            if (pawn.Map == Find.CurrentMap) EdoTenseiUtility.SelectVesselNow(pawn, corpse, art,mode);
        }
    }

    public sealed class JobDriver_EdoTenseiChannel : JobDriver
    {
        private Corpse Identity => job.targetA.Thing as Corpse;
        private Thing Vessel => job.targetB.Thing;
        public override bool TryMakePreToilReservations(bool errorOnFailed) =>
            pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed) && pawn.Reserve(job.targetB,job,1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            this.FailOnDestroyedOrNull(TargetIndex.B);
            yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
            Toil charge = new Toil();
            charge.defaultCompleteMode = ToilCompleteMode.Delay;
            charge.defaultDuration = EdoTenseiRules.ChannelTicks;
            charge.initAction = () => { pawn.pather.StopDead(); NinjutsuCastFeedback.BeginCustom(pawn,EdoTenseiRules.Ability); };
            charge.tickAction = () =>
            {
                if (!EdoTenseiUtility.ValidPair(pawn,Identity,Vessel,out _) || pawn.Downed || pawn.stances?.stunner?.Stunned == true)
                { EndJobWith(JobCondition.Incompletable); return; }
                pawn.rotationTracker.FaceCell(Vessel.Position);
                float progress=1f-ticksLeftThisToil/(float)EdoTenseiRules.ChannelTicks;
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(pawn.Map)).TrackChannel(pawn,Identity,Vessel,progress);
                NinjutsuCastFeedback.UpdateCustom(pawn,progress);
            };
            charge.WithProgressBarToilDelay(TargetIndex.B);
            charge.AddFinishAction(() => {NinjutsuCastFeedback.EndCustom(pawn,false);if(ticksLeftThisToil>0)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(pawn.Map))?.CancelChannel(pawn);});
            yield return charge;
            Toil finish = new Toil();
            finish.initAction = () =>
            {
                if (!EdoTenseiUtility.BeginRitual(pawn,Identity,Vessel,EdoTenseiRules.Mode(job.count)))
                    Messages.Message(NinjaLocalization.T("EDO_RitualFailed"),pawn,MessageTypeDefOf.RejectInput,false);
            };
            finish.defaultCompleteMode = ToilCompleteMode.Instant;
            yield return finish;
        }
    }

    // The pawn is actually held by the coffin, so it cannot be ordered, hauled
    // away or lost between saving the closed coffin and opening it.
    public sealed class Thing_EdoCoffin : ThingWithComps, IThingHolder
    {
        private ThingOwner<Pawn> contents;
        private Pawn caster;
        private int raisedAt;
        private int sinkUntil;
        private Thing sinkingVessel;
        private int preparation; // 0 = pre-existing/summoned coffin, 1 = direct, 2 = waiting.
        public Thing_EdoCoffin() { contents = new ThingOwner<Pawn>(this); }
        internal Pawn Caster => caster;
        internal bool HasPawn => contents.Count > 0;
        internal bool Ready => Find.TickManager.TicksGame >= raisedAt;
        internal bool WaitingPreparation => preparation==2;
        internal bool Prepare(Pawn owner, Pawn summoned)
        {
            caster = owner; sinkUntil = Find.TickManager.TicksGame + 45;raisedAt = sinkUntil + 90;
            return summoned.holdingOwner!=null ? summoned.holdingOwner.TryTransferToContainer(summoned,contents,1)==1 : contents.TryAdd(summoned);
        }
        internal void SetPreparation(EdoPreparationMode mode) {preparation=(int)mode+1;raisedAt=sinkUntil;}
        internal void SummoningOnly() {preparation=0;sinkUntil=Find.TickManager.TicksGame;raisedAt=sinkUntil+90;}
        internal static float SinkingDisplacement(int remaining) => -1.2f*Mathf.Clamp01(1f-remaining/45f);
        internal float SinkOffset => sinkingVessel == null || preparation==1 ? 0f : SinkingDisplacement(sinkUntil-Find.TickManager.TicksGame);
        internal void BeginSink(Thing vessel)
        {
            sinkingVessel=vessel;
            if(vessel is Pawn pawn){pawn.pather?.StopDead();pawn.stances?.stunner?.StunFor(45,caster);}
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(Map)).RegisterSink(vessel,this);
        }
        internal void AdvanceSink(bool force=false)
        {
            if(!force && Find.TickManager.TicksGame<sinkUntil)return;
            if(sinkingVessel!=null)
            {
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(Map)).EndSink(sinkingVessel);
                Thing consumed=sinkingVessel is Pawn pawn && pawn.Dead && pawn.Corpse!=null ? pawn.Corpse : sinkingVessel;
                sinkingVessel=null;
                if(!consumed.Destroyed)consumed.Destroy(DestroyMode.Vanish);
            }
            if(force)return;
            if(preparation==1 && contents.Count>0)TryOpen();
            else if(preparation==2 && contents.Count>0)
            {
                Pawn stored=contents[0];
                if((global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_EdoArchive>(Current.Game)).Store(caster,stored))
                {Messages.Message(NinjaLocalization.T("EDO_Stored",stored.LabelShort),new TargetInfo(Position,Map),MessageTypeDefOf.PositiveEvent,false);Destroy(DestroyMode.Vanish);}
            }
        }
        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            base.SpawnSetup(map,respawningAfterLoad);
            if(sinkingVessel!=null)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(map)).RegisterSink(sinkingVessel,this);
        }
        public ThingOwner GetDirectlyHeldThings() => contents;
        public void GetChildHolders(List<IThingHolder> outChildren) => ThingOwnerUtility.AppendThingHoldersFromThings(outChildren,contents);
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            if(preparation!=0)return;
            if(Find.TickManager.TicksGame<sinkUntil)return;
            float rise = Mathf.Clamp01(1f-(raisedAt-Find.TickManager.TicksGame)/90f);
            Vector3 size = new Vector3(def.graphicData.drawSize.x,1f,def.graphicData.drawSize.y*Mathf.Lerp(.08f,1f,rise));
            drawLoc.z -= (1f-rise)*.75f;
            drawLoc.y = AltitudeLayer.Building.AltitudeFor();
            EdoRitualDrawing.Coffin(drawLoc,size);
        }
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach (Gizmo gizmo in base.GetGizmos()) yield return gizmo;
            var open = new Command_Action
            {
                defaultLabel = NinjaLocalization.T("EDO_Open"),
                defaultDesc = NinjaLocalization.T("EDO_OpenHelp"),
                icon = ContentFinder<Texture2D>.Get("UI/Abilities/EdoTensei"),
                action = () => TryOpen()
            };
            if (!Ready) open.Disable(NinjaLocalization.T("EDO_Rising"));
            yield return open;
        }
        public bool TryOpen()
        {
            if (!Spawned || !Ready || contents.Count == 0) return false;
            AdvanceSink(true);
            Pawn summoned = contents[0];
            bool controlled = EdoTenseiUtility.CanControl(caster,summoned);
            summoned.SetFaction(controlled ? caster.Faction : null);
            if (!contents.TryDrop(summoned,Position,Map,ThingPlaceMode.Near,out Pawn dropped)) return false;
            EdoTenseiUtility.Sustain(dropped);
            if(preparation==0)EdoTenseiVisuals.CoffinOpen(Position,Map);
            EdoTenseiVisuals.Emerge(dropped);
            if (controlled) (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(Map)).Bind(caster,dropped);
            else EdoTenseiUtility.LoseControl(dropped);
            Find.ColonistBar?.MarkColonistsDirty();
            Messages.Message(NinjaLocalization.T(preparation==1?"EDO_DirectReady":"EDO_Summoned",caster?.LabelShort ?? "—",dropped.LabelShort),dropped,MessageTypeDefOf.PositiveEvent,false);
            Destroy(DestroyMode.Vanish);
            return true;
        }
        internal void Abort()
        {
            for (int i=contents.Count-1;i>=0;i--) { Pawn pawn=contents[i];contents.Remove(pawn);EdoTenseiUtility.Release(pawn); }
            Destroy(DestroyMode.Vanish);
        }
        public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
        {
            // External removal must release the held body before removing its owner.
            if (contents.Count > 0)
            {
                if (!Spawned) return;
                raisedAt = Find.TickManager.TicksGame;
                if (!TryOpen()) return;
                return;
            }
            base.Destroy(mode);
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref contents,"edoContents",this);
            contents ??= new ThingOwner<Pawn>(this);
            Scribe_References.Look(ref caster,"edoCoffinCaster");
            Scribe_Values.Look(ref raisedAt,"edoRaisedAt");
            Scribe_Values.Look(ref sinkUntil,"edoSinkUntil");
            Scribe_References.Look(ref sinkingVessel,"edoSinkingVessel");
            Scribe_Values.Look(ref preparation,"edoPreparation");
        }
    }

    [HarmonyPatch(typeof(Pawn),"DrawAt",new[]{typeof(Vector3),typeof(bool)})]
    internal static class EdoSinkingPawnDrawPatch
    {
        private static void Prefix(Pawn __instance,ref Vector3 drawLoc)
        { if(__instance.Spawned)drawLoc.z+=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(__instance.Map))?.SinkOffset(__instance)??0f; }
    }
    [HarmonyPatch]
    internal static class EdoSinkingCorpseDrawPatch
    {
        private static System.Reflection.MethodBase TargetMethod() =>
            AccessTools.DeclaredMethod(typeof(Corpse),"DrawAt",new[]{typeof(Vector3),typeof(bool)}) ??
            AccessTools.DeclaredMethod(typeof(ThingWithComps),"DrawAt",new[]{typeof(Vector3),typeof(bool)});
        private static void Prefix(ThingWithComps __instance,ref Vector3 drawLoc)
        { if(__instance is Corpse && __instance.Spawned)drawLoc.z+=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(__instance.Map))?.SinkOffset(__instance)??0f; }
    }
}
