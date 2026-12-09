using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // A map tick is independent of Pawn/Projectile legacy Tick overrides in 1.6.
    public class MapComponent_RinneganGuardVisuals : MapComponent
    {
        private static readonly System.Lazy<bool> projectileIndexComplete = new System.Lazy<bool>(() =>
            DefDatabase<ThingDef>.AllDefsListForReading.All(def =>
                !typeof(Projectile).IsAssignableFrom(def.thingClass) ||
                (ThingRequestGroup.Projectile.Includes(def) && ListerThings.EverListable(def, ListerThingsUse.Global))));
        private sealed class Ring { public IntVec3 center; public int born; }
        private readonly List<Ring> rings = new List<Ring>();
        public MapComponent_RinneganGuardVisuals(Map map) : base(map) { }
        public void Burst(IntVec3 center) => rings.Add(new Ring { center = center, born = Find.TickManager.TicksGame });
        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now % 5 == 0 && (!projectileIndexComplete.Value ||
                map.listerThings.ThingsInGroup(ThingRequestGroup.Projectile).Count != 0))
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.ToList())
                    if (RinneganUtility.HasShinraGuard(pawn)) RinneganUtility.TryAutoShinra(pawn);
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                Ring ring = rings[i]; int age = now - ring.born;
                if (age > 30) { rings.RemoveAt(i); continue; }
                if (age % 3 != 0) continue;
                float radius = Mathf.Lerp(0.4f, 4.5f, age / 30f);
                FleckDef air = DefDatabase<FleckDef>.GetNamedSilentFail("NS_WindFlowAir");
                for (int j = 0; j < 36; j++)
                {
                    float angle = j * Mathf.PI * 2f / 36f;
                    Vector3 direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    Vector3 pos = ring.center.ToVector3Shifted() + direction * radius;
                    if (!pos.ToIntVec3().InBounds(map)) continue;
                    if (air != null)
                    {
                        FleckCreationData data = FleckMaker.GetDataStatic(pos, map, air, 0.65f);
                        data.instanceColor = new Color(0.9f, 0.95f, 1f, 0.65f);
                        data.velocity = direction * 2f;
                        map.flecks.CreateFleck(data);
                    }
                    if (j % 3 == 0) FleckMaker.ThrowDustPuff(pos, map, 0.55f);
                }
            }
        }
    }
}
