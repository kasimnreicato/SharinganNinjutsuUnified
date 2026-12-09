using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    internal static class SusanooForms
    {
        internal static int Duration(int stage)=>150+Mathf.Clamp(stage,0,5)*24;
        internal static readonly string[] Defs={"SC_SusanooRibsActive","SC_SusanooActive","SC_SusanooHalfActive","SC_SusanooArmorActive","SC_SusanooLeggedActive","SC_SusanooCompleteActive"};
        internal static readonly string[] Textures={"Ribs","Skeleton","Flesh","Armor","Legged","Perfect"};
        internal static readonly int[] Days={0,2,10,16,23,30};
        internal static readonly float[] Shields={360,600,1200,1600,2000,2400};
        internal static readonly float[] Attacks={1.3f,1.7f,3.7f,5.2f,7f,9.1f};
        internal static readonly float[] Sizes={2.3f,2.9f,3.35f,3.8f,6.7f,8.6f};
        internal static int Index(string name)=>Array.IndexOf(Defs,name);
        internal static string Label(int stage)=>NinjaLocalization.T("SC_SusanooStage"+Mathf.Clamp(stage,0,5));
        internal static int StageAtDays(int days){for(int i=5;i>=0;i--)if(days>=Days[i])return i;return 0;}
        internal static HediffComp_SusanooShield Active(Pawn pawn)
        {
            var hediffs=pawn?.health?.hediffSet?.hediffs;if(hediffs==null)return null;
            // Used by rendering and movement/stat checks for every pawn. Avoid
            // allocating LINQ iterators on the overwhelmingly common no-shield path.
            for(int i=0;i<hediffs.Count;i++){var comp=hediffs[i].TryGetComp<HediffComp_SusanooShield>();if(comp!=null)return comp;}
            return null;
        }
        internal static void Activate(Pawn pawn,int stage)
        {
            foreach(var h in pawn.health.hediffSet.hediffs.Where(h=>Index(h.def.defName)>=0).ToList())pawn.health.RemoveHediff(h);
            var hnew=pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed(Defs[Mathf.Clamp(stage,0,5)]));
            hnew.TryGetComp<HediffComp_SusanooShield>()?.AnimateTo(Mathf.Clamp(stage,0,5),true);
        }
        internal static Vector3 PilotOffset(int stage,Rot4 facing)
        {
            if(stage<4)return Vector3.zero;
            Vector2 anchor=SusanooArtLayout.Pilot(stage,facing);
            return new Vector3((anchor.x-.5f)*Sizes[stage]*SusanooArtLayout.Aspect(stage,facing),0,
                (1-anchor.y-.13f)*Sizes[stage]-.07f);
        }
    }
    internal static class SusanooGrowthUtility
    {
        internal static int AwakenTick(Pawn pawn)
        {
            var ticks=pawn.health.hediffSet.hediffs.Select(h=>h.TryGetComp<HediffComp_MangekyoTechnique>())
                .Where(c=>c!=null&&c.EternalAwakenTick>=0).Select(c=>c.EternalAwakenTick)
                .Concat(pawn.health.hediffSet.hediffs.Select(h=>h.TryGetComp<HediffComp_Rinnegan>())
                .Where(c=>c!=null&&c.EternalAwakenTick>=0).Select(c=>c.EternalAwakenTick));
            return ticks.Any()?ticks.Min():Find.TickManager.TicksGame;
        }
        internal static int Stage(Pawn pawn)=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_SusanooDebugStages>(Current.Game))?.IsComplete(pawn)==true?5:
            SusanooForms.StageAtDays(Math.Max(0,(Find.TickManager.TicksGame-AwakenTick(pawn))/60000));
        internal static string Label(Pawn pawn)=>SusanooForms.Label(Stage(pawn));
        internal static float Shield(Pawn pawn)=>SusanooForms.Shields[SusanooForms.Active(pawn)?.Form??Stage(pawn)]*(SharinganModEntry.Settings?.susanooShieldMultiplier??1f);
        internal static float Damage(Pawn pawn)=>new[]{8f,15f,30f,38f,46f,55f}[SusanooForms.Active(pawn)?.Form??Stage(pawn)]*(SharinganModEntry.Settings?.susanooDamageMultiplier??1f);
        internal static string Progress(Pawn pawn)
        {
            int stage=Stage(pawn),days=Math.Max(0,(Find.TickManager.TicksGame-AwakenTick(pawn))/60000);
            return stage==5?NinjaLocalization.T("SC_SusanooMature"):NinjaLocalization.T("SC_SusanooGrowth",Label(pawn),Math.Max(0,SusanooForms.Days[stage+1]-days),SusanooForms.Label(stage+1));
        }
    }

    // Meshes are owned by this map; active hediffs are the only source of visuals.
    // No motes/Things survive cancellation, shield break, death or a map transfer.
    public sealed class MapComponent_SusanooVisuals : MapComponent
    {
        private readonly Dictionary<Pawn,SusanooVisualMesh> shells=new Dictionary<Pawn,SusanooVisualMesh>();
        private int lastPrune=-1;
        public MapComponent_SusanooVisuals(Map map):base(map){}
        private bool CanDraw(Pawn p)=>p?.Spawned==true&&p.Map==map&&!p.Dead&&!p.Downed&&
            (map.fogGrid==null||!map.fogGrid.IsFogged(p.Position));
        private bool Visible(Pawn p)=>CanDraw(p)&&SusanooForms.Active(p)!=null;
        public override void MapComponentDraw()
        {
            if(Find.CurrentMap!=map)return;
            int now=Find.TickManager.TicksGame;
            if(lastPrune!=now)
            {
                lastPrune=now;
                foreach(var p in shells.Keys.Where(p=>!Visible(p)).ToList()){shells[p].Dispose();shells.Remove(p);}
            }
            foreach(var pawn in map.mapPawns.AllPawnsSpawned)
            {
                if(!CanDraw(pawn))continue;
                var comp=SusanooForms.Active(pawn);if(comp==null)continue;
                if(!shells.TryGetValue(pawn,out var mesh)){mesh=new SusanooVisualMesh();shells.Add(pawn,mesh);}
                mesh.Draw(pawn,comp,now);
            }
        }
        public override void MapRemoved(){foreach(var m in shells.Values)m.Dispose();shells.Clear();}
    }

    internal sealed class SusanooVisualMesh
    {
        private readonly Mesh before=new Mesh(),after=new Mesh(),aura=new Mesh(),formation=new Mesh();
        private int stableForm=-1;
        private readonly MajesticSusanooMesh majestic=new MajesticSusanooMesh();
        private readonly SusanooBurningAura burning=new SusanooBurningAura();
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<Vector2> uv=new List<Vector2>();
        private readonly List<Color> colors=new List<Color>();
        private readonly List<int> triangles=new List<int>();
        private static readonly Material[,,] materials=new Material[SusanooPalette.Count,6,4];
        internal static float Smooth(float value)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(value));
        // Detail resolves across the entire silhouette after the flame has shaped it.
        // It deliberately has no vertical reveal threshold.
        internal static float RevealAt(float progress,float u,float v)=>Smooth((progress-.66f)/.34f);
        internal static float Morph(float progress)=>Smooth((progress-.40f)/.42f);
        internal static float FlameOpacity(float progress)=>Smooth(progress/.08f)*(1-Smooth((progress-.79f)/.21f));
        internal static float PilotProgress(float progress)=>Smooth((progress-.38f)/.55f);
        private static float Fract(float value)=>value-Mathf.Floor(value);
        internal static Vector3 FlamePoint(int stage,Rot4 facing,float u,float v,float progress,float now,Vector3 source)
        {
            float size=SusanooForms.Sizes[stage],expand=Smooth((progress-.12f)/.36f),morph=Morph(progress);
            float aspect=SusanooArtLayout.Aspect(stage,facing);
            Vector3 target=new Vector3((u-.5f)*size*aspect,0,(v-.13f)*size+SusanooArtLayout.Down(stage));
            Vector3 finalCenter=new Vector3(0,0,size*.34f+SusanooArtLayout.Down(stage));
            Vector3 relative=target-finalCenter;
            // Preserve angular correspondence while changing the cocoon into the
            // destination shape. Random opposite-side points used to cross the
            // center, causing the unwanted shrink before the silhouette opened.
            float nx=(u-.5f)*2,nz=(v-.5f)*2;
            float radius=Mathf.Clamp01(Mathf.Sqrt(nx*nx+nz*nz));
            float angle=Mathf.Atan2(relative.z,relative.x);
            Vector3 center=Vector3.Lerp(source+new Vector3(0,0,.43f),finalCenter,expand);
            float width=Mathf.Lerp(.42f,size*.39f,expand),height=Mathf.Lerp(.43f,size*.44f,expand);
            Vector3 orb=center+new Vector3(Mathf.Cos(angle)*radius*width,0,Mathf.Sin(angle)*radius*height);
            Vector3 result=Vector3.Lerp(orb,target,morph);
            float seed=u*13+v*71,turbulence=(1-morph)*size*.012f;
            result.x+=Mathf.Sin(seed*7+now*.10f)*turbulence;
            result.z+=Mathf.Cos(seed*5+now*.13f)*turbulence;
            return result;
        }
        // Numerical alpha samples come from each exact stage/direction PNG.
        // Each flame tongue moves from the cocoon into that silhouette, independently of the final textured mesh.
        private void Formation(Mesh mesh,int stage,Rot4 facing,float progress,float now,Vector3 source,SusanooPalette palette)
        {
            Begin();byte[] mask=SusanooFlameShapes.Get(stage,facing.AsInt);
            float size=SusanooForms.Sizes[stage],strength=FlameOpacity(progress),morph=Morph(progress);
            if(strength<=0){Upload(mesh);return;}
            for(int y=0;y<SusanooFlameShapes.Height;y++)for(int x=0;x<SusanooFlameShapes.Width;x++)
            {
                float density=mask[y*SusanooFlameShapes.Width+x]/255f;if(density<.05f)continue;
                float u=(x+.5f)/SusanooFlameShapes.Width,v=(y+.5f)/SusanooFlameShapes.Height,seed=x*1.37f+y*3.91f;
                Vector3 pos=FlamePoint(stage,facing,u,v,progress,now,source);
                float width=.375f*Mathf.Lerp(.050f,size*.027f,Smooth((progress-.12f)/.36f));
                float life=Fract(now*.014f+seed*.137f),burn=Mathf.Sin(life*Mathf.PI);
                pos.z+=(life-.5f)*size*Mathf.Lerp(.12f,.035f,morph)*SusanooBurningAura.TipHeightScale;
                pos.x+=Mathf.Sin(life*6.28f+seed)*size*.018f*(1-morph*.7f);
                float height=(width/.375f)*(4.8f+Mathf.Sin(seed+now*.11f)*1.1f)*(1.1f-morph*.3f)*SusanooBurningAura.TipHeightScale;
                for(int j=0;j<3;j++)
                {
                    float t0=j/3f,t1=(j+1)/3f;
                    float bend0=Mathf.Sin(seed+now*.09f+t0*3)*width*.7f*t0;
                    float bend1=Mathf.Sin(seed+now*.09f+t1*3)*width*.7f*t1;
                    int n=vertices.Count;
                    vertices.Add(pos+new Vector3(bend0-width*(1-t0*.3f),0,t0*height));
                    vertices.Add(pos+new Vector3(bend1-width*(1-t1*.3f),0,t1*height));
                    vertices.Add(pos+new Vector3(bend1+width*(1-t1*.3f),0,t1*height));
                    vertices.Add(pos+new Vector3(bend0+width*(1-t0*.3f),0,t0*height));
                    for(int k=0;k<4;k++)
                    {
                        float t=k==1||k==2?t1:t0,heat=.5f+.5f*Mathf.Sin(seed*.7f+now*.06f);
                        uv.Add(new Vector2(k>=2?1:0,t));
                        colors.Add(palette.FormationColor(strength*density*(.42f+.34f*heat)*(.55f+.45f*burn)));
                    }
                    triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);
                }
            }
            Upload(mesh);
        }
        private void Begin(){vertices.Clear();uv.Clear();colors.Clear();triangles.Clear();}
        private void Quad(float x0,float z0,float x1,float z1,float u0,float v0,float u1,float v1,Color c)
        {
            int n=vertices.Count;
            vertices.Add(new Vector3(x0,0,z0));vertices.Add(new Vector3(x0,0,z1));vertices.Add(new Vector3(x1,0,z1));vertices.Add(new Vector3(x1,0,z0));
            uv.Add(new Vector2(u0,v0));uv.Add(new Vector2(u0,v1));uv.Add(new Vector2(u1,v1));uv.Add(new Vector2(u1,v0));
            for(int i=0;i<4;i++)colors.Add(c);
            triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);
        }
        private void Upload(Mesh mesh){mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();}
        internal static float SpreadX(float u,float v,int stage,float progress,bool assembling)
        {
            if(stage!=5||!assembling)return u-.5f;
            // Keep the torso width; fold only the outer wing spans. This mapping
            // is monotonic so no triangle turns inside out during unfolding.
            float distance=Mathf.Abs(u-.5f),core=Mathf.Min(distance,.14f);
            float span=Mathf.Max(0,distance-.14f);
            float fold=Mathf.Lerp(1,.25f+.75f*Smooth(progress),Smooth((v-.25f)/.15f));
            return Mathf.Sign(u-.5f)*(core+span*fold);
        }
        private void Body(Mesh mesh,int stage,float progress,float opacity,bool assembling,float now)
        {
            Begin();
            float size=SusanooForms.Sizes[stage]*(assembling?Mathf.Lerp(.93f,1,Smooth(progress)):1);
            for(int row=0;row<48;row++)for(int column=0;column<24;column++)
            {
                float u0=column/24f,u1=(column+1)/24f,v0=row/48f,v1=(row+1)/48f;
                float a0=assembling?RevealAt(progress,u0,v0):1,a1=assembling?RevealAt(progress,u0,v1):1;
                float a2=assembling?RevealAt(progress,u1,v1):1,a3=assembling?RevealAt(progress,u1,v0):1;
                if(a0+a1+a2+a3<=0)continue;
                int n=vertices.Count;
                // Adjacent cells evaluate identical corner positions/opacity.
                // Interpolated vertex alpha avoids visible rectangular reveals.
                Corner(u0,v0,a0);Corner(u0,v1,a1);Corner(u1,v1,a2);Corner(u1,v0,a3);
                triangles.Add(n);triangles.Add(n+1);triangles.Add(n+2);triangles.Add(n);triangles.Add(n+2);triangles.Add(n+3);
            }
            Upload(mesh);
            void Corner(float u,float v,float alpha)
            {
                float ripple=assembling?Mathf.Sin(now*.15f+v*7+u*3)*.045f*(1-Smooth((progress-.66f)/.34f)):0;
                vertices.Add(new Vector3(SpreadX(u,v,stage,progress,assembling)*size+ripple,0,(v-.13f)*size));
                uv.Add(new Vector2(u,v));colors.Add(new Color(1,1,1,opacity*alpha));
            }
        }
        internal void Draw(Pawn pawn,HediffComp_SusanooShield comp,int now)
        {
            SusanooPalette palette=comp.VisualPalette(now);
            if(MajesticSusanoo.Active(pawn)){majestic.Draw(pawn,comp,now,palette);return;}
            if(BeastBondGameplay.IsTransformed(pawn))return;
            int form=comp.Form,previous=comp.PreviousForm;
            float p=comp.VisualProgress(now);
            Vector3 at=pawn.DrawPos;at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.005f;
            if(previous>=0&&p<1)
            {
                Body(before,previous,1,(1-Smooth(p/.40f))*.66f,false,now);
                DrawBody(before,previous,pawn.Rotation,at,palette);
            }
            if(comp.IsTransforming)
            {
                Vector3 source=previous>=0?SusanooForms.PilotOffset(previous,pawn.Rotation):Vector3.zero;
                Formation(formation,form,pawn.Rotation,p,now,source,palette);
                Graphics.DrawMesh(formation,Matrix4x4.TRS(at,Quaternion.identity,Vector3.one),palette.Formation,0);
            }
            if(comp.IsTransforming||stableForm!=form)Body(after,form,p,.78f,comp.IsTransforming,now);
            stableForm=comp.IsTransforming?-1:form;DrawBody(after,form,pawn.Rotation,at,palette);
            if(SusanooBurningAura.ForForm(form))
            {
                float down=SusanooArtLayout.Down(form);
                Vector3 fireSource=previous>=0?SusanooForms.PilotOffset(previous,pawn.Rotation):Vector3.zero;
                Func<float,float,Vector3> fireShape=comp.IsTransforming?
                    (Func<float,float,Vector3>)((u,v)=>FlamePoint(form,pawn.Rotation,u,v,p,now,fireSource)-new Vector3(0,0,down)):null;
                burning.Draw(at+new Vector3(0,.008f,down),SusanooFlameShapes.Get(form,pawn.Rotation.AsInt),
                    SusanooFlameShapes.Width,SusanooFlameShapes.Height,SusanooForms.Sizes[form],SusanooArtLayout.Aspect(form,pawn.Rotation),.13f,now,
                    fireShape,SusanooBurningAura.FlowOpacity(p),palette);
            }
        }
        internal static string TexturePath(int stage,Rot4 facing)
        {
            string suffix=facing==Rot4.South?"":facing==Rot4.East?"_east":facing==Rot4.West?"_west":"_north";
            return "Things/Pawn/Susanoo/Susanoo"+SusanooForms.Textures[stage]+suffix;
        }
        internal static Material BodyMaterial(int stage,Rot4 facing,SusanooPalette palette)
        {
            int direction=facing.AsInt;
            return materials[palette.Index,stage,direction]??=palette.Art(TexturePath(stage,facing));
        }
        private static void DrawBody(Mesh mesh,int stage,Rot4 facing,Vector3 at,SusanooPalette palette)
        {
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(at+new Vector3(0,0,SusanooArtLayout.Down(stage)),Quaternion.identity,new Vector3(SusanooArtLayout.Aspect(stage,facing),1,1)),BodyMaterial(stage,facing,palette),0);
        }
        internal void Dispose(){burning.Dispose();majestic.Dispose();UnityEngine.Object.Destroy(before);UnityEngine.Object.Destroy(after);UnityEngine.Object.Destroy(aura);UnityEngine.Object.Destroy(formation);}
    }

    [HarmonyPatch(typeof(PawnRenderer),"GetDrawParms")]
    internal static class SusanooPilotPosition
    {
        // Rendering only: the pawn's actual cell, collision, path and targeting stay native.
        internal static float PilotScale(HediffComp_SusanooShield c,int now)
        {
            float old=c.PreviousForm>=4?.22f:1f,current=c.Form>=4?.22f:1f;
            return Mathf.Lerp(old,current,SusanooVisualMesh.PilotProgress(c.VisualProgress(now)));
        }
        private static void Postfix(Pawn ___pawn,PawnRenderFlags flags,ref PawnDrawParms __result)
        {
            if((flags&PawnRenderFlags.Portrait)!=0||___pawn?.Spawned!=true||___pawn.Dead||___pawn.Downed)return;
            var c=SusanooForms.Active(___pawn);if(c==null||BeastBondGameplay.IsTransformed(___pawn))return;
            __result.matrix=__result.matrix*Matrix4x4.Scale(Vector3.one*PilotScale(c,Find.TickManager.TicksGame));
        }
        private static void Prefix(Pawn ___pawn,ref Vector3 rootLoc,PawnRenderFlags flags)
        {
            if((flags&PawnRenderFlags.Portrait)!=0||___pawn?.Spawned!=true||___pawn.Dead||___pawn.Downed)return;
            var c=SusanooForms.Active(___pawn);if(c==null||BeastBondGameplay.IsTransformed(___pawn))return;
            Vector3 offset=Vector3.Lerp(SusanooForms.PilotOffset(Math.Max(0,c.PreviousForm),___pawn.Rotation),SusanooForms.PilotOffset(c.Form,___pawn.Rotation),SusanooVisualMesh.PilotProgress(c.VisualProgress(Find.TickManager.TicksGame)));
            if(offset.sqrMagnitude<=0)return;
            rootLoc+=offset;rootLoc.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.03f;
        }
    }
}
