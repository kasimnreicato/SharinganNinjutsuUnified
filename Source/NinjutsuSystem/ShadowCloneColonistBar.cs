using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public class GameComponent_ShadowCloneBar : GameComponent
    {
        public bool collapsed = true;
        public readonly List<Pawn> clones = new List<Pawn>();
        public GameComponent_ShadowCloneBar(Game game) { }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref collapsed, "shadowCloneBarCollapsed", true);
        }
    }

    [HarmonyPatch(typeof(ColonistBar), "CheckRecacheEntries")]
    internal static class ShadowCloneBarEntriesPatch
    {
        internal static bool IsShadowClone(Pawn pawn) => pawn?.health?.hediffSet?.hediffs
            .Any(h => h.TryGetComp<HediffComp_ShadowClone>() != null) == true;

        // Filter the bar's private snapshot before vanilla calculates layout and hit targets.
        // Never modify MapPawns: map selection, work and combat still see every clone.
        public static void PrepareEntries(List<ColonistBar.Entry> entries)
        {
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_ShadowCloneBar>(Current.Game));
            if (state == null) return;
            state.clones.Clear();
            state.clones.AddRange(entries.Where(e => IsShadowClone(e.pawn)).Select(e => e.pawn).Distinct());
            if (!state.collapsed || state.clones.Count == 0) return;
            // A map/caravan consisting entirely of clones must retain its empty group slot.
            foreach (var group in entries.GroupBy(e => e.group).ToList())
            {
                var members = group.ToList();
                if (members.All(e => IsShadowClone(e.pawn)))
                {
                    int index = entries.IndexOf(members[0]);
                    entries[index] = new ColonistBar.Entry(null, members[0].map, members[0].group);
                }
            }
            entries.RemoveAll(e => IsShadowClone(e.pawn));
        }

        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList();
            var entries = AccessTools.Field(typeof(ColonistBar), "cachedEntries");
            // Other bar transpilers can remove the initial groups.Clear(). Hook
            // the actual entry enumerator, not the first surviving group access
            // (which may then be inside that enumeration).
            int hook = codes.FindLastIndex(c => c.Calls(AccessTools.Method(typeof(List<ColonistBar.Entry>), "GetEnumerator")));
            if (hook < 2 || !codes[hook - 1].LoadsField(entries) || codes[hook - 2].opcode != OpCodes.Ldarg_0)
                throw new InvalidOperationException("Shadow clone bar: entry enumeration hook not found.");
            hook -= 2;
            bool inserted = false;
            for (int i = 0; i < codes.Count; i++)
            {
                if (i == hook)
                {
                    var first = new CodeInstruction(OpCodes.Ldarg_0);
                    first.labels.AddRange(codes[i].labels);
                    codes[i].labels.Clear();
                    yield return first;
                    yield return new CodeInstruction(OpCodes.Ldfld, entries);
                    yield return CodeInstruction.Call(typeof(ShadowCloneBarEntriesPatch), nameof(PrepareEntries));
                    inserted = true;
                }
                yield return codes[i];
            }
            if (!inserted) throw new InvalidOperationException("Shadow clone bar: layout hook not found.");
        }
    }

    [HarmonyPatch(typeof(ColonistBar), nameof(ColonistBar.ColonistBarOnGUI))]
    internal static class ShadowCloneBarButtonPatch
    {
        private static readonly Func<ColonistBar, bool> IsVisible =
            AccessTools.MethodDelegate<Func<ColonistBar, bool>>(AccessTools.PropertyGetter(typeof(ColonistBar), "Visible"));
        public static void Postfix(ColonistBar __instance)
        {
            var state = (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_ShadowCloneBar>(Current.Game));
            if (state == null || !Find.PlaySettings.showColonistBar || !IsVisible(__instance) || state.clones.Count == 0) return;
            float bottom = __instance.DrawLocs.Count == 0 ? 70f :
                __instance.DrawLocs.Max(p => p.y) + __instance.Size.y;
            var rect = new Rect((UI.screenWidth - 190f) / 2f, bottom + 22f, 190f, 26f);
            string text = NinjutsuSystem.NinjaLocalization.T("NAR_431C2AFE15C4", state.clones.Count, (state.collapsed ? NinjutsuSystem.NinjaLocalization.T("NAR_D28DBF410357") : NinjutsuSystem.NinjaLocalization.T("NAR_C25B5BD2E181")));
            NinjaTooltip167.Region(rect, NinjutsuSystem.NinjaLocalization.T("NAR_126F50265EF4") );
            if (Event.current.type == EventType.MouseDown && Event.current.button == 1 && rect.Contains(Event.current.mousePosition))
            {
                var options = new List<FloatMenuOption>();
                int number = 0;
                foreach (Pawn clone in state.clones.Where(p => p != null && !p.Destroyed))
                {
                    Pawn target = clone;
                    options.Add(new FloatMenuOption($"{++number}. {target.LabelShort}", () => CameraJumper.TryJumpAndSelect(target)));
                }
                if (options.Count > 0) Find.WindowStack.Add(new FloatMenu(options));
                Event.current.Use();
            }
            if (Widgets.ButtonText(rect, text))
            {
                state.collapsed = !state.collapsed;
                __instance.MarkColonistsDirty();
            }
        }
    }
}
