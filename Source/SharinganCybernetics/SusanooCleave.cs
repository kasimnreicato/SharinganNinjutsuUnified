using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace SharinganCybernetics
{
    internal static class SusanooCleave
    {
        internal static readonly float[] Ranges={4f,6f,8f,10f,14f,20f};
        internal static readonly float[] Damage={87.5f,162.5f,275,450,700,1050};
        internal static readonly float[] BuildingFactors={2,3,4,5,6,8};
        internal static readonly int[] PushDistances={1,1,2,2,3,4};
        internal const float HalfAngle=30f; // Compatibility for older consumers.
        internal static readonly float[] HalfAngles={18,23,28,33,38,42};
        internal static readonly float[] BlastRadii={0,0,0,0,3.6f,4.5f};
        internal const int WaveSteps=19,WaveInterval=3,ArcSegments=32,AshCellCap=24;
        internal static int BlastLayers(int form)=>form==5?5:form==4?4:0;
        internal static int BlastInterval(int form)=>form==5?12:3;
        internal static float BurstRadius(int form)=>form==5?1.55f:1.2f;
        internal static Vector3 Lane(Vector3 direction,int lane)=>Quaternion.AngleAxis((lane-1)*24f,Vector3.up)*direction;
        internal static bool InSector(Vector3 offset,Vector3 forward,float range,int form)
        {
            offset.y=forward.y=0;
            return offset.sqrMagnitude<=range*range+.001f&&offset.sqrMagnitude>.001f&&
                Vector3.Dot(offset.normalized,forward.normalized)>=Mathf.Cos(HalfAngles[form]*Mathf.Deg2Rad)-.0001f;
        }
        internal static float LaneLimit(Map map,IntVec3 origin,Vector3 direction,float maximum)
        {
            for(float d=.5f;d<maximum;d+=.5f)
            {
                IntVec3 cell=(origin.ToVector3Shifted()+direction*d).ToIntVec3();
                if(!cell.InBounds(map))return Mathf.Max(0,d-.5f);
                if(!cell.CanBeSeenOverFast(map))return d;
            }
            return maximum;
        }
        internal const int ImpactDelay=12;
        private static readonly AccessTools.StructFieldRef<DamageInfo,float> ArmorPenetration=AccessTools.StructFieldRefAccess<DamageInfo,float>("armorPenetrationInt");
        internal static int Form(Pawn pawn)=>SusanooForms.Active(pawn)?.Form??-1;
        internal static bool Empowered(Pawn pawn)=>pawn?.Spawned==true&&!pawn.Dead&&!pawn.Downed&&
            pawn.MentalStateDef!=MentalStateDefOf.SocialFighting&&Form(pawn)>=0;
        internal static bool OpenLine(Map map,IntVec3 from,IntVec3 to)
        {
            if(map==null||!from.InBounds(map)||!to.InBounds(map))return false;
            // Check intermediate cells only: the destination may itself be the wall being struck.
            foreach(IntVec3 cell in GenSight.PointsOnLineOfSight(from,to))
                if(cell!=from&&cell!=to&&!cell.CanBeSeenOverFast(map))return false;
            return true;
        }
        internal static bool CanStrike(Pawn pawn,IntVec3 root,Thing target)
        {
            if(!Empowered(pawn)||target==null||target==pawn||!target.Spawned||target.Map!=pawn.Map||target.Destroyed)return false;
            if(target is Pawn p&&p.IsPsychologicallyInvisible())return false;
            IntVec3 cell=target.OccupiedRect().ClosestCellTo(root);
            return root.DistanceToSquared(cell)<=Ranges[Form(pawn)]*Ranges[Form(pawn)]+.001f&&OpenLine(pawn.Map,root,cell);
        }
        internal static float Amount(int form,float original,bool building)
        {
            float multiplier=SharinganModEntry.Settings?.susanooDamageMultiplier??1f;
            float value=Mathf.Max(original,Damage[form]*multiplier);
            return building?value*BuildingFactors[form]:value;
        }
        internal static DamageInfo Boost(DamageInfo info,int form,bool building)
        {
            info.SetAmount(Amount(form,info.Amount,building));
            ArmorPenetration(ref info)=Mathf.Max(info.ArmorPenetrationInt,.6f+form*.38f);
            return info;
        }
        internal static bool Secondary(Pawn caster,Thing target)
        {
            if(target==null||target==caster||target.Destroyed||ShadowCloneNinjutsuSafety.Protects(caster,target))return false;
            if(target is Pawn)return target.HostileTo(caster);
            return target is Building&&target.def.useHitPoints&&(target.Faction==null||target.HostileTo(caster));
        }
        internal static List<Thing> Targets(Pawn caster,Thing primary,IntVec3 origin,Vector3 direction,int form)=>
            TargetsOnMap(caster,primary,origin,direction,form,caster.Map);
        internal static List<Thing> TargetsOnMap(Pawn caster,Thing primary,IntVec3 origin,Vector3 direction,int form,Map map)
        {
            var seen=new HashSet<Thing>();var result=new List<Thing>();float range=Ranges[form];
            foreach(IntVec3 cell in GenRadial.RadialCellsAround(origin,range,true))
            {
                if(!cell.InBounds(map)||!InSector((cell-origin).ToVector3(),direction,range,form))continue;
                foreach(Thing t in cell.GetThingList(map))
                    if(seen.Add(t)&&t!=primary&&Secondary(caster,t)&&OpenLine(map,origin,cell))result.Add(t);
            }
            return result;
        }
        internal sealed class Strike : IExposable
        {
            internal Pawn caster;internal Thing primary;internal Map map;
            internal IntVec3 origin;internal Vector3 direction;internal int form,dueTick;
            internal BattleLogEntry_MeleeCombat log;
            internal Verb_MeleeAttack combatVerb;
            internal bool hit,primaryDeferred,primaryApplied;internal float damageScale=1f;
            internal List<SusanooDeferredMelee.Packet> packets=new List<SusanooDeferredMelee.Packet>();
            internal int step,blastStep,impactTick=-1;
            // New attacks use the faster cadence; saves without these tags retain 131/132 timing.
            internal int waveTickInterval=WaveInterval,windupTicks=ImpactDelay;
            internal IntVec3 impact;
            internal List<float> laneLimits=new List<float>();
            internal List<Thing> struck=new List<Thing>(),blasted=new List<Thing>();
            internal List<IntVec3> ashCells=new List<IntVec3>();
            public Strike(){}
            public void ExposeData()
            {
                Scribe_References.Look(ref caster,"caster");
                Scribe_References.Look(ref primary,"primary");Scribe_References.Look(ref log,"meleeLog");
                Scribe_References.Look(ref combatVerb,"meleeVerb");
                Scribe_Values.Look(ref origin,"origin");
                Scribe_Values.Look(ref direction,"direction");
                Scribe_Values.Look(ref form,"form");
                Scribe_Values.Look(ref dueTick,"dueTick");
                Scribe_Values.Look(ref hit,"hit");
                Scribe_Values.Look(ref primaryDeferred,"primaryDeferred");Scribe_Values.Look(ref primaryApplied,"primaryApplied");
                Scribe_Collections.Look(ref packets,"primaryPackets",LookMode.Deep);
                Scribe_Values.Look(ref damageScale,"damageScale",1f);
                Scribe_Values.Look(ref step,"waveStep");
                Scribe_Values.Look(ref blastStep,"blastStep");
                Scribe_Values.Look(ref impactTick,"impactTick",-1);
                Scribe_Values.Look(ref waveTickInterval,"waveTickInterval",6);
                Scribe_Values.Look(ref windupTicks,"windupTicks",20);
                if(Scribe.mode==LoadSaveMode.PostLoadInit)
                {
                    if(waveTickInterval!=3&&waveTickInterval!=6)waveTickInterval=6;
                    if(windupTicks!=12&&windupTicks!=20)windupTicks=20;
                }
                Scribe_Values.Look(ref impact,"impact",IntVec3.Invalid);
                Scribe_Collections.Look(ref laneLimits,"laneLimits",LookMode.Value);
                Scribe_Collections.Look(ref struck,"struck",LookMode.Reference);
                Scribe_Collections.Look(ref blasted,"blasted",LookMode.Reference);
                Scribe_Collections.Look(ref ashCells,"ashCells",LookMode.Value);
            }
        }
        internal static Strike Capture(Verb_MeleeAttack verb)
        {
            Pawn pawn=verb?.CasterPawn;Thing target=verb?.CurrentTarget.Thing;
            if(!SusanooMeleeCompatibility.Supported(verb)||!Empowered(pawn)||pawn.stances.FullBodyBusy||!CanStrike(pawn,pawn.Position,target))return null;
            Vector3 direction=(target.OccupiedRect().ClosestCellTo(pawn.Position)-pawn.Position).ToVector3();
            if(direction.sqrMagnitude<.01f)direction=pawn.Rotation.FacingCell.ToVector3();
            int form=Form(pawn);
            var strike=new Strike{caster=pawn,primary=target,combatVerb=verb,map=pawn.Map,origin=pawn.Position,direction=direction.normalized,form=form,
                impact=target.OccupiedRect().ClosestCellTo(pawn.Position),damageScale=SharinganModEntry.Settings?.susanooDamageMultiplier??1f};
            if(form>=4)EnsureArcLimits(strike);
            return strike;
        }
        internal static void Finish(Strike strike,bool hit)
        {
            if(strike==null||strike.caster?.Spawned!=true||strike.caster.Map!=strike.map||!Empowered(strike.caster))return;
            strike.hit=hit;strike.dueTick=strike.impactTick=Find.TickManager.TicksGame+Windup(strike);
            var visuals=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SusanooCleave>(strike.map));
            visuals.Swing(strike.caster,strike.form,strike.direction);
            if(strike.form>=4)visuals.Energy(strike);
            visuals.Queue(strike);
        }
        internal static void Resolve(Strike strike)
        {
            // An emitted wave is an independent attack. Changing target, dismissing the shell or moving away cannot erase it.
            if(strike?.caster==null||strike.map==null)return;
            if(strike.form==5){Wave(strike);return;}
            if(strike.step==1){BlastRing(strike);if(strike.blastStep<BlastLayers(strike.form)){strike.dueTick+=BlastStepInterval(strike);(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SusanooCleave>(strike.map)).Queue(strike);}return;}
            Dust(strike);
            if(!strike.hit)return;
            if(strike.form>=4)RefreshArcLimits(strike);
            if(strike.primaryDeferred&&!strike.primaryApplied&&PrimaryReachable(strike))
            {strike.struck.Add(strike.primary);SusanooDeferredMelee.Hit(strike,strike.primary);Push(strike,strike.primary);}
            for(int ring=1;ring<=3;ring++)LeaveAsh(strike,AshSamples(strike,Ranges[strike.form]*ring/3f,3));
            // Snapshot once before applying damage/knockback; multi-cell targets are deduplicated.
            var victims=TargetsOnMap(strike.caster,strike.primary,strike.origin,strike.direction,strike.form,strike.map);
            foreach(Thing victim in victims)
            {
                if(victim.Destroyed)continue;
                Hit(strike,victim,DamageDefOf.Cut,.65f);Push(strike,victim);
            }
            if(!strike.primaryDeferred)Push(strike,strike.primary);
            if(BlastRadii[strike.form]>0)
            {strike.step=1;strike.dueTick+=BlastDelay(strike);(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SusanooCleave>(strike.map)).Queue(strike);}
        }
        private static void Hit(Strike strike,Thing victim,DamageDef damage,float factor)
        {
            float amount=Damage[strike.form]*factor*strike.damageScale;
            if(victim is Building)amount*=BuildingFactors[strike.form];
            ShadowCloneNinjutsuSafety.Hit(victim,new DamageInfo(damage,amount,.6f+strike.form*.38f,-1,strike.caster));
        }
        internal static Vector3 ArcDirection(Vector3 forward,float fraction,int form)=>
            Quaternion.AngleAxis(Mathf.Lerp(-HalfAngles[form],HalfAngles[form],fraction),Vector3.up)*forward;
        internal static void EnsureArcLimits(Strike strike)
        {if(strike.laneLimits?.Count!=ArcSegments+1)RefreshArcLimits(strike);}
        internal static void RefreshArcLimits(Strike strike)
        {
            strike.laneLimits=strike.laneLimits??new List<float>();strike.laneLimits.Clear();
            for(int i=0;i<=ArcSegments;i++)strike.laneLimits.Add(LaneLimit(strike.map,strike.origin,
                ArcDirection(strike.direction,i/(float)ArcSegments,strike.form),Ranges[strike.form]));
        }
        internal static float CachedLimit(Strike strike,Vector3 offset)
        {
            if(strike.form<4)return Ranges[strike.form];
            EnsureArcLimits(strike);
            Vector3 side=Vector3.Cross(Vector3.up,strike.direction);
            float angle=Mathf.Atan2(Vector3.Dot(offset,side),Vector3.Dot(offset,strike.direction))*Mathf.Rad2Deg;
            float sample=Mathf.Clamp((angle/HalfAngles[strike.form]+1)*.5f*ArcSegments,0,ArcSegments);
            int lo=Mathf.FloorToInt(sample),hi=Mathf.Min(ArcSegments,lo+1);
            return Mathf.Min(strike.laneLimits[lo],strike.laneLimits[hi]);
        }
        internal static bool InWave(Vector3 offset,Vector3 direction,float from,float to,float limit)
        {
            offset.y=direction.y=0;float distance=offset.magnitude;
            return InSector(offset,direction,Ranges[5],5)&&distance>=Mathf.Max(0,from-.6f)&&
                distance<=Mathf.Min(to,limit)+.6f;
        }
        internal static IEnumerable<IntVec3> AshSamples(Strike strike,float radius,int count)
        {
            for(int i=0;i<count;i++)yield return (strike.origin.ToVector3Shifted()+
                ArcDirection(strike.direction,count==1?.5f:.1f+.8f*i/(count-1),strike.form)*radius).ToIntVec3();
        }
        internal static void LeaveAsh(Strike strike,IEnumerable<IntVec3> cells)
        {
            strike.ashCells=strike.ashCells??new List<IntVec3>();
            foreach(IntVec3 cell in cells)
            {
                if(strike.ashCells.Count>=AshCellCap)return;
                Vector3 offset=(cell-strike.origin).ToVector3();
                if(!cell.InBounds(strike.map)||!InSector(offset,strike.direction,Ranges[strike.form],strike.form)||
                    offset.magnitude>CachedLimit(strike,offset)+.6f||!OpenLine(strike.map,strike.origin,cell)||strike.ashCells.Contains(cell))continue;
                // Count attempts too: existing ash, water and blocked filth placement cannot create unbounded work.
                strike.ashCells.Add(cell);SusanooScorch.Leave(cell,strike.map);
            }
        }
        internal static bool PrimaryReachable(Strike strike)
        {
            Thing target=strike.primary;
            if(target?.Spawned!=true||target.Destroyed||target.Map!=strike.map||ShadowCloneNinjutsuSafety.Protects(strike.caster,target))return false;
            IntVec3 cell=target.OccupiedRect().ClosestCellTo(strike.origin);Vector3 offset=(cell-strike.origin).ToVector3();
            return InSector(offset,strike.direction,Ranges[strike.form],strike.form)&&OpenLine(strike.map,strike.origin,cell);
        }
        internal static int TickInterval(Strike strike)=>strike.waveTickInterval==3?3:6;
        internal static int Windup(Strike strike)=>strike.windupTicks==12?12:20;
        internal static int BlastDelay(Strike strike)=>TickInterval(strike)*(strike.form==5?10:4)/3;
        internal static int BlastStepInterval(Strike strike)=>TickInterval(strike)*(strike.form==5?4:1);
        internal static int WaveTick(Strike strike,int step)=>strike.impactTick+step*TickInterval(strike);
        internal static int BlastTick(Strike strike,int ring)=>strike.impactTick+BlastDelay(strike)+ring*BlastStepInterval(strike);
        private static void Wave(Strike strike)
        {
            if(!strike.hit)return;
            RefreshArcLimits(strike);strike.struck=strike.struck??new List<Thing>();
            if(strike.impactTick<0)strike.impactTick=strike.dueTick-strike.step*TickInterval(strike);
            if(strike.step<WaveSteps&&strike.dueTick>=WaveTick(strike,strike.step))
            {
                float from=strike.step==0?0:1+strike.step,to=2+strike.step;
                var seen=new HashSet<Thing>();var victims=new List<Thing>();
                foreach(IntVec3 cell in GenRadial.RadialCellsAround(strike.origin,to+.6f,true))
                {
                    Vector3 offset=(cell-strike.origin).ToVector3();
                    if(!cell.InBounds(strike.map)||!InWave(offset,strike.direction,from,to,CachedLimit(strike,offset))||
                        !OpenLine(strike.map,strike.origin,cell))continue;
                    foreach(Thing t in cell.GetThingList(strike.map))
                        if(!strike.struck.Contains(t)&&seen.Add(t)&&((t==strike.primary&&strike.primaryDeferred&&!strike.primaryApplied&&PrimaryReachable(strike))||
                            t!=strike.primary&&Secondary(strike.caster,t)))victims.Add(t);
                }
                foreach(Thing target in victims)
                {
                    strike.struck.Add(target);if(target.Destroyed)continue;
                    if(target==strike.primary)SusanooDeferredMelee.Hit(strike,target);else Hit(strike,target,DamageDefOf.Cut,.85f);
                    Push(strike,target);
                }
                if(strike.step%3==0||strike.step==WaveSteps-1)LeaveAsh(strike,AshSamples(strike,to,3));
                strike.step++;
            }
            if(strike.blastStep<BlastLayers(5)&&strike.dueTick>=BlastTick(strike,strike.blastStep))BlastRing(strike);
            int nextWave=strike.step<WaveSteps?WaveTick(strike,strike.step):int.MaxValue;
            int nextBlast=strike.blastStep<BlastLayers(5)?BlastTick(strike,strike.blastStep):int.MaxValue;
            int next=Math.Min(nextWave,nextBlast);
            if(next!=int.MaxValue){strike.dueTick=next;(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SusanooCleave>(strike.map)).Queue(strike);}
        }
        internal static List<IntVec3> BlastCenters(Strike strike,int ring)
        {
            var positions=new List<IntVec3>();int count=3+2*ring;
            float radius=Ranges[strike.form]*(ring+1)/BlastLayers(strike.form);
            for(int i=0;i<count;i++)
            {
                Vector3 direction=ArcDirection(strike.direction,.05f+.90f*i/(count-1),strike.form);
                IntVec3 cell=(strike.origin.ToVector3Shifted()+direction*radius).ToIntVec3();
                Vector3 offset=(cell-strike.origin).ToVector3();
                if(cell.InBounds(strike.map)&&InSector(offset,strike.direction,Ranges[strike.form],strike.form)&&
                    offset.magnitude<=CachedLimit(strike,offset)+.6f&&OpenLine(strike.map,strike.origin,cell)&&!positions.Contains(cell))positions.Add(cell);
            }
            return positions;
        }
        internal static List<Thing> BurstTargets(Strike strike,float from,float to)
        {
            var seen=new HashSet<Thing>();var result=new List<Thing>();
            // Damage follows the entire expanding sector band. The small blast points are presentation only,
            // so grid rounding and gaps between their circles cannot leave holes or multiply damage.
            foreach(IntVec3 cell in GenRadial.RadialCellsAround(strike.origin,to+.6f,true))
            {
                Vector3 offset=(cell-strike.origin).ToVector3();
                if(!cell.InBounds(strike.map)||!InSector(offset,strike.direction,Ranges[strike.form],strike.form)||
                    offset.magnitude<Mathf.Max(0,from-.6f)||offset.magnitude>to+.6f||
                    offset.magnitude>CachedLimit(strike,offset)+.6f||!OpenLine(strike.map,strike.origin,cell))continue;
                foreach(Thing t in cell.GetThingList(strike.map))
                    if(seen.Add(t)&&(Secondary(strike.caster,t)||t==strike.primary&&t!=strike.caster&&
                        !t.Destroyed&&!ShadowCloneNinjutsuSafety.Protects(strike.caster,t)))result.Add(t);
            }
            return result;
        }
        private static void BlastRing(Strike strike)
        {
            int layers=BlastLayers(strike.form),ring=strike.blastStep;
            if(!strike.hit||ring>=layers)return;
            RefreshArcLimits(strike);var positions=BlastCenters(strike,ring);
            strike.blasted=strike.blasted??new List<Thing>();
            float from=Ranges[strike.form]*ring/layers,to=Ranges[strike.form]*(ring+1)/layers;
            foreach(Thing target in BurstTargets(strike,from,to))
            {
                if(target.Destroyed||strike.blasted.Contains(target))continue;
                // One explosion hit per target across every point and ring in this entire swing.
                strike.blasted.Add(target);Hit(strike,target,DamageDefOf.Bomb,strike.form==5?.70f:.45f);
                if(target is Pawn p&&p.Spawned&&p.Map==strike.map&&!p.Dead&&p.HostileTo(strike.caster))
                    FiveElementUtility.Push(p,strike.origin,PushDistances[strike.form],strike.caster);
            }
            var palette=SusanooPalette.ForPawn(strike.caster);
            var visuals=global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SusanooCleave>(strike.map);
            foreach(IntVec3 cell in positions)visuals.Explosion(cell,BurstRadius(strike.form),palette);
            LeaveAsh(strike,AshSamples(strike,to,strike.form==5?1:3));strike.blastStep++;
        }
        private static void Push(Strike strike,Thing target)
        {
            if(target is Pawn p&&p.Spawned&&p.Map==strike.map&&!p.Dead&&InSector((p.Position-strike.origin).ToVector3(),strike.direction,Ranges[strike.form],strike.form)&&p.HostileTo(strike.caster)&&!ShadowCloneNinjutsuSafety.Protects(strike.caster,p))
                FiveElementUtility.Push(p,strike.origin,PushDistances[strike.form],strike.caster);
        }
        private static void Dust(Strike strike)
        {
            float heading=Mathf.Atan2(strike.direction.x,strike.direction.z)*Mathf.Rad2Deg,range=Ranges[strike.form];
            // Bounded burst per attack; never an every-tick particle emitter.
            for(int i=0;i<12;i++)
            {
                float angle=heading-HalfAngles[strike.form]+2*HalfAngles[strike.form]*i/11f;
                float radius=range*(i%2==0?.72f:1);
                Vector3 position=strike.origin.ToVector3Shifted()+Vector3Utility.HorizontalVectorFromAngle(angle)*radius;
                if(position.ToIntVec3().InBounds(strike.map)&&OpenLine(strike.map,strike.origin,position.ToIntVec3()))
                    FleckMaker.ThrowDustPuffThick(position,strike.map,.55f+strike.form*.12f,new Color(.57f,.48f,.38f,.65f));
            }
        }
    }

    [HarmonyPatch(typeof(Verb),"CanHitTargetFrom")]
    internal static class SusanooMeleeReachPatch
    {
        private static void Postfix(Verb __instance,IntVec3 root,LocalTargetInfo targ,ref bool __result)
        {
            if(!__result&&SusanooMeleeCompatibility.Supported(__instance)&&SusanooCleave.Empowered(__instance.CasterPawn))
                __result=SusanooCleave.CanStrike(__instance.CasterPawn,root,targ.Thing);
        }
    }
    [HarmonyPatch(typeof(Toils_Combat),"FollowAndMeleeAttack",new Type[]{typeof(TargetIndex),typeof(TargetIndex),typeof(Action)})]
    internal static class SusanooMeleeApproachPatch
    {
        private static void Postfix(TargetIndex targetInd,Action hitAction,Toil __result)
        {
#if RIMWORLD_1_7
            Action<int> original=__result.tickIntervalAction;
            __result.tickIntervalAction=delta=>{if(!TryStrike(__result,targetInd,hitAction))original?.Invoke(delta);};
#else
            Action original=__result.tickAction;
            __result.tickAction=()=>{if(!TryStrike(__result,targetInd,hitAction))original?.Invoke();};
#endif
        }
        internal static bool TryStrike(Toil toil,TargetIndex index,Action hitAction)
        {
            Pawn pawn=toil.actor;Thing target=pawn?.CurJob?.GetTarget(index).Thing;
            if(!SusanooCleave.CanStrike(pawn,pawn?.Position??IntVec3.Invalid,target))return false;
            if(target is Pawn p&&p.Downed&&!pawn.CurJob.killIncappedTarget)
            {pawn.jobs.curDriver.ReadyForNextToil();return true;}
            pawn.pather.StopDead();hitAction();return true;
        }
    }
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage),"DamageInfosToApply")]
    internal static class SusanooMeleePowerPatch
    {
        private static void Postfix(Verb_MeleeAttackDamage __instance,LocalTargetInfo target,ref IEnumerable<DamageInfo> __result)
        {
            int form=SusanooCleave.Form(__instance.CasterPawn);
            if(form>=0&&__instance.CasterPawn.MentalStateDef!=MentalStateDefOf.SocialFighting)
            {
                if(SusanooDeferredMelee.Capture(__instance,__result,form,target.Thing is Building))__result=Enumerable.Empty<DamageInfo>();
                else __result=BoostFirst(__result,form,target.Thing is Building);
            }
        }
        internal static IEnumerable<DamageInfo> BoostFirst(IEnumerable<DamageInfo> source,int form,bool building)
        {
            bool first=true;
            foreach(DamageInfo info in source)
            {yield return first?SusanooCleave.Boost(info,form,building):info;first=false;}
        }
    }
    [HarmonyPatch]
    internal static class SusanooMeleeSwingPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()=>SusanooMeleeCompatibility.Methods(typeof(Verb_MeleeAttack),"TryCastShot",Type.EmptyTypes);
        private static bool Prefix(Verb_MeleeAttack __instance,ref bool __result,out SusanooDeferredMelee.Scope __state)
        {
            __state=null;
            // CE continues into DrawPos/damage even after an invalid/out-of-range target warning.
            // A target removed during a queued burst must not be dereferenced by the extended attack.
            Pawn pawn=__instance.CasterPawn;
            if(SusanooMeleeCompatibility.IsCE(__instance)&&SusanooCleave.Empowered(pawn)&&
                !SusanooCleave.CanStrike(pawn,pawn.Position,__instance.CurrentTarget.Thing))
            {__result=false;return false;}
            __state=new SusanooDeferredMelee.Scope(__instance);return true;
        }
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(bool __result,SusanooDeferredMelee.Scope __state)=>SusanooCleave.Finish(__state?.strike,__result);
        private static void Finalizer(SusanooDeferredMelee.Scope __state)=>__state?.Dispose();
    }
}
