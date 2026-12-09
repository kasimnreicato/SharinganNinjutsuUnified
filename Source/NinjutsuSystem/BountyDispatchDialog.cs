using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class Dialog_BountyDispatch:Window
    {
        private readonly Building board;private readonly BountyOffer offer;
        private readonly HashSet<Pawn> selected=new HashSet<Pawn>();private Vector2 scroll;
        public override Vector2 InitialSize=>new Vector2(Math.Min(900,UI.screenWidth-40),Math.Min(760,UI.screenHeight-40));
        public Dialog_BountyDispatch(Building board,BountyOffer offer){this.board=board;this.offer=offer;doCloseX=true;absorbInputAroundWindow=true;}
        public override void DoWindowContents(Rect rect)
        {
            if(!GameComponent_NinjaBounties.ValidBoard(board)){Close();return;}
            Text.WordWrap=true;Text.Font=GameFont.Medium;
            Widgets.Label(new Rect(0,0,rect.width-30,38),offer.Title+" · "+"NBC_SelectSquad".Translate());Text.Font=GameFont.Small;
            string terms=BountyPresentation.DispatchTerms(offer);
            float top=45+Text.CalcHeight(terms,rect.width);
            Widgets.Label(new Rect(0,42,rect.width,top-42),terms);
            var pawns=BountyOperations.Candidates(board.Map);selected.RemoveWhere(p=>!pawns.Contains(p));
            var outer=new Rect(0,top+8,rect.width,Math.Max(80,rect.height-top-185));
            var view=new Rect(0,0,outer.width-20,Math.Max(outer.height,pawns.Count*62));
            Widgets.BeginScrollView(outer,ref scroll,view);
            for(int i=0;i<pawns.Count;i++)
            {
                var p=pawns[i];bool value=selected.Contains(p);float y=i*62;
                var row=new Rect(0,y,view.width,58);if(i%2==0)Widgets.DrawLightHighlight(row);
                Widgets.CheckboxLabeled(new Rect(8,y+3,view.width-16,28),p.LabelShortCap+" · "+(BountyOperations.IsNinja(p)?"NBC_Ninja":"NBC_Worker").Translate(),ref value);
                float score=BountyEvaluation.Score(p);
                Widgets.Label(new Rect(12,y+32,view.width-24,24),"NBC_IndividualEvaluation".Translate(score.ToString("0.0")));
                if(value)selected.Add(p);else selected.Remove(p);
            }
            Widgets.EndScrollView();
            var preview=new Rect(0,rect.height-162,rect.width,110);
            Widgets.Label(preview,BountyEvaluation.Preview(offer,selected));
            if(Widgets.ButtonText(new Rect(0,rect.height-44,rect.width,38),"NBC_AcceptDispatch".Translate()))
            {
                var ledger=GameComponent_NinjaBounties.Current;
                if(ledger.Accept(board,offer.id,selected.ToList(),out string reason)){Messages.Message("NBC_Success".Translate(),MessageTypeDefOf.PositiveEvent,false);Close();}
                else Messages.Message((reason??"NBC_AcceptFailed").Translate(),MessageTypeDefOf.RejectInput,false);
            }
        }
    }
    public sealed class Dialog_BountyOffers:Window
    {
        private sealed class OfferRow
        {
            public BountyOffer offer;
            public string label;
            public float height;
        }
        private readonly Building board;private Vector2 scroll;
        private readonly List<OfferRow> rows=new List<OfferRow>();
        private int lastRowsRefreshTick=int.MinValue;
        public override Vector2 InitialSize=>new Vector2(Math.Min(960,UI.screenWidth-40),Math.Min(800,UI.screenHeight-40));
        public Dialog_BountyOffers(Building board){this.board=board;doCloseX=true;absorbInputAroundWindow=true;GameComponent_NinjaBounties.Current?.Refresh(Find.TickManager.TicksGame);}
        private void RefreshRows(GameComponent_NinjaBounties ledger,float width,int tick)
        {
            rows.Clear();
            // Inventory checks can traverse physical stock and optional digital networks.
            // Take one snapshot for the whole board and refresh at most twice per second.
            int availableRyo=RyoEconomy.CountAvailable(board.Map);
            foreach(var offer in ledger.offers.Where(o=>o!=null&&!ledger.Used(o.id)).OrderBy(o=>o.rank).ThenBy(o=>BountyAway.IsTask(o)?0:1).ThenBy(o=>o.task))
            {
                string blocked=ledger.OpenCount>=ledger.MaxOpenCount?"NBC_Limit":!BountyOperations.Access(ledger,board,offer,availableRyo,out string why)?why:null;
                string label=BountyPresentation.List(offer);
                if(blocked!=null)label+="\n"+blocked.Translate();
                rows.Add(new OfferRow{offer=offer,label=label,height=Math.Max(94,Text.CalcHeight(label,width-118)+20)});
            }
            lastRowsRefreshTick=tick;
        }
        public override void DoWindowContents(Rect rect)
        {
            var ledger=GameComponent_NinjaBounties.Current;
            if(!GameComponent_NinjaBounties.ValidBoard(board)||ledger==null){Close();return;}
            Text.WordWrap=true;Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,rect.width-200,38),"NBC_Board".Translate());Text.Font=GameFont.Small;
            if(Widgets.ButtonText(new Rect(rect.width-190,2,150,32),"NCC_Title195".Translate()))BountyBoardUI.Clans(board);
            string intro="NBC_OffersIntro".Translate(ledger.OpenCount,ledger.MaxOpenCount);
            float introWidth = rect.width - 155f;
            float top = 45f + Math.Max(32f, Text.CalcHeight(intro, introWidth));
            Widgets.Label(new Rect(0,42,introWidth,top-42),intro);
            var refresh = new Rect(rect.width-148f,42,148,32);
            if (Widgets.ButtonText(refresh, NinjaLocalization.T("NBC_RefreshPaid", GameComponent_NinjaBounties.RefreshPrice)))
            {
                if (ledger.RefreshForPayment(board, out string reason))
                {
                    lastRowsRefreshTick = int.MinValue;
                    scroll = Vector2.zero;
                }
                else Messages.Message(NinjaLocalization.T(reason), MessageTypeDefOf.RejectInput, false);
            }
            NinjaTooltip167.Region(refresh, NinjaLocalization.T("NBC_RefreshPaidHelp"));
            float width=rect.width-22;int tick=Find.TickManager?.TicksGame??0;
            if(lastRowsRefreshTick==int.MinValue||tick<lastRowsRefreshTick||tick-lastRowsRefreshTick>=30)RefreshRows(ledger,width,tick);
            var outer=new Rect(0,top+10,rect.width,rect.height-top-16);
            var view=new Rect(0,0,width,Math.Max(outer.height,rows.Sum(r=>r.height+8)));
            Widgets.BeginScrollView(outer,ref scroll,view);float y=0;
            if(rows.Count==0)Widgets.Label(new Rect(10,8,width-20,30),"AvailableQuests".Translate()+": "+"None".Translate());
            foreach(var row in rows)
            {
                var area=new Rect(0,y,width,row.height);Widgets.DrawLightHighlight(area);
                Widgets.Label(new Rect(10,y+8,width-126,row.height-16),row.label);
                if(Widgets.ButtonText(new Rect(width-104,y+14,94,34),"NBC_ViewOffer".Translate())){Close();BountyBoardUI.Offer(board,row.offer);}
                y+=row.height+8;
            }
            Widgets.EndScrollView();
        }
    }
}
