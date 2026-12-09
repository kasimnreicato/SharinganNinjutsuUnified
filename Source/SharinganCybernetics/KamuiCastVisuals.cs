using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    internal sealed class KamuiVisualBurst
    {
        internal Vector3 position;
        internal float radius;
        internal int start, lifetime;
        internal bool opening, tear;
    }
    internal sealed class KamuiVisualWarmup
    {
        internal Pawn caster;
        internal Stance_Warmup stance;
        internal int duration;
        internal string ability;
    }

    // Only transient draw state. No spawned Things, damage, resource payments or saved targets.
    public sealed class MapComponent_KamuiCastVisuals : MapComponent
    {
        private readonly List<KamuiVisualBurst> bursts = new List<KamuiVisualBurst>();
        private readonly Dictionary<Pawn,int> eyeUntil = new Dictionary<Pawn,int>();
        private readonly Dictionary<Pawn,KamuiVisualWarmup> warmups = new Dictionary<Pawn,KamuiVisualWarmup>();
        private readonly KamuiSpiralBatch batch = new KamuiSpiralBatch();
        internal int BurstCount => bursts.Count;
        internal int WarmupCount => warmups.Count;
        internal int EyeCount => eyeUntil.Count;
        private static int Now => Find.TickManager.TicksGame;
        public MapComponent_KamuiCastVisuals(Map map) : base(map) { }
        internal void Eye(Pawn pawn)
        {
            if (pawn?.Spawned != true || pawn.Map != map || pawn.Dead) return;
            eyeUntil[pawn] = Now + 36;
        }
        internal void Burst(Vector3 at,float radius,bool opening,bool tear=false)
        {
            if (!at.ToIntVec3().InBounds(map)) return;
            if (bursts.Count >= 32) bursts.RemoveAt(0);
            bursts.Add(new KamuiVisualBurst{position=at,radius=Mathf.Clamp(radius,.28f,1.15f),
                opening=opening,tear=tear,start=Now,lifetime=tear?34:48});
        }
        internal void Track(Pawn caster,Stance stance)
        {
            if (caster == null) return;
            if (!(stance is Stance_Warmup warmup) || !(warmup.verb is Verb_CastAbility verb) ||
                !KamuiCastVisuals.IsKamui(verb.Ability?.def?.defName) || caster.Map != map)
            { warmups.Remove(caster); return; }
            if (warmups.Count >= 32 && !warmups.ContainsKey(caster)) return;
            warmups[caster] = new KamuiVisualWarmup{caster=caster,stance=warmup,
                duration=Math.Max(1,warmup.ticksLeft),ability=verb.Ability.def.defName};
        }
        internal static bool Live(KamuiVisualWarmup w,Map map) => w.caster?.Spawned == true && !w.caster.Dead &&
            w.caster.Map == map && w.caster.stances?.curStance == w.stance && w.stance.ticksLeft > 0;
        internal float EyeOpacity(Pawn pawn)
        {
            if (pawn?.Spawned != true || pawn.Map != map || pawn.Dead) return 0;
            if (warmups.TryGetValue(pawn,out var w) && Live(w,map)) return .7f;
            return eyeUntil.TryGetValue(pawn,out int until) ? Mathf.Clamp01((until-Now)/18f) : 0;
        }
        internal void Expire(int now)
        {
            if(bursts.Count>0)bursts.RemoveAll(b => now < b.start || now-b.start >= b.lifetime);
            if(eyeUntil.Count>0)foreach(var pawn in eyeUntil.Keys.Where(p => p == null || p.Destroyed || !p.Spawned || p.Map != map || p.Dead || eyeUntil[p] <= now).ToList()) eyeUntil.Remove(pawn);
            if(warmups.Count>0)foreach(var pawn in warmups.Keys.Where(p => !Live(warmups[p],map)).ToList()) warmups.Remove(pawn);
        }
        public override void MapComponentTick() => Expire(Now);
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            foreach(var pawn in map.mapPawns.AllPawnsSpawned) Track(pawn,pawn.stances?.curStance);
        }
        internal void BuildFrame(int now)
        {
            Expire(now); batch.Begin();
            foreach(var w in warmups.Values)
            {
                if (w.ability != "SC_KamuiTransport" && w.ability != "SC_KamuiWarp") continue;
                Thing target = w.stance.focusTarg.Thing;
                if (target?.Spawned != true || target.Map != map || target.Destroyed) continue;
                Vector3 at = KamuiCastVisuals.Center(target);
                if (Hidden(at)) continue;
                float progress = Mathf.Clamp01(1f-w.stance.ticksLeft/(float)w.duration);
                float radius = KamuiCastVisuals.Radius(target) * Mathf.Lerp(.25f,1f,Mathf.SmoothStep(0,1,progress));
                batch.Spiral(at,radius,now*.07f,.18f+.42f*progress,false,w.ability=="SC_KamuiWarp");
            }
            foreach(var b in bursts)
            {
                if (Hidden(b.position)) continue;
                float t = Mathf.Clamp01((now-b.start)/(float)b.lifetime);
                batch.Spiral(b.position,KamuiCastVisuals.RadiusAt(b.radius,t,b.opening),now*.085f,
                    KamuiCastVisuals.OpacityAt(t),b.opening,b.tear);
            }
            batch.Upload();
        }
        private bool Hidden(Vector3 at) => !at.ToIntVec3().InBounds(map) || map.fogGrid != null && map.fogGrid.IsFogged(at.ToIntVec3());
        public override void MapComponentDraw()
        {
            if (Find.CurrentMap != map || bursts.Count==0 && warmups.Count==0) return;
            BuildFrame(Now); batch.Draw();
        }
        public override void MapRemoved()
        { bursts.Clear(); eyeUntil.Clear(); warmups.Clear(); batch.Clear(); }
    }

    internal sealed class KamuiEyeAnchorWorker : PawnRenderNodeWorker_HediffEye
    {
        internal bool Anchor(Pawn pawn,Rot4 facing,string tag,out Vector3 offset)
        {
            var parms = new PawnDrawParms{pawn=pawn,facing=facing};
            if (TryGetWoundAnchor(tag,parms,out var anchor))
            {
                PawnDrawUtility.CalcAnchorData(pawn,anchor,facing,out offset,out var rotation);
                return true;
            }
            offset=Vector3.zero;return false;
        }
    }
    internal static class KamuiCastVisuals
    {
        private static readonly KamuiEyeAnchorWorker eyeAnchor = new KamuiEyeAnchorWorker();
        private static readonly KamuiSpiralBatch eye = new KamuiSpiralBatch();
        private static int eyeBuilt = int.MinValue;
        internal static bool IsKamui(string id) => id != null && id.StartsWith("SC_Kamui",StringComparison.Ordinal);
        internal static bool Targets(string id) => id == "SC_KamuiTransport" || id == "SC_KamuiWarp";
        internal static Vector3 Center(Thing thing)
        {
            Vector3 at=thing.DrawPos, cell=thing.Position.ToVector3Shifted();
            // A just-transferred pawn can briefly retain its old-map tween position.
            if(thing.Map==null || !at.ToIntVec3().InBounds(thing.Map) || (at-cell).sqrMagnitude>4f)at=cell;
            return at+new Vector3(0,0,thing is Pawn ? .14f : 0f);
        }
        internal static Vector3 CaptureCenter(Thing thing) => thing.Position.ToVector3Shifted()+new Vector3(0,0,thing is Pawn ? .14f : 0f);
        internal static float Radius(Thing thing) => thing is Pawn pawn ? Mathf.Clamp(Mathf.Sqrt(Mathf.Max(.1f,pawn.BodySize))*.62f,.35f,1.15f) :
            Mathf.Clamp(Mathf.Max(thing.def.size.x,thing.def.size.z)*.38f,.28f,1.15f);
        internal static float RadiusAt(float radius,float progress,bool opening) => radius *
            (opening?Mathf.Lerp(.03f,1f,Mathf.SmoothStep(0,1,Mathf.Clamp01(progress))):
                Mathf.Lerp(1f,.025f,Mathf.SmoothStep(0,1,Mathf.Clamp01(progress))));
        internal static float OpacityAt(float progress) => Mathf.Clamp01((1f-progress)*2.5f)*.85f;
        internal static void Eye(Pawn pawn) => (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiCastVisuals>(pawn?.Map))?.Eye(pawn);
        internal static void Transfer(Thing thing,Map source,Vector3 origin)
        {
            if (thing?.Spawned != true || source == null) return;
            var before=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiCastVisuals>(source));
            var after=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiCastVisuals>(thing.Map));
            if(before==null && after==null)return;
            float radius=Radius(thing);
            before?.Burst(origin,radius,false);
            if(after!=null)after.Burst(Center(thing),radius,true);
        }
        internal static void Warp(Pawn caster,Thing target)
        {
            Eye(caster);
            if(target?.Spawned == true && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiCastVisuals>(target.Map)) is MapComponent_KamuiCastVisuals v) v.Burst(Center(target),Radius(target),false,true);
        }
        internal static Vector3 FallbackEye(Rot4 facing,bool left,float scale)
        {
            if(facing==Rot4.East)return new Vector3(.12f,0,.045f)*scale;
            if(facing==Rot4.West)return new Vector3(-.12f,0,.045f)*scale;
            return new Vector3(left?-.105f:.105f,0,-.025f)*scale;
        }
        internal static bool EyeVisible(Rot4 facing) => facing != Rot4.North;
        internal static void DrawEye(Pawn pawn,PawnRenderer renderer,Vector3 at,Rot4 facing)
        {
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed || Find.CurrentMap != pawn.Map || !EyeVisible(facing)) return;
            var visuals=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiCastVisuals>(pawn.Map));
            float opacity=visuals?.EyeOpacity(pawn)??0;
            if(opacity<=0)return;
            var parts=MangekyoTechniqueUtility.TechniqueComps(pawn).Where(c=>c.HasTechnique(MangekyoTechnique.Kamui))
                .Select(c=>c.parent.Part).Where(p=>p!=null).ToList();
            var part=parts.FirstOrDefault(p=>p.visibleHediffRots==null || p.visibleHediffRots.Contains(facing));
            if(part==null && parts.Count>0)return;
            if(part==null)part=MangekyoTechniqueUtility.SelectRinneganEye(pawn,MangekyoTechnique.Kamui)?.parent.Part;
            if(part?.visibleHediffRots!=null && !part.visibleHediffRots.Contains(facing))return;
            float scale=Mathf.Clamp(Mathf.Sqrt(Mathf.Max(.1f,pawn.BodySize)),.6f,1.4f);
            string tag=part?.woundAnchorTag??(facing==Rot4.West?"LeftEye":"RightEye");
            Vector3 offset;
            if(!eyeAnchor.Anchor(pawn,facing,tag,out offset))offset=FallbackEye(facing,tag=="LeftEye",scale);
            Vector3 position=at+renderer.BaseHeadOffsetAt(facing)+offset;
            var shell=SusanooForms.Active(pawn);
            if(shell!=null)
            {
                int tick=Find.TickManager.TicksGame;
                float pilotScale=SusanooPilotPosition.PilotScale(shell,tick);
                Vector3 pilot=Vector3.Lerp(SusanooForms.PilotOffset(Math.Max(0,shell.PreviousForm),facing),
                    SusanooForms.PilotOffset(shell.Form,facing),SusanooVisualMesh.Smooth(shell.VisualProgress(tick)));
                position=at+pilot+(renderer.BaseHeadOffsetAt(facing)+offset)*pilotScale;scale*=pilotScale;
            }
            position.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.04f;
            int now=Find.TickManager.TicksGame;
            if(eyeBuilt!=now)
            {
                eyeBuilt=now;eye.Begin();eye.Spiral(Vector3.zero,1f,now*.105f,1f,false,false,true);eye.Upload();
            }
            eye.DrawAt(position,.068f*scale,opacity);
        }
    }

    internal sealed class KamuiSpiralBatch
    {
        private Mesh mesh;
        private Material material;
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<Color> colors=new List<Color>();
        private readonly List<int> triangles=new List<int>();
        private static readonly Material[] fades=new Material[16];
        internal int VertexCount => vertices.Count;
        internal void Begin(){vertices.Clear();colors.Clear();triangles.Clear();}
        private void Line(Vector3 a,Vector3 b,float width,Color color)
        {
            Vector3 side=Vector3.Cross(Vector3.up,b-a).normalized*width*.5f;int n=vertices.Count;
            vertices.Add(a-side);vertices.Add(a+side);vertices.Add(b+side);vertices.Add(b-side);
            for(int j=0;j<4;j++)colors.Add(color);
            if(Vector3.Cross(vertices[n+1]-vertices[n],vertices[n+2]-vertices[n]).y<0)
            {triangles.Add(n);triangles.Add(n+2);triangles.Add(n+1);triangles.Add(n);triangles.Add(n+3);triangles.Add(n+2);}
            else{triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);}
        }
        private static Vector3 P(float radius,float angle)=>new Vector3(Mathf.Cos(angle)*radius,0,Mathf.Sin(angle)*radius);
        internal void Spiral(Vector3 center,float radius,float phase,float opacity,bool opening,bool tear,bool isEye=false)
        {
            if(radius<=0||opacity<=0)return;
            center.y=isEye?0:AltitudeLayer.MoteOverhead.AltitudeFor()+.01f;
            for(int arm=0;arm<3;arm++)for(int i=0;i<36;i++)
            {
                float t=i/36f,u=(i+1)/36f;
                float a=arm*Mathf.PI*2f/3f+(opening?-1:1)*(1f-t)*6.8f+phase*(1.4f-t*.7f);
                float b=arm*Mathf.PI*2f/3f+(opening?-1:1)*(1f-u)*6.8f+phase*(1.4f-u*.7f);
                Vector3 p=center+P(radius*(.025f+.95f*t),a),q=center+P(radius*(.025f+.95f*u),b);
                float width=radius*(.022f+.035f*t)*(tear?1.3f:1f);
                Color ink=isEye?new Color(.58f,.015f,.05f,opacity*(.55f+.3f*t)):new Color(.18f,.055f,.28f,opacity*(.35f+.5f*t));
                Line(p,q,width,ink);
                Line(p+new Vector3(radius*.018f,0,0),q+new Vector3(radius*.018f,0,0),width*.45f,new Color(.008f,.005f,.015f,opacity*.8f));
            }
            for(int i=0;i<18;i++)
            {
                float a=i*Mathf.PI/9f+phase;
                Line(center+P(radius*.73f,a),center+P(radius*.99f,a+.32f),radius*.014f,new Color(.012f,.008f,.022f,opacity*.65f));
            }
        }
        internal void Upload()
        {
            if(mesh==null)mesh=new Mesh();
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
        }
        internal void Draw()
        {
            if(vertices.Count==0)return;
            if(material==null)material=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0);
        }
        internal void DrawAt(Vector3 at,float size,float opacity)
        {
            if(vertices.Count==0)return;
            int fade=Mathf.Clamp(Mathf.CeilToInt(opacity*16)-1,0,15);
            if(fades[fade]==null)fades[fade]=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,new Color(1,1,1,(fade+1)/16f));
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(at,Quaternion.identity,new Vector3(size,1,size)),fades[fade],0);
        }
        internal void Clear(){if(mesh!=null){mesh.Clear();UnityEngine.Object.Destroy(mesh);}mesh=null;Begin();}
    }

    [HarmonyPatch(typeof(Pawn_StanceTracker),nameof(Pawn_StanceTracker.SetStance))]
    internal static class KamuiWarmupVisualPatch
    {
        private static void Postfix(Pawn_StanceTracker __instance,Stance __0)
        { (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiCastVisuals>(__instance.pawn?.Map))?.Track(__instance.pawn,__0); }
    }
    [HarmonyPatch(typeof(PawnRenderer),nameof(PawnRenderer.RenderPawnAt),new[]{typeof(Vector3),typeof(Rot4?),typeof(bool)})]
    internal static class KamuiEyeVisualPatch
    {
        private static void Postfix(PawnRenderer __instance,Pawn ___pawn,Vector3 drawLoc,Rot4? rotOverride)
        { if(___pawn!=null)KamuiCastVisuals.DrawEye(___pawn,__instance,drawLoc,rotOverride??___pawn.Rotation); }
    }
}
