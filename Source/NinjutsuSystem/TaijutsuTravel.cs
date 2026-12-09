using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    // A game-level copy survives a health record being recreated during world/map transfers.
    public class TaijutsuTravelState : IExposable
    {
        public float stamina,strength,agility,endurance;
        public int trainingDirection,trainingDay=-1,trainingTicks;
        public bool dailyPlanInitialized;
        public bool trainingWorkInitialized185;
        public bool requireDailyTraining;
        public int aptitudeQuotaMultiplier175=1;
        public double strengthResidue,agilityResidue,enduranceResidue;
        public List<int> allocation=new List<int>();
        public List<double> spent=new List<double>();
        public void ExposeData()
        {
            Scribe_Values.Look(ref stamina,"stamina",100f);
            Scribe_Values.Look(ref strength,"strength");Scribe_Values.Look(ref agility,"agility");Scribe_Values.Look(ref endurance,"endurance");
            Scribe_Values.Look(ref trainingDirection,"direction",2);Scribe_Values.Look(ref trainingDay,"day",-1);Scribe_Values.Look(ref trainingTicks,"ticks");
            Scribe_Values.Look(ref dailyPlanInitialized,"initialized");
            Scribe_Values.Look(ref trainingWorkInitialized185,"trainingWorkInitialized185");
            Scribe_Values.Look(ref requireDailyTraining,"requireDailyTraining");
            Scribe_Values.Look(ref aptitudeQuotaMultiplier175,"aptitudeQuotaMultiplier175",1);
            Scribe_Values.Look(ref strengthResidue,"strengthResidue");Scribe_Values.Look(ref agilityResidue,"agilityResidue");Scribe_Values.Look(ref enduranceResidue,"enduranceResidue");
            Scribe_Collections.Look(ref allocation,"allocation",LookMode.Value);Scribe_Collections.Look(ref spent,"spent",LookMode.Value);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){allocation=allocation??new List<int>();spent=spent??new List<double>();}
        }
    }
    public class GameComponent_TaijutsuTravel : GameComponent
    {
        private Dictionary<Pawn,TaijutsuTravelState> records=new Dictionary<Pawn,TaijutsuTravelState>();
        private List<Pawn> keys;
        private List<TaijutsuTravelState> values;
        public GameComponent_TaijutsuTravel(Game game){}
        public void Capture(Pawn pawn)
        {
            if(pawn?.Faction!=Faction.OfPlayer||pawn.Dead||CloneTacticsPolicy.IsClone(pawn))return;
            var comp=TaijutsuUtility.Get(pawn);
            if(comp==null)return;
            if(comp.EmptyTrainingState&&records.ContainsKey(pawn))return;
            records[pawn]=comp.TravelState();
        }
        public void Restore(Pawn pawn,HediffComp_Taijutsu comp)
        {
            if(comp!=null&&records.TryGetValue(pawn,out var state))comp.RestoreTravelState(state);
        }
        public override void ExposeData()
        {
            if(Scribe.mode==LoadSaveMode.Saving)
            {
                foreach(Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive)Capture(pawn);
                foreach(Pawn pawn in records.Keys.Where(p=>p==null||p.Destroyed||p.Dead).ToList())records.Remove(pawn);
            }
            Scribe_Collections.Look(ref records,"taijutsuTravelRecords",LookMode.Reference,LookMode.Deep,ref keys,ref values);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)records=records??new Dictionary<Pawn,TaijutsuTravelState>();
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.DeSpawn))]
    public static class TaijutsuTravelDeparturePatch
    {
        public static void Prefix(Pawn __instance)=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_TaijutsuTravel>(Current.Game))?.Capture(__instance);
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.SpawnSetup))]
    public static class TaijutsuTravelArrivalPatch
    {
        // Capture surviving world data before other SpawnSetup callbacks can recreate components.
        public static void Prefix(Pawn __instance)=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_TaijutsuTravel>(Current.Game))?.Capture(__instance);
    }
}
