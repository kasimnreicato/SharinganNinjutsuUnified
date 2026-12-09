using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class NinjaResourceLayout
    {
        public const float Width = 240f, Height = 75f;
        public static bool ShowForSelection => NinjaCommandDeck163.InPanel || !NinjutsuBalance.S.hideResourcesWhenMultiSelected ||
            !(Find.UIRoot is UIRoot_Play) || Find.Selector==null ||
            Find.Selector.SelectedObjects.OfType<Pawn>().Take(2).Count()<2;
        public static Rect Row(int index, int count) => new Rect(6f, 4f + index * (67f / Mathf.Max(1, count)),
            Width - 12f, 67f / Mathf.Max(1, count) - (count>=4?0f:2f));
    }
    [StaticConstructorOnStartup]
    public sealed class Gizmo_NinjaResources : Gizmo
    {
        private readonly Pawn pawn; private readonly bool single,pinnedOnly;
        private static readonly Texture2D Stamina = SolidColorMaterials.NewSolidColorTexture(new Color(.85f,.57f,.12f));
        private static readonly Texture2D Chakra = SolidColorMaterials.NewSolidColorTexture(new Color(.08f,.39f,.83f));
        private static readonly Texture2D Nature = SolidColorMaterials.NewSolidColorTexture(new Color(.32f,.63f,.22f));
        private static readonly Texture2D Beast = SolidColorMaterials.NewSolidColorTexture(new Color(.86f,.3f,.045f));
        private static readonly Texture2D Rage = SolidColorMaterials.NewSolidColorTexture(new Color(.73f,.045f,.07f));
        private static readonly Texture2D Empty = SolidColorMaterials.NewSolidColorTexture(new Color(.07f,.08f,.1f));
        private sealed class Row { internal string key,pinKey; internal System.Func<string> tip; internal float value, max; internal Texture2D color; internal bool training; }
        public Gizmo_NinjaResources(Pawn pawn,bool single=false) : this(pawn,single,false) { }
        public Gizmo_NinjaResources(Pawn pawn,bool single,bool pinnedOnly) { this.pawn = pawn; this.single=single; this.pinnedOnly=pinnedOnly; Order = -98.5f; }
        // Both the deck and the main bar use these same live rows. A saved pin is
        // retained when its resource is temporarily unavailable (for example sage mode).
        public List<string> AvailableResourceKeys => Rows(new List<Pawn>{pawn}).Select(r=>r.pinKey).ToList();
        public List<string> VisibleResourceKeys => AvailableResourceKeys.Where(k=>!pinnedOnly||NinjaResourcePins185.IsPinned(pawn,k)).ToList();
        public Gizmo_NinjaResources PinnedRows() => new Gizmo_NinjaResources(pawn,true,true);
        public override float GetWidth(float maxWidth) => NinjaResourceLayout.Width;
        public override bool GroupsWith(Gizmo other) => other is Gizmo_NinjaResources panel &&
            CommonCloneSelection.AppliesTo(pawn) && CommonCloneSelection.AppliesTo(panel.pawn);
        private List<Row> Rows(List<Pawn> selected)
        {
            var result = new List<Row>();
            var stamina = selected.Select(TaijutsuUtility.Get).Where(c => c != null).ToList();
            var chakra = selected.Select(ChakraUtility.PaymentComp).Where(c => c != null).Distinct().ToList();
            if (stamina.Count > 0) result.Add(new Row { key="NCP_Stamina", pinKey=NinjaResourcePins185.Stamina, value=stamina.Sum(c=>c.stamina),
                max=stamina.Sum(c=>c.Maximum), color=Stamina, training=true,
                tip=()=>string.Join("\n\n",stamina.Select(c=>c.parent.pawn.LabelShort+"\n"+c.CompTipStringExtra)) });
            if (chakra.Count > 0) result.Add(new Row { key="NCP_Chakra", pinKey=NinjaResourcePins185.Chakra, value=chakra.Sum(c=>c.chakra),
                max=chakra.Sum(c=>c.Maximum), color=Chakra, training=true,
                tip=()=>string.Join("\n\n",chakra.Select(c=>c.parent.pawn.LabelShort+"\n"+ChakraTrainingRules.Summary(c.parent.pawn))) });
            var natural = selected.Select(ChakraUtility.Comp).Where(c=>c!=null&&SageModeUtility.KnownOrActive(c.parent.pawn)).ToList();
            if (natural.Count > 0) result.Add(new Row { key="NCP_Natural", pinKey=NinjaResourcePins185.Senjutsu, value=natural.Sum(c=>c.naturalEnergy),
                max=natural.Sum(c=>c.NaturalEnergyMaximum), color=Nature, tip=()=>NinjaLocalization.T("NAR_0EC2302A7D16") });
            var hosts = selected.Select(JinchurikiHost.Record).Where(r=>r!=null).ToList();
            if (hosts.Count > 0)
            {
                System.Func<string> tip=()=>string.Join("\n\n",hosts.Select(r=>JinchurikiHost.Description(r.host)));
                result.Add(new Row { key="NCP_Beast", pinKey=NinjaResourcePins185.Beast, value=hosts.Sum(r=>JinchurikiChakraPool.Current(r.host)),
                    max=hosts.Sum(r=>JinchurikiChakraPool.Capacity(r.host)), color=Beast, tip=tip });
                result.Add(new Row { key=hosts.Any(r=>r.reservoir.rampaging)?"NCP_Rampage":"NCP_Rage", pinKey=NinjaResourcePins185.Rage,
                    value=hosts.Sum(r=>r.reservoir.rage), max=hosts.Count*100, color=Rage, tip=tip });
            }
            return result;
        }
        public override GizmoResult GizmoOnGUI(Vector2 topLeft,float maxWidth,GizmoRenderParms parms)
        {
            var selected=!single&&CommonCloneSelection.AppliesTo(pawn)?CommonCloneSelection.Members:new List<Pawn>{pawn};
            List<Row> rows=Rows(selected);
            if(pinnedOnly)rows=rows.Where(row=>NinjaResourcePins185.IsPinned(pawn,row.pinKey)).ToList();
            if(rows.Count==0)return new GizmoResult(GizmoState.Clear);
            Rect box=new Rect(topLeft.x,topLeft.y,NinjaResourceLayout.Width,NinjaResourceLayout.Height);
            Widgets.DrawWindowBackground(box);
            GameFont oldFont=Text.Font; TextAnchor oldAnchor=Text.Anchor;
            try
            {
                Text.Font=rows.Count>3?GameFont.Tiny:GameFont.Small; Text.Anchor=TextAnchor.MiddleCenter;
                for(int i=0;i<rows.Count;i++)
                {
                    Row row=rows[i];Rect at=NinjaResourceLayout.Row(i,rows.Count);at.x+=topLeft.x;at.y+=topLeft.y;
                    Widgets.FillableBar(at,Mathf.Clamp01(row.value/Mathf.Max(1,row.max)),row.color,Empty,false);
                    Widgets.Label(at,NinjaLocalization.T(row.key,row.value,row.max));
                    if(Mouse.IsOver(at))NinjaTooltip167.Region(at,(selected.Count>1?NinjaLocalization.T("NCP_SelectedTotal",selected.Count)+"\n":"")+
                        row.tip()+(row.training?"\n"+NinjaLocalization.T("NTR_Click"):""));
                    if(Event.current.type==EventType.MouseDown&&Event.current.button==1&&Mouse.IsOver(at))
                    {
                        NinjaResourcePins185.OpenMenu(pawn,row.pinKey);Event.current.Use();
                    }
                    else if(row.training&&Widgets.ButtonInvisible(at))
                    {
                        if(selected.Count==1)DailyTraining.Open(pawn);
                        else Find.WindowStack.Add(new FloatMenu(selected.Select((p,index)=>new FloatMenuOption(
                            (index+1)+". "+p.LabelShort,()=>DailyTraining.Open(p))).ToList()));
                    }
                }
            }
            finally { Text.Font=oldFont;Text.Anchor=oldAnchor; }
            return new GizmoResult(GizmoState.Clear);
        }
    }
}

