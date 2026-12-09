using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    internal static class MajesticSusanoo
    {
        internal const int Duration=270;
        internal static bool Eligible(Pawn p)=>p?.Spawned==true&&!p.Dead&&!p.Downed&&
            !p.InMentalState&&!JinchurikiHost.Suppressed(p)&&
            JinchurikiHost.Record(p) is TailedBeastRecord r&&!r.reservoir.rampaging&&
            JinchurikiChakraPool.Spendable(p)>0&&r.reservoir.bond.Stage>=2&&r.reservoir.bond.mode==BeastChakraMode.Beast&&
            r.reservoir.bond.transformed&&!r.reservoir.bond.Transitioning;
        internal static bool Active(Pawn p)=>SusanooForms.Active(p) is HediffComp_SusanooShield c&&
            c.Form==5&&c.majestic&&Eligible(p);
        internal static float Progress(HediffComp_SusanooShield c,int now)=>c.majesticStart<0?1:
            Mathf.Clamp01((now-c.majesticStart)/(float)Duration);
        internal static bool Start(Pawn p)
        {
            var c=SusanooForms.Active(p);
            if(c==null||c.Form!=5||!Eligible(p)||c.majestic)return false;
            c.majestic=true;c.majesticStart=Find.TickManager.TicksGame;
            p.Drawer?.renderer?.SetAllGraphicsDirty();return true;
        }
        internal static Command_Action Command(Pawn p)
        {
            var c=SusanooForms.Active(p);
            var command=new Command_Action{defaultLabel=NinjaLocalization.T(c?.majestic==true?"SC_MajesticDismiss":"SC_Majestic"),
                defaultDesc=NinjaLocalization.T("SC_MajesticDesc"),
                icon=ContentFinder<Texture2D>.Get("Things/Pawn/Susanoo/SusanooPerfect",false)??BaseContent.BadTex,
                action=()=>{if(c.majestic){c.majestic=false;c.majesticStart=-1;p.Drawer?.renderer?.SetAllGraphicsDirty();}else Start(p);}};
            if(c?.majestic!=true&&(c?.Form!=5||!Eligible(p)))command.Disable(NinjaLocalization.T("SC_MajesticLocked"));
            return command;
        }
        internal static float Size(int tails)=>new[]{0f,6.5f,6.3f,7.5f,7.2f,7.2f,7f,7f,7.8f,8.5f}[Mathf.Clamp(tails,1,9)];
        internal static Vector3 Hand(Pawn p)
        {
            var r=JinchurikiHost.Record(p);if(r==null)return Vector3.zero;
            float size=Size(r.tails),x=p.Rotation==Rot4.West?-.25f:.25f;
            return new Vector3(x*size,0,-size*.18f);
        }
    }

    internal sealed class MajesticSusanooMesh
    {
        private readonly Mesh body=new Mesh(),fire=new Mesh();
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<Vector2> uv=new List<Vector2>();
        private readonly List<Color> colors=new List<Color>();
        private readonly List<int> triangles=new List<int>();
        private static readonly Dictionary<(int tails,int direction,int palette),Material> materials=
            new Dictionary<(int,int,int),Material>();
        internal static Material BodyMaterial(int tails,Rot4 facing,SusanooPalette palette)
        {
            var key=(tails,facing.AsInt,palette.Index);
            if(!materials.TryGetValue(key,out var material))
                materials[key]=material=palette.Art(MajesticBeastArt.Path(tails,facing));
            return material;
        }
        internal static Vector3 FormationPoint(int tails,Rot4 facing,float u,float v,float p,int now)
        {
            float size=MajesticSusanoo.Size(tails),spread=SusanooVisualMesh.Smooth((p-.08f)/.57f);
            Vector3 target=new Vector3((u-.5f)*size*MajesticBeastArt.Aspect(tails,facing),0,(v-.5f)*size);
            // Chakra starts around the existing beast's torso, then flows outward
            // into its own tails, limbs and helmet instead of replaying humanoid ribs.
            Vector3 core=new Vector3((u-.5f)*size*.25f,0,(v-.5f)*size*.40f);
            Vector3 pos=Vector3.Lerp(core,target,spread);
            float curl=(1-spread)*size*.035f;
            pos.x+=Mathf.Sin(u*31+v*19+now*.13f)*curl;
            pos.z+=Mathf.Sin(v*27-u*11-now*.1f)*curl;
            return pos;
        }
        internal void Draw(Pawn pawn,HediffComp_SusanooShield c,int now,SusanooPalette palette)
        {
            var r=JinchurikiHost.Record(pawn);if(r==null)return;
            int tails=r.tails;Rot4 facing=pawn.Rotation;
            float p=MajesticSusanoo.Progress(c,now),size=MajesticSusanoo.Size(tails);
            Vector3 at=pawn.DrawPos;at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.015f;
            float opacity=SusanooVisualMesh.Smooth((p-.59f)/.37f);
            if(opacity>0)
            {
                float left=facing==Rot4.West?1:0,right=1-left,aspect=MajesticBeastArt.Aspect(tails,facing);
                body.Clear();body.vertices=new[]{new Vector3(-.5f*aspect,0,-.5f),new Vector3(-.5f*aspect,0,.5f),new Vector3(.5f*aspect,0,.5f),new Vector3(.5f*aspect,0,-.5f)};
                body.uv=new[]{new Vector2(left,0),new Vector2(left,1),new Vector2(right,1),new Vector2(right,0)};
                body.triangles=new[]{0,1,2,0,2,3};body.colors=Enumerable.Repeat(new Color(1,1,1,opacity),4).ToArray();body.RecalculateBounds();
                Vector3 scale=new Vector3(size,1,size);
                Graphics.DrawMesh(body,Matrix4x4.TRS(at,Quaternion.identity,scale),BodyMaterial(tails,facing,SusanooPalette.Purple),0);
                // The recolor layer contains only Susanoo armor, preserving the beast's markings.
                if(!palette.IsPurple)
                    Graphics.DrawMesh(body,Matrix4x4.TRS(at+new Vector3(0,.001f,0),Quaternion.identity,scale),BodyMaterial(tails,facing,palette),0);
            }
            if(p<1)
            {
                vertices.Clear();uv.Clear();colors.Clear();triangles.Clear();
                byte[] mask=MajesticBeastArt.Get(tails,facing);
                float strength=SusanooVisualMesh.FlameOpacity(p);
                for(int y=0;y<MajesticBeastArt.Height;y++)for(int x=0;x<MajesticBeastArt.Width;x++)
                {
                    float density=mask[y*MajesticBeastArt.Width+x]/255f;if(density<.07f)continue;
                    float u=(x+.5f)/MajesticBeastArt.Width,v=(y+.5f)/MajesticBeastArt.Height;
                    Vector3 pos=FormationPoint(tails,facing,u,v,p,now);
                    float seed=x*1.37f+y*3.91f,life=Mathf.Repeat(now*.014f+seed*.137f,1);
                    float width=size*.009375f,height=(width/.375f)*(3.9f+Mathf.Sin(seed+now*.11f))*SusanooBurningAura.TipHeightScale;
                    pos.z+=(life-.5f)*size*.06f*SusanooBurningAura.TipHeightScale;
                    for(int j=0;j<3;j++)
                    {
                        float a=j/3f,b=(j+1)/3f;int n=vertices.Count;
                        Point(a,-1);Point(b,-1);Point(b,1);Point(a,1);
                        triangles.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                        void Point(float t,float side)
                        {
                            float bend=Mathf.Sin(seed+now*.09f+t*3)*width*.6f*t;
                            vertices.Add(pos+new Vector3(bend+side*width*(1-t*.3f),0,t*height));
                            uv.Add(new Vector2(side<0?0:1,t));
                            colors.Add(palette.FormationColor(strength*density*(.50f+.32f*Mathf.Sin(life*Mathf.PI))));
                        }
                    }
                }
                fire.Clear();fire.SetVertices(vertices);fire.SetUVs(0,uv);fire.SetColors(colors);fire.SetTriangles(triangles,0);fire.RecalculateBounds();
                Graphics.DrawMesh(fire,Matrix4x4.TRS(at+new Vector3(0,.01f,0),Quaternion.identity,Vector3.one),palette.Formation,0);
            }
        }
        internal void Dispose(){UnityEngine.Object.Destroy(body);UnityEngine.Object.Destroy(fire);}
    }

    [HarmonyPatch]
    internal static class MajesticNativeBeastBody
    {
        private static MethodBase TargetMethod()=>AccessTools.Method(AccessTools.TypeByName("NinjutsuSystem.BeastBondVisual"),"Body");
        private static bool Prefix(Pawn pawn)=>!MajesticSusanoo.Active(pawn)||
            MajesticSusanoo.Progress(SusanooForms.Active(pawn),Find.TickManager.TicksGame)<.59f;
    }
    [HarmonyPatch]
    internal static class MajesticNativeBeastAura
    {
        private static MethodBase TargetMethod()=>AccessTools.Method(AccessTools.TypeByName("NinjutsuSystem.BeastBondVisual"),"Aura");
        private static bool Prefix(Pawn pawn)=>!MajesticSusanoo.Active(pawn);
    }
}
