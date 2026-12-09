using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public sealed class WoodSenseContact:IExposable
 {
  public Pawn pawn;public IntVec3 position;public int lastSeen,lastAlert=-600;
  public void ExposeData(){Scribe_References.Look(ref pawn,"pawn");Scribe_Values.Look(ref position,"position");Scribe_Values.Look(ref lastSeen,"lastSeen");Scribe_Values.Look(ref lastAlert,"lastAlert",-600);}
 }
 [StaticConstructorOnStartup]
 public static class WoodSenses
 {
  static WoodSenses(){MokutonEntityEffects.Register(WoodArt.Sense,Tick);}
  public static bool Detected(Pawn observer,Pawn target)
  {
   if(observer?.Map==null||target?.Map!=observer.Map)return false;
   int now=Find.TickManager.TicksGame;
   return NinjaMapComponents225.Get<MapComponent_Mokuton>(observer.Map).Active.OfType<CompWoodConstruct>().Any(c=>c.Art?.art==WoodArt.Sense&&c.Valid&&c.caster?.Faction==observer.Faction&&c.contacts.Any(t=>t.pawn==target&&now-t.lastSeen<=120));
  }
  private static void Tick(CompWoodConstruct source)
  {
   var map=source.parent.Map;int now=Find.TickManager.TicksGame;var center=source.aimCell.IsValid?source.aimCell:source.parent.Position;
   source.contacts.RemoveAll(c=>c.pawn==null||c.pawn.Dead||!c.pawn.Spawned||c.pawn.Map!=map||now-c.lastSeen>600);
   foreach(var pawn in map.mapPawns.AllPawnsSpawned)
   {
    if(pawn==source.caster||pawn.Dead||!pawn.Position.InHorDistOf(center,source.radius)||source.contacts.Count>=128&&!source.contacts.Any(c=>c.pawn==pawn))continue;
    var contact=source.contacts.FirstOrDefault(c=>c.pawn==pawn);if(contact==null){contact=new WoodSenseContact{pawn=pawn};source.contacts.Add(contact);}
    bool moved=contact.position!=pawn.Position;contact.position=pawn.Position;contact.lastSeen=now;
    if(pawn.HostileTo(source.caster)&&source.caster.Faction==Faction.OfPlayer&&now-contact.lastAlert>=600)
    {contact.lastAlert=now;Messages.Message("MW_SenseEnemy".Translate(pawn.LabelShort),new TargetInfo(contact.position,map),MessageTypeDefOf.ThreatSmall,false);}
    if(moved&&Mokuton.Config.visualQuality>0&&source.caster.Faction==Faction.OfPlayer&&!pawn.Position.Fogged(map))
     WoodVisuals.At(map,WoodMotion.Sense,pawn.Position,.9f);
   }
  }
 }
 public sealed class MapComponent_WoodSenseDisplay:MapComponent
 {
  public MapComponent_WoodSenseDisplay(Map map):base(map){}
  public override void MapComponentOnGUI()
  {
   if(Find.CurrentMap!=map)return;int now=Find.TickManager.TicksGame;
   foreach(var network in NinjaMapComponents225.Get<MapComponent_Mokuton>(map).Active.OfType<CompWoodConstruct>().Where(c=>c.Art?.art==WoodArt.Sense&&c.caster?.Faction==Faction.OfPlayer))
    foreach(var contact in network.contacts.Where(c=>c.pawn?.Spawned==true&&c.pawn.Map==map&&now-c.lastSeen<=120).Take(24))
     if(contact.position.Fogged(map)||InvisibilityUtility.IsPsychologicallyInvisible(contact.pawn))GenMapUI.DrawThingLabel(GenMapUI.LabelDrawPosFor(contact.pawn,0f),"MW_SensedPosition".Translate(),contact.pawn.HostileTo(network.caster)?Color.red:Color.cyan);
  }
 }
}
