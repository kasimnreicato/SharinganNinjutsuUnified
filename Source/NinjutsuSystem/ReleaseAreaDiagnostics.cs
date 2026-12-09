using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Explicit isolated integration checks; never writes a colony save.
    public sealed class MapComponent_ReleaseAreaDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed;
        private readonly Dictionary<Thing, IntVec3> displaced = new Dictionary<Thing, IntVec3>();
        private readonly Dictionary<IntVec3, TerrainDef> terrain = new Dictionary<IntVec3, TerrainDef>();
        private readonly HashSet<Thing> originals = new HashSet<Thing>();
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        public MapComponent_ReleaseAreaDiagnostics(Map map) : base(map) { }
        public override void MapComponentUpdate()
        {
            if (ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !NinjutsuSystem.NinjaLaunchArguments216.Passed("release-readiness-test") || Find.CurrentMap != map ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase)) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 10f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true; Find.TickManager.Pause();
            Log.Message("[ReleaseReadinessArea] BEGIN moving fire band coverage and actual far-range hit; isolated; no save writes.");
            try
            {
                TestGeometry(Vector3.right, "axis");
                TestGeometry(new Vector3(1f, 0f, 1f).normalized, "diagonal");
                List<IntVec3> edge = FireStreamCells.Band(map, new IntVec3(1, 0, 1), Vector3.left, .5f, 90f, 20.28f).ToList();
                Check(edge.All(c => c.InBounds(map)) && edge.Distinct().Count() == edge.Count,
                    "map-edge band clipped without duplicate cells", $"count={edge.Count}");
                Check(!FireStreamCells.Band(map, map.Center, Vector3.right, 100f, 90f, 20f).Any(),
                    "expired band enumerates nothing", "tail has passed end");
                int stripCount = FireStreamCells.Band(map, map.Center, Vector3.right, 60f, 70f, 15.88f).Count();
                int oldCount = GenRadial.NumCellsInRadius(75f);
                Check(stripCount < oldCount / 4, "late fire stream scans fewer candidate cells",
                    $"band={stripCount}; prior radial reference={oldCount}; fewer={(1f-stripCount/(float)oldCount)*100f:0.#}%");
                TestFarHit();
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                foreach (Thing thing in map.listerThings.AllThings.ToList())
                    if (originals.Count > 0 && !originals.Contains(thing) && !thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
                foreach (var entry in terrain) map.terrainGrid.SetTerrain(entry.Key, entry.Value);
                foreach (var entry in displaced)
                    if (!entry.Key.Destroyed && !entry.Key.Spawned) GenSpawn.Spawn(entry.Key, entry.Value, map, WipeMode.Vanish);
                Find.TickManager.Pause();
                Log.Message($"[ReleaseReadinessArea] SUMMARY pass={passed} fail={failed}; fixtures restored; no colony save written.");
            }
        }
        private void TestGeometry(Vector3 direction, string label)
        {
            const float front = 30f, width = 12f, maximum = 40f;
            IntVec3 origin = map.Center;
            Func<IntVec3, bool> relevant = c =>
            {
                Vector3 v = (c-origin).ToVector3();
                float along = Vector3.Dot(v, direction);
                return along >= 19f && along <= front && (v-direction*along).magnitude <= .28f+width*along/maximum;
            };
            HashSet<IntVec3> baseline = new HashSet<IntVec3>(GenRadial.RadialCellsAround(origin, front+width, true)
                .Where(c => c.InBounds(map) && relevant(c)));
            HashSet<IntVec3> current = new HashSet<IntVec3>(FireStreamCells.Band(map, origin, direction, 19f, front, .28f+width).Where(relevant));
            Check(current.SetEquals(baseline), $"{label} stream keeps prior damage and visual coverage", $"covered={current.Count}");
        }
        private void TestFarHit()
        {
            IntVec3 origin = IntVec3.Invalid;
            // Wild animals can be temporarily displaced; protected actors and structures cannot.
            // Cache occupied rectangles so a dense candidate search does not rescan every arena cell.
            List<CellRect> protectedAreas = map.listerThings.AllThings
                .Where(t => t.Spawned && (t is Pawn pawn && !(pawn.Faction == null && pawn.RaceProps.Animal) ||
                    t is Corpse || t is Building && !(t is Mineable)))
                .Select(t => t.OccupiedRect()).ToList();
            for (int z = 24; z < map.Size.z-24 && !origin.IsValid; z++)
                for (int x = 10; x < map.Size.x-96; x++)
                {
                    CellRect area = new CellRect(x, z-22, 94, 45);
                    if (protectedAreas.Any(p => p.minX <= area.maxX && p.maxX >= area.minX &&
                        p.minZ <= area.maxZ && p.maxZ >= area.minZ)) continue;
                    origin = new IntVec3(x+2, 0, z);
                    foreach (Thing thing in map.listerThings.AllThings) originals.Add(thing);
                    foreach (IntVec3 cell in area)
                    {
                        terrain[cell] = cell.GetTerrain(map);
                        foreach (Thing thing in cell.GetThingList(map).ToList())
                        { displaced[thing] = thing.Position; thing.DeSpawn(DestroyMode.Vanish); }
                        map.terrainGrid.SetTerrain(cell, TerrainDefOf.Soil);
                    }
                    break;
                }
            if (!origin.IsValid) { Check(false, "far-range arena", "no safe 94 by 45 disposable area"); return; }
            Pawn caster = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn:true, canGeneratePawnRelations:false, forceNoIdeo:true, forceNoGear:true));
            GenSpawn.Spawn(caster, origin, map, WipeMode.Vanish);
            HediffComp_ChakraAffinity affinity = ChakraAffinityUtility.Ensure(caster);
            affinity.initialized = true; affinity.noChakra = false; affinity.primary = 0; affinity.innate = new List<int>{0};
            IntVec3 target = origin + new IntVec3(80, 0, 0);
            Thing wall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.WoodLog);
            GenSpawn.Spawn(wall, target, map, WipeMode.Vanish);
            int before = wall.HitPoints;
            MapComponent_NinjutsuEffects effects = map.GetComponent<MapComponent_NinjutsuEffects>();
            Type streamType = typeof(MapComponent_NinjutsuEffects).GetNestedType("FireStream", BindingFlags.NonPublic);
            object stream = Activator.CreateInstance(streamType, true);
            Action<string,object> set = (name,value) => streamType.GetField(name).SetValue(stream,value);
            set("caster",caster); set("origin",origin); set("direction",Vector3.right);
            set("maxDistance",90f); set("front",80f); set("endHalfWidth",20f);
            set("speed",.38f); set("tail",11f); set("damage",20f); set("mastery",1f);
            bool alive = (bool)typeof(MapComponent_NinjutsuEffects).GetMethod("TickStream", Private).Invoke(effects,new[]{stream});
            HashSet<IntVec3> hit = (HashSet<IntVec3>)streamType.GetField("hit").GetValue(stream);
            Check(alive && hit.Contains(target) && (wall.Destroyed || wall.HitPoints < before),
                "actual fire damage reaches beyond vanilla radial table", $"target=80 cells; scan reference=100.38>{GenRadial.MaxRadialPatternRadius:0.##}; hp={wall.HitPoints}/{before}");
            Check(target.GetThingList(map).OfType<Fire>().Any(), "far fire band leaves native burning fire", $"target={target}");
        }
        private void Check(bool pass, string name, string detail)
        { if (pass) passed++; else failed++; Log.Message($"[ReleaseReadinessArea] {(pass?"PASS":"FAIL")} {name}: {detail}"); }
    }
}
