using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using NinjutsuSystem.Visuals215;

namespace NinjutsuSystem
{
    public sealed partial class MapComponent_LightningArts
    {
        internal const string SpearId = "NS_ChidoriSpear";
        private List<LightningSpearCast> spears = new List<LightningSpearCast>();
        private readonly List<LightningVisualArc> arcs = new List<LightningVisualArc>();

        internal void BeginSpear(Pawn caster, IntVec3 aim, Thing target)
        {
            Vector3 origin = caster.Position.ToVector3Shifted();
            Vector3 offset = (aim.ToVector3Shifted() - origin).Yto0();
            if (offset.sqrMagnitude < .1f) return;
            Vector3 direction = offset.normalized;
            caster.rotationTracker.FaceCell(aim);
            caster.pather.StopDead();
            spears.Add(new LightningSpearCast
            {
                caster = caster, target = target, origin = origin, direction = direction,
                range = Mathf.Min(NinjutsuRangeUtility.Current(caster, SpearId), offset.magnitude + .48f),
                snapshot = BeastNinjutsuBoost.Capture(caster, SpearId), volley = LightningBatteryCharging.Volley(caster)
            });
        }

        private void TickSpears()
        {
            for (int i = spears.Count - 1; i >= 0; i--)
            {
                LightningSpearCast spear = spears[i];
                Pawn caster = spear.caster;
                if (caster?.Spawned != true || caster.Dead || caster.Downed || caster.Map != map ||
                    caster.Position != spear.origin.ToIntVec3() || ++spear.age > LightningSpearCast.TotalTicks)
                { spears.RemoveAt(i); continue; }
                if (spear.stopped || spear.age > LightningSpearCast.ExtendTicks) continue;

                using var scope = BeastNinjutsuBoost.Enter(caster, SpearId, spear.snapshot);
                float next = Mathf.Lerp(0f, spear.range, spear.age / (float)LightningSpearCast.ExtendTicks);
                foreach (IntVec3 cell in spear.SweptCells(next))
                {
                    if (cell == caster.Position) continue;
                    Building wall=cell.InBounds(map)?cell.GetEdifice(map):null;
                    if (!cell.InBounds(map) || wall!=null && wall.def.fillPercent >= .9f)
                    {
                        spear.distance = spear.DistanceToFace(cell);
                        spear.stopped = true;
                        if(wall!=null&&wall==spear.target)
                            FiveElementUtility.Hit(wall,caster,SpearId,ChakraNature.Lightning,DamageDefOf.Burn,46f,.8f,spear.volley);
                        LightningArts.EmitGroundDischarge(spear.Tip, map, 1.5f, true);
                        NinjutsuStageAudio.Impact(caster, SpearId, spear.Tip.ToIntVec3(), map);
                        break;
                    }

                    foreach (Thing thing in cell.GetThingList(map).ToList())
                    {
                        if (!LightningArts.CanHit(thing, caster, spear.target) || spear.struck.Contains(thing)) continue;
                        spear.struck.Add(thing);
                        LightningArts.Strike(thing, caster, SpearId, 46f, 100, false, .8f, spear.volley);
                        NinjutsuStageAudio.Impact(caster, SpearId, cell, map);
                    }
                    if (!spear.contactedWater)
                        spear.contactedWater = LightningArts.TryWaterContact(caster, SpearId, cell,
                            spear.struck, 21f, 85, spear.volley);
                }
                if (!spear.stopped) spear.distance = next;
            }
        }

        private void DrawSpears()
        {
            foreach (LightningSpearCast spear in spears)
            {
                if (spear.caster?.Spawned != true || spear.caster.Map != map || spear.distance <= .45f) continue;
                float fade = spear.age <= 39 ? 1f : Mathf.Clamp01((LightningSpearCast.TotalTicks - spear.age) / 14f);
                Vector3 origin = spear.caster.DrawPos + spear.direction * .42f;
                Vector3 tip = Vector3.Lerp(origin, spear.Tip, fade);
                LightningVisualArc.DrawSpear(origin, tip, fade, spear.age);
            }
        }

        private void QueueLightningArc(Vector3 from, Vector3 to, float scale)
        {
            if (arcs.Count < 120)
                arcs.Add(new LightningVisualArc(from,to,scale,Find.TickManager.TicksGame));
        }

        private void DrawLightningArcs()
        {
            int now = Find.TickManager.TicksGame;
            foreach (LightningVisualArc arc in arcs)
                arc.Draw(now);
        }
    }

    public sealed class LightningSpearCast : IExposable
    {
        internal const int ExtendTicks = 17, TotalTicks = 53;
        public Pawn caster;
        public Thing target;
        public NinjutsuCastSnapshot snapshot;
        public Vector3 origin, direction;
        public float range, distance;
        public int age, volley;
        public bool stopped, contactedWater;
        public List<Thing> struck = new List<Thing>();
        internal Vector3 Tip => origin + direction * distance;
        internal IEnumerable<IntVec3> SweptCells(float next)
        {
            IntVec3 cell=Tip.ToIntVec3();
            int dx=direction.x<0f?-1:1,dz=direction.z<0f?-1:1;
            while(true)
            {
                float x=Mathf.Abs(direction.x)<.0001f?float.PositiveInfinity:(cell.x+(dx>0?1:0)-origin.x)/direction.x;
                float z=Mathf.Abs(direction.z)<.0001f?float.PositiveInfinity:(cell.z+(dz>0?1:0)-origin.z)/direction.z;
                if(Mathf.Min(x,z)>next)yield break;
                cell+=new IntVec3(x<=z?dx:0,0,z<=x?dz:0);
                yield return cell;
            }
        }
        internal float DistanceToFace(IntVec3 wall)
        {
            float x = direction.x > 0f ? wall.x : wall.x + 1;
            float z = direction.z > 0f ? wall.z : wall.z + 1;
            float tx = Mathf.Abs(direction.x) < .0001f ? float.NegativeInfinity : (x-origin.x)/direction.x;
            float tz = Mathf.Abs(direction.z) < .0001f ? float.NegativeInfinity : (z-origin.z)/direction.z;
            return Mathf.Clamp(Mathf.Max(tx,tz)-.035f,0f,range);
        }
        public void ExposeData()
        {
            Scribe_References.Look(ref caster,"caster"); Scribe_References.Look(ref target,"target");
            Scribe_Deep.Look(ref snapshot,"snapshot");
            Scribe_Values.Look(ref origin,"origin"); Scribe_Values.Look(ref direction,"direction");
            Scribe_Values.Look(ref range,"range"); Scribe_Values.Look(ref distance,"distance");
            Scribe_Values.Look(ref age,"age"); Scribe_Values.Look(ref volley,"volley");
            Scribe_Values.Look(ref stopped,"stopped"); Scribe_Values.Look(ref contactedWater,"contactedWater");
            Scribe_Collections.Look(ref struck,"struck",LookMode.Reference);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && struck == null) struck = new List<Thing>();
        }
    }

    internal readonly struct LightningVisualArc
    {
        private static Material core, glow, haze;
        private static readonly Vector2[] KirinProfile =
        {
            new Vector2(-3.6f,3.9f),new Vector2(-2.8f,2.9f),new Vector2(-2.1f,2.6f),
            new Vector2(-1.6f,1.3f),new Vector2(-.5f,.9f),new Vector2(.2f,0f),
            new Vector2(1.1f,.8f),new Vector2(2.5f,1.5f),new Vector2(1.3f,2.2f),
            new Vector2(.9f,3.3f),new Vector2(2.3f,4.1f)
        };
        private readonly Vector3 from, to;
        private readonly float scale;
        private readonly int start;
        internal LightningVisualArc(Vector3 from, Vector3 to, float scale, int start)
        { this.from=from; this.to=to; this.scale=scale; this.start=start; }
        internal bool Expired(int now) => now-start>=16;

        internal void Draw(int now)
        {
            float width = scale * Mathf.Clamp01((16f-(now-start))/13f);
            DrawJagged(from,to,width,now/2+start);
        }

        internal static void DrawJagged(Vector3 from, Vector3 to, float width, int seed)
        {
            Vector3 delta=(to-from).Yto0();
            float length=delta.magnitude;
            if(length<.03f || width<=0f)return;
            int quality=(int)VfxMod.Settings.quality;
            int segments=Mathf.Clamp(Mathf.CeilToInt(length*(.65f+quality*.26f)),3,24);
            Vector3 side=new Vector3(-delta.z,0,delta.x)/length;
            Vector3 last=from;
            for(int i=1;i<=segments;i++)
            {
                float progress=i/(float)segments;
                Vector3 point=Vector3.Lerp(from,to,progress)+side*
                    (Mathf.Sin(seed*1.39f+i*14.23f)*Mathf.Sin(progress*Mathf.PI)*.35f*width);
                Segment(last,point,width*.083f);
                if(quality>0 && i<segments && (i+seed)%5==0)
                    Segment(point,point+side*(i%2==0?.65f:-.65f)*width+delta/segments*.35f,width*.035f);
                last=point;
            }
        }

        internal static void DrawSpear(Vector3 from, Vector3 tip, float strength, int age)
        {
            Vector3 line=(tip-from).Yto0();
            float length=line.magnitude;
            if(length<=.02f)return;
            Segment(from,tip,.12f*strength);
            Vector3 side=new Vector3(-line.z,0,line.x)/length;
            int quality=VfxMod.ActiveAtStartup?(int)VfxMod.Settings.quality:0;
            for(int i=0;i<2+quality;i++)
            {
                float p=(age*.09f+i*.29f)%1f;
                Vector3 a=from+line*p+side*(i%2==0?.18f:-.18f)*strength;
                Vector3 b=from+line*Mathf.Min(1f,p+.16f);
                DrawJagged(a,b,.55f*strength,age+i*37);
            }
        }

        internal static void DrawCharge(Vector3 center, float progress, int tick)
        {
            float reach=Mathf.Lerp(.14f,.7f,progress);
            int count=2+(int)VfxMod.Settings.quality;
            for(int i=0;i<count;i++)
            {
                float angle=tick*19f+i*(360f/count);
                DrawJagged(center,center+Vector3Utility.HorizontalVectorFromAngle(angle)*reach,.7f,tick/2+i*9);
            }
        }

        internal static void DrawKirinOutline(Vector3 landing,float progress,int tick)
        {
            float form=Mathf.InverseLerp(.70f,.96f,progress);
            float offset=Mathf.Lerp(8f,2f,form);
            int count=Mathf.Min(KirinProfile.Length,2+Mathf.FloorToInt(form*(KirinProfile.Length-2)));
            Vector3 previous=landing+new Vector3(KirinProfile[0].x,0,offset+KirinProfile[0].y);
            for(int i=1;i<count;i++)
            {
                Vector3 next=landing+new Vector3(KirinProfile[i].x,0,offset+KirinProfile[i].y);
                DrawJagged(previous,next,.7f+form*.7f,tick/3+i*21);
                previous=next;
            }
        }

        private static void Segment(Vector3 a, Vector3 b, float width)
        {
            Vector3 delta=(b-a).Yto0();
            if (width<=.002f || delta.sqrMagnitude<.0001f) return;
            core ??= MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,new Color(.85f,.97f,1f));
            glow ??= MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,new Color(.24f,.66f,1f,.47f));
            haze ??= MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,new Color(.23f,.44f,1f,.15f));
            Vector3 mid=(a+b)*.5f;
            mid.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            Quaternion angle=Quaternion.LookRotation(delta);
            float length=delta.magnitude;
            if(VfxMod.ActiveAtStartup && (int)VfxMod.Settings.quality>0)
                Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(mid,angle,new Vector3(width*6,1,length)),haze,0);
            mid.y+=.001f;
            Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(mid,angle,new Vector3(width*2.7f,1,length)),glow,0);
            mid.y+=.001f;
            Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(mid,angle,new Vector3(width,1,length)),core,0);
        }
    }
}
