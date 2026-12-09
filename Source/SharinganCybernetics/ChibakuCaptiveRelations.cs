using System;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace SharinganCybernetics
{
    // Saved on the original pawn, so release retries and unique-beast registry returns use the same state.
    public sealed class Hediff_ChibakuCaptiveRelations : Hediff
    {
        public Faction originalFaction;
        public MentalStateDef aggression;
        public bool wasHostile, captured;
        public override bool Visible=>false;
        public override bool ShouldRemove=>false;
        public override void ExposeData()
        {
            base.ExposeData();Scribe_References.Look(ref originalFaction,"originalFaction");
            Scribe_Defs.Look(ref aggression,"originalAggression");Scribe_Values.Look(ref wasHostile,"wasHostile");
            Scribe_Values.Look(ref captured,"captured");
        }
    }
    public static class ChibakuCaptiveRelations
    {
        public static void Remember(Pawn pawn,Pawn caster,bool legacyCaptive=false)
        {
            if(pawn?.health?.hediffSet==null||pawn.Destroyed||
                pawn.health.hediffSet.hediffs.OfType<Hediff_ChibakuCaptiveRelations>().Any())return;
            var def=DefDatabase<HediffDef>.GetNamedSilentFail("SC_ChibakuCaptiveRelations");
            if(def==null)return;
            var h=(Hediff_ChibakuCaptiveRelations)HediffMaker.MakeHediff(def,pawn);
            h.originalFaction=pawn.Faction;
            h.wasHostile=legacyCaptive||caster!=null&&pawn.HostileTo(caster);
            h.aggression=pawn.InAggroMentalState?pawn.MentalStateDef:null;
            h.captured=true;pawn.health.AddHediff(h);
        }
        public static void Restore(Pawn pawn)
        {
            var h=pawn?.health?.hediffSet?.hediffs.OfType<Hediff_ChibakuCaptiveRelations>().FirstOrDefault();
            if(h?.captured!=true||pawn.Spawned!=true||pawn.Dead)return;
            if(pawn.Faction!=h.originalFaction)pawn.SetFaction(h.originalFaction);
            if(h.wasHostile)
            {
                if(h.aggression!=null||pawn.Faction==null)
                {
                    var state=h.aggression??(pawn.RaceProps.Animal?MentalStateDefOf.ManhunterPermanent:MentalStateDefOf.Berserk);
                    if(!pawn.InAggroMentalState)
                        pawn.mindState?.mentalStateHandler?.TryStartMentalState(state,forced:true,forceWake:true);
                }
                else if(pawn.Faction.HostileTo(Faction.OfPlayer)&&pawn.RaceProps.Humanlike&&pawn.GetLord()==null)
                    LordMaker.MakeNewLord(pawn.Faction,new LordJob_AssaultColony(pawn.Faction),pawn.Map,new[]{pawn});
            }
            pawn.health.RemoveHediff(h);
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.SpawnSetup),new[]{typeof(Map),typeof(bool)})]
    public static class ChibakuCaptiveSpawnPatch
    {
        [HarmonyPriority(Priority.Last)]
        public static void Postfix(Pawn __instance)=>ChibakuCaptiveRelations.Restore(__instance);
    }
}

