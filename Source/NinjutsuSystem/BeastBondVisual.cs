using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class BeastBondVisualGeometry
    {
        // The generated sheet is sampled directly; west mirrors the east panel.
        public static Vector2[] SheetUV(Rot4 facing)
        {
            int panel=facing==Rot4.North?2:facing==Rot4.South?0:1;
            float left=panel/3f,right=(panel+1)/3f;
            if(facing==Rot4.West){float temp=left;left=right;right=temp;}
            return new[]{new Vector2(left,0),new Vector2(left,1),new Vector2(right,1),new Vector2(right,0)};
        }
        public static Color Tint(int tails)=>tails==2?new Color(.15f,.65f,1):tails==3?new Color(.22f,.75f,.72f):
            tails==4?new Color(1,.25f,.06f):tails==5?new Color(.95f,.9f,.8f):tails==6?new Color(.7f,.95f,.38f):
            tails==7?new Color(.65f,.9f,.14f):tails==8?new Color(.9f,.24f,.15f):new Color(1,.66f,.08f);
        public static EdoMeshData Aura(int tails,int frame,bool cloak)
        {
            var data=new EdoMeshData();int count=cloak?96:48;Color color=Tint(tails);
            for(int i=0;i<count;i++)
            {
                float age=((i*.6180339f+frame/16f)%1f),angle=i*2.399963f;
                float x=Mathf.Cos(angle)*(.44f+age*.16f),z=Mathf.Sin(angle)*(.62f+age*.15f)+age*.45f;
                float width=(cloak?.13f:.085f)*(1-age*.4f),height=width*(2.8f+age);
                int start=data.vertices.Count;
                data.vertices.Add(new Vector3(x,0,z));data.colors.Add(new Color(color.r,color.g,color.b,(1-age)*.9f));
                foreach(Vector3 edge in new[]{new Vector3(x-width,0,z),new Vector3(x,0,z+height),new Vector3(x+width,0,z),new Vector3(x,0,z-height)})
                {data.vertices.Add(edge);data.colors.Add(new Color(color.r,color.g,color.b,0));}
                for(int j=0;j<4;j++){data.triangles.Add(start);data.triangles.Add(start+1+j);data.triangles.Add(start+1+(j+1)%4);}
            }
            return data;
        }
    }
    [StaticConstructorOnStartup]
    internal static class BeastBondVisual
    {
        private static readonly Mesh[] gold={Sheet(Rot4.North),Sheet(Rot4.East),Sheet(Rot4.South),Sheet(Rot4.West)};
        private static readonly Material golden=MaterialPool.MatFrom("Things/Pawn/TailedBeasts/KuramaChakra/KuramaChakraSheet",ShaderDatabase.Cutout);
        private static readonly Material particles=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,Color.white);
        private static readonly Dictionary<int,Mesh> auras=new Dictionary<int,Mesh>();
        private static readonly Mesh[] transitions=new Mesh[BeastTransitionGeometry.Frames*2];
        private const int RampageFrames=24;
        private static readonly Mesh[,] rampages=new Mesh[9,RampageFrames];
        private static Mesh Create(EdoMeshData data)
        {
            var uv=new Vector2[data.vertices.Count];for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(.5f,.5f);
            var mesh=new Mesh{vertices=data.vertices.ToArray(),triangles=data.triangles.ToArray(),colors=data.colors.ToArray(),uv=uv};mesh.RecalculateBounds();return mesh;
        }
        private static Mesh Sheet(Rot4 facing)
        {
            var mesh=new Mesh{vertices=new[]{new Vector3(-.5f,0,-.5f),new Vector3(-.5f,0,.5f),new Vector3(.5f,0,.5f),new Vector3(.5f,0,-.5f)},
                triangles=new[]{0,1,2,0,2,3},uv=BeastBondVisualGeometry.SheetUV(facing)};mesh.RecalculateBounds();return mesh;
        }
        internal static void Body(Pawn pawn,Vector3 at,Rot4 facing)
        {
            var r=JinchurikiHost.Record(pawn);if(r==null)return;
            GraphicData data=r.beast.kindDef.lifeStages.Last().bodyGraphicData;
            if(r.tails==9)Graphics.DrawMesh(gold[facing.AsInt],Matrix4x4.TRS(at,Quaternion.identity,new Vector3(data.drawSize.x,1,data.drawSize.y)),golden,0);
            else data.Graphic.Draw(at,facing,pawn);
        }
        internal static void Rampage(int tails,Vector3 at,Rot4 facing)
        {
            int frame=(Find.TickManager.TicksGame/3)%RampageFrames;
            var mesh=rampages[tails-1,frame]??=Create(BeastRampageGeometry.Tails(tails,frame,RampageFrames));
            at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.03f;
            float angle=facing==Rot4.East ? -65f : facing==Rot4.West ? 65f : facing==Rot4.North ? 180f : 0f;
            Graphics.DrawMesh(mesh,at,Quaternion.Euler(0,angle,0),particles,0);
        }
        internal static void Aura(Pawn pawn,Vector3 at,Rot4 facing)
        {
            var r=BeastCloakAppearance.Record(pawn);if(r==null)return;
            var b=r.reservoir.bond;
            if(b.Transitioning)
            {
                int step=Mathf.Clamp(Mathf.RoundToInt(b.TransitionProgress*(BeastTransitionGeometry.Frames-1)),0,BeastTransitionGeometry.Frames-1);
                int index=step+(b.transitionLarge?BeastTransitionGeometry.Frames:0);
                if(transitions[index]==null)transitions[index]=Create(BeastTransitionGeometry.Frame(step,b.transitionLarge));
                float size=BeastTransitionGeometry.Scale(b.TransitionProgress,r.beast.kindDef.lifeStages.Last().bodyGraphicData.drawSize.x,b.transitionLarge);
                Vector3 center=at;center.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.025f;
                Graphics.DrawMesh(transitions[index],Matrix4x4.TRS(center,Quaternion.identity,new Vector3(size,1,size)),particles,0);
            }
            if(PawnContourFlames.Draw(pawn,r,at,facing)||b.mode==BeastChakraMode.Off)return;
            int frame=(Find.TickManager.TicksGame/4)%16,key=r.tails*64+(b.mode==BeastChakraMode.Beast?16:0)+frame;
            if(!auras.TryGetValue(key,out Mesh mesh))
            {
                EdoMeshData data=BeastBondVisualGeometry.Aura(r.tails,frame,b.mode==BeastChakraMode.Beast);var uv=new Vector2[data.vertices.Count];
                for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(.5f,.5f);
                mesh=new Mesh{vertices=data.vertices.ToArray(),triangles=data.triangles.ToArray(),colors=data.colors.ToArray(),uv=uv};mesh.RecalculateBounds();auras[key]=mesh;
            }
            at.y=AltitudeLayer.MoteOverhead.AltitudeFor();float scale=b.transformed?3.3f:1;
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(at,Quaternion.identity,new Vector3(scale,1,scale)),particles,0);
        }
    }
    [HarmonyPatch(typeof(PawnRenderer),nameof(PawnRenderer.RenderPawnAt),new[]{typeof(Vector3),typeof(Rot4?),typeof(bool)})]
    internal static class BeastBondRenderPatch
    {
        private static bool Prefix(Pawn ___pawn,Vector3 drawLoc,Rot4? rotOverride)
        {
            var bond=BeastBondGameplay.State(___pawn);
            if(bond?.Transitioning==true&&BeastTransitionGeometry.CoversPawn(bond.TransitionProgress))return false;
            if(!BeastBondGameplay.IsTransformed(___pawn))return true;
            if(!___pawn.Position.Fogged(___pawn.Map))BeastBondVisual.Body(___pawn,drawLoc,rotOverride??___pawn.Rotation);
            return false;
        }
        private static void Postfix(Pawn ___pawn,Vector3 drawLoc,Rot4? rotOverride)
        {
            if(___pawn?.Spawned!=true||___pawn.Dead||___pawn.Position.Fogged(___pawn.Map))return;
            int tails=JinchurikiHost.RampageTails(___pawn);
            if(tails>0)BeastBondVisual.Rampage(tails,drawLoc,rotOverride??___pawn.Rotation);
            else if(BeastCloakAppearance.State(___pawn) is BeastBondState bond&&(bond.mode!=BeastChakraMode.Off||bond.Transitioning))
                BeastBondVisual.Aura(___pawn,drawLoc,rotOverride??___pawn.Rotation);
        }
    }
}
