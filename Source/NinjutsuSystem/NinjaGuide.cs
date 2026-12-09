using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public enum NinjaGuideGroup
    {
        Start, Training, Combat, Eyes, World, Companions, Settings,
        Abilities, Scrolls, Gear, Facilities, Research, Recipes, Implants, Factions, Ranks, Creatures, Origins
    }

    public sealed class NinjaGuideEntryDef : Def
    {
        public NinjaGuideGroup group;
        public int order;
        public List<string> related = new List<string>();
    }

    internal sealed class NinjaGuideRow
    {
        public readonly Def Def;
        public readonly NinjaGuideGroup Group;
        public readonly string Ability;
        public readonly string Title;

        public NinjaGuideRow(Def def, NinjaGuideGroup group, string ability = null)
        {
            Def = def;
            Group = group;
            Ability = ability;
            Title = def.LabelCap.ToString();
        }

        public string Description(Pawn reader)
        {
            if (Ability == null) return Def.description;
            return string.Join("\n\n", new[] { Def.description, ScrollText214.Requirements(Ability, reader) }
                .Where(text => !string.IsNullOrWhiteSpace(text)));
        }
    }

    public static class NinjaGuide
    {
        internal static string TabName(NinjaGuideGroup group) => ("NG_Group_" + group).Translate().ToString();

        public static void Open(Pawn reader = null)
        {
            var stack = Find.WindowStack;
            if (stack == null || stack.Windows.OfType<Window_NinjaGuide>().Any()) return;
            stack.Add(new Window_NinjaGuide(reader));
        }

        internal static List<NinjaGuideRow> BuildRows()
        {
            var owner = NinjutsuMod.Instance?.Content;
            var rows = new List<NinjaGuideRow>();
            foreach (var entry in DefDatabase<NinjaGuideEntryDef>.AllDefsListForReading.OrderBy(e => e.order))
                rows.Add(new NinjaGuideRow(entry, entry.group));
            if (owner == null) return rows;

            IEnumerable<T> Own<T>() where T : Def => DefDatabase<T>.AllDefsListForReading
                .Where(def => def.modContentPack == owner && !string.IsNullOrWhiteSpace(def.label))
                .OrderBy(def => def.label);

            void Add<T>(NinjaGuideGroup group) where T : Def
            {
                foreach (var def in Own<T>()) rows.Add(new NinjaGuideRow(def, group));
            }

            var scrolls = new Dictionary<string, ThingDef>();
            foreach (var def in Own<ThingDef>())
            {
                var ability = ScrollText214.Learning(def)?.abilityDef;
                if (!string.IsNullOrEmpty(ability))
                {
                    if (RetiredAbility(ability)) continue;
                    rows.Add(new NinjaGuideRow(def, NinjaGuideGroup.Scrolls, ability));
                    if (!scrolls.ContainsKey(ability)) scrolls.Add(ability, def);
                }
                else if (def.category == ThingCategory.Item && def.defName != "SC_RetiredTrainer")
                    rows.Add(new NinjaGuideRow(def, NinjaGuideGroup.Gear));
                else if (def.category == ThingCategory.Building && def.designationCategory != null)
                    rows.Add(new NinjaGuideRow(def, NinjaGuideGroup.Facilities));
                else if (def.category == ThingCategory.Pawn)
                    rows.Add(new NinjaGuideRow(def, NinjaGuideGroup.Creatures));
            }

            foreach (var def in Own<AbilityDef>())
                if (!RetiredAbility(def.defName))
                    rows.Add(new NinjaGuideRow(def, NinjaGuideGroup.Abilities,
                        scrolls.ContainsKey(def.defName) ? def.defName : null));

            Add<ResearchProjectDef>(NinjaGuideGroup.Research);
            Add<RecipeDef>(NinjaGuideGroup.Recipes);
            Add<HediffDef>(NinjaGuideGroup.Implants);
            Add<GeneDef>(NinjaGuideGroup.Origins);
            Add<TraitDef>(NinjaGuideGroup.Origins);
            Add<ScenarioDef>(NinjaGuideGroup.Origins);
            Add<StorytellerDef>(NinjaGuideGroup.Origins);
            Add<FactionDef>(NinjaGuideGroup.Factions);
            Add<RoyalTitleDef>(NinjaGuideGroup.Ranks);
            Add<PawnKindDef>(NinjaGuideGroup.Creatures);

            return rows.OrderBy(row => row.Group).ToList();
        }

        // Legacy definitions still load when reading older saves.
        private static bool RetiredAbility(string id) => id == RemovedSlashingDance.Id ||
            id == "SC_DustReleaseGenkai" || id == "SC_DustReleaseKengai" ||
            id == "SC_Izanagi" || id == "SC_KamuiTravel";
    }

    public sealed class Window_NinjaGuide : Window
    {
        private const float RowHeight = 33f;
        private readonly Pawn reader;
        private readonly List<NinjaGuideRow> rows;
        private readonly Dictionary<string, NinjaGuideRow> byName;
        private NinjaGuideGroup? group = NinjaGuideGroup.Start;
        private List<NinjaGuideRow> filtered;
        private NinjaGuideRow selected;
        private string search = string.Empty;
        private Vector2 listScroll, detailScroll;

        public override Vector2 InitialSize => new Vector2(Mathf.Min(1060f, UI.screenWidth - 32f),
            Mathf.Min(750f, UI.screenHeight - 36f));

        public Window_NinjaGuide(Pawn reader = null)
        {
            this.reader = reader;
            doCloseX = true;
            draggable = true;
            absorbInputAroundWindow = true;
            closeOnClickedOutside = false;
            rows = NinjaGuide.BuildRows();
            byName = rows.GroupBy(row => row.Def.defName).ToDictionary(g => g.Key, g => g.First());
            Filter();
        }

        public override void DoWindowContents(Rect rect)
        {
            var previousFont = Text.Font;
            var previousAnchor = Text.Anchor;
            try
            {
                Text.Font = GameFont.Medium;
                Text.Anchor = TextAnchor.UpperLeft;
                if(Text.CalcHeight("NG_Title".Translate(),rect.width-38f)>40f)Text.Font=GameFont.Small;
                Widgets.Label(new Rect(0, 0, rect.width - 38f, 40f), "NG_Title".Translate());
                Text.Font = GameFont.Small;

                float sidebar = Mathf.Min(300f, rect.width * 0.38f);
                Rect section = new Rect(0, 44, sidebar, 30);
                if (Widgets.ButtonText(section, group.HasValue ? NinjaGuide.TabName(group.Value) : "NG_All".Translate().ToString()))
                    OpenGroups();
                float searchLeft = sidebar + 14f;
                Widgets.Label(new Rect(searchLeft, 47f, 72f, 25f), "NG_Search".Translate());
                var nextSearch = Widgets.TextField(new Rect(searchLeft + 74f, 44f, rect.width - searchLeft - 74f, 30f), search);
                if (nextSearch != search)
                {
                    // A new search starts across the whole handbook.
                    if (search.Length == 0 && nextSearch.Length > 0) group = null;
                    search = nextSearch;
                    Filter();
                }

                float height = rect.height - 88f;
                DrawList(new Rect(0f, 88f, sidebar, height));
                if (selected != null) DrawDetail(new Rect(searchLeft, 88f, rect.width - searchLeft, height));
            }
            finally
            {
                Text.Font = previousFont;
                Text.Anchor = previousAnchor;
            }
        }

        private void OpenGroups()
        {
            var options = new List<FloatMenuOption> { new FloatMenuOption("NG_All".Translate(), () => ChooseGroup(null)) };
            foreach (var item in rows.Select(row => row.Group).Distinct())
            {
                var choice = item;
                options.Add(new FloatMenuOption(NinjaGuide.TabName(choice), () => ChooseGroup(choice)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void ChooseGroup(NinjaGuideGroup? value)
        {
            group = value;
            search = string.Empty;
            Filter();
        }

        private void Filter()
        {
            string term = search.Trim();
            filtered = rows.Where(row => (!group.HasValue || row.Group == group.Value) &&
                (term.Length == 0 || row.Title.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (row.Def is NinjaGuideEntryDef &&
                     (row.Def.description?.IndexOf(term, StringComparison.OrdinalIgnoreCase) ?? -1) >= 0))).ToList();
            listScroll = Vector2.zero;
            if (selected == null || !filtered.Contains(selected)) Select(filtered.FirstOrDefault());
        }

        private void Select(NinjaGuideRow row)
        {
            selected = row;
            detailScroll = Vector2.zero;
        }

        private void DrawList(Rect rect)
        {
            if (filtered.Count == 0)
            {
                Widgets.Label(rect, "NG_NoResults".Translate());
                return;
            }

            float width = rect.width - 18f;
            Widgets.BeginScrollView(rect, ref listScroll, new Rect(0, 0, width, Mathf.Max(rect.height, filtered.Count * RowHeight)));
            try
            {
                int first = Mathf.Clamp(Mathf.FloorToInt(listScroll.y / RowHeight), 0, filtered.Count - 1);
                int last = Mathf.Min(filtered.Count, first + Mathf.CeilToInt(rect.height / RowHeight) + 1);
                for (int i = first; i < last; i++)
                {
                    var row = filtered[i];
                    var cell = new Rect(0, i * RowHeight, width, RowHeight - 2f);
                    if (Widgets.ButtonText(cell, row.Title.Truncate(width - 20f))) Select(row);
                    if (selected == row) Widgets.DrawHighlightSelected(cell);
                    if (Mouse.IsOver(cell)) TooltipHandler.TipRegion(cell, row.Title);
                }
            }
            finally { Widgets.EndScrollView(); }
        }

        private void DrawDetail(Rect rect)
        {
            float width = rect.width - 18f;
            string section = NinjaGuide.TabName(selected.Group);
            string title = selected.Title;
            var def = selected.Def;
            string description = selected.Description(reader);
            if (string.IsNullOrWhiteSpace(description)) description = "NG_NoDescription".Translate().ToString();
            var related = (def as NinjaGuideEntryDef)?.related
                .Where(byName.ContainsKey).Select(key => byName[key]).Distinct().ToArray() ?? Array.Empty<NinjaGuideRow>();
            bool reference = !(def is NinjaGuideEntryDef);

            Text.Font = GameFont.Medium;
            float titleHeight = Mathf.Max(30f, Text.CalcHeight(title, width));
            Text.Font = GameFont.Small;
            float bodyHeight = Mathf.Max(26f, Text.CalcHeight(description, width));
            float contentHeight = 52f + titleHeight + bodyHeight + (reference ? 39f : 0f) +
                (related.Length > 0 ? 34f + related.Length * RowHeight : 0f);
            Widgets.BeginScrollView(rect, ref detailScroll,
                new Rect(0, 0, width, Mathf.Max(rect.height, contentHeight)));
            try
            {
                Widgets.Label(new Rect(0f, 0f, width, 23f), section);
                Text.Font = GameFont.Medium;
                Widgets.Label(new Rect(0f, 26f, width, titleHeight), title);
                Text.Font = GameFont.Small;
                float y = 38f + titleHeight;
                Widgets.Label(new Rect(0, y, width, bodyHeight), description);
                y += bodyHeight + 12f;
                if (reference && Widgets.ButtonText(new Rect(0, y, Mathf.Min(175f, width), 30f), "NG_Info".Translate()))
                    Find.WindowStack.Add(new Dialog_InfoCard(def));

                if (related.Length == 0) return;
                Widgets.Label(new Rect(0, y, width, 26f), "NG_Related".Translate());
                y += 28f;
                foreach (var row in related)
                {
                    if (Widgets.ButtonText(new Rect(0, y, width, RowHeight - 2f), row.Title.Truncate(width - 18f)))
                    {
                        ChooseGroup(row.Group);
                        Select(row);
                        listScroll.y = Mathf.Max(0, filtered.IndexOf(row)) * RowHeight;
                    }
                    y += RowHeight;
                }
            }
            finally { Widgets.EndScrollView(); }
        }
    }
}

