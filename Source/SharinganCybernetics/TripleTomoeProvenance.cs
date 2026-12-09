using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    public sealed class CompProperties_TripleTomoeProvenance:CompProperties
    {public CompProperties_TripleTomoeProvenance(){compClass=typeof(CompTripleTomoeProvenance);}}
    public sealed class CompTripleTomoeProvenance:ThingComp
    {
        private bool izanagi;
        public bool HasIzanagi=>izanagi;
        internal void Capture(Hediff source)=>izanagi=GameComponent_IzanagiAwakening.HasTripleIzanagi(source);
        internal static void Restore(Hediff installed,bool awakened)
        {
            if(installed?.def.defName==GameComponent_IzanagiAwakening.TripleEye)
            {
                var comp=installed.TryGetComp<HediffComp_SharinganEvolution>();
                if(comp!=null)comp.TripleIzanagi=awakened;
            }
        }
        // Never merge a charged eye into an ordinary stack or duplicate its charge.
        public override bool AllowStackWith(Thing other)=>!izanagi&&other.TryGetComp<CompTripleTomoeProvenance>()?.HasIzanagi!=true;
        public override string CompInspectStringExtra()=>izanagi?"NS_IzanagiPassiveTooltip".Translate().ToString():null;
        public override void PostExposeData()
        {base.PostExposeData();Scribe_Values.Look(ref izanagi,"tripleEyeIzanagi",false);}
    }
}
