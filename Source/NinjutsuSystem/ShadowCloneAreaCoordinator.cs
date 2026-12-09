using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using UnityEngine;

namespace NinjutsuSystem
{
    public static class ShadowCloneAreaCoordinator
    {
        private static readonly HashSet<string> Area = new HashSet<string>
        {
            "NS_GreatFireball", "NS_PhoenixFire", "NS_WindBreakthrough", "NS_GreatVacuumBullet", "NS_SlashingDance",
            "NS_EarthBullet", "NS_EarthFlowSurge", "NS_WaterWildWave", "NS_GreatFireAnnihilation",
            "NS_FireDragonFlame", "NS_GreatFireDestruction", "NS_GreatWaterfall", "NS_EarthBoulder",
            "NS_FourPillarBind", "NS_Kirin", "NS_FalseDarkness"
        };
        public static bool IsArea(string id) => id != null && Area.Contains(id);
        private static bool Active(Map map, Pawn pawn)
        {
            if (pawn == null) return false;
            if (pawn.Spawned && pawn.Map == map)
            {
                if (pawn.jobs?.AllJobs().Any(j => IsArea(j.ability?.def?.defName)) == true) return true;
                if (IsArea(NinjutsuCastFeedback.CurrentAbility(pawn))) return true;
            }
            return (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FireWindArts>(map)).AreaActive(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(map)).AreaActive(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(map)).AreaActive(pawn) ||
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(map)).AreaActive(pawn) ||
                map.listerThings.AllThings.OfType<Projectile>().Any(p => p.Launcher == pawn &&
                    (p.def.defName == "NS_GreatFireballProjectile" || p.def.defName == "NS_PhoenixFireProjectile" || p.def.defName == "NS_EarthBulletProjectile"));
        }
        public static bool CanUseArea(Pawn clone)
        {
            Pawn source = CloneTacticsPolicy.Source(clone);
            if (source == null || clone.Map == null) return true;
            Map map = clone.Map;
            Pawn previous = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneAreaCoordinator>(map)).Previous(source);
            if((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_CloneTeamBattle>(map)).Busy(source))return false;
            if (Active(map, previous)) return false;
            List<Pawn> squad = map.mapPawns.AllPawnsSpawned.Where(p => CloneTacticsPolicy.Source(p) == source).ToList();
            if (squad.Any(p => Active(map, p))) return false;
            var next=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneAreaCoordinator>(map)).NextReady(source,squad);
            if(next==null)return false;
            var plan=CloneTacticsPolicy.Plan(clone);bool grouped=plan.cooperative||plan.tactic==CloneBattleTactic.Teams;
            return AllowsTurn(grouped,clone.thingIDNumber,next.thingIDNumber,
                grouped?CloneTeamPolicy.Team(clone).Select(p=>p.thingIDNumber).ToArray():new int[0]);
        }
        public static bool AllowsTurn(bool grouped,int caster,int selected,int[] team)=>caster==selected||grouped&&team.Contains(selected);
        public static int[] Rotation(int[] ids,int previous)
        { return ids.Distinct().OrderBy(id=>id>previous?0:1).ThenBy(id=>id).ToArray(); }
        internal static bool ReadyForArea(Pawn pawn)
        {
            if(!AutomaticCombatStrategy.ReadyForDecision(pawn)||(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_CloneTeamBattle>(pawn.Map)).Waiting(pawn))return false;
            var state=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(pawn.Map)).StateFor(pawn);
            if(!AutomaticCombatRules.CastReady(Find.TickManager.TicksGame,state.lastAutomaticCastTick,false))return false;
            var levels=(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game));
            var enemies=CloneTacticsPolicy.Preferred(pawn,pawn.Map.mapPawns.AllPawnsSpawned)
                .Where(e=>pawn.Position.DistanceTo(e.Position)<=60f).ToList();
            if(enemies.Count==0)return false;
            var anchorsByRange=new Dictionary<float,List<Pawn>>();
            var plan=CloneTacticsPolicy.Plan(pawn);bool grouped=plan.cooperative||plan.tactic==CloneBattleTactic.Teams;
            foreach(var ability in pawn.abilities?.AllAbilitiesForReading??new List<Ability>())
            {
                string id=ability.def.defName;
                if(!(IsArea(id)||grouped&&ShadowCloneCombatUtility.IsAttackAbility(id))||!CloneTacticsPolicy.Allows(pawn,ability))continue;
                int before=levels.Level(pawn,id);
                try
                {
                    if(NinjutsuCastLevel.Applies(id))levels.Set(pawn,id,Mathf.Min(NinjutsuGrowth.Stage(MasteryUtility.Value(pawn,id))+1,EdoBodyRules.MaximumLevel(pawn,id)));
                    float range=ShadowCloneCombatUtility.AttackRange(ability);
                    if(!anchorsByRange.TryGetValue(range,out var anchors))
                    {anchors=ShadowCloneTactics.Anchors(enemies.Where(e=>pawn.Position.DistanceTo(e.Position)<=range+.05f).ToList(),pawn.Position);anchorsByRange[range]=anchors;}
                    if(ShadowCloneCombatUtility.AttackReady(ability)&&anchors.Any(e=>
                        ShadowCloneCombatUtility.CanAim(pawn,e,ability,out var target)&&
                        (!IsArea(id)||ShadowCloneTactics.PredictedHitCount(pawn,ability,target,enemies)>=ShadowCloneTactics.CrowdThreshold)))return true;
                }
                finally{if(NinjutsuCastLevel.Applies(id))levels.Set(pawn,id,before);}
            }
            return false;
        }
        public static void Queued(Pawn clone, string ability)
        {
            Pawn source = CloneTacticsPolicy.Source(clone);
            if (source != null && IsArea(ability))
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneAreaCoordinator>(clone.Map)).Record(source, clone);
        }
    }
    public sealed class ShadowCloneAreaTurn : IExposable
    {
        public Pawn source, caster;
        internal int cachedTick=int.MinValue;internal Pawn cachedNext;
        public void ExposeData() { Scribe_References.Look(ref source, "source"); Scribe_References.Look(ref caster, "caster"); }
    }
    public class MapComponent_ShadowCloneAreaCoordinator : MapComponent
    {
        private List<ShadowCloneAreaTurn> turns = new List<ShadowCloneAreaTurn>();
        public MapComponent_ShadowCloneAreaCoordinator(Map map) : base(map) { }
        public Pawn Previous(Pawn source) => turns.FirstOrDefault(t => t.source == source)?.caster;
        internal Pawn NextReady(Pawn source,List<Pawn> squad)
        {
            var turn=turns.FirstOrDefault(t=>t.source==source);
            if(turn==null){turn=new ShadowCloneAreaTurn{source=source};turns.Add(turn);}
            int now=Find.TickManager.TicksGame;
            if(turn.cachedTick!=int.MinValue&&now>=turn.cachedTick&&now-turn.cachedTick<15)return turn.cachedNext;
            turn.cachedTick=now;turn.cachedNext=null;
            foreach(int id in ShadowCloneAreaCoordinator.Rotation(squad.Select(p=>p.thingIDNumber).ToArray(),turn.caster?.thingIDNumber??int.MinValue))
            {var candidate=squad.First(p=>p.thingIDNumber==id);if(ShadowCloneAreaCoordinator.ReadyForArea(candidate)){turn.cachedNext=candidate;break;}}
            return turn.cachedNext;
        }
        public void Record(Pawn source, Pawn caster)
        {
            ShadowCloneAreaTurn turn = turns.FirstOrDefault(t => t.source == source);
            if (turn == null) turns.Add(turn = new ShadowCloneAreaTurn { source = source });
            turn.caster = caster;
            turn.cachedTick=int.MinValue;turn.cachedNext=null;
        }
        public void RecordWave(Pawn source,List<Pawn> casters)
        {if(casters.Count>0)Record(source,casters.OrderByDescending(p=>p.thingIDNumber).First());}
        public override void ExposeData()
        {
            base.ExposeData(); Scribe_Collections.Look(ref turns, "shadowCloneAreaTurns", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            { turns ??= new List<ShadowCloneAreaTurn>(); turns.RemoveAll(t => t?.source == null || t.caster == null); }
        }
    }
}
