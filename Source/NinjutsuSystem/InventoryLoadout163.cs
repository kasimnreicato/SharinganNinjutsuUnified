using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem {
 public static class InventoryLoadout163 {
  public static int Count(Pawn p,string id)=>NinjaInventoryTools.Held(p).Where(t=>t?.def?.defName==id&&!t.Destroyed).Sum(t=>t.stackCount);
  public static System.Collections.Generic.List<CarryTarget179> Items(DeckLayout163 l){
   if(l.carryItems==null)l.carryItems=new System.Collections.Generic.List<CarryTarget179>{
    new CarryTarget179("NS_SmokeBomb",l.smokeTarget),new CarryTarget179("NS_FlashBomb",l.flashTarget),new CarryTarget179("NS_ExplosiveTag",l.tagTarget)};
   return l.carryItems;
  }
  public static void Normalize(DeckLayout163 l){var items=Items(l);items.RemoveAll(e=>e==null||string.IsNullOrEmpty(e.id));foreach(var e in items)e.count=Mathf.Clamp(e.count,0,9999);l.carryItems=items.GroupBy(e=>e.id).Select(g=>g.First()).ToList();}
  public static int Target(DeckLayout163 l,string id)=>Items(l).FirstOrDefault(e=>e.id==id)?.count??0;
  public static void SetTarget(DeckLayout163 l,string id,int count){
   var def=DefDatabase<ThingDef>.GetNamedSilentFail(id);if(!CarryInventory179.Allowed(def))return;
   var e=Items(l).FirstOrDefault(x=>x.id==id);if(e==null){e=new CarryTarget179(id,0);l.carryItems.Add(e);}e.count=Mathf.Clamp(count,0,9999);
  }
  public static void Remove(DeckLayout163 l,string id)=>Items(l).RemoveAll(e=>e.id==id);
  public static Job Job(Pawn p,bool manual=false){
   if(!NinjaCommandDeck163.Enabled(p)||!p.IsColonistPlayerControlled||!p.Spawned||p.Downed||p.InMentalState||p.inventory==null||p.Dead)return null;
   var l=GameComponent_CommandDeck163.Current?.Layout(p);if(l==null)return null;
   if(!manual&&(!l.autoRestock||p.Drafted||!p.Map.IsPlayerHome||
    p.Map.mapPawns.AllPawnsSpawned.Any(e=>e!=p&&!e.Dead&&!e.Downed&&e.HostileTo(p)&&e.Position.InHorDistOf(p.Position,30))))return null;
   foreach(var entry in Items(l)){
    string id=entry.id;
    int need=Target(l,id)-Count(p,id);if(need<=0)continue;
    ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail(id);if(!CarryInventory179.Allowed(def))continue;
    float mass=Mathf.Max(.001f,def.GetStatValueAbstract(StatDefOf.Mass));
    int canCarry=Mathf.FloorToInt(Mathf.Max(0,MassUtility.FreeSpace(p))/mass);if(canCarry<=0)continue;
    Thing stock=p.Map.listerThings.ThingsOfDef(def).Where(t=>t.Spawned&&!t.Destroyed&&t.stackCount>0&&!t.IsForbidden(p)&&!t.IsForbidden(p.Faction)&&
        p.CanReserveAndReach(t,PathEndMode.Touch,Danger.Some)).OrderBy(t=>p.Position.DistanceToSquared(t.Position)).FirstOrDefault();
    if(stock==null){var storedJob=OptionalStorageBridge.InventoryJob(p,def,Math.Min(need,canCarry));if(storedJob!=null)return storedJob;continue;}
    var job=JobMaker.MakeJob(JobDefOf.TakeInventory,stock);job.count=Math.Min(need,Math.Min(stock.stackCount,canCarry));return job;
   }
   return null;
  }
  public static void Request(Pawn p){
   var job=Job(p,true);
   if(job==null)Messages.Message(NinjaCommandDeck163.T("NoStock"),MessageTypeDefOf.RejectInput,false);
   else p.jobs.TryTakeOrderedJob(job);
  }
 }
 public sealed class JobGiver_DeckRestock163:ThinkNode_JobGiver {
  protected override Job TryGiveJob(Pawn pawn)=>InventoryLoadout163.Job(pawn);
 }
}
