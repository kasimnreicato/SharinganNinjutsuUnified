using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public sealed class WoodTreeRecord:IExposable
 {
  public Plant tree;public int maxHealth,savedHealth;
  public void ExposeData(){Scribe_References.Look(ref tree,"tree");Scribe_Values.Look(ref maxHealth,"maximum");Scribe_Values.Look(ref savedHealth,"health");}
 }
 public sealed class MapComponent_WoodTreeProperties:MapComponent
 {
  public List<WoodTreeRecord> records=new List<WoodTreeRecord>();
  public MapComponent_WoodTreeProperties(Map map):base(map){}
  public void Add(WoodTreeRecord record){if(MokutonTreeProperties.TryGet(record.tree,out var old))records.Remove(old);records.Add(record);MokutonTreeProperties.Index(record);}
  public override void MapComponentTick(){if(Find.TickManager.TicksGame%600==0)records.RemoveAll(r=>r.tree==null||r.tree.Destroyed);}
  public override void ExposeData()
  {
   base.ExposeData();
   if(Scribe.mode==LoadSaveMode.Saving){records.RemoveAll(r=>r.tree==null||r.tree.Destroyed);foreach(var r in records)r.savedHealth=r.tree.HitPoints;}
   Scribe_Collections.Look(ref records,"woodPermanentTreeProperties",LookMode.Deep);if(records==null)records=new List<WoodTreeRecord>();
   if(Scribe.mode==LoadSaveMode.PostLoadInit)foreach(var r in records.Where(r=>r.tree!=null)){MokutonTreeProperties.Index(r);StatDefOf.MaxHitPoints.Worker.ClearCacheForThing(r.tree);r.tree.HitPoints=r.savedHealth;}
  }
 }
 [StaticConstructorOnStartup]
 public static class MokutonTreeProperties
 {
  private static readonly ConditionalWeakTable<Plant,WoodTreeRecord> Values=new ConditionalWeakTable<Plant,WoodTreeRecord>();
  static MokutonTreeProperties(){if(StatDefOf.MaxHitPoints.parts==null)StatDefOf.MaxHitPoints.parts=new List<StatPart>();StatDefOf.MaxHitPoints.parts.Add(new StatPart_MokutonTree{parentStat=StatDefOf.MaxHitPoints});}
  public static void Index(WoodTreeRecord record){if(record.tree==null)return;Values.Remove(record.tree);Values.Add(record.tree,record);}
  public static bool TryGet(Plant tree,out WoodTreeRecord record)=>Values.TryGetValue(tree,out record);
  public static void Mark(Plant tree,WoodArtDef art,int level)
  {
   if(tree?.Map==null||art==null)return;
   var r=new WoodTreeRecord{tree=tree,maxHealth=Mathf.Max(1,Mathf.RoundToInt(tree.def.GetStatValueAbstract(StatDefOf.MaxHitPoints)*art.At(art.treeHealthLevels,level)*Mokuton.Config.health))};
   NinjaMapComponents225.Get<MapComponent_WoodTreeProperties>(tree.Map).Add(r);StatDefOf.MaxHitPoints.Worker.ClearCacheForThing(tree);r.maxHealth=tree.MaxHitPoints;tree.HitPoints=r.maxHealth;r.savedHealth=r.maxHealth;
  }
 }
 public sealed class StatPart_MokutonTree:StatPart
 {
  public override void TransformValue(StatRequest req,ref float value){if(req.Thing is Plant p&&MokutonTreeProperties.TryGet(p,out var record))value=record.maxHealth;}
  public override string ExplanationPart(StatRequest req)=>req.Thing is Plant p&&MokutonTreeProperties.TryGet(p,out _)?"MW_WoodTreeDurability".Translate().ToString():null;
 }
}
