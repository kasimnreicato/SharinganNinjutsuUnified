using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjutsuDestruction
    {
        public static bool IsWall(Thing thing)=>thing is Building&&
            (thing is Building_Door||thing is Building_WaterWall||thing is Building_EarthStyleWall||
             thing.def.building?.isNaturalRock==true||
             thing.def.holdsRoof&&thing.def.passability==Traversability.Impassable&&thing.def.Fillage==FillCategory.Full);
        public static bool IsEquipment(Thing thing)=>thing is Apparel||
            !(thing is Corpse)&&thing?.def.category==ThingCategory.Item&&thing.def.IsWeapon;
        // Called only by a confirmed jutsu damage entry or an offensive effect.
        // Normal combat, construction, material costs and clone cleanup keep
        // their own lifecycle, rather than intercepting every Thing.Destroy.
        public static bool Allows(Thing thing)
        {
            if(thing==null)return true;
            var settings=NinjutsuBalance.S;
            if((thing is Corpse||thing is Pawn p&&p.Dead)&&!settings.allowCorpseDestruction)return false;
            if(IsEquipment(thing)&&!settings.allowEquipmentDestruction)return false;
            if(thing is Building&&!settings.allowBuildingDamage214)return false;
            return !IsWall(thing)||settings.allowWallDestruction;
        }
        public static bool TryDestroy(Thing thing,DestroyMode mode)
        {
            if(thing==null||thing.Destroyed||!Allows(thing))return false;
            thing.Destroy(mode);return thing.Destroyed;
        }
    }

    [HarmonyPatch(typeof(FireUtility),nameof(FireUtility.TryAttachFire))]
    internal static class NinjaProtectedTargetIgnition
    {
        private static bool Prefix(Thing t,Thing instigator)=>NinjutsuDestruction.Allows(t)||
            !(NinjutsuNonlethal.Active||NinjutsuAsh.Active||NinjutsuWalls204.Active||NinjutsuNonlethal.Marked(instigator));
    }
}
