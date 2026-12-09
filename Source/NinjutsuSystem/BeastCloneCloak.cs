using System.Linq;
using Verse;

namespace NinjutsuSystem
{
    // Render-only state. A clone never receives a beast ledger entry or reservoir.
    internal static class BeastCloakAppearance
    {
        internal static TailedBeastRecord Record(Pawn pawn)
        {
            var real=JinchurikiHost.Record(pawn);if(real!=null)return real;
            if(pawn?.health?.hediffSet==null||pawn.Dead)return null;
            var clone=pawn.health.hediffSet.hediffs.Select(h=>h.TryGetComp<HediffComp_ShadowClone>()).FirstOrDefault(c=>c!=null);
            return clone?.CloakAppearance;
        }
        internal static BeastBondState State(Pawn pawn)=>Record(pawn)?.reservoir.bond;
    }
    public partial class HediffComp_ShadowClone
    {
        private int cloakAppearanceVersion=1,cloakTails;
        private BeastChakraMode cloakMode;
        private TailedBeastRecord cloakAppearance;
        internal TailedBeastRecord CloakAppearance
        {
            get
            {
                if(cloakMode==BeastChakraMode.Off||cloakTails<1||cloakTails>9)return null;
                if(cloakAppearance==null)cloakAppearance=new TailedBeastRecord{tails=cloakTails,
                    reservoir=new TailedBeastReservoir{bond=new BeastBondState{mode=cloakMode,cloak=cloakMode==BeastChakraMode.Beast}}};
                return cloakAppearance;
            }
        }
        private void CaptureCloak(Pawn original)
        {
            var record=JinchurikiHost.Record(original);cloakTails=record?.tails??0;
            cloakMode=record?.reservoir.bond.mode??BeastChakraMode.Off;cloakAppearance=null;cloakAppearanceVersion=1;
        }
        private void ExposeCloak()
        {
            Scribe_Values.Look(ref cloakTails,"cloneCloakTails",0);
            Scribe_Values.Look(ref cloakMode,"cloneCloakMode",BeastChakraMode.Off);
            Scribe_Values.Look(ref cloakAppearanceVersion,"cloneCloakAppearanceVersion",0);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {if(cloakAppearanceVersion<1)CaptureCloak(source);cloakAppearance=null;}
        }
    }
}
