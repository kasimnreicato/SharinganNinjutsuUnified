using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Resource preferences share the deck's per-pawn save format with skill pins.
    // Identifiers describe the resource, never its translated or changing label.
    public static class NinjaResourcePins185
    {
        public const string Stamina="r:stamina",Chakra="r:chakra",Senjutsu="r:senjutsu",
            Ocular="r:ocular",Beast="r:beast",Rage="r:rage";
        public static bool IsPinned(Pawn pawn,string key) => pawn!=null&&key!=null&&
            GameComponent_CommandDeck163.Current?.Layout(pawn).items.Any(i=>i.key==key&&i.pinned)==true;
        public static bool ShowForSelection => Find.Selector==null||
            Find.Selector.SelectedObjects.OfType<Pawn>().Take(2).Count()<2;
        public static string KeyFor(Gizmo gizmo)
        {
            if(gizmo is DeckResourcePin185 pin)return pin.ResourceKey;
            switch(gizmo?.GetType().FullName)
            {
                case "SharinganCybernetics.Gizmo_OcularPower":return Ocular;
                case "NinjutsuSystem.Gizmo_Stamina":return Stamina;
                case "NinjutsuSystem.Gizmo_Chakra":return Chakra;
                case "NinjutsuSystem.Gizmo_NaturalEnergy":return Senjutsu;
                case "NinjutsuSystem.Gizmo_TailedBeastReservoir":return Beast;
                default:return null;
            }
        }
        public static List<string> AvailableKeys(Pawn pawn)
        {
            if(pawn==null)return new List<string>();
            var raw=NinjaCommandDeck163.Raw(pawn);
            return raw.OfType<Gizmo_NinjaResources>().SelectMany(g=>g.AvailableResourceKeys)
                .Concat(raw.Select(KeyFor).Where(k=>k!=null)).Distinct().ToList();
        }
        public static List<FloatMenuOption> Options(Pawn pawn,string key)
        {
            if(pawn==null||key==null)return new List<FloatMenuOption>();
            var layout=GameComponent_CommandDeck163.Current?.Layout(pawn);
            if(layout==null)return new List<FloatMenuOption>();
            var preference=layout.Item(key);
            return new List<FloatMenuOption>{new FloatMenuOption(NinjaCommandDeck163.T(preference.pinned?"Unpin":"Pin"),
                ()=>preference.pinned=!preference.pinned)};
        }
        public static void OpenMenu(Pawn pawn,string key)
        {
            var options=Options(pawn,key);
            if(options.Count>0)Find.WindowStack.Add(new FloatMenu(options));
        }
        public static IEnumerable<Gizmo> Pinned(Pawn pawn,IEnumerable<Gizmo> source)
        {
            if(!ShowForSelection)yield break;
            var raw=source.ToList();
            var combined=raw.OfType<Gizmo_NinjaResources>().FirstOrDefault();
            var handled=new HashSet<string>();
            if(combined!=null)
            {
                foreach(string key in combined.AvailableResourceKeys)handled.Add(key);
                var pinned=combined.PinnedRows();
                if(pinned.VisibleResourceKeys.Count>0)yield return pinned;
            }
            foreach(var gizmo in raw)
            {
                string key=KeyFor(gizmo);
                if(key!=null&&handled.Add(key)&&IsPinned(pawn,key))yield return new DeckResourcePin185(pawn,key,gizmo);
            }
        }
    }

    // Delegates to the original resource gizmo, preserving its actual values,
    // safe tooltips and left-click action. Only the resource's right click changes.
    public sealed class DeckResourcePin185 : Gizmo
    {
        readonly Pawn pawn;
        public readonly string ResourceKey;
        public readonly Gizmo Source;
        public DeckResourcePin185(Pawn pawn,string key,Gizmo source)
        {
            this.pawn=pawn;ResourceKey=key;Source=source;Order=source.Order;
            alsoClickIfOtherInGroupClicked=false;
        }
        public override bool Visible=>Source.Visible;
        public override bool Disabled {get=>Source.Disabled;set=>Source.Disabled=value;}
        public override float GetWidth(float maxWidth)=>Source.GetWidth(maxWidth);
        public override bool GroupsWith(Gizmo other)=>false;
        public override bool InheritInteractionsFrom(Gizmo other)=>false;
        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions=>NinjaResourcePins185.Options(pawn,ResourceKey);
        public override void ProcessInput(Event ev)=>Source.ProcessInput(ev);
        public override void GizmoUpdateOnMouseover()=>Source.GizmoUpdateOnMouseover();
        public override GizmoResult GizmoOnGUI(Vector2 topLeft,float maxWidth,GizmoRenderParms parms)
        {
            if(Event.current.type==EventType.MouseDown&&Event.current.button==1&&
                Mouse.IsOver(new Rect(topLeft.x,topLeft.y,GetWidth(maxWidth),75f)))
            {
                NinjaResourcePins185.OpenMenu(pawn,ResourceKey);Event.current.Use();
                return new GizmoResult(GizmoState.Clear);
            }
            return Source.GizmoOnGUI(topLeft,maxWidth,parms);
        }
    }
}
