using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class EdoPreparedRecord : IExposable
    {
        public Pawn caster, body;
        public void ExposeData()
        { Scribe_References.Look(ref caster,"caster");Scribe_References.Look(ref body,"body"); }
    }

    // The game component owns prepared bodies across map changes and saves.
    public sealed class GameComponent_EdoArchive : GameComponent, IThingHolder
    {
        private ThingOwner<Pawn> bodies;
        private List<EdoPreparedRecord> entries=new List<EdoPreparedRecord>();
        public GameComponent_EdoArchive(Game game) { bodies=new ThingOwner<Pawn>(this); }
        public IThingHolder ParentHolder => null;
        public ThingOwner GetDirectlyHeldThings()=>bodies;
        public void GetChildHolders(List<IThingHolder> outChildren)=>ThingOwnerUtility.AppendThingHoldersFromThings(outChildren,bodies);
        internal IEnumerable<EdoPreparedRecord> For(Pawn caster)=>entries.Where(e=>e.caster==caster && e.body!=null && !e.body.Destroyed && bodies.Contains(e.body));
        internal bool Store(Pawn caster,Pawn body)
        {
            if(caster==null || body==null || body.Destroyed)return false;
            if(entries.Any(e=>e.body==body))return bodies.Contains(body);
            bool accepted=body.holdingOwner!=null ? body.holdingOwner.TryTransferToContainer(body,bodies,1)==1 : bodies.TryAdd(body);
            if(accepted)entries.Add(new EdoPreparedRecord{caster=caster,body=body});
            return accepted;
        }
        internal static bool CanPlace(Pawn caster,IntVec3 cell)=>caster?.Spawned==true && !caster.Dead &&
            cell.InBounds(caster.Map) && cell.Standable(caster.Map) && cell.GetFirstPawn(caster.Map)==null &&
            !cell.GetThingList(caster.Map).Any(t=>t.def.category==ThingCategory.Item) &&
            caster.Position.InHorDistOf(cell,EdoTenseiRules.SummonRange);
        internal bool Deploy(Pawn caster,EdoPreparedRecord entry,IntVec3 cell)
        {
            if(!CanPlace(caster,cell) || !For(caster).Contains(entry) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(caster.Map)).Occupied(caster)>=EdoTenseiRules.Limit(caster))return false;
            var coffin=(Thing_EdoCoffin)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(EdoTenseiRules.Coffin));
            if(!coffin.Prepare(caster,entry.body)){coffin.Abort();return false;}
            coffin.SummoningOnly();
            try { GenSpawn.Spawn(coffin,cell,caster.Map); }
            catch
            {
                // Restore ownership if placing the coffin did not finish.
                if(!coffin.Spawned){entry.body.holdingOwner?.TryTransferToContainer(entry.body,bodies,1);coffin.Destroy(DestroyMode.Vanish);}
                throw;
            }
            if(!coffin.Spawned){entry.body.holdingOwner?.TryTransferToContainer(entry.body,bodies,1);coffin.Destroy(DestroyMode.Vanish);return false;}
            entries.Remove(entry);
            if(caster.Faction!=null)coffin.SetFactionDirect(caster.Faction);
            EdoTenseiVisuals.Sink(cell,caster.Map);
            return true;
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Deep.Look(ref bodies,"edoPreparedBodies",this);
            Scribe_Collections.Look(ref entries,"edoPreparedEntries",LookMode.Deep);
            bodies??=new ThingOwner<Pawn>(this);entries??=new List<EdoPreparedRecord>();
        }
    }

    public sealed class Command_EdoTensei : Command_Action
    {
        private readonly Ability art;
        internal Ability Art=>art;
        public Command_EdoTensei(Ability ability,Pawn pawn)
        {
            art=ability;defaultLabel=ability.def.LabelCap;defaultDesc=ability.def.description;
            icon=ability.def.uiIcon;Order=ability.def.uiOrder;action=()=>EdoTenseiMenu.Show(art);
        }
        public override bool GroupsWith(Gizmo other)=>false;
    }

    internal static class EdoTenseiMenu
    {
        internal static void Show(Ability art)
        {
            Pawn caster=art.pawn;
            if(caster?.Spawned!=true || caster.Dead || caster.Downed)return;
            var options=new List<FloatMenuOption>();
            foreach(EdoPreparationMode mode in new[]{EdoPreparationMode.Direct,EdoPreparationMode.Waiting})
            {
                EdoPreparationMode chosen=mode;
                var option=new FloatMenuOption(NinjaLocalization.T(mode==EdoPreparationMode.Direct?"EDO_ModeDirect":"EDO_ModeWaiting"),()=>ChooseIdentity(art,chosen));
                if(art.CooldownTicksRemaining>0 || !ChakraUtility.CanPay(caster,NatureUtility.Cost(caster,EdoTenseiRules.Ability,150f)))
                    option=new FloatMenuOption(option.Label+" ("+NinjaLocalization.T("EDO_NotReady")+")",null);
                options.Add(option);
            }
            foreach(EdoPreparedRecord entry in (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_EdoArchive>(Current.Game)).For(caster).ToList())
            {
                EdoPreparedRecord chosen=entry;
                options.Add(new FloatMenuOption(NinjaLocalization.T("EDO_DeployName",entry.body.LabelShort),()=>ChoosePosition(art,chosen)));
            }
            foreach(Pawn body in caster.Map.mapPawns.AllPawnsSpawned.Where(p=>EdoBodyRules.CanRecall(caster,p)).ToList())
            {
                Pawn chosen=body;
                options.Add(new FloatMenuOption(NinjaLocalization.T("EDR_RecallName",body.LabelShort),()=>EdoBodyRules.Recall(caster,chosen)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        private static void ChooseIdentity(Ability art,EdoPreparationMode mode)
        {
            Pawn caster=art.pawn;
            Find.Targeter.BeginTargeting(new TargetingParameters
            {
                canTargetItems=true,canTargetPawns=false,canTargetCorpses=true,onlyTargetCorpses=true,
                mapObjectTargetsMustBeAutoAttackable=false,
                validator=t=>t.Thing is Corpse corpse && EdoTenseiUtility.ValidIdentity(caster,corpse,out _) &&
                    caster.Position.InHorDistOf(corpse.Position,EdoTenseiRules.RitualRange)
            },t=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_EdoSelection>(Current.Game)).QueueMode(caster,(Corpse)t.Thing,art,mode));
        }
        private static void ChoosePosition(Ability art,EdoPreparedRecord record)
        {
            Pawn caster=art.pawn;
            Find.Targeter.BeginTargeting(new TargetingParameters
            {
                canTargetLocations=true,canTargetPawns=false,canTargetBuildings=false,canTargetItems=false,
                validator=t=>GameComponent_EdoArchive.CanPlace(caster,t.Cell)
            },t=>
            {
                if(!(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_EdoArchive>(Current.Game)).Deploy(caster,record,t.Cell))
                    Messages.Message(NinjaLocalization.T("EDO_DeployFailed"),caster,MessageTypeDefOf.RejectInput,false);
            });
        }
    }
}
