using System;
using System.Collections.Generic;
using HarmonyLib;
using NinjutsuSystem;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SharinganCybernetics
{
    internal static class HyugaVisuals
    {
        internal static MapComponent_HyugaChakra Get(Pawn p) => p?.Map == null ? null :
            NinjaMapComponents225.Get<MapComponent_HyugaChakra>(p.Map);
        internal static int Age(Hediff h, int lifetime) => lifetime -
            (h?.TryGetComp<HediffComp_Disappears>()?.ticksToDisappear ?? lifetime);
        internal static void Hit(Pawn caster, Pawn target, bool heavy = false)
        {
            if (caster?.Spawned != true || target?.Spawned != true || caster.Map != target.Map) return;
            Get(caster)?.Impact(caster.DrawPos, target.DrawPos, heavy, target);
            PointSound(target);
        }
        internal static void PointSound(Pawn target)
        {
            if(target?.Spawned==true)DefDatabase<SoundDef>.GetNamedSilentFail("SC_HyugaPointImpact")?.PlayOneShot(SoundInfo.InMap(target));
        }
    }

    internal static class HyugaPalmStroke
    {
        internal const int ContactTicks=2, Lifetime=3;
        internal static Vector3 Origin(Vector3 caster,Vector3 target,int index)
        {
            Vector3 direction=target-caster;direction.y=0;direction.Normalize();
            Vector3 side=new Vector3(-direction.z,0,direction.x);
            return caster+direction*.15f+side*(index%2==0?-.24f:.24f)+Vector3.forward*.12f;
        }
        internal static Vector3 Point(Vector3 from,Vector3 to,float age)
        {
            float progress=Mathf.Clamp01(age/ContactTicks);
            return Vector3.Lerp(from,to,progress*progress);
        }
        internal static float Opacity(float age) => age<0||age>=Lifetime?0:
            age<=ContactTicks?1:Mathf.Pow((Lifetime-age)/(Lifetime-ContactTicks),2);
    }

    internal static class HyugaAirPalmEntry
    {
        internal const int Lifetime=12;
        internal static float Progress(int age)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(age/(float)Lifetime));
        internal static Vector3 Offset(Vector3 direction,int age)=>-direction.normalized*(.45f*(1-Progress(age)));
        internal static float Size(int age)=>1.8f*(1-Progress(age));
    }

    public sealed class HediffCompProperties_HyugaLions : HediffCompProperties
    {
        public HediffCompProperties_HyugaLions() { compClass = typeof(HediffComp_HyugaLions); }
    }
    public sealed class HediffComp_HyugaLions : HediffComp
    {
        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            HyugaVisuals.Get(Pawn)?.TrackLions(Pawn);
        }
        public override void CompPostTick(ref float severityAdjustment)
        {
            if (Pawn.Dead || Pawn.Downed || Byakugan.EyeCount(Pawn) == 0 || !HyugaTaijutsu.HasMode(Pawn))
            { Pawn.health.RemoveHediff(parent); return; }
            if (Pawn.Spawned) HyugaVisuals.Get(Pawn)?.TrackLions(Pawn);
        }
    }

    [HarmonyPatch(typeof(Pawn_DrawTracker), nameof(Pawn_DrawTracker.Notify_MeleeAttackOn))]
    internal static class HyugaLionPunch
    {
        private static readonly AccessTools.FieldRef<Pawn_DrawTracker, Pawn> PawnField =
            AccessTools.FieldRefAccess<Pawn_DrawTracker, Pawn>("pawn");
        private static void Postfix(Pawn_DrawTracker __instance, Thing __0)
        {
            var pawn = PawnField(__instance);
            if (pawn.Spawned && HyugaTaijutsu.Status(pawn, HyugaTaijutsu.LionsDef) != null)
                HyugaVisuals.Get(pawn)?.Punch(pawn, __0);
        }
    }

    public sealed class MapComponent_HyugaChakra : MapComponent
    {
        private sealed class Lion
        {
            internal int punch = -100, side;
            internal Vector3 direction;
            internal readonly HyugaChakraField[] hands;
            internal Lion(int seed) { hands=new[]{new HyugaChakraField(HyugaChakraField.Hand,seed),new HyugaChakraField(HyugaChakraField.Hand,seed+17)}; }
        }
        private sealed class ImpactState
        {
            internal Vector3 from, to;
            internal int start;
            internal bool heavy;
            internal Pawn victim;
            internal HyugaChakraField fluid;
        }
        private sealed class PalmState
        {
            internal Pawn caster,target;
            internal Vector3 from,to;
            internal int start,index,quota;
            internal HyugaChakraField fluid;
        }
        private sealed class AirPalmState
        {
            internal int start;
            internal HyugaChakraField fluid;
        }
        private sealed class AirEntryState
        {
            internal int start;
            internal Thing victim;
            internal Vector3 at,direction;
            internal HyugaChakraField fluid;
        }
        private readonly Dictionary<Projectile_HyugaAirPalm,AirPalmState> airPalms=new();
        private readonly List<Projectile_HyugaAirPalm> airRemove=new();
        private readonly List<AirEntryState> airEntries=new();
        private readonly Dictionary<Pawn, Lion> lions = new();
        private readonly Dictionary<Pawn,HyugaChakraField> rotations = new();
        private readonly Queue<HyugaChakraField> impactPool = new();
        private readonly List<Pawn> remove = new();
        private readonly List<ImpactState> impacts = new();
        private readonly List<PalmState> palms = new();
        private readonly List<Vector3> vertices = new(16000);
        private readonly List<Color> colors = new(16000);
        private readonly List<int> triangles = new(24000);
        private readonly List<Vector2> uv = new(16000);
        private Mesh mesh;
        private Material material;
        private int lastMeshTick = -1;
        private static readonly Color Blue = new(.05f, .48f, 1f, 1f);
        private static readonly Color Cyan = new(.22f, .86f, 1f, 1f);
        private static readonly Color White = new(.80f, .98f, 1f, 1f);
        
        public MapComponent_HyugaChakra(Map map) : base(map) { }

        internal void TrackAirPalm(Projectile_HyugaAirPalm projectile)
        {
            if(airPalms.ContainsKey(projectile))return;
            var fluid=new HyugaChakraField(HyugaChakraField.Hand,projectile.thingIDNumber);
            fluid.Pulse(Vector3.zero,projectile.thingIDNumber);
            airPalms.Add(projectile,new AirPalmState {start=Find.TickManager.TicksGame,fluid=fluid});
            lastMeshTick=-1;
        }

        internal void AbsorbAirPalm(Projectile_HyugaAirPalm projectile,Thing victim)
        {
            if(victim?.Spawned!=true)return;
            TrackAirPalm(projectile);
            var state=airPalms[projectile];
            airPalms.Remove(projectile);
            if(airEntries.Count>=32)airEntries.RemoveAt(0);
            airEntries.Add(new AirEntryState {start=Find.TickManager.TicksGame,victim=victim,
                at=victim.DrawPos,direction=projectile.FlowDirection,fluid=state.fluid});
            lastMeshTick=-1;
        }

        internal void TrackLions(Pawn pawn)
        {
            if (!lions.ContainsKey(pawn)) lions.Add(pawn, new Lion(pawn.thingIDNumber));
        }
        internal void TrackRotation(Pawn pawn)
        { if(!rotations.ContainsKey(pawn))rotations.Add(pawn,new HyugaChakraField(HyugaChakraField.Canopy,pawn.thingIDNumber)); }
        internal void Punch(Pawn pawn, Thing target)
        {
            TrackLions(pawn);
            var state = lions[pawn];
            state.punch = Find.TickManager.TicksGame;
            state.side = 1 - state.side;
            state.direction = target?.Spawned == true ? (target.DrawPos - pawn.DrawPos).normalized : pawn.Rotation.FacingCell.ToVector3();
        }
        internal void Impact(Vector3 from, Vector3 to, bool heavy, Pawn victim=null)
        {
            if (impacts.Count >= 48) { impactPool.Enqueue(impacts[0].fluid); impacts.RemoveAt(0); }
            int now=Find.TickManager.TicksGame;
            var fluid=impactPool.Count>0?impactPool.Dequeue():new HyugaChakraField(HyugaChakraField.Impact,now);
            Vector3 direction=to-from;direction.y=0;direction.Normalize();
            fluid.Pulse(direction,now+impacts.Count*31);
            impacts.Add(new ImpactState {from=from,to=to,start=now,heavy=heavy,victim=victim,fluid=fluid});
        }
        internal void Palm(Pawn caster,Pawn target,int index,int start,int quota=1)
        {
            if(palms.Count>=48){impactPool.Enqueue(palms[0].fluid);palms.RemoveAt(0);}
            var fluid=impactPool.Count>0?impactPool.Dequeue():new HyugaChakraField(HyugaChakraField.Impact,start);
            fluid.Pulse(Vector3.right,start+index*37);
            palms.Add(new PalmState {caster=caster,target=target,index=index,start=start,quota=quota,fluid=fluid,
                from=HyugaPalmStroke.Origin(caster.DrawPos,target.DrawPos,index),to=target.DrawPos+Vector3.forward*.12f});
        }

        public override void MapComponentTick()
        {
            int now=Find.TickManager.TicksGame;
            airRemove.Clear();
            foreach(var pair in airPalms)
            {
                if(!pair.Key.Spawned||pair.Key.Destroyed){airRemove.Add(pair.Key);continue;}
                pair.Value.fluid.Simulate(now-pair.Value.start,pair.Key.FlowDirection*.35f);
            }
            foreach(var projectile in airRemove)airPalms.Remove(projectile);
            for(int i=airEntries.Count-1;i>=0;i--)
            {
                var entry=airEntries[i];int age=now-entry.start;
                if(age>=HyugaAirPalmEntry.Lifetime||age<0){airEntries.RemoveAt(i);continue;}
                if(entry.victim?.Spawned==true&&entry.victim.Map==map)entry.at=entry.victim.DrawPos;
                entry.fluid.Simulate(age,entry.direction*.2f);
            }
            for(int i=palms.Count-1;i>=0;i--)
            {
                var p=palms[i];int age=now-p.start;
                if(age>=HyugaPalmStroke.Lifetime||age<0||age<HyugaPalmStroke.ContactTicks&&
                    (!VisibleOwner(p.caster)||!VisibleOwner(p.target)||HyugaTaijutsu.Status(p.caster,HyugaTaijutsu.ChainDef)==null))
                {if(impactPool.Count<48)impactPool.Enqueue(p.fluid);palms.RemoveAt(i);continue;}
                if(age<HyugaPalmStroke.ContactTicks)
                {
                    p.from=HyugaPalmStroke.Origin(p.caster.DrawPos,p.target.DrawPos,p.index);
                    p.to=p.target.DrawPos+Vector3.forward*.12f;
                }
                p.fluid.Simulate(age,Vector3.zero);
                if(age>HyugaPalmStroke.ContactTicks&&age<HyugaPalmStroke.ContactTicks+Math.Min(p.quota,5)*2&&
                    (age-HyugaPalmStroke.ContactTicks)%2==0)HyugaVisuals.PointSound(p.target);
            }
            for(int i=impacts.Count-1;i>=0;i--)
                if(now-impacts[i].start >= (impacts[i].heavy?24:18) || now<impacts[i].start)
                { if(impactPool.Count<48)impactPool.Enqueue(impacts[i].fluid); impacts.RemoveAt(i); }
            remove.Clear();
            foreach (var item in lions)
                if (!VisibleOwner(item.Key) || HyugaTaijutsu.Status(item.Key, HyugaTaijutsu.LionsDef) == null)
                    remove.Add(item.Key);
            foreach (var p in remove) lions.Remove(p);
            remove.Clear();
            foreach(var item in rotations)if(!VisibleOwner(item.Key)||!HyugaRotation.Active(item.Key))remove.Add(item.Key);
            foreach(var p in remove)rotations.Remove(p);
            // Detach at the most recent contact position, rather than jumping
            // back to the position where a moving target was first struck.
            foreach(var hit in impacts)
                if(now-hit.start<7&&VisibleOwner(hit.victim))hit.to=hit.victim.DrawPos;
            if(now%3!=0)return;
            foreach(var hit in impacts)hit.fluid.Simulate(now-hit.start,Vector3.zero);
            foreach(var pair in lions)
            {
                int elapsed=now-pair.Value.punch;
                for(int hand=0;hand<2;hand++)
                    pair.Value.hands[hand].Simulate(0,elapsed>=0&&elapsed<10&&hand==pair.Value.side?pair.Value.direction:Vector3.zero);
            }
            foreach(var pair in rotations)
                pair.Value.Simulate(HyugaVisuals.Age(HyugaTaijutsu.Status(pair.Key,HyugaTaijutsu.GuardDef),180),Vector3.zero);
        }
        private bool VisibleOwner(Pawn p) => p?.Spawned == true && p.Map == map && !p.Dead;
        private bool Seen(Vector3 p) => p.ToIntVec3().InBounds(map) && !map.fogGrid.IsFogged(p.ToIntVec3());

        public override void MapComponentDraw()
        {
            if (impacts.Count == 0 && palms.Count == 0 && lions.Count == 0 && rotations.Count == 0&&airPalms.Count==0&&airEntries.Count==0) return;
            int now = Find.TickManager.TicksGame;
            if (mesh == null) mesh = new Mesh();
            if (material == null) material = MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.VertexColor, Color.white);
            if (lastMeshTick != now)
            {
                vertices.Clear(); colors.Clear(); triangles.Clear(); uv.Clear();
                foreach(var pair in airPalms)
                    if(vertices.Count<44000&&pair.Key.Spawned&&Seen(pair.Key.DrawPos))DrawAirPalm(pair.Key,pair.Value);
                foreach(var entry in airEntries)
                    if(vertices.Count<44000&&Seen(entry.at))DrawAirEntry(entry,now);
                foreach (var impact in impacts) if (vertices.Count < 44000 && Seen(impact.to)) DrawImpact(impact, now);
                foreach (var palm in palms) if(vertices.Count<44000&&Seen(palm.to))DrawPalm(palm,now);
                foreach (var pair in lions)
                    if (vertices.Count < 44000 && VisibleOwner(pair.Key) && Seen(pair.Key.DrawPos) && HyugaTaijutsu.Status(pair.Key, HyugaTaijutsu.LionsDef) is Hediff buff)
                        DrawLions(pair.Key, pair.Value, HyugaVisuals.Age(buff, 720), now);
                foreach (var pair in rotations)
                    if (vertices.Count < 44000 && VisibleOwner(pair.Key) && Seen(pair.Key.DrawPos) && HyugaTaijutsu.Status(pair.Key, HyugaTaijutsu.GuardDef) is Hediff guard)
                        DrawDome(pair.Key.DrawPos, pair.Value, HyugaVisuals.Age(guard, 180), now);
                mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
                lastMeshTick = now;
            }
            if (vertices.Count > 0) Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
        }

        private static Color Alpha(Color c, float a) { c.a *= a; return c; }
        private void Vertex(Vector3 p, Color c)
        {
            p.y = AltitudeLayer.MoteOverhead.AltitudeFor() + .08f;
            vertices.Add(p); colors.Add(c); uv.Add(new Vector2(.5f, .5f));
        }
        private void Tri(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            int n = vertices.Count;
            Vertex(a, color); Vertex(b, color); Vertex(c, color);
            if (Vector3.Cross(b-a,c-a).y >= 0) { triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2); }
            else { triangles.Add(n); triangles.Add(n+2); triangles.Add(n+1); }
        }
        private void Ribbon(Vector3 a, Vector3 b, float width, Color color, float endAlpha = 1)
        {
            var d = b-a; d.y = 0;
            if (d.sqrMagnitude < .000001f) return;
            Vector3 side = new Vector3(-d.z, 0, d.x).normalized * width * .5f;
            int n = vertices.Count;
            Vertex(a-side, color); Vertex(a+side, color); Vertex(b+side, Alpha(color,endAlpha)); Vertex(b-side, Alpha(color,endAlpha));
            triangles.Add(n); triangles.Add(n+1); triangles.Add(n+2);
            triangles.Add(n); triangles.Add(n+2); triangles.Add(n+3);
        }
        private void Disc(Vector3 at, float rx, float rz, Color color, int count = 24)
        {
            for (int i=0; i<count; i++)
            {
                float a = i*Mathf.PI*2/count, b=(i+1)*Mathf.PI*2/count;
                Tri(at, at+new Vector3(Mathf.Cos(a)*rx,0,Mathf.Sin(a)*rz),at+new Vector3(Mathf.Cos(b)*rx,0,Mathf.Sin(b)*rz),color);
            }
        }
        private void Arc(Vector3 at, float rx, float rz, float phase, float span, float width, Color color, int segments = 28)
        {
            for (int i=0;i<segments;i++)
            {
                float a=phase+span*i/segments, b=phase+span*(i+1)/segments;
                float taper=Mathf.Sin((i+.5f)/segments*Mathf.PI);
                Ribbon(at+new Vector3(Mathf.Cos(a)*rx,0,Mathf.Sin(a)*rz),
                    at+new Vector3(Mathf.Cos(b)*rx,0,Mathf.Sin(b)*rz),width*(.4f+.6f*taper),Alpha(color,.25f+.75f*taper));
            }
        }
        private void DrawAirPalm(Projectile_HyugaAirPalm projectile,AirPalmState state)
        {
            Vector3 direction=projectile.FlowDirection;
            Vector3 at=projectile.DrawPos+Vector3.forward*.12f;
            for(int echo=2;echo>=1;echo--)
                state.fluid.Append(vertices,colors,uv,triangles,at-direction*(echo*.22f),
                    1.8f-echo*.35f,.22f/echo,1,direction,1.5f);
            state.fluid.Append(vertices,colors,uv,triangles,at,1.8f,.96f,1,direction,1.5f);
        }

        private void DrawAirEntry(AirEntryState entry,int now)
        {
            int age=now-entry.start;
            float progress=HyugaAirPalmEntry.Progress(age);
            Vector3 at=entry.at+Vector3.forward*.12f+HyugaAirPalmEntry.Offset(entry.direction,age);
            // The same moving fluid contracts into the body, without an outward
            // impact cloud, beam back to the caster, or exit on the far side.
            entry.fluid.Append(vertices,colors,uv,triangles,at,HyugaAirPalmEntry.Size(age),
                (1-progress)*.96f,1,entry.direction,1.5f-progress*.9f);
        }

        private void DrawImpact(ImpactState hit,int now)
        {
            int age=now-hit.start;
            float p=age/(hit.heavy?24f:18f);
            if(p<0||p>=1)return;
            Vector3 d=hit.to-hit.from;d.y=0;d.Normalize();
            Vector3 at=(age<7&&VisibleOwner(hit.victim)?hit.victim.DrawPos:hit.to)+Vector3.forward*.22f;
            float fade=(1-p)*(1-p);
            hit.fluid.Append(vertices,colors,uv,triangles,at,(hit.heavy?1.65f:1.25f)*(.85f+p*.85f),fade*.96f);
            // A small pressure streak leads into the rolling chakra at the point of contact.
            if(p<.45f)Ribbon(hit.from+Vector3.forward*.22f+d*.24f,at,.055f,Alpha(Cyan,fade*.45f),.1f);
        }
        private void DrawPalm(PalmState palm,int now)
        {
            float age=now-palm.start,alpha=HyugaPalmStroke.Opacity(age);
            if(alpha<=0)return;
            Vector3 direction=palm.to-palm.from;direction.y=0;direction.Normalize();
            if(age<HyugaPalmStroke.ContactTicks)
            {
                Vector3 front=HyugaPalmStroke.Point(palm.from,palm.to,age);
                // A narrow, moving palm jet with a tapered wake. It starts at
                // the attacking hand, instead of spawning a sustained orb on the victim.
                for(int echo=2;echo>=0;echo--)
                {
                    Vector3 at=HyugaPalmStroke.Point(palm.from,palm.to,Mathf.Max(0,age-echo*.55f));
                    palm.fluid.Append(vertices,colors,uv,triangles,at,.56f-echo*.07f,
                        alpha*(echo==0?.95f:.20f/(echo+1)),1,direction,2.7f);
                }
                Ribbon(palm.from,front,.065f,Alpha(Cyan,alpha*.6f),.1f);
                int streams=Math.Min(8,1+(int)Math.Log(palm.quota,2));
                var side=new Vector3(-direction.z,0,direction.x);
                for(int i=1;i<streams;i++)
                {
                    var offset=side*((i%2==0?-1:1)*(.10f+.045f*(i/2)));
                    var start=palm.from+offset;
                    var tip=HyugaPalmStroke.Point(start,palm.to+offset*.5f,Mathf.Max(0,age-i*.12f));
                    Ribbon(start,tip,.035f,Alpha(Cyan,alpha*.55f),.15f);
                }
            }
            else
            {
                float burst=(age-HyugaPalmStroke.ContactTicks)/(HyugaPalmStroke.Lifetime-HyugaPalmStroke.ContactTicks);
                palm.fluid.Append(vertices,colors,uv,triangles,palm.to,.95f+burst*.75f,alpha*.8f);
                for(int i=0;i<5;i++)
                {
                    float a=(i-2)*.43f;
                    Vector3 ray=new Vector3(direction.x*Mathf.Cos(a)-direction.z*Mathf.Sin(a),0,
                        direction.x*Mathf.Sin(a)+direction.z*Mathf.Cos(a));
                    Ribbon(palm.to+ray*(.10f+burst*.18f),palm.to+ray*(.32f+burst*.55f),.035f,Alpha(Cyan,alpha*.7f),0);
                }
            }
        }
        private void DrawLions(Pawn pawn,Lion state,int age,int now)
        {
            float grow=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/22f));
            float fade=Mathf.Clamp01((720-age)/22f);
            Vector3 direction=pawn.Rotation.FacingCell.ToVector3();
            int elapsed=now-state.punch;
            if(elapsed>=0&&elapsed<22)direction=state.direction;
            Vector3 side=new Vector3(-direction.z,0,direction.x);
            for(int hand=0;hand<2;hand++)
            {
                Vector3 root=pawn.DrawPos+Vector3.forward*.14f+side*(hand==0?-.46f:.46f)+direction*.16f;
                float thrust=elapsed>=0&&elapsed<22&&hand==state.side?
                    (elapsed<7?Mathf.Sin(elapsed/7f*Mathf.PI*.5f):Mathf.Clamp01(1-(elapsed-7)/15f))*.88f:0;
                Vector3 at=root+direction*thrust;
                if(thrust>.02f)
                    for(int echo=2;echo>0;echo--)
                        state.hands[hand].Append(vertices,colors,uv,triangles,at-direction*echo*.18f,
                            1.50f*grow*(1-echo*.10f),fade*.10f);
                state.hands[hand].Append(vertices,colors,uv,triangles,at,1.55f*grow,fade*.94f);
            }
        }
        private void DrawDome(Vector3 at,HyugaChakraField fluid,int age,int now)
        {
            float build=Mathf.SmoothStep(0,1,Mathf.Clamp01(age/42f));
            float fade=Mathf.Clamp01((180-age)/18f);
            float radius=HyugaRotation.Radius*(.12f+.88f*build);
            fluid.Append(vertices,colors,uv,triangles,at,radius,.72f*fade,build);
            // The boundary remains faint; density and velocity form the canopy itself.
            Arc(at,radius,radius*.73f,-age*.24f,Mathf.PI*1.8f,.025f,Alpha(Cyan,.12f*fade*build),56);
        }
        public override void MapRemoved()
        {
            if(mesh!=null)UnityEngine.Object.Destroy(mesh);
            mesh=null;lions.Clear();rotations.Clear();impacts.Clear();palms.Clear();impactPool.Clear();
        }
    }
}
