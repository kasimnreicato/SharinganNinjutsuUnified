using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace SharinganCybernetics
{
    public static class NinjaFamilySave190
    {
        // Some generation/relationship mods leave a live parent object referenced
        // by a ninja but outside every saved holder. Register it before WorldPawns
        // writes its collections, so the relation and the actual pawn save together.
        public static int PreserveFamilyOf(Pawn root)
        {
            if (root?.relations == null || CloneOrganSafety189.IsClone(root) || Find.WorldPawns == null) return 0;
            int kept = 0;
            var visited = new HashSet<Pawn> { root };
            var queue = new Queue<Pawn>(); queue.Enqueue(root);
            while (queue.Count > 0)
            {
                Pawn current = queue.Dequeue();
                if (current.relations == null) continue;
                foreach (var relation in current.relations.DirectRelations.ToArray())
                {
                    Pawn other = relation.otherPawn;
                    if (other == null || !visited.Add(other) || other.Destroyed || CloneOrganSafety189.IsClone(other)) continue;
                    // Pawns inside a map, corpse, caravan or other owning container
                    // are already deep-saved there; never move them into WorldPawns.
                    if (!other.Spawned && other.MapHeld == null && other.ParentHolder == null && !Find.WorldPawns.Contains(other))
                    {
                        Find.WorldPawns.PassToWorld(other, PawnDiscardDecideMode.KeepForever);
                        kept++;
                    }
                    queue.Enqueue(other);
                }
            }
            return kept;
        }
        public static void BeforeSave()
        {
            if (Scribe.mode != LoadSaveMode.Saving || Find.WorldPawns == null) return;
            var roots = Find.WorldPawns.AllPawnsAliveOrDead.ToList();
            if (Find.Maps != null)
                foreach (Map map in Find.Maps) roots.AddRange(map.mapPawns.AllPawns);
            foreach (Pawn pawn in roots.Distinct().Where(p => NinjaClanPawns.Training(p) != null)) PreserveFamilyOf(pawn);
        }
    }

    [HarmonyPatch(typeof(WorldPawns), nameof(WorldPawns.ExposeData))]
    internal static class NinjaFamilySavePatch190
    {
        private static void Prefix() => NinjaFamilySave190.BeforeSave();
    }
}
