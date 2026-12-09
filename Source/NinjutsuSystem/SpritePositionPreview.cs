using System;
using System.Linq;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal sealed class SpritePositionPreview
    {
        private const int Resolution = 224;
        [ThreadStatic] internal static Pawn RenderingModel;
        private readonly Texture2D[] images = new Texture2D[4];
        private System.WeakReference<Game> game;
        private ThingDef race, apparel, weapon;
        private Pawn model;
        private bool failed;

        internal void Use(ThingDef nextRace, ThingDef nextApparel, ThingDef nextWeapon)
        {
            if (Current.Game == null || Find.PawnCacheRenderer == null)
            {
                Release();
                return;
            }
            if (game?.TryGetTarget(out var previous) == true && previous == Current.Game &&
                race == nextRace && apparel == nextApparel && weapon == nextWeapon) return;

            bool reuseModel = game?.TryGetTarget(out previous) == true && previous == Current.Game && race == nextRace;
            ClearImages();
            if (!reuseModel) model = null;
            game = new System.WeakReference<Game>(Current.Game);
            race = nextRace;
            apparel = nextApparel;
            weapon = nextWeapon;
            failed = false;
            try
            {
                model ??= MakeModel(race);
                if (model == null) return;
                foreach (var item in model.apparel.WornApparel.ToArray())
                {
                    model.apparel.Remove(item);
                    item.Destroy(DestroyMode.Vanish);
                }
                model.equipment.DestroyAllEquipment();
                var outfit = apparel ?? EverydayFit198.ForPawn(model, "NS_TrainingWear");
                Wear(model, outfit);
                var headband = EverydayFit198.ForPawn(model, "NS_NinjaHeadband");
                if (headband != outfit && (outfit == null ||
                    ApparelUtility.CanWearTogether(headband, outfit, model.RaceProps.body)))
                    Wear(model, headband);

                if (weapon != null && MakeGear(weapon) is ThingWithComps held)
                    model.equipment.AddEquipment(held);
                if (model.drafter != null) model.drafter.Drafted = true;
                model.Drawer.renderer.SetAllGraphicsDirty();
            }
            catch (Exception error)
            {
                failed = true;
                Log.Warning("[NinjutsuSystem] Could not prepare sprite preview for " + race?.defName + ": " + error);
            }
        }

        private static Pawn MakeModel(ThingDef race)
        {
            if (race == null) return null;
            var kind = race == ThingDefOf.Human ? PawnKindDefOf.Colonist : DefDatabase<PawnKindDef>.AllDefsListForReading
                .FirstOrDefault(def => def.race == race && !def.trader);
            if (kind == null) return null;
            Rand.PushState(34807);
            try
            {
                return PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind, null, PawnGenerationContext.NonPlayer,
                    forceGenerateNewPawn: true, canGeneratePawnRelations: false, fixedBiologicalAge: 25f,
                    forcedXenotype: race == ThingDefOf.Human && ModsConfig.BiotechActive ? XenotypeDefOf.Baseliner : null));
            }
            finally { Rand.PopState(); }
        }

        private static Thing MakeGear(ThingDef def) =>
            ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);

        private static void Wear(Pawn pawn, ThingDef def)
        {
            if (def == null || !(MakeGear(def) is Apparel item)) return;
            if (item.PawnCanWear(pawn)) pawn.apparel.Wear(item, false);
            else item.Destroy(DestroyMode.Vanish);
        }

        internal Texture2D Image(Rot4 facing)
        {
            int index = facing.AsInt;
            if (model == null || failed) return null;
            if (images[index] != null) return images[index];

            var camera = Find.PawnCacheCamera;
            var active = RenderTexture.active;
            var viewport = camera.rect;
            var target = camera.targetTexture;
            var position = camera.transform.position;
            float zoom = camera.orthographicSize;
            var buffer = RenderTexture.GetTemporary(Resolution, Resolution, 24, RenderTextureFormat.ARGB32);
            Texture2D image = null;
            var previousModel = RenderingModel;
            try
            {
                camera.rect = new Rect(0f, 0f, 1f, 1f);
                model.Rotation = facing;
                RenderingModel = model;
                Find.PawnCacheRenderer.RenderPawn(model, buffer, Vector3.zero,
                    .67f, 0f, facing, portrait: false, positionOffset: SpriteOffsets.ForPawn(model, facing));
                RenderTexture.active = buffer;
                image = new Texture2D(Resolution, Resolution, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0f, 0f, Resolution, Resolution), 0, 0);
                image.Apply(false);
                return images[index] = image;
            }
            catch (Exception error)
            {
                if (image != null) UnityEngine.Object.Destroy(image);
                failed = true;
                Log.Warning("[NinjutsuSystem] Could not draw sprite preview: " + error);
                return null;
            }
            finally
            {
                RenderingModel = previousModel;
                camera.rect = viewport;
                camera.targetTexture = target;
                camera.transform.position = position;
                camera.orthographicSize = zoom;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(buffer);
            }
        }

        internal void Invalidate(Rot4 facing)
        {
            int index = facing.AsInt;
            if (images[index] != null) UnityEngine.Object.Destroy(images[index]);
            images[index] = null;
        }

        internal void ClearImages()
        {
            Invalidate(Rot4.North);
            Invalidate(Rot4.East);
            Invalidate(Rot4.South);
            Invalidate(Rot4.West);
        }

        internal void Release()
        {
            ClearImages();
            game = null;
            model = null;
        }
    }

    [HarmonyPatch(typeof(PawnRenderer), nameof(PawnRenderer.RenderCache))]
    internal static class SpritePreviewEquipment
    {
        private static void Postfix(Pawn ___pawn, Rot4 rotation)
        {
            if (___pawn != SpritePositionPreview.RenderingModel || ___pawn?.equipment?.Primary == null) return;
            var position = SpriteOffsets.ForPawn(___pawn, rotation);
            bool previous = SpritePreviewEquipmentDraw.DrawImmediately;
            SpritePreviewEquipmentDraw.DrawImmediately = true;
            try { PawnRenderUtility.DrawCarriedWeapon(___pawn.equipment.Primary, position, rotation, 1f); }
            finally { SpritePreviewEquipmentDraw.DrawImmediately = previous; }
        }
    }

    [HarmonyPatch(typeof(PawnRenderUtility), nameof(PawnRenderUtility.DrawEquipmentAiming),
        typeof(Thing), typeof(Vector3), typeof(float))]
    internal static class SpritePreviewEquipmentDraw
    {
        [ThreadStatic] internal static bool DrawImmediately;

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var queuedDraw = AccessTools.Method(typeof(Graphics), nameof(Graphics.DrawMesh),
                new[] { typeof(Mesh), typeof(Matrix4x4), typeof(Material), typeof(int) });
            var previewDraw = AccessTools.Method(typeof(SpritePreviewEquipmentDraw), nameof(Draw));
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(queuedDraw)) instruction.operand = previewDraw;
                yield return instruction;
            }
        }

        private static void Draw(Mesh mesh, Matrix4x4 transform, Material material, int layer)
        {
            if (!DrawImmediately)
                Graphics.DrawMesh(mesh, transform, material, layer);
            else if (material.SetPass(0))
                Graphics.DrawMeshNow(mesh, transform);
        }
    }
}