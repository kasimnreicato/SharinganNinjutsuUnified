using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public sealed class GameComponent_ResearchLedger156:GameComponent
 {
  public List<string> paidCaptives=new List<string>();
  public GameComponent_ResearchLedger156(Game game){}
  public override void ExposeData(){Scribe_Collections.Look(ref paidCaptives,"paidNinjaCaptives156",LookMode.Value);paidCaptives??=new List<string>();}
 }
 public static class BountyHandIn156
 {
  static GameComponent_ResearchLedger156 Ledger=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_ResearchLedger156>(Current.Game));
  public static bool ActiveKillTarget(Pawn p)=>GameComponent_NinjaBounties.Current?.contracts.Any(c=>c.Open&&c.offer?.kind==BountyKind.Combat&&c.targets.Contains(p))==true;
  public static bool Eligible(Pawn p,Map map)=>p!=null&&map!=null&&!p.Dead&&p.RaceProps.Humanlike&&BountyCapture.AtBoard(p,map)&&
   p.Faction?.HostileTo(Faction.OfPlayer)==true&&!CloneTacticsPolicy.IsClone(p)&&!ActiveKillTarget(p)&&
   (p.abilities?.AllAbilitiesForReading.Any(a=>a.def.defName.StartsWith("NS_")&&a.def.hostile)==true||
    p.health.hediffSet.hediffs.Any(h=>h.def.defName=="SC_NinjaClanTraining"))&&Ledger!=null&&!Ledger.paidCaptives.Contains(p.ThingID);
  public static int Price(Pawn p)
  {
   int control=NinjaAttributes.NinjutsuLevel(p);
   int eyes=p.health.hediffSet.hediffs.Any(h=>h.def.defName=="SC_EternalMangekyoHediff")?400:
    p.health.hediffSet.hediffs.Any(h=>h.def.defName=="SC_MangekyoHediff")?200:0;
   return NinjaResearch156.CaptiveBonus(80+12*control+eyes);
  }
  public static IEnumerable<Pawn> Candidates(Building board)
  {
   if(board?.Map==null)return Enumerable.Empty<Pawn>();
   var map=board.Map;
   return map.mapPawns.AllPawnsSpawned.Concat(map.listerThings.AllThings.OfType<BountyCustody>().Select(h=>h.Captive))
    .Concat(map.mapPawns.FreeColonistsSpawned.Where(p=>p.inventory!=null).SelectMany(p=>p.inventory.innerContainer.OfType<BountyCustody>()).Select(h=>h.Captive))
    .Where(p=>Eligible(p,map)).Distinct().ToList();
  }
  public static bool HandIn(Building board,Pawn captive)
  {
   if(!GameComponent_NinjaBounties.ValidBoard(board)||!Eligible(captive,board.Map))return false;
   string id=captive.ThingID;int price=Price(captive);
   Ledger.paidCaptives.Add(id);
   if(!RyoEconomy.TryDeliver(board.Map,board.Position,RyoEconomy.Currency,price)){Ledger.paidCaptives.Remove(id);return false;}
   var receiver=Find.FactionManager.AllFactionsListForReading.FirstOrDefault(f=>!f.IsPlayer&&!f.defeated&&!f.HostileTo(Faction.OfPlayer)&&
    BountyCatalog.Clans.Contains(f.def.defName))??Faction.OfAncients;
   // The paid identity stays latched even if another mod rejects the world-pawn transfer.
   try{BountyCapture.HandOver(captive,receiver);}
   catch(Exception e){Log.Warning("[NinjutsuSystem] Captive hand-in paid once; transfer preserved: "+e.Message);}
   Messages.Message("NR_CaptivePaid156".Translate(captive.LabelShortCap,price),MessageTypeDefOf.PositiveEvent,false);return true;
  }
  public static Gizmo Command(Building board)=>new Command_Action{
   defaultLabel="NR_HandIn156".Translate(),defaultDesc="NR_HandInHelp156".Translate(),icon=ContentFinder<Texture2D>.Get("UI/Bounty/BountyContracts"),
   action=()=>{
    var options=Candidates(board).Select(p=>new FloatMenuOption("NR_HandInOption156".Translate(p.LabelShortCap,Price(p)),()=>HandIn(board,p))).ToList();
    if(options.Count==0)options.Add(new FloatMenuOption("NR_NoCaptives156".Translate(),null));
    Find.WindowStack.Add(new FloatMenu(options));
   }};
 }
}
