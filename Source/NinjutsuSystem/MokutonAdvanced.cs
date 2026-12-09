using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
 public static class MokutonHooks
 {
  public static Action<Plant,int,int,string> GrowTree;
  public static Func<Pawn,bool> ExtraBeast;
  public static Action<Pawn> StopExtraBeast;
  public static Action<Pawn> RestoreExtraBeast;
 }
 public static class WoodAdvanced
 {
  public static bool LocationArt(WoodArt art)=>art==WoodArt.Buddha||art==WoodArt.Golem||art==WoodArt.FlowerForest||art==WoodArt.BuddhaAssault;
  public static bool HasBeast(Pawn p)=>p!=null&&(TailedBeasts.IsUnique(p)||JinchurikiHost.Record(p)!=null||MokutonHooks.ExtraBeast?.Invoke(p)==true);
  public static bool Suppressed(Pawn p)=>p?.health?.hediffSet?.hediffs.Any(h=>h.def.defName=="NS_MokutonBeastSeal"&&!h.ShouldRemove)==true;
  public static bool Ready(Pawn caster,WoodArtDef art,out string reason)
  {
   reason=null;if(caster?.Spawned!=true)return false;
   var active=NinjaMapComponents225.Get<MapComponent_Mokuton>(caster.Map).Active;
   if((art.art==WoodArt.Golem||art.art==WoodArt.Buddha||art.art==WoodArt.Dragon)&&active.Count(c=>c.Owner==caster&&(Mokuton.Art(c.ArtId)?.art==WoodArt.Golem||Mokuton.Art(c.ArtId)?.art==WoodArt.Buddha||Mokuton.Art(c.ArtId)?.art==WoodArt.Dragon))>=Mokuton.Config.MaxGiants)
   {reason="MW_AtGiantLimit".Translate();return false;}
   if(art.art==WoodArt.BuddhaAssault)
   {
    var source=Buddha(caster);if(source==null||source.charges<=0||source.salvo>0){reason="MW_BuddhaUnavailable".Translate();return false;}
   }
   return true;
  }
  public static CompWoodConstruct Buddha(Pawn caster)=>caster?.Map==null?null:NinjaMapComponents225.Get<MapComponent_Mokuton>(caster.Map).Active.OfType<CompWoodConstruct>().FirstOrDefault(c=>c.caster==caster&&c.Art?.art==WoodArt.Buddha&&c.Valid);
  public static bool Cast(Pawn caster,WoodArtDef art,LocalTargetInfo target,List<Thing> made)
  {
   if(art.art==WoodArt.Golem||art.art==WoodArt.Buddha||art.art==WoodArt.Dragon)
   {
    var cell=art.art==WoodArt.Dragon?GenRadial.RadialCellsAround(caster.Position,3f,false).Where(c=>WoodCombat.Free(c,caster.Map)).DefaultIfEmpty(IntVec3.Invalid).First():target.Cell;
    if(!cell.IsValid)return false;
    var summon=WoodSummons.Spawn(caster,art,cell,target.Pawn);if(summon==null)return false;made.Add(summon);return true;
   }
   if(art.art==WoodArt.FlowerForest)return Flowers(caster,art,target.Cell,made);
   if(art.art==WoodArt.BeastSuppress)
   {
    if(!HasBeast(target.Pawn))return false;Seal(target.Pawn,Mathf.RoundToInt(art.duration*art.At(art.durationLevels,Mokuton.Level(caster,art.defName))));return true;
   }
   if(art.art==WoodArt.BuddhaAssault)
   {
    var source=Buddha(caster);if(source==null||source.charges<=0||source.salvo>0)return false;
    source.charges--;source.aimCell=target.Cell;source.salvo=source.Art.assaultWaves;source.state=WoodEntityState.Attacking;source.nextEffectTick=Find.TickManager.TicksGame;return true;
   }
   return false;
  }
  public static void Seal(Pawn target,int ticks)
  {
   if(target==null||!HasBeast(target))return;
   var def=DefDatabase<HediffDef>.GetNamed("NS_MokutonBeastSeal");var h=target.health.hediffSet.GetFirstHediffOfDef(def);
   if(h==null)
   {
    h=HediffMaker.MakeHediff(def,target);h.TryGetComp<HediffComp_WoodBeastSeal>().expires=Find.TickManager.TicksGame+ticks;target.health.AddHediff(h);
    if(target.Spawned) WoodVisuals.At(target.Map,WoodMotion.Seal,target.Position,1.8f);
   }
   else h.TryGetComp<HediffComp_WoodBeastSeal>().expires=Math.Max(h.TryGetComp<HediffComp_WoodBeastSeal>().expires,Find.TickManager.TicksGame+ticks);
   BeastBondGameplay.Stop(target);MokutonHooks.StopExtraBeast?.Invoke(target);
  }
  public static float SpecialMultiplier(Thing target,WoodArtDef art)
  {
   if(!(target is Pawn p))return target.def.category==ThingCategory.Building&&art.art==WoodArt.BuddhaAssault?3f:1f;
   bool susanoo=p.health.hediffSet.hediffs.Any(h=>h.def.defName.StartsWith("SC_Susanoo",StringComparison.Ordinal));
   bool beast=HasBeast(p);
   if(art.art==WoodArt.BuddhaAssault&&susanoo&&beast)return art.armoredSusanooMultiplier;
   if((art.art==WoodArt.Buddha||art.art==WoodArt.BuddhaAssault||art.art==WoodArt.Golem)&&susanoo)return art.susanooMultiplier;
   return beast?art.beastMultiplier:1f;
  }
  private static bool Flowers(Pawn caster,WoodArtDef art,IntVec3 center,List<Thing> made)
  {
   var map=caster.Map;int level=Mokuton.Level(caster,art.defName);float radius=Mathf.Min(Mokuton.Config.ForestRadius,art.radius*art.At(art.radiusLevels,level));
   var treeDef=DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");var cells=GenRadial.RadialCellsAround(center,radius,true).Where(c=>WoodCombat.Free(c,map)&&!c.Roofed(map)&&map.fertilityGrid.FertilityAt(c)>=treeDef.plant.fertilityMin).ToList();
   if(cells.Count<3)return false;int flowers=Math.Min(cells.Count/3,2+level);var flowerCells=cells.Where((c,i)=>i%Math.Max(1,cells.Count/flowers)==0).Take(flowers).ToList();
   string castId=Guid.NewGuid().ToString("N");
   foreach(var cell in flowerCells){var flower=MokutonEntities.Spawn(caster,art.defName,"NS_WoodFlower",cell);if(flower==null)return false;flower.TryGetComp<CompWoodConstruct>().castId=castId;flower.TryGetComp<CompWoodConstruct>().aimCell=center;made.Add(flower);}
   foreach(var cell in cells.Where(c=>!flowerCells.Contains(c)&&(c.x+c.z)%2==0).Take(Mokuton.Config.ForestTreeLimit))
   {var tree=(Plant)ThingMaker.MakeThing(treeDef);tree.Growth=.02f;GenSpawn.Spawn(tree,cell,map);made.Add(tree);MokutonHooks.GrowTree?.Invoke(tree,Mathf.RoundToInt(center.DistanceTo(cell)*2),level,art.defName);}
   return true;
  }
 }
 public sealed class CompProperties_WoodBeastSeal:HediffCompProperties
 {public CompProperties_WoodBeastSeal(){compClass=typeof(HediffComp_WoodBeastSeal);}}
 public sealed class HediffComp_WoodBeastSeal:HediffComp
 {
  public int expires;
  public override bool CompShouldRemove=>Find.TickManager.TicksGame>=expires;
  public override void CompPostTick(ref float severityAdjustment){if(parent.pawn.IsHashIntervalTick(30)&&!CompShouldRemove){BeastBondGameplay.Stop(parent.pawn);MokutonHooks.StopExtraBeast?.Invoke(parent.pawn);}}
  public override void CompExposeData(){base.CompExposeData();Scribe_Values.Look(ref expires,"woodSealExpires");}
  public override void CompPostPostRemoved(){base.CompPostPostRemoved();MokutonHooks.RestoreExtraBeast?.Invoke(parent.pawn);}
 }
 [HarmonyLib.HarmonyPatch(typeof(JinchurikiHost),nameof(JinchurikiHost.Suppressed))]
 internal static class WoodBeastModeGate
 {static void Postfix(Pawn pawn,ref bool __result){if(WoodAdvanced.Suppressed(pawn))__result=true;}}
}
