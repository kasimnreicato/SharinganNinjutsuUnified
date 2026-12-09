using System;
using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public static class ClanDirectory195
    {
        public static void Open(Building board)
        {
            if(!GameComponent_NinjaBounties.ValidBoard(board)||Find.WindowStack.Windows.OfType<Window_ClanDirectory195>().Any())return;
            Find.WindowStack.Add(new Window_ClanDirectory195(board));
        }
        public static List<ThingDef> Goods(Faction faction)
        {
            var clan=NinjaClanRules.ForFaction(faction);if(clan==null)return new List<ThingDef>();
            var result=ClanScrollCatalog195.Scrolls(clan).Concat(NinjaMerchandise.ForClan(clan.Id).Concat(new[]{"Silver","SC_Ryo","NS_SummoningBook"}).Select(n=>DefDatabase<ThingDef>.GetNamedSilentFail(n)))
                .Where(d=>d!=null).ToList();
            foreach(var trader in faction.def.caravanTraderKinds??new List<TraderKindDef>())
                foreach(var single in trader.stockGenerators.OfType<StockGenerator_SingleDef>()){var def=ClanScrollCatalog195.SingleDef(single);if(def!=null)result.Add(def);}
            return result.Distinct().OrderBy(d=>d.defName.StartsWith("NS_Scroll")?0:d.IsWeapon?1:d.IsApparel?2:3).ThenBy(d=>d.label).ToList();
        }
        public static int Cooperation(Faction f,BountyFactionProgress p)=>f.Hidden?Math.Min(100,(p?.trust??0)*3):f.GoodwillWith(Faction.OfPlayer);
        public static bool RankUnlocked(Faction f,BountyFactionProgress p,int rank)
        {
            if(f==null||p==null||f.defeated||f.HostileTo(Faction.OfPlayer))return false;
            return p.RankUnlocked(rank,Cooperation(f,p));
        }
    }
    public sealed class Window_ClanDirectory195:Window
    {
        readonly Building board;readonly List<Faction> factions;List<ThingDef> goods=new List<ThingDef>();
        readonly Dictionary<ThingDef,bool> unlocked=new Dictionary<ThingDef,bool>();
        Vector2 clanScroll,goodsScroll;string search="";int filter;Faction selected;
        int goodwill,tier,cooperation;BountyFactionProgress progress;float nextRefresh;
        public Faction Selected=>selected;
        public int FactionCount=>factions.Count;
        public int GoodsCount=>goods.Count;
        public override Vector2 InitialSize=>new Vector2(Math.Min(1060,UI.screenWidth-40),Math.Min(780,UI.screenHeight-40));
        public Window_ClanDirectory195(Building board)
        {
            this.board=board;doCloseX=true;forcePause=true;draggable=true;absorbInputAroundWindow=true;
            factions=Find.FactionManager.AllFactions.Where(f=>NinjaClanRules.IsClanFaction(f)).OrderBy(f=>NinjaClanRules.ForFaction(f).Id).ThenBy(f=>f.Name).ToList();
            if(factions.Count>0)Select(factions[0]);
        }
        static string T(string key,params NamedArgument[] args)=>("NCC_"+key+"195").Translate(args);
        public void Select(Faction faction)
        {
            if(faction==null||!factions.Contains(faction))return;
            selected=faction;goods=ClanDirectory195.Goods(faction);goodsScroll=Vector2.zero;Refresh();
        }
        void Refresh()
        {
            if(selected==null)return;
            goodwill=selected.GoodwillWith(Faction.OfPlayer);tier=NinjaShopRules.Tier(selected);progress=NinjaShopRules.Progress(selected);cooperation=ClanDirectory195.Cooperation(selected,progress);
            unlocked.Clear();foreach(var d in goods)unlocked[d]=NinjaShopRules.Unlocked(d,selected);
            nextRefresh=Time.realtimeSinceStartup+2;
        }
        public override void DoWindowContents(Rect r)
        {
            if(!GameComponent_NinjaBounties.ValidBoard(board)){Close();return;}
            var font=Text.Font;var anchor=Text.Anchor;var color=GUI.color;bool wrap=Text.WordWrap;
            try{
                Text.WordWrap=true;Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,r.width-40,36),T("Title"));Text.Font=GameFont.Small;
                if(factions.Count==0){Widgets.Label(new Rect(0,55,r.width,50),T("NoClans"));return;}
                const float left=220;var outer=new Rect(0,52,left,r.height-56);
                Widgets.BeginScrollView(outer,ref clanScroll,new Rect(0,0,left-18,Math.Max(outer.height,factions.Count*64)));
                try{for(int i=0;i<factions.Count;i++){
                    var f=factions[i];var row=new Rect(0,i*64,left-20,58);Widgets.DrawAltRect(row);if(selected==f)Widgets.DrawHighlightSelected(row);
                    Widgets.Label(new Rect(10,row.y+6,row.width-20,25),f.Name);
                    var fp=GameComponent_NinjaBounties.Current?.progress.FirstOrDefault(p=>p.faction==f.def.defName);
                    GUI.color=new Color(.7f,.8f,.85f);Widgets.Label(new Rect(10,row.y+31,row.width-20,22),T("RelationsShort",f.GoodwillWith(Faction.OfPlayer).ToString("+0;-0;0"),fp?.trust??0));GUI.color=Color.white;
                    if(Widgets.ButtonInvisible(row))Select(f);
                }}finally{Widgets.EndScrollView();}
                float x=left+16,w=r.width-x;if(Time.realtimeSinceStartup>=nextRefresh)Refresh();
                Text.Font=GameFont.Medium;Widgets.Label(new Rect(x,52,w-12,30),selected.Name);Text.Font=GameFont.Small;
                GUI.color=goodwill<0?new Color(1,.5f,.4f):new Color(.5f,.9f,.65f);
                Widgets.Label(new Rect(x,88,w,26),T("Relations",goodwill.ToString("+0;-0;0"),progress?.trust??0,((NinjutsuGrade)Mathf.Clamp(tier,0,4)).ToString()));GUI.color=Color.white;
                NinjaTooltip167.Region(new Rect(x,86,w,30),T(selected.Hidden?"HiddenHelp":"RelationsHelp"));
                string state=selected.defeated?T("Defeated"):selected.HostileTo(Faction.OfPlayer)?T("Hostile"):T("CanContact");
                Widgets.Label(new Rect(x,118,w,24),state+(selected.Hidden?" · "+T("Cooperation",cooperation):""));
                Widgets.Label(new Rect(x,148,w,24),T("RankProgress","A",ClanDirectory195.RankUnlocked(selected,progress,3)?T("Unlocked"):T("Locked"),progress?.lowCompleted??0,6,progress?.trust??0,6,cooperation,10));
                Widgets.Label(new Rect(x,176,w,24),T("RankProgressS","S",ClanDirectory195.RankUnlocked(selected,progress,4)?T("Unlocked"):T("Locked"),progress?.CompletionsFor(4)??0,12,progress?.trust??0,12,cooperation,25));
                string[] tabs={"All","Scrolls","Weapons","Apparel","Supplies"};
                for(int i=0;i<tabs.Length;i++){var b=new Rect(x+i*w/5,212,w/5-4,30);if(Widgets.ButtonText(b,T(tabs[i]))){filter=i;goodsScroll=Vector2.zero;}if(filter==i)Widgets.DrawHighlightSelected(b);}
                string changed=Widgets.TextField(new Rect(x,251,w,28),search);if(changed!=search){search=changed;goodsScroll=Vector2.zero;}
                var visible=goods.Where(Matches).ToList();Rect body=new Rect(x,291,w,r.height-360);int columns=w>=440?2:1;float cellWidth=(w-20)/columns;
                Widgets.BeginScrollView(body,ref goodsScroll,new Rect(0,0,w-20,Math.Max(body.height,(float)Math.Ceiling(visible.Count/(double)columns)*78)));
                try{for(int i=0;i<visible.Count;i++){
                    var def=visible[i];float y=(i/columns)*78,cx=(i%columns)*cellWidth;var row=new Rect(cx,y,cellWidth-7,70);Widgets.DrawAltRect(row);
                    Widgets.ThingIcon(new Rect(cx+7,y+17,34,34),def);
                    Widgets.Label(new Rect(cx+47,y+7,row.width-53,38),def.LabelCap);
                    bool available=unlocked.TryGetValue(def,out bool yes)&&yes;
                    GUI.color=available?new Color(.55f,.9f,.7f):new Color(.85f,.65f,.45f);Text.Font=GameFont.Tiny;
                    Widgets.Label(new Rect(cx+47,y+46,row.width-53,20),available?T(NinjaShopRules.StockChance(def)<1?"Rare":"InPool"):T("Locked"));Text.Font=GameFont.Small;GUI.color=Color.white;
                    NinjaTooltip167.Region(row,(def.description??"")+"\n"+Requirement(def));
                }if(visible.Count==0)Widgets.Label(new Rect(8,8,w-36,32),T("NoProducts"));}finally{Widgets.EndScrollView();}
                Text.Font=GameFont.Tiny;Widgets.Label(new Rect(x,r.height-62,w-184,56),T("PoolHelp",goods.Count));Text.Font=GameFont.Small;
                bool enabled=GUI.enabled;GUI.enabled=enabled&&!selected.defeated&&!selected.HostileTo(Faction.OfPlayer);
                if(Widgets.ButtonText(new Rect(r.width-180,r.height-48,180,36),T("Call",NinjaClanService.CallPrice)))NinjaClanService.CallTraders(board,selected);
                GUI.enabled=enabled;
            }finally{Text.Font=font;Text.Anchor=anchor;Text.WordWrap=wrap;GUI.color=color;}
        }
        bool Matches(ThingDef d)
        {
            bool scroll=d.defName.StartsWith("NS_Scroll",StringComparison.Ordinal);
            return (filter==0||filter==1&&scroll||filter==2&&d.IsWeapon||filter==3&&d.IsApparel||filter==4&&!scroll&&!d.IsWeapon&&!d.IsApparel)&&
                (string.IsNullOrWhiteSpace(search)||d.label.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||d.defName.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0);
        }
        static string Requirement(ThingDef d)
        {
            string id=d.defName;
            if(id=="NS_SmokeBomb")return T("RequireD");
            if(id=="NS_FlashBomb"||id=="NS_ExplosiveTag")return T("RequireC");
            int tier=id=="NS_FumaShuriken"?1:id=="NS_ExecutionerBlade"?2:id=="NS_Samehada"?3:id=="NS_Kusanagi"?4:0;
            if(tier>0)return T("RequireTier",((NinjutsuGrade)tier).ToString(),tier==1?20:tier==2?40:tier==3?60:80);
            return T("PoolHint");
        }
    }
}
