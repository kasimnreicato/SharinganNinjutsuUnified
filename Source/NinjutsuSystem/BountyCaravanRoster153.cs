using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public sealed class BountyCaravanRoster153
    {
        [ThreadStatic] public static BountyCaravanRoster153 Current;
        public readonly HashSet<Pawn> members=new HashSet<Pawn>();
        private static readonly AccessTools.FieldRef<Dialog_FormCaravan,PlanetTile> Destination =
            AccessTools.FieldRefAccess<Dialog_FormCaravan,PlanetTile>("destinationTile");
        public static IEnumerable<Pawn> Members(IEnumerable<BountyContract> contracts,object destination,bool hasDestination)
        {
            foreach(BountyContract c in contracts ?? Enumerable.Empty<BountyContract>())
            {
                if(c?.state!=BountyState.Active || !BountySquadEntry149.IsKillTask(c.offer) ||
                    c.site?.Spawned!=true || c.squad==null ||
                    hasDestination && !Equals((object)c.site.Tile,destination))continue;
                foreach(Pawn pawn in c.squad)
                    if(BountySquadEntry149.Participant(pawn) && !CloneTacticsPolicy.IsClone(pawn))yield return pawn;
            }
        }
        public BountyCaravanRoster153(Dialog_FormCaravan dialog)
        {
            var tile=Destination(dialog);
            bool valid=tile.Valid;
            foreach(Pawn pawn in Members(GameComponent_NinjaBounties.Current?.contracts,tile,valid))
                members.Add(pawn);
        }
        public static bool Marked(Transferable trad) => trad?.AnyThing is Pawn pawn &&
            Current?.members.Contains(pawn)==true;
    }
    [HarmonyPatch(typeof(Dialog_FormCaravan),nameof(Dialog_FormCaravan.DoWindowContents))]
    internal static class BountyCaravanRosterScope153
    {
        private static void Prefix(Dialog_FormCaravan __instance,out BountyCaravanRoster153 __state)
        {
            __state=BountyCaravanRoster153.Current;
            BountyCaravanRoster153.Current=new BountyCaravanRoster153(__instance);
        }
        private static Exception Finalizer(Exception __exception,BountyCaravanRoster153 __state)
        { BountyCaravanRoster153.Current=__state;return __exception; }
    }
    [HarmonyPatch(typeof(TransferableUIUtility),nameof(TransferableUIUtility.DrawTransferableInfo))]
    internal static class BountyCaravanRosterRow153
    {
        private static readonly Color Gold=new Color(1f,.82f,.32f);
        private static void Prefix(Transferable trad,ref Rect idRect,ref Color labelColor,out Rect? __state)
        {
            __state=null;
            if(!BountyCaravanRoster153.Marked(trad))return;
            Widgets.DrawBoxSolid(idRect,new Color(.95f,.65f,.13f,.14f));
            Widgets.DrawBoxSolid(new Rect(idRect.x,idRect.y,3f,idRect.height),Gold);
            labelColor=Gold;
            // Reserve the badge inside the name column, away from the stats and selectors.
            if(idRect.width>=200f)
            {
                __state=new Rect(idRect.xMax-66f,idRect.y,64f,idRect.height);
                idRect.width-=68f;
            }
        }
        private static void Postfix(Rect? __state)
        {
            if(!__state.HasValue)return;
            Color oldColor=GUI.color;GameFont oldFont=Text.Font;TextAnchor oldAnchor=Text.Anchor;
            bool oldWrap=Text.WordWrap;
            try
            {
                GUI.color=Gold;Text.Font=GameFont.Tiny;Text.Anchor=TextAnchor.MiddleCenter;Text.WordWrap=false;
                Widgets.Label(__state.Value,"NBC_CaravanMember153".Translate());
            }
            finally{GUI.color=oldColor;Text.Font=oldFont;Text.Anchor=oldAnchor;Text.WordWrap=oldWrap;}
        }
    }
}
