using UnityEngine;
using Verse;
using static NinjutsuSystem.WoodMeshFrame;

namespace NinjutsuSystem
{
    internal static class WoodMotionParticles
    {
        private static readonly Color Soil = new Color(.53f,.36f,.23f);
        private static readonly Color Pollen = new Color(1f,.81f,.32f);
        private static readonly Color Chakra = new Color(.49f,.88f,.43f);

        internal static void Draw(WoodMeshFrame mesh, MapComponent_WoodMotion.Cue cue, float t, int quality)
        {
            Vector3 origin=cue.start;
            Vector3 target=cue.end;
            origin.y=target.y=AltitudeLayer.MoteOverhead.AltitudeFor()+.049f;
            switch(cue.kind)
            {
                case WoodMotion.Palm:
                case WoodMotion.Fist:
                    Strike(mesh,origin,target,cue.size,t,cue.seed,quality,cue.kind==WoodMotion.Palm);
                    break;
                case WoodMotion.Pollen:
                    PollenStream(mesh,origin,cue.size,t,cue.seed,quality);
                    break;
                case WoodMotion.Seal:
                case WoodMotion.Absorb:
                case WoodMotion.Sense:
                    ChakraPulse(mesh,origin,target,cue.size,t,cue.seed,quality,cue.kind);
                    break;
                case WoodMotion.Growth:
                case WoodMotion.Weave:
                    Sprouts(mesh,target,cue.size,t,cue.seed,quality,cue.kind==WoodMotion.Weave);
                    break;
                default:
                    Debris(mesh,target,cue.size,t,cue.seed,quality,cue.kind==WoodMotion.Break);
                    break;
            }
        }

        private static void Strike(WoodMeshFrame mesh,Vector3 start,Vector3 target,float size,float t,int seed,int quality,bool palm)
        {
            Vector3 side=Side(start,target);
            if(side.sqrMagnitude<.01f)side=Vector3.right;
            float fly=Smooth(t/.54f);
            float retract=Smooth((t-.58f)/.42f);
            float distance=Vector3.Distance(start,target);
            float alpha=1f-retract;
            Vector3 elbow=Vector3.Lerp(start,target,.49f*fly)+side*((Noise(seed,6)-.5f)*Mathf.Min(5f,distance*.46f))*fly;
            elbow.z+=Mathf.Sin(fly*Mathf.PI*.58f)*size*.70f;
            Vector3 head=Vector3.Lerp(start,target,fly);
            head.z+=Mathf.Sin(fly*Mathf.PI)*size*.92f;
            head=Vector3.Lerp(head,elbow,retract*.7f);
            Vector3 wrist=Vector3.Lerp(elbow,head,.84f);
            float width=size*(.30f+.12f*fly)*alpha;
            mesh.Timber(start,elbow,width*.54f,width*.95f,alpha,.56f);
            mesh.Timber(elbow,wrist,width*.95f,width,alpha,.78f);
            if(palm) MokutonBuddhaModel.CarvedPalm(mesh,wrist,head,size*fly*.68f*alpha,1f-.55f*retract,alpha);
            else WoodMotionModels.Hand(mesh,wrist,head,size*fly*.56f*alpha,.14f,alpha);
            if(t>.47f)
            {
                float impact=(t-.47f)/.53f;
                Debris(mesh,target,size*1.13f,impact,seed,quality,true);
            }
        }

        private static void PollenStream(WoodMeshFrame mesh,Vector3 root,float radius,float t,int seed,int quality)
        {
            // Cohesive billows originate at the blossom and break into drifting grains.
            int count=7+quality*6;
            for(int i=0;i<count;i++)
            {
                float drift=Smooth(t*(.72f+.48f*Noise(seed,i)));
                float angle=Noise(seed,i+count)*6.28f+t*.84f;
                var p=root+Dir(angle)*(radius*drift*(.30f+Noise(seed,i+39)*.65f));
                p.z+=.65f+.36f*Mathf.Sin(t*4+i)*drift;
                float fade=Mathf.Sin(Mathf.PI*t)*(.33f+.28f*Noise(seed,i+21));
                float size=(.15f+drift*.36f)*(1f+Noise(seed,i+50)*.45f);
                mesh.Disc(p,size*1.31f,size,Alpha(Pollen,fade*.49f),Alpha(Pollen,0),9);
                mesh.Disc(p,size*.16f,size*.16f,Alpha(Pollen,fade),Alpha(Pollen,fade*.25f),6);
            }
        }

        private static void ChakraPulse(WoodMeshFrame mesh,Vector3 origin,Vector3 target,float size,float t,int seed,int quality,WoodMotion kind)
        {
            int rays=6+quality*4;
            float alpha=Mathf.Sin(t*Mathf.PI);
            Color color=kind==WoodMotion.Absorb?new Color(.46f,.88f,1f):Sap;
            for(int i=0;i<rays;i++)
            {
                float angle=i*6.283185f/rays+t*.93f+seed*.17f;
                var dir=Dir(angle);
                float reach=size*(kind==WoodMotion.Sense?t:.23f+.57f*t);
                var a=Vector3.Lerp(origin,target,t)+dir*reach;
                if(kind==WoodMotion.Absorb)
                    a=Vector3.Lerp(origin,target,Smooth(t)) + dir*(size*(1f-t)*.54f);
                var b=a+Dir(angle+.6f)*(.17f+size*.24f);
                mesh.Line(a,b,.058f*alpha,.008f,Alpha(color,.8f*alpha),Alpha(color,0f));
                if(kind==WoodMotion.Seal)
                {
                    var lower=target+dir*(reach*.72f);
                    mesh.Timber(lower,a,.07f*alpha,.022f,alpha*.84f,.63f);
                }
            }
        }

        private static void Sprouts(WoodMeshFrame mesh,Vector3 point,float size,float t,int seed,int quality,bool weave)
        {
            float growth=Smooth(t/.62f);
            float alpha=1f-Smooth((t-.58f)/.42f);
            int shoots=3+quality;
            for(int i=0;i<shoots;i++)
            {
                Vector3 ray=Dir(i*2.4f+Noise(seed,0)*6f);
                Vector3 root=point+ray*(size*.14f);
                Vector3 split=root+ray*(size*growth*.30f)+new Vector3(0,0,size*growth*.19f);
                Vector3 tip=split+ray*(size*growth*.15f)+new Vector3(0,0,size*growth*.43f);
                mesh.Timber(root,split,.12f*size*growth,.087f*size*growth,alpha,.82f);
                mesh.Timber(split,tip,.087f*size*growth,.009f*size*growth,alpha,.78f);
                if(weave)
                {
                    Vector3 cross=point+Dir(i*2.4f+.84f)*(.64f*size*growth);
                    mesh.Timber(split,cross,.081f*size*growth,.043f*size*growth,alpha,.65f);
                }
                else mesh.Leaf(split,split+ray*(size*.42f*growth),size*.15f*growth,Alpha(LeafGreen,alpha));
            }
            if(t<.67f)Debris(mesh,point,size*.65f,t/.67f,seed,quality,false);
        }

        private static void Debris(WoodMeshFrame mesh,Vector3 point,float size,float t,int seed,int quality,bool snapped)
        {
            float alpha=1f-Smooth(t);
            float burst=1f-(1f-t)*(1f-t);
            mesh.Disc(point,size*(.31f+burst*.91f),size*(.22f+burst*.58f),Alpha(Soil,.36f*alpha),Alpha(Soil,0),13);
            int chunks=5+quality*5;
            for(int i=0;i<chunks;i++)
            {
                float angle=Noise(seed,i)*6.283f;
                float reach=(.31f+Noise(seed,i+83)*.95f)*size*burst;
                float lift=Mathf.Sin(t*Mathf.PI)*size*(.19f+Noise(seed,i+27)*.55f);
                Vector3 pos=point+Dir(angle)*reach+new Vector3(0,0,lift);
                Vector3 spin=Dir(angle+t*5f+i*.8f);
                float width=size*(.031f+Noise(seed,i+12)*.075f)*alpha;
                mesh.Leaf(pos-spin*width,pos+spin*width*(snapped?2.5f:1.5f),width*.56f,Alpha(snapped?Cut:Soil,alpha));
                if(snapped && i%3==0 && t<.48f)
                    mesh.Line(point+Dir(angle)*reach*.63f,pos,.034f*alpha,.009f,Alpha(Cut,alpha*.8f),Alpha(Cut,0));
            }
        }
    }
}
