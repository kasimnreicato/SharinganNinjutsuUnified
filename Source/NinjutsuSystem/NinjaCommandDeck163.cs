using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public sealed class DeckPreference163 : IExposable {
        public string key,folder; public bool favorite,pinned;
        public void ExposeData(){Scribe_Values.Look(ref key,"key");Scribe_Values.Look(ref folder,"folder");Scribe_Values.Look(ref favorite,"favorite");Scribe_Values.Look(ref pinned,"pinned");}
    }
    public sealed class DeckLayout163 : IExposable {
        public Pawn pawn;public List<string> folders=new List<string>();public List<string> hiddenTabs=new List<string>();
        public List<CarryTarget179> carryItems;
        public int smokeTarget=10,flashTarget=10,tagTarget=10;public bool autoRestock=true;public bool panelOpen;public List<DeckPreference163> items=new List<DeckPreference163>();
        public DeckPreference163 Item(string key){var p=items.FirstOrDefault(x=>x.key==key);if(p==null){p=new DeckPreference163{key=key};items.Add(p);}return p;}
        public void RememberClosed(){panelOpen=false;}
        public bool AddFolder(string name){name=(name??"").Trim();if(name.Length==0||name.Length>24||folders.Contains(name))return false;folders.Add(name);return true;}
        public void RemoveFolder(string name){folders.Remove(name);foreach(var i in items.Where(i=>i.folder==name))i.folder=null;}
        public void Move(string key,string before){var a=Item(key);if(key==before)return;items.Remove(a);int at=items.FindIndex(x=>x.key==before);if(at<0)items.Add(a);else items.Insert(at,a);}
        public void ExposeData(){
            if(Scribe.mode==LoadSaveMode.Saving)InventoryLoadout163.Items(this);
            Scribe_Collections.Look(ref carryItems,"carryItems179",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)InventoryLoadout163.Normalize(this);
            Scribe_Collections.Look(ref hiddenTabs,"hiddenTabs",LookMode.Value);Scribe_Values.Look(ref smokeTarget,"smokeTarget",10);Scribe_Values.Look(ref flashTarget,"flashTarget",10);Scribe_Values.Look(ref tagTarget,"tagTarget",10);Scribe_Values.Look(ref autoRestock,"autoRestock",true);Scribe_Values.Look(ref panelOpen,"panelOpen164",false);
            Scribe_References.Look(ref pawn,"pawn");Scribe_Collections.Look(ref folders,"folders",LookMode.Value);Scribe_Collections.Look(ref items,"items",LookMode.Deep);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){folders??=new List<string>();hiddenTabs??=new List<string>();smokeTarget=Mathf.Clamp(smokeTarget,0,100);flashTarget=Mathf.Clamp(flashTarget,0,100);tagTarget=Mathf.Clamp(tagTarget,0,100);items??=new List<DeckPreference163>();items.RemoveAll(x=>x==null||x.key==null);}
        }
    }
    public sealed class GameComponent_CommandDeck163 : GameComponent {
        public List<DeckLayout163> layouts=new List<DeckLayout163>();public float x=-1,y=-1,width=760,height=620;
        public GameComponent_CommandDeck163(Game game){}
        public static GameComponent_CommandDeck163 Current=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_CommandDeck163>(Verse.Current.Game));
        public DeckLayout163 Layout(Pawn p){var l=layouts.FirstOrDefault(v=>v.pawn==p);if(l==null){l=new DeckLayout163{pawn=p};layouts.Add(l);}return l;}
        public override void GameComponentUpdate(){
            if(Verse.Current.ProgramState==ProgramState.Playing&&!LongEventHandler.ShouldWaitForEvent)NinjaCommandDeck163.SyncSelection();
        }
        public override void ExposeData(){
            Scribe_Collections.Look(ref layouts,"ninjaCommandLayouts163",LookMode.Deep);
            Scribe_Values.Look(ref x,"commandDeckX163",-1);Scribe_Values.Look(ref y,"commandDeckY163",-1);
            Scribe_Values.Look(ref width,"commandDeckWidth163",760);Scribe_Values.Look(ref height,"commandDeckHeight163",620);
            if(Scribe.mode==LoadSaveMode.PostLoadInit){layouts??=new List<DeckLayout163>();layouts.RemoveAll(l=>l?.pawn==null);if(float.IsNaN(width)||float.IsInfinity(width))width=760;if(float.IsNaN(height)||float.IsInfinity(height))height=620;if(float.IsNaN(x)||float.IsInfinity(x))x=-1;if(float.IsNaN(y)||float.IsInfinity(y))y=-1;}
        }
    }
    public sealed class DeckAction163:Command_Action {public string countLabel;public override string TopRightLabel=>countLabel;protected override bool DoTooltip=>Find.WindowStack.FloatMenu==null;}
    public sealed class DeckEntry163 {
        public string key,category;public Command command;public Thing item;public int count;
        public string Label=>command.defaultLabel??command.LabelCap.ToString();
    }
    public sealed class DeckSummon163 {
        public Pawn animal; public string status,unavailable,growth;public float cost;public Action summon,recall,release;
    }
    public static class NinjaCommandDeck163 {
        [ThreadStatic]static bool collecting;
        public static bool InPanel=>collecting;
        public static Func<Pawn,IEnumerable<DeckSummon163>> Summons;
        public static Func<Pawn,string,IEnumerable<FloatMenuOption>> SkillOptions186;
        public static bool Enabled(Pawn p)=>p?.Faction==Faction.OfPlayer&&p.RaceProps.Humanlike&&!p.Dead;
        public static string T(string key)=>("NDK_"+key).Translate();
        static bool AssemblyOwned(Type type)=>type!=null&&(type.Assembly==typeof(NinjaCommandDeck163).Assembly||type.Assembly.GetName().Name=="SharinganCybernetics");
        static bool CallbackOwned(Delegate action)=>action!=null&&AssemblyOwned(action.Method.DeclaringType);
        public static bool Owned(Gizmo g){
            if(g is Command_Ability ca)return ca.Ability?.def?.defName?.StartsWith("NS_")==true||ca.Ability?.def?.defName?.StartsWith("SC_")==true;
            return AssemblyOwned(g.GetType())||g is Command_Action a&&CallbackOwned(a.action)||g is Command_Toggle t&&CallbackOwned(t.toggleAction);
        }
        public static List<Gizmo> Raw(Pawn p){bool old=collecting;collecting=true;try{return p.GetGizmos().ToList();}finally{collecting=old;}}
        public static string Key(Command c){
            if(c is Command_Ability a)return "a:"+a.Ability.def.defName;
            if(c is Command_EdoTensei e)return "a:"+e.Art.def.defName;
            if(c is Command_EdoRelease release)return "a:"+release.Art.def.defName;
            return "c:"+c.GetType().FullName+":"+c.defaultLabel;
        }
        public static string Category(Command c){
            Ability a=(c as Command_Ability)?.Ability??(c as Command_EdoTensei)?.Art??(c as Command_EdoRelease)?.Art;
            string id=a?.def.defName??"";
            if(c.GetType().Name.StartsWith("Command_Raijin"))return "Tools";
            if(id.StartsWith("SC_")&&!ChakraAffinityUtility.IsTaijutsu(id)&&!id.Contains("Wood")&&!id.Contains("FlyingRaijin"))return "Eyes";
            if(ChakraAffinityUtility.IsTaijutsu(id)||id.Contains("EightGate"))return "Body";
            if(id.Contains("Summon")||id.Contains("Clone"))return "SummonSkills";
            return a!=null?"Arts":"Switches";
        }
        public static List<DeckEntry163> Entries(Pawn p){
            var list=new List<DeckEntry163>();
            foreach(var c in Raw(p).OfType<Command>().Where(Owned)){
                if(c is DeckLauncher163||c is DeckPinned163||c is Command_PlaceCustody174)continue;
                var action=c as Command_Action;
                if(action?.action?.Method.DeclaringType?.FullName?.Contains("NinjaInventoryTools")==true)continue;
                Command use=c;
                if(c is Command_Ability art&&NinjutsuGroupCastUtility.IsNinjutsu(art.Ability))
                    use=new Command_NinjutsuGroupCast(art.Ability,p,true){defaultLabel=c.defaultLabel,defaultDesc=c.defaultDesc,icon=c.icon};
                list.Add(new DeckEntry163{key=Key(c),category=Category(c),command=use});
            }
            foreach(var group in NinjaInventoryTools.Held(p).Where(t=>t!=null&&!t.Destroyed&&(NinjaInventoryTools.IsTool(t)||t.def.IsWeapon&&t.def.ingestible==null&&t.TryGetComp<CompEquippable>()!=null)).GroupBy(t=>t.def)){
                Thing item=group.First();bool tool=NinjaInventoryTools.IsTool(item);
                var command=tool?NinjaInventoryTools.CommandFor(p,item):WeaponCommand(p,item);
                list.Add(new DeckEntry163{key=(tool?"t:":"e:")+item.def.defName,category="Tools",command=command,item=item,count=group.Sum(t=>t.stackCount)});
            }
            return list.GroupBy(e=>e.key).Select(g=>g.First()).ToList();
        }
        public static bool Equip(Pawn p,ThingWithComps weapon){
            if(!Enabled(p)||!p.Spawned||p.Downed||p.InMentalState||weapon==null||weapon.Destroyed||!weapon.def.IsWeapon||weapon.TryGetComp<CompEquippable>()==null)return false;
            if(p.equipment.Primary==weapon)return true;
            if(weapon.holdingOwner!=p.inventory?.innerContainer||PuppetGear235.WouldReplace(p,weapon))return false;
            var old=p.equipment.Primary;
            if(old!=null){p.equipment.Remove(old);if(!KunaiStacks230.AddSeparately(p.inventory.innerContainer,old)){p.equipment.AddEquipment(old);return false;}}
            if(weapon.stackCount>1)weapon=(ThingWithComps)weapon.SplitOff(1);else p.inventory.innerContainer.Remove(weapon);
            try{p.equipment.AddEquipment(weapon);return true;}
            catch{if(!p.equipment.AllEquipmentListForReading.Contains(weapon)&&weapon.holdingOwner==null)KunaiStacks230.AddSeparately(p.inventory.innerContainer,weapon);if(old!=null&&old.holdingOwner==p.inventory.innerContainer){p.inventory.innerContainer.Remove(old);p.equipment.AddEquipment(old);}throw;}
        }
        static Command_Action WeaponCommand(Pawn p,Thing item){
            bool equipped=p.equipment?.Primary==item;
            var c=new DeckAction163{defaultLabel=(equipped?T("AttackWith"):T("Equip"))+" "+item.def.LabelCap,defaultDesc=item.def.description,icon=item.def.uiIcon,
                action=()=>{
                    if(!Enabled(p)||!p.Spawned||p.Downed||p.InMentalState||item.Destroyed)return;
                    if(p.equipment.Primary!=item){if(!Equip(p,item as ThingWithComps))Messages.Message(T("Unavailable"),MessageTypeDefOf.RejectInput,false);return;}
                    Find.Targeter.BeginTargeting(TargetingParameters.ForAttackAny(),target=>{
                        if(p.equipment.Primary!=item||p.Downed||item.Destroyed)return;
                        p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(item.def.IsRangedWeapon?JobDefOf.AttackStatic:JobDefOf.AttackMelee,target));
                    },caster:p);
                }};
            if(!p.Spawned||p.Downed||p.InMentalState)c.Disable(T("Unavailable"));else if(!equipped&&PuppetGear235.WouldReplace(p,item))c.Disable(NinjaLocalization.T("NS_PuppetGearLocked235"));return c;
        }
        public static List<Pawn> Selected()=>Find.Selector?.SelectedObjects.OfType<Pawn>().Where(p=>Enabled(p)&&p.Spawned&&p.Map==Find.CurrentMap).Distinct().ToList()??new List<Pawn>();
        public static void SyncSelection(){
            var state=GameComponent_CommandDeck163.Current;if(state==null||Find.WindowStack==null)return;
            var selected=Selected();var old=Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().FirstOrDefault();
            Pawn next=old!=null&&selected.Contains(old.Pawn)?old.Pawn:
                selected.FirstOrDefault(p=>state.Layout(p).panelOpen)??selected.FirstOrDefault();
            if(next==null||!state.Layout(next).panelOpen){old?.Suspend();return;}
            if(old==null)Find.WindowStack.Add(new Window_NinjaDeck163(next));else if(old.Pawn!=next)old.SetPawn(next);
        }
        public static void Open(Pawn p){
            if(!Enabled(p))return;
            GameComponent_CommandDeck163.Current.Layout(p).panelOpen=true;
            var old=Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().FirstOrDefault();
            if(old!=null)old.SetPawn(p);else Find.WindowStack.Add(new Window_NinjaDeck163(p));
        }
        public static List<FloatMenuOption> PawnOptions()=>Selected().Select(p=>new FloatMenuOption(p.LabelShortCap,()=>Open(p))).ToList();
        public static void Configure(Pawn p,DeckEntry163 e){
            var l=GameComponent_CommandDeck163.Current.Layout(p);var pref=l.Item(e.key);
            var options=new List<FloatMenuOption>{
                new FloatMenuOption(T(pref.pinned?"Unpin":"Pin"),()=>pref.pinned=!pref.pinned),
                new FloatMenuOption(T(pref.favorite?"Unfavorite":"Favorite"),()=>pref.favorite=!pref.favorite),
                new FloatMenuOption(T("DefaultFolder"),()=>pref.folder=null)
            };
            options.AddRange(l.folders.Select(f=>new FloatMenuOption(T("MoveTo")+" "+f,()=>pref.folder=f)));
            if(e.command is Command_Ability a){
                if(SkillOptions186!=null)foreach(var provider in SkillOptions186.GetInvocationList().Cast<Func<Pawn,string,IEnumerable<FloatMenuOption>>>()){
                    var extra=provider(p,a.Ability.def.defName);if(extra!=null)options.AddRange(extra);
                }
                if(NinjutsuCastLevel.Applies(a.Ability.def.defName))options.Add(new FloatMenuOption(T("DefaultLevel")+" "+NinjutsuCastLevel.BaseLevel(p,a.Ability.def.defName),()=>NinjutsuCastLevel.Open(a.Ability,()=>{},true)));
                options.Add(new FloatMenuOption(T("SkillInfo"),()=>Find.WindowStack.Add(new Dialog_InfoCard(a.Ability.def))));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
        public static IEnumerable<Gizmo> Fold(Pawn p,IEnumerable<Gizmo> source){
            var all=source.ToList();if(collecting||!Enabled(p))return all;
            var kept=all.Where(g=>!Owned(g)||g is Command_PlaceCustody174).ToList();
            kept.Add(new DeckLauncher163(p));
            if(Selected().Count<2){
                var layout=GameComponent_CommandDeck163.Current?.Layout(p);
                if(layout!=null){
                    var pinned=Entries(p).Where(e=>layout.Item(e.key).pinned).ToList();
                    // Count only visible technique commands, not all learned arts,
                    // resource meters, tools or the deck launcher. Native layout
                    // may compact these only after the eleventh pinned technique.
                    bool compact=pinned.Count(e=>e.key?.StartsWith("a:",StringComparison.Ordinal)==true)>10;
                    foreach(var e in pinned)kept.Add(new DeckPinned163(p,e){
                        shrinkable=compact&&e.key?.StartsWith("a:",StringComparison.Ordinal)==true});
                }
                kept.AddRange(NinjaResourcePins185.Pinned(p,all));
            }
            return kept;
        }
    }
    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    public static class CommandDeckPatch163 {
        [HarmonyPriority(int.MinValue)]
        public static void Postfix(Pawn __instance,ref IEnumerable<Gizmo> __result){if(__result!=null)__result=NinjaCommandDeck163.Fold(__instance,__result);}
    }
    public sealed class DeckLauncher163 : Command_Action {
        public readonly Pawn pawn;
        public DeckLauncher163(Pawn p){pawn=p;defaultLabel=NinjaCommandDeck163.T("Title");defaultDesc=NinjaCommandDeck163.T("OpenHelp");icon=ContentFinder<Texture2D>.Get("UI/Abilities/SkipChaosMass",false)??TexButton.Info;Order=-100;shrinkable=false;alsoClickIfOtherInGroupClicked=false;action=()=>NinjaCommandDeck163.Open(pawn);}
        public override GizmoResult GizmoOnGUIShrunk(Vector2 at,float size,GizmoRenderParms parms)=>ResponsiveNinjaCommands.Draw(this,new Rect(at.x,at.y,size,size),true,parms);
        public override bool GroupsWith(Gizmo other)=>other is DeckLauncher163;
        public override bool InheritInteractionsFrom(Gizmo other)=>false;
        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions=>NinjaCommandDeck163.PawnOptions();
    }
    public sealed class DeckPinned163 : Command {
        readonly Pawn pawn;readonly DeckEntry163 entry;
        public DeckPinned163(Pawn p,DeckEntry163 e){pawn=p;entry=e;defaultLabel=e.Label;defaultDesc=e.command.defaultDesc;icon=e.command.icon;shrinkable=false;alsoClickIfOtherInGroupClicked=false;}
        public override bool GroupsWith(Gizmo other)=>false;
        public override IEnumerable<FloatMenuOption> RightClickFloatMenuOptions{
            get{
                var list=new List<FloatMenuOption>{new FloatMenuOption(NinjaCommandDeck163.T("Unpin"),()=>GameComponent_CommandDeck163.Current.Layout(pawn).Item(entry.key).pinned=false)};
                if(entry.command is Command_Ability a&&NinjutsuCastLevel.Applies(a.Ability.def.defName))list.Add(new FloatMenuOption(NinjaCommandDeck163.T("DefaultLevel")+" "+NinjutsuCastLevel.BaseLevel(pawn,a.Ability.def.defName),()=>NinjutsuCastLevel.Open(a.Ability,()=>{},true)));
                if(entry.command is Command_Ability ability){var extra=NinjaCommandDeck163.SkillOptions186?.Invoke(pawn,ability.Ability.def.defName);if(extra!=null)list.AddRange(extra);}
                return list;
            }
        }
        public override GizmoResult GizmoOnGUI(Vector2 at,float maxWidth,GizmoRenderParms parms){
            return DrawAt(new Rect(at.x,at.y,75,75),false,parms);
        }
        public override GizmoResult GizmoOnGUIShrunk(Vector2 at,float size,GizmoRenderParms parms)=>DrawAt(new Rect(at.x,at.y,size,size),true,parms);
        GizmoResult DrawAt(Rect tile,bool textOnly,GizmoRenderParms parms){
            if(Event.current.rawType==EventType.MouseDown&&Event.current.button==1&&Mouse.IsOver(tile)){
                Find.WindowStack.Add(new FloatMenu(RightClickFloatMenuOptions.ToList()));Event.current.Use();return new GizmoResult(GizmoState.Clear);
            }
            var result=ResponsiveNinjaCommands.Draw(entry.command,tile,textOnly,parms);
            if(result.State==GizmoState.OpenedFloatMenu){Find.WindowStack.Add(new FloatMenu(RightClickFloatMenuOptions.ToList()));return new GizmoResult(GizmoState.Clear);}
            return result;
        }
        public override void ProcessInput(Event ev){if(NinjaCommandDeck163.Enabled(pawn)&&pawn.Spawned)entry.command.ProcessInput(ev);}
    }
    public sealed class Window_NinjaDeck163 : Window {
        public Pawn Pawn{get;private set;}
        public string Tab="All";
        public bool Organize;
        string search="",dragKey;
        Vector2 scroll,tabsScroll;
        bool showStats,suspending; Vector2 pendingMove;
#if RIMWORLD_1_7
        bool moving,resizing; Vector2 dragAt,resizeAt,pendingResize;
        static readonly Func<Event,EventType> ResizeEventType=MakeResizeEventType();
        static Func<Event,EventType> MakeResizeEventType(){
            if(AccessTools.Field(typeof(Event),"originalType")==null)return ev=>ev.rawType;
            var read=AccessTools.FieldRefAccess<Event,EventType>("originalType");return ev=>read(ev);
        }
#endif
        int cachedFrame=-1;List<DeckEntry163> entries=new List<DeckEntry163>();
        static readonly string[] Tabs={"Favorites","All","Arts","Body","Eyes","Switches","Tools","Summons","Mentors"};
        static string T(string k)=>NinjaCommandDeck163.T(k);
        protected override float Margin=>12;
        public override Vector2 InitialSize=>new Vector2(GameComponent_CommandDeck163.Current?.width??760,GameComponent_CommandDeck163.Current?.height??620);
        public Window_NinjaDeck163(Pawn pawn){
            Pawn=pawn;doCloseX=true;
#if RIMWORLD_1_7
            draggable=false;resizeable=false;
#else
            draggable=true;resizeable=true;
#endif
            forcePause=false;preventCameraMotion=false;
            absorbInputAroundWindow=false;closeOnClickedOutside=false;closeOnAccept=false;drawShadow=false;layer=WindowLayer.GameUI;
        }
        public override void PreOpen(){
            base.PreOpen();var s=GameComponent_CommandDeck163.Current;if(s==null)return;
            float w=Mathf.Clamp(s.width,520,Mathf.Max(520,UI.screenWidth)),h=Mathf.Clamp(s.height,380,Mathf.Max(380,UI.screenHeight-90));
            windowRect=new Rect(s.x<0?UI.screenWidth-w-30:s.x,s.y<0?50:s.y,w,h);Clamp();
        }
        void Clamp(){
            float minimumHeight = showStats ? 470f : 380f;
            float maximumHeight = Mathf.Max(380f, UI.screenHeight - 60f);
            windowRect.width=Mathf.Clamp(windowRect.width,Mathf.Min(520,UI.screenWidth),UI.screenWidth);
            windowRect.height=Mathf.Clamp(windowRect.height,Mathf.Min(minimumHeight,maximumHeight),maximumHeight);
            windowRect.x=Mathf.Clamp(windowRect.x,0,Mathf.Max(0,UI.screenWidth-windowRect.width));
            windowRect.y=Mathf.Clamp(windowRect.y,0,Mathf.Max(0,UI.screenHeight-windowRect.height));
        }
        void ApplyPendingBounds(){
#if RIMWORLD_1_7
            if(pendingResize!=Vector2.zero){windowRect.size+=pendingResize;pendingResize=Vector2.zero;Clamp();Store();}
#endif
            if(pendingMove==Vector2.zero)return;
            windowRect.position+=pendingMove;pendingMove=Vector2.zero;Clamp();Store();
        }
        public override void WindowOnGUI(){
#if RIMWORLD_1_7
            ResizeInput();
#endif
            // 1.7 defers GUI.Window callbacks; keep their movement until the
            // next pass. 1.6 invokes them synchronously, so also apply after.
            ApplyPendingBounds();base.WindowOnGUI();ApplyPendingBounds();Store();
        }
#if RIMWORLD_1_7
        void ResizeInput(){
            // 1.7 dispatches GUI.Window input before this pass and Event.Use()
            // also changes rawType. originalType retains the pointer event.
            var ev=Event.current;var type=ResizeEventType(ev);var at=ev.mousePosition;
            var handle=new Rect(windowRect.xMax-Margin-20,windowRect.yMax-Margin-20,20,20);
            if(type==EventType.MouseDown&&ev.button==0&&handle.Contains(at)&&
                !Find.WindowStack.Windows.Any(w=>w!=this&&w.layer>=WindowLayer.Dialog&&(w.absorbInputAroundWindow||w.windowRect.Contains(at)))){
                resizing=true;resizeAt=at;ev.Use();
            }
            if(resizing&&(type==EventType.MouseDrag||type==EventType.MouseUp||type==EventType.Repaint)){
                pendingResize+=at-resizeAt;resizeAt=at;
                if(type==EventType.MouseUp||type==EventType.Repaint&&!Input.GetMouseButton(0))resizing=false;
                if(type!=EventType.Repaint)ev.Use();
            }
        }
#endif
        public void Suspend(){suspending=true;try{Close(false);}finally{suspending=false;}}
        public override void PostClose(){Store();if(!suspending&&Pawn!=null)GameComponent_CommandDeck163.Current?.Layout(Pawn).RememberClosed();base.PostClose();}
        void Store(){var s=GameComponent_CommandDeck163.Current;if(s==null)return;s.x=windowRect.x;s.y=windowRect.y;s.width=windowRect.width;s.height=windowRect.height;}
        public void SetPawn(Pawn pawn){Pawn=pawn;cachedFrame=-1;scroll=Vector2.zero;dragKey=null;}
        public List<DeckEntry163> LiveEntries(){
            if(cachedFrame!=Time.frameCount){cachedFrame=Time.frameCount;entries=NinjaCommandDeck163.Entries(Pawn);}
            return entries;
        }
        void ResetScroll(){scroll=Vector2.zero;}
        public override void DoWindowContents(Rect r){
            Clamp();Store();
#if RIMWORLD_1_7
            var ev=Event.current;var inputType=ev.rawType;
            Rect resizeHandle=new Rect(r.width-20,r.height-20,20,20);
            if((inputType==EventType.MouseDown||inputType==EventType.MouseUp)&&NinjutsuSystem.NinjaLaunchArguments216.Passed("deck163trace")&&CommandDeckTestBoot163.Allowed)
                Log.Message("[DECK163 INPUT] "+ev.type+"/"+inputType+" local="+ev.mousePosition+" global="+UI.MousePositionOnUIInverted+" rect="+windowRect);

            if(inputType==EventType.MouseDown&&ev.button==0&&new Rect(0,0,r.width-205,32).Contains(ev.mousePosition)){
                moving=true;dragAt=UI.MousePositionOnUIInverted;ev.Use();
            }
            if(moving&&(inputType==EventType.MouseDrag||inputType==EventType.MouseUp||inputType==EventType.Repaint)){
                var at=UI.MousePositionOnUIInverted;pendingMove=at-dragAt;dragAt=at;
                if(inputType==EventType.MouseUp||inputType==EventType.Repaint&&!Input.GetMouseButton(0))moving=false;
                if(inputType!=EventType.Repaint)ev.Use();
            }
#endif
            if(Pawn==null||Pawn.Dead||!NinjaCommandDeck163.Enabled(Pawn)){Widgets.Label(r,T("Unavailable"));return;}
            var chosen=NinjaCommandDeck163.Selected();if(!chosen.Contains(Pawn))return;
            Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,r.width-190,30),T("Title"));Text.Font=GameFont.Small;
            if(Widgets.ButtonText(new Rect(r.width-188,0,148,28),Pawn.LabelShortCap+" ▾")){
                var options=NinjaCommandDeck163.PawnOptions();if(options.Count==0)options.Add(new FloatMenuOption(Pawn.LabelShortCap,()=>{}));Find.WindowStack.Add(new FloatMenu(options));
            }
            new Gizmo_NinjaResources(Pawn,true).GizmoOnGUI(new Vector2(0,38),240,new GizmoRenderParms());
            float extraX=248;
            foreach(var g in NinjaCommandDeck163.Raw(Pawn).Where(g=>!(g is Command)&&!(g is Gizmo_NinjaResources)&&NinjaCommandDeck163.Owned(g))){
                float width=g.GetWidth(r.width);if(extraX+width>r.width)break;
                string key=NinjaResourcePins185.KeyFor(g);
                var resource=key!=null?new DeckResourcePin185(Pawn,key,g):g;
                resource.GizmoOnGUI(new Vector2(extraX,38),width,new GizmoRenderParms());extraX+=width+8;
            }
            float y=119;
            var chakra=ChakraUtility.Comp(Pawn);
            int known=Pawn.abilities?.AllAbilitiesForReading.Count(a=>a.def.defName.StartsWith("NS_")||a.def.defName.StartsWith("SC_"))??0;
            Widgets.Label(new Rect(0,y,r.width-230,27),"NDK_TrainingLine".Translate(known,chakra?.TrainedToday.ToString("0.0")??"0",NinjaResearch156.TrainingLimit(Pawn)));
            if(Widgets.ButtonText(new Rect(r.width-224,y,106,26),T("Training")))DailyTraining.Open(Pawn);
            if(Widgets.ButtonText(new Rect(r.width-112,y,112,26),showStats?T("Collapse"):T("Details")))showStats=!showStats;
            y+=30;
            if(showStats){
                NinjaAttributeCards.Draw(new Rect(0,y,r.width,NinjaAttributeCards.Height), Pawn, ID);
                y += NinjaAttributeCards.Height + 8f;
            }
            float tabsHeight=42;
            var layout=GameComponent_CommandDeck163.Current.Layout(Pawn);
            var keys=Tabs.Where(k=>!layout.hiddenTabs.Contains(k)).Concat(layout.folders.Select(f=>"folder:"+f)).ToList();
            var tabsRect=new Rect(0,y,r.width,42);var tabsView=new Rect(0,0,Mathf.Max(r.width-16,keys.Sum(k=>Mathf.Max(66,Text.CalcSize(k.StartsWith("folder:")?k.Substring(7):T(k)).x+25))),24);
            string contextKey=null;Widgets.BeginScrollView(tabsRect,ref tabsScroll,tabsView);float tx=0;
            foreach(var key in keys){
                string label=key.StartsWith("folder:")?key.Substring(7):T(key);float tw=Mathf.Max(66,Text.CalcSize(label).x+25);Rect at=new Rect(tx,0,tw-3,24);
                if(Tab==key)Widgets.DrawHighlightSelected(at);
                // Capture right click before ButtonText consumes its event. Open the
                // menu only after leaving the scroll view's coordinate/input scope.
                if(Event.current.rawType==EventType.MouseDown&&Event.current.button==1&&Mouse.IsOver(at)){
                    contextKey=key;Event.current.Use();
                }else if(dragKey!=null&&Event.current.rawType==EventType.MouseUp&&Mouse.IsOver(at)){
                    layout.Item(dragKey).folder=key.StartsWith("folder:")?key.Substring(7):null;
                    if(key=="Favorites")layout.Item(dragKey).favorite=true;
                    dragKey=null;Event.current.Use();Tab=key;ResetScroll();
                }else if(Widgets.ButtonText(at,label)){Tab=key;ResetScroll();}
                tx+=tw;
            }
            Widgets.EndScrollView();y+=tabsHeight+2;
            if(contextKey!=null){
                if(contextKey.StartsWith("folder:"))Find.WindowStack.Add(new FloatMenu(FolderOptions(layout,contextKey.Substring(7))));
                else{string hidden=contextKey;Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>{new FloatMenuOption(T("HideCategory"),()=>{if(!layout.hiddenTabs.Contains(hidden))layout.hiddenTabs.Add(hidden);if(Tab==hidden)Tab="All";ResetScroll();})}));}
            }
            search=Widgets.TextField(new Rect(0,y,Mathf.Max(100,r.width-320),28),search);
            if(Widgets.ButtonText(new Rect(r.width-314,y,70,28),T("Categories")))Categories(layout);
            if(Widgets.ButtonText(new Rect(r.width-238,y,112,28),Organize?"✓ "+T("Done"):T("Organize"))){Organize=!Organize;dragKey=null;}
            if(Widgets.ButtonText(new Rect(r.width-120,y,120,28),"+ "+T("Folder")))Find.WindowStack.Add(new Dialog_DeckFolder163(layout,null));
            y+=34;
            Rect area=new Rect(0,y,r.width,r.height-y-26);
            if (area.height <= 0f) return;
            if(Tab=="Mentors")MentorTraining175.Draw(area,Pawn,ref scroll);
            else if(Tab=="Summons")DrawSummons(area);
            else DrawEntries(area,layout);
            Text.Font=GameFont.Tiny;Widgets.Label(new Rect(0,r.height-22,r.width-16,22),T(Organize?"DragHelp":"Help"));Text.Font=GameFont.Small;
#if RIMWORLD_1_7
            Widgets.DrawTextureFitted(resizeHandle,TexUI.WinExpandWidget,1f);
#endif
            if(dragKey!=null){var entry=LiveEntries().FirstOrDefault(e=>e.key==dragKey);if(entry?.command.icon!=null)GUI.DrawTexture(new Rect(Event.current.mousePosition.x+10,Event.current.mousePosition.y+10,42,42),entry.command.icon);if(Event.current.rawType==EventType.MouseUp){dragKey=null;Event.current.Use();}}
        }
        public void SelectTab(string tab){Tab=tab;ResetScroll();}
        public List<FloatMenuOption> FolderOptions(DeckLayout163 l,string folder)=>new List<FloatMenuOption>{
            new FloatMenuOption(T("RenameFolder")+" · "+folder,()=>Find.WindowStack.Add(new Dialog_DeckFolder163(l,folder))),
            new FloatMenuOption(T("RemoveFolder")+" · "+folder,()=>{l.RemoveFolder(folder);if(Tab=="folder:"+folder)Tab="All";dragKey=null;ResetScroll();})
        };
        public List<FloatMenuOption> CategoryOptions(DeckLayout163 l){
            var options=Tabs.Select(key=>new FloatMenuOption((l.hiddenTabs.Contains(key)?"+ ":"✓ ")+T(key),()=>{
                if(l.hiddenTabs.Contains(key))l.hiddenTabs.Remove(key);else l.hiddenTabs.Add(key);
                if(Tab==key&&l.hiddenTabs.Contains(key))Tab="All";ResetScroll();
            })).ToList();
            options.Add(new FloatMenuOption(T("RestoreCategories"),()=>l.hiddenTabs.Clear()));
            foreach(string folder in l.folders.ToList())options.AddRange(FolderOptions(l,folder));
            return options;
        }
        void Categories(DeckLayout163 l)=>Find.WindowStack.Add(new FloatMenu(CategoryOptions(l)));
        Vector2 loadoutScroll;
        readonly Dictionary<string,string> targetBuffers179=new Dictionary<string,string>();
        void DrawLoadout(Rect area,DeckLayout163 l){
            var entries=InventoryLoadout163.Items(l).ToList();
            Widgets.Label(new Rect(0,area.y,area.width-150,26),CarryInventory179.T("Title"));
            if(Widgets.ButtonText(new Rect(area.width-142,area.y,142,26),"+ "+CarryInventory179.T("Add")))Find.WindowStack.Add(new Dialog_CarryItems179(Pawn,l));
            var listRect=new Rect(0,area.y+30,area.width,96);
            Widgets.BeginScrollView(listRect,ref loadoutScroll,new Rect(0,0,area.width-18,Mathf.Max(95,entries.Count*32)));
            if(entries.Count==0)Widgets.Label(new Rect(0,0,area.width-25,60),CarryInventory179.T("Empty"));
            for(int i=0;i<entries.Count;i++){
                var e=entries[i];var def=e.Def;float y=i*32;float w=area.width-20;
                if(def==null)continue;
                Widgets.DefIcon(new Rect(0,y+2,26,26),def);
                Widgets.Label(new Rect(32,y+2,w-240,28),def.LabelCap);
                Text.Font=GameFont.Tiny;Widgets.Label(new Rect(w-202,y+4,52,24),InventoryLoadout163.Count(Pawn,e.id)+" /");Text.Font=GameFont.Small;
                string bufferKey=Pawn.GetUniqueLoadID()+":"+e.id;
                int target=e.count;string buffer;if(!targetBuffers179.TryGetValue(bufferKey,out buffer))buffer=target.ToString();
                Widgets.TextFieldNumeric(new Rect(w-150,y+2,57,26),ref target,ref buffer,0,9999);targetBuffers179[bufferKey]=buffer;
                if(target!=e.count)InventoryLoadout163.SetTarget(l,e.id,target);
                int step=Event.current.shift?10:1;
                if(Widgets.ButtonText(new Rect(w-88,y+2,25,26),"−")){InventoryLoadout163.SetTarget(l,e.id,e.count-step);targetBuffers179.Remove(bufferKey);}
                if(Widgets.ButtonText(new Rect(w-60,y+2,25,26),"+")){InventoryLoadout163.SetTarget(l,e.id,e.count+step);targetBuffers179.Remove(bufferKey);}
                if(Widgets.ButtonText(new Rect(w-30,y+2,28,26),"×")){InventoryLoadout163.Remove(l,e.id);targetBuffers179.Remove(bufferKey);}
                NinjaTooltip167.Region(new Rect(0,y,w-210,30),def.description??def.LabelCap.ToString());
            }
            Widgets.EndScrollView();
            Widgets.CheckboxLabeled(new Rect(0,area.y+132,Mathf.Min(230,area.width-120),26),T("AutoRestock"),ref l.autoRestock);
            if(Widgets.ButtonText(new Rect(area.width-115,area.y+132,115,26),T("RestockNow")))InventoryLoadout163.Request(Pawn);
        }
        void DrawEntries(Rect area,DeckLayout163 layout){
            var list=LiveEntries().Where(e=>{
                var pref=layout.Item(e.key);
                bool match=Tab=="All"||Tab=="Favorites"&&pref.favorite||Tab.StartsWith("folder:")&&pref.folder==Tab.Substring(7)||Tab==e.category||Tab=="Arts"&&e.category=="SummonSkills";
                return match&&(string.IsNullOrEmpty(search)||e.Label.IndexOf(search,StringComparison.CurrentCultureIgnoreCase)>=0);
            }).OrderBy(e=>layout.items.IndexOf(layout.Item(e.key))).ToList();
            bool tools = Tab == "Tools";
            if (list.Count == 0 && !tools) { Widgets.Label(area, T("Empty")); return; }
            float listTop = tools ? 164f : 0f;
            var grid=ResponsiveNinjaCommands.Fit(area.width-18,area.height-listTop,list.Count,Organize);
            float listHeight = list.Count > 0 ? grid.ContentHeight : 28f;
            var view=new Rect(0,0,area.width-18,Mathf.Max(area.height-1,listTop+listHeight));
            scroll.y=Mathf.Clamp(scroll.y,0,Mathf.Max(0,view.height-area.height));
            Widgets.BeginScrollView(area,ref scroll,view);
            if (tools) DrawLoadout(new Rect(0, 0, view.width, 160), layout);
            if (list.Count == 0) Widgets.Label(new Rect(0,listTop,view.width,28),T("NoTools"));
            for(int index=0;index<list.Count;index++){
                var e=list[index];var pref=layout.Item(e.key);Rect tile=grid.Tile(index,listTop);
                if(Mouse.IsOver(tile)&&Event.current.rawType==EventType.MouseDown&&Event.current.button==1){NinjaCommandDeck163.Configure(Pawn,e);Event.current.Use();}
                if(Organize){
                    Widgets.DrawBoxSolid(tile,new Color(.11f,.16f,.19f));if(!grid.TextOnly&&e.command.icon!=null)Widgets.DrawTextureFitted(tile.ContractedBy(7),e.command.icon,.86f);
                    if(grid.TextOnly){Text.Font=GameFont.Tiny;Text.Anchor=TextAnchor.MiddleCenter;Widgets.Label(tile,ResponsiveNinjaCommands.ShortName(e.Label,5));Text.Anchor=TextAnchor.UpperLeft;Text.Font=GameFont.Small;}
                    NinjaTooltip167.Region(tile,e.Label+"\n"+T("DragHelp"));
                    if(Mouse.IsOver(tile)&&Event.current.rawType==EventType.MouseDown&&Event.current.button==0){dragKey=e.key;Event.current.Use();}
                    if(dragKey!=null&&Mouse.IsOver(tile)&&Event.current.rawType==EventType.MouseUp){layout.Move(dragKey,e.key);dragKey=null;Event.current.Use();}
                    if(!grid.TextOnly){Text.Font=GameFont.Tiny;Widgets.Label(new Rect(tile.x,tile.yMax+1,grid.StepX-5,20),ResponsiveNinjaCommands.ShortName(e.Label,5));Text.Font=GameFont.Small;}
                }else{
                    var old=e.command.hotKey;e.command.hotKey=null;
                    GizmoResult result;
                    try{result=ResponsiveNinjaCommands.Draw(e.command,tile,grid.TextOnly,new GizmoRenderParms());}finally{e.command.hotKey=old;}
                    if(result.State==GizmoState.Interacted&&Pawn.Spawned)e.command.ProcessInput(result.InteractEvent);
                    else if(result.State==GizmoState.OpenedFloatMenu)NinjaCommandDeck163.Configure(Pawn,e);
                }
                Text.Font=GameFont.Tiny;
                string badge=(pref.favorite?"★ ":"")+(pref.pinned?"◆ ":"")+(e.count>0?"×"+e.count:"");
                if(e.item!=null&&Pawn.equipment?.Primary==e.item)badge+=" "+T("Equipped");
                if(!string.IsNullOrEmpty(badge)){
                    Rect badgeRect=new Rect(tile.x+2,tile.y+2,tile.width-4,grid.TextOnly?3:18);Widgets.DrawBoxSolid(badgeRect,new Color(.05f,.08f,.1f,.85f));if(!grid.TextOnly)Widgets.Label(badgeRect,badge);
                    else NinjaTooltip167.Region(tile,e.Label+"\n"+badge);
                }
                Text.Font=GameFont.Small;
            }
            Widgets.EndScrollView();
        }
        void DrawSummons(Rect area){
            if(Widgets.ButtonText(new Rect(area.x,area.y,150,28),AnimalContracts166.T("Sign")))AnimalContracts166.ChooseAnimal(Pawn);
            Text.Font=GameFont.Tiny;Widgets.Label(new Rect(area.x+160,area.y,area.width-160,30),AnimalContracts166.T("Help"));Text.Font=GameFont.Small;
            area.yMin+=36;
            var summons=NinjaCommandDeck163.Summons?.Invoke(Pawn)?.Where(s=>s.animal!=null).ToList()??new List<DeckSummon163>();
            if(summons.Count==0){Widgets.Label(area,AnimalContracts166.T("Empty"));return;}
            Widgets.BeginScrollView(area,ref scroll,new Rect(0,0,area.width-18,Mathf.Max(area.height-1,summons.Count*112)));
            float textWidth=Mathf.Max(100,area.width-260);
            for(int i=0;i<summons.Count;i++){
                var s=summons[i];float y=i*112;
                Widgets.ThingIcon(new Rect(0,y+5,50,50),s.animal);
                Widgets.Label(new Rect(56,y,textWidth,24),s.animal.LabelShortCap+" · "+s.status);
                Widgets.FillableBar(new Rect(56,y+29,textWidth,19),s.animal.health.summaryHealth.SummaryHealthPercent);
                Text.Font=GameFont.Tiny;Widgets.Label(new Rect(56,y+52,textWidth,22),AnimalContracts166.T("Cost",s.cost.ToString("0.##")));Widgets.Label(new Rect(56,y+75,area.width-80,23),s.growth??"");Text.Font=GameFont.Small;
                Action act=s.animal.Spawned?s.recall:s.summon;
                GUI.enabled=act!=null;if(Widgets.ButtonText(new Rect(area.width-185,y+14,80,30),T(s.animal.Spawned?"Recall":"Summon")))act?.Invoke();GUI.enabled=true;
                GUI.enabled=s.release!=null;if(Widgets.ButtonText(new Rect(area.width-99,y+14,80,30),AnimalContracts166.T("Release")))s.release?.Invoke();GUI.enabled=true;
                if(act==null&&!string.IsNullOrEmpty(s.unavailable))NinjaTooltip167.Region(new Rect(area.width-185,y+14,80,30),s.unavailable);
            }Widgets.EndScrollView();
        }
    }

    public sealed class Dialog_DeckFolder163 : Window {
        readonly DeckLayout163 layout;readonly string oldName;string name;
        public override Vector2 InitialSize=>new Vector2(370,160);
        public Dialog_DeckFolder163(DeckLayout163 l,string old){layout=l;oldName=old;name=old??"";doCloseX=true;absorbInputAroundWindow=true;}
        public override void DoWindowContents(Rect r){
            Widgets.Label(new Rect(0,0,r.width,27),NinjaCommandDeck163.T(oldName==null?"Folder":"RenameFolder"));
            name=Widgets.TextField(new Rect(0,34,r.width,28),name);
            if(Widgets.ButtonText(new Rect(0,72,r.width,28),NinjaCommandDeck163.T("Save"))){
                string text=(name??"").Trim();
                if(oldName==text){Close();return;}
                if(!layout.AddFolder(text)){Messages.Message(NinjaCommandDeck163.T("FolderInvalid"),MessageTypeDefOf.RejectInput,false);return;}
                if(oldName!=null){foreach(var p in layout.items.Where(p=>p.folder==oldName))p.folder=text;layout.folders.Remove(oldName);}
                Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().FirstOrDefault()?.SelectTab("folder:"+text);
                Close();
            }
        }
    }
}
