using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using SharinganCybernetics;
using UnityEngine;
using Verse;

namespace NinjaSpecialHeroes
{
    public static class HeroVisuals
    {
        private static readonly Action<Vector3,float,float> WindCharge=AccessTools.MethodDelegate<Action<Vector3,float,float>>(
            AccessTools.Method(typeof(ChakraUtility).Assembly.GetType("NinjutsuSystem.RasenshurikenPresentation169",true),"Charge"));
        private static readonly Action<MapComponent_KamuiCastVisuals,Vector3,float,bool,bool> SpatialBurst=AccessTools.MethodDelegate<Action<MapComponent_KamuiCastVisuals,Vector3,float,bool,bool>>(
            AccessTools.Method(typeof(MapComponent_KamuiCastVisuals),"Burst"));
        private static Material orb,trail;
        public static void Arrive(Pawn pawn)
        {if(pawn?.Spawned==true){FleckMaker.ThrowSmoke(pawn.DrawPos,pawn.Map,1.8f);NinjutsuStageAudio.Release(pawn,"NS_ShadowClone");}}
        public static void Dissolve(Pawn pawn,bool spatial)
        {
            if(pawn?.Spawned!=true)return;
            FleckMaker.ThrowSmoke(pawn.DrawPos,pawn.Map,2.5f);FleckMaker.ThrowDustPuffThick(pawn.DrawPos,pawn.Map,1.3f,Color.white);
            if(spatial)SpatialBurst(NinjaMapComponents225.Get<MapComponent_KamuiCastVisuals>(pawn.Map),pawn.DrawPos,1f,true,true);
            NinjutsuStageAudio.Finish(pawn,"NS_ShadowClone");
        }
        public static void Counter(Pawn pawn)
        {if(pawn?.Spawned==true)FleckMaker.Static(pawn.Position,pawn.Map,FleckDefOf.PsycastAreaEffect,.7f);}
        public static void Charge(Pawn pawn,float progress,bool leader)
        {
            Vector3 at=pawn.DrawPos+pawn.Rotation.FacingCell.ToVector3()*.4f;at.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            if(leader)WindCharge(at+new Vector3(0,0,.65f),Mathf.Clamp01(progress),Find.TickManager.TicksGame*12f);
            else
            {
                if(orb==null)orb=MaterialPool.MatFrom("Things/Abilities/RasenganOrb",ShaderDatabase.TransparentPostLight);
                float size=.3f+.3f*progress;
                Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(size,size)),at,Quaternion.AngleAxis(Find.TickManager.TicksGame*18f,Vector3.up),orb,0);
            }
        }
        public static void Trail(Vector3 at,float opacity)
        {
            if(trail==null)trail=MaterialPool.MatFrom("Things/Abilities/RasenganOrb",ShaderDatabase.MoteGlow,new Color(1f,.67f,.1f,.22f));
            at.y=AltitudeLayer.MoteOverhead.AltitudeFor();
            Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(.55f*opacity,.85f*opacity)),at,Quaternion.identity,trail,0);
        }
    }
    public sealed class MapComponent_HeroVisuals : MapComponent
    {
        private struct Trail {public Vector3 at;public int tick;}
        private readonly List<Trail> trails=new List<Trail>();
        public MapComponent_HeroVisuals(Map map):base(map){}
        public override void MapComponentTick()
        {
            int now=MapComponent_HeroEncounters.Now;trails.RemoveAll(t=>now-t.tick>18);
            if(now%6!=0)return;
            var controller=map.GetComponent<MapComponent_HeroEncounters>();
            foreach(var encounter in controller.encounters)foreach(var member in encounter.members)
                if(member.role==HeroRole.Cloak&&member.pawn?.Spawned==true&&!WoodAdvanced.Suppressed(member.pawn)&&member.pawn.pather.Moving&&!member.pawn.Position.Fogged(map))
                    trails.Add(new Trail {at=member.pawn.DrawPos,tick=now});
        }
        public override void MapComponentDraw()
        {
            if(Find.CurrentMap!=map)return;
            int now=MapComponent_HeroEncounters.Now;
            foreach(var trail in trails)HeroVisuals.Trail(trail.at,1-(now-trail.tick)/20f);
            var controller=map.GetComponent<MapComponent_HeroEncounters>();
            foreach(var encounter in controller.encounters)
            {
                foreach(var squad in encounter.squads)
                {
                    if(squad.state!=HeroSquadState.Charging)continue;
                    float progress=(now-squad.chargeStarted)/(float)encounter.hero.chargeTicks;int role=0;
                    foreach(var member in encounter.members.Where(m=>m.role==HeroRole.Battle&&m.squad==squad.index).OrderBy(m=>m.slot))
                    {if(member.pawn?.Spawned==true&&!member.pawn.Position.Fogged(map))HeroVisuals.Charge(member.pawn,progress,role==0);role++;}
                }
                foreach(var member in encounter.members)
                    if(member.preparing!=null&&member.pawn?.Spawned==true&&!member.pawn.Position.Fogged(map))HeroVisuals.Charge(member.pawn,(now-member.prepareStarted)/120f,true);
            }
        }
    }
}
