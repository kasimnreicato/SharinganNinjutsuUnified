using UnityEngine;
using Verse;
using static NinjutsuSystem.WoodMeshFrame;

namespace NinjutsuSystem
{
    /// <summary>Textured statue and animated carved arms. Dimensions are measured from the feet.</summary>
    internal static class MokutonBuddhaModel
    {
        private static readonly Color Recess = new Color(.13f, .064f, .044f);
        private static readonly Color BarkEdge = new Color(.27f, .123f, .067f);
        private static readonly Color Cedar = new Color(.53f, .265f, .117f);
        private static readonly Color Honey = new Color(.81f, .501f, .245f);
        private static readonly Color Grain = new Color(.96f, .688f, .365f);
        private const string FrontPath = "Things/Mokuton/BuddhaFront";
        private static readonly MaterialPropertyBlock FrontTint = new MaterialPropertyBlock();
        private static Material frontMaterial;

        private readonly struct Sculpture
        {
            internal readonly WoodMeshFrame Mesh;
            internal readonly Vector3 Root;
            internal readonly float Size, Alpha, Facing;

            internal Sculpture(WoodMeshFrame mesh, Vector3 root, float size, float alpha, float facing)
            { Mesh = mesh; Root = root; Size = size; Alpha = alpha; Facing = facing; }

            internal Vector3 Point(float x, float height, float layer = 0f) =>
                Root + new Vector3((x - Facing * height * .076f) * Size, layer, height * Size);

            internal Color Color(Color color) => WoodMeshFrame.Alpha(color, Alpha);

        }

        internal static void Draw(WoodMeshFrame mesh, CompWoodConstruct source, Vector3 root, float time,
            float growth, float size, float fade, int quality)
        {
            // Generated from the existing birth tick, so loading a mature statue never replays its emergence.
            float body = Smooth(growth / .83f);
            float unfurl = Smooth((growth - .23f) / .77f);
            float facing=source.parent.Rotation==Rot4.East? -1f : 1f;
            var rear = new Sculpture(mesh,root+new Vector3(facing*.22f*size*body,-.010f,.04f*size*body),size,fade,facing);
            mesh.Disc(root,1.11f*size,.48f*size,Alpha(Recess,.53f*body*fade),Alpha(Recess,0f),18);
            CrownAndArms(rear,time,body,unfurl,source.salvo,quality);
            DrawFront(root, size, body, fade, facing);
        }

        private static void DrawFront(Vector3 root, float size, float growth, float opacity, float facing)
        {
            if (growth < .001f) return;
            frontMaterial ??= MaterialPool.MatFrom(FrontPath, ShaderDatabase.Transparent);
            FrontTint.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1f, 1f, opacity));
            float height = 2.08f * size * growth;
            float width = 2.06f * size * Mathf.Sqrt(growth);
            var center = root + new Vector3(-facing * .24f * size * growth, .056f, height * .5f - .10f * size * growth);
            var transform = Matrix4x4.TRS(center, Quaternion.identity, new Vector3(width, 1f, height));
            Graphics.DrawMesh(facing < 0f ? MeshPool.plane10Flip : MeshPool.plane10, transform, frontMaterial,
                0, null, 0, FrontTint);
        }

        private static void CrownAndArms(Sculpture s, float time, float rise, float unfurl, int waves, int quality)
        {
            if (unfurl < .001f) return;
            Vector3 center=s.Point(0,1.35f*rise,-.026f);
            // A carved mandorla under the branches keeps the silhouette readable between the arms.
            const int sections=26;
            for(int i=0;i<sections;i++)
            {
                float a=Mathf.Lerp(-.12f,Mathf.PI+.12f,i/(float)sections);
                float b=Mathf.Lerp(-.12f,Mathf.PI+.12f,(i+1)/(float)sections);
                float r=1.47f*unfurl*s.Size;
                s.Mesh.Quad(center+FanDirection(a,s.Facing)*r*.77f,center+FanDirection(a,s.Facing)*r,center+FanDirection(b,s.Facing)*r,center+FanDirection(b,s.Facing)*r*.77f,
                    s.Color(Recess),s.Color(BarkEdge),s.Color(Cedar),s.Color(Recess));
                s.Mesh.Line(center+FanDirection(a,s.Facing)*(r*.92f),center+FanDirection(b,s.Facing)*(r*.92f),s.Size*.011f*unfurl,s.Size*.011f*unfurl,s.Color(Honey),s.Color(Honey));
            }
            for(int tier=0;tier<5;tier++)
            {
                int count=16-tier*2;
                if(quality==0) count-=2;
                float reach=2.15f-tier*.23f;
                for(int i=0;i<count;i++)
                {
                    float portion=(i+.5f)/count;
                    float angle=Mathf.Lerp(-.13f,Mathf.PI+.13f,portion);
                    float cant=Mathf.Cos(angle);
                    float progress=Smooth((unfurl-.007f*i-.034f*tier)/.81f);
                    if(progress<.005f)continue;
                    float sway=.047f*Mathf.Sin(time*.72f+i*.62f-tier)+.012f*waves*Mathf.Sin(time*2f+i);
                    var root=s.Point(cant*.16f+s.Facing*(.19f-.077f*tier),(1.19f-.056f*tier)*rise,-.022f+.004f*tier);
                    Vector3 forward=FanDirection(angle+sway,s.Facing);
                    Vector3 right=new Vector3(forward.z,0,-forward.x);
                    float length=reach*progress*s.Size;
                    var elbow=root+forward*length*.59f+right*(-cant*.13f*length);
                    var wrist=root+forward*length+right*(cant*.17f*length);
                    var shoulder=Vector3.Lerp(root,elbow,.43f);
                    shoulder+=right*(-cant*.09f*length);
                    float armWidth=(.084f-.005f*tier)*s.Size*progress;
                    CarvedLimb(s.Mesh,root,shoulder,elbow,wrist,armWidth,armWidth*.62f,s.Alpha,.38f+.086f*tier,4);
                    Band(s.Mesh,elbow,wrist,armWidth*.80f,s.Alpha);
                    CarvedPalm(s.Mesh,wrist-forward*armWidth*.52f,wrist+forward*armWidth*.71f,
                        (.115f-.008f*tier)*s.Size*progress,.73f+.08f*Mathf.Sin(time+i*.57f),s.Alpha,2);
                }
            }
        }

        private static Vector3 FanDirection(float angle,float facing)
        {
            float lateral=Mathf.Cos(angle);
            float depth=Mathf.Sin(angle);
            float compression=lateral*facing<0f ? .55f : 1.12f;
            return new Vector3(lateral*compression+.17f*facing*depth,0,depth*.96f+.11f*lateral*facing);
        }

        internal static void CarvedPalm(WoodMeshFrame mesh,Vector3 joint,Vector3 palm,float size,float open,float opacity,int fingerSegments=3)
        {
            if(size<.001f||opacity<.01f)return;
            Vector3 forward=(palm-joint).normalized;
            if(forward.sqrMagnitude < .001f)forward=Vector3.forward;
            Vector3 side=new Vector3(forward.z,0,-forward.x);
            var lower=palm-forward*size*.32f;
            var knuckles=palm+forward*size*.34f;
            mesh.Quad(lower-side*size*.40f,lower+side*size*.46f,knuckles+side*size*.61f,knuckles-side*size*.58f,
                Alpha(BarkEdge,opacity),Alpha(Cedar,opacity),Alpha(Honey,opacity),Alpha(Cedar,opacity));
            mesh.Leaf(lower+side*size*.13f,knuckles-side*size*.20f,.14f*size,Alpha(Grain,opacity*.76f));
            for(int digit=0;digit<5;digit++)
            {
                float offset=(digit-2)*.235f;
                float length=(digit==0?.66f: .91f- .055f*Mathf.Abs(digit-2))*size;
                var basePoint=knuckles+side*(offset*size);
                if(digit==0)basePoint-=forward*size*.28f;
                var hinge=basePoint+(forward*(.58f*open+.28f)+side*(digit==0?-.32f:offset*.25f))*length;
                var tip=hinge+(forward*(.44f*open-.21f)+side*(digit==0?.05f:-offset*(1f-open)*.51f))*length;
                CarvedLimb(mesh,basePoint,Vector3.Lerp(basePoint,hinge,.56f),hinge,tip,size*.115f,size*.056f,opacity,.79f,fingerSegments);
            }
        }

        private static void Band(WoodMeshFrame mesh,Vector3 forearm,Vector3 wrist,float width,float opacity)
        {
            var start=Vector3.Lerp(forearm,wrist,.73f)+Vector3.up*.001f;
            var end=Vector3.Lerp(forearm,wrist,.86f)+Vector3.up*.001f;
            mesh.Line(start,end,width*1.05f,width,Alpha(Recess,opacity),Alpha(Cedar,opacity));
            mesh.Line(Vector3.Lerp(start,end,.29f)+Vector3.up*.001f,end+Vector3.up*.001f,width*.88f,width*.87f,Alpha(Honey,opacity),Alpha(Cedar,opacity));
        }

        private static void CarvedLimb(WoodMeshFrame mesh,Vector3 a,Vector3 b,Vector3 c,Vector3 d,
            float start,float end,float opacity,float light,int steps=5)
        {
            if(start<.001f)return;
            Color edge=Alpha(BarkEdge,opacity), middle=Alpha(Color.Lerp(Cedar,Honey,light*.62f),opacity);
            Color bright=Alpha(Color.Lerp(Honey,Grain,light*.48f),opacity);
            Color underside=Alpha(Color.Lerp(Recess,Cedar,.56f),opacity);
            Vector3 previous=a;
            Vector3 left=Side(a,b);
            if(left.sqrMagnitude<.001f)left=Side(a,d);
            float oldWidth=start;
            for(int j=1;j<=steps;j++)
            {
                float t=j/(float)steps, u=1f-t;
                Vector3 point=a*(u*u*u)+b*(3f*u*u*t)+c*(3f*u*t*t)+d*(t*t*t);
                Vector3 tangent=(b-a)*(3f*u*u)+(c-b)*(6f*u*t)+(d-c)*(3f*t*t);
                Vector3 side=Side(Vector3.zero,tangent);
                float width=Mathf.Lerp(start,end,t)*(1f+.095f*Mathf.Sin(Mathf.PI*t));
                if(side.sqrMagnitude<.001f)side=left;
                mesh.Quad(previous-left*oldWidth,previous-left*oldWidth*.34f,point-side*width*.34f,point-side*width,edge,underside,underside,edge);
                mesh.Quad(previous-left*oldWidth*.34f,previous+left*oldWidth*.52f,point+side*width*.52f,point-side*width*.34f,middle,bright,bright,middle);
                mesh.Quad(previous+left*oldWidth*.52f,previous+left*oldWidth,point+side*width,point+side*width*.52f,bright,edge,edge,bright);
                previous=point;left=side;oldWidth=width;
            }
        }
    }
}
