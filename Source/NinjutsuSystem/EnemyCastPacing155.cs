using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
namespace NinjutsuSystem
{
 public sealed class EnemyCastBudget155:IExposable
 {
  public Pawn pawn;public int nextAttack,heavyAfter;
  public void ExposeData(){Scribe_References.Look(ref pawn,"pawn");Scribe_Values.Look(ref nextAttack,"nextAttack");Scribe_Values.Look(ref heavyAfter,"heavyAfter");}
 }
 public sealed class MapComponent_EnemyCastPacing155:MapComponent
 {
  public List<EnemyCastBudget155> budgets=new List<EnemyCastBudget155>();
  public int nextRaidCast,nextRaidHeavy;
  public MapComponent_EnemyCastPacing155(Map map):base(map){}
  public EnemyCastBudget155 For(Pawn pawn)
  {
   var state=budgets.FirstOrDefault(x=>x.pawn==pawn);
   if(state==null){state=new EnemyCastBudget155{pawn=pawn,nextAttack=Find.TickManager.TicksGame+EnemyCastPacing155.InitialDelay(pawn)};budgets.Add(state);}
   return state;
  }
  public override void ExposeData()
  {
   Scribe_Collections.Look(ref budgets,"enemyCastBudgets155",LookMode.Deep);
   Scribe_Values.Look(ref nextRaidCast,"nextRaidCast155");Scribe_Values.Look(ref nextRaidHeavy,"nextRaidHeavy155");
   if(Scribe.mode==LoadSaveMode.PostLoadInit)budgets??=new List<EnemyCastBudget155>();
  }
  public override void MapComponentTick(){if(Find.TickManager.TicksGame%600==0)budgets.RemoveAll(x=>x.pawn==null||x.pawn.Dead||!x.pawn.Spawned||x.pawn.Map!=map);}
 }
 public static class EnemyCastPacing155
 {
  static int Offset(Pawn p,int salt,int span){unchecked{uint v=(uint)p.thingIDNumber^(uint)salt;v^=v>>16;v*=0x7feb352d;v^=v>>15;return(int)(v%(uint)(span+1));}}
  static int Scale(int ticks)=>UnityEngine.Mathf.RoundToInt(ticks*UnityEngine.Mathf.Clamp(NinjutsuMod.Settings?.enemyCastInterval??1f,.5f,2f));
  public static int InitialDelay(Pawn p)=>Scale(360+Offset(p,155,240));
  public static int AttackInterval(Pawn p)=>Scale(480+Offset(p,156,240));
  public static int HeavyInterval(Pawn p)=>Scale(1800+Offset(p,157,600));
  public static bool Heavy(string id)=>ShadowCloneAreaCoordinator.IsArea(id);
  public static bool CanUse(Pawn p,AbilityDef art)
  {
   if(!EnemyInfiltration154.RealEnemy(p)||art==null)return true;
   if(!EnemyBattleAI161.AttackAllowed(art.defName))return false;
   var manager=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EnemyCastPacing155>(p.Map));
   if(manager==null)return true;
   var state=manager.For(p);int now=Find.TickManager.TicksGame;
   return now>=state.nextAttack&&now>=manager.nextRaidCast&&
    (!Heavy(art.defName)||now>=state.heavyAfter&&now>=manager.nextRaidHeavy);
  }
  public static void Queued(Pawn p,AbilityDef art)
  {
   if(!EnemyInfiltration154.RealEnemy(p)||art==null)return;
   var manager=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EnemyCastPacing155>(p.Map));if(manager==null)return;var state=manager.For(p);int now=Find.TickManager.TicksGame;
   state.nextAttack=now+AttackInterval(p);manager.nextRaidCast=now+Scale(90);
   if(Heavy(art.defName)){state.heavyAfter=now+HeavyInterval(p);manager.nextRaidHeavy=now+Scale(480);}
  }
 }
}
