using UnityEngine;

namespace NinjutsuSystem
{
    // Local cached geometry, following the pawn; no particle Things or game RNG.
    public static class BeastTransitionGeometry
    {
        public const int Frames=96;
        private static readonly Color Orange=new Color(1,.29f,.008f),Gold=new Color(1,.79f,.035f),White=new Color(1,.99f,.83f);
        private static float Smooth(float v)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(v));
        public static float Opacity(float t)=>Smooth((t-.14f)/.30f)*(1-Smooth((t-.76f)/.24f));
        public static bool CoversPawn(float t)=>Opacity(t)>=.999f;
        public static float Scale(float t,float beastSize,bool large)=>large?
            Mathf.Lerp(2.5f,Mathf.Max(4,beastSize*1.5f),Smooth((t-.12f)/.38f)):
            Mathf.Lerp(2.15f,2.5f,Smooth(t/.45f));
        public static float Glow(BeastChakraMode mode,bool transformed,bool transitioning,float progress)
        {
            if(transformed)return 0;
            float value=mode==BeastChakraMode.Beast?1:mode==BeastChakraMode.Chakra?.72f:0;
            return transitioning?Mathf.Max(value,Smooth(progress/.45f)):value;
        }
        public static Color CloakColor(Color original,float glow)=>Color.Lerp(original,
            new Color(3.2f,2.45f,.9f,original.a),Mathf.Clamp01(glow));
        internal static void Vertex(EdoMeshData data,Vector3 p,Color color,float opacity)
        {data.vertices.Add(p);data.colors.Add(new Color(color.r,color.g,color.b,Mathf.Clamp01(opacity)));}
        internal static void Quad(EdoMeshData data,int a,int b,int c,int d)
        {data.triangles.AddRange(new[]{a,b,c,a,c,d});}
        private static void Shell(EdoMeshData data,float t,bool large,float opacity)
        {
            const int count=72;int start=data.vertices.Count;
            float width=large?.51f:.29f,height=large?.52f:.47f;
            Vertex(data,Vector3.zero,White,opacity);
            for(int i=0;i<=count;i++)
            {
                float a=i*Mathf.PI*2/count;Vector3 p=new Vector3(Mathf.Cos(a)*width,0,Mathf.Sin(a)*height);
                float wave=1+.055f*Mathf.Sin(i*.83f-t*43)+.025f*Mathf.Sin(i*2.7f+t*61);
                Vertex(data,p*.96f,White,opacity);Vertex(data,p*1.12f,Gold,opacity*.92f);
                Vertex(data,new Vector3(p.x*1.30f*wave,0,p.z*1.25f*wave+.035f),Orange,opacity*.7f);
                Vertex(data,new Vector3(p.x*1.55f*wave,0,p.z*1.45f*wave+.055f),Orange,0);
                if(i==count)continue;
                int n=start+1+i*4,next=n+4;data.triangles.AddRange(new[]{start,next,n});
                for(int j=0;j<3;j++)Quad(data,n+j,next+j,next+j+1,n+j+1);
            }
        }
        internal static void Tongue(EdoMeshData data,Vector2 root,float width,float height,float bend,float phase,Color outer,float opacity)
        {
            const int steps=8;int at=data.vertices.Count;
            for(int j=0;j<=steps;j++)
            {
                float u=j/(float)steps,tip=1-u,w=width*(.55f+.65f*Mathf.Sin(u*Mathf.PI))*tip;
                float x=root.x+bend*u+Mathf.Sin(u*6.4f+phase)*width*u,z=root.y+height*u,a=opacity*Smooth(tip*5);
                Vertex(data,new Vector3(x-w,0,z),outer,0);Vertex(data,new Vector3(x-w*.64f,0,z),outer,a*.9f);
                Vertex(data,new Vector3(x,0,z),Gold,a);Vertex(data,new Vector3(x+w*.64f,0,z),outer,a*.9f);
                Vertex(data,new Vector3(x+w,0,z),outer,0);
                if(j==steps)continue;
                int row=at+j*5;for(int k=0;k<4;k++)Quad(data,row+k,row+k+5,row+k+6,row+k+1);
            }
        }
        public static EdoMeshData Frame(int frame,bool large)
        {
            float t=Mathf.Clamp(frame,0,Frames-1)/(float)(Frames-1),fire=Smooth(t/.16f)*(1-Smooth((t-.84f)/.16f));
            var data=new EdoMeshData();if(fire<=0)return data;
            Shell(data,t,large,Opacity(t));
            for(int i=0;i<(large?64:40);i++)
            {
                float age=Mathf.Repeat(i*.6180339f+t*5,1),angle=i*2.399963f;
                Vector2 root=new Vector2(Mathf.Cos(angle)*(large?.55f:.30f),Mathf.Sin(angle)*(large?.52f:.43f)+age*.14f);
                Tongue(data,root,(large?.052f:.037f)*(1-age*.45f),.16f+age*.27f,
                    Mathf.Sin(i*2.4f-t*17)*.07f,i+t*23,Orange,fire*(1-age*.65f));
            }
            // Rising flakes; during the large eruption a few dark fragments mimic lifted dust.
            for(int i=0;i<(large?36:18);i++)
            {
                float age=Mathf.Repeat(i*.6180339f+t*1.6f,1),side=i%2==0?-1:1;
                float x=side*(.29f+age*(large?.65f:.22f)),z=-.28f+age*(large?1.3f:.9f),w=.008f+(i%3)*.004f;
                int at=data.vertices.Count;Color color=large&&i%3==0?new Color(.12f,.075f,.035f):Orange;
                Vertex(data,new Vector3(x-w,0,z),color,fire*(1-age));Vertex(data,new Vector3(x,0,z+w*2.6f),color,fire*(1-age));
                Vertex(data,new Vector3(x+w,0,z),color,0);data.triangles.AddRange(new[]{at,at+1,at+2});
            }
            return data;
        }
    }
}
