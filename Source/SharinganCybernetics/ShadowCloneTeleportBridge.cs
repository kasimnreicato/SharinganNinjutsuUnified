using System.Linq;
using NinjutsuSystem;
using Verse;
using RimWorld;

namespace SharinganCybernetics
{
    [StaticConstructorOnStartup]
    public static class ShadowCloneTeleportBridge
    {
        static ShadowCloneTeleportBridge()
        {
            ShadowCloneMovement.RaijinMarks = pawn => FlyingRaijinUtility.CollectMarks(pawn, pawn.Map).Select(m => m.Cell);
            FlyingRaijinCombo.Learned = pawn => FlyingRaijinLearning.CanUse(pawn, out _);
            FlyingRaijinCombo.HasTargetMark = (pawn,enemy) => enemy?.Spawned == true && enemy.Map == pawn.Map &&
                (FlyingRaijinUtility.SharedCoordinateNetwork(enemy.health?.hediffSet?.GetFirstHediffOfDef(FlyingRaijinUtility.MarkHediffDef)?.TryGetComp<HediffComp_FlyingRaijinMark>()?.Caster,pawn) || FlyingRaijinUtility.FindMarkCellNear(pawn,pawn.Map,enemy.Position,2f)!=null);
            FlyingRaijinCombo.Teleport = (pawn,cell) =>
            {
                if (pawn?.Spawned != true || !FlyingRaijinLearning.CanUse(pawn,out _) || !cell.InBounds(pawn.Map) || !WaterCloneUtility.Standable(pawn,cell) ||
                    (cell.GetFirstPawn(pawn.Map) != null && cell.GetFirstPawn(pawn.Map) != pawn) || cell.GetThingList(pawn.Map).Any(t=>t is Fire) ||
                    FlyingRaijinUtility.FindMarkCellNear(pawn,pawn.Map,cell,2f) == null) return false;
                FleckMaker.Static(pawn.Position,pawn.Map,FleckDefOf.PsycastAreaEffect,1.6f);
                pawn.pather.StopDead();pawn.Position=cell;pawn.Notify_Teleported(false,true);
                FleckMaker.Static(cell,pawn.Map,FleckDefOf.PsycastAreaEffect,1.6f);
                FlyingRaijinUtility.PlayTeleportSound(cell,pawn.Map,pawn,"NS_FlyingRaijinSecondStep");return pawn.Position==cell;
            };
        }
    }
}
