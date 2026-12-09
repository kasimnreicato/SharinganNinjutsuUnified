using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public enum NinjaOrigin { Squad, Uchiha, Jinchuriki, FallenClan }

    public static class NinjaOriginRules
    {
        public static bool Valid(NinjaOrigin origin) => (int)origin >= 0 && (int)origin <= 3;
        public static int PawnCount(NinjaOrigin origin) => origin == NinjaOrigin.Squad ? 3 : origin == NinjaOrigin.FallenClan ? 2 : 1;
        public static float Capacity(NinjaOrigin origin) => origin == NinjaOrigin.Jinchuriki ? 200f : origin == NinjaOrigin.Squad ? 150f : 100f;
        public static string Xenotype(NinjaOrigin origin) => origin == NinjaOrigin.Uchiha ? "NS_UchihaClan" : origin == NinjaOrigin.FallenClan ? "NS_UzumakiClan" : null;
        public static string ElementAbility(int nature) => nature == 0 ? "NS_GreatFireball" : nature == 1 ? "NS_WindBreakthrough" : nature == 2 ? "NS_GroundLightning" : nature == 3 ? "NS_EarthBullet" : "NS_WaterBullet";
    }

    // State belongs to the scenario, so loading a save never reapplies an origin
    // to recruits, optional unselected pawns or a second colony map.
    public sealed class ScenPart_NinjaOrigin : ScenPart
    {
        public NinjaOrigin origin;
        private bool prepared, completed;
        private int tails;
        private List<Pawn> starters = new List<Pawn>();
        private Pawn startingBeast;
        private int nextCheck;
        private bool sealedSuccessfully193,recoveryChecked193;

        public override string Summary(Scenario scen) => NinjaLocalization.T("NSO_Origin_" + origin);
        public override void PostGameStart()
        {
            if (prepared || completed || Find.GameInitData == null) return;
            starters = Find.GameInitData.startingAndOptionalPawns.Take(Find.GameInitData.startingPawnCount)
                .Where(p => p != null && p.RaceProps.Humanlike && !CloneTacticsPolicy.IsClone(p)).ToList();
            foreach (Pawn pawn in starters) NinjaOriginUtility.Prepare(pawn, NinjaOriginRules.Capacity(origin), 3, 3, false);
            prepared = true;
            if (origin != NinjaOrigin.Jinchuriki) completed = true;
            else TryCompleteSeal();
        }
        public override void Tick()
        {
            RecoverFailedStart193();
            if (!prepared || completed || Find.TickManager.TicksGame < nextCheck) return;
            nextCheck = Find.TickManager.TicksGame + 60;
            TryCompleteSeal();
        }
        private void TryCompleteSeal()
        {
            Pawn host = starters.FirstOrDefault();
            if (host == null || host.Dead || host.Destroyed) { completed = true; return; }
            if (!host.Spawned || TailedBeasts.Registry == null) return; // Wait for the arrival pod.
            if (TailedBeasts.Registry.RecordsForHost(host).Any()) { completed = true; sealedSuccessfully193 = true; return; }
            if (startingBeast == null)
            {
                if (tails == 0)
                {
                    var choices = TailedBeastMissions.Available();
                    if (choices.Count == 0) { FailSeal(host); return; }
                    tails = TailedBeasts.Number(choices.RandomElement().race);
                }
                // A failed attempt never takes an existing wild beast or another host's beast.
                if (TailedBeasts.Registry.Occupied(tails)) { FailSeal(host); return; }
                startingBeast = TailedBeasts.CreateStartingBeast(tails, host);
            }
            if (startingBeast == null || !TailedBeasts.Registry.TrySealStartingPawn(host, startingBeast))
            { FailSeal(host); return; }
            completed = true;
            sealedSuccessfully193 = true;
            Find.LetterStack.ReceiveLetter(NinjaLocalization.T("NSO_SealTitle"),
                NinjaLocalization.T("NSO_SealText", host.LabelShort, startingBeast.LabelShort), LetterDefOf.NeutralEvent, host);
        }
        private void RecoverFailedStart193()
        {
            if(recoveryChecked193||sealedSuccessfully193||!prepared||!completed||origin!=NinjaOrigin.Jinchuriki||
                !TailedBeastLedger.Valid(tails)||TailedBeasts.Registry==null)return;
            var host=starters.FirstOrDefault();
            if(host?.Spawned!=true||host.Dead||host.Destroyed)return;
            recoveryChecked193=true;
            var registry=TailedBeasts.Registry;
            if(registry.RecordsForHost(host).Any()){sealedSuccessfully193=true;return;}
            // An existing record includes dead, extracted, transferred and reforming beasts.
            // Such a host really lost the beast and must never receive a replacement.
            if(registry.Record(tails)!=null||startingBeast!=null&&(startingBeast.Dead||startingBeast.Destroyed||startingBeast.Spawned||TailedBeasts.Number(startingBeast)!=tails))return;
            bool other=Find.Maps.SelectMany(m=>m.mapPawns.AllPawnsSpawned)
                .Concat(Find.WorldPawns.AllPawnsAliveOrDead)
                .Any(p=>p!=startingBeast&&TailedBeasts.Number(p)==tails);
            if(other)return;
            // The old bootstrap failure could create a pawn without ever registering it.
            // Reuse that exact pawn if retained; otherwise let the original scenario retry.
            if(startingBeast!=null&&!registry.Claim(startingBeast))return;
            completed=false;nextCheck=0;
            Log.Message("[NinjaStartup193] Retrying an unregistered failed Jinchuriki start for "+host.LabelShort);
        }
        private void FailSeal(Pawn host)
        {
            completed = true;
            Log.Warning("[NinjutsuSystem] Starting beast could not be sealed; no replacement beast generated.");
            Messages.Message(NinjaLocalization.T("NSO_SealFailed"), host, MessageTypeDefOf.RejectInput, false);
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref origin, "ninjaOrigin");
            Scribe_Values.Look(ref prepared, "ninjaOriginPrepared");
            Scribe_Values.Look(ref completed, "ninjaOriginCompleted");
            Scribe_Values.Look(ref sealedSuccessfully193,"ninjaOriginSealSucceeded193",false);
            Scribe_Values.Look(ref tails, "startingBeastTails");
            Scribe_Collections.Look(ref starters, "ninjaOriginStarters", LookMode.Reference);
            Scribe_References.Look(ref startingBeast, "ninjaOriginBeast");
            if (Scribe.mode == LoadSaveMode.PostLoadInit) { starters = starters ?? new List<Pawn>(); nextCheck = 0; }
        }
        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors()) yield return error;
            if (!NinjaOriginRules.Valid(origin)) yield return "Invalid ninja origin.";
        }
        public override bool CanCoexistWith(ScenPart other) => !(other is ScenPart_NinjaOrigin);
    }

    public static class NinjaOriginUtility
    {
        public static void Prepare(Pawn pawn, float capacity, int ninjutsu, int knowledge, bool combatTechnique)
        {
            if (pawn?.RaceProps.Humanlike != true || pawn.Dead || CloneTacticsPolicy.IsClone(pawn)) return;
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            if (affinity == null) return;
            affinity.noChakra = false;
            if (affinity.primary < 0) affinity.primary = 0;
            if (!affinity.innate.Contains(affinity.primary)) affinity.innate.Add(affinity.primary);
            ChakraUtility.Ensure(pawn);
            var chakra = ChakraUtility.Comp(pawn);
            if (chakra == null) return;
            chakra.DebugCapacity(Math.Max(chakra.TrainedCapacity, capacity));
            chakra.EnsureNinjutsuLevel(ninjutsu);
            chakra.chakra = chakra.Maximum;
            if (NinjaAttributes.Knowledge(pawn) < knowledge)
                chakra.SetKnowledgeLevel(knowledge);
            Grant(pawn, "NS_Transformation");
            if (combatTechnique) Grant(pawn, NinjaOriginRules.ElementAbility(affinity.primary));
        }
        private static void Grant(Pawn pawn, string name)
        {
            var ability = DefDatabase<AbilityDef>.GetNamedSilentFail(name);
            if (ability == null || pawn.abilities == null) return;
            ChakraUtility.Comp(pawn)?.DebugLearn(name);
            if (pawn.abilities.GetAbility(ability) == null) pawn.abilities.GainAbility(ability);
        }
    }
}
