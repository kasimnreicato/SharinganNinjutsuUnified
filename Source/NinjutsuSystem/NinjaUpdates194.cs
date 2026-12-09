using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class NinjaUpdateSection194 { public string title,body,titleEnglish,bodyEnglish; }
    public sealed class NinjaUpdateDef194:Def
    {
        public string version;
        public List<NinjaUpdateSection194> sections=new List<NinjaUpdateSection194>();
    }
    public static class NinjaUpdates194
    {
        public static string SeriesKey(string version)
        {return Version.TryParse(version,out var v)?v.Major+"."+v.Minor:"Other";}
        public static List<NinjaUpdateArchive199> Archives(IEnumerable<NinjaUpdateDef194> releases)
        {
            return releases.GroupBy(d=>SeriesKey(d.version)).Select(g=>new NinjaUpdateArchive199{series=g.Key,
                releases=g.OrderByDescending(d=>Version.TryParse(d.version,out var v)?v:new Version(0,0)).ToList()})
                .OrderByDescending(a=>Version.TryParse(a.series,out var v)?v:new Version(0,0)).ToList();
        }
        public static bool Zh=>LanguageDatabase.activeLanguage?.folderName?.StartsWith("Chinese",StringComparison.OrdinalIgnoreCase)==true;
        public static string CurrentVersion=>NinjutsuMod.Instance?.Content?.ModMetaData?.ModVersion?.Trim();
        public static List<NinjaUpdateDef194> Releases {
            get {
                var list=DefDatabase<NinjaUpdateDef194>.AllDefsListForReading.Where(d=>!string.IsNullOrEmpty(d.version)).OrderByDescending(d=>Version.TryParse(d.version,out var v)?v:new Version(0,0)).ToList();
                string version=CurrentVersion;
                if(!string.IsNullOrEmpty(version)){
                    var current=list.FirstOrDefault(d=>d.version==version);
                    if(current==null)current=new NinjaUpdateDef194{version=version,sections=new List<NinjaUpdateSection194>{new NinjaUpdateSection194{title="版本已更新",body="本次安装已更新，发布者尚未填写详细更新说明。",titleEnglish="Version updated",bodyEnglish="This installation was updated. Detailed notes have not been provided for this release."}}};
                    list.Remove(current);list.Insert(0,current);
                }
                return list;
            }
        }
        public static bool NeedsNotice=>CurrentVersion!=null&&NinjutsuMod.Settings!=null&&NinjutsuMod.Settings.lastSeenUpdate194!=CurrentVersion;
        public static int AutomaticWindowsOpened {get;private set;}
        public static bool Open(bool automatic)
        {
            if(CurrentVersion==null||Find.WindowStack==null||Find.WindowStack.Windows.OfType<Window_NinjaUpdates194>().Any())return false;
            Find.WindowStack.Add(new Window_NinjaUpdates194());
            if(automatic)AutomaticWindowsOpened++;
            return true;
        }
        public static void Acknowledge(string version)
        {
            if(string.IsNullOrEmpty(version)||NinjutsuMod.Settings==null)return;
            if(NinjutsuMod.Settings.lastSeenUpdate194==version)return;
            NinjutsuMod.Settings.lastSeenUpdate194=version;
            // Mod settings belong to the user's active save-data profile, not an individual colony.
            NinjutsuMod.Instance?.WriteSettings();
        }
    }
    public sealed class NinjaUpdateArchive199
    {public string series;public List<NinjaUpdateDef194> releases;}
    public sealed class GameComponent_NinjaUpdates194:GameComponent
    {
        bool checkedNotice;float ready=-1;
        public GameComponent_NinjaUpdates194(Game game){}
        public override void GameComponentUpdate()
        {
            if(checkedNotice||Current.ProgramState!=ProgramState.Playing||Find.CurrentMap==null||LongEventHandler.AnyEventNowOrWaiting)return;
            if(ready<0){ready=Time.realtimeSinceStartup+2f;return;}
            if(Time.realtimeSinceStartup<ready)return;
            if(!NinjaUpdates194.NeedsNotice){checkedNotice=true;return;}
            if(Find.WindowStack.Windows.Any(w=>w.forcePause))return;
            if(NinjaUpdates194.Open(true))checkedNotice=true;
        }
    }
    public sealed class Window_NinjaUpdates194:Window
    {
        readonly List<NinjaUpdateArchive199> archives=NinjaUpdates194.Archives(NinjaUpdates194.Releases);
        readonly string acknowledgeVersion=NinjaUpdates194.CurrentVersion;
        int selected;Vector2 scroll;readonly List<NoteRow> rows=new List<NoteRow>();float layoutWidth=-1,totalHeight;bool layoutZh;
        sealed class NoteRow{public string text;public float y,height;public int style;}
        public override Vector2 InitialSize=>new Vector2(Mathf.Min(800,UI.screenWidth-32),Mathf.Min(620,UI.screenHeight-40));
        public Window_NinjaUpdates194(){forcePause=true;doCloseX=true;closeOnClickedOutside=false;absorbInputAroundWindow=true;draggable=true;selected=Math.Max(0,archives.FindIndex(a=>a.series==NinjaUpdates194.SeriesKey(acknowledgeVersion)));}
        void Layout(float width,bool zh)
        {
            if(layoutWidth==width&&layoutZh==zh)return;layoutWidth=width;layoutZh=zh;rows.Clear();float y=0;
            foreach(var entry in archives[selected].releases){
                rows.Add(new NoteRow{text="v"+entry.version,y=y,height=32,style=2});y+=38;
                foreach(var section in entry.sections??new List<NinjaUpdateSection194>()){
                    string title=(zh?section.title:section.titleEnglish)??section.title??"";
                    string body=(zh?section.body:section.bodyEnglish)??section.body??"";
                    float titleHeight=Text.CalcHeight(title,width-32),bodyHeight=Text.CalcHeight(body,width-32);
                    rows.Add(new NoteRow{text=title,y=y,height=titleHeight+8,style=1});y+=titleHeight+8;
                    rows.Add(new NoteRow{text=body,y=y,height=bodyHeight+20,style=0});y+=bodyHeight+20;
                }
                y+=12;
            }
            totalHeight=y;
        }
        public override void PostClose(){base.PostClose();NinjaUpdates194.Acknowledge(acknowledgeVersion);}
        public override void DoWindowContents(Rect r)
        {
            bool zh=NinjaUpdates194.Zh;var font=Text.Font;var color=GUI.color;var anchor=Text.Anchor;
            try{
                string title=(zh?ModDescriptionLocalization.ChineseName:ModDescriptionLocalization.EnglishName)+(zh?" · 更新说明":" · What's new");
                Text.Font=GameFont.Medium;if(Text.CalcHeight(title,r.width-45)>36f)Text.Font=GameFont.Small;
                Widgets.Label(new Rect(4,0,r.width-45,36),title);Text.Font=GameFont.Small;
                GUI.color=new Color(.6f,.8f,.9f);Widgets.Label(new Rect(4,42,r.width,28),zh?"当前版本 v"+acknowledgeVersion+" · 更新按系列归档，可向下翻阅历史内容。":"Installed v"+acknowledgeVersion+" · Browse update history by release series.");GUI.color=Color.white;
                if(archives.Count==0)return;
                var archive=archives[selected];
                if(Widgets.ButtonText(new Rect(0,80,Mathf.Min(360,r.width),30),archive.series+(zh?" 系列":" series")+"  ("+archive.series+".000–"+archive.series+".999)  ▾")){
                    var options=new List<FloatMenuOption>();for(int i=0;i<archives.Count;i++){int index=i;options.Add(new FloatMenuOption(archives[i].series+(zh?" 系列":" series"),()=>{selected=index;scroll=Vector2.zero;layoutWidth=-1;}));}Find.WindowStack.Add(new FloatMenu(options));
                }
                Widgets.Label(new Rect(380,83,Mathf.Max(0,r.width-380),28),zh?"本系列 "+archive.releases.Count+" 条版本记录":archive.releases.Count+" releases in this series");
                Rect outer=new Rect(0,124,r.width,r.height-182);float width=outer.width-20;Layout(width,zh);
                Widgets.BeginScrollView(outer,ref scroll,new Rect(0,0,width,Mathf.Max(outer.height,totalHeight)));
                try{foreach(var row in rows){
                    if(row.y+row.height<scroll.y||row.y>scroll.y+outer.height)continue;
                    GUI.color=row.style==2?new Color(1,.83f,.43f):row.style==1?new Color(.45f,.85f,1):Color.white;
                    if(row.style==2)Widgets.DrawAltRect(new Rect(0,row.y,width,row.height));
                    Widgets.Label(new Rect(16,row.y+3,width-32,row.height),row.text);
                }}finally{Widgets.EndScrollView();GUI.color=Color.white;}
                if(Widgets.ButtonText(new Rect(r.width-180,r.height-40,180,36),zh?"知道了":"Got it"))Close();
            }finally{Text.Font=font;Text.Anchor=anchor;GUI.color=color;}
        }
    }
}
