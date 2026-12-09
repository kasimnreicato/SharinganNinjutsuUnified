using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public sealed class BountyEnemyPlan156:IExposable
 {
  public bool ranged;public int eye;public string weapon;
  public void ExposeData(){Scribe_Values.Look(ref ranged,"ranged");Scribe_Values.Look(ref eye,"eye");Scribe_Values.Look(ref weapon,"weapon");}
 }
 public sealed partial class BountyOffer
 {
  public List<BountyEnemyPlan156> enemyPlan156;
  private void ExposeIntel156()=>Scribe_Collections.Look(ref enemyPlan156,"enemyPlan156",LookMode.Deep);
 }
 public static class BountyIntel156
 {
  public static uint Hash(string s,int salt=0){unchecked{uint h=2166136261u^(uint)salt;foreach(char c in s??""){h^=c;h*=16777619u;}h^=h>>16;return h;}}
  public static void Ensure(BountyOffer o)
  {
   if(o==null||o.enemies<=0||BountyAway.IsTask(o)||o.task==BountyTask.Beasts)return;
   if(o.enemyPlan156?.Count==o.enemies)return;
   o.enemyPlan156=new List<BountyEnemyPlan156>();
   for(int i=0;i<o.enemies;i++)
   {
    bool ranged=Hash(o.id,i)%2==0;int eye=0;
    if(o.task==BountyTask.Ninja&&o.clan=="SC_UchihaFaction")
    {int roll=(int)(Hash(o.id,i+7391)%10000);eye=o.rank>=3?(roll<10?3:roll<510?2:roll<6000?1:0):(roll<2500?1:0);}
    if(o.eternalHunt189)eye=i==0?3:2;
    string weapon=o.task==BountyTask.Bandits?(ranged?"Gun_Revolver":"MeleeWeapon_Knife"):(ranged?(o.rank>=2?"NS_Shuriken":"NS_Kunai"):"NS_NinjaSword");
    o.enemyPlan156.Add(new BountyEnemyPlan156{ranged=ranged,eye=eye,weapon=weapon});
   }
  }
  public static void Apply(BountyOffer o,Pawn pawn,int index)
  {
   Ensure(o);if(o?.enemyPlan156==null||index>=o.enemyPlan156.Count||pawn?.RaceProps?.Humanlike!=true)return;
   var plan=o.enemyPlan156[index];var def=DefDatabase<ThingDef>.GetNamedSilentFail(plan.weapon);
   if(def!=null&&pawn.equipment!=null)
   {
    ThingDef stuff=def.MadeFromStuff?ThingDefOf.Steel:null;
    var weapon=ThingMaker.MakeThing(def,stuff) as ThingWithComps;
    if(weapon!=null){foreach(var old in pawn.equipment.AllEquipmentListForReading.ToList()){pawn.equipment.Remove(old);old.Destroy(DestroyMode.Vanish);}pawn.equipment.AddEquipment(weapon);}
   }
   if(o.task==BountyTask.Ninja)
    AccessTools.Method(Type.GetType("SharinganCybernetics.NinjaClanPawns, SharinganCybernetics",false),"SetBountyEyes156")?.Invoke(null,new object[]{pawn,plan.eye});
  }
  public static bool RankUnlocked(string clan,int rank)
  {
   if(rank<3)return true;
   var ledger=GameComponent_NinjaBounties.Current;if(ledger==null)return false;
   var p=ledger.Progress(clan);var f=Find.FactionManager?.AllFactionsListForReading.FirstOrDefault(x=>x.def.defName==clan);
   if(f==null||f.HostileTo(Faction.OfPlayer))return false;
   int goodwill=f.Hidden?Math.Min(100,p.trust*3):f.GoodwillWith(Faction.OfPlayer);
   return p.RankUnlocked(rank,goodwill);
  }
  public static void Enrich(List<BountyOffer> list,int day)
  {
   int tier=NinjaResearch156.Tier("Intelligence",2);
   if(tier>0)
   {
    var pool=list.Where(o=>RankUnlocked(o.clan,o.rank)).ToList();
    int total=pool.Sum(o=>o.rank>=2?100+10*tier:100);
    if(total>0)
    {
     int roll=(int)(Hash(day.ToString(),156)%(uint)total);BountyOffer picked=null;
     foreach(var o in pool){roll-=o.rank>=2?100+10*tier:100;if(roll<0){picked=o;break;}}
     if(picked!=null)list.Add(new BountyOffer{id=day+"_intel156",day=day,rank=picked.rank,rules=picked.rules,task=picked.task,kind=picked.kind,clan=picked.clan,reward=picked.reward,enemies=picked.enemies,
      durationDays=picked.durationDays,deposit=picked.deposit,workRequired=picked.workRequired,harvestRequired=picked.harvestRequired,supply=picked.supply,quantity=picked.quantity,
      supplies=picked.supplies?.Select(s=>new BountySupply(s.def,s.count)).ToList(),rewardItems=picked.rewardItems.Select(s=>new BountySupply(s.def,s.count)).ToList()});
    }
   }
   foreach(var o in list)Ensure(o);
  }
  static IEnumerable<string> Arts(BountyOffer o)
  {
   if(o.task!=BountyTask.Ninja)return Enumerable.Empty<string>();
   var type=Type.GetType("SharinganCybernetics.NinjaClanRules, SharinganCybernetics",false);
   object profile=AccessTools.Method(type,"ForDef")?.Invoke(null,new object[]{o.eternalHunt189?"SC_UchihaFaction":o.clan});
   var arts=profile?.GetType().GetField("NinjaArts")?.GetValue(profile) as string[]??Array.Empty<string>();
   return arts.Select(id=>DefDatabase<AbilityDef>.GetNamedSilentFail(id)?.LabelCap.ToString()).Where(s=>s!=null).Take(2);
  }
  public static string Summary(BountyOffer o,IEnumerable<Pawn> actual=null)
  {
   if(o?.eternalHunt189==true)return "NBC_EternalHuntIntel189".Translate();
   int tier=NinjaResearch156.Tier("Intelligence",2);if(tier==0||o?.enemies<=0||BountyAway.IsTask(o))return null;
   if(o.task==BountyTask.Beasts)return "NR_IntelBeasts156".Translate(o.enemies);
   Ensure(o);var real=actual?.Where(p=>p!=null).ToList();
   int count=real?.Count??o.enemyPlan156.Count;
   int ranged=real?.Count(p=>p.equipment?.Primary?.def?.IsRangedWeapon==true)??o.enemyPlan156.Count(p=>p.ranged);
   string text="NR_IntelBasic156".Translate(count,count-ranged,ranged);
   if(tier<2)return text;
   IEnumerable<string> arts=real!=null?real.SelectMany(p=>p.abilities?.AllAbilitiesForReading??Enumerable.Empty<Ability>()).Where(a=>a.def.defName.StartsWith("NS_")&&a.def.hostile).Select(a=>a.def.LabelCap.ToString()).Distinct().Take(2):Arts(o);
   int high=real?.Count(p=>p.health.hediffSet.hediffs.Any(h=>h.def.defName=="SC_MangekyoHediff"||h.def.defName=="SC_EternalMangekyoHediff"||h.def.defName=="SC_RinneganHediff"))??o.enemyPlan156.Count(p=>p.eye>=2);
   return text+" · "+"NR_IntelAdvanced156".Translate(string.Join("、",arts.DefaultIfEmpty("NR_NoKnownArt156".Translate().ToString())),high);
  }
 }
}
