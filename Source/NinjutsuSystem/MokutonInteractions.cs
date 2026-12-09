using System;
using System.Linq;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
 public static class MokutonInteractions
 {
  public static IWoodConstruct Construct(Thing thing)
  {
   if(thing==null||thing.Destroyed)return null;var comp=thing.TryGetComp<CompWoodConstruct>();if(comp!=null)return comp;
   if(thing is Pawn pawn)return pawn.health?.hediffSet?.hediffs.OfType<HediffWithComps>().SelectMany(h=>h.comps?.OfType<IWoodConstruct>()??Enumerable.Empty<IWoodConstruct>()).FirstOrDefault();
   return null;
  }
  public static bool Dispel(Thing thing)
  {var source=Construct(thing);if(source==null)return false;source.Dismiss();return true;}
  // Only chakra-maintained leases participate. Native permanent houses, plants
  // and crafted items have no lease and can never disappear through absorption.
  public static float Absorb(Thing thing,float requested)
  {
   var source=Construct(thing);if(source==null||requested<=0||!MokutonCosts.Finite(requested))return 0;
   if(source is CompWoodConstruct comp)
   {
    float taken=Mathf.Min(requested,Mathf.Max(0,comp.maintenance));if(taken<=0)return 0;
    float fraction=taken/Mathf.Max(.001f,comp.maintenance);comp.maintenance-=taken;
    int now=Find.TickManager.TicksGame;comp.expiresAt-=Mathf.CeilToInt(Mathf.Max(0,comp.expiresAt-now)*fraction);
    if(comp.maintenance<=.001f||comp.expiresAt<=now)comp.Dismiss();return taken;
   }
   float cloneCost=MokutonCosts.Quote(source.Owner,source.ArtId);float absorbed=Mathf.Min(requested,MokutonCosts.Finite(cloneCost)?Mathf.Max(1,cloneCost):requested);
   source.Dismiss();return absorbed;
  }
 }
}
