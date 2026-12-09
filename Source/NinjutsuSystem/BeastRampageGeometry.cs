using UnityEngine;

namespace NinjutsuSystem
{
    internal static class BeastRampageGeometry
    {
        private const int Segments=18;

        internal static EdoMeshData Tails(int tails,int frame,int frames)
        {
            var data=new EdoMeshData();
            float phase=frame*Mathf.PI*2f/frames;
            for(int tail=0;tail<tails;tail++)
            {
                float axis=tails==1?0f:Mathf.Lerp(-1.29f,1.29f,tail/(float)(tails-1));
                int start=data.vertices.Count;
                for(int step=0;step<=Segments;step++)
                {
                    float t=step/(float)Segments;
                    float wave=Mathf.Sin(phase+tail*.87f-t*6f)*t*.20f;
                    float angle=axis+wave;
                    float length=(1.58f+.14f*tails+.30f*Mathf.Cos(axis))*t;
                    Vector3 center=new Vector3(Mathf.Sin(angle)*length,0,.12f+Mathf.Cos(angle)*length);
                    Vector3 across=new Vector3(Mathf.Cos(angle),0,-Mathf.Sin(angle));
                    float width=(.12f+.18f*Mathf.Sin(t*Mathf.PI))*Mathf.Pow(1f-t,.6f);
                    float glow=(.65f+.29f*Mathf.Sin(t*Mathf.PI))*(1f-t*.40f);
                    Add(data,center-across*width,new Color(.76f,.045f,.035f,0f));
                    Add(data,center-across*width*.52f,new Color(.88f,.07f,.035f,glow*.70f));
                    Add(data,center,new Color(1f,.36f+wave*.2f,.13f,glow));
                    Add(data,center+across*width*.52f,new Color(.88f,.07f,.035f,glow*.70f));
                    Add(data,center+across*width,new Color(.76f,.045f,.035f,0f));
                    if(step==0)continue;
                    int previous=start+(step-1)*5;
                    for(int strip=0;strip<4;strip++)
                    {
                        int a=previous+strip;
                        data.triangles.Add(a);data.triangles.Add(a+5);data.triangles.Add(a+1);
                        data.triangles.Add(a+1);data.triangles.Add(a+5);data.triangles.Add(a+6);
                    }
                }
            }
            return data;
        }

        private static void Add(EdoMeshData data,Vector3 vertex,Color color)
        {
            data.vertices.Add(vertex);
            data.colors.Add(color);
        }
    }
}
