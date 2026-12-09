using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using NinjutsuSystem;

namespace SharinganCybernetics
{
    public class MapComponent_WoodForestGrowth : MapComponent
    {
        private List<WoodSaplingGrowth> saplings = new List<WoodSaplingGrowth>();
        public MapComponent_WoodForestGrowth(Map map) : base(map) { }
        public void Add(Plant plant,int delay,int level=1,string artId="SC_WoodReleaseForest")
        {var art=Mokuton.Art(artId);MokutonTreeProperties.Mark(plant,art,level);saplings.Add(new WoodSaplingGrowth{plant=plant,startTick=Find.TickManager.TicksGame+delay,growthTicks=Mathf.Max(15,Mathf.RoundToInt((art?.treeGrowthTicks??150)*(art?.At(art.chargeLevels,level)??1f)))});}
        public override void MapComponentTick()
        {
            base.MapComponentTick();
            int now = Find.TickManager.TicksGame;
            for (int i = saplings.Count - 1; i >= 0; i--)
            {
                var entry = saplings[i]; var plant = entry.plant;
                if (plant?.Spawned != true || plant.Map != map || plant.Destroyed)
                { saplings.RemoveAt(i); continue; }
                int elapsed = now - entry.startTick;
                if (elapsed < 0) continue;
                // Use real plant growth: vanilla draws a small sapling first,
                // then enlarges its canopy. Existing plants are never touched.
                plant.Growth = Mathf.Max(plant.Growth, GrowthAt(elapsed,entry.growthTicks));
                if (elapsed % 6 == 0 || elapsed >= entry.growthTicks) map.mapDrawer.MapMeshDirty(plant.Position,MapMeshFlagDefOf.Things);
                if (elapsed == 0 && ((plant.thingIDNumber&3)==0)) WoodVisuals.At(map,WoodMotion.Growth,plant.Position,.83f);
                if (elapsed >= entry.growthTicks) saplings.RemoveAt(i);
            }
        }
        public static float GrowthAt(int elapsed,int growthTicks=150) => Mathf.Lerp(.02f,1f,Mathf.Clamp01(elapsed/(float)Mathf.Max(1,growthTicks)));
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_Collections.Look(ref saplings,"woodForestSaplingGrowth",LookMode.Deep);
            if (saplings == null) saplings = new List<WoodSaplingGrowth>();
        }
    }
    public class WoodSaplingGrowth : IExposable
    {
        public Plant plant; public int startTick;public int growthTicks=150;
        public void ExposeData()
        { Scribe_References.Look(ref plant,"plant"); Scribe_Values.Look(ref startTick,"startTick");Scribe_Values.Look(ref growthTicks,"growthTicks",150); }
    }
}
