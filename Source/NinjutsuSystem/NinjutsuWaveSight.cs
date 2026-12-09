using RimWorld;
using Verse;
namespace NinjutsuSystem
{
    internal static class NinjutsuWaveSight
    {
        internal static bool Solid(Building building) => building!=null && building.def.fillPercent>=.95f &&
            !(building is Building_Door door && door.Open);
        internal static bool Clear(IntVec3 origin,IntVec3 destination,Map map)
        {
            if(map==null||!origin.InBounds(map)||!destination.InBounds(map))return false;
            // Native LineOfSight tests its opaque grid before calling a validator.
            // Walk the same ray ourselves so foliage cannot punch holes in a broad wave.
            foreach(IntVec3 cell in GenSight.PointsOnLineOfSight(origin,destination))
                if(cell!=origin&&cell!=destination&&Solid(cell.GetEdifice(map)))return false;
            return true;
        }
    }
}
