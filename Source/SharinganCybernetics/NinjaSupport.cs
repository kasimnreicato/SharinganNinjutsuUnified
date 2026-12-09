using System;
using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace SharinganCybernetics
{
    public sealed class LordJob_NinjaSupport : LordJob
    {
        public IntVec3 fallback;
        public LordJob_NinjaSupport(){}
        public LordJob_NinjaSupport(IntVec3 fallback){this.fallback=fallback;}
        public override StateGraph CreateGraph(){var graph=new StateGraph();graph.AddToil(new LordToil_HuntEnemies(fallback));return graph;}
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref fallback,"fallback");}
    }
    public sealed class NinjaSupportCall : IExposable
    {
        public int mapId,kind,until,lastCall;public List<Pawn> pawns=new List<Pawn>();
        public void ExposeData()
        {
            Scribe_Values.Look(ref mapId,"map");Scribe_Values.Look(ref kind,"kind");Scribe_Values.Look(ref until,"until");Scribe_Values.Look(ref lastCall,"lastCall");
            Scribe_Collections.Look(ref pawns,"pawns",LookMode.Reference);pawns??=new List<Pawn>();
        }
    }
    public sealed class GameComponent_NinjaSupport : GameComponent
    {
        public List<NinjaSupportCall> calls=new List<NinjaSupportCall>();
        public GameComponent_NinjaSupport(Game game){}
        public override void ExposeData(){Scribe_Collections.Look(ref calls,"ninjaSupportCalls",LookMode.Deep);calls??=new List<NinjaSupportCall>();}
        public override void GameComponentTick()
        {
            int now=Find.TickManager.TicksGame;if(now%250!=0)return;
            foreach(var c in calls.ToArray())
            {
                var map=Find.Maps.FirstOrDefault(m=>m.uniqueID==c.mapId);
                if(now>=c.until)
                {
                    var group=c.pawns.Where(p=>p?.Spawned==true&&!p.Dead&&p.Faction!=Faction.OfPlayer&&!p.IsPrisonerOfColony).GroupBy(p=>p.Map).ToArray();
                    foreach(var g in group)
                    {
                        foreach(var p in g.ToArray())p.GetLord()?.Notify_PawnLost(p,PawnLostCondition.ForcedToJoinOtherLord);
                        LordMaker.MakeNewLord(g.First().Faction,new LordJob_ExitMapBest(LocomotionUrgency.Jog,false),g.Key,g);
                    }
                    c.pawns.Clear();
                }
                else if(c.kind==1&&map!=null)NinjaSupportService.Tend(c,map);
                if(c.pawns.Count==0&&now-c.lastCall>=180000)calls.Remove(c);
            }
        }
    }
    public static class NinjaSupportService
    {
        public static readonly int[] Prices={5000,8000,12000};
        public static readonly int[] Durations={120000,60000,240000};
        public static void Open(Building board)
        {
            if(!GameComponent_NinjaBounties.ValidBoard(board))return;
            var options=new List<FloatMenuOption>();
            foreach(var faction in NinjaClanService.Factions.Where(f=>!f.HostileTo(Faction.OfPlayer)))
                for(int kind=0;kind<3;kind++)
                {
                    int selected=kind;var f=faction;
                    options.Add(new FloatMenuOption(f.Name+" · "+("NBC_Support_"+kind).Translate()+" — "+Prices[kind]+" 两",()=>Call(board,f,selected)));
                }
            if(options.Count==0){Reject("NBC_IssuerUnavailable");return;}
            Find.WindowStack.Add(new FloatMenu(options));
        }
        public static bool Call(Building board,Faction faction,int kind)
        {
            var map=board?.Map;var state=(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjaSupport>(Current.Game));int now=Find.TickManager.TicksGame;
            if(kind<0||kind>=Prices.Length||!GameComponent_NinjaBounties.ValidBoard(board)||state==null||map==null||
                map.IsPocketMap||map.Biome.inVacuum||!NinjaClanRules.IsClanFaction(faction)||faction.defeated||faction.HostileTo(Faction.OfPlayer))
                return Reject("NBC_SupportUnavailable");
            if(state.calls.Any(c=>c.kind==kind&&now-c.lastCall<180000))return Reject("NBC_SupportCooldown");
            if(RyoEconomy.CountAvailable(map)<Prices[kind])return Reject("SC_ClanNotEnoughRyo",Prices[kind]);
            var made=new List<Pawn>();Thing medicine=null;
            try
            {
                string origin=kind==1?"SC_TsubakiFaction":faction.def.defName;
                int count=kind==0?4:kind==1?3:3;
                for(int i=0;i<count;i++)
                {
                    Pawn p=BountyFieldOperations.MakeNinja(origin,kind==2?4:i<2?3:2,faction);made.Add(p);
                    if(kind==1&&i<2)p.skills.GetSkill(SkillDefOf.Medicine).Level=18;
                    GenSpawn.Spawn(p,BountyFieldOperations.Cell(map,board.Position,12),map,Rot4.South,WipeMode.VanishOrMoveAside);
                }
                if(kind==1)
                {
                    medicine=ThingMaker.MakeThing(ThingDefOf.MedicineIndustrial);medicine.stackCount=24;
                    if(!CellFinder.TryFindRandomCellNear(board.Position,map,12,x=>x.InBounds(map)&&x.Standable(map)&&x.GetEdifice(map)==null&&x.GetFirstPawn(map)==null&&x.GetItemCount(map)==0&&GenSpawn.CanSpawnAt(medicine.def,x,map),out var medCell))throw new InvalidOperationException("Medical supplies unavailable.");
                    GenSpawn.Spawn(medicine,medCell,map,WipeMode.VanishOrMoveAside);
                }
                var guards=kind==1?made.Skip(2).ToList():made;
                if(guards.Count>0)LordMaker.MakeNewLord(faction,new LordJob_NinjaSupport(board.Position),map,guards);
                var record=new NinjaSupportCall{kind=kind,mapId=map.uniqueID,lastCall=now,until=now+Durations[kind],pawns=made};
                state.calls.Add(record);
                if(!RyoEconomy.TrySpend(map,Prices[kind])){state.calls.Remove(record);throw new InvalidOperationException("Payment unavailable.");}
            }
            catch(Exception e)
            {
                foreach(var p in made)if(!p.Destroyed)p.Destroy(DestroyMode.Vanish);
                if(medicine!=null&&!medicine.Destroyed)medicine.Destroy(DestroyMode.Vanish);
                Log.Warning("[SharinganCybernetics] Support arrival rolled back: "+e.Message);return Reject("NBC_SupportUnavailable");
            }
            Messages.Message("NBC_SupportArrived".Translate(("NBC_Support_"+kind).Translate(),(Durations[kind]/60000f).ToString("0.#")),board,MessageTypeDefOf.PositiveEvent);
            return true;
        }
        public static void Tend(NinjaSupportCall c,Map map)
        {
            foreach(var doctor in c.pawns.Take(2).Where(p=>p?.Spawned==true&&p.Map==map&&!p.Dead&&!p.Downed&&!p.InMentalState&&p.CurJobDef!=JobDefOf.TendPatient))
            {
                var patient=map.mapPawns.FreeColonistsSpawned.Where(p=>!p.Dead&&p.health.HasHediffsNeedingTend()&&
                    p.playerSettings?.medCare!=MedicalCareCategory.NoCare&&doctor.CanReserveAndReach(p,PathEndMode.Touch,Danger.Some))
                    .OrderByDescending(p=>p.health.hediffSet.BleedRateTotal).ThenBy(p=>p.health.summaryHealth.SummaryHealthPercent).FirstOrDefault();
                if(patient==null)continue;
                Thing medicine=HealthAIUtility.FindBestMedicine(doctor,patient);
                var job=medicine==null?JobMaker.MakeJob(JobDefOf.TendPatient,patient):JobMaker.MakeJob(JobDefOf.TendPatient,patient,medicine);
                job.count=1;job.playerForced=true;doctor.jobs.StartJob(job,JobCondition.InterruptForced);
            }
        }
        private static bool Reject(string key,params NamedArgument[] args){Messages.Message(key.Translate(args),MessageTypeDefOf.RejectInput,false);return false;}
    }
}
