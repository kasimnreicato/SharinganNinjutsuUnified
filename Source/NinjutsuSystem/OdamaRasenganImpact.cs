using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class OdamaRasenganImpact
    {
        internal const float CircleDamage=.6f, ConeDamage=.45f;
        internal static float Radius(float growth)=>Mathf.Clamp(3.5f*growth,1.5f,12f);
        internal static float Reach(float growth)=>Mathf.Clamp(8f*growth,4f,28f);
        // Circle and forward 90-degree cone form one union; overlaps never stack.
        internal static float Factor(Vector3 fromImpact,Vector3 fromCaster,Vector3 forward,float radius,float reach)
        {
            fromImpact.y=fromCaster.y=forward.y=0f;
            if(fromImpact.sqrMagnitude<=radius*radius+.001f)return CircleDamage;
            if(forward.sqrMagnitude<.001f)return 0f;
            forward.Normalize();float along=Vector3.Dot(fromCaster,forward);
            if(along<0f||fromCaster.sqrMagnitude>reach*reach+.001f)return 0f;
            Vector3 side=fromCaster-forward*along;
            return side.sqrMagnitude<=along*along+.001f?ConeDamage:0f;
        }
        internal static void Apply(Pawn caster,IntVec3 center,Vector3 forward,Thing primary,float damage)
        {
            Map map=caster?.Map;if(map==null||!center.InBounds(map))return;
            if(forward.sqrMagnitude<.001f)forward=caster.Rotation.FacingCell.ToVector3();
            float growth=MasteryUtility.RangeFactor(caster,"NS_OdamaRasengan")*RasenganImpact205.Scale(RasenganImpact205.Level(caster));
            float radius=Radius(growth),reach=Reach(growth);
            var hits=new Dictionary<Thing,float>();
            int extent=Mathf.CeilToInt(Mathf.Max(reach,center.DistanceTo(caster.Position)+radius));
            CellRect bounds=CellRect.CenteredOn(caster.Position,extent).ClipInsideMap(map);
            foreach(IntVec3 cell in bounds)
            {
                float factor=Factor((cell-center).ToVector3(),(cell-caster.Position).ToVector3(),forward,radius,reach);
                if(factor<=0f||!GenSight.LineOfSight(factor==CircleDamage?center:caster.Position,cell,map))continue;
                foreach(Thing thing in cell.GetThingList(map))
                {
                    if(thing==caster||thing.Destroyed||!(thing is Pawn)&&!thing.def.useHitPoints&&!(thing is Corpse)&&thing.def.category!=ThingCategory.Item||ShadowCloneNinjutsuSafety.Protects(caster,thing))continue;
                    if(!hits.TryGetValue(thing,out float previous)||factor>previous)hits[thing]=factor;
                }
            }
            foreach(var hit in hits.ToList())
                if(!hit.Key.Destroyed&&hit.Key!=primary&&(hit.Key is Pawn||hit.Key.def.useHitPoints))
                {
                    var result=ShadowCloneNinjutsuSafety.Hit(hit.Key,new DamageInfo(DamageDefOf.Blunt,damage*hit.Value,18f,-1f,caster));
                    if(result.totalDamageDealt>0&&hit.Key is Pawn pawn)RasenganImpact205.Control(caster,pawn,true);
                }
            if(primary?.Spawned==true&&!hits.ContainsKey(primary))hits[primary]=CircleDamage;
            RasenganImpact205.Repel(caster,center,forward,radius,reach,hits.Keys);
            WindFlowVisual.PressureBall(center.ToVector3Shifted(),forward,map,radius);
            WindFlowVisual.AirCannon(caster.DrawPos,forward,map,Mathf.Clamp(reach/4f,1f,5f));
        }
    }
}
