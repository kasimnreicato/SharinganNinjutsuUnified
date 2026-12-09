using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
 public static class MokutonHeroAPI
 {
  private static readonly AccessTools.FieldRef<HediffComp_Chakra,Dictionary<string,int>> Uses=AccessTools.FieldRefAccess<HediffComp_Chakra,Dictionary<string,int>>("masteryUses");
  public static void GrantInnate(Pawn pawn)
  {
   if(pawn?.health==null)return;if(!Mokuton.NativeTalent(pawn))pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed(Mokuton.Native));Mokuton.Refresh(pawn);
  }
  public static bool GrantSkill(Pawn pawn,string id,int level=1)
  {
   var art=Mokuton.Art(id);if(art==null||art.art==WoodArt.BuddhaAssault||!Mokuton.Eligible(pawn,out _))return false;
   ChakraUtility.Ensure(pawn);var chakra=ChakraUtility.Comp(pawn);var def=DefDatabase<AbilityDef>.GetNamedSilentFail(id);if(chakra==null||def==null)return false;
   chakra.DebugLearn(id);pawn.abilities.GainAbility(def);SetLevel(pawn,id,level);return true;
  }
  internal static void SetLevel(Pawn pawn,string id,int level)
  {
   var chakra=ChakraUtility.Comp(pawn);if(chakra==null||Mokuton.Art(id)==null)return;
   Uses(chakra)[id]=level>=5?int.MaxValue:Mathf.CeilToInt(Mathf.Clamp(level-1,0,4)*12.5f/Mathf.Max(.01f,NinjutsuMod.Settings.masterySpeed));
  }
  public static Job CombatJob(Pawn caster,IEnumerable<Pawn> targets=null)
  {
   if(!WoodTactics.TryChoose(caster,targets,out var art,out var aim))return null;var job=art.GetJob(aim,LocalTargetInfo.Invalid);
   if(job!=null){job.expiryInterval=900;job.checkOverrideOnExpire=true;job.playerForced=false;}return job;
  }
  public static IReadOnlyList<IWoodConstruct> Constructs(Pawn owner)=>owner?.Map==null?new IWoodConstruct[0]:NinjaMapComponents225.Get<MapComponent_Mokuton>(owner.Map).Active.Where(c=>c.Owner==owner).ToArray();
  public static void DismissAll(Pawn owner){foreach(var source in Constructs(owner).ToArray())source.Dismiss();}
 }
}
