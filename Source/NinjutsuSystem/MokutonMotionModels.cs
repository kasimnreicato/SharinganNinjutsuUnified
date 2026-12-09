using UnityEngine;
using Verse;
using static NinjutsuSystem.WoodMeshFrame;

namespace NinjutsuSystem
{
    internal static class WoodMotionModels
    {
        private static Vector3 At(Vector3 origin, float x, float z, float layer = 0f) => origin + new Vector3(x, layer, z);

        internal static void Draw(WoodMeshFrame mesh, CompWoodConstruct c, int tick, int quality)
        {
            Thing entity = c.parent;
            int seed = entity.thingIDNumber;
            int age = Mathf.Max(0, tick - c.bornTick);
            float time = tick * .055f + seed % 53;
            Vector3 origin = entity.def.defName == "NS_WoodBuddhaEntity" ? BuddhaMarch.DrawPosition(c, tick) : entity.DrawPos;
            origin.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            string id = entity.def.defName;
            switch (id)
            {
                case "NS_WoodAttackPulse":
                    Cone(mesh, c, origin, age, quality);
                    return;
                case "SC_WoodReleaseZone":
                case "NS_WoodSenseRoot":
                    Network(mesh, origin, id == "SC_WoodReleaseZone" ? 3.2f : 2.7f, time, Smooth(age / 26f), seed, quality);
                    return;
                case "NS_WoodCloneDebris":
                    for (int i = 0; i < 5; i++)
                        mesh.Timber(origin + Dir(i * 2.4f) * .16f, origin + Dir(i * 2.4f) * (.4f + Noise(seed, i) * .38f), .095f, .034f, .92f);
                    return;
            }

            float size = c.Art.At(c.Art.sizeLevels, c.level);
            float grow = Smooth(age / (entity is Pawn ? 36f : 21f));
            if (grow <= .001f) return;
            float fade = Mathf.Lerp(.25f, 1f, Mathf.Clamp01((c.expiresAt - tick) / 13f));
            switch (id)
            {
                case "NS_WoodDragonPawn":
                case "NS_WoodDragonEntity": Dragon(mesh, c, origin, time, grow, size, fade, quality); break;
                case "NS_WoodGolemEntity": Humanoid(mesh, c, origin, time, grow, size * 1.1f, fade); break;
                case "NS_WoodBuddhaEntity": MokutonBuddhaModel.Draw(mesh,c,origin,time,grow,BuddhaScale(c),fade,quality); break;
                case "NS_WoodFlower": Blossom(mesh, origin, time, grow, fade); break;
                case "NS_WoodGiantHand":
                    Vector3 palm = TargetPoint(c, origin);
                    palm.z += .62f * grow;
                    Hand(mesh, origin, Vector3.Lerp(origin, palm, grow), .64f * size * grow, .14f + .86f * (1f - Smooth((age - 11) / 15f)), fade);
                    break;
                case "NS_WoodBarrier":
                case "NS_WoodMaskBarrier": Panel(mesh, c, origin, grow, fade, seed); break;
                default: Roots(mesh, origin, TargetPoint(c, origin), grow, c.Art.art == WoodArt.Burial, time, fade, seed); break;
            }
        }

        internal static float BuddhaScale(CompWoodConstruct c) => 4.50f * c.Art.At(c.Art.sizeLevels, c.level);

        private static Vector3 TargetPoint(CompWoodConstruct c, Vector3 origin)
        {
            Vector3 target = c.target?.Spawned == true ? c.target.DrawPos : origin;
            target.y = origin.y;
            return target;
        }

        private static void Roots(WoodMeshFrame mesh, Vector3 root, Vector3 target, float grow, bool tower, float time, float fade, int seed)
        {
            mesh.Disc(root, .59f * grow, .37f * grow, new Color(.15f,.08f,.035f,.64f * fade), new Color(.16f,.08f,.025f,0f));
            float height = tower ? 1.8f : .76f;
            int count = tower ? 7 : 5;
            for (int i = 0; i < count; i++)
            {
                float gate = Smooth((grow - .045f * i) / .72f);
                Vector3 foot = root + Dir(6.28f * i / count + seed % 11) * (.54f * gate);
                Vector3 last = foot;
                for (int s = 1; s <= 5; s++)
                {
                    float t = s / 5f * gate;
                    float swing = i * 2.4f + t * (tower ? 5.2f : 4.3f);
                    var whip = Dir(swing) * ((tower ? .5f : .42f) * t);
                    Vector3 next = Vector3.Lerp(foot, target, t) + whip + new Vector3(0f, s * .001f, t * height + .025f * Mathf.Sin(time + t * 3));
                    float thickness = (tower ? .16f : .104f) * gate * (1f - t * .65f);
                    mesh.Timber(last, next, thickness + .015f * gate, thickness, fade, .27f + .11f * i);
                    if (tower && s == 3)
                        mesh.Leaf(next, next + Dir(swing) * .47f * gate, .11f * gate, Alpha(LeafGreen, fade * .78f));
                    last = next;
                }
            }
        }

        private static void Panel(WoodMeshFrame mesh, CompWoodConstruct c, Vector3 origin, float grow, float fade, int seed)
        {
            bool cage = c.Art.art == WoodArt.Cage;
            bool mask = c.Art.art == WoodArt.MaskShield;
            Vector3 center = c.aimCell.IsValid ? c.aimCell.ToVector3Shifted() : (c.caster?.DrawPos ?? origin);
            center.y = origin.y;
            Vector3 facing = (origin - center).normalized;
            if (facing.sqrMagnitude < .1f) facing = Vector3.forward;
            Vector3 side = new Vector3(facing.z, 0, -facing.x);
            if (Mathf.Abs(side.x) < .5f) side = -side;
            mesh.Disc(origin, .55f, .38f, new Color(.17f,.08f,.035f,.52f * grow), Color.clear);
            for (int i = 0; i < (cage ? 3 : 5); i++)
            {
                float lift = Smooth((grow - .055f * i) / .77f);
                if (lift <= .001f) continue;
                float offset = (i - (cage ? 1f : 2f)) * (cage ? .31f : .195f);
                Vector3 a = origin + side * offset + facing * .12f;
                float height = lift * ((mask ? 1.22f : cage ? 1.02f : .92f) + .21f * Noise(seed, i));
                Vector3 b = a + new Vector3(0f,.001f,height * .58f) - facing * .12f * lift;
                Vector3 tip = b + new Vector3(0f,.002f,height * .42f) - facing * .20f * lift + side * (.1f - offset) * lift;
                float width = (cage ? .089f : .128f) * lift;
                mesh.Timber(a,b,width,width,fade,Noise(seed,i));
                mesh.Timber(b,tip,width,width*.56f,fade,Noise(seed,i));
                mesh.Disc(tip,width*.57f,width*.35f,Alpha(Cut,fade),Alpha(Oak,fade),8);
            }
            if (!cage && grow > .55f)
            {
                var a = At(origin,-.44f,.56f*grow,.015f);
                var b = At(origin,.44f,.61f*grow,.015f);
                mesh.Timber(a,b,.16f*grow,.12f*grow,fade,mask?.17f:.75f);
                if(mask)
                {
                    mesh.Leaf(a,At(origin,-.09f,.53f*grow,.016f),.048f,Alpha(Cut,fade));
                    mesh.Leaf(b,At(origin,.09f,.54f*grow,.016f),.048f,Alpha(Cut,fade));
                }
            }
        }

        internal static void Hand(WoodMeshFrame mesh, Vector3 wrist, Vector3 palm, float size, float open, float alpha)
        {
            Vector3 axis = (palm-wrist).normalized;
            if (axis.sqrMagnitude < .001f) axis = Vector3.forward;
            Vector3 side = new Vector3(axis.z,0,-axis.x);
            mesh.Timber(wrist,palm,size*.48f,size*.73f,alpha,.6f);
            mesh.Disc(palm,size*.70f,size*.49f,Alpha(Cut,alpha),Alpha(Bark,alpha),12);
            for (int i=0;i<5;i++)
            {
                float spread=(i-2)*.31f;
                Vector3 knuckle=palm+side*spread*size;
                Vector3 joint=knuckle+(axis*.66f+side*spread*.35f*open)*size;
                Vector3 tip=joint+(axis*(.54f*open-.22f)+side*(-spread*.53f*(1f-open)))*size;
                mesh.Timber(knuckle,joint,size*.16f,size*.122f,alpha,.73f-.06f*i);
                mesh.Timber(joint,tip,size*.125f,size*.061f,alpha,.72f);
            }
        }

        private static void Blossom(WoodMeshFrame mesh, Vector3 root, float time, float grow, float alpha)
        {
            Vector3 crown = At(root,.13f*Mathf.Sin(time)*grow,.89f*grow,.008f);
            mesh.Timber(root,Vector3.Lerp(root,crown,.55f),.22f*grow,.13f*grow,alpha);
            mesh.Timber(Vector3.Lerp(root,crown,.55f),crown,.13f*grow,.077f*grow,alpha);
            for(int i=0;i<5;i++)
            {
                Vector3 start=Vector3.Lerp(root,crown,.22f+i*.1f);
                mesh.Leaf(start,start+Dir(i*2.41f+time*.08f)*(.61f*grow),.19f*grow,Alpha(LeafGreen,alpha));
            }
            float bloom=Smooth((grow-.30f)/.70f)*(.91f+.08f*Mathf.Sin(time*.8f));
            for(int i=0;i<10;i++)
            {
                float ring=i<5?1f:.71f;
                Vector3 tip=crown+Dir(i*1.2566f+(i<5?0f:.62f)+.10f*Mathf.Sin(time))*(1.2f*bloom*ring);
                Color petal=Color.Lerp(new Color(.66f,.16f,.37f),new Color(1f,.64f,.72f),ring*.53f+.37f*Noise(82,i));
                mesh.Leaf(crown+Vector3.up*(i*.001f),tip+Vector3.up*(i*.001f),.36f*bloom*ring,Alpha(petal,alpha));
            }
            mesh.Disc(crown+Vector3.up*.018f,.24f*bloom,.20f*bloom,Alpha(new Color(1f,.88f,.38f),alpha),Alpha(new Color(.69f,.32f,.06f),alpha),10);
        }

        private static void Network(WoodMeshFrame mesh, Vector3 origin, float size, float time, float grow, int seed, int quality)
        {
            for(int ray=0;ray<5+quality;ray++)
            {
                float angle=ray*1.2566f+seed%27;
                Vector3 last=origin;
                for(int i=1;i<=5;i++)
                {
                    float t=i/5f;
                    Vector3 p=origin+Dir(angle+Mathf.Sin(t*9+ray)*.16f)*(t*size*grow);
                    mesh.Timber(last,p,(.096f-.072f*t)*grow,(.078f-.064f*t)*grow,.71f,.2f);
                    float current=Mathf.Pow(Mathf.Max(0f,Mathf.Cos(time*2f-t*8f+ray*.28f)),6);
                    mesh.Line(last+Vector3.up*.005f,p+Vector3.up*.005f,.033f,.014f,Alpha(Sap,.71f*current),Alpha(Sap,.18f*current));
                    last=p;
                }
            }
        }

        private static void Cone(WoodMeshFrame mesh, CompWoodConstruct c, Vector3 origin, int tick, int quality)
        {
            if(!c.aimCell.IsValid || tick>57) return;
            Vector3 offset=c.aimCell.ToVector3Shifted()-origin;
            float angle=Mathf.Atan2(offset.z,offset.x),half=c.Art.coneAngle*Mathf.Deg2Rad*.5f;
            float range=Mathf.Min(30f,c.Art.range*c.Art.At(c.Art.radiusLevels,c.level));
            float fade=1f-Smooth((tick-28f)/29f);
            int count=5+quality*2;
            for(int i=0;i<count;i++)
            {
                float grow=Smooth((tick-i*.8f)/13f);
                Vector3 last=origin;
                float heading=angle+Mathf.Lerp(-half,half,i/(float)(count-1));
                for(int j=1;j<=8;j++)
                {
                    float t=j/8f;
                    Vector3 p=origin+Dir(heading+Mathf.Sin(j*1.4f+i)*.085f)*(range*grow*t);
                    float width=.30f*(1f-t)+.035f;
                    mesh.Timber(last,p,width*grow,(width-.026f)*grow,fade,.8f);
                    if(j>1 && j<7 && (j+i)%2==0)
                    {
                        Vector3 twig=p+Dir(heading+((j%3)==0?-.5f:.54f))*(range*.19f*grow*(1f-.72f*t));
                        mesh.Timber(p,twig,width*.52f*grow,.014f*grow,fade,.58f);
                        if(quality>0) mesh.Leaf(twig,twig+Dir(heading+.43f)*(.53f*grow),.14f*grow,Alpha(LeafGreen,fade));
                    }
                    last=p;
                }
            }
        }

        private static void Dragon(WoodMeshFrame mesh, CompWoodConstruct c, Vector3 origin, float time, float grow, float scale, float fade, int quality)
        {
            Vector3 aim=TargetPoint(c,origin);
            bool binding=c.state==WoodEntityState.Binding && c.binding!=WoodBindFlags.None;
            Vector3 head=binding ? aim+new Vector3(.2f,0,.82f) : origin+(c.parent.Rotation.FacingCell.ToVector3()*.76f+new Vector3(0,0,.57f))*scale;
            Vector3 heading=(head-origin).normalized;
            if(heading.sqrMagnitude<.001f) heading=Vector3.forward;
            Vector3 lateral=new Vector3(heading.z,0,-heading.x);
            Vector3 last=origin;
            int joints=13+quality*3;
            for(int i=0;i<=joints;i++)
            {
                float t=i/(float)joints;
                Vector3 point;
                if(binding)
                {
                    float phase=time*.63f+(1f-t)*8.3f;
                    point=Vector3.Lerp(origin,head,t)+Dir(phase)*(.68f*scale*Mathf.Sin(t*Mathf.PI));
                }
                else
                {
                    float wave=Mathf.Sin(time*1.65f+(1f-t)*9f);
                    point=head-heading*((1f-t)*4.9f*scale)+lateral*(wave*1.29f*scale*Mathf.Sin(t*Mathf.PI));
                }
                point=Vector3.Lerp(origin,point,grow);
                float width=(.054f+t*.36f)*grow*scale;
                if(i>0)
                {
                    mesh.Timber(last,point,width*.92f,width,fade,.32f+.26f*(i%2));
                    if(i%2==0 && t>.21f)
                        mesh.Leaf(point,point+lateral*(width*1.6f)-heading*(width*.8f),width*.34f,Alpha(Oak,fade));
                }
                last=point;
            }
            Vector3 tip=last+heading*(scale*grow*.53f);
            mesh.Timber(last,tip,.43f*grow*scale,.23f*grow*scale,fade,.86f);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 cheek=last+lateral*(side*.34f*scale*grow);
                Vector3 horn=cheek+(lateral*(side*.35f)-heading*.56f+Vector3.forward*.18f)*(scale*grow);
                mesh.Timber(cheek,horn,.12f*scale*grow,.012f*grow,fade,.88f);
                Vector3 eye=Vector3.Lerp(cheek,tip,.52f)+Vector3.up*.012f;
                mesh.Disc(eye,.089f*scale*grow,.071f*scale*grow,Alpha(Sap,fade),Alpha(LeafGreen,fade),8);
                mesh.Timber(eye,tip+lateral*side*.30f*grow*scale,.08f*grow,.02f,fade,.38f);
            }
        }

        private static void Humanoid(WoodMeshFrame mesh, CompWoodConstruct c, Vector3 root, float time, float grow, float size, float fade)
        {
            var pawn=(Pawn)c.parent;
            bool moving=pawn.pather?.Moving==true;
            float swing=moving?Mathf.Sin(time*2.1f):Mathf.Sin(time*.63f)*.10f;
            float attack=1f-Mathf.Clamp01((c.Art.meleeInterval-(c.nextAttackTick-Find.TickManager.TicksGame))/21f);
            if(c.nextAttackTick<=Find.TickManager.TicksGame) attack=0f;
            Vector3 hips=At(root,0,.61f*size*grow);
            Vector3 chest=At(root,swing*.085f*size,1.48f*size*grow,.008f);
            Vector3 head=At(chest,0,.57f*size*grow,.014f);
            mesh.Disc(root,.88f*size,.41f*size,new Color(.15f,.08f,.04f,.47f*fade*grow),Color.clear);
            for(int side=-1;side<=1;side+=2)
            {
                var foot=At(root,side*.46f*size,swing*side*.33f*size*grow);
                var knee=At(hips,side*.50f*size,-.23f*size*grow,.004f);
                mesh.Timber(hips,knee,.34f*size*grow,.28f*size*grow,fade,.54f);
                mesh.Timber(knee,foot,.28f*size*grow,.22f*size*grow,fade,.5f);
            }
            mesh.Timber(hips,chest,.43f*size*grow,.66f*size*grow,fade,.83f);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 shoulder=At(chest,side*.54f*size*grow,-.09f*size*grow,.014f);
                Vector3 elbow=At(shoulder,side*.43f*size*grow,(-.38f+side*swing*.15f)*size*grow,.006f);
                Vector3 fist=At(elbow,side*(.11f+.27f*attack)*size*grow,(-.32f+attack*.57f)*size*grow,.008f);
                mesh.Timber(shoulder,elbow,.28f*size*grow,.22f*size*grow,fade,.48f);
                Hand(mesh,elbow,fist,.28f*size*grow,.22f,fade);
            }
            mesh.Timber(chest,head,.33f*size*grow,.245f*size*grow,fade,.84f);
            mesh.Disc(head,.29f*grow*size,.29f*grow*size,Alpha(Cut,fade),Alpha(Bark,fade),11);
            for(int i=-1;i<=1;i+=2)
                mesh.Leaf(At(head,i*.05f*size,-.04f*size,.012f),At(head,i*.19f*size,.015f*size,.012f),.035f*size*grow,Alpha(Sap,fade));
        }
    }
}
