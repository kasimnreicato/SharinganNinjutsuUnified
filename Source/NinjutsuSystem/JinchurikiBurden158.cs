using RimWorld;
using Verse;
namespace NinjutsuSystem
{
 public static class JinchurikiBurden158{
  public static bool Active(Pawn p){
   if(p?.Faction?.IsPlayer!=true||p.Dead||CloneTacticsPolicy.IsClone(p))return false;
   return BeastBondGameplay.State(p) is BeastBondState b&&b.Stage<1;
  }
 }
 public sealed class ThoughtWorker_JinchurikiBurden158:ThoughtWorker{
  protected override ThoughtState CurrentStateInternal(Pawn p)=>JinchurikiBurden158.Active(p)?ThoughtState.ActiveAtStage(0):ThoughtState.Inactive;
 }
 public sealed class ThoughtWorker_JinchurikiOpinion158:ThoughtWorker{
  protected override ThoughtState CurrentSocialStateInternal(Pawn p,Pawn other)=>p!=other&&p?.Faction?.IsPlayer==true&&
   p.RaceProps.Humanlike&&JinchurikiBurden158.Active(other)?ThoughtState.ActiveAtStage(0):ThoughtState.Inactive;
 }
}
