using System;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class SpriteOffsets
    {
        internal static Vector3 At(ThingDef def, Rot4 facing)
        {
            var offset = NinjutsuMod.Settings?.GetSpriteOffset(def, facing) ?? Vector2.zero;
            return new Vector3(offset.x, 0f, offset.y);
        }

        internal static Vector3 ForPawn(Pawn pawn, Rot4 facing) =>
            pawn?.RaceProps.Humanlike == true && !TransformationRenderPatch.DrawingBorrowedAppearance(pawn)
                ? At(pawn.def, facing) : Vector3.zero;
    }

    [HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.RenderPawnAt), typeof(Vector3), typeof(Rot4?), typeof(bool))]
    internal static class PawnSpritePosition
    {
        [ThreadStatic] internal static bool InRender;

        [HarmonyPriority(Priority.First + 50)]
        private static void Prefix(Pawn ___pawn, ref Vector3 drawLoc, Rot4? rotOverride, out bool __state)
        {
            __state = InRender;
            if (!InRender) drawLoc += SpriteOffsets.ForPawn(___pawn, rotOverride ?? ___pawn.Rotation);
            InRender = true;
        }

        private static void Finalizer(bool __state) => InRender = __state;
    }

    [HarmonyPatch(typeof(PawnRenderer), "ParallelPreRenderPawnAt", typeof(Vector3), typeof(Rot4?), typeof(bool))]
    internal static class PawnSpritePreparation
    {
        private static void Prefix(Pawn ___pawn, ref Vector3 drawLoc, Rot4? rotOverride)
        {
            if (!PawnSpritePosition.InRender) drawLoc += SpriteOffsets.ForPawn(___pawn, rotOverride ?? ___pawn.Rotation);
        }
    }

    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAndApparelExtras),
        typeof(Pawn), typeof(Vector3), typeof(Rot4), typeof(PawnRenderFlags))]
    internal static class EquipmentSpriteFacing
    {
        [ThreadStatic] internal static Rot4? Facing;

        private static void Prefix(Rot4 __2, out Rot4? __state)
        {
            __state = Facing;
            Facing = __2;
        }

        private static void Finalizer(Rot4? __state) => Facing = __state;
    }

    [HarmonyPatch(typeof(PawnRenderUtility), "DrawCarriedWeapon",
        typeof(ThingWithComps), typeof(Vector3), typeof(Rot4), typeof(float))]
    internal static class CarriedWeaponSpritePosition
    {
        [ThreadStatic] internal static bool InCarriedDraw;

        [HarmonyPriority(Priority.First + 50)]
        private static void Prefix(ThingWithComps __0, ref Vector3 __1, Rot4 __2, out bool __state)
        {
            __state = InCarriedDraw;
            if (!InCarriedDraw) __1 += SpriteOffsets.At(__0?.def, __2);
            InCarriedDraw = true;
        }

        private static void Finalizer(bool __state) => InCarriedDraw = __state;
    }

    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming),
        typeof(Thing), typeof(Vector3), typeof(float))]
    internal static class AimedWeaponSpritePosition
    {
        private static readonly AccessTools.FieldRef<Pawn_EquipmentTracker, Pawn> Owner =
            AccessTools.FieldRefAccess<Pawn_EquipmentTracker, Pawn>("pawn");

        [HarmonyPriority(Priority.First + 50)]
        private static void Prefix(Thing __0, ref Vector3 __1)
        {
            if (CarriedWeaponSpritePosition.InCarriedDraw) return;
            var facing = EquipmentSpriteFacing.Facing;
            if (!facing.HasValue && __0?.ParentHolder is Pawn_EquipmentTracker tracker)
                facing = Owner(tracker)?.Rotation;
            if (facing.HasValue) __1 += SpriteOffsets.At(__0?.def, facing.Value);
        }
    }
}