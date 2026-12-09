using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
namespace NinjutsuSystem
{
 // The old serialized operation/def names remain readable, but no capture path runs.
 public static class EliteRaid162
 {
  public static bool Member(Pawn p)=>p!=null&&GameComponent_BeastHunts158.Current?.operations.Any(o=>o.hunters.Contains(p))==true;
  public static bool WaitingForEntry(Pawn p){
   var op=JinchurikiHunt158.For(p);
   return op!=null&&(!op.normalRaid162||op.castAt.TryGetValue(p.thingIDNumber,out int until)&&JinchurikiHunt158.Now<until);
  }
  public static void Clean(Pawn p){
   if(p?.health==null)return;
   foreach(var h in p.health.hediffSet.hediffs.Where(h=>h.def.defName=="NS_HunterBindingHediff158"||h.def.defName=="NS_HostageSeal158").ToList())p.health.RemoveHediff(h);
   var ability=p.abilities?.AllAbilitiesForReading.FirstOrDefault(a=>a.def.defName=="NS_HunterBinding158");
   if(ability!=null)p.abilities.RemoveAbility(ability.def);
   if(p.CurJobDef?.defName=="NS_HunterCarryExit158"||p.CurJob?.ability?.def.defName=="NS_HunterBinding158")
    p.jobs.StopAll();
  }
  public static void CleanLoadedGame(){
   var pawns=Find.Maps.SelectMany(m=>m.mapPawns.AllPawns).Concat(Find.WorldPawns.AllPawnsAliveOrDead)
    .Concat(GameComponent_BeastHunts158.Current.operations.SelectMany(o=>o.hunters.Concat(new[]{o.target,o.enemyHost})));
   foreach(var p in pawns.Where(p=>p!=null).Distinct().ToList())Clean(p);
  }
  public static void Assault(BeastHunt158 op){
   foreach(var group in op.hunters.Where(p=>p?.Spawned==true&&!p.Dead&&!p.IsPrisoner&&p.Faction?.HostileTo(Faction.OfPlayer)==true)
    .GroupBy(p=>new{p.Map,p.Faction}).ToList()){
    var pawns=group.ToList();
    foreach(var p in pawns){
     var old=p.GetLord();if(old!=null)old.Notify_PawnLost(p,PawnLostCondition.LeftVoluntarily);
     // This is a direct assault, not the ordinary infiltrator approach.
     TransformationUtility.Break(p);
     var manager=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_Infiltration154>(p.Map));var record=manager.Find(p);
     if(record==null)manager.records.Add(new InfiltrationRecord154{actor=p,phase=2});else record.phase=2;
    }
    LordMaker.MakeNewLord(group.Key.Faction,new LordJob_AssaultColony(group.Key.Faction,canKidnap:false,canSteal:false),group.Key.Map,pawns);
   }
  }
  static void CancelRescue(BeastHunt158 op){
   op.deadline=-1;op.nextFollowup=-1;
   if(op.quest!=null&&!op.quest.Historical){
    op.quest.description="NEAI_LegacyCancelled162".Translate();
    op.quest.End(QuestEndOutcome.Success,false,false);
   }
   // Preserve an occupied map; remove an unused quest marker only.
   if(op.site!=null&&!op.site.Destroyed&&!op.site.HasMap)op.site.Destroy();
  }
  static bool ReturnCaptive(BeastHunt158 op){
   Pawn p=op.target;
   if(p==null||p.Dead)return true;
   var home=Find.Maps.FirstOrDefault(m=>m.uniqueID==op.homeMapId&&m.IsPlayerHome)??Find.AnyPlayerHomeMap;
   if(home==null)return false; // Freeze retired deadlines and safely retain the same pawn until a home exists.
   if(!p.Spawned||p.Map!=home){
    if(!CellFinder.TryFindRandomCellNear(home.Center,home,40,c=>c.Standable(home)&&!c.Fogged(home)&&c.GetFirstPawn(home)==null&&
      !c.GetThingList(home).Any(t=>t is Fire),out var cell))return false;
    p.GetLord()?.Notify_PawnLost(p,PawnLostCondition.LeftVoluntarily);
    if(p.Spawned)p.DeSpawn();
    p.holdingOwner?.Remove(p);
    try{GenSpawn.Spawn(p,cell,home);}
    catch(Exception e){
     if(!p.Spawned&&p.holdingOwner==null)op.custody.TryAdd(p,false);
     Log.Warning("[NinjutsuSystem] Legacy captive return deferred: "+e.Message);return false;
    }
   }
   Clean(p);p.guest?.SetGuestStatus(null);
   if(p.Faction!=Faction.OfPlayer)p.SetFaction(Faction.OfPlayer);
   p.jobs?.StopAll();Find.ColonistBar.MarkColonistsDirty();
   Find.LetterStack.ReceiveLetter("NEAI_LegacyTitle162".Translate(),"NEAI_LegacyReturned162".Translate(p.LabelShortCap),LetterDefOf.PositiveEvent,p);
   return true;
  }
  static bool Migrate(BeastHunt158 op){
   CancelRescue(op);
   foreach(var p in op.hunters.Where(p=>p!=null).ToList()){
    if(p.Spawned&&p.carryTracker?.CarriedThing==op.target)
     p.carryTracker.TryDropCarriedThing(p.Position,ThingPlaceMode.Near,out _);
    Clean(p);
    if(p.Spawned&&p.Faction?.HostileTo(Faction.OfPlayer)==true&&!p.IsPrisoner)p.jobs?.StopAll();
   }
   Clean(op.target);Clean(op.enemyHost);
   if(op.phase==BeastHuntPhase158.Captive){
    if(!ReturnCaptive(op))return false;
    op.phase=op.target?.Dead==true?BeastHuntPhase158.Failed:BeastHuntPhase158.Rescued;
   }else if(op.phase==BeastHuntPhase158.Hunting)Assault(op);
   op.normalRaid162=true;
   foreach(var p in op.hunters.Where(p=>p!=null&&!p.Spawned))Find.WorldPawns.ForcefullyKeptPawns.Remove(p);
   return true;
  }
  public static void Tick(BeastHunt158 op,int now){
   if(op==null)return;
   if(!op.normalRaid162&&!Migrate(op))return;
   // Host death, travel, sealing changes and old rescue dates cannot steer this raid.
   if(op.phase==BeastHuntPhase158.Hunting&&!op.hunters.Any(p=>p?.Spawned==true&&!p.Dead&&!p.Downed&&!p.IsPrisoner&&
      p.Map.uniqueID==op.homeMapId&&p.Faction?.HostileTo(Faction.OfPlayer)==true))op.phase=BeastHuntPhase158.Repelled;
  }
 }
}
