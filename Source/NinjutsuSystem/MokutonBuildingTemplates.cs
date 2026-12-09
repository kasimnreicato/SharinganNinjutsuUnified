using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
 public sealed class WoodRoomSpec
 {public int x,z,width=6,height=6,door=2;public bool bedroom=true;public int beds=1;}
 public sealed class WoodFurnitureSpec
 {public string thing;public int x,z,rotation;}
 public sealed class WoodBuildingTemplateDef:Def
 {
  public int width=6,height=6,minLevel=1;public float costFraction=.3f;public bool singleHouse;
  public List<WoodRoomSpec> rooms=new List<WoodRoomSpec>();
  public List<WoodFurnitureSpec> furniture=new List<WoodFurnitureSpec>();
 }
 public sealed class WoodPlacement
 {public ThingDef def;public IntVec3 cell;public Rot4 rotation;public ThingDef Stuff=>def.MadeFromStuff?ThingDefOf.WoodLog:null;}
 public sealed class WoodPlan
 {
  public List<WoodPlacement> things=new List<WoodPlacement>();
  public HashSet<IntVec3> floors=new HashSet<IntVec3>(),roofs=new HashSet<IntVec3>(),footprint=new HashSet<IntVec3>(),doorExits=new HashSet<IntVec3>();
  public IntVec3 origin;public float fraction;public int qualityLevel;public bool house;
  public static IntVec3 Rotate(IntVec3 cell,int width,int height,Rot4 rotation)
  {switch(rotation.AsInt){case 1:return new IntVec3(cell.z,0,width-1-cell.x);case 2:return new IntVec3(width-1-cell.x,0,height-1-cell.z);case 3:return new IntVec3(height-1-cell.z,0,cell.x);default:return cell;}}
  public static WoodPlan Template(WoodBuildingTemplateDef template,IntVec3 anchor,Rot4 rotation,int level)
  {
   var plan=new WoodPlan{origin=anchor,fraction=template.costFraction,qualityLevel=level,house=true};
   IntVec3 At(int x,int z)=>anchor+Rotate(new IntVec3(x,0,z),template.width,template.height,rotation);
   void Add(string id,int x,int z,int rot=0)
   {
    var def=DefDatabase<ThingDef>.GetNamed(id);var finalRot=new Rot4((rotation.AsInt+rot)%4);
    var original=GenAdj.OccupiedRect(new IntVec3(x,0,z),new Rot4(rot),def.size).Select(c=>At(c.x,c.z)).ToArray();
    var zero=GenAdj.OccupiedRect(IntVec3.Zero,finalRot,def.size);
    var cell=new IntVec3(original.Min(c=>c.x)-zero.minX,0,original.Min(c=>c.z)-zero.minZ);
    plan.things.Add(new WoodPlacement{def=def,cell=cell,rotation=finalRot});
   }
   for(int x=0;x<template.width;x++)for(int z=0;z<template.height;z++){plan.footprint.Add(At(x,z));plan.floors.Add(At(x,z));}
   foreach(var room in template.rooms)
   {
    for(int x=0;x<room.width;x++)for(int z=0;z<room.height;z++)
    {
     int xx=room.x+x,zz=room.z+z;plan.roofs.Add(At(xx,zz));
     if(x==0||z==0||x==room.width-1||z==room.height-1)
      Add(z==0&&x==room.door?"Door":"Wall",xx,zz);
    }
    plan.doorExits.Add(At(room.x+room.door,room.z-1));
    if(room.bedroom)
    {
     for(int bed=0;bed<room.beds;bed++){Add("Bed",room.x+2+(bed%3)*3,room.z+2+(bed/3)*3);Add("EndTable",room.x+3+(bed%3)*3,room.z+2+(bed/3)*3);}
     Add("TorchLamp",room.x+room.width-2,room.z+room.height-2);Add("PlantPot",room.x+1,room.z+room.height-2);
    }
   }
   foreach(var item in template.furniture)Add(item.thing,item.x,item.z,item.rotation);
   return plan;
  }
  public static WoodPlan Item(ThingDef def,IntVec3 cell,Rot4 rotation,int level,float fraction)
  {var plan=new WoodPlan{origin=cell,qualityLevel=level,fraction=fraction};plan.things.Add(new WoodPlacement{def=def,cell=cell,rotation=rotation});foreach(var c in GenAdj.OccupiedRect(cell,rotation,def.size))plan.footprint.Add(c);return plan;}
 }
 public static class WoodBuildingPlacement
 {
  public static bool Validate(Pawn caster,WoodPlan plan,out string reason)
  {
   reason="MW_InvalidPlacement".Translate();if(caster?.Spawned!=true||caster.Dead||caster.Downed||plan==null)return false;
   var map=caster.Map;var occupied=new HashSet<IntVec3>();
   foreach(var cell in plan.footprint)
   {
    if(!cell.InBounds(map)||cell.Fogged(map)||!cell.Standable(map)||cell.GetThingList(map).Any(t=>t.def.category==ThingCategory.Building||t.def.category==ThingCategory.Item||t is Plant))return false;
    if(plan.house&&(cell.Roofed(map)||!GenConstruct.CanBuildOnTerrain(DefDatabase<TerrainDef>.GetNamed("WoodPlankFloor"),cell,map,Rot4.North,null,null)))return false;
   }
   foreach(var item in plan.things)
   {
    if(plan.house&&!WoodCreationCatalog.Candidate(item.def,out _)){reason="MW_NotWoodProduct".Translate();return false;}
    if(!GenConstruct.CanBuildOnTerrain(item.def,item.cell,map,item.rotation,null,item.Stuff))return false;
    foreach(var cell in GenAdj.OccupiedRect(item.cell,item.rotation,item.def.size))
    {
     if(!plan.footprint.Contains(cell)){reason="MW_FurnitureOutside".Translate(item.def.LabelCap);return false;}
     if(!occupied.Add(cell)){reason="MW_FurnitureOverlap".Translate(item.def.LabelCap);return false;}
     if(cell.GetFirstPawn(map)!=null){reason="MW_PawnInPlacement".Translate();return false;}
    }
   }
   foreach(var exit in plan.doorExits)
    if(!exit.InBounds(map)||!exit.Walkable(map)||plan.things.Any(t=>t.def.passability==Traversability.Impassable&&GenAdj.OccupiedRect(t.cell,t.rotation,t.def.size).Contains(exit)))return false;
   reason=null;return true;
  }
  public static bool Commit(Ability ability,WoodPlan plan,out string reason)
  {
   var caster=ability?.pawn;reason="MW_InvalidPlacement".Translate();if(caster?.Spawned!=true||ability.CooldownTicksRemaining>0||!Validate(caster,plan,out reason))return false;
   if(ability.def.defName=="NS_WoodCreation")
   {
    if(plan.things.Count!=1||plan.things[0].def.category!=ThingCategory.Building){reason="MW_NotWoodProduct".Translate();return false;}
    var candidate=WoodCreationCatalog.All.FirstOrDefault(c=>c.def==plan.things[0].def);
    if(!WoodCreationCatalog.Ready(caster,candidate,1,out _,out reason))return false;
    plan.fraction=WoodCreationCatalog.Fraction(candidate,1);
   }
   if(plan.things.Count==0||plan.origin.DistanceTo(caster.Position)>MokutonProgression.Range(ability.pawn,Mokuton.Art(ability.def.defName))){reason="MW_PlacementRange".Translate();return false;}
   float quote=MokutonCosts.Quote(caster,ability.def.defName,plan.fraction);if(!MokutonCosts.Finite(quote)||quote>ChakraUtility.Comp(caster).Maximum*(ability.def.defName=="NS_WoodCreation"?.9f:1f)+.001f){reason="MW_CreationLimitCost".Translate();return false;}
   var transaction=new WoodSpawnTransaction(caster.Map,plan.qualityLevel);
   bool ok=MokutonCosts.Commit(caster,ability.def.defName,()=>transaction.Build(caster,plan),transaction.Rollback,out reason,plan.fraction);
   if(ok)
   {
    ability.StartCooldown(ability.def.cooldownTicksRange.RandomInRange);
    WoodVisuals.Sites(caster.Map,plan.things.Select(t=>t.cell).ToArray(),WoodMotion.Weave,plan.house?.91f:.65f);
   }
   return ok;
  }
 }
}
