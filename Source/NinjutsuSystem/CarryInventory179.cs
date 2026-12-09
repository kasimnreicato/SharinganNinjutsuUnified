using System;using System.Collections.Generic;using System.Linq;using RimWorld;using UnityEngine;using Verse;
namespace NinjutsuSystem {
 public sealed class CarryTarget179:IExposable {
  public string id;public int count;
  public CarryTarget179(){}public CarryTarget179(string id,int count){this.id=id;this.count=count;}
  public ThingDef Def=>DefDatabase<ThingDef>.GetNamedSilentFail(id??"");
  public void ExposeData(){Scribe_Values.Look(ref id,"id");Scribe_Values.Look(ref count,"count");}
 }
 public static class CarryInventory179 {
  public static string T(string key)=>NinjaLocalization.T("NCI_"+key);
  public static bool Allowed(ThingDef def)=>def!=null&&def.category==ThingCategory.Item&&def.EverHaulable&&!def.IsCorpse&&!def.destroyOnDrop;
  public static List<ThingDef> Choices(Pawn pawn,bool onlyAvailable,string search){
   var available=new HashSet<ThingDef>(NinjaInventoryTools.Held(pawn).Select(t=>t.def));
   if(pawn?.Map!=null)foreach(var t in pawn.Map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))available.Add(t.def);
   return DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>Allowed(d)&&(!onlyAvailable||available.Contains(d))&&
    (string.IsNullOrWhiteSpace(search)||d.LabelCap.ToString().IndexOf(search.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0||d.defName.IndexOf(search.Trim(),StringComparison.OrdinalIgnoreCase)>=0))
    .OrderBy(d=>d.label,StringComparer.CurrentCultureIgnoreCase).ToList();
  }
 }
 public sealed class Dialog_CarryItems179:Window {
  readonly Pawn pawn;readonly DeckLayout163 layout;string search="",lastSearch;bool availableOnly=true,lastAvailable;Vector2 scroll;List<ThingDef> cachedChoices;
  public override Vector2 InitialSize=>new Vector2(570,580);
  public Dialog_CarryItems179(Pawn p,DeckLayout163 l){pawn=p;layout=l;doCloseX=true;absorbInputAroundWindow=true;}
  public override void DoWindowContents(Rect r){
   Widgets.Label(new Rect(0,0,r.width-32,30),CarryInventory179.T("Add"));
   search=Widgets.TextField(new Rect(0,34,r.width,28),search);
   Widgets.CheckboxLabeled(new Rect(0,68,r.width,26),CarryInventory179.T("AvailableOnly"),ref availableOnly);
   if(cachedChoices==null||lastSearch!=search||lastAvailable!=availableOnly){cachedChoices=CarryInventory179.Choices(pawn,availableOnly,search);lastSearch=search;lastAvailable=availableOnly;scroll=Vector2.zero;}
   var defs=cachedChoices;Rect area=new Rect(0,103,r.width,r.height-130);
   Widgets.BeginScrollView(area,ref scroll,new Rect(0,0,area.width-18,Mathf.Max(area.height-1,defs.Count*38)));
   if(defs.Count==0)Widgets.Label(new Rect(0,0,area.width-20,55),CarryInventory179.T("NoResults"));
   for(int i=0;i<defs.Count;i++){
    var d=defs[i];float y=i*38;if(y<scroll.y-40||y>scroll.y+area.height+40)continue;float w=area.width-20;Widgets.DefIcon(new Rect(0,y+3,30,30),d);
    Widgets.Label(new Rect(38,y+5,w-148,28),d.LabelCap);
    bool exists=InventoryLoadout163.Items(layout).Any(e=>e.id==d.defName);
    GUI.enabled=!exists;
    if(Widgets.ButtonText(new Rect(w-102,y+3,100,28),CarryInventory179.T(exists?"Added":"Add")))InventoryLoadout163.SetTarget(layout,d.defName,5);
    GUI.enabled=true;NinjaTooltip167.Region(new Rect(0,y,w-108,36),d.description??d.LabelCap.ToString());
   }
   Widgets.EndScrollView();Text.Font=GameFont.Tiny;Widgets.Label(new Rect(0,r.height-24,r.width,24),CarryInventory179.T("Help"));Text.Font=GameFont.Small;
  }
 }
}
