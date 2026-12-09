using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class RasenganImpact205
    {
        public static int Level(Pawn p)=>Mathf.Clamp((global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game))?.Charge(p,"NS_OdamaRasengan")?.level??NinjutsuCastLevel.Level(p,"NS_OdamaRasengan"),1,5);
        public static float Scale(int level)=>new[]{.65f,.82f,1f,1.2f,1.45f}[Mathf.Clamp(level,1,5)-1];
        public static float OrbSize(Pawn p)=>2.2f*Scale(Level(p));
        public static void Control(Pawn caster,Pawn victim,bool large)
        {
            if(victim?.Spawned!=true||victim.Dead||victim.Map!=caster.Map||ShadowCloneNinjutsuSafety.Protects(caster,victim))return;
            foreach(var weapon in victim.equipment?.AllEquipmentListForReading.ToList()??new List<ThingWithComps>())
                if(!weapon.def.destroyOnDrop)victim.equipment.TryDropEquipment(weapon,out _,victim.Position,true);
            victim.stances?.stunner?.StunFor(large?135:90,caster,false);
        }
        public static void Repel(Pawn caster,IntVec3 center,Vector3 forward,float radius,float reach,IEnumerable<Thing> things)
        {
            var fx=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RasenganRepulsion205>(caster.Map));
            foreach(var thing in things.Distinct())
            {
                if(thing==null||thing.Destroyed||!thing.Spawned||thing==caster||ShadowCloneNinjutsuSafety.Protects(caster,thing)||
                    (!(thing is Pawn)&&!(thing is Corpse)&&thing.def.category!=ThingCategory.Item))continue;
                if(OdamaRasenganImpact.Factor((thing.Position-center).ToVector3(),(thing.Position-caster.Position).ToVector3(),forward,radius,reach)<=0)continue;
                var direction=(thing.Position-center).ToVector3();direction.y=0;
                if(direction.sqrMagnitude<.01f)direction=forward;
                fx.Push(thing,center,direction.normalized,2+Level(caster));
            }
        }
    }
    public sealed class RasenganPush205 : IExposable
    {
        public Thing thing;public IntVec3 start,origin;public Vector3 direction;public int distance,step,next;
        public void ExposeData()
        {
            Scribe_References.Look(ref thing,"thing");Scribe_Values.Look(ref start,"start");Scribe_Values.Look(ref origin,"origin");
            Scribe_Values.Look(ref direction,"direction");Scribe_Values.Look(ref distance,"distance");Scribe_Values.Look(ref step,"step");Scribe_Values.Look(ref next,"next");
        }
    }
    public sealed class MapComponent_RasenganRepulsion205 : MapComponent
    {
        public List<RasenganPush205> pushes=new List<RasenganPush205>();
        public MapComponent_RasenganRepulsion205(Map map):base(map){}
        public void Push(Thing thing,IntVec3 origin,Vector3 direction,int distance)
        {
            pushes.RemoveAll(p=>p.thing==thing);
            pushes.Add(new RasenganPush205{thing=thing,origin=origin,start=thing.Position,direction=direction,distance=distance,next=GenTicks.TicksGame+1});
        }
        public override void MapComponentTick()
        {
            foreach(var push in pushes.OrderByDescending(p=>p.thing?.Position.DistanceToSquared(p.origin)??0).ToList())
            {
                var thing=push.thing;
                if(thing is Pawn dead&&dead.Dead&&dead.Corpse?.Spawned==true){thing=push.thing=dead.Corpse;}
                if(thing?.Spawned!=true||thing.Map!=map||thing.Destroyed||push.step>=push.distance){pushes.Remove(push);continue;}
                if(GenTicks.TicksGame<push.next)continue;push.next=GenTicks.TicksGame+2;push.step++;
                var cell=push.start+new IntVec3(Mathf.RoundToInt(push.direction.x*push.step),0,Mathf.RoundToInt(push.direction.z*push.step));
                if(cell==thing.Position)continue;
                if(!cell.InBounds(map)||!cell.Walkable(map)||NinjutsuWalls204.Blocks(cell.GetEdifice(map))||
                    thing is Pawn&&cell.GetFirstPawn(map)!=null||thing.def.category==ThingCategory.Item&&cell.GetItemCount(map)>0)
                {pushes.Remove(push);continue;}
                IntVec3 before=thing.Position;
                if(thing is Pawn pawn)NinjaKnockbackMovement.Move(pawn,cell);else thing.Position=cell;
                if(thing.Position==before)pushes.Remove(push);
            }
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref pushes,"rasenganRepulsion205",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){pushes??=new List<RasenganPush205>();pushes.RemoveAll(p=>p?.thing==null);}
        }
    }
}
