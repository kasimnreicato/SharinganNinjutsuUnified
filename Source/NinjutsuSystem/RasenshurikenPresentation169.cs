using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Video-reference presentation only. Combat stays in AdvancedNinjutsu.
    internal static class RasenshurikenPresentation169
    {
        private static Material white,glow,ribbon,sphere,disc,ringGlow;
        private static Mesh circle,band;
        private static Mesh[] turbulent;
        private static Texture2D glowTexture,ribbonTexture,ringGlowTexture;
        private static MaterialPropertyBlock tint;
        private static readonly Color Cyan=new Color(.28f,.78f,1f);
        private static readonly Color Pale=new Color(.8f,.95f,1f);
        private static readonly Color CoreTint=new Color(.56f,.81f,1f);
        internal static float Expansion(int age)=>Mathf.SmoothStep(0f,1f,Mathf.Clamp01(age/12f));
        internal static float Opacity(int age)=>Mathf.Clamp01((300f-age)/30f);
        // In RimWorld's overhead projection positive Y rotation is clockwise.
        internal static float WindRotation(float angle)=>angle;
        internal static float ChargeRotation(float angle)=>-angle*2f;
        internal static float FlightRotation(float angle)=>-angle*.5f;
        internal static float ChargeFlash(float angle)=>.55f+.45f*(.5f+.5f*Mathf.Sin(angle*.1f));
        private static Material White=>white??=MaterialPool.MatFrom(BaseContent.WhiteTex,ShaderDatabase.TransparentPostLight,Color.white);
        private static Material Glow=>glow??=MaterialPool.MatFrom(GlowTexture,ShaderDatabase.MoteGlow,Color.white);
        private static Material RingGlow=>ringGlow??=MaterialPool.MatFrom(RingGlowTexture,ShaderDatabase.MoteGlow,Color.white);
        private static Material Ribbon=>ribbon??=MaterialPool.MatFrom(RibbonTexture,ShaderDatabase.MoteGlow,Color.white);
        internal static Material SphereMaterial=>sphere??=MaterialPool.MatFrom("Things/Projectiles/Rasenshuriken169/WindSphere",ShaderDatabase.TransparentPostLight);
        internal static Mesh CoreMesh=>circle??=MakeCircle(64,0f);
        internal static Material DiscMaterial=>disc??=MaterialPool.MatFrom("Things/Projectiles/Rasenshuriken169/WindDisc",ShaderDatabase.TransparentPostLight);
        internal static Texture2D RingGlowTexture=>ringGlowTexture??=MakeRingGlow();
        internal static Texture2D GlowTexture=>glowTexture??=MakeTexture(false);
        private static Texture2D RibbonTexture=>ribbonTexture??=MakeTexture(true);
        private static Mesh BandMesh=>band??=MakeBand();
        private static Mesh Body(int frame)
        {
            if(turbulent==null){turbulent=new Mesh[24];for(int i=0;i<24;i++)turbulent[i]=MakeCircle(96,1f,i*Mathf.PI*2f/24f);}
            return turbulent[(frame%24+24)%24];
        }
        private static Mesh MakeCircle(int count,float rough,float phase=0f)
        {
            var vertices=new Vector3[count+2];var uv=new Vector2[count+2];var normals=new Vector3[count+2];var triangles=new int[count*3];
            for(int i=0;i<vertices.Length;i++){uv[i]=new Vector2(.5f,.5f);normals[i]=Vector3.up;}
            for(int i=0;i<=count;i++){
                float a=i*Mathf.PI*2f/count;
                float radius=.5f*(1f+rough*(.01f*Mathf.Sin(7f*a+phase)+.006f*Mathf.Sin(19f*a-phase*2f)));
                vertices[i+1]=new Vector3(Mathf.Cos(a)*radius,0f,Mathf.Sin(a)*radius);
                if(i<count){triangles[i*3]=0;triangles[i*3+1]=i+2;triangles[i*3+2]=i+1;}
            }
            var mesh=new Mesh{name="Rasenshuriken171OpaqueBody"};mesh.vertices=vertices;mesh.uv=uv;mesh.normals=normals;mesh.triangles=triangles;mesh.RecalculateBounds();return mesh;
        }
        private static Texture2D MakeTexture(bool strip)
        {
            int width=strip?64:128,height=strip?16:128;
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false){name=strip?"Rasenshuriken171SoftWind":"Rasenshuriken171Glow",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                float u=x/(float)(width-1),v=y/(float)(height-1),alpha;
                if(strip)alpha=Mathf.Pow(Mathf.Sin(v*Mathf.PI),1.6f)*Mathf.Pow(Mathf.Sin(u*Mathf.PI),.55f);
                else{float distance=new Vector2(u-.5f,v-.5f).magnitude*2f;alpha=Mathf.Pow(Mathf.Clamp01(1f-distance),1.8f);}
                pixels[y*width+x]=new Color(1f,1f,1f,alpha);
            }
            texture.SetPixels(pixels);texture.Apply();return texture;
        }
        private static Texture2D MakeRingGlow()
        {
            const int count=128;
            var texture=new Texture2D(count,count,TextureFormat.RGBA32,false){name="Rasenshuriken171RimOnlyGlow",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[count*count];
            for(int y=0;y<count;y++)for(int x=0;x<count;x++){
                float distance=new Vector2(x/(float)(count-1)-.5f,y/(float)(count-1)-.5f).magnitude*2f;
                float inner=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.52f,.64f,distance));
                float outer=Mathf.Pow(Mathf.Clamp01((1f-distance)/.36f),1.5f);
                pixels[y*count+x]=new Color(1f,1f,1f,inner*outer);
            }
            texture.SetPixels(pixels);texture.Apply();return texture;
        }
        private static Mesh MakeBand()
        {
            const int count=48;var vertices=new Vector3[(count+1)*2];var uv=new Vector2[vertices.Length];var normals=new Vector3[vertices.Length];var triangles=new int[count*6];
            for(int i=0;i<=count;i++){
                float t=i/(float)count,a=(t-.5f)*Mathf.PI*1.6f,width=.035f*Mathf.Sin(t*Mathf.PI);
                Vector3 direction=new Vector3(Mathf.Cos(a),0f,Mathf.Sin(a));
                vertices[i*2]=direction*(.5f-width);vertices[i*2+1]=direction*(.5f+width);
                uv[i*2]=new Vector2(t,0f);uv[i*2+1]=new Vector2(t,1f);normals[i*2]=normals[i*2+1]=Vector3.up;
                if(i<count){int v=i*2,j=i*6;triangles[j]=v;triangles[j+1]=v+2;triangles[j+2]=v+1;triangles[j+3]=v+1;triangles[j+4]=v+2;triangles[j+5]=v+3;}
            }
            var mesh=new Mesh{name="Rasenshuriken171SoftAirflow"};mesh.vertices=vertices;mesh.uv=uv;mesh.normals=normals;mesh.triangles=triangles;mesh.RecalculateBounds();return mesh;
        }
        private static void Draw(Mesh mesh,Material material,Vector3 at,float size,float spin,float alpha,Color color,float aspect=1f,float orientation=0f)
        {
            if(size<=.001f||alpha<=.001f)return;
            at.y=AltitudeLayer.MoteOverhead.AltitudeFor()+Mathf.Clamp(at.y,0f,2f)*.02f;
            tint??=new MaterialPropertyBlock();tint.SetColor("_Color",new Color(color.r,color.g,color.b,Mathf.Clamp01(alpha*color.a)));
            Matrix4x4 matrix=Matrix4x4.TRS(at,Quaternion.AngleAxis(orientation,Vector3.up),new Vector3(size,1f,size*aspect))*Matrix4x4.Rotate(Quaternion.AngleAxis(spin,Vector3.up));
            Graphics.DrawMesh(mesh,matrix,material,0,null,0,tint);
        }
        private static void Core(Vector3 at,float size,float angle,float fade,int frame)
        {
            float flash=ChargeFlash(angle);
            Draw(MeshPool.plane10,RingGlow,at,size*(1.8f+.12f*flash),0f,.8f*fade,Cyan);
            // Opaque pale-blue body prevents terrain showing through the wind texture.
            at.y+=.02f;Draw(Body(frame),White,at,size*.95f,0f,fade,CoreTint);
            at.y+=.02f;Draw(MeshPool.plane10,SphereMaterial,at,size,angle*.83f,.9f*fade,Color.white);
            at.y+=.01f;Draw(MeshPool.plane10,SphereMaterial,at,size*.97f,-angle*1.21f+53f,.28f*fade,Color.white);
            // Narrow moving internal cuts remain visible against the blue body.
            at.y+=.01f;
            for(int i=0;i<2;i++)Draw(BandMesh,Ribbon,at,size*(.76f+i*.12f),angle*(1.1f+i*.21f)+i*127f,.27f*fade,Pale,.68f+i*.18f,i*63f);
        }
        private static void Sparks(Vector3 at,float size,float angle,float fade,int count)
        {
            for(int i=0;i<count;i++){
                float phase=Mathf.Repeat(angle*.0022f+i*.381f,1f),a=(WindRotation(angle*.7f)+i*137.5f)*Mathf.Deg2Rad;
                float distance=size*(.43f+.32f*phase);Vector3 p=at+new Vector3(Mathf.Cos(a)*distance,0f,Mathf.Sin(a)*distance+phase*size*.12f);
                Draw(MeshPool.plane10,Glow,p,size*(.035f+.035f*(1f-phase)),0f,(1f-phase)*fade,Pale);
            }
        }
        private static void Shuriken(Vector3 at,float size,float spin,float fade,float flash,float trailDirection=1f)
        {
            Draw(MeshPool.plane10,RingGlow,at,size*.7f,0f,(.55f+.4f*flash)*fade,Cyan);
            Draw(MeshPool.plane10,DiscMaterial,at,size*1.02f,spin-18f*trailDirection,.08f*fade,Color.white);
            Draw(MeshPool.plane10,DiscMaterial,at,size,spin-9f*trailDirection,.12f*fade,Color.white);
            at.y+=.02f;Draw(MeshPool.plane10,DiscMaterial,at,size,spin,fade,Color.white);
        }
        internal static void Charge(Vector3 at,float progress,float angle)
        {
            float gather=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(progress/.5f)),flash=ChargeFlash(angle);
            float size=Mathf.Lerp(.35f,3.4f,gather)*(1f+.018f*Mathf.Sin(angle*.085f));
            Shuriken(at,size,ChargeRotation(angle),1f,flash,-1f);
            at.y+=.03f;Core(at,Mathf.Lerp(.22f,.9f,gather),-angle,1f,(int)(angle/6f));
            Sparks(at,size*.58f,-angle,gather*.9f,6);
        }
        internal static void Flight(Vector3 at,Vector3 forward,float angle)
        {
            forward.y=0f;forward.Normalize();at.z+=.45f;
            for(int i=3;i>=1;i--)Draw(MeshPool.plane10,DiscMaterial,at-forward*(.25f*i),3.4f-.1f*i,FlightRotation(angle-i*20f),.045f*(4-i),Pale);
            Shuriken(at,3.4f,FlightRotation(angle),1f,ChargeFlash(angle),-1f);
            at.y+=.03f;Core(at,.9f,-angle,1f,(int)(angle/24f));Sparks(at,1.7f,-angle,.8f,6);
        }
        private static void Airflow(Vector3 at,float core,float angle,float fade,bool front)
        {
            for(int i=front?1:0;i<6;i+=2){
                float phase=angle*.024f+i*1.37f;
                float width=core*(1.35f+.12f*Mathf.Sin(phase)),aspect=.32f+.3f*(.5f+.5f*Mathf.Sin(phase*.7f));
                float alpha=(front?.2f:.75f)*(.7f+.3f*Mathf.Sin(phase))*fade;
                Draw(BandMesh,Ribbon,at,width,WindRotation(angle*(.8f+i*.08f))+i*53f,alpha,Pale,aspect,i*41f+angle*.12f);
            }
        }
        internal static void Burst(Vector3 at,float radius,int age)
        {
            float expansion=Expansion(age),fade=Opacity(age),angle=age*7.2f;
            float core=Mathf.Lerp(.9f,radius*1.35f,expansion)*(1f+.045f*Mathf.Sin(age*.51f)+.018f*Mathf.Sin(age*.93f));at.z+=.25f;
            Airflow(at,core,angle,fade,false);at.y+=.02f;
            Core(at,core,angle,fade,age);at.y+=.03f;
            Airflow(at,core,angle,fade,true);Sparks(at,core,angle,fade,12);
            // First contact retains a brief blade flash before the white ball expands.
            if(age<12)Shuriken(at,Mathf.Lerp(3.4f,core,expansion),WindRotation(age*12f),(1f-expansion)*fade,1f);
        }
    }
}

