using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using NinjutsuSystem.Visuals215;

namespace NinjutsuSystem
{
    internal static class EarthPresentation
    {
        private static readonly Material[,] rocks = new Material[3, 2];
        private static Material mud, ring, crack, shadow;
        private static readonly Vector2[] silhouette =
        {
            new Vector2(.06f,.32f), new Vector2(.15f,.77f), new Vector2(.40f,.94f),
            new Vector2(.77f,.88f), new Vector2(.96f,.58f), new Vector2(.88f,.23f),
            new Vector2(.60f,.06f), new Vector2(.25f,.11f)
        };
        private static readonly Color[] earth =
        {
            new Color(.66f,.48f,.30f), new Color(.80f,.66f,.45f), new Color(.62f,.61f,.56f)
        };
        internal static bool Enabled => VfxMod.ActiveAtStartup;
        internal static int Quality => (int)VfxMod.Settings.quality;

        internal static int Surface(Map map, IntVec3 cell)
        {
            string name = map!=null&&cell.InBounds(map) ? cell.GetTerrain(map)?.defName : null;
            if (name == null) return 0;
            if (name.IndexOf("Sand",StringComparison.OrdinalIgnoreCase) >= 0) return 1;
            if (name.IndexOf("Rough",StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Smooth",StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Stone",StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            return 0;
        }
        internal static float Unit(int seed)
        {
            uint key = unchecked((uint)seed);
            key ^= key >> 16; key *= 0x7feb352d;
            key ^= key >> 15; key *= 0x846ca68b;
            return (key & 0xFFFFFF) / 16777216f;
        }
        internal static float Ease(float value) => Mathf.SmoothStep(0f,1f,Mathf.Clamp01(value));
        private static void Draw(Material material, Vector3 pos, float width, float length, float angle)
        {
            if (width <= .01f || length <= .01f) return;
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(pos,Quaternion.AngleAxis(angle,Vector3.up),
                new Vector3(width,1f,length)),material,0);
        }
        private static Material Texture(string name, int size, Func<float,float,Color> shade)
        {
            var pixels = new Color[size*size];
            for (int y=0; y<size; y++) for(int x=0; x<size; x++)
                pixels[y*size+x]=shade((x+.5f)/size,(y+.5f)/size);
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,false)
            { name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
            texture.SetPixels(pixels);
            texture.Apply(false,true);
            return MaterialPool.MatFrom(texture,ShaderDatabase.Transparent,Color.white);
        }
        private static bool Inside(float x,float y)
        {
            bool inside=false;
            for (int i=0,j=silhouette.Length-1;i<silhouette.Length;j=i++)
            {
                Vector2 a=silhouette[i],b=silhouette[j];
                if ((a.y>y)!=(b.y>y) && x<(b.x-a.x)*(y-a.y)/(b.y-a.y)+a.x) inside=!inside;
            }
            return inside;
        }
        private static Material RockMat(int surface,bool slab)
        {
            int form=slab?1:0;
            return rocks[surface,form] ??= Texture("Ninjutsu earth "+surface+" "+form,48,(x,y)=>
            {
                if (!Inside(x,y)) return Color.clear;
                float face=x>.56f+(y-.5f)*.24f ? .72f : 1.12f;
                if (y<.34f+.18f*x) face*=.71f;
                float seam=.30f+.20f*x+.02f*Mathf.Sin(x*32f);
                if (Mathf.Abs(y-seam)<.013f) face*=.59f;
                if (slab && Mathf.Abs(x-(.38f+(y-.5f)*.27f))<.014f && y>.40f) face*=.64f;
                Color color=earth[surface]*(face+Unit((int)(x*91+y*5003))*.075f);
                color.a=1f;
                return color;
            });
        }
        internal static void Rock(Vector3 pos,float width,float length,float angle,int surface,bool slab=false)
        {
            Draw(RockMat(surface,slab),pos,width,length,angle);
        }
        internal static void Slab(Vector3 pos,float height,float width,float angle,int surface)
        {
            if (height<=.01f) return;
            pos.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            Rock(pos+Vector3.forward*height*.36f,width,.43f+height,angle,surface,true);
        }
        internal static void Fissure(Vector3 pos,float size,float angle)
        {
            crack ??= Texture("Ninjutsu fissure",48,(x,y)=>
            {
                float center=.49f+.09f*Mathf.Sin(y*17f)+.10f*Mathf.Sin(y*34f);
                float main=1f-Ease(Mathf.Abs(x-center)*18f);
                float fork=y>.42f ? 1f-Ease(Mathf.Abs(x-center-(y-.42f)*.55f)*25f) : 0f;
                return new Color(.18f,.115f,.067f,Mathf.Max(main,fork*.68f)*Mathf.Sin(y*Mathf.PI));
            });
            pos.y=AltitudeLayer.FloorEmplacement.AltitudeFor();
            Draw(crack,pos,size*.62f,size,angle);
        }
        private static float MudEdge(float angle) =>
            1f+.085f*Mathf.Sin(angle*3f+.6f)+.065f*Mathf.Sin(angle*5f-1f)+.027f*Mathf.Sin(angle*9f);
        internal static bool MudContains(Vector3 offset,float radius)
        {
            offset.y=0f;
            return offset.sqrMagnitude<=Mathf.Pow(radius*MudEdge(Mathf.Atan2(offset.z,offset.x)),2f);
        }
        internal static void Mud(Vector3 center,float radius,int age,int seed)
        {
            mud ??= Texture("Ninjutsu mud",96,(x,y)=>
            {
                float dx=(x-.5f)*2.4f,dz=(y-.5f)*2.4f;
                float edge=Mathf.Sqrt(dx*dx+dz*dz)/MudEdge(Mathf.Atan2(dz,dx));
                if (edge>=1.02f) return Color.clear;
                float grain=Unit((int)(x*101+y*9987));
                float bands=Mathf.Sin(dx*19f+Mathf.Sin(dz*11f)*1.5f)*.5f+.5f;
                float rim=Ease((edge-.61f)*2.4f);
                return new Color(.235f+.16f*rim+.052f*grain,.138f+.095f*rim+.025f*bands,
                    .082f+.049f*rim,(1f-Ease((edge-.935f)/.085f))*.94f);
            });
            center.y=AltitudeLayer.FloorEmplacement.AltitudeFor();
            Draw(mud,center,radius*2.4f,radius*2.4f,0f);
            int count=2+Quality;
            for(int i=0;i<count;i++)
            {
                float angle=Unit(seed+i*97)*360f;
                Vector3 at=center+Vector3Utility.HorizontalVectorFromAngle(angle)*radius*(.24f+.12f*i);
                float ageFraction=(age+i*26)%91/91f;
                Ripple(at,radius*(.08f+.22f*ageFraction),1f-ageFraction);
            }
        }
        internal static void Ripple(Vector3 center,float size,float strength)
        {
            if(strength<.04f)return;
            ring ??= Texture("Ninjutsu ground ripple",48,(x,y)=>
            {
                float r=Mathf.Sqrt((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f));
                float alpha=1f-Ease(Mathf.Abs(r-.402f)*28f);
                return new Color(.66f,.49f,.29f,alpha*.53f);
            });
            center.y=AltitudeLayer.FloorEmplacement.AltitudeFor()+.002f;
            Draw(FadedMaterialPool.FadedVersionOf(ring,Mathf.Clamp01(strength)),center,size*2f,size*1.52f,0f);
        }
        internal static void Shadow(Vector3 center,float size,float strength)
        {
            shadow ??= Texture("Ninjutsu falling rock shadow",48,(x,y)=>
            {
                float r=Mathf.Sqrt((x-.5f)*(x-.5f)+(y-.5f)*(y-.5f));
                return new Color(.15f,.11f,.08f,(1f-Ease((r-.24f)*4f))*.88f);
            });
            center.y=AltitudeLayer.FloorEmplacement.AltitudeFor()+.002f;
            Draw(FadedMaterialPool.FadedVersionOf(shadow,Mathf.Clamp01(strength)),center,size*2f,size*1.33f,0f);
        }
        internal static void Burst(Map map,Vector3 center,float scale,int seed,Vector3 direction,bool fragments=true,bool oneSided=false)
        {
            if (!Enabled || map==null || !center.ToIntVec3().InBounds(map)) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(map)).AddEarthBurst(center,scale,seed,direction,fragments,oneSided);
            Rand.PushState(seed);
            try
            {
                FleckMaker.ThrowDustPuffThick(center,map,Mathf.Clamp(scale*.95f,.45f,4f),
                    earth[Surface(map,center.ToIntVec3())]);
            }
            finally { Rand.PopState(); }
        }
    }

    internal readonly struct EarthBurst
    {
        internal readonly Vector3 center,direction;
        internal readonly float scale;
        internal readonly int start,seed,surface;
        internal readonly bool fragments,oneSided;
        internal EarthBurst(Vector3 center,float scale,int seed,Vector3 direction,int start,int surface,bool fragments,bool oneSided)
        { this.center=center;this.scale=scale;this.seed=seed;this.direction=direction;this.start=start;this.surface=surface;this.fragments=fragments;this.oneSided=oneSided; }
        internal void Draw(int now)
        {
            int ticks=now-start;
            if(ticks<0||ticks>=66)return;
            float age=ticks/60f;
            EarthPresentation.Ripple(center,scale*EarthPresentation.Ease(age*2.4f),1f-age);
            if(!fragments)return;
            int count=5+EarthPresentation.Quality*3;
            for(int i=0;i<count;i++)
            {
                int key=seed+i*173;
                Vector3 vector=Vector3Utility.HorizontalVectorFromAngle(EarthPresentation.Unit(key)*360f);
                Vector3 radial=(vector+direction*.75f).normalized;
                if(oneSided&&Vector3.Dot(radial,direction)<0f)radial=Vector3.Reflect(radial,direction);
                float travel=scale*(1f-Mathf.Exp(-age*2.5f))*(.37f+EarthPresentation.Unit(key+9)*.83f);
                float lift=scale*Mathf.Max(0f,age*(1.9f+EarthPresentation.Unit(key+23)*1.5f)-age*age*5.5f);
                Vector3 at=center+radial*travel+Vector3.forward*lift;
                at.y=AltitudeLayer.MoteOverhead.AltitudeFor();
                float size=scale*(.09f+EarthPresentation.Unit(key+41)*.12f)*(1f-EarthPresentation.Ease((age-.73f)/.36f));
                EarthPresentation.Rock(at,size,size*.85f,key+ticks*(4+i),surface);
            }
        }
    }
}
