using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;
namespace NinjutsuSystem
{
    public static class DraftedAutoCasting
    {
        public static bool ManualOnly(string id) => BasicGenjutsu.IsTechnique(id) || id == "SC_KamuiPortal" || id == "SC_KamuiTravel" || id == "SC_KamuiTransport" || id == "SC_KamuiRelease" || id == "NS_EightGates" || id==EdoTenseiRules.Ability || id==EdoBodyRules.ReleaseId || SealingRules.IsSeal(id);
        public static bool EnabledFor(NinjutsuSettings settings, bool shadow, bool wood) => shadow
            ? settings.autoShadowNinjutsu || settings.autoShadowTaijutsu : wood
            ? settings.autoWoodNinjutsu || settings.autoWoodTaijutsu : settings.autoPawnNinjutsu || settings.autoPawnTaijutsu;
        public static bool Enabled(Pawn pawn) => pawn != null && EnabledFor(NinjutsuBalance.S,
            ShadowCloneCombatUtility.Managed(pawn),
            pawn.health?.hediffSet?.hediffs.Any(h => h.def.defName == "SC_WoodCloneHediff") == true);
        public static bool Allows(Pawn pawn,string id)
        {
            if (SealingRules.IsSeal(id) || id==EdoTenseiRules.Ability || id==EdoBodyRules.ReleaseId) return false;
            if (pawn?.Faction == Faction.OfPlayer && ManualOnly(id)) return false;
            if(pawn?.Faction!=Faction.OfPlayer||id==null||(!id.StartsWith("NS_")&&!id.StartsWith("SC_")))return true;
            bool body=TaijutsuUtility.IsSkill(id)||id=="NS_EightGates"||id=="SC_Asakujaku"||id=="SC_Hirudora"||id=="SC_Sekizo"||id=="SC_NightGuy";
            var s=NinjutsuBalance.S;
            if(ShadowCloneCombatUtility.Managed(pawn))return body?s.autoShadowTaijutsu:s.autoShadowNinjutsu;
            if(pawn.health.hediffSet.hediffs.Any(h=>h.def.defName=="SC_WoodCloneHediff"))return body?s.autoWoodTaijutsu:s.autoWoodNinjutsu;
            return body?s.autoPawnTaijutsu:s.autoPawnNinjutsu;
        }
    }
    [HarmonyPatch(typeof(Ability),nameof(Ability.AICanTargetNow))]
    public static class DraftedAutoCastingAiGate
    {
        public static bool Prefix(Ability __instance,ref bool __result)
        {if(DraftedAutoCasting.Allows(__instance.pawn,__instance.def.defName)&&(__instance.pawn.Faction!=Faction.OfPlayer||!__instance.pawn.Drafted||AutomaticCombatStrategy.Allows(__instance.pawn,__instance.def.defName)))return true;__result=false;return false;}
    }
    public class MapComponent_DraftedAutoCasting:MapComponent
    {
        readonly System.Collections.Generic.List<Pawn> tickPawns=new System.Collections.Generic.List<Pawn>();
        MapComponent_NinjaPawnTickSchedule tickSchedule;
        public MapComponent_DraftedAutoCasting(Map map):base(map){}
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.ToList())
                if (pawn.Faction == Faction.OfPlayer && pawn.Drafted && !pawn.Dead && pawn.jobs != null && !DraftedAutoCasting.Enabled(pawn))
                    StopDisabledCombat(pawn, (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(map)).StateFor(pawn));
        }
        public override void MapComponentTick()
        {
            tickPawns.Clear();
            var spawned=(tickSchedule??(tickSchedule=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjaPawnTickSchedule>(map)))).DueNow();
            var player=Faction.OfPlayer;
            for(int i=0;i<spawned.Count;i++)
            {
                var pawn=spawned[i];
                if(pawn.Faction==player&&pawn.Drafted)tickPawns.Add(pawn);
            }
            foreach(var pawn in tickPawns)
            {
                if(pawn.Faction!=player||!pawn.Drafted||pawn.Dead||pawn.Downed||pawn.jobs==null)continue;
                var state=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneCombat>(map)).StateFor(pawn);
                if (!DraftedAutoCasting.Enabled(pawn))
                {
                    StopDisabledCombat(pawn, state);
                    continue;
                }
                if(state.pendingAutomaticAbility!=null&&(!DraftedAutoCasting.Allows(pawn,state.pendingAutomaticAbility)||!AutomaticCombatStrategy.Allows(pawn,state.pendingAutomaticAbility)))
                {
                    ShadowCloneCombatUtility.CancelAutomaticCharge(pawn,state);
                    pawn.jobs.jobQueue.RemoveAll(pawn,j=>ShadowCloneCombatUtility.IsAutomaticJob(j)&&j.ability!=null&&(!DraftedAutoCasting.Allows(pawn,j.ability.def.defName)||!AutomaticCombatStrategy.Allows(pawn,j.ability.def.defName)));
                    if(ShadowCloneCombatUtility.IsAutomaticJob(pawn.CurJob)&&pawn.CurJob.ability!=null&&(!DraftedAutoCasting.Allows(pawn,pawn.CurJob.ability.def.defName)||!AutomaticCombatStrategy.Allows(pawn,pawn.CurJob.ability.def.defName)))pawn.jobs.EndCurrentJob(JobCondition.InterruptForced,true);
                }
                AutomaticCombatStrategy.Monitor(pawn);
                if(!ShadowCloneCombatUtility.Managed(pawn))AutomaticCombatStrategy.Tick(pawn);
            }
        }
        private static void StopDisabledCombat(Pawn pawn, ShadowCloneCombatState state)
        {
            // Keep manually started combo sequences and ordinary vanilla jobs.
            if (state.pendingAutomaticAbility != null) ShadowCloneCombatUtility.CancelAutomaticCharge(pawn, state, true);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(pawn.Map)).CancelAutomatic(pawn);
            pawn.jobs.jobQueue.RemoveAll(pawn, j => ShadowCloneCombatUtility.IsAutomaticJob(j) || ShadowCloneFormation.IsFormationJob(j));
            if (ShadowCloneCombatUtility.IsAutomaticJob(pawn.CurJob) || ShadowCloneFormation.IsFormationJob(pawn.CurJob))
                pawn.jobs.EndCurrentJob(JobCondition.InterruptForced, true);
            state.pendingTeleportCell = IntVec3.Invalid;
            state.reservedMoveCell = IntVec3.Invalid;
            state.reservedMoveUntil = 0;
        }
    }
}
