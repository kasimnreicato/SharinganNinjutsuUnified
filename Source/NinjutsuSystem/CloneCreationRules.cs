using System.Linq;
using Verse;

namespace NinjutsuSystem
{
    public static class CloneCreationRules
    {
        public static bool IsCreation(string id) => id=="NS_ShadowClone" || id=="NS_MultiShadowClone" || id=="NS_WaterClone" || id=="SC_WoodClone";
        public static bool IsWoodClone(Pawn pawn) =>
            pawn?.health?.hediffSet?.hediffs.Any(h=>h.def.defName=="SC_WoodCloneHediff")==true;
        public static bool IsTemporaryClone(Pawn pawn) => CloneTacticsPolicy.IsClone(pawn) ||
            pawn?.health?.hediffSet?.hediffs.Any(h=>h.TryGetComp<HediffComp_ShadowClone>()!=null || h.def.defName=="SC_WoodCloneHediff")==true;
        public static bool Allowed(Pawn pawn,string id) => !IsCreation(id) || !IsTemporaryClone(pawn);
    }
}
