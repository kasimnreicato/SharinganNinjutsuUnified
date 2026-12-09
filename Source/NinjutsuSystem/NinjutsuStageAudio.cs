using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.Sound;

namespace NinjutsuSystem
{
    // Unspecified phase fields inherit the previous release configuration.
    public sealed class NinjutsuAudioDef : Def
    {
        public string ability;
        public bool enabled;
        public SoundDef seal, charge, release, flight, sustain, impact, end, cancel, rise;
        public bool manual;
        public float riseAtProgress = .7f;
        public int impactIntervalTicks = 12;
        public int sustainTicks = 180;
        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string e in base.ConfigErrors()) yield return e;
            if (string.IsNullOrEmpty(ability)) yield return "ability is required";
            foreach (SoundDef s in new[] { charge, flight, sustain })
                if (s != null && !s.sustain) yield return s.defName + " must be a sustained SoundDef";
            foreach (SoundDef s in new[] { seal, release, impact, end, cancel, rise })
                if (s != null && s.sustain) yield return s.defName + " must be a one-shot SoundDef";
            if (sustainTicks < 1 || impactIntervalTicks < 1) yield return "audio durations must be positive";
        }
    }

    public static class NinjutsuStageAudio
    {
        internal static Action<string> Trace;
        internal static void Emit(string id,string phase) => Trace?.Invoke(id+"/"+phase);
        public static NinjutsuAudioDef Profile(string id) => string.IsNullOrEmpty(id) ? null :
            DefDatabase<NinjutsuAudioDef>.GetNamedSilentFail("StageAudio_" + id);
        public static bool Managed(string id) => Profile(id)?.enabled == true;
        public static bool Handles(string id,string phase) {
            var p=Profile(id);if(p?.enabled!=true)return false;
            switch(phase){case "charge":return p.charge!=null;case "seal":return p.seal!=null;case "release":return p.release!=null;case "impact":return p.impact!=null;case "end":return p.end!=null;default:return false;}
        }
        public static void Progress(Pawn pawn,float value)=>On(pawn)?.Progress(pawn,value);
        public static void Manual(Pawn pawn,string id) { if(!Managed(id))return;BeginCharge(pawn,id);Release(pawn,id); }
        public static bool LegacyRelease(Pawn pawn,string id) {if(!Handles(id,"release"))return false;Release(pawn,id);return true;}
        private static MapComponent_NinjutsuStageAudio On(Pawn p) => (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(p?.Map));
        public static void BeginCharge(Pawn p, string id) { if (Managed(id) || Profile(id)?.seal!=null) On(p)?.BeginCharge(p,id); }
        public static void EndCharge(Pawn p, bool interrupted) => On(p)?.EndCharge(p,interrupted);
        public static void RequestRelease(Pawn p, string id) { if (Managed(id) && id!="SC_FlyingRaijinBlink" && id!="NS_FlyingRaijinSecondStep" && id!="SC_BanshoTenin" && id!="SC_NingendoSoulExtract") On(p)?.Request(p,id); }
        public static void Release(Pawn p, string id) { if (Managed(id)) On(p)?.Release(p,id); }
        public static void CloneRelease(Pawn source,Pawn clone,string id)
        {if(Managed(id)&&clone?.Spawned==true&&clone.Map==source?.Map)On(source)?.Release(source,id,clone.Position);}
        public static void Impact(Pawn p, string id, IntVec3 cell, Map map)
        { if (Managed(id) && map != null) (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(map)).Impact(p,id,cell); }
        public static void Finish(Pawn p, string id) => On(p)?.Finish(p,id);
        public static void ProjectileFlight(Projectile p)
        {
            string id=BeastNinjutsuProjectile.Ability(p.def.defName);
            if (Managed(id) && p.Spawned) (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(p.Map)).Flight(p,id);
        }
        public static void ProjectileImpact(Projectile p)
        {
            string id=BeastNinjutsuProjectile.Ability(p.def.defName);
            if (!Managed(id) || !p.Spawned) return;
            var audio=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(p.Map));
            audio.StopOwner(p); if(id!="NS_Rasenshuriken")audio.Impact(p.Launcher as Pawn,id,p.Position);
            if(id!="NS_Rasenshuriken")audio.EndEffect(p,p.Launcher as Pawn,id,p.Position);
        }
    }

    public sealed class MapComponent_NinjutsuStageAudio : MapComponent
    {
        private sealed class Loop { internal Thing owner; internal string id,phase; internal Sustainer sound; internal int until; internal object token; }
        private sealed class Pending { internal Pawn pawn; internal string id; internal int tick; }
        private readonly List<Loop> loops=new List<Loop>();
        private readonly Dictionary<Pawn,string> charging=new Dictionary<Pawn,string>();
        private readonly HashSet<Pawn> risen=new HashSet<Pawn>();
        private readonly List<EndWatch> endings=new List<EndWatch>();
        private sealed class EndWatch { internal Pawn pawn;internal string id,status; }
        private static string Status(string id) { switch(id){
            case "SC_InsightMode":return "SC_InsightModeBuff";case "SC_InsightModeDual":return "SC_InsightModeDualBuff";
            case "SC_Izanagi":return "SC_IzanagiActive";case "SC_Susanoo":return "SC_SusanooActive";
            case "NS_Rasengan":return "NS_RasenganBuff";case "NS_OdamaRasengan":return "NS_OdamaRasenganBuff";
            case "NS_Transformation":return "NS_TransformationHediff";case "NS_SageMode":return "NS_SageModeActive";
            case "SC_KamuiIntangibility":return "SC_KamuiIntangible";case "NS_LightningChakraMode":return "NS_LightningChakraModeActive";default:return null;}}
        public void Progress(Pawn pawn,float progress){
            if(pawn==null||!charging.TryGetValue(pawn,out string id)||risen.Contains(pawn))return;
            var p=NinjutsuStageAudio.Profile(id);if(p?.rise==null||progress<p.riseAtProgress)return;
            risen.Add(pawn);Once(pawn,id,"rise",p.rise,pawn.Position);
        }
        private readonly Dictionary<Pawn,Pending> pending=new Dictionary<Pawn,Pending>();
        private readonly Dictionary<string,int> played=new Dictionary<string,int>();
        private readonly List<Pawn> nativeWarmups=new List<Pawn>();
        public MapComponent_NinjutsuStageAudio(Map map) : base(map) { }
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            foreach(var pawn in map.mapPawns.AllPawnsSpawned)
                TrackNativeWarmup(pawn, pawn.stances?.curStance);
        }
        internal static Verb_CastAbility NativeWarmup(Stance stance)
        {
            if(stance is Stance_Warmup warmup && warmup.verb is Verb_CastAbility verb &&
                NinjutsuStageAudio.Managed(verb.Ability?.def.defName))return verb;
            return null;
        }
        internal void TrackNativeWarmup(Pawn pawn,Stance stance)
        {
            if(NativeWarmup(stance)!=null && !nativeWarmups.Contains(pawn))
                nativeWarmups.Add(pawn);
        }
        internal int DebugLoopCount => loops.Count;
        internal int DebugPendingCount => pending.Count;
        private int Now => Find.TickManager.TicksGame;
        private void Once(Pawn pawn,string id,string phase,SoundDef sound,IntVec3 cell,int interval=1)
        {
            if(sound==null || !cell.InBounds(map))return;
            string key=(pawn?.thingIDNumber??0)+"/"+id+"/"+phase;
            if(played.TryGetValue(key,out int last) && Now-last<interval)return;
            played[key]=Now; NinjutsuStageAudio.Emit(id,phase); sound.PlayOneShot(new TargetInfo(cell,map));
        }
        private void Start(Thing owner,string id,string phase,SoundDef sound,int until=int.MaxValue)
        {
            if(sound==null || owner?.Spawned!=true || owner.Map!=map)return;
            if(loops.Any(x=>x.owner==owner&&x.id==id&&x.phase==phase&&x.sound?.def==sound)){return;}
            Stop(owner,phase);
            var s=sound.TrySpawnSustainer(SoundInfo.InMap(owner,MaintenanceType.PerTick));
            if(s!=null)NinjutsuStageAudio.Emit(id,phase+"-loop");
            if(s!=null) loops.Add(new Loop{owner=owner,id=id,phase=phase,sound=s,until=until});
        }
        private void Stop(Thing owner,string phase)
        { foreach(var l in loops.Where(x=>x.owner==owner && x.phase==phase).ToList()){l.sound?.End();loops.Remove(l);} }
        public void StopOwner(Thing owner)
        { foreach(var l in loops.Where(x=>x.owner==owner).ToList()){l.sound?.End();loops.Remove(l);} }
        public void BeginCharge(Pawn pawn,string id)
        {
            if(pawn?.Spawned!=true || pawn.Map!=map)return;
            if(charging.TryGetValue(pawn,out string old) && old==id)return;
            EndCharge(pawn,true);pending.Remove(pawn);risen.Remove(pawn);charging[pawn]=id; NinjutsuStageAudio.Emit(id,"charge-begin");
            Once(pawn,id,"seal",NinjutsuStageAudio.Profile(id)?.seal,pawn.Position);
            Start(pawn,id,"charge",NinjutsuStageAudio.Profile(id)?.charge);
        }
        public void EndCharge(Pawn pawn,bool interrupted)
        {
            if(pawn==null)return;
            Stop(pawn,"charge");
            if(charging.TryGetValue(pawn,out string id)){
                charging.Remove(pawn);risen.Remove(pawn);NinjutsuStageAudio.Emit(id,interrupted?"charge-cancel":"charge-complete");
                if(interrupted){pending.Remove(pawn);Once(pawn,id,"cancel",NinjutsuStageAudio.Profile(id)?.cancel,pawn.Position);}
            }
        }
        public void Request(Pawn p,string id) { if(p?.Spawned==true && (!charging.TryGetValue(p,out string active) || active!=id))pending[p]=new Pending{pawn=p,id=id,tick=Now+1}; }
        public void Release(Pawn pawn,string id,IntVec3? releaseCell=null)
        {
            if(pawn?.Spawned!=true || pawn.Map!=map)return;
            pending.Remove(pawn);EndCharge(pawn,false);
            var profile=NinjutsuStageAudio.Profile(id); if(profile?.enabled!=true)return;
            // Multiple comps and a deferred completion can reach the same event in one tick.
            string key=pawn.thingIDNumber+"/"+id+"/release";
            if(played.TryGetValue(key,out int tick) && tick==Now)return;
            played[key]=Now;NinjutsuStageAudio.Emit(id,"release");
            profile.release?.PlayOneShot(new TargetInfo(releaseCell??pawn.Position,map));
            string status=Status(id);
            if(status!=null && pawn.health?.hediffSet.hediffs.Any(h=>h.def.defName==status)==true && (profile.end!=null||profile.sustain!=null)){
                endings.RemoveAll(x=>x.pawn==pawn&&x.id==id);endings.Add(new EndWatch{pawn=pawn,id=id,status=status});
                Start(pawn,id,"sustain",profile.sustain);
            }else Start(pawn,id,"sustain",profile.sustain,Now+profile.sustainTicks);
        }
        public void EffectFlight(object token,Pawn caster,string id,IntVec3 cell)
        {
            var profile=NinjutsuStageAudio.Profile(id);if(profile?.enabled!=true || !cell.InBounds(map))return;
            var l=loops.FirstOrDefault(x=>x.token==token);
            if(l!=null){l.sound.info=SoundInfo.InMap(new TargetInfo(cell,map),MaintenanceType.PerTick);return;}
            if(profile.flight==null)return;
            var sound=profile.flight.TrySpawnSustainer(SoundInfo.InMap(new TargetInfo(cell,map),MaintenanceType.PerTick));
            if(sound!=null)loops.Add(new Loop{owner=caster,id=id,phase="flight",sound=sound,until=int.MaxValue,token=token});
        }
        public void EndEffect(object token,Pawn caster,string id,IntVec3 cell)
        {
            foreach(var l in loops.Where(x=>x.token==token).ToList()){l.sound?.End();loops.Remove(l);}
            if(NinjutsuStageAudio.Managed(id))Once(caster,id,"end",NinjutsuStageAudio.Profile(id)?.end,cell);
        }
        public void Flight(Projectile p,string id) => Start(p,id,"flight",NinjutsuStageAudio.Profile(id)?.flight);
        public void Impact(Pawn pawn,string id,IntVec3 cell)
        { var p=NinjutsuStageAudio.Profile(id); if(p?.enabled==true)Once(pawn,id,"impact",p.impact,cell,p.impactIntervalTicks); }
        public void Finish(Pawn pawn,string id)
        { if(pawn==null)return;endings.RemoveAll(x=>x.pawn==pawn&&x.id==id);
          foreach(var l in loops.Where(x=>x.owner==pawn&&x.id==id&&x.phase=="sustain").ToList()){l.sound?.End();loops.Remove(l);}
          Once(pawn,id,"end",NinjutsuStageAudio.Profile(id)?.end,pawn.Position); }
        public override void MapComponentTick()
        {
            for(int i=nativeWarmups.Count-1;i>=0;i--)
            {
                Pawn pawn=nativeWarmups[i];
                var verb=pawn.Spawned && pawn.Map==map ? NativeWarmup(pawn.stances?.curStance) : null;
                if(verb==null){nativeWarmups.RemoveAt(i);continue;}
                string id=verb.Ability.def.defName;
                if(!charging.ContainsKey(pawn))BeginCharge(pawn,id);
                Progress(pawn,verb.WarmupProgress);
            }
            if (endings.Count > 0)
                foreach(var e in endings.ToList())if(e.pawn?.Spawned!=true||e.pawn.Map!=map||e.pawn.Dead||e.pawn.Downed||e.pawn.health?.hediffSet.hediffs.Any(h=>h.def.defName==e.status)!=true){endings.Remove(e);Finish(e.pawn,e.id);}
            if (pending.Count > 0)
                foreach(var item in pending.Values.ToList()) if(Now>=item.tick){pending.Remove(item.pawn);Release(item.pawn,item.id);}
            if (loops.Count > 0) foreach(var l in loops.ToList()) {
                bool invalid=l.owner?.Spawned!=true || l.owner.Map!=map || l.owner is Pawn p && (p.Dead || p.Downed);
                bool expired=Now>=l.until;
                if(invalid || expired){l.sound?.End();loops.Remove(l);if(expired && l.owner is Pawn owner)Finish(owner,l.id);}
                else l.sound?.Maintain();
            }
            if (charging.Count > 0) foreach(var p in charging.Keys.ToList()) {
                string id=charging[p];
                bool active=p.Spawned && p.Map==map && !p.Dead && !p.Downed &&
                    (NinjutsuStageAudio.Profile(id)?.manual==true && JinchurikiHost.Record(p)?.reservoir.queuedBombs>0 || NinjutsuCastFeedback.CurrentAbility(p)==id || (p.stances?.curStance is Stance_Warmup w && w.verb is Verb_CastAbility v && v.Ability?.def.defName==id));
                if(!active)EndCharge(p,true);else if(p.stances?.curStance is Stance_Warmup warm && warm.verb is Verb_CastAbility cast)Progress(p,cast.WarmupProgress);
            }
            if(played.Count>0&&Now%600==0)foreach(var key in played.Where(k=>Now-k.Value>600).Select(k=>k.Key).ToList())played.Remove(key);
        }
    }
    [HarmonyPatch(typeof(Pawn_StanceTracker),nameof(Pawn_StanceTracker.SetStance))]
    internal static class StageAudioWarmupEntered
    {
        private static void Postfix(Pawn_StanceTracker __instance,Pawn ___pawn)
        {
            if(__instance.curStance is Stance_Warmup warmup && warmup.verb is Verb_CastAbility)
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(___pawn?.Map))?.TrackNativeWarmup(___pawn,warmup);
        }
    }
    [HarmonyPatch(typeof(MapPawns),nameof(MapPawns.RegisterPawn))]
    internal static class StageAudioWarmupArrived
    {
        private static void Postfix(Pawn p)
        {
            if(p.stances?.curStance is Stance_Warmup warmup && warmup.verb is Verb_CastAbility)
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(p.Map))?.TrackNativeWarmup(p,warmup);
        }
    }
    [HarmonyPatch]
    internal static class StageAudioProjectileImpact
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods() => typeof(BeastNinjutsuProjectile).Assembly.GetTypes()
            .Where(t=>typeof(BeastNinjutsuProjectile).IsAssignableFrom(t))
            .Select(t=>AccessTools.DeclaredMethod(t,"Impact",new[]{typeof(Thing),typeof(bool)})).Where(m=>m!=null);
        private static void Prefix(Projectile __instance) => NinjutsuStageAudio.ProjectileImpact(__instance);
    }
    [HarmonyPatch(typeof(FiveElementUtility),nameof(FiveElementUtility.Hit))]
    internal static class StageAudioElementHit
    {
        private static void Postfix(Thing target,Pawn caster,string ability,bool __result)
        { if(__result && target?.Spawned==true)NinjutsuStageAudio.Impact(caster,ability,target.Position,target.Map); }
    }
    [HarmonyPatch(typeof(CompAbilityEffect),nameof(CompAbilityEffect.Apply),new[]{typeof(LocalTargetInfo),typeof(LocalTargetInfo)})]
    internal static class StageAudioSuccessfulApply
    {
        // Existing implementations call base.Apply only after resource/target checks.
        private static void Postfix(CompAbilityEffect __instance) => NinjutsuStageAudio.RequestRelease(__instance.parent?.pawn,__instance.parent?.def.defName);
    }
}

