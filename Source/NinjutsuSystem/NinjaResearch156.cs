using System;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
 public static class NinjaResearch156
 {
  public static bool Player(Pawn p)=>p?.Faction?.IsPlayer==true;
  public static bool Finished(string id)
  {
   var def=DefDatabase<ResearchProjectDef>.GetNamedSilentFail(id);
   return def!=null&&Current.Game?.researchManager!=null&&def.IsFinished;
  }
  public static int Tier(string family,int max,Pawn pawn=null)
  {
   if(pawn!=null&&!Player(pawn))return 0;
   for(int i=max;i>0;i--)if(Finished("NSR_"+family+i))return i;
   return 0;
  }
  public static float TrainingSpeed(Pawn p,bool body)
  {
   int level=Tier(body?"Taijutsu":"ChakraTheory",3,p);
   var settings = NinjutsuMod.Settings;
   float multiplier = (body ? settings?.EffectiveBodyTrainingSpeed : settings?.trainingSpeed) ?? 1f;
   return 1.2f*new[]{1f,1.15f,1.30f,1.50f}[level]*MentorTraining175.Talent(p)*
    (MentorTraining175.Practising(p)&&GameComponent_Mentors175.Current?.Bond(p)!=null?1.25f:1f)*
    multiplier;
  }
  public static int ExtraChakra(Pawn p)=>Player(p)&&ChakraAffinityUtility.Get(p)?.HasNoChakra!=true?Tier("DeepTraining",3,p)*2:0;
  public static int ExtraBody(Pawn p)=>Player(p)?Tier("Taijutsu",3,p):0;
  public static int TrainingLimit(Pawn p)=>(DailyTraining.BaseQuota+ExtraChakra(p)+ExtraBody(p))*MentorTraining175.Endurance(p);
  public static int CategoryLimit(Pawn p,int category)=>(DailyTraining.BaseQuota+(DailyTraining.ChakraCategory(category)?ExtraChakra(p):ExtraBody(p)))*MentorTraining175.Endurance(p);
  public static double Remaining(Pawn p,System.Collections.Generic.List<int> allocation,System.Collections.Generic.List<double> spent,int category)
  {
   if (category < 0 || category >= DailyTraining.Count ||
       category == DailyTraining.Knowledge && NinjaAttributes.Knowledge(p) == NinjaAttributes.MaxLevel) return 0;
   double group=Enumerable.Range(0,DailyTraining.Count).Where(i=>DailyTraining.ChakraCategory(i)==DailyTraining.ChakraCategory(category)).Sum(i=>spent[i]);
   return Math.Max(0,Math.Min(allocation[category]-spent[category],Math.Min(TrainingLimit(p)-spent.Sum(),CategoryLimit(p,category)-group)));
  }
  public static bool CanAllocate(Pawn p,System.Collections.Generic.List<int> allocation,int category)=>
   (category != DailyTraining.Knowledge || NinjaAttributes.Knowledge(p) < NinjaAttributes.MaxLevel) && allocation.Sum()<TrainingLimit(p)&&Enumerable.Range(0,DailyTraining.Count).Where(i=>DailyTraining.ChakraCategory(i)==DailyTraining.ChakraCategory(category)).Sum(i=>allocation[i])<CategoryLimit(p,category);
  public static float Recovery(Pawn p)
  {
   int tier=Player(p)?Tier("Recovery",2,p):0;
   if(tier==0||!Player(p)||p.Drafted||p.stances?.FullBodyBusy==true||p.mindState?.enemyTarget!=null||NinjutsuCastState.Interrupted(p))return 1f;
   return 1f+.1f*tier;
  }
  public static float OcularCapacity(Pawn p)=>1f+.1f*Tier("OcularCapacity",3,p);
  public static float OcularStrain(Pawn p)=>1f-.1f*Tier("OcularTolerance",2,p);
  public static float SmokeDuration(Pawn p)=>new[]{1f,1.25f,1.4f}[Player(p)?Tier("ToolImprovement",2,p):0];
  public static float FlashDuration(Pawn p)=>new[]{1f,1.2f,1.4f}[Player(p)?Tier("ToolImprovement",2,p):0];
  public static float AwayDuration()=>1f-.05f*Tier("AwayLogistics",2);
  public static int AwayTicks(BountyOffer o)=>(int)Math.Ceiling(BountyAway.Days(o)*60000d*AwayDuration());
  public static int GrossBonus(int amount)=>(int)Math.Min(int.MaxValue,(long)Math.Max(0,amount)*(100+2*Tier("Bookkeeping",5))/100);
  public static int CaptiveBonus(int amount)=>(int)Math.Min(int.MaxValue,(long)Math.Max(0,amount)*(100+10*Tier("BountySystem",2))/100);
  public static int Goodwill(int amount)=>(int)Math.Round(amount*(1d+.2d*Tier("Negotiation",2)),MidpointRounding.AwayFromZero);
  public static float BuyFactor()=>new[]{1f,.97f,.95f}[Tier("Negotiation",2)];
  public static string EyeResearch(string hediff)=>hediff=="SC_SingleTomoeHediff"?"SC_SharinganCybernetics":
   hediff=="SC_DoubleTomoeHediff"?"NSR_DoubleTomoe":hediff=="SC_TripleTomoeHediff"?"NSR_TripleTomoe":
   hediff=="SC_MangekyoHediff"?"SC_MangekyoCybernetics":hediff=="SC_EternalMangekyoHediff"?"NSR_EternalMangekyo":
   hediff=="SC_RinneganHediff"?"NSR_Rinnegan":hediff=="SC_ByakuganHediff"?"NSR_Byakugan":null;
  public static bool CanHarvest(string hediff)=>EyeResearch(hediff) is string id&&Finished(id);
 }
 public static class ResearchHealing156
 {
  public static int Tier(Pawn caster)=>NinjaResearch156.Tier("Medical",3,caster);
  public static string Description(Pawn caster)=>!NinjaResearch156.Player(caster)?NinjaLocalization.T("NAR_F717C1FB7EF1",NinjutsuGrowth.Wounds(caster)):Tier(caster)==3?"NR_HealingAll156".Translate().ToString():"NR_HealingTier156".Translate(Tier(caster),Tier(caster)==3?"NR_AllWounds156".Translate().ToString():(Tier(caster)==2?3:1).ToString(),Tier(caster)==0?9:18).ToString();
  public static System.Collections.Generic.List<Hediff_Injury> Wounds(Pawn target)=>target?.health?.hediffSet?.hediffs.OfType<Hediff_Injury>()
   .Where(x=>x.Visible&&!x.IsPermanent()).OrderByDescending(x=>x.Severity).ToList()??new System.Collections.Generic.List<Hediff_Injury>();
  public static float Cost(Pawn caster,Pawn target,float basic)=>NinjaResearch156.Player(caster)&&Tier(caster)==3?
   basic+Math.Max(0,Wounds(target).Sum(x=>x.Severity)-18f)*.5f:basic;
  public static void Heal(Pawn caster,Pawn target)
  {
   var wounds=Wounds(target);int tier=Tier(caster);
   if(!NinjaResearch156.Player(caster)){foreach(var injury in wounds.Take(NinjutsuGrowth.Wounds(caster)))injury.Heal(18f);return;}
   foreach(var injury in wounds.Take(tier==3?int.MaxValue:tier==2?3:1))
    injury.Heal(tier==3?injury.Severity:tier==0?9f:18f);
  }
 }
}
