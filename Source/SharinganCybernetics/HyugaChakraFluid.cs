using System;
using System.Collections.Generic;
using NinjutsuSystem.Visuals215;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // Use the fire arts' actual advection, vorticity and pressure solver. This
    // field is presentation data; it never registers a fire cast or contact damage.
    internal sealed class HyugaChakraField
    {
        internal const int Hand = 0, Impact = 1, Canopy = 2;
        internal readonly FlowSolver grid;
        private readonly int kind;
        private int seed;
        private float time;
        private readonly Vector3[] points;
        private readonly Color[] tint;
        internal int Steps { get; private set; }

        internal HyugaChakraField(int kind, int seed)
        {
            this.kind = kind;
            this.seed = seed;
            int width = kind == Canopy ? 48 : kind == Hand ? 28 : 24;
            int height = kind == Canopy ? 28 : width;
            grid = new FlowSolver(width, height) { airOnly = true };
            points = new Vector3[grid.n];
            tint = new Color[grid.n];
        }

        internal void Pulse(Vector3 direction, int newSeed)
        {
            grid.Clear(); seed = newSeed; time = 0; Steps = 0;
            float cx = (grid.w - 1) * .5f, cy = (grid.h - 1) * .5f;
            for (int y = 1; y < grid.h - 1; y++)
            for (int x = 1; x < grid.w - 1; x++)
            {
                int i = y * grid.w + x;
                float dx = (x-cx)/4f, dy = (y-cy)/4f;
                float lobes = 1 + .28f*Mathf.Sin(x*.83f+y*.61f+seed);
                float density = Mathf.Exp(-(dx*dx+dy*dy)/lobes);
                grid.fuel[i] = density*1.35f;
                grid.heat[i] = density*1.12f;
                grid.u[i] = direction.x*15 + dx*6-dy*4;
                grid.v[i] = direction.z*15 + dy*6+dx*4;
            }
        }

        internal void Simulate(int age, Vector3 impulse)
        {
            const float dt = .05f;
            time += dt; Steps++;
            grid.sources.Clear();
            float cx = (grid.w-1)*.5f, cy = (grid.h-1)*.5f;
            if (kind == Hand)
            {
                float spin = seed%2 == 0 ? 1 : -1;
                for (int l = 0; l < 3; l++)
                {
                    float angle = time*(1.6f+l*.35f)*spin+seed*.37f+l*Mathf.PI*2/3;
                    grid.sources.Add(new FlowSource {
                        x=cx+Mathf.Cos(angle)*(l==0?1.4f:3.1f),
                        y=cy+Mathf.Sin(angle)*(l==0?1.4f:3.1f),
                        r=4.3f, fuel=.93f, heat=.92f, orb=true, detail=.95f,
                        u=-Mathf.Sin(angle)*9*spin-impulse.x*10,
                        v=Mathf.Cos(angle)*9*spin-impulse.z*10,
                        strength=14
                    });
                }
                for (int y=1;y<grid.h-1;y++)for(int x=1;x<grid.w-1;x++)
                {
                    int i=y*grid.w+x;
                    float dx=(x-cx)/cx,dy=(y-cy)/cy;
                    float u=-dy*13*spin-dx*3+3*Mathf.Sin(y*.5f+time*6+seed);
                    float v=dx*13*spin-dy*3+3*Mathf.Cos(x*.6f-time*5+seed);
                    grid.u[i]+=(u-grid.u[i])*.13f;
                    grid.v[i]+=(v-grid.v[i])*.13f;
                }
            }
            else if (kind == Canopy)
            {
                float rise = Mathf.Clamp01(age/42f);
                for (int band=0;band<4;band++)for(int jet=0;jet<6;jet++)
                {
                    float x=(jet/6f*(grid.w-4)+time*39+band*4+seed%13)%(grid.w-4)+2;
                    float y=2+(grid.h-5)*Mathf.Min(rise,.10f+band*.285f)+Mathf.Sin(time*5+jet*1.7f)*1.5f;
                    grid.sources.Add(new FlowSource {x=x,y=y,r=3.8f,
                        fuel=.78f,heat=.88f,orb=true,detail=1,
                        u=68+band*8,v=3.5f+Mathf.Sin(time*8+jet)*5,strength=18});
                }
                for(int y=1;y<grid.h-1;y++)for(int x=1;x<grid.w-1;x++)
                {
                    int i=y*grid.w+x;
                    float u=66+12*Mathf.Sin(y*.58f+time*5)+7*Mathf.Cos(x*.51f-time*4);
                    float v=3+5*Mathf.Sin(x*.43f-time*8+y*.22f);
                    grid.u[i]+=(u-grid.u[i])*.18f;
                    grid.v[i]+=(v-grid.v[i])*.14f;
                }
            }
            grid.Step(dt,time,seed);
            if(kind==Canopy)
            {
                // Join the longitudes of the canopy; there is no hard seam or
                // stationary sprite sheet under the circulating density field.
                for(int y=0;y<grid.h;y++)
                {
                    int a=y*grid.w,b=a+grid.w-1;
                    float f=(grid.fuel[a+1]+grid.fuel[b-1])*.5f;
                    float h=(grid.heat[a+1]+grid.heat[b-1])*.5f;
                    grid.fuel[a]=grid.fuel[b]=f;
                    grid.heat[a]=grid.heat[b]=h;
                }
            }
        }

        internal void Append(List<Vector3> vertices,List<Color> colors,List<Vector2> uv,List<int> triangles,
            Vector3 at,float size,float opacity,float grow=1,Vector3? flowAxis=null,float aspect=1)
        {
            if(opacity<=.001f || size<=.001f || vertices.Count+grid.n>=60000)return;
            int first=vertices.Count;
            float altitude=AltitudeLayer.MoteOverhead.AltitudeFor()+.075f;
            for(int y=0;y<grid.h;y++)for(int x=0;x<grid.w;x++)
            {
                int i=y*grid.w+x;
                float sx=x/(float)(grid.w-1),sy=y/(float)(grid.h-1);
                float mask;
                Vector3 p;
                if(kind==Canopy)
                {
                    float angle=sx*Mathf.PI*2,lat=sy*Mathf.PI*.5f;
                    float radius=size*Mathf.Cos(lat);
                    p=at+new Vector3(Mathf.Cos(angle)*radius,0,
                        Mathf.Sin(angle)*radius*.73f+size*.64f*Mathf.Sin(lat));
                    mask=Mathf.SmoothStep(0,1,Mathf.Clamp01((grow*1.32f-sy)*4));
                    mask*=Mathf.Clamp01((1-sy)*8);
                }
                else
                {
                    float nx=sx*2-1,ny=sy*2-1;
                    float radius=Mathf.Sqrt(nx*nx+ny*ny);
                    mask=Mathf.SmoothStep(0,1,Mathf.Clamp01((1-radius)/.30f));
                    if(flowAxis.HasValue)
                    {
                        Vector3 forward=flowAxis.Value.normalized;
                        Vector3 side=new Vector3(-forward.z,0,forward.x);
                        p=at+forward*(nx*size*.5f*aspect)+side*(ny*size*.5f);
                    }
                    else p=at+new Vector3(nx*size*.5f,0,ny*size*.5f);
                }
                p.y=altitude;
                float density=grid.fuel[i]*mask;
                float core=Mathf.Clamp01(density*.95f)*Mathf.Clamp01(grid.heat[i]);
                float alpha=(1-Mathf.Exp(-density*1.7f))*opacity;
                if(density<.014f)alpha=0;
                Color c=new Color(.025f+core*.24f,.29f+core*.59f,1,alpha);
                points[i]=p;tint[i]=c;
                vertices.Add(p);colors.Add(c);uv.Add(new Vector2(.5f,.5f));
            }
            for(int y=0;y<grid.h-1;y++)for(int x=0;x<grid.w-1;x++)
            {
                int a=y*grid.w+x,b=a+1,c=a+grid.w,d=c+1;
                if(tint[a].a+tint[b].a+tint[c].a+tint[d].a<.012f)continue;
                Triangle(a,c,b);Triangle(b,c,d);
            }
            void Triangle(int a,int b,int c)
            {
                if(Vector3.Cross(points[b]-points[a],points[c]-points[a]).y<0){int swap=b;b=c;c=swap;}
                triangles.Add(first+a);triangles.Add(first+b);triangles.Add(first+c);
            }
        }
    }
}
