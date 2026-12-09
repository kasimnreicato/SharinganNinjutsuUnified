using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public class ElementalSteamSource:IExposable
    {
        public IntVec3 cell;public int born,lastContact;
        public const int FormationTicks=18, ExpansionTicks=240, DissipationTicks=1800;
        public float Reach(int now,float maximum)
        {
            int age=Mathf.Max(0,now-born);
            float initial=Mathf.Max(.6f,maximum*.25f);
            return age<=FormationTicks
                ?Mathf.Lerp(.6f,initial,age/(float)FormationTicks)
                :Mathf.Lerp(initial,maximum,Mathf.Clamp01((age-FormationTicks)/(float)(ExpansionTicks-FormationTicks)));
        }
        public void ExposeData(){Scribe_Values.Look(ref cell,"cell");Scribe_Values.Look(ref born,"born");Scribe_Values.Look(ref lastContact,"lastContact");}
    }
    public class ElementalSteamCloud:IExposable
    {
        public IntVec3 center,min,max;public int expires,lastBurst;
        public List<ElementalSteamSource> sources=new List<ElementalSteamSource>();
        public float Radius=>3f*Mathf.Max(6f,Mathf.Sqrt((max.x-min.x)*(max.x-min.x)+(max.z-min.z)*(max.z-min.z))+1f);
        public bool Adjacent(IntVec3 cell)
        {
            int x=Mathf.Clamp(cell.x,min.x,max.x),z=Mathf.Clamp(cell.z,min.z,max.z);
            return (cell.x-x)*(cell.x-x)+(cell.z-z)*(cell.z-z)<=4;
        }
        public void Extend(IntVec3 cell)
        {
            min=new IntVec3(Mathf.Min(min.x,cell.x),0,Mathf.Min(min.z,cell.z));
            max=new IntVec3(Mathf.Max(max.x,cell.x),0,Mathf.Max(max.z,cell.z));
            center=new IntVec3((min.x+max.x)/2,0,(min.z+max.z)/2);
        }
        public float Density(IntVec3 cell,int now)
        {
            float density=0f;
            foreach(var source in sources)
            {
                if(now-source.lastContact>=ElementalSteamSource.DissipationTicks)continue;
                float reach=source.Reach(now,Radius);
                float falloff=Mathf.Clamp01(1f-source.cell.DistanceTo(cell)/reach);
                density=Mathf.Max(density,Mathf.Pow(falloff,.7f)*Mathf.Lerp(.2f,1f,Mathf.Clamp01((now-source.born)/(float)ElementalSteamSource.FormationTicks))*Mathf.Clamp01(Mathf.Min(expires-now,source.lastContact+ElementalSteamSource.DissipationTicks-now)/(float)ElementalSteamSource.DissipationTicks));
            }
            return density;
        }
        public void ExposeData()
        {
            Scribe_Values.Look(ref center,"center");Scribe_Values.Look(ref min,"min");Scribe_Values.Look(ref max,"max");Scribe_Values.Look(ref expires,"expires");Scribe_Values.Look(ref lastBurst,"lastBurst");
            Scribe_Collections.Look(ref sources,"sources",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&(sources==null||sources.Count==0))
                sources=new List<ElementalSteamSource>{new ElementalSteamSource{cell=center,born=Find.TickManager.TicksGame-ElementalSteamSource.ExpansionTicks,lastContact=Find.TickManager.TicksGame}};
        }
    }
    public class SteamWindClearance:IExposable
    {
        public IntVec3 cell;public int tick;
        public void ExposeData(){Scribe_Values.Look(ref cell,"cell");Scribe_Values.Look(ref tick,"tick");}
    }
    public class MapComponent_ElementalSteam:MapComponent
    {
        private List<ElementalSteamCloud> clouds=new List<ElementalSteamCloud>();
        public MapComponent_ElementalSteam(Map map):base(map){}
        private int Now=>Find.TickManager.TicksGame;
        private List<SteamWindClearance> windClearance=new List<SteamWindClearance>();
        private Dictionary<IntVec3,SteamWindClearance> windIndex=new Dictionary<IntVec3,SteamWindClearance>();
        private float WindFactor(IntVec3 cell,ElementalSteamSource source)
        {
            if(!windIndex.TryGetValue(cell,out var clear))return 1f;
            if(source.lastContact<=clear.tick)return 0f;
            return Mathf.Clamp01((Now-clear.tick)/120f);
        }
        private float Density(IntVec3 cell,ElementalSteamCloud cloud)
        {
            float result=0f;
            foreach(var source in cloud.sources)
            {
                float falloff=Mathf.Clamp01(1f-source.cell.DistanceTo(cell)/source.Reach(Now,cloud.Radius));
                float fade=Mathf.Clamp01(Mathf.Min(cloud.expires-Now,source.lastContact+ElementalSteamSource.DissipationTicks-Now)/(float)ElementalSteamSource.DissipationTicks);
                result=Mathf.Max(result,Mathf.Pow(falloff,.7f)*Mathf.Lerp(.2f,1f,Mathf.Clamp01((Now-source.born)/(float)ElementalSteamSource.FormationTicks))*fade*WindFactor(cell,source));
            }
            return result;
        }
        public bool Contains(IntVec3 cell)
        {
            if (clouds.Count == 0) return false;
            int now = Now;
            foreach (var cloud in clouds)
                if (cloud.expires > now && Density(cell, cloud) > .02f) return true;
            return false;
        }
        public void Disperse(IntVec3 cell)
        {
            if(!clouds.Any(c=>c.expires>Now&&c.Density(cell,Now)>.02f))return;
            foreach(var c in GenRadial.RadialCellsAround(cell,1.5f,true))
            {
                if(!c.InBounds(map))continue;
                if(!windIndex.TryGetValue(c,out var clear))
                {
                    if(windClearance.Count>=8192)continue;
                    clear=new SteamWindClearance{cell=c};windClearance.Add(clear);windIndex[c]=clear;
                }
                clear.tick=Now;
            }
        }
        public void Contact(IntVec3 cell)
        {
            if(!cell.InBounds(map))return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SteamRainfall>(map)).Contact(cell);
            var cloud=clouds.FirstOrDefault(c=>c.expires>Now&&c.Adjacent(cell));
            if(cloud==null)
            {
                clouds.RemoveAll(c=>c.expires<=Now);
                if(clouds.Count>=64)cloud=clouds.OrderBy(c=>c.center.DistanceToSquared(cell)).First();
                else {cloud=new ElementalSteamCloud{center=cell,min=cell,max=cell,lastBurst=Now-30};clouds.Add(cloud);}
            }
            cloud.Extend(cell);
            var source=cloud.sources.FirstOrDefault(s=>s.cell==cell);
            if(source==null&&cloud.sources.Count<256){source=new ElementalSteamSource{cell=cell,born=Now};cloud.sources.Add(source);}
            if(source!=null)source.lastContact=Now;
            foreach(var other in clouds.Where(c=>c!=cloud&&c.expires>Now&&c.Adjacent(cell)).ToList())
            {
                cloud.Extend(other.min);cloud.Extend(other.max);
                foreach(var point in other.sources)
                    if(cloud.sources.Count<256&&!cloud.sources.Any(s=>s.cell==point.cell))cloud.sources.Add(point);
                clouds.Remove(other);
            }
            cloud.expires=Now+ElementalSteamSource.DissipationTicks;
            // No whole-area burst: the first wisps start at the contact itself.
            if(Now-cloud.lastBurst>=10){Burst(cloud,2);cloud.lastBurst=Now;}
        }
        private void Burst(ElementalSteamCloud cloud,int count)
        {
            FleckDef def=DefDatabase<FleckDef>.GetNamedSilentFail("NS_ElementalSteam");if(def==null)return;
            for(int i=0;i<count;i++)
            {
                if(cloud.sources.Count==0)break;
                var source=cloud.sources[(i+Now/10)%cloud.sources.Count];
                if(Now-source.lastContact>=ElementalSteamSource.DissipationTicks)continue;
                float angle=Rand.Range(0f,360f);
                Vector3 direction=Vector3Utility.HorizontalVectorFromAngle(angle);
                // Replenish advected fog only inside the expanding front. The
                // front always grows from this actual contact source; outer fog
                // cannot appear before the source's expansion reaches it.
                bool core=i%4==0;
                float reach=source.Reach(Now,cloud.Radius);
                float fraction=core?Rand.Range(0f,.18f):Mathf.Sqrt(Rand.Range(.04f,.96f));
                Vector3 p=source.cell.ToVector3Shifted()+direction*reach*fraction;
                if(!p.ToIntVec3().InBounds(map))continue;
                var data=FleckMaker.GetDataStatic(p,map,def,Rand.Range(2.4f,3.6f));
                float build=Mathf.Lerp(.25f,1f,Mathf.Clamp01((Now-source.born)/(float)ElementalSteamSource.FormationTicks));
                float fade=Mathf.Clamp01(Mathf.Min(cloud.expires-Now,source.lastContact+ElementalSteamSource.DissipationTicks-Now)/(float)ElementalSteamSource.DissipationTicks);
                float wind=WindFactor(p.ToIntVec3(),source);if(wind<=.02f)continue;
                float density=Mathf.Pow(1f-fraction,.7f);
                data.instanceColor=new Color(1f,1f,1f,density*.9f*build*fade*wind);
                data.velocity=direction*Rand.Range(.3f,.8f);
                data.rotation=angle;data.rotationRate=Rand.Range(-8f,8f);
                map.flecks.CreateFleck(data);
            }
        }
        public override void MapComponentTick()
        {
            int now = Now;
            if(now%10!=0)return;
            if(clouds.Count>0)clouds.RemoveAll(c=>c.expires<=now);
            if(windClearance.Count>0&&now%600==0){windClearance.RemoveAll(c=>now-c.tick>ElementalSteamSource.DissipationTicks);windIndex=windClearance.ToDictionary(c=>c.cell);}
            int budget=192;
            for(int k=0;k<clouds.Count;k++)
            {
                if(budget<=0)break;
                var cloud=clouds[(k+now/10)%clouds.Count];
                float age=cloud.sources.Count==0?0:cloud.sources.Max(s=>now-s.born);
                int count=Mathf.Min(budget,Mathf.CeilToInt(Mathf.Lerp(2f,Mathf.Clamp(cloud.Radius*cloud.Radius*.16f,36f,96f),Mathf.Clamp01(age/(float)ElementalSteamSource.FormationTicks))));
                Burst(cloud,count);budget-=count;cloud.lastBurst=now;
            }
            if(now%30!=0)return;
            HediffDef obscured=DefDatabase<HediffDef>.GetNamedSilentFail("NS_SteamObscured");if(obscured==null)return;
            foreach(Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                Hediff h=pawn.health.hediffSet.GetFirstHediffOfDef(obscured);
                if(pawn.Dead||!Contains(pawn.Position))
                {
                    if(h==null)continue;
                    var remaining=h.TryGetComp<HediffComp_Disappears>();
                    if(remaining!=null)remaining.ticksToDisappear-=30;
                    if(remaining==null||remaining.ticksToDisappear<=0)pawn.health.RemoveHediff(h);
                    continue;
                }
                h=h??pawn.health.AddHediff(obscured);
                var timer=h.TryGetComp<HediffComp_Disappears>();if(timer!=null)timer.ticksToDisappear=60;
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref clouds,"elementalSteamClouds",LookMode.Deep);
            Scribe_Collections.Look(ref windClearance,"steamWindClearance",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){clouds=clouds??new List<ElementalSteamCloud>();windClearance=windClearance??new List<SteamWindClearance>();windIndex=windClearance.ToDictionary(c=>c.cell);}
        }
    }
}
