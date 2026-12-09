using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
namespace NinjutsuSystem
{
 public sealed class WoodSpawnTransaction
 {
  private readonly Map map;private readonly int level;private readonly List<Thing> created=new List<Thing>();
  private sealed class TerrainSnapshot {public TerrainDef top,under,foundation,temporary;public ColorDef color;}
  private readonly Dictionary<IntVec3,TerrainSnapshot> terrain=new Dictionary<IntVec3,TerrainSnapshot>();
  private readonly Dictionary<IntVec3,RoofDef> roofs=new Dictionary<IntVec3,RoofDef>();
  public WoodSpawnTransaction(Map map,int level){this.map=map;this.level=level;}
  private void Capture(IntVec3 cell)
  {if(!terrain.ContainsKey(cell)){var g=map.terrainGrid;terrain[cell]=new TerrainSnapshot{top=g.TopTerrainAt(cell),under=g.UnderTerrainAt(cell),foundation=g.FoundationAt(cell),temporary=g.TempTerrainAt(cell),color=g.ColorAt(cell)};}}
  private Thing Make(ThingDef def,ThingDef stuff,int count)
  {
   var thing=ThingMaker.MakeThing(def,stuff);created.Add(thing);thing.stackCount=count;
   thing.TryGetComp<CompQuality>()?.SetQuality(Mokuton.Quality(level),ArtGenerationContext.Colony);
   if(def.CanHaveFaction)thing.SetFaction(Faction.OfPlayer);
   var fuel=thing.TryGetComp<CompRefuelable>();if(fuel!=null)fuel.Refuel(fuel.Props.fuelCapacity);
   return thing;
  }
  public bool Build(Pawn caster,WoodPlan plan)
  {
   if(!WoodBuildingPlacement.Validate(caster,plan,out _))return false;
   // Construct all unspawned objects first, before altering any map cell.
   foreach(var entry in plan.things)Make(entry.def,entry.Stuff,1);
   foreach(var cell in plan.floors){Capture(cell);roofs[cell]=map.roofGrid.RoofAt(cell);}
   foreach(var cell in plan.floors)map.terrainGrid.SetTerrain(cell,DefDatabase<TerrainDef>.GetNamed("WoodPlankFloor"));
   for(int i=0;i<created.Count;i++)GenSpawn.Spawn(created[i],plan.things[i].cell,map,plan.things[i].rotation);
   foreach(var cell in plan.roofs){if(!roofs.ContainsKey(cell))roofs[cell]=map.roofGrid.RoofAt(cell);map.roofGrid.SetRoof(cell,RoofDefOf.RoofConstructed);}
   return created.All(t=>t.Spawned&&!t.Destroyed);
  }
  public bool Items(Pawn caster,WoodCandidate candidate,int count)
  {
   if(caster?.Spawned!=true||caster.Map!=map||candidate==null||count<1||count>Mokuton.Config.MaxCreationCount)return false;
   int stacks=(count+Math.Max(1,candidate.def.stackLimit)-1)/Math.Max(1,candidate.def.stackLimit);
   var cells=GenRadial.RadialCellsAround(caster.Position,6f,false).Where(c=>WoodCombat.Free(c,map)&&!c.Fogged(map)).Take(stacks).ToArray();if(cells.Length!=stacks)return false;
   int remaining=count;while(remaining>0){int take=Math.Min(remaining,Math.Max(1,candidate.def.stackLimit));Make(candidate.def,candidate.Stuff,take);remaining-=take;}
   for(int i=0;i<created.Count;i++)GenSpawn.Spawn(created[i],cells[i],map);return true;
  }
  public bool Terrain(IEnumerable<IntVec3> cells,TerrainDef def)
  {
   foreach(var cell in cells)Capture(cell);
   foreach(var cell in cells)map.terrainGrid.SetTerrain(cell,def);return true;
  }
  public void Rollback()
  {
   // Restore roofs first so removing partial walls cannot collapse a new roof.
   foreach(var pair in roofs)map.roofGrid.SetRoof(pair.Key,pair.Value);
   foreach(var thing in created.AsEnumerable().Reverse())if(thing!=null&&!thing.Destroyed)thing.Destroy(DestroyMode.Vanish);
   foreach(var pair in terrain)
   {
    var cell=pair.Key;var old=pair.Value;var grid=map.terrainGrid;
    // Bridges occupy the native foundation layer in 1.6/1.7. Restoring only
    // TerrainAt leaves that bridge in place, so restore all native layers.
    if(grid.TempTerrainAt(cell)!=null)grid.RemoveTempTerrain(cell,false,false);
    if(grid.UnderTerrainAt(cell)!=null)grid.RemoveTopLayer(cell,false);
    if(grid.FoundationAt(cell)!=null)grid.RemoveFoundation(cell,false);
    grid.SetTerrain(cell,old.under??old.top);
    if(old.foundation!=null)grid.SetFoundation(cell,old.foundation);
    if(old.under!=null){grid.SetTerrain(cell,old.top);grid.SetUnderTerrain(cell,old.under);}
    if(old.temporary!=null)grid.SetTempTerrain(cell,old.temporary);
    grid.SetTerrainColor(cell,old.color);
   }
   created.Clear();terrain.Clear();roofs.Clear();
  }
 }
}
