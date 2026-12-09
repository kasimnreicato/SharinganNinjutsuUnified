using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public struct FlameContourEdge
    {
        public Vector2 a,b,normal;
        public FlameContourEdge(Vector2 a,Vector2 b,Vector2 normal){this.a=a;this.b=b;this.normal=normal;}
    }
    // Pure alpha extraction is separately testable without a camera/GPU. Flood fill
    // from outside ignores holes inside clothes/eyes: those are not an outer edge.
    public static class PawnContourGeometry
    {
        public const int MaxFlames=80,MotionFrames=16,MaxEdges=4096;
        public static FlameContourEdge[] Extract(byte[] alpha,int width,int height,float worldWidth,float worldHeight)
        {
            if(alpha==null||width<2||height<2||width>256||height>256||alpha.Length!=width*height)
                return new FlameContourEdge[0];
            var outside=new bool[alpha.Length];var queue=new Queue<int>();
            Action<int> push=i=>{if(!outside[i]&&alpha[i]<48){outside[i]=true;queue.Enqueue(i);}};
            for(int x=0;x<width;x++){push(x);push((height-1)*width+x);}
            for(int y=0;y<height;y++){push(y*width);push(y*width+width-1);}
            while(queue.Count>0)
            {
                int i=queue.Dequeue(),x=i%width,y=i/width;
                if(x>0)push(i-1);if(x<width-1)push(i+1);if(y>0)push(i-width);if(y<height-1)push(i+width);
            }
            var result=new List<FlameContourEdge>();float dx=worldWidth/width,dz=worldHeight/height;
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                int i=y*width+x;if(alpha[i]<48)continue;
                float a=x*dx-worldWidth*.5f,b=y*dz-worldHeight*.5f;
                if(x==0||outside[i-1])result.Add(new FlameContourEdge(new Vector2(a,b),new Vector2(a,b+dz),Vector2.left));
                if(x==width-1||outside[i+1])result.Add(new FlameContourEdge(new Vector2(a+dx,b+dz),new Vector2(a+dx,b),Vector2.right));
                if(y==0||outside[i-width])result.Add(new FlameContourEdge(new Vector2(a+dx,b),new Vector2(a,b),Vector2.down));
                if(y==height-1||outside[i+width])result.Add(new FlameContourEdge(new Vector2(a,b+dz),new Vector2(a+dx,b+dz),Vector2.up));
            }
            if(result.Count<=MaxEdges)return result.ToArray();
            var bounded=new FlameContourEdge[MaxEdges];for(int i=0;i<bounded.Length;i++)bounded[i]=result[i*result.Count/MaxEdges];return bounded;
        }
        public static EdoMeshData Outline(FlameContourEdge[] edges,float scale)
        {
            var data=new EdoMeshData();Color white=new Color(1,.97f,.57f),gold=new Color(1,.68f,.02f),orange=new Color(1,.28f,.008f);
            foreach(var e in edges)
            {
                int start=data.vertices.Count;
                foreach(var p in new[]{e.a,e.b})
                {
                    var n=e.normal*scale;
                    BeastTransitionGeometry.Vertex(data,new Vector3(p.x-n.x*.008f,0,p.y-n.y*.008f),white,.85f);
                    BeastTransitionGeometry.Vertex(data,new Vector3(p.x+n.x*.018f,0,p.y+n.y*.018f),gold,.85f);
                    BeastTransitionGeometry.Vertex(data,new Vector3(p.x+n.x*.05f,0,p.y+n.y*.05f),orange,.55f);
                    BeastTransitionGeometry.Vertex(data,new Vector3(p.x+n.x*.11f,0,p.y+n.y*.11f),orange,0);
                }
                for(int j=0;j<3;j++)BeastTransitionGeometry.Quad(data,start+j,start+j+1,start+j+5,start+j+4);
            }
            return data;
        }
        public static EdoMeshData Flames(FlameContourEdge[] edges,int frame,float scale)
        {
            var data=new EdoMeshData();int count=Math.Min(MaxFlames,edges.Length);float t=Mathf.Repeat(frame,MotionFrames)/(float)MotionFrames;
            for(int i=0;i<count;i++)
            {
                var e=edges[i*edges.Length/count];float age=Mathf.Repeat(i*.6180339f+t,1);
                // Birth is exactly on an exterior alpha edge; detached wisps rise from it.
                Vector2 p=(e.a+e.b)*.5f+e.normal*(age*.035f*scale)+Vector2.up*(age*.12f*scale);
                BeastTransitionGeometry.Tongue(data,p,(.025f+(i%3)*.009f)*scale*(1-age*.4f),
                    (.16f+age*.25f)*scale,Mathf.Sin(i*2.4f+t*6.28f)*.09f*scale,
                    i+t*6.28f,new Color(1,.29f,.008f),(1-age*.65f)*.85f);
            }
            return data;
        }
        public static Color GateColor(int gate)=>gate>=8?new Color(1,.08f,.025f):gate==7?new Color(.15f,.65f,1):new Color(.15f,1,.32f);
        public static EdoMeshData GateOutline(FlameContourEdge[] edges,float scale,int gate)
        {
            var data=Outline(edges,scale);Color color=GateColor(gate);
            for(int i=0;i<data.colors.Count;i++)
            {float alpha=data.colors[i].a;var c=i%4<2?Color.Lerp(Color.white,color,i%4==0?.45f:.75f):color;c.a=alpha;data.colors[i]=c;}
            return data;
        }
    }

    internal static class PawnContourFlames
    {
        private sealed class Stamp {internal int version;}
        private sealed class Entry
        {
            internal System.WeakReference<Pawn> pawn;internal int facing,version,lastUsed,capturedAt;internal bool beast;
            internal Mesh outline;internal readonly Mesh[] flames=new Mesh[PawnContourGeometry.MotionFrames];
            internal readonly Mesh[] gates=new Mesh[3];
            internal FlameContourEdge[] edges;internal float scale;
            internal readonly MaterialPropertyBlock block=new MaterialPropertyBlock();
            internal void Destroy(){if(outline!=null)UnityEngine.Object.Destroy(outline);foreach(var mesh in flames)if(mesh!=null)UnityEngine.Object.Destroy(mesh);foreach(var mesh in gates)if(mesh!=null)UnityEngine.Object.Destroy(mesh);}
        }
        private static readonly ConditionalWeakTable<Pawn,Stamp> stamps=new ConditionalWeakTable<Pawn,Stamp>();
        private static readonly List<Entry> cache=new List<Entry>();
        private static System.WeakReference<Game> game;
        private static int captureFrame=-1;
        private static Material material;
        private const int Resolution=128,MaxEntries=64;
        internal static void Invalidate(Pawn pawn){if(pawn!=null)Interlocked.Increment(ref stamps.GetValue(pawn,_=>new Stamp()).version);}
        private static Mesh Mesh(EdoMeshData data)
        {
            var uv=new Vector2[data.vertices.Count];for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(.5f,.5f);
            var mesh=new Mesh{vertices=data.vertices.ToArray(),triangles=data.triangles.ToArray(),colors=data.colors.ToArray(),uv=uv};mesh.RecalculateBounds();return mesh;
        }
        private static readonly System.Reflection.FieldInfo TreeOldParmsField = AccessTools.Field(typeof(PawnRenderTree), "oldParms");
        private static readonly System.Reflection.FieldInfo RendererResultsField = AccessTools.Field(typeof(PawnRenderer), "results");
        private static readonly System.Reflection.FieldInfo ResultsValidField = RendererResultsField?.FieldType != null ? AccessTools.Field(RendererResultsField.FieldType, "valid") : null;
        internal static void ResetPreRenderValidity(PawnRenderer renderer)
        {
            if (renderer == null || RendererResultsField == null || ResultsValidField == null) return;
            try
            {
                object boxed = RendererResultsField.GetValue(renderer);
                if (boxed == null) return;
                if ((bool)ResultsValidField.GetValue(boxed))
                {
                    ResultsValidField.SetValue(boxed, false);
                    RendererResultsField.SetValue(renderer, boxed);
                }
            }
            catch { }
        }
        private static byte[] HumanAlpha(Pawn pawn,Rot4 facing)
        {
            // Never run PawnCacheRenderer mid-frame on a flying or animated pawn (e.g. Milira flight animations)
            // or an unresolved render tree: RenderCache mutates PawnRenderTree state and can blank custom race nodes.
            var renderer = pawn?.Drawer?.renderer;
            var tree = renderer?.renderTree;
            if (renderer == null || tree == null || !tree.Resolved || pawn.Flying || renderer.CurAnimation != null)
                return null;
            var active=RenderTexture.active;var camera=Find.PawnCacheCamera;Rect rect=camera.rect;
            var target=camera.targetTexture;var position=camera.transform.position;float zoom=camera.orthographicSize;
            RenderTexture rt=null;Texture2D copy=null;
            try
            {
                rt=RenderTexture.GetTemporary(Resolution,Resolution,24,RenderTextureFormat.ARGB32);
                camera.rect=new Rect(0,0,1,1);
                // Same native renderer/2-world-unit frame as the normal pawn atlas.
                // RenderCache bypasses RenderPawnAt: no recursion and no effect capture.
                Find.PawnCacheRenderer.RenderPawn(pawn,rt,Vector3.zero,1,0,facing);
                RenderTexture.active=rt;copy=new Texture2D(Resolution,Resolution,TextureFormat.RGBA32,false);
                copy.ReadPixels(new Rect(0,0,Resolution,Resolution),0,0,false);
                return copy.GetPixels32().Select(c=>c.a).ToArray();
            }
            finally
            {
                if (TreeOldParmsField != null)
                {
                    try { TreeOldParmsField.SetValue(tree, default(PawnDrawParms)); } catch { }
                }
                camera.rect=rect;camera.transform.position=position;camera.orthographicSize=zoom;camera.targetTexture=target;
                RenderTexture.active=active;if(copy!=null)UnityEngine.Object.Destroy(copy);if(rt!=null)RenderTexture.ReleaseTemporary(rt);
            }
        }
        private static byte[] BeastAlpha(TailedBeastRecord record,Rot4 facing)
        {
            var data=record.beast.kindDef.lifeStages.Last().bodyGraphicData;
            Texture2D texture=record.tails==9?ContentFinder<Texture2D>.Get("Things/Pawn/TailedBeasts/KuramaChakra/KuramaChakraSheet"):
                data.Graphic.MatAt(facing).mainTexture as Texture2D;
            if(texture==null)return null;Texture2D readable=null;RenderTexture temporary=null,active=RenderTexture.active;
            try
            {
                if(texture.isReadable)readable=texture;
                else
                {
                    temporary=RenderTexture.GetTemporary(texture.width,texture.height,0,RenderTextureFormat.ARGB32);
                    Graphics.Blit(texture,temporary);RenderTexture.active=temporary;
                    readable=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
                    readable.ReadPixels(new Rect(0,0,texture.width,texture.height),0,0,false);
                }
                Color32[] pixels=readable.GetPixels32();var alpha=new byte[Resolution*Resolution];
                int panel=record.tails==9?(facing==Rot4.North?2:facing==Rot4.South?0:1):0;
                int width=record.tails==9?readable.width/3:readable.width;
                for(int y=0;y<Resolution;y++)for(int x=0;x<Resolution;x++)
                {
                    int sx=x*width/Resolution;if(facing==Rot4.West)sx=width-1-sx;
                    alpha[y*Resolution+x]=pixels[(y*readable.height/Resolution)*readable.width+panel*width+sx].a;
                }
                return alpha;
            }
            finally
            {
                RenderTexture.active=active;if(readable!=null&&readable!=texture)UnityEngine.Object.Destroy(readable);
                if(temporary!=null)RenderTexture.ReleaseTemporary(temporary);
            }
        }
        private static Entry Get(Pawn pawn,TailedBeastRecord record,Rot4 facing)
        {
            if(game==null||!game.TryGetTarget(out Game previous)||previous!=Current.Game)
            {foreach(var item in cache)item.Destroy();cache.Clear();game=new System.WeakReference<Game>(Current.Game);captureFrame=-1;}
            int version=stamps.GetValue(pawn,_=>new Stamp()).version,now=Find.TickManager.TicksGame;bool beast=record?.reservoir.bond.transformed==true;
            var found=cache.FirstOrDefault(e=>e.pawn.TryGetTarget(out Pawn owner)&&owner==pawn&&e.facing==facing.AsInt&&e.beast==beast);
            if(found!=null)
            {
                found.lastUsed=now;
                if(found.version==version&&(found.outline!=null||now-found.capturedAt<600)||now-found.capturedAt<60)return found;
            }
            // At most one GPU readback per rendered frame. Active entries are never
            // evicted to make room for a crowd, which would cause capture thrashing.
            if(captureFrame==Time.frameCount)return null;
            if(found==null&&cache.Count>=MaxEntries)
            {
                var stale=cache.FirstOrDefault(e=>!e.pawn.TryGetTarget(out Pawn owner)||!owner.Spawned||now-e.lastUsed>600);
                if(stale==null)return null;stale.Destroy();cache.Remove(stale);
            }
            captureFrame=Time.frameCount;
            if(found!=null){found.Destroy();cache.Remove(found);}
            found=new Entry{pawn=new System.WeakReference<Pawn>(pawn),facing=facing.AsInt,beast=beast,version=version,lastUsed=now,capturedAt=now};cache.Add(found);
            try
            {
                var size=beast?record.beast.kindDef.lifeStages.Last().bodyGraphicData.drawSize:new Vector2(2,2);
                var alpha=beast?BeastAlpha(record,facing):HumanAlpha(pawn,facing);
                found.edges=PawnContourGeometry.Extract(alpha,Resolution,Resolution,beast?size.x:2,beast?size.y:2);
                if(found.edges.Length<8)return found;
                found.scale=beast?Mathf.Max(.7f,size.x*.22f):1;
                found.outline=Mesh(PawnContourGeometry.Outline(found.edges,found.scale));
            }
            catch(Exception e){Log.WarningOnce("[NinjutsuSystem] Contour capture unavailable; using cached fallback flames. "+e.GetType().Name,18417346);}
            return found;
        }
        internal static bool Draw(Pawn pawn,TailedBeastRecord record,Vector3 at,Rot4 facing)
        {
            var entry=Get(pawn,record,facing);if(entry?.outline==null)return false;
            if(material==null)material=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
            var bond=record.reservoir.bond;float strength=bond.mode==BeastChakraMode.Beast?1:.72f;
            if(bond.Transitioning)strength=Mathf.Max(strength,Mathf.SmoothStep(0,1,Mathf.Clamp01(bond.TransitionProgress/.3f)));
            entry.block.SetColor(ShaderPropertyIDs.Color,new Color(1,1,1,strength));
            at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.012f;var matrix=Matrix4x4.TRS(at,Quaternion.identity,Vector3.one);
            Graphics.DrawMesh(entry.outline,matrix,material,0,null,0,entry.block);
            int frame=(Find.TickManager.TicksGame/4)%PawnContourGeometry.MotionFrames;
            if(entry.flames[frame]==null)entry.flames[frame]=Mesh(PawnContourGeometry.Flames(entry.edges,frame,entry.scale));
            Graphics.DrawMesh(entry.flames[frame],matrix,material,0,null,0,entry.block);return true;
        }
        internal static void DrawGates(Pawn pawn,Vector3 at,Rot4 facing,int gate)
        {
            var entry=Get(pawn,null,facing);if(entry?.edges==null||entry.edges.Length<8)return;
            if(material==null)material=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
            int color=gate>=8?2:gate==7?1:0;if(entry.gates[color]==null)entry.gates[color]=Mesh(PawnContourGeometry.GateOutline(entry.edges,entry.scale,gate));
            entry.block.SetColor(ShaderPropertyIDs.Color,new Color(1,1,1,.66f+gate*.035f));at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.016f;
            Graphics.DrawMesh(entry.gates[color],Matrix4x4.TRS(at,Quaternion.identity,Vector3.one),material,0,null,0,entry.block);
        }
        internal static bool TrySample(Pawn pawn,int index,int count,float phase,out Vector3 offset,out Vector3 outward)
        {
            offset=outward=Vector3.zero;if(pawn==null||count<=0)return false;
            var entry=cache.FirstOrDefault(e=>!e.beast&&e.facing==pawn.Rotation.AsInt&&e.pawn.TryGetTarget(out Pawn owner)&&owner==pawn);
            if(entry?.edges==null||entry.edges.Length<8)return false;
            int at=Mathf.FloorToInt(Mathf.Repeat((index+phase)/count,1)*entry.edges.Length);var edge=entry.edges[at];
            offset=new Vector3((edge.a.x+edge.b.x)*.5f,0,(edge.a.y+edge.b.y)*.5f);outward=new Vector3(edge.normal.x,0,edge.normal.y);return true;
        }
    }
    public static class PawnBodyContour
    {public static bool TrySample(Pawn pawn,int index,int count,float phase,out Vector3 offset,out Vector3 outward)=>PawnContourFlames.TrySample(pawn,index,count,phase,out offset,out outward);}
    [HarmonyPatch(typeof(PawnRenderer),nameof(PawnRenderer.RenderPawnAt),new[]{typeof(Vector3),typeof(Rot4?),typeof(bool)})]
    internal static class EightGatesContourRender
    {
        private static void Postfix(Pawn ___pawn,Vector3 drawLoc,Rot4? rotOverride)
        {
            if(___pawn?.Spawned!=true||___pawn.Dead||___pawn.Position.Fogged(___pawn.Map)||BeastBondGameplay.IsTransformed(___pawn))return;
            var gates=___pawn.health?.hediffSet?.hediffs.FirstOrDefault(h=>h.def?.defName=="NS_EightGatesActive");
            if(gates!=null&&!___pawn.health.hediffSet.hediffs.Any(h=>h.def?.defName=="SC_NightGuyDash"))
                PawnContourFlames.DrawGates(___pawn,drawLoc,rotOverride??___pawn.Rotation,Mathf.Clamp(Mathf.RoundToInt(gates.Severity),1,8));
        }
    }
    [HarmonyPatch(typeof(PawnRenderer),nameof(PawnRenderer.SetAllGraphicsDirty))]
    internal static class BeastContourDirtyPatch
    {
        private static void Postfix(PawnRenderer __instance,Pawn ___pawn)
        {
            PawnContourFlames.ResetPreRenderValidity(__instance);
            PawnContourFlames.Invalidate(___pawn);
        }
    }
}

