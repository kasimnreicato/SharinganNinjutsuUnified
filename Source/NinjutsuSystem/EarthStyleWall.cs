using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public static class EarthWallGeometry
    {
        public static int Thickness(int level)=>Mathf.Clamp(level,1,8);
        public static int Width(int level)=>7+2*Thickness(level);
        public static List<IntVec3> CellsForLevel(IntVec3 origin,IntVec3 center,int level)=>
            Crescent(origin,center,Width(level),Thickness(level));
        public static List<IntVec3> Cells(IntVec3 origin,IntVec3 center,int halfWidth,int level)=>
            Crescent(origin,center,Mathf.Clamp(halfWidth,1,80)*2+1,Thickness(level));
        private static List<IntVec3> Crescent(IntVec3 origin,IntVec3 center,int width,int layers)
        {
            Vector3 forward=(center-origin).ToVector3().normalized;
            if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            Vector3 side=new Vector3(-forward.z,0,forward.x);
            var result=new List<IntVec3>();
            // The middle stays at the chosen cell. Both wings bend toward the
            // caster while thickness grows toward the incoming attack.
            float halfWidth=width*.5f;
            float bend=Mathf.Min(3.5f,width*.15f);
            int bound=Mathf.CeilToInt(halfWidth+bend)+layers;
            for(int x=-bound;x<=bound;x++)for(int z=-bound;z<=bound;z++)
            {
                var offset=new Vector3(x,0,z);float depth=Vector3.Dot(offset,forward);
                float lateral=Vector3.Dot(offset,side);
                if(lateral< -halfWidth-.001f||lateral>=halfWidth-.001f)continue;
                float curve=bend*lateral*lateral/(halfWidth*halfWidth);
                float slope=2f*bend*lateral/(halfWidth*halfWidth);
                // Include cells touched by the curved band so rotated walls
                // and the bends remain connected even at one-cell thickness.
                float cellReach=.5f*(Mathf.Abs(forward.x+slope*side.x)+Mathf.Abs(forward.z+slope*side.z));
                float sideSpan=Mathf.Abs(side.x)+Mathf.Abs(side.z);
                cellReach+=bend*sideSpan*sideSpan/(4f*halfWidth*halfWidth);
                float curvedDepth=depth+curve;
                if(curvedDepth < -cellReach-.001f||curvedDepth>layers-1f+cellReach+.001f)continue;
                result.Add(center+new IntVec3(x,0,z));
            }
            // A rotated endpoint can graze an isolated corner cell. Retain
            // the continuous barrier attached to the aimed middle.
            var footprint=new HashSet<IntVec3>(result);
            var connected=new HashSet<IntVec3>();
            var pending=new Queue<IntVec3>();
            pending.Enqueue(center);
            while(pending.Count>0)
            {
                IntVec3 cell=pending.Dequeue();
                if(!connected.Add(cell))continue;
                foreach(IntVec3 offset in GenAdj.CardinalDirections)
                    if(footprint.Contains(cell+offset)&&!connected.Contains(cell+offset))pending.Enqueue(cell+offset);
            }
            result.RemoveAll(cell=>!connected.Contains(cell));
            return result;
        }
    }
    public class Building_EarthStyleWall:Building
    {
        public Pawn owner;public float strength=100f;
        private int durabilityVersion=2;
        private readonly Dictionary<long,int> lastImpact=new Dictionary<long,int>();
        public float DurabilityFactor=>Mathf.Clamp(1f+.6f*Mathf.Log(1f+strength/100f),1f,5f);
        public bool Intercept(Pawn caster,ChakraNature nature,float incoming)
        {
            if(!Spawned)return false;
            long key=((long)(caster?.thingIDNumber??0)<<3)+(int)nature;
            int now=Find.TickManager.TicksGame;
            if(!lastImpact.TryGetValue(key,out int tick)||now-tick>=12)
            {
                if(lastImpact.Count>128)lastImpact.Clear();
                lastImpact[key]=now;
                float counter=ChakraAffinityRules.Counter((int)nature,(int)ChakraNature.Earth);
                float damage=Mathf.Clamp(24f*incoming/Mathf.Max(1f,strength)*counter,2f,MaxHitPoints);
                TakeDamage(new DamageInfo(DamageDefOf.Blunt,damage,1f,-1f,caster));
            }
            return Spawned&&!Destroyed;
        }
        public override void PostApplyDamage(DamageInfo dinfo,float totalDamageDealt)
        {
            base.PostApplyDamage(dinfo,totalDamageDealt);
            if(Spawned&&totalDamageDealt>0f)
            {FleckMaker.ThrowDustPuff(DrawPos,Map,.6f+1.6f*(1f-HitPoints/(float)MaxHitPoints));}
        }
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {
            var map=Map;var cell=Position;bool debris=Spawned&&mode==DestroyMode.KillFinalize;
            base.Destroy(mode);
            if(!debris)return;
            FleckMaker.ThrowDustPuff(cell.ToVector3Shifted(),map,2.6f);
            for(int i=0;i<4;i++)FleckMaker.ThrowDustPuff(cell.ToVector3Shifted()+Rand.InsideUnitCircleVec3*.7f,map,1.2f);
            FilthMaker.TryMakeFilth(cell,map,ThingDefOf.Filth_RubbleRock);
            if(Rand.Chance(.25f))GenPlace.TryPlaceThing(ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("ChunkGranite")),cell,map,ThingPlaceMode.Near);
        }
        internal void ReduceLegacyDurability()
        {
            if(durabilityVersion>=2)return;
            int divisor=durabilityVersion<=0?4:2;durabilityVersion=2;
            if(HitPoints>0)HitPoints=Mathf.Clamp(HitPoints/divisor,1,MaxHitPoints);
        }
        public override void ExposeData()
        {
            base.ExposeData();Scribe_References.Look(ref owner,"earthWallOwner");Scribe_Values.Look(ref strength,"earthWallStrength",100f);
            Scribe_Values.Look(ref durabilityVersion,"earthWallDurabilityVersion",0);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)ReduceLegacyDurability();
        }
    }
    [HarmonyPatch(typeof(Thing),"get_MaxHitPoints")]
    public static class EarthWallDurabilityPatch
    {public static void Postfix(Thing __instance,ref int __result){if(__instance is Building_EarthStyleWall wall)__result=Mathf.Max(1,Mathf.RoundToInt(__result*wall.DurabilityFactor)/4);}}
}
