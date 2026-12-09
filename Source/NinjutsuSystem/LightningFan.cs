using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed partial class MapComponent_LightningArts
    {
        private const string FanId = "NS_FalseDarkness";
        private List<LightningFanCast> fans = new List<LightningFanCast>();

        internal bool TryBeginGroundContact(Pawn caster, IntVec3 aim)
        {
            var trail=new List<IntVec3>();
            foreach(IntVec3 cell in GenSight.PointsOnLineOfSight(caster.Position,aim))
            {
                if(cell==caster.Position)continue;
                if(!cell.InBounds(map))break;
                trail.Add(cell);
                Building edifice=cell.GetEdifice(map);
                bool wall=edifice!=null&&edifice.def.fillPercent>=.9f;
                bool water=!wall&&FiveElementUtility.IsConductiveWater(cell,map);
                if(!wall&&!water)continue;
                for(int i=0;i<trail.Count;i++) ScheduleNode(trail[i].ToVector3Shifted(),.95f,i*2,false);
                if(water)groundNodes.Add(new LightningGroundNode
                {
                    position=cell.ToVector3Shifted(),scale=1.8f,flash=true,
                    spawnTick=Find.TickManager.TicksGame+(trail.Count-1)*2,
                    waterCaster=caster,volley=LightningBatteryCharging.Volley(caster),
                    snapshot=BeastNinjutsuBoost.Capture(caster,"NS_GroundLightning")
                });
                else if(cell==aim)
                    FiveElementUtility.Hit(edifice,caster,"NS_GroundLightning",ChakraNature.Lightning,
                        DamageDefOf.Burn,24f,.10f,LightningBatteryCharging.Volley(caster));
                return true;
            }
            return false;
        }

        internal void BeginLightningFan(Pawn caster, IntVec3 aim, Thing target)
        {
            float range = LightningArts.FalseDarknessLength(caster,aim);
            if (range < .01f) return;
            fans.Add(new LightningFanCast
            {
                caster=caster,target=target,origin=caster.Position,range=range,
                direction=(aim-caster.Position).ToVector3().Yto0().normalized,
                volley=LightningBatteryCharging.Volley(caster),count=4+LightningArts.Level(caster,FanId),
                snapshot=BeastNinjutsuBoost.Capture(caster,FanId),nextTick=Find.TickManager.TicksGame
            });
        }

        private void TickLightningFans()
        {
            if (fans.Count == 0) return;
            int now=Find.TickManager.TicksGame;
            for(int i=fans.Count-1;i>=0;i--)
            {
                LightningFanCast fan=fans[i];
                if(fan.caster==null||fan.caster.Destroyed||fan.index>=fan.count)
                {fans.RemoveAt(i);continue;}
                if(now<fan.nextTick)continue;
                using var scope=BeastNinjutsuBoost.Enter(fan.caster,FanId,fan.snapshot);
                StrikeFanBand(fan);
                fan.index++;
                fan.nextTick=now+12;
            }
        }

        private void StrikeFanBand(LightningFanCast fan)
        {
            float lower=fan.range*fan.index/fan.count;
            float upper=fan.range*(fan.index+1)/fan.count;
            Vector3 origin=fan.origin.ToVector3Shifted();
            float angle=fan.index==fan.count-1?0f:(fan.index%2==0?-1f:1f)*(6f+fan.index%3*8f);
            IntVec3 landing=(origin+Quaternion.AngleAxis(angle,Vector3.up)*fan.direction*upper).ToIntVec3();
            if(!landing.InBounds(map))landing=(origin+fan.direction*upper).ToIntVec3();
            if(landing.InBounds(map)) LightningArts.NativeBolt(landing,map);

            var metal=new List<IntVec3>();
            foreach(IntVec3 cell in GenRadial.RadialCellsAround(fan.origin,upper,false))
            {
                if(!cell.InBounds(map))continue;
                Vector3 offset=(cell-fan.origin).ToVector3();
                if(offset.magnitude<=lower||Vector3.Dot(offset.normalized,fan.direction)<LightningArts.FalseDarknessConeDot)continue;
                if(!ElementalPressure.Touch(fan.caster,ChakraNature.Lightning,cell,map,60))continue;
                if(FiveElementUtility.IsMetal(cell,map)&&!FiveElementUtility.IsConductiveWater(cell,map))metal.Add(cell);
                foreach(Pawn pawn in cell.GetThingList(map).OfType<Pawn>().ToList())
                {
                    if(!LightningArts.CanHit(pawn,fan.caster,fan.target)||!fan.struck.Add(pawn))continue;
                    LightningArts.Strike(pawn,fan.caster,FanId,38f,210,false,.65f,fan.volley);
                }
            }
            if(!landing.InBounds(map))return;
            LightningArts.Conduct(fan.caster,FanId,metal,fan.struck,18f,150,fan.volley,180,false);
            LightningArts.TryWaterContact(fan.caster,FanId,landing,fan.struck,18f,150,fan.volley);
        }
    }

    public sealed class LightningFanCast : IExposable
    {
        internal object repelledBy;
        public Pawn caster;
        public Thing target;
        public IntVec3 origin;
        public Vector3 direction;
        public float range;
        public int volley,count,index,nextTick;
        public NinjutsuCastSnapshot snapshot;
        public HashSet<Thing> struck=new HashSet<Thing>();

        public void ExposeData()
        {
            Scribe_References.Look(ref caster,"caster"); Scribe_References.Look(ref target,"target");
            Scribe_Values.Look(ref origin,"origin"); Scribe_Values.Look(ref direction,"direction");
            Scribe_Values.Look(ref range,"range"); Scribe_Values.Look(ref volley,"volley");
            Scribe_Values.Look(ref count,"count"); Scribe_Values.Look(ref index,"index");
            Scribe_Values.Look(ref nextTick,"nextTick"); Scribe_Deep.Look(ref snapshot,"snapshot");
            Scribe_Collections.Look(ref struck,"struck",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&struck==null)struck=new HashSet<Thing>();
        }
    }
}
