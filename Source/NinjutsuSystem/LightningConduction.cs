using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public class LightningConductionWave:IExposable
    {
        public Pawn caster; public string ability; public float damage;
        public int paralysis,volley,limit,processed,nextTick,wetCells,fishCount;
        public int radius,depth;
        public NinjutsuCastSnapshot snapshot;
        public bool buildings;
        public List<IntVec3> frontier=new List<IntVec3>(),visited=new List<IntVec3>();
        public List<Thing> struck=new List<Thing>();
        public void ExposeData()
        {
            Scribe_References.Look(ref caster,"caster");Scribe_Values.Look(ref ability,"ability");Scribe_Values.Look(ref damage,"damage");
            Scribe_Values.Look(ref paralysis,"paralysis");Scribe_Values.Look(ref volley,"volley");Scribe_Values.Look(ref limit,"limit");
            Scribe_Values.Look(ref processed,"processed");Scribe_Values.Look(ref nextTick,"nextTick");Scribe_Values.Look(ref buildings,"buildings");
            Scribe_Values.Look(ref wetCells,"wetCells");Scribe_Values.Look(ref fishCount,"fishCount");
            Scribe_Values.Look(ref radius,"radius");Scribe_Values.Look(ref depth,"depth");
            Scribe_Deep.Look(ref snapshot,"snapshot");
            Scribe_Collections.Look(ref frontier,"frontier",LookMode.Value);Scribe_Collections.Look(ref visited,"visited",LookMode.Value);
            Scribe_Collections.Look(ref struck,"struck",LookMode.Reference);
        }
    }
    public class MapComponent_LightningConduction:MapComponent
    {
        private List<LightningConductionWave> waves=new List<LightningConductionWave>();
        public MapComponent_LightningConduction(Map map):base(map){}
        public void Begin(Pawn caster,string ability,IEnumerable<IntVec3> seeds,IEnumerable<Thing> struck,
            float damage,int paralysis,int volley,int limit,bool buildings,int radius=0)
        {
            var cells=seeds.Where(c=>c.InBounds(map)).Distinct().Take(limit).ToList();
            if(cells.Count==0||waves.Count>=32)return;
            waves.Add(new LightningConductionWave{caster=caster,ability=ability,damage=damage,paralysis=paralysis,
                volley=volley,limit=limit,buildings=buildings,frontier=cells,visited=new List<IntVec3>(cells),
                radius=radius,snapshot=BeastNinjutsuBoost.Capture(caster,ability),
                struck=struck?.ToList()??new List<Thing>(),nextTick=Find.TickManager.TicksGame+3});
        }
        public override void MapComponentTick()
        {
            int now=Find.TickManager.TicksGame;
            for(int i=waves.Count-1;i>=0;i--)
            {
                var w=waves[i];if(w.caster==null||w.caster.Destroyed){waves.RemoveAt(i);continue;}
                if(now<w.nextTick)continue;
                using var scope=BeastNinjutsuBoost.Enter(w.caster,w.ability,w.snapshot);
                w.nextTick=now+3;
                bool waterOnly=w.radius>0;
                var seen=new HashSet<IntVec3>(w.visited);var hit=new HashSet<Thing>(w.struck);
                var next=new List<IntVec3>();
                foreach(var cell in w.frontier)
                {
                    if(w.processed++>=w.limit)break;
                    if(!cell.InBounds(map)||(waterOnly&&!FiveElementUtility.IsConductiveWater(cell,map))||
                        !ElementalPressure.Touch(w.caster,ChakraNature.Lightning,cell,map,60))continue;
                    // Discover each next ring before this ring's damage destroys metal.
                    if(!waterOnly||w.depth<w.radius)
                    foreach(var n in FiveElementUtility.ConductionNeighbors(cell,map))
                        if(n.InBounds(map)&&seen.Count<w.limit&&!seen.Contains(n)&&
                            (waterOnly?FiveElementUtility.IsConductiveWater(n,map):FiveElementUtility.IsConductive(n,map)))
                        {
                            seen.Add(n);next.Add(n);
                            if(waterOnly&&Visuals215.VfxMod.ActiveAtStartup)LightningArts.DrawArc(cell.ToVector3Shifted(),n.ToVector3Shifted(),map,.58f);
                        }
                    LightningArts.EmitGroundDischarge(cell.ToVector3Shifted(),map,1.35f,w.processed%3==0);
                    TryFish(w,cell);
                    foreach(var c in GenRadial.RadialCellsAround(cell,waterOnly?.01f:1.45f,true))
                    {
                        if(!c.InBounds(map)||!ElementalPressure.Touch(w.caster,ChakraNature.Lightning,c,map,60))continue;
                        foreach(var thing in c.GetThingList(map).ToList())
                        {
                            if(LightningBatteryCharging.Eligible(w.ability)&&LightningBatteryCharging.IsBattery(thing)){if(hit.Add(thing))LightningBatteryCharging.TryCharge(w.caster,w.ability,thing,w.volley);continue;}
                            bool metal=w.buildings&&LightningArts.IsMetalBuilding(thing);
                            if((!LightningArts.CanHit(thing,w.caster)&&!metal)||ShadowCloneNinjutsuSafety.Protects(w.caster,thing)||!hit.Add(thing))continue;
                            float amount=w.damage*(metal?1.5f:1f)*(waterOnly?Mathf.Max(.55f,1f-.047f*w.depth):1f);
                            LightningArts.Strike(thing,w.caster,w.ability,amount,w.paralysis,w.ability=="NS_Kirin",.65f,w.volley);
                        }
                    }
                }
                w.visited=seen.ToList();w.struck=hit.ToList();w.frontier=next;w.depth++;
                if(next.Count==0||w.processed>=w.limit)waves.RemoveAt(i);
            }
        }
        private void TryFish(LightningConductionWave wave,IntVec3 cell)
        {
            if(!ModsConfig.OdysseyActive||cell.GetTerrain(map)?.HasTag("Water")!=true||map.waterBodyTracker==null)return;
            if(wave.wetCells++%12!=0||wave.fishCount>=24)return;
            var body=map.waterBodyTracker.WaterBodyAt(cell);
            if(body==null||!body.HasFish||body.TotallyFrozen||body.Population<1f)return;
            var species=body.CommonFishIncludingExtras.ToList();if(species.Count==0)return;
            var fish=ThingMaker.MakeThing(species.RandomElement());
            fish.stackCount=Mathf.Min(24-wave.fishCount,Mathf.Min(Mathf.FloorToInt(body.Population),Rand.RangeInclusive(1,3)));
            var landing=GenRadial.RadialCellsAround(cell,12f,true).Where(c=>c.InBounds(map)&&c.Walkable(map)&&c.GetTerrain(map)?.HasTag("Water")!=true)
                .OrderBy(c=>c.DistanceToSquared(cell)).DefaultIfEmpty(cell).First();
            int caught=fish.stackCount;
            if(!GenPlace.TryPlaceThing(fish,landing,map,ThingPlaceMode.Near)){if(!fish.Destroyed)fish.Destroy();return;}
            map.waterBodyTracker.Notify_Fished(cell,caught);wave.fishCount+=caught;
            SharedWaterVisuals.Static("WaterSplash",cell.ToVector3Shifted(),map,1.4f);
        }
        public override void ExposeData()
        {Scribe_Collections.Look(ref waves,"lightningConduction",LookMode.Deep);if(Scribe.mode==LoadSaveMode.PostLoadInit)waves=waves??new List<LightningConductionWave>();}
    }
}
