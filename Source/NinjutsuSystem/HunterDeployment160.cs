using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem{
 public static class HunterDeployment160{
  public static void Equip(Pawn p,Map climate=null){
   if(p?.apparel==null||p.Dead||p.Downed||p.IsPrisoner||p.Faction?.HostileTo(Faction.OfPlayer)!=true)return;
   if(NinjaWardrobe197.OutfitRaider(p,true))return;
   bool cold=climate!=null&&climate.mapTemperature.OutdoorTemp<10f;
   var fabric=DefDatabase<ThingDef>.GetNamedSilentFail(cold?"WoolMuffalo":"DevilstrandCloth")??ThingDefOf.Cloth;
   Wear(p,"Apparel_BasicShirt",fabric);Wear(p,"Apparel_Pants",fabric);
   Wear(p,"Apparel_FlakVest",null);Wear(p,cold?"Apparel_Parka":"Apparel_Duster",fabric);
   Wear(p,cold?"Apparel_Tuque":"Apparel_SimpleHelmet",cold?fabric:ThingDefOf.Steel);
  }
  static void Wear(Pawn p,string name,ThingDef fabric){
   var def=DefDatabase<ThingDef>.GetNamedSilentFail(name);
   if(def==null||!ApparelUtility.HasPartsToWear(p,def)||p.apparel.WornApparel.Any(a=>a.def==def||!ApparelUtility.CanWearTogether(a.def,def,p.RaceProps.body)))return;
   var item=(Apparel)ThingMaker.MakeThing(def,def.MadeFromStuff?fabric:null);
   item.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Good,ArtGenerationContext.Outsider);
   item.TryGetComp<CompColorable>()?.SetColor(new Color(.10f,.11f,.14f));
   p.apparel.Wear(item,false);
   if(item.Wearer!=p&&!item.Destroyed)item.Destroy(DestroyMode.Vanish);
  }
  static void OutfitOnce(BeastHunt158 op,Pawn p,Map climate){
   if(p==null||op.outfitted160.Contains(p.thingIDNumber))return;
   // Remember even incapacitated/captured actors: stripping them cannot farm replacement gear.
   op.outfitted160.Add(p.thingIDNumber);Equip(p,climate);
  }
  public static bool Enter(BeastHunt158 op,Pawn p){
   if(op==null||p==null)return false;
   OutfitOnce(op,p,p.Map??Find.Maps.FirstOrDefault(m=>m.uniqueID==op.homeMapId));
   if(p.Spawned!=true||p.Dead||p.Downed||p.IsPrisoner||p.InMentalState||p.Faction?.HostileTo(Faction.OfPlayer)!=true||
    p.stances?.FullBodyBusy==true||p.stances?.stunner?.Stunned==true||p.CurJob?.ability!=null||op.opened.Contains(p.thingIDNumber))return false;
   JinchurikiHunt158.Open160(p);
   if(!p.health.hediffSet.hediffs.Any(h=>h.def.defName=="SC_SusanooLeggedActive"||h.def.defName=="SC_SusanooCompleteActive"))return false;
   op.opened.Add(p.thingIDNumber);op.castAt[p.thingIDNumber]=JinchurikiHunt158.Now+300;
   if(p.CurJobDef?.defName!="NS_HunterCarryExit158")p.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Wait,300),JobCondition.InterruptForced);
   return true;
  }
  public static void Maintain(BeastHunt158 op){
   if(op==null)return;
   if(op.Active)foreach(var p in op.hunters)Enter(op,p);
   if(op.enemyHost!=null){OutfitOnce(op,op.enemyHost,Find.Maps.FirstOrDefault(m=>m.uniqueID==op.homeMapId));if(op.phase==BeastHuntPhase158.Failed)Enter(op,op.enemyHost);}
  }
 }
}
