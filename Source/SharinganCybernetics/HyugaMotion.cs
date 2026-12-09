using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using NinjutsuSystem;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    // Cell occupancy changes immediately; both rendered bodies traverse the same
    // displacement on the same clock. Path following cannot add a second motion.
    internal static class HyugaMotion
    {
        private sealed class Slide
        {
            internal Map map;
            internal Vector3 offset;
            internal int start, duration;
        }
        private static readonly ConditionalWeakTable<Pawn, Slide> Slides = new();
        private sealed class PunchState {internal Vector3 direction;internal int start,duration;}
        private static readonly ConditionalWeakTable<Pawn,PunchState> Punches=new();
        internal static void Punch(Pawn caster,Pawn target,int duration)
        {
            var p=Punches.GetOrCreateValue(caster);p.start=Find.TickManager.TicksGame;p.duration=duration;
            p.direction=(target.Position-caster.Position).ToVector3().normalized*.12f;
        }
        internal static Vector3 PunchOffset(Pawn pawn)
        {
            if(!Punches.TryGetValue(pawn,out var p))return Vector3.zero;
            float phase=(Find.TickManager.TicksGame-p.start)/(float)p.duration;
            return phase<0||phase>=1?Vector3.zero:p.direction*Mathf.Sin(phase*Mathf.PI);
        }
        internal static bool Sliding(Pawn pawn) => Slides.TryGetValue(pawn, out var s) &&
            s.map == pawn.Map && Find.TickManager.TicksGame < s.start + s.duration;

        internal static void Move(Pawn pawn, IntVec3 destination, int duration)
        {
            IntVec3 from = pawn.Position;
            NinjaKnockbackMovement.Move(pawn, destination);
            pawn.Drawer.tweener.ResetTweenedPosToRoot();
            var slide = Slides.GetOrCreateValue(pawn);
            slide.map = pawn.Map;
            slide.offset = (from - destination).ToVector3();
            slide.offset.y = 0;
            slide.start = Find.TickManager.TicksGame;
            slide.duration = duration;
        }

        internal static void Follow(Pawn caster, Pawn target, IntVec3 oldTarget, int duration)
        {
            IntVec3 delta = target.Position - oldTarget;
            if (delta == IntVec3.Zero || caster.Map != target.Map) return;
            IntVec3 cell = caster.Position + delta;
            Map map = caster.Map;
            if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetFirstPawn(map) != null) return;
            var step=new IntVec3(Math.Sign(delta.x),0,Math.Sign(delta.z));
            var cursor=caster.Position;
            for(int i=0;i<Math.Max(Math.Abs(delta.x),Math.Abs(delta.z));i++)
            {
                var next=cursor+step;
                if(!next.InBounds(map)||!next.Standable(map)||next.GetFirstPawn(map)!=null)return;
                if(step.x!=0&&step.z!=0&&(!new IntVec3(next.x,0,cursor.z).Standable(map)||
                    !new IntVec3(cursor.x,0,next.z).Standable(map)))return;
                cursor=next;
            }
            Move(caster, cell, duration);
        }

        internal static Vector3 Offset(Pawn pawn)
        {
            if (!Slides.TryGetValue(pawn, out var s) || s.map != pawn.Map) return Vector3.zero;
            float t = (Find.TickManager.TicksGame - s.start) / (float)s.duration;
            return t >= 1 || t < 0 ? Vector3.zero : s.offset * (1 - t);
        }
    }

    [HarmonyPatch(typeof(Pawn_DrawTracker), "get_DrawPos")]
    internal static class HyugaSlideDrawing
    {
        private static readonly AccessTools.FieldRef<Pawn_DrawTracker, Pawn> PawnField =
            AccessTools.FieldRefAccess<Pawn_DrawTracker, Pawn>("pawn");
        private static void Postfix(Pawn_DrawTracker __instance, ref Vector3 __result)
        {
            Pawn pawn = PawnField(__instance);
            if (!HyugaMotion.Sliding(pawn)){__result+=HyugaMotion.PunchOffset(pawn);return;}
            // Native spring smoothing can still point at the old cell, and damage
            // recoil has a different amplitude on each pawn. During a forced step
            // both bodies use only the shared linear clock; keep their native altitude.
            Vector3 at = pawn.Position.ToVector3Shifted() + HyugaMotion.Offset(pawn);
            __result.x = at.x;
            __result.z = at.z;
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), "PatherTick")]
    internal static class HyugaSlidePathPause
    {
        private static readonly AccessTools.FieldRef<Pawn_PathFollower, Pawn> PawnField =
            AccessTools.FieldRefAccess<Pawn_PathFollower, Pawn>("pawn");
        private static bool Prefix(Pawn_PathFollower __instance)
        {
            var pawn=PawnField(__instance);
            return !HyugaMotion.Sliding(pawn)&&!HyugaTaijutsu.Pinned(pawn);
        }
    }
}
