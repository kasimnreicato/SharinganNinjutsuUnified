using HarmonyLib;
using RimWorld;
using Verse;
namespace NinjutsuSystem
{
    internal static class TransformationVisual153
    {
        private static readonly AccessTools.FieldRef<Pawn,Faction> FactionField =
            AccessTools.FieldRefAccess<Pawn,Faction>("factionInt");
        internal static Pawn Create(Pawn source)
        {
            // Create only a display object. No PawnGenerator, map spawn, world-pawn
            // registration, relations generation or faction population notification.
            Pawn visual=(Pawn)ThingMaker.MakeThing(source.def);
            visual.kindDef=source.kindDef;
            PawnComponentsUtility.CreateInitialComponents(visual);
            FactionField(visual)=source.Faction;
            ShadowCloneInheritance.CopyIdentity(source,visual);
            ShadowCloneInheritance.CopyGear(source,visual);
            visual.Drawer.renderer.SetAllGraphicsDirty();
            return visual;
        }
    }
}
