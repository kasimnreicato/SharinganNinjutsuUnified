using System.Linq;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // Same vanilla ash used by fire-style ninjutsu, with propagation disabled for a strictly bounded attack footprint.
    internal static class SusanooScorch
    {
        private static ThingDef ash;
        internal static void Leave(IntVec3 cell,Map map)
        {
            if(map==null||!cell.InBounds(map)||!cell.Walkable(map)||cell.GetTerrain(map)?.IsWater==true)return;
            ash=ash??DefDatabase<ThingDef>.GetNamedSilentFail("Filth_Ash");
            if(ash==null||cell.GetThingList(map).Any(t=>t.def==ash))return;
            FilthMaker.TryMakeFilth(cell,map,ash,1,FilthSourceFlags.None,shouldPropagate:false);
        }
    }
}