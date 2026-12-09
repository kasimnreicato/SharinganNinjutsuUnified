using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
 public sealed class WoodCreationSession
 {
  internal static readonly Dictionary<Pawn,WoodCreationSession> Active=new Dictionary<Pawn,WoodCreationSession>();
  public Ability ability;public Map map;public bool finished,transferred;
  public Pawn Caster=>ability.pawn;
  public bool Valid=>!finished&&Caster?.Spawned==true&&Caster.Map==map&&Active.TryGetValue(Caster,out var session)&&ReferenceEquals(session,this)&&ability.CooldownTicksRemaining<=0;
  public WoodCreationSession(Ability ability){this.ability=ability;map=ability.pawn.Map;if(Active.TryGetValue(Caster,out var old))old.Cancel();Active[Caster]=this;}
  public void Cancel(){finished=true;if(Active.TryGetValue(Caster,out var current)&&ReferenceEquals(current,this))Active.Remove(Caster);}
  public void Complete()=>Cancel();
 }
 public sealed class GameComponent_WoodCreationSessions:GameComponent
 {
  public GameComponent_WoodCreationSessions(Game game){}
  private static void Clear(){foreach(var session in WoodCreationSession.Active.Values.ToArray())session.Cancel();WoodCreationSession.Active.Clear();foreach(var window in Find.WindowStack.Windows.Where(w=>w is Window_WoodCreation||w is Window_WoodTemplates).ToArray())window.Close();}
  public override void LoadedGame(){base.LoadedGame();Clear();}
  public override void StartedNewGame(){base.StartedNewGame();Clear();}
 }
 public static class WoodCreationUI
 {
  public static bool Deferred(WoodArt art)=>art==WoodArt.House||art==WoodArt.Houses||art==WoodArt.Creation;
  public static void Open(Ability ability)
  {
   ability.ResetCooldown();if(ability.pawn?.Faction!=Faction.OfPlayer||ability.pawn.Map!=Find.CurrentMap)return;
   var session=new WoodCreationSession(ability);var art=Mokuton.Art(ability.def.defName);
   if(art.art==WoodArt.Creation)Find.WindowStack.Add(new Window_WoodCreation(session));
   else if(art.art==WoodArt.Houses)Find.WindowStack.Add(new Window_WoodTemplates(session));
   else
   {
    var template=DefDatabase<WoodBuildingTemplateDef>.AllDefsListForReading.First(t=>t.singleHouse);
    session.transferred=true;Find.DesignatorManager.Select(new Designator_WoodCreation(session,template));
   }
  }
 }
 public sealed class Window_WoodTemplates:Window
 {
  private readonly WoodCreationSession session;private Vector2 scroll;
  public override Vector2 InitialSize=>new Vector2(Mathf.Min(650,UI.screenWidth-70),Mathf.Min(530,UI.screenHeight-70));
  public Window_WoodTemplates(WoodCreationSession session){this.session=session;doCloseX=true;forcePause=true;absorbInputAroundWindow=true;}
  public override void PostClose(){base.PostClose();if(!session.transferred)session.Cancel();}
  public override void DoWindowContents(Rect rect)
  {
   Widgets.Label(new Rect(0,0,rect.width,36),"MW_SelectTemplate".Translate());int level=Mokuton.Level(session.Caster,session.ability.def.defName);
   var templates=DefDatabase<WoodBuildingTemplateDef>.AllDefsListForReading.Where(t=>!t.singleHouse&&t.minLevel<=level).OrderBy(t=>t.minLevel).ToArray();
   var outer=new Rect(0,45,rect.width,rect.height-55);Widgets.BeginScrollView(outer,ref scroll,new Rect(0,0,outer.width-18,templates.Length*90));float y=0;
   foreach(var template in templates)
   {
    Widgets.Label(new Rect(0,y,outer.width-150,27),template.LabelCap+" · Lv."+template.minLevel);
    Widgets.Label(new Rect(0,y+30,outer.width-150,44),template.description+"\n"+"MW_TemplateCost".Translate(template.width,template.height,MokutonCosts.Quote(session.Caster,session.ability.def.defName,template.costFraction)));
    if(Widgets.ButtonText(new Rect(outer.width-140,y+15,120,35),"MW_PlacePreview".Translate()))
    {session.transferred=true;Find.DesignatorManager.Select(new Designator_WoodCreation(session,template));Close();}
    y+=90;
   }
   Widgets.EndScrollView();
  }
 }
 public sealed class Window_WoodCreation:Window
 {
  private readonly WoodCreationSession session;private string search="",category="",quantityText="1";private int quantity=1;private Vector2 scroll,detailsScroll;private WoodCandidate selected;
  private static readonly string[] Categories={"","Furniture","Buildings","Weapons","Equipment","Tools","Materials","Other"};
  public override Vector2 InitialSize=>new Vector2(Mathf.Min(1000,UI.screenWidth-70),Mathf.Min(720,UI.screenHeight-70));
  public Window_WoodCreation(WoodCreationSession session){this.session=session;doCloseX=true;forcePause=true;absorbInputAroundWindow=true;selected=WoodCreationCatalog.All.FirstOrDefault(c=>c.def==ThingDefOf.WoodLog);}
  public override void PostClose(){base.PostClose();if(!session.transferred)session.Cancel();}
  public override void DoWindowContents(Rect rect)
  {
   Widgets.Label(new Rect(0,0,rect.width,32),"MW_CreationTitle".Translate());
   search=Widgets.TextField(new Rect(0,38,rect.width-210,30),search);
   if(Widgets.ButtonText(new Rect(rect.width-200,38,195,30),category==""?"MW_AllProducts".Translate():("MW_Category"+category).Translate()))
    Find.WindowStack.Add(new FloatMenu(Categories.Select(c=>new FloatMenuOption(c==""?"MW_AllProducts".Translate().ToString():("MW_Category"+c).Translate().ToString(),()=>{category=c;scroll=Vector2.zero;})).ToList()));
   float left=rect.width*.54f;var outer=new Rect(0,80,left,rect.height-85);
   var list=WoodCreationCatalog.All.Where(c=>(category==""||c.category==category)&&(search==""||c.def.LabelCap.ToString().IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0||c.def.defName.IndexOf(search,StringComparison.OrdinalIgnoreCase)>=0)).ToArray();
   if(!list.Contains(selected))
   {
    selected=list.FirstOrDefault();
    detailsScroll=Vector2.zero;
   }
   Widgets.BeginScrollView(outer,ref scroll,new Rect(0,0,left-18,list.Length*43));float y=0;
   foreach(var candidate in list)
   {
    var row=new Rect(0,y,left-20,40);if(selected==candidate)Widgets.DrawHighlightSelected(row);
    Widgets.ThingIcon(new Rect(4,y+4,32,32),candidate.def,candidate.Stuff);
    Widgets.Label(new Rect(43,y+6,left-65,30),candidate.def.LabelCap);
    if(Widgets.ButtonInvisible(row)&&selected!=candidate)
    {
     selected=candidate;
     detailsScroll=Vector2.zero;
    }
    y+=43;
   }
   Widgets.EndScrollView();
   if(selected==null){Widgets.Label(new Rect(left+20,95,rect.width-left-25,60),"MW_NoWoodProducts".Translate());return;}
   float x=left+22,w=rect.width-x-4;int level=Mokuton.Level(session.Caster,"NS_WoodCreation");
   if(selected.def.category==ThingCategory.Building)quantity=1;
   float infoTop=rect.height-273;
   var details=new Rect(x,85,w,Mathf.Max(1,infoTop-93));
   float dw=w-18;
   string description=selected.def.description??string.Empty;
   float descriptionHeight=Text.CalcHeight(description,dw);
   Widgets.BeginScrollView(details,ref detailsScroll,new Rect(0,0,dw,72+descriptionHeight));
   Widgets.ThingIcon(new Rect(0,4,50,50),selected.def,selected.Stuff);Widgets.Label(new Rect(60,8,dw-60,50),selected.def.LabelCap);
   Widgets.Label(new Rect(0,70,dw,descriptionHeight),description);
   Widgets.EndScrollView();
   if(Widgets.ButtonText(new Rect(x,infoTop,w,28),"MW_ItemDetails".Translate()))
    Find.WindowStack.Add(new Dialog_InfoCard(selected.def,selected.Stuff));
   Widgets.Label(new Rect(x,rect.height-235,w-130,28),"MW_Quantity".Translate());
   if(selected.def.category==ThingCategory.Building){quantity=1;quantityText="1";Widgets.Label(new Rect(x+w-125,rect.height-235,120,28),"MW_OneBuilding".Translate());}
   else Widgets.TextFieldNumeric(new Rect(x+w-125,rect.height-237,120,30),ref quantity,ref quantityText,1,Mokuton.Config.MaxCreationCount);
   bool ready=WoodCreationCatalog.Ready(session.Caster,selected,quantity,out float quote,out string reason);
   Widgets.Label(new Rect(x,rect.height-192,w,90),"MW_CreationQuote".Translate(selected.wood*quantity,selected.def.HasComp(typeof(CompQuality))?Mokuton.Quality(level).GetLabel():"MW_NoQuality".Translate().ToString(),quote,ChakraUtility.Comp(session.Caster)?.chakra??0f));
   if(!ready)Widgets.Label(new Rect(x,rect.height-104,w,53),reason);
   if(Widgets.ButtonText(new Rect(x,rect.height-47,w,40),selected.def.category==ThingCategory.Building?"MW_PlacePreview".Translate():"MW_ConfirmCreation".Translate(),active:ready&&session.Valid))
   {
    if(selected.def.category==ThingCategory.Building){session.transferred=true;Find.DesignatorManager.Select(new Designator_WoodCreation(session,selected));Close();}
    else if(WoodCreationCatalog.Create(session.ability,selected,quantity,out string rejected)){session.Complete();Close();}
    else Messages.Message(rejected,MessageTypeDefOf.RejectInput,false);
   }
  }
 }
}
