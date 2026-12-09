using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public partial class MapComponent_EarthWaterArts
    {
        internal const int BoulderImpactAge=60, PrisonCloseAge=28, PrisonHoldAge=720;
        private readonly List<EarthBurst> earthBursts=new List<EarthBurst>();
        private const int SurgeTravelTicks=36;
        private static ThingDef surgeFlyer;

        internal void AddEarthBurst(Vector3 center,float scale,int seed,Vector3 direction,bool fragments,bool oneSided)
        {
            if(earthBursts.Count>=52)return;
            earthBursts.Add(new EarthBurst(center,scale,seed,direction,Find.TickManager.TicksGame,
                EarthPresentation.Surface(map,center.ToIntVec3()),fragments,oneSided));
        }

        internal void BeginEarthWall(Pawn caster,IntVec3 center)
        {
            int level=NinjutsuCastLevel.Level(caster,"NS_EarthWall");
            var cast=new EarthWaterCast
            {
                ability="NS_EarthWall",caster=caster,origin=caster.Position,target=center,
                startTick=Find.TickManager.TicksGame,earthAnimated=true,
                pressure=ElementalPressure.Strength(caster,ChakraNature.Earth)
            };
            cast.earthPlan=EarthWallGeometry.CellsForLevel(cast.origin,center,level);
            cast.earthPlan.Sort((a,b)=>WallDelay(cast,a).CompareTo(WallDelay(cast,b)));
            cast.endTick=cast.startTick+WallDelay(cast,cast.earthPlan[cast.earthPlan.Count-1])+3;
            casts.Add(cast);
        }
        private static int WallDelay(EarthWaterCast cast,IntVec3 cell)
        {
            Vector3 forward=Direction(cast),offset=(cell-cast.target).ToVector3();
            Vector3 side=new Vector3(-forward.z,0f,forward.x);
            return 19+Mathf.RoundToInt(Mathf.Abs(Vector3.Dot(offset,side))*3f+
                Mathf.Max(0f,Vector3.Dot(offset,forward))*2f);
        }
        private void TickEarthWall(EarthWaterCast cast,int age)
        {
            while(cast.earthNext<cast.earthPlan.Count)
            {
                IntVec3 cell=cast.earthPlan[cast.earthNext];
                if(age<WallDelay(cast,cell))break;
                cast.earthNext++;
                EarthStyleUtility.SpawnWallCell(map,cast.caster,cell,cast.pressure);
            }
        }
        private void DrawEarthWall(EarthWaterCast cast,int age)
        {
            Vector3 forward=Direction(cast);
            float angle=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg+90f;
            for(int i=cast.earthNext;i<cast.earthPlan.Count;i++)
            {
                IntVec3 cell=cast.earthPlan[i];
                int remaining=WallDelay(cast,cell)-age;
                if(remaining>25)break;
                if(!EarthStyleUtility.WallCellAvailable(map,cell))continue;
                Vector3 center=cell.ToVector3Shifted();
                EarthPresentation.Fissure(center,1.4f*EarthPresentation.Ease((25-remaining)/12f),angle);
                float height=1.03f*EarthPresentation.Ease((16-remaining)/16f);
                EarthPresentation.Slab(center,height,1.10f,angle,EarthPresentation.Surface(map,cell));
            }
        }

        private void PrepareEarthSurge(EarthWaterCast cast)
        {
            Vector3 direction=Direction(cast);
            float dot=Mathf.Cos(55f*Mathf.Deg2Rad);
            cast.earthAnimated=true;
            cast.earthPlan=GenRadial.RadialCellsAround(cast.origin,cast.radius,false)
                .Where(cell=>cell.InBounds(map) && Vector3.Dot((cell-cast.origin).ToVector3().normalized,direction)>=dot)
                .OrderBy(cell=>cell.DistanceToSquared(cast.origin)).ToList();
        }
        private static int SurgeArrival(EarthWaterCast cast,IntVec3 cell) =>
            Mathf.CeilToInt(cell.DistanceTo(cast.origin)*SurgeTravelTicks/Mathf.Max(.1f,cast.radius));
        private void TickEarthSurge(EarthWaterCast cast,int age)
        {
            using var direct=NinjutsuWalls204.Direct();
            while(cast.earthNext<cast.earthPlan.Count)
            {
                IntVec3 cell=cast.earthPlan[cast.earthNext];
                if(age<SurgeArrival(cast,cell))break;
                cast.earthNext++;
                if(!NinjutsuWaveSight.Clear(cast.origin,cell,map))continue;
                Vector3 vector=(cell-cast.origin).ToVector3().normalized;
                Building wall=cell.GetEdifice(map);
                bool blocked=NinjutsuWaveSight.Solid(wall);
                if(blocked)
                {
                    Vector3 face=cell.ToVector3Shifted()-vector*.51f;
                    EarthPresentation.Burst(map,face,1.42f,cast.volley^cell.GetHashCode(),-vector,oneSided:true);
                    if(EarthWaterArts.Enemy(cast.caster,wall,cast.targetThing))
                        FiveElementUtility.Hit(wall,cast.caster,cast.ability,ChakraNature.Earth,DamageDefOf.Blunt,42f,.25f,cast.volley);
                    continue;
                }
                cast.earthCells.Add(cell);
                if(!EarthPresentation.Enabled || (cast.earthNext&3)==0)
                    FleckMaker.ThrowDustPuff(cell,map,.82f);
                foreach(Thing thing in cell.GetThingList(map).ToList())
                {
                    bool wildlife=thing is Pawn wild && wild.Faction==null && wild.RaceProps.Animal;
                    if(thing.Destroyed||thing==cast.caster||(!wildlife&&!EarthWaterArts.Enemy(cast.caster,thing,cast.targetThing))||
                        (!(thing is Pawn)&&!thing.def.useHitPoints)||cast.hitIds.Contains(thing.thingIDNumber))continue;
                    cast.hitIds.Add(thing.thingIDNumber);
                    bool connected=FiveElementUtility.Hit(thing,cast.caster,cast.ability,ChakraNature.Earth,
                        DamageDefOf.Blunt,42f,thing is Pawn?.45f:.25f,cast.volley);
                    if(connected&&thing is Pawn pawn&&pawn.Spawned&&!pawn.Dead)
                        KnockUp(pawn,cast.caster,vector,Mathf.Clamp(NinjutsuCastLevel.Level(cast.caster,cast.ability),1,8));
                }
            }
        }
        private void KnockUp(Pawn pawn,Pawn caster,Vector3 direction,int level)
        {
            IntVec3 origin=pawn.Position;
            IntVec3 desired=(origin.ToVector3Shifted()+direction*(2+level/2)).ToIntVec3(), landing=origin;
            foreach(IntVec3 cell in GenSight.PointsOnLineOfSight(origin,desired))
            {
                if(cell==origin)continue;
                if(!cell.InBounds(map)||!cell.Standable(map)||NinjutsuWaveSight.Solid(cell.GetEdifice(map))||
                    cell.GetFirstPawn(map)!=null)break;
                landing=cell;
            }
            EarthPresentation.Burst(map,origin.ToVector3Shifted(),1.24f,pawn.thingIDNumber,direction);
            surgeFlyer??=DefDatabase<ThingDef>.GetNamedSilentFail("NS_EarthSurgeFlyer");
            if(surgeFlyer!=null)
            {
                PawnFlyer flyer=PawnFlyer.MakeFlyer(surgeFlyer,pawn,landing,null,null);
                if(flyer!=null)
                {
                    GenSpawn.Spawn(flyer,origin,map);
                    return;
                }
            }
            if(pawn.Spawned)
            {
                if(landing!=origin)NinjaKnockbackMovement.Move(pawn,landing);
                pawn.stances?.stunner?.StunFor(120,caster,false);
            }
        }
        private void DrawEarthSurge(EarthWaterCast cast,int age)
        {
            int quality=EarthPresentation.Quality;
            for(int i=0;i<cast.earthCells.Count;i++)
            {
                if(quality==0&&i%3==1)continue;
                IntVec3 cell=cast.earthCells[i];
                int elapsed=age-SurgeArrival(cast,cell);
                if(elapsed<0||elapsed>38)continue;
                float rise=EarthPresentation.Ease(elapsed/7f);
                float settle=1f-EarthPresentation.Ease((elapsed-10f)/28f);
                int seed=cast.volley^cell.GetHashCode();
                float height=(.48f+EarthPresentation.Unit(seed)*.52f)*rise*settle;
                Vector3 center=cell.ToVector3Shifted();
                EarthPresentation.Fissure(center,1.27f,seed%180);
                EarthPresentation.Slab(center,height,1.02f,seed%35,EarthPresentation.Surface(map,cell));
            }
        }
        private void TickEarthPrison(EarthWaterCast cast,int now)
        {
            if(cast.earthBreakTick>=0)return;
            Pawn captive=cast.targetThing as Pawn;
            bool valid=captive?.Spawned==true&&captive.Map==map&&!captive.Dead;
            if(valid)cast.target=captive.Position;
            if(!cast.impacted && valid && now-cast.startTick<PrisonCloseAge)return;
            if(!cast.impacted && valid)
            {
                cast.impacted=true;
                if(FiveElementUtility.Hit(captive,cast.caster,cast.ability,ChakraNature.Earth,
                    DamageDefOf.Blunt,12f,.15f,cast.volley)&&!captive.Dead)
                    FiveElementUtility.AddStatus(captive,"NS_EarthPrison",PrisonHoldAge,1f,cast.caster);
            }
            if(valid&&EarthWaterArts.Has(captive,"NS_EarthPrison")&&now<cast.endTick-28)return;
            cast.earthBreakTick=now;
            cast.endTick=now+28;
            EarthPresentation.Burst(map,cast.target.ToVector3Shifted(),1.68f,cast.volley,Vector3.zero);
        }
        private void DrawEarthPrison(EarthWaterCast cast,int age,int now)
        {
            Vector3 center=cast.target.ToVector3Shifted();
            int surface=EarthPresentation.Surface(map,cast.target);
            int count=8+Mathf.Clamp(cast.snapshot?.level??1,1,5);
            float fracture=cast.earthBreakTick<0?0f:EarthPresentation.Ease((now-cast.earthBreakTick)/27f);
            for(int i=0;i<count;i++)
            {
                float angle=i*360f/count;
                Vector3 offset=Vector3Utility.HorizontalVectorFromAngle(angle);
                float rise=EarthPresentation.Ease((age-4-(i%5)*2)/13f);
                float close=EarthPresentation.Ease((age-13-(i%5)*2)/7f);
                Vector3 pos=center+offset*(.91f-.23f*close+.35f*fracture);
                EarthPresentation.Fissure(pos,1.12f*EarthPresentation.Ease(age/11f),angle);
                EarthPresentation.Slab(pos,rise*(1f-fracture)*(.86f+.12f*close),.58f,
                    angle*.18f+fracture*17f,surface);
            }
        }
        private void DrawEarthBoulder(EarthWaterCast cast,int age)
        {
            Vector3 center=cast.target.ToVector3Shifted();
            float growth=CastRadius(cast,4.5f)/4.5f;
            float progress=Mathf.Clamp01(age/(float)BoulderImpactAge);
            int surface=EarthPresentation.Surface(map,cast.target);
            if(cast.impacted)
            {
                for(int i=0;i<6;i++)
                {
                    Vector3 offset=Vector3Utility.HorizontalVectorFromAngle(i*60f);
                    EarthPresentation.Fissure(center+offset*growth,2.4f*growth,i*60f);
                }
                return;
            }
            EarthPresentation.Shadow(center,Mathf.Lerp(.65f,2.55f,progress)*growth,.27f+progress*.53f);
            if(age<11)return;
            float fall=Mathf.Clamp01((age-11f)/(BoulderImpactAge-11));
            Vector3 at=BoulderPosition(cast,age);
            at.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            EarthPresentation.Rock(at,4.25f*growth,3.94f*growth,27f-fall*93f,surface);
        }
        private static Vector3 BoulderHeightOffset(int age)
        {
            float fall=Mathf.Clamp01((age-11f)/(BoulderImpactAge-11));
            return Vector3.forward*(1f-fall*fall)*8.8f;
        }
        private static Vector3 BoulderPosition(EarthWaterCast cast,int age)
        {
            float pushed=cast.boulderRepelAge<0?1f:
                Mathf.Clamp01((age-cast.boulderRepelAge)/(float)(BoulderImpactAge-cast.boulderRepelAge));
            return cast.target.ToVector3Shifted()+BoulderHeightOffset(age)+cast.boulderRepelOffset*(1f-pushed);
        }
        internal void RecordEarthFistImpact(Pawn caster,IntVec3 cell)
        {
            if(!EarthPresentation.Enabled||!cell.InBounds(map))return;
            EarthWaterCast armor=casts.Find(c=>c.ability=="NS_EarthFist"&&c.caster==caster);
            if(armor!=null){armor.earthBreakTick=Find.TickManager.TicksGame;armor.target=cell;}
            Vector3 direction=(cell-caster.Position).ToVector3().normalized;
            EarthPresentation.Burst(map,cell.ToVector3Shifted(),1.65f,caster.thingIDNumber,direction);
        }
        private void DrawEarthFist(EarthWaterCast cast,int age,int now)
        {
            Pawn pawn=cast.caster;
            if(pawn?.Spawned!=true||pawn.Map!=map||pawn.Position.Fogged(map)||pawn.Downed)return;
            Vector3 center=pawn.DrawPos;
            center.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            float attack=cast.earthBreakTick<0?0f:1f-EarthPresentation.Ease((now-cast.earthBreakTick)/14f);
            Vector3 forward=pawn.Rotation.FacingCell.ToVector3();
            if(attack>0f&&cast.target!=pawn.Position)forward=(cast.target-pawn.Position).ToVector3().normalized;
            Vector3 side=new Vector3(forward.z,0f,-forward.x);
            int surface=EarthPresentation.Surface(map,pawn.Position),count=EarthPresentation.Quality==0?2:3;
            for(int hand=-1;hand<=1;hand+=2)for(int i=0;i<count;i++)
            {
                float rise=EarthPresentation.Ease((age-i*4)/9f)*EarthPresentation.Ease((cast.endTick-now)/18f);
                float fraction=(i+1f)/count;
                Vector3 at=center+side*hand*(.20f+fraction*.17f)+forward*(.08f+fraction*(.22f+(hand==1?attack*.61f:0f)));
                EarthPresentation.Rock(at,(.20f+fraction*.20f)*rise,(.22f+fraction*.17f)*rise,
                    11f*hand+i*15f,surface,true);
            }
        }
    }
}
