using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    // A developer override belongs to the pawn and survives reload even on day zero.
    public sealed class GameComponent_SusanooDebugStages : GameComponent
    {
        private List<Pawn> completed=new List<Pawn>();
        public GameComponent_SusanooDebugStages(Game game){}
        public bool IsComplete(Pawn pawn)=>pawn!=null&&completed.Contains(pawn);
        public void Complete(Pawn pawn){if(!completed.Contains(pawn))completed.Add(pawn);}
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref completed,"susanooDebugCompletePawns",LookMode.Reference);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {completed=completed?.Where(p=>p!=null).Distinct().ToList()??new List<Pawn>();}
        }
    }
    public static class SusanooDebugUtility
    {
        public static bool EnterComplete(Pawn pawn)
        {
            if(!Prefs.DevMode||!NinjaDebugCommands.Usable(pawn)||
                !pawn.health.hediffSet.hediffs.Any(h=>h.def.defName=="SC_EternalMangekyoHediff"||h.def.defName=="SC_RinneganHediff"))return false;
            HediffDef complete=DefDatabase<HediffDef>.GetNamedSilentFail("SC_SusanooCompleteActive");
            var stages=(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_SusanooDebugStages>(Current.Game));
            if(complete==null||stages==null)return false;
            stages.Complete(pawn);
            SharinganAbilityUtility.Sync(pawn);
            NinjaDebugCommands.RestoreEyes(pawn);
            SusanooForms.Activate(pawn,5);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            return true;
        }
    }
}
