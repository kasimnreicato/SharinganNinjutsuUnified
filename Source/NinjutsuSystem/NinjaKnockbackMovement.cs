using HarmonyLib;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
    // A forced step invalidates the path, not the player's walking order.
    public static class NinjaKnockbackMovement
    {
        private static readonly AccessTools.FieldRef<Pawn_PathFollower, PathEndMode> EndMode =
            AccessTools.FieldRefAccess<Pawn_PathFollower, PathEndMode>("peMode");
        public static void Move(Pawn pawn, IntVec3 cell)
        {
            Pawn_PathFollower pather = pawn.pather;
            bool wasMoving = pather?.Moving == true;
            Job job = pawn.CurJob;
            LocalTargetInfo destination = wasMoving ? pather.Destination : LocalTargetInfo.Invalid;
            PathEndMode mode = wasMoving ? EndMode(pather) : PathEndMode.None;
            pawn.Position = cell;
            pawn.Notify_Teleported(false, false);
            if (!wasMoving || job == null || pawn.CurJob != job ||
                !pawn.Spawned || pawn.Dead || pawn.Downed) return;
            if (!destination.IsValid || mode == PathEndMode.None)
            {
                pawn.jobs.EndCurrentJob(JobCondition.Incompletable);
                return;
            }
            pather.StartPath(destination, mode);
        }
    }
}
