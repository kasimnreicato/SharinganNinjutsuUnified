using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class DirectionalSpriteOffsets : IExposable
    {
        private Vector2 north, east, south, west;

        public Vector2 Get(Rot4 facing)
        {
            if (facing == Rot4.North) return north;
            if (facing == Rot4.East) return east;
            if (facing == Rot4.South) return south;
            return facing == Rot4.West ? west : Vector2.zero;
        }

        public void Set(Rot4 facing, Vector2 value)
        {
            if (facing == Rot4.North) north = value;
            else if (facing == Rot4.East) east = value;
            else if (facing == Rot4.South) south = value;
            else if (facing == Rot4.West) west = value;
        }

        public bool IsEmpty => north == Vector2.zero && east == Vector2.zero &&
            south == Vector2.zero && west == Vector2.zero;

        public void ExposeData()
        {
            Scribe_Values.Look(ref north, "north");
            Scribe_Values.Look(ref east, "east");
            Scribe_Values.Look(ref south, "south");
            Scribe_Values.Look(ref west, "west");
            if (Scribe.mode == LoadSaveMode.LoadingVars)
            {
                north = Clamp(north);
                east = Clamp(east);
                south = Clamp(south);
                west = Clamp(west);
            }
        }

        private static Vector2 Clamp(Vector2 value)
        {
            float ClampAxis(float axis) => float.IsNaN(axis) || float.IsInfinity(axis) ? 0f : Mathf.Clamp(axis, -1f, 1f);
            return new Vector2(ClampAxis(value.x), ClampAxis(value.y));
        }
    }

    internal sealed class SpritePositionSettings
    {
        private static readonly Rot4[] Facings = { Rot4.South, Rot4.East, Rot4.North, Rot4.West };
        private static readonly string[] FacingNames = { "NS_SpriteSouth", "NS_SpriteEast", "NS_SpriteNorth", "NS_SpriteWest" };
        private static readonly string[] Modes = { "NS_SpritePawn", "NS_SpriteApparel", "NS_SpriteWeapon" };
        private readonly SpritePositionPreview preview = new SpritePositionPreview();
        private readonly ThingDef[] lastSelection = new ThingDef[3];
        private int mode;
        private ThingDef selected;

        internal void Draw(Listing_Standard list)
        {
            list.Label(NinjaLocalization.T("NS_SpritePositionHelp"));
            list.Gap(6f);
            var tabs = list.GetRect(32f);
            for (int i = 0; i < Modes.Length; i++)
            {
                var button = new Rect(tabs.x + tabs.width * i / Modes.Length, tabs.y, tabs.width / Modes.Length - 4f, tabs.height);
                if (Widgets.ButtonText(button, NinjaLocalization.T(Modes[i])))
                {
                    mode = i;
                    selected = lastSelection[mode];
                }
                if (mode == i) Widgets.DrawHighlightSelected(button);
            }

            var current = CurrentDef();
            selected ??= current ?? DefaultDef();
            lastSelection[mode] = selected;
            list.Gap(7f);
            if (list.ButtonText(selected?.LabelCap.ToString() ?? NinjaLocalization.T("NS_SpriteSelect")))
            {
                var options = DefDatabase<ThingDef>.AllDefsListForReading.Where(MatchesMode)
                    .OrderBy(def => def.label).Select(def => new FloatMenuOption(def.LabelCap, () => Choose(def))).ToList();
                if (options.Count != 0) Find.WindowStack.Add(new FloatMenu(options));
            }
            if (current != null && current != selected &&
                list.ButtonText(NinjaLocalization.T("NS_SpriteUseSelected", current.LabelCap))) Choose(current);
            if (selected == null) return;

            list.Gap(10f);
            var race = PreviewRace();
            if (Event.current.type == EventType.Repaint)
                preview.Use(race, mode == 1 ? selected : null, mode == 2 ? selected : DefaultWeapon);
            var row = list.GetRect(306f);
            float width = (row.width - 18f) / Facings.Length;
            for (int i = 0; i < Facings.Length; i++)
                DrawFacing(new Rect(row.x + (width + 6f) * i, row.y, width, row.height), Facings[i], FacingNames[i]);
        }

        private void DrawFacing(Rect panel, Rot4 facing, string label)
        {
            var header = new Rect(panel.x, panel.y, panel.width, 26f);
            Widgets.DrawBoxSolid(header, new Color(.23f, .25f, .27f));
            var alignment = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(header, NinjaLocalization.T(label));

            var image = new Rect(panel.x, header.yMax + 2f, panel.width, 176f);
            Widgets.DrawBoxSolid(image, new Color(.13f, .15f, .17f));
            if (Event.current.type == EventType.Repaint)
            {
                var centerLine = new Rect(image.center.x, image.y + 12f, 1f, image.height - 24f);
                Widgets.DrawBoxSolid(centerLine, new Color(.26f, .29f, .31f));
                Widgets.DrawBoxSolid(new Rect(image.x + 12f, image.center.y, image.width - 24f, 1f),
                    new Color(.26f, .29f, .31f));
                var texture = preview.Image(facing);
                if (texture != null) GUI.DrawTexture(image, texture, ScaleMode.ScaleToFit);
                else Widgets.Label(image, NinjaLocalization.T(Current.Game == null
                    ? "NS_SpritePreviewLoadGame" : "NS_SpritePreviewUnavailable"));
            }
            Text.Anchor = alignment;

            var value = NinjutsuMod.Settings.GetSpriteOffset(selected, facing);
            var controls = new Rect(panel.x + 4f, image.yMax + 7f, panel.width - 8f, 43f);
            float x = DrawAxis(controls, value.x, "NS_SpriteHorizontal");
            controls.y += 43f;
            float z = DrawAxis(controls, value.y, "NS_SpriteVertical");
            if (x != value.x || z != value.y)
            {
                NinjutsuMod.Settings.SetSpriteOffset(selected, facing, new Vector2(x, z));
                preview.Invalidate(facing);
            }
        }

        internal void ResetSelection()
        {
            if (selected == null) return;
            NinjutsuMod.Settings.ResetSpriteOffset(selected);
            preview.ClearImages();
        }

        internal void ReleasePreview() => preview.Release();

        private static float DrawAxis(Rect rect, float value, string key)
        {
            Widgets.Label(new Rect(rect.x, rect.y, rect.width, 22f), NinjaLocalization.T(key, value));
            return Widgets.HorizontalSlider(new Rect(rect.x + 4f, rect.y + 21f, rect.width - 8f, 22f),
                value, -1f, 1f, roundTo: .01f);
        }

        private static ThingDef DefaultWeapon => DefDatabase<ThingDef>.GetNamedSilentFail("NS_NinjaSword");

        private ThingDef DefaultDef()
        {
            if (mode == 0) return ThingDefOf.Human;
            return mode == 1 ? DefDatabase<ThingDef>.GetNamedSilentFail("NS_TrainingWear") : DefaultWeapon;
        }

        private ThingDef PreviewRace()
        {
            if (mode == 0) return selected;
            var fittedRace = selected.GetModExtension<EverydayGearExtension192>()?.fitRace;
            if (!string.IsNullOrEmpty(fittedRace) && DefDatabase<ThingDef>.GetNamedSilentFail(fittedRace) is ThingDef fit)
                return fit;

            if (SelectedThing() is Pawn pawn && pawn.RaceProps.Humanlike) return lastSelection[0] ?? pawn.def;
            return lastSelection[0] ?? ThingDefOf.Human;
        }

        private void Choose(ThingDef def) => selected = lastSelection[mode] = def;

        private bool MatchesMode(ThingDef def)
        {
            if (mode == 0) return def.race?.Humanlike == true;
            if (def?.modContentPack == null || def.modContentPack != DefaultWeapon?.modContentPack) return false;
            return mode == 1 ? def.IsApparel : def.IsWeapon && def.equipmentType == EquipmentType.Primary;
        }

        private static Thing SelectedThing() => Current.Game == null ? null : Find.Selector?.SingleSelectedThing;

        private ThingDef CurrentDef()
        {
            var thing = SelectedThing();
            if (thing is Pawn pawn)
            {
                if (mode == 0) return pawn.RaceProps.Humanlike ? pawn.def : null;
                if (mode == 1) return pawn.apparel?.WornApparel.FirstOrDefault(item => MatchesMode(item.def))?.def;
                var weapon = pawn.equipment?.Primary?.def;
                return weapon != null && MatchesMode(weapon) ? weapon : null;
            }
            return thing != null && MatchesMode(thing.def) ? thing.def : null;
        }
    }
}
