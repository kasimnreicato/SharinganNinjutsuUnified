using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    /// <summary>
    /// Optional, reflection-only adapters for digital storage mods. No storage mod is a hard dependency.
    /// The adapters only expose inventories that the provider reports as online and extractable.
    /// </summary>
    internal static class OptionalStorageBridge
    {
        private sealed class Adapter
        {
            public Type componentType;
            public MethodInfo items;
            public MethodInfo isProtected;
            public MethodInfo available;
            public PropertyInfo networks;
            public PropertyInfo extractableNetworks;
            public PropertyInfo storedItems;
            public PropertyInfo canExtract;
            public MethodInfo takeItems;
            public MethodInfo itemInNetwork;
            public MethodInfo getComponent;
        }

        private static Adapter ae;
        private static Adapter matter;
        private static bool aeWarned;
        private static bool matterWarned;
        private static MethodInfo inventoryJob;
        private static bool inventoryResolved,aeResolved,matterResolved;

        public static Job InventoryJob(Pawn pawn, ThingDef def, int count)
        {
            if (pawn?.Map == null || def == null || count <= 0) return null;
            // Mods are loaded before pawn work starts. Cache an absent provider
            // too: AccessTools.TypeByName falls back to enumerating every type
            // in every loaded assembly when AE is not installed (normal on 1.6).
            if(!inventoryResolved)
            {
                inventoryResolved=true;
                var type=AccessTools.TypeByName("AENetwork.StorageAccess");
                if(type!=null)inventoryJob=AccessTools.Method(type,"CreateInventoryJob",new[]{typeof(Pawn),typeof(ThingDef),typeof(int)});
            }
            if (inventoryJob == null) return null;
            try { return inventoryJob.Invoke(null, new object[] { pawn, def, count }) as Job; }
            catch (Exception e)
            {
                if (!aeWarned) { aeWarned = true; Log.Warning("[NinjutsuSystem] AE inventory access unavailable: " + e.GetBaseException().Message); }
                return null;
            }
        }

        private static object Component(Map map, Adapter adapter)
        {
            if (map == null || adapter?.componentType == null) return null;
            if(adapter.getComponent==null)adapter.getComponent=typeof(Map).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(m => m.Name == "GetComponent" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0)?.MakeGenericMethod(adapter.componentType);
            return adapter.getComponent?.Invoke(map, null);
        }

        private static Adapter ResolveAE()
        {
            if (aeResolved) return ae;
            aeResolved=true;
            Type type = AccessTools.TypeByName("AENetwork.NetworkMap");
            if (type == null) return null;
            ae = new Adapter
            {
                componentType = type,
                items = AccessTools.Method(type, "Items", new[] { typeof(Thing) }),
                isProtected = AccessTools.Method(type, "IsProtected", new[] { typeof(Thing) }),
                available = type.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
                    .FirstOrDefault(m => m.Name == "Available" && m.GetParameters().Length == 2)
            };
            return ae;
        }

        private static Adapter ResolveMatter()
        {
            if (matterResolved) return matter;
            matterResolved=true;
            Type component = AccessTools.TypeByName("SK_Matter_Network.NetworksMapComponent");
            Type network = AccessTools.TypeByName("SK_Matter_Network.DataNetwork");
            if (component == null || network == null) return null;
            matter = new Adapter
            {
                componentType = component,
                networks = AccessTools.Property(component, "Networks"),
                extractableNetworks = AccessTools.Property(component, "ExtractionEnabledNetworks"),
                storedItems = AccessTools.Property(network, "StoredItems"),
                canExtract = AccessTools.Property(network, "CanExtractItems"),
                takeItems = AccessTools.Method(network, "TryTakeItems"),
                itemInNetwork = AccessTools.Method(network, "ItemInNetwork", new[] { typeof(Thing) })
            };
            return matter;
        }

        private static IEnumerable<Thing> Enumerate(object value)
        {
            return value is IEnumerable enumerable
                ? enumerable.Cast<object>().OfType<Thing>()
                : Enumerable.Empty<Thing>();
        }

        public static List<Thing> AEItems(Map map, ThingDef def)
        {
            var adapter = ResolveAE();
            if (adapter == null) return new List<Thing>();
            try
            {
                object network = Component(map, adapter);
                if (network == null || adapter.items == null) return new List<Thing>();
                return Enumerate(adapter.items.Invoke(network, new object[] { null }))
                    .Where(t => t != null && !t.Destroyed && t.stackCount > 0 && t.def == def &&
                        (adapter.isProtected == null || !(bool)adapter.isProtected.Invoke(network, new object[] { t })) &&
                        AEAvailable(network, adapter, t) > 0)
                    .Distinct().ToList();
            }
            catch (Exception e)
            {
                if (!aeWarned) { aeWarned = true; Log.Warning("[NinjutsuSystem] AE Network inventory bridge unavailable: " + e.GetBaseException().Message); }
                return new List<Thing>();
            }
        }

        private static int AEAvailable(object network, Adapter adapter, Thing item)
        {
            if (adapter.available == null) return Math.Max(0, item.stackCount);
            try { return Convert.ToInt32(adapter.available.Invoke(network, new object[] { item, null })); }
            catch { return 0; }
        }

        public static List<object> MatterNetworks(Map map)
        {
            var adapter = ResolveMatter();
            if (adapter == null) return new List<object>();
            try
            {
                object component = Component(map, adapter);
                if (component == null) return new List<object>();
                object active = adapter.extractableNetworks?.GetValue(component) ?? adapter.networks?.GetValue(component);
                if (active is not IEnumerable enumerable) return new List<object>();
                return enumerable.Cast<object>().Where(n => n != null &&
                    (adapter.canExtract == null || (bool)adapter.canExtract.GetValue(n))).Distinct().ToList();
            }
            catch (Exception e)
            {
                if (!matterWarned) { matterWarned = true; Log.Warning("[NinjutsuSystem] Matter Network inventory bridge unavailable: " + e.GetBaseException().Message); }
                return new List<object>();
            }
        }

        public static List<Thing> MatterItems(object network, ThingDef def)
        {
            var adapter = ResolveMatter();
            if (adapter == null || network == null || adapter.storedItems == null) return new List<Thing>();
            try { return Enumerate(adapter.storedItems.GetValue(network)).Where(t => !t.Destroyed && t.stackCount > 0 && t.def == def).Distinct().ToList(); }
            catch (Exception e)
            {
                if (!matterWarned) { matterWarned = true; Log.Warning("[NinjutsuSystem] Matter Network inventory bridge unavailable: " + e.GetBaseException().Message); }
                return new List<Thing>();
            }
        }

        public static bool TryTakeMatter(Map map, object network, ThingDef def, int count, out List<Thing> taken)
        {
            taken = new List<Thing>();
            var adapter = ResolveMatter();
            if (adapter == null || network == null || adapter.takeItems == null || def == null || count <= 0) return false;
            try
            {
                var filter = new ThingFilter();
                filter.SetAllow(def, true);
                object[] args = { filter, count, taken };
                bool success = (bool)adapter.takeItems.Invoke(network, args);
                taken = args[2] as List<Thing> ?? taken;
                if (success && taken.Sum(t => t?.stackCount ?? 0) >= count) return true;
                foreach (Thing thing in taken.ToList()) RestoreToMap(thing, null, map?.Center ?? IntVec3.Invalid, map);
                taken.Clear();
                return false;
            }
            catch (Exception e)
            {
                if (!matterWarned) { matterWarned = true; Log.Warning("[NinjutsuSystem] Matter Network extraction bridge unavailable: " + e.GetBaseException().Message); }
                return false;
            }
        }

        public static bool IsMatterItem(Map map, Thing item)
        {
            var adapter = ResolveMatter();
            if (adapter == null || adapter.itemInNetwork == null || item == null) return false;
            try
            {
                foreach (object network in MatterNetworks(map))
                    if ((bool)adapter.itemInNetwork.Invoke(network, new object[] { item })) return true;
            }
            catch { }
            return false;
        }

        public static bool IsAEItem(Map map, Thing item)
        {
            var adapter = ResolveAE();
            if (adapter == null || item == null) return false;
            try { return AEItems(map, item.def).Contains(item); }
            catch { return false; }
        }

        public static Thing SplitAndDetach(Thing source, int count, out ThingOwner originalOwner, out IntVec3 originalCell)
        {
            originalOwner = source?.holdingOwner;
            originalCell = source?.Spawned == true ? source.Position : IntVec3.Invalid;
            Thing split = source?.SplitOff(count);
            if (split == null) return null;
            split.holdingOwner?.Remove(split);
            if (split.Spawned) split.DeSpawn();
            return split;
        }

        public static bool RestoreToMap(Thing item, ThingOwner originalOwner, IntVec3 originalCell, Map map)
        {
            if (item == null || item.Destroyed) return true;
            if (item.Spawned) item.DeSpawn();
            if (originalOwner != null)
            {
                if (item.holdingOwner != null && item.holdingOwner != originalOwner) item.holdingOwner.Remove(item);
                if (item.holdingOwner == originalOwner || originalOwner.TryAdd(item, false)) return true;
            }
            if (map == null || !originalCell.IsValid) return false;
            return GenPlace.TryPlaceThing(item, originalCell, map, ThingPlaceMode.Near);
        }
    }
}
