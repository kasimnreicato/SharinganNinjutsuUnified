using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using UnityEngine;

namespace NinjutsuSystem
{
    public sealed class LordJob_BountyEscort : LordJob
    {
        public override StateGraph CreateGraph(){var graph=new StateGraph();graph.AddToil(new LordToil_BountyEscort());return graph;}
    }
    public sealed class LordToil_BountyEscort : LordToil
    {
        public override void UpdateAllDuties()
        {
            foreach(var pawn in lord.ownedPawns)if(pawn.Spawned&&!pawn.Dead)pawn.mindState.duty=new PawnDuty(DutyDefOf.Defend,pawn.Position,3f);
        }
        public override void LordToilTick(){base.LordToilTick();if(Find.TickManager.TicksGame%250==0)UpdateAllDuties();}
    }
    public static class BountyFieldOperations
    {
        public static IntVec3 Cell(Map map,IntVec3 near,int radius=25)
        {
            if(CellFinder.TryFindRandomCellNear(near,map,radius,c=>c.InBounds(map)&&c.Standable(map)&&c.GetEdifice(map)==null&&c.GetFirstPawn(map)==null,out var cell))return cell;
            throw new InvalidOperationException("No safe mission spawn cell.");
        }
        public static int Edge(IntVec3 c,Map m)=>Math.Min(Math.Min(c.x,c.z),Math.Min(m.Size.x-1-c.x,m.Size.z-1-c.z));
        public static string Heritage(string faction)
        {
            var d=DefDatabase<FactionDef>.GetNamedSilentFail(faction);
            var e=d?.modExtensions?.FirstOrDefault(x=>x.GetType().Name=="NinjaClanFactionExtension");
            string clan=e?.GetType().GetField("clan")?.GetValue(e) as string;
            return clan??faction?.Replace("SC_","").Replace("Faction","")??"Uchiha";
        }
        public static Pawn MakeNinja(string faction,int rank,Faction owner)
        {
            string id="SC_"+Heritage(faction)+(rank>=3?"Elite":"Ninja");
            var kind=DefDatabase<PawnKindDef>.GetNamedSilentFail(id)??DefDatabase<PawnKindDef>.GetNamed("Drifter");
            var p=PawnGenerator.GeneratePawn(kind,owner);BountyMissions.PrepareNinja(p,faction,rank>=3?1:0);
            if(rank>=4)
            {
                NinjaOriginUtility.Prepare(p,600,16,14,false);
                var affinity=ChakraAffinityUtility.Ensure(p);
                foreach(string art in new[]{"NS_FlameBullet","NS_PhoenixFire","NS_WaterBullet","NS_WaterCuttingWave","NS_WindBreakthrough","NS_GreatVacuumBullet","NS_EarthBullet","NS_BodyFlicker"})
                {
                    var d=DefDatabase<AbilityDef>.GetNamedSilentFail(art);
                    if(d==null)continue;var nature=FiveElementCatalog.Get(art);
                    if(nature!=null&&!affinity.innate.Contains((int)nature.Nature))affinity.innate.Add((int)nature.Nature);
                    if(p.abilities.GetAbility(d)==null)p.abilities.GainAbility(d);
                }
                (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjaRaiders>(Current.Game))?.Register(p);
            }
            return p;
        }
        public static void Generate(BountyContract c,Map map)
        {
            var o=c.offer;
            var proposed=new IntVec3(map.Size.x-8,0,map.Center.z);
            c.exitCell=GenRadial.RadialCellsAround(proposed,30,true).FirstOrDefault(x=>x.InBounds(map)&&x.Standable(map)&&Edge(x,map)<=10);
            if(!c.exitCell.InBounds(map)||!c.exitCell.Standable(map))throw new InvalidOperationException("No mission extraction point.");
            if(o.task==BountyTask.Escort||o.task==BountyTask.Rescue)
                GenSpawn.Spawn(ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_BountyExtraction")),c.exitCell,map,WipeMode.VanishOrMoveAside);
            if(o.task==BountyTask.Gather)
            {
                var def=DefDatabase<ThingDef>.GetNamed("Plant_Berry");
                for(int i=0;i<o.harvestRequired+4;i++)
                {
                    var plant=(Plant)ThingMaker.MakeThing(def);plant.Growth=1f;
                    GenSpawn.Spawn(plant,Cell(map,map.Center,18),map,WipeMode.VanishOrMoveAside);c.gatherIds.Add(plant.ThingID);
                    map.designationManager.AddDesignation(new Designation(plant,DesignationDefOf.HarvestPlant));
                }
            }
            else if(o.task==BountyTask.Work)
            {
                var station=(Building_BountyWorkStation)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_BountyWorkStation"));
                station.contractId=c.id;GenSpawn.Spawn(station,Cell(map,map.Center,8),map,Rot4.South,WipeMode.VanishOrMoveAside);
            }
            var enemies=new List<Pawn>();
            for(int i=0;i<o.enemies;i++)
            {
                Pawn p;
                if(o.task==BountyTask.Beasts)
                {
                    var kind=DefDatabase<PawnKindDef>.GetNamedSilentFail("Wolf_Timber")??DefDatabase<PawnKindDef>.GetNamed("Warg");
                    p=PawnGenerator.GeneratePawn(kind);
                }
                else if(o.task==BountyTask.Bandits||o.task==BountyTask.Escort)
                    p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamedSilentFail("Pirate")??DefDatabase<PawnKindDef>.GetNamed("Drifter"),Faction.OfAncientsHostile);
                else p=MakeNinja(o.eternalHunt189?"SC_UchihaFaction":o.clan,o.rank,Faction.OfAncientsHostile);
                BountyIntel156.Apply(o,p,i);
                GenSpawn.Spawn(p,Cell(map,map.Center,28),map,Rot4.South,WipeMode.VanishOrMoveAside);
                if(o.task==BountyTask.Beasts)p.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.ManhunterPermanent,forceWake:true);
                enemies.Add(p);c.targets.Add(p);c.targetIds.Add(p.ThingID);
            }
            c.rosterSealed=c.targets.Count==o.enemies;
            if(enemies.Any(p=>p.RaceProps.Humanlike))
                LordMaker.MakeNewLord(Faction.OfAncientsHostile,new LordJob_DefendPoint(map.Center),map,enemies.Where(p=>p.RaceProps.Humanlike));
            if(o.task==BountyTask.Escort||o.task==BountyTask.Rescue)
            {
                var issuer=BountyOperations.Issuer(o)??Faction.OfAncients;
                IntVec3 rally=map.Center;
                if(o.task==BountyTask.Escort)
                {
                    rally=EscortRally(map,c.exitCell);
                }
                for(int i=0;i<(o.task==BountyTask.Escort?2:1);i++)
                {
                    var p=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Drifter"),issuer);
                    GenSpawn.Spawn(p,Cell(map,rally,o.task==BountyTask.Escort?3:8),map,Rot4.South,WipeMode.VanishOrMoveAside);
                    c.protectedPawns.Add(p);
                    if(o.task==BountyTask.Rescue)p.health.AddHediff(HediffDefOf.Anesthetic).Severity=1f;
                }
                if(o.task==BountyTask.Escort)LordMaker.MakeNewLord(issuer,new LordJob_BountyEscort(),map,c.protectedPawns);
            }
        }
        public static IntVec3 EscortRally(Map map,IntVec3 exit)
        {
            var safe=map.AllCells.Where(x=>Edge(x,map)>=6&&Edge(x,map)<=12&&x.Standable(map)&&x.GetEdifice(map)==null)
                .OrderByDescending(x=>x.DistanceTo(exit)).ToList();
            if(safe.Count==0)throw new InvalidOperationException("No safe caravan rally point.");
            return safe[0];
        }
        public static bool EscortCanMove(BountyContract c,Pawn p,Map map)=>NearSquad(c,p.Position,map)&&
            !c.targets.Any(e=>e?.Spawned==true&&!e.Dead&&!e.Downed&&!BountyOperations.TakenAlive(e)&&e.Position.DistanceTo(p.Position)<24);
        public static bool NearSquad(BountyContract c,IntVec3 pos,Map map,float radius=14)=>c.squad.Any(p=>p?.Spawned==true&&!p.Dead&&!p.Downed&&p.Map==map&&p.Position.DistanceTo(pos)<=radius);
        private static void Extract(Pawn p)
        {
            if(p.ParentHolder is Pawn_CarryTracker carry)carry.innerContainer.Remove(p);
            if(p.Spawned)p.DeSpawn();Find.WorldPawns.PassToWorld(p,PawnDiscardDecideMode.KeepForever);
        }
        public static void TickEscort(GameComponent_NinjaBounties ledger,BountyContract c,Map map)
        {
            if(c.protectedPawns.Count!=2||c.protectedPawns.Any(p=>p==null||p.Dead||p.Destroyed)){BountyOperations.Fail(ledger,c);return;}
            if(c.protectedPawns.All(p=>p.Spawned&&p.Map==map&&p.Position.DistanceTo(c.exitCell)<=5)&&NearSquad(c,c.exitCell,map))
            {
                c.escorted=true;foreach(var p in c.protectedPawns)Extract(p);BountyOperations.Ready(c);return;
            }
            foreach(var p in c.protectedPawns.Where(p=>p.Spawned&&p.Map==map&&!p.Downed))
            {
                bool safe=EscortCanMove(c,p,map);
                if(!safe)
                {
                    if(p.CurJobDef==JobDefOf.Goto)p.jobs.EndCurrentJob(JobCondition.InterruptForced);
                    continue;
                }
                if(p.CurJobDef!=JobDefOf.Goto)p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Goto,c.exitCell),JobCondition.InterruptForced);
            }
        }
        public static void TickRescue(GameComponent_NinjaBounties ledger,BountyContract c,Map map)
        {
            var p=c.protectedPawns.FirstOrDefault();
            if(p==null||p.Dead||p.Destroyed){BountyOperations.Fail(ledger,c);return;}
            Pawn carrier=(p.ParentHolder as Pawn_CarryTracker)?.pawn;
            IntVec3 pos=carrier?.Position??p.Position;
            if((carrier!=null&&c.squad.Contains(carrier)&&carrier.Map==map||p.Spawned&&p.Map==map&&NearSquad(c,pos,map))&&pos.DistanceTo(c.exitCell)<=8)
            {c.escorted=true;Extract(p);BountyOperations.Ready(c);}
        }
        public static void AddWork(Pawn p,Building_BountyWorkStation station)
        {
            var c=GameComponent_NinjaBounties.Current?.FindContract(station.contractId);
            if(c?.state==BountyState.Active&&c.offer.task==BountyTask.Work&&c.squad.Contains(p)&&BountyOperations.TeamPresent(c,p.Map))
                c.workTicks=Math.Min(c.offer.workRequired,c.workTicks+1);
        }
    }
    public sealed class Building_BountyWorkStation : Building
    {
        public string contractId;
        public override void ExposeData(){base.ExposeData();Scribe_Values.Look(ref contractId,"contractId");}
        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach(var option in base.GetFloatMenuOptions(selPawn))yield return option;
            var c=GameComponent_NinjaBounties.Current?.FindContract(contractId);
            if(c?.state==BountyState.Active&&c.squad.Contains(selPawn))
                yield return new FloatMenuOption("NBC_DoWork".Translate(),()=>selPawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_BountyWork"),this)));
        }
    }
    public sealed class JobDriver_BountyWork : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedOrNull(TargetIndex.A);
            AddEndCondition(()=>
            {
                var c=GameComponent_NinjaBounties.Current?.FindContract((job.targetA.Thing as Building_BountyWorkStation)?.contractId);
                return c?.state==BountyState.Active?JobCondition.Ongoing:c?.state==BountyState.Ready?JobCondition.Succeeded:JobCondition.Incompletable;
            });
            yield return Toils_Goto.GotoThing(TargetIndex.A,PathEndMode.Touch);
            var toil=ToilMaker.MakeToil("NinjaBountyWork");
            toil.defaultCompleteMode=ToilCompleteMode.Delay;toil.defaultDuration=12000;
            toil.tickAction=()=>BountyFieldOperations.AddWork(pawn,job.targetA.Thing as Building_BountyWorkStation);
            toil.WithProgressBarToilDelay(TargetIndex.A);yield return toil;
        }
    }
    [HarmonyPatch(typeof(Plant),nameof(Plant.PlantCollected))]
    public static class BountyGatherPatch
    {
        public static void Prefix(Plant __instance,Pawn __0,PlantDestructionMode __1)
        {
            if(__1!=PlantDestructionMode.Chop||!(__0?.jobs?.curDriver is JobDriver_PlantHarvest)||__instance?.HarvestableNow!=true||__0==null)return;
            var c=GameComponent_NinjaBounties.Current?.contracts.FirstOrDefault(x=>x.state==BountyState.Active&&x.offer.rules>0&&x.offer.task==BountyTask.Gather&&x.gatherIds.Contains(__instance.ThingID));
            if(c==null||!c.squad.Contains(__0)||c.harvestedIds.Contains(__instance.ThingID)||!BountyOperations.TeamPresent(c,__0.Map))return;
            c.harvestedIds.Add(__instance.ThingID);c.harvests++;
        }
    }
    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class BountyInjuryPatch
    {
        public static void Postfix(Thing __instance,DamageWorker.DamageResult __result)
        {
            if(!(__instance is Pawn p)||__result==null||__result.totalDamageDealt<=0)return;
            var ledger=GameComponent_NinjaBounties.Current;if(ledger==null)return;
            foreach(var c in ledger.contracts.Where(c=>c.state==BountyState.Active&&c.offer.rules>0&&c.squad.Contains(p)&&p.Map==c.site?.Map))c.injured=true;
        }
    }
}
