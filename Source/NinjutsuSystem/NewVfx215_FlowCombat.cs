using System;
using System.Collections.Generic;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    internal sealed partial class FlowCast
    {
        readonly Map combatMap;readonly NinjutsuCastSnapshot snapshot;
        readonly Dictionary<int,float> hotWorld=new Dictionary<int,float>();
        readonly Dictionary<Thing,float> touched=new Dictionary<Thing,float>();
        readonly FlowHeatDose groundDose=new FlowHeatDose();
        struct DamageBudget {internal float dealt,pending;internal int next;}
        readonly Dictionary<Thing,DamageBudget> budgets=new Dictionary<Thing,DamageBudget>();
        readonly List<Thing> cellThings=new List<Thing>();
        bool audioStarted,impactPlayed;
        internal int ignitions,damageCalls;internal float firstDamageAt=-1,firstIgnitionAt=-1;
        void HeatCell(int x,int z,float heat,bool wallOnly=false)
        {
            if(x<0||z<0||x>=mapWidth||z>=mapHeight||wallOnly&&!WorldBlocked(x,z))return;
            int key=z*mapWidth+x;if(!hotWorld.TryGetValue(key,out float old)||heat>old)hotWorld[key]=heat;
        }
        internal float HeatAt(IntVec3 cell)=>hotWorld.TryGetValue(cell.z*mapWidth+cell.x,out float value)?value:0;
        void ApplyContact(int now,float dt)
        {
            var g=scene.grid;hotWorld.Clear();touched.Clear();Vector3 hottest=origin;float peak=0;
            // Read only currently drawn nodes. No target-circle/range-cone
            // fallback: cold cells cannot acquire damage or ground fire.
            for(int i=0;i<g.n;i++)
            {
                if(g.solid[i]||i%g.w>=contactColumns)continue;float heat=FlowExposure.Contact(g.fuel[i],g.heat[i],colors[i].a);if(heat<=0)continue;
                Vector3 p=positions[i];int x=Mathf.FloorToInt(p.x),z=Mathf.FloorToInt(p.z);HeatCell(x,z,heat);
                // A real wall receives heat at its face, never at its centre
                // through another wall. This shell is at most half a grid cell.
                float reach=unit*.72f;
                HeatCell(Mathf.FloorToInt(p.x-reach),z,heat,true);HeatCell(Mathf.FloorToInt(p.x+reach),z,heat,true);
                HeatCell(x,Mathf.FloorToInt(p.z-reach),heat,true);HeatCell(x,Mathf.FloorToInt(p.z+reach),heat,true);
                if(heat>peak){peak=heat;hottest=p;}
            }
            if(peak>0)
            {
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(combatMap)).EffectFlight(this,caster,ability,hottest.ToIntVec3());audioStarted=true;
                if(!impactPlayed&&scene.impacts>0){NinjutsuStageAudio.Impact(caster,ability,hottest.ToIntVec3(),combatMap);impactPlayed=true;}
            }
            using(BeastNinjutsuBoost.Enter(caster,ability,snapshot))
            foreach(var pair in hotWorld)
            {
                IntVec3 cell=new IntVec3(pair.Key%mapWidth,0,pair.Key/mapWidth);float heat=pair.Value;
                if(!ElementalPressure.Touch(caster,ChakraNature.Fire,cell,combatMap,10))continue;
                // A compact fast fireball scorches in a short crossing; it no
                // longer sits at the aim point in an artificial impact burst.
                float ignitionDose=scene.kind==FireKind.Ball?0:.18f;
                if(!WorldBlocked(cell.x,cell.z)&&cell!=origin.ToIntVec3()&&groundDose.Add(pair.Key,heat,dt,ignitionDose))
                {
                    if(NinjutsuGroundFire.TryIgniteNative(cell,combatMap,caster,Mathf.Lerp(.35f,.9f,heat)))
                    {ignitions++;if(firstIgnitionAt<0)firstIgnitionAt=scene.time;}
                }
                cellThings.Clear();cellThings.AddRange(cell.GetThingList(combatMap));
                foreach(Thing thing in cellThings)
                {
                    if(thing==caster||thing.Destroyed||!thing.Spawned||thing is Fire||thing is Mote||thing is NinjutsuGroundFire||(!(thing is Pawn)&&!thing.def.useHitPoints))continue;
                    if(thing is Pawn pawn&&pawn.Dead)continue;
                    if(!touched.TryGetValue(thing,out float old)||old<heat)touched[thing]=heat;
                }
            }
            // A multi-cell wall/animal is counted once; each cast has a finite
            // per-object damage budget, independent of grid resolution.
            float cap=scene.kind==FireKind.Ball?32:scene.kind==FireKind.Phoenix?48:scene.kind==FireKind.Sea?72:scene.kind==FireKind.Destruction?91:scene.kind==FireKind.Dragon?72:79;
            using(BeastNinjutsuBoost.Enter(caster,ability,snapshot))
            using(NinjutsuWalls204.Enter(caster))using(NinjutsuWalls204.Direct())
            foreach(var pair in touched)
            {
                Thing thing=pair.Key;if(thing.Destroyed||!thing.Spawned)continue;
                budgets.TryGetValue(thing,out DamageBudget budget);
                budget.pending+=pair.Value*dt*cap/1.2f;
                if(now<budget.next||budget.pending<1||budget.dealt>=cap){budgets[thing]=budget;continue;}
                float amount=Math.Min(cap-budget.dealt,budget.pending);budget.pending=0;budget.dealt+=amount;budget.next=now+15;budgets[thing]=budget;
                if(thing is Pawn wet&&wet.health.hediffSet.hediffs.Exists(h=>h.def.defName=="NS_Wet"))amount*=.7f;
                FiveElementUtility.Hit(thing,caster,ability,ChakraNature.Fire,DamageDefOf.Flame,amount,.2f,scene.seed,false);
                damageCalls++;if(firstDamageAt<0)firstDamageAt=scene.time;
            }
        }
        void EndAudio()
        {
            if(!demo&&audioStarted)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(combatMap))?.EndEffect(this,caster,ability,origin.ToIntVec3());
        }
    }
}
