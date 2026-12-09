using System.Linq;
using RimWorld;
using Verse;
namespace NinjutsuSystem {
 public static class NinjaToolBursts164 {
  public static void Smoke(IntVec3 cell,Map map,Thing caster){
   if(map==null)return;
   GenExplosion.DoExplosion(cell,map,2.5f,DamageDefOf.Smoke,caster,damAmount:0,
    postExplosionGasType:GasType.BlindSmoke,ignoredThings:map.listerThings.AllThings.ToList());
  }
  public static void Flash(IntVec3 cell,Map map,Thing caster){
   if(map==null)return;
   // Use the native stun blast sound and flecks. The flash bomb itself applies
   // its flesh-only blind/stun below, so machinery never receives native stun.
   GenExplosion.DoExplosion(cell,map,2.5f,DamageDefOf.Stun,caster,damAmount:0,
    ignoredThings:map.listerThings.AllThings.ToList());
  }
 }
}
