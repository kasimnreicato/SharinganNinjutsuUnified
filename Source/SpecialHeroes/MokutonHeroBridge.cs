using NinjutsuSystem;
using Verse;

namespace NinjaSpecialHeroes
{
 [StaticConstructorOnStartup]
 public static class MokutonHeroBridge
 {
  static MokutonHeroBridge()
  {
   MokutonHooks.ExtraBeast=p=>p is Pawn_SpecialHero h&&h.heroRole==HeroRole.Cloak;
   MokutonHooks.StopExtraBeast=p=>
   {
    if(!(p is Pawn_SpecialHero h)||h.heroRole!=HeroRole.Cloak)return;
    var def=h.heroDef?.empowered?.constitution;if(def==null)return;
    var status=p.health.hediffSet.GetFirstHediffOfDef(def);if(status!=null)p.health.RemoveHediff(status);
   };
   MokutonHooks.RestoreExtraBeast=p=>
   {
    if(!(p is Pawn_SpecialHero h)||h.heroRole!=HeroRole.Cloak||p.Destroyed||p.Dead)return;
    var def=h.heroDef?.empowered?.constitution;if(def!=null&&!p.health.hediffSet.HasHediff(def))p.health.AddHediff(def);
   };
  }
 }
}
