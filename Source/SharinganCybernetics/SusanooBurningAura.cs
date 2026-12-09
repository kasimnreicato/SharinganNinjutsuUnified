using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // A continuous core and connected upward flame tongues.
    // The shell stays fixed while the procedural fire grows and dissipates upward.
    [StaticConstructorOnStartup]
    internal sealed class SusanooBurningAura
    {
        // Short, dense tongues retain the same upward travel speed.
        internal const float TipHeightScale=.40f,VerticalScale=11.25f,RiseSpeed=6.25f;
        internal const int UpwardRows=1;
        private readonly Mesh mesh=new Mesh(),fill=new Mesh();
        private readonly List<Vector3> vertices=new List<Vector3>();
        private readonly List<Vector2> uv=new List<Vector2>();
        private readonly List<Color> colors=new List<Color>(),fillColors=new List<Color>();
        private readonly List<int> triangles=new List<int>();
        private static readonly Dictionary<byte[],float[]> fields=new Dictionary<byte[],float[]>();
        private static readonly Material[] fillMaterials=new Material[SusanooPalette.Count];
        internal const int FireResolution=192,FireFrameCount=48,FireFrameTicks=3;
        private static Material[,] fireFrames;
        static SusanooBurningAura(){WarmupFrames();}
        private byte[] lastMask;
        private bool lastDeform;private int geometryFrame=-1;private float lastOpacity=-1;
        internal static float[] Field(byte[] mask,int width,int height)
        {
            if(fields.TryGetValue(mask,out var cached))return cached;
            const int pad=4;int w=width+pad*2,h=height+pad*2;
            var expanded=new float[w*h];var smooth=new float[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float value=0;
                for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                {int xx=x-pad+dx,yy=y-pad+dy;if(xx>=0&&xx<width&&yy>=0&&yy<height)value=Mathf.Max(value,mask[yy*width+xx]/255f);}
                expanded[y*w+x]=value;
            }
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float sum=0,weight=0;
                for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++)
                {
                    int xx=x+dx,yy=y+dy;float k=(3-Mathf.Abs(dx))*(3-Mathf.Abs(dy));weight+=k;
                    if(xx>=0&&xx<w&&yy>=0&&yy<h)sum+=expanded[yy*w+xx]*k;
                }
                smooth[y*w+x]=Mathf.Clamp01(sum/weight);
            }
            fields[mask]=smooth;return smooth;
        }
        private static float Hash(int x,int y,int z)
        {
            unchecked
            {
                uint n=(uint)x*374761393u+(uint)y*668265263u+(uint)z*2246822519u;
                n=(n^(n>>13))*1274126177u;n^=n>>16;
                return (n&0x00ffffffu)/16777215f;
            }
        }
        private static float Noise(float x,float y,float z)
        {
            int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y),iz=Mathf.FloorToInt(z);
            float a=x-ix,b=y-iy,c=z-iz;
            a=a*a*(3-2*a);b=b*b*(3-2*b);c=c*c*(3-2*c);
            float low=Mathf.Lerp(Mathf.Lerp(Hash(ix,iy,iz),Hash(ix+1,iy,iz),a),
                Mathf.Lerp(Hash(ix,iy+1,iz),Hash(ix+1,iy+1,iz),a),b);
            float high=Mathf.Lerp(Mathf.Lerp(Hash(ix,iy,iz+1),Hash(ix+1,iy,iz+1),a),
                Mathf.Lerp(Hash(ix,iy+1,iz+1),Hash(ix+1,iy+1,iz+1),a),b);
            return Mathf.Lerp(low,high,c);
        }
        internal static float Heat(float u,float v,float time)
        {
            // v increases UPWARD. Energy rises through short, narrow flame tongues;
            // slow 3D evolution changes their shape while the shell stays fixed.
            float rise=v*VerticalScale-time*RiseSpeed;
            float bend=(Noise(u*2.4f,v*1.1f-time*.28f,time*.15f)-.5f)*.65f;
            float broad=Noise(u*50f+bend,rise,time*.24f);
            float fine=Noise(u*96f+bend*1.6f,rise*.75f,time*.50f);
            float heat=Mathf.Clamp01((broad*.85f+fine*.15f-.28f)/.45f);
            heat=heat*heat*(3-2*heat);
            return Mathf.Pow(heat,1.10f);
        }
        internal static Color Fire(float u,float v,float time)
        {
            float heat=Heat(u,v,time);
            // Saturated violet rather than white specular flashes or water ripples.
            return new Color(.43f+.40f*heat,.04f+.22f*heat,.78f+.20f*heat,Mathf.Pow(heat,1.2f));
        }
        internal static bool ForForm(int form)=>form>=0&&form<=2;
        internal static float FlowOpacity(float progress)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(progress/.08f));
        internal static float Coverage(float flameAlpha)=>.36f+(1-.36f)*.72f*Mathf.Clamp01(flameAlpha);
        internal static int FrameIndex(int now)=>Math.Max(0,now)/FireFrameTicks%FireFrameCount;
        internal static void WarmupFrames()
        {
            if(fireFrames!=null)return;
            var frames=new Material[SusanooPalette.Count,FireFrameCount];
            var pixels=new Color32[FireResolution*FireResolution];
            var neutralPixels=new Color32[pixels.Length];
            const float duration=FireFrameCount*.05f;
            for(int i=0;i<FireFrameCount;i++)
            {
                float time=i*.05f,blend=Mathf.SmoothStep(0,1,i/(float)FireFrameCount);
                for(int y=0;y<FireResolution;y++)for(int x=0;x<FireResolution;x++)
                {
                    float u=x/(float)(FireResolution-1),v=y/(float)(FireResolution-1);
                    // Blend two time offsets into a seamless cycle, retaining
                    // the same upward noise and the 20 Hz cadence for all colors.
                    int pixel=y*FireResolution+x;
                    Color32 violet=Color.Lerp(Fire(u,v,time),Fire(u,v,time-duration),blend);
                    pixels[pixel]=violet;
                    neutralPixels[pixel]=new Color32(violet.b,violet.b,violet.b,violet.a);
                }
                frames[0,i]=MaterialPool.MatFrom(FrameTexture(pixels),ShaderDatabase.Transparent,Color.white);
                var neutral=FrameTexture(neutralPixels);
                frames[1,i]=MaterialPool.MatFrom(neutral,ShaderDatabase.Transparent,SusanooPalette.Emerald.Tint);
                frames[2,i]=MaterialPool.MatFrom(neutral,ShaderDatabase.Transparent,SusanooPalette.WaterBlue.Tint);
                frames[3,i]=MaterialPool.MatFrom(neutral,ShaderDatabase.Transparent,SusanooPalette.Vermilion.Tint);
            }
            fireFrames=frames;
        }
        private static Texture2D FrameTexture(Color32[] pixels)
        {
            var texture=new Texture2D(FireResolution,FireResolution,TextureFormat.RGBA32,false);
            texture.wrapMode=TextureWrapMode.Clamp;texture.filterMode=FilterMode.Bilinear;
            texture.SetPixels32(pixels);texture.Apply(false,true);
            return texture;
        }
        internal static Material FrameMaterial(int now,SusanooPalette palette)=>fireFrames[palette.Index,FrameIndex(now)];
        internal void Draw(Vector3 at,byte[] mask,int width,int height,float size,float aspect,float anchor,int now,Func<float,float,Vector3> shape=null,float opacity=1,SusanooPalette palette=null)
        {
            palette??=SusanooPalette.Purple;
            bool deform=shape!=null;int currentFrame=now/3;
            if(mask!=lastMask||deform!=lastDeform||deform&&currentFrame!=geometryFrame||Math.Abs(opacity-lastOpacity)>.001f)
            {
                lastMask=mask;lastDeform=deform;geometryFrame=currentFrame;lastOpacity=opacity;vertices.Clear();uv.Clear();colors.Clear();triangles.Clear();fillColors.Clear();
                const int pad=4;int w=width+pad*2,h=height+pad*2;
                float[] field=Field(mask,width,height);
                for(int y=0;y<h-1;y++)for(int x=0;x<w-1;x++)
                {
                    float active=0;for(int row=Math.Max(0,y-UpwardRows);row<=y+1;row++)active+=field[row*w+x]+field[row*w+x+1];if(active<.005f)continue;
                    int n=vertices.Count;Point(x,y);Point(x,y+1);Point(x+1,y+1);Point(x+1,y);
                    Triangle(n,n+1,n+2);Triangle(n,n+2,n+3);
                }
                void Point(int x,int y)
                {
                    float u=(x-pad+.5f)/width,v=(y-pad+.5f)/height,a=field[y*w+x];
                    Vector3 point=shape!=null?shape(u,v):new Vector3((u-.5f)*size*aspect,0,(v-anchor)*size);
                    vertices.Add(point);uv.Add(new Vector2(point.x/(size*aspect)+.5f,point.z/size+anchor));
                    fillColors.Add(new Color(1,1,1,a*.36f*opacity));
                    // A one-row fringe keeps the moving tips close to the static shell.
                    // A continuous low layer keeps the body filled beneath them.
                    float lifted=Mathf.Max(a,field[Math.Max(0,y-UpwardRows)*w+x]*.95f);
                    lifted*=Mathf.Clamp01((h-1-y)/2f);
                    colors.Add(new Color(1,1,1,lifted*.72f*opacity));
                }
                mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetColors(colors);mesh.SetTriangles(triangles,0);mesh.RecalculateBounds();
                fill.Clear();fill.SetVertices(vertices);fill.SetUVs(0,uv);fill.SetColors(fillColors);fill.SetTriangles(triangles,0);fill.RecalculateBounds();
            }
            var fillMaterial=fillMaterials[palette.Index]??=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.Transparent,palette.Fill);
            Graphics.DrawMesh(fill,Matrix4x4.TRS(at,Quaternion.identity,Vector3.one),fillMaterial,0);
            Graphics.DrawMesh(mesh,Matrix4x4.TRS(at+new Vector3(0,.001f,0),Quaternion.identity,Vector3.one),FrameMaterial(now,palette),0);
        }
        private void Triangle(int a,int b,int c)
        {if(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).y<0){int swap=b;b=c;c=swap;}triangles.Add(a);triangles.Add(b);triangles.Add(c);}
        internal void Dispose(){UnityEngine.Object.Destroy(mesh);UnityEngine.Object.Destroy(fill);}
    }
}
