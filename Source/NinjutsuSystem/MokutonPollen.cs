using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 [StaticConstructorOnStartup]
 public static class WoodPollen
 {
  private sealed class HostileEffect:CompAbilityEffect{}
  static WoodPollen(){MokutonEntityEffects.Register(WoodArt.FlowerForest,Tick);}
  private static void Tick(CompWoodConstruct flower)
  {
   var map=flower.parent.Map;
   foreach(var cell in GenRadial.RadialCellsAround(flower.parent.Position,flower.radius,true))
   {
    if(!cell.InBounds(map)||flower.aimCell.IsValid&&!cell.InHorDistOf(flower.aimCell,flower.radius))continue;
    foreach(var pawn in cell.GetThingList(map).OfType<Pawn>().ToArray())
    {
     if(pawn==flower.caster||pawn.TryGetComp<CompWoodConstruct>()!=null||pawn.Dead)continue;
     if(pawn.HostileTo(flower.caster))flower.Bind(pawn,WoodBindFlags.Movement);
     if(!WoodBindings.Pollen(pawn,flower.caster))continue;
     if(!flower.notified.Contains(pawn))
     {
      foreach(var same in NinjaMapComponents225.Get<MapComponent_Mokuton>(map).Active.OfType<CompWoodConstruct>().Where(c=>c.Art?.art==WoodArt.FlowerForest&&c.castId==flower.castId))if(!same.notified.Contains(pawn))same.notified.Add(pawn);
      var ability=flower.caster.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(flower.abilityId));
      if(ability!=null)new HostileEffect{parent=ability,props=new CompProperties_AbilityEffect{goodwillImpact=-15}}.Apply(pawn,LocalTargetInfo.Invalid);
     }
    }
   }
   WoodVisuals.At(map,WoodMotion.Pollen,flower.parent.Position,flower.radius*.82f);
  }
 }
}
