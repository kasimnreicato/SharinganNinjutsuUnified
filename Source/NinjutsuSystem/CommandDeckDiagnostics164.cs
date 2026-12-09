using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
namespace NinjutsuSystem {
 [StaticConstructorOnStartup]public static class CommandDeckTestBoot164 {
  static bool loading;
  public static bool Allowed=>GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/command-deck-164/playtest",StringComparison.OrdinalIgnoreCase)||GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/command-deck-165/playtest",StringComparison.OrdinalIgnoreCase);
  static bool Reload=>NinjutsuSystem.NinjaLaunchArguments216.Passed("deck164reload")||NinjutsuSystem.NinjaLaunchArguments216.Passed("deck164show")||NinjutsuSystem.NinjaLaunchArguments216.Passed("deck165folders")||NinjutsuSystem.NinjaLaunchArguments216.Passed("deck165tryout");
  static CommandDeckTestBoot164(){if(!Allowed||!Reload)return;var h=new Harmony("codex.deck164.isolated");
   h.Patch(AccessTools.Method(typeof(QuickStarter),"CheckQuickStart"),prefix:new HarmonyMethod(typeof(CommandDeckTestBoot164),nameof(Quick)));
   h.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(CommandDeckTestBoot164),nameof(Update)));
  }
  static bool Quick(ref bool __result){if(!Allowed||!Reload)return true;__result=false;return false;}
  static void Update(){if(!Allowed||!Reload||loading||LongEventHandler.ShouldWaitForEvent)return;loading=true;GameDataSaveLoader.LoadGame(NinjutsuSystem.NinjaLaunchArguments216.Passed("deck165tryout")?"UserTryout165":"CommandDeck164Test");}
 }
 public sealed class MapComponent_CommandDeckTest164:MapComponent {
  bool started,done;int pass,phase,wait;float ready=-1;Pawn first,second;IntVec3 origin;Thing smoke,flash,tag,oldWeapon,supply;List<string> lines=new List<string>(); Ability heal;float beforeHeal,injuryBefore;IntVec3 healStart;Pawn mech;
  string Mode=>NinjutsuSystem.NinjaLaunchArguments216.Passed("deck165folders")?"folders":NinjutsuSystem.NinjaLaunchArguments216.Passed("deck164reload")?"reload":NinjutsuSystem.NinjaLaunchArguments216.Passed("deck164show")?"show":"fresh";
  bool Allowed=>CommandDeckTestBoot164.Allowed&&(NinjutsuSystem.NinjaLaunchArguments216.Passed("deck164test")||Mode!="fresh");
  public MapComponent_CommandDeckTest164(Map map):base(map){}
  void Write(string s){lines.Add(s);File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,Mode+"-checks.txt"),lines);Log.Message("[DECK164] "+s);}
  void Check(bool b,string s){if(!b)throw new Exception(s);pass++;Write("PASS "+s);}
  void End(){done=true;Write("COMPLETE pass="+pass+" fail=0");if(NinjutsuSystem.NinjaLaunchArguments216.Passed("Headless"))Application.Quit();}
  static Thing Add(Pawn p,string name,int count=1){
   var def=DefDatabase<ThingDef>.GetNamed(name);var t=ThingMaker.MakeThing(def,def.MadeFromStuff?GenStuff.DefaultStuffFor(def):null);t.stackCount=count;
   if(!p.inventory.innerContainer.TryAdd(t,false))throw new Exception("Fixture inventory failed: "+name);return t;
  }
  static bool HasRestock(ThinkNode node)=>node is JobGiver_DeckRestock163||node.subNodes!=null&&node.subNodes.Any(HasRestock);
  void Select(params Pawn[] ps){Find.Selector.ClearSelection();foreach(var p in ps)Find.Selector.Select(p);}
  void Setup(){
   Find.TickManager.Pause();Prefs.DevMode=true;
   foreach(var w in Find.WindowStack.Windows.ToList())w.Close(false);
   origin=map.Center;
   foreach(var c in CellRect.CenteredOn(origin,20).ClipInsideMap(map)){
    foreach(var t in c.GetThingList(map).ToList())if(!(t is Pawn)&&t.def.destroyable)t.Destroy();
    map.terrainGrid.SetTerrain(c,TerrainDefOf.Concrete);map.roofGrid.SetRoof(c,null);map.fogGrid.Unfog(c);
   }
   var existing=map.mapPawns.FreeColonistsSpawned.ToList();
   while(existing.Count<2){var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoIdeo:true,fixedBiologicalAge:25));GenSpawn.Spawn(p,origin,map);existing.Add(p);}
   first=existing[0];second=existing[1];
   int index=0;
   foreach(var p in new[]{first,second}){
    p.jobs.StopAll();p.Position=origin+new IntVec3(index*3,0,0);p.Notify_Teleported(false,false);p.Name=new NameSingle(index==0?"苍岚":"红叶");index++;
    NinjaDebugCommands.AddChakra(p,600);NinjaDebugCommands.AddBody(p,40);ChakraUtility.Comp(p).EnsureNinjutsuLevel(18);
    p.skills.GetSkill(SkillDefOf.Intellectual).Level=12;NinjaDebugCommands.LearnAll(p);NinjaDebugCommands.MasterKnown(p);NinjaDebugCommands.RestoreAll(p);
    p.drafter.Drafted=true;
    foreach(string name in new[]{"NS_SmokeBomb","NS_FlashBomb","NS_ExplosiveTag"})Add(p,name,10);
    Add(p,"NS_Kunai");Add(p,"NS_Shuriken");Add(p,"NS_NinjaTanto");Add(p,"NS_FumaShuriken");
   }
   foreach(var eye in first.RaceProps.body.AllParts.Where(b=>b.def==BodyPartDefOf.Eye).ToList())first.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_EternalMangekyoHediff"),eye);
   NinjaDebugCommands.RefillOcular?.Invoke(first);
   Select(first);
   var mods=LoadedModManager.RunningModsListForReading.Select(m=>m.PackageIdPlayerFacing.ToLowerInvariant()).ToList();
   Check(HasRestock(DefDatabase<ThinkTreeDef>.GetNamed("Humanlike").thinkRoot),"auto-restock is installed in the native humanlike idle tree");
   Check(mods.All(id=>id.StartsWith("ludeon.rimworld")||id=="brrainz.harmony"||id=="kasinotfound.sharinganninjutsuunified"),"only native DLC, Harmony and this mod active");
   Write("MODS "+string.Join(",",mods));
   var raw=NinjaCommandDeck163.Raw(first);var entries=NinjaCommandDeck163.Entries(first);
   Check(entries.Count(e=>e.command is Command_Ability)>25,"many native learned skills available in panel");
   Check(entries.Any(e=>e.category=="Eyes"),"ocular skills collected separately");
   Check(entries.Any(e=>e.category=="Body"),"taijutsu collected separately");
   Check(entries.Count(e=>e.category=="Tools")>=7,"carried weapons and all three consumables available");
   var outside=first.GetGizmos().ToList();
   Check(outside.OfType<DeckLauncher163>().Count()==1,"one main-bar launcher");
   Check(outside.All(g=>!NinjaCommandDeck163.Owned(g)||g is DeckLauncher163),"all mod resources and commands folded");
   Check(outside.Any(g=>g is Command_Toggle),"vanilla draft control remains outside");
   var layout=GameComponent_CommandDeck163.Current.Layout(first);var fire=entries.First(e=>e.key=="a:NS_GreatFireball");
   layout.Item(fire.key).favorite=true;layout.Item(fire.key).pinned=true;
   Check(first.GetGizmos().OfType<DeckPinned163>().Count()==1,"pin exposes just one skill outside");
   Check(first.GetGizmos().OfType<DeckPinned163>().First().RightClickFloatMenuOptions.Any(),"outside pin can be removed by right click");
   Check(layout.AddFolder("突击")&&!layout.AddFolder("突击")&&!layout.AddFolder(""),"custom folders reject duplicate and empty names");
   layout.Item(fire.key).folder="突击";
   Check(layout.Item(fire.key).favorite&&layout.Item(fire.key).folder=="突击","favorite and folder stored independently");
   var other=entries.First(e=>e.key=="a:NS_WaterBullet");layout.Move(other.key,fire.key);
   Check(layout.items.IndexOf(layout.Item(other.key))<layout.items.IndexOf(layout.Item(fire.key)),"drag reorder changes saved order");
   layout.hiddenTabs.Add("Body");Check(layout.hiddenTabs.Contains("Body"),"default categories can be hidden without deleting skills");
   layout.AddFolder("临时");layout.Item(other.key).folder="临时";layout.RemoveFolder("临时");
   Check(layout.Item(other.key).folder==null&&entries.Any(e=>e.key==other.key),"deleting custom folder preserves learned skills");
   Check(NinjaAttributes.NinjutsuLevel(first)==18,"sixth training stat exposes actual ninjutsu attribute");
   Check(DefDatabase<ThingDef>.GetNamed("NS_SmokeBomb").GetStatValueAbstract(StatDefOf.Mass)==.1f&&DefDatabase<ThingDef>.GetNamed("NS_FlashBomb").GetStatValueAbstract(StatDefOf.Mass)==.1f&&DefDatabase<ThingDef>.GetNamed("NS_ExplosiveTag").GetStatValueAbstract(StatDefOf.Mass)==.1f,"all three tactical tools weigh 0.1kg");
   var secondLayout=GameComponent_CommandDeck163.Current.Layout(second);
   Check(!secondLayout.Item(fire.key).pinned&&!secondLayout.Item(fire.key).favorite,"second pawn has independent preferences");
   Select(first,second);
   Check(!first.GetGizmos().OfType<DeckPinned163>().Any()&&!second.GetGizmos().OfType<DeckPinned163>().Any(),"multi-select suppresses individual outside pins");
   Check(NinjaCommandDeck163.PawnOptions().Count==2,"launcher right-click offers both selected characters");
   NinjaCommandDeck163.Open(first);NinjaCommandDeck163.Open(second);
   Check(Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Count()==1&&Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Single().Pawn==second,"switching actor reuses one panel");
   Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Single().Close(false);
   var art=first.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_WaterBullet"));NinjaDebugCommands.ResetCooldowns(first);
   var single=new Command_NinjutsuGroupCast(art,first,true);
   Check(single.ConfirmTarget(new LocalTargetInfo(origin+new IntVec3(7,0,4)))==1,"panel cast queues exactly one selected actor");
   Check(first.jobs.AllJobs().Any(j=>j.ability==art)&&!second.jobs.AllJobs().Any(j=>j.ability?.def==art.def),"multi-select never sends panel cast to second actor");
   first.jobs.StopAll();second.jobs.StopAll();NinjaDebugCommands.ResetCooldowns(first);
   oldWeapon=first.equipment.Primary;
   var kunai=NinjaInventoryTools.Held(first).First(t=>t.def.defName=="NS_Kunai")as ThingWithComps;
   Check(NinjaCommandDeck163.Equip(first,kunai),"equip carried weapon through deck");
   if(oldWeapon!=null)Check(first.inventory.innerContainer.Contains(oldWeapon),"previous equipped weapon preserved in backpack");
   var shuriken=NinjaInventoryTools.Held(first).First(t=>t.def.defName=="NS_Shuriken")as ThingWithComps;
   Check(NinjaCommandDeck163.Equip(first,shuriken)&&first.inventory.innerContainer.Contains(kunai),"switching weapons preserves old ninja tool");
   oldWeapon=first.equipment.Primary;
   smoke=NinjaInventoryTools.Held(first).First(t=>t.def.defName=="NS_SmokeBomb");
   flash=NinjaInventoryTools.Held(first).First(t=>t.def.defName=="NS_FlashBomb");tag=NinjaInventoryTools.Held(first).First(t=>t.def.defName=="NS_ExplosiveTag");
   first.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_UseInventoryNinjaTool"),origin+new IntVec3(-6,0,-5),smoke));
   phase=1;wait=Find.TickManager.TicksGame;Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
  }
  void FolderChecks(){
   var l=GameComponent_CommandDeck163.Current.Layout(first);
   var folderWindow=Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Single();
   l.AddFolder("DeleteTest165");l.Item("a:NS_WaterBullet").folder="DeleteTest165";folderWindow.SelectTab("folder:DeleteTest165");
   var folderOptions=folderWindow.FolderOptions(l,"DeleteTest165");
   Check(folderOptions.Count==2&&folderOptions.All(o=>o.action!=null),"custom folder rename and delete actions are enabled");
   Check(folderWindow.CategoryOptions(l).Any(o=>o.Label.Contains("DeleteTest165")&&o.Label.Contains(NinjaCommandDeck163.T("RemoveFolder"))),"Categories also exposes direct custom-folder deletion");
   folderOptions[1].action();
   Check(!l.folders.Contains("DeleteTest165")&&l.Item("a:NS_WaterBullet").folder==null&&first.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_WaterBullet"))!=null,"same folder-delete menu action removes folder without removing jutsu");
   Check(folderWindow.Tab=="All"&&l.folders.Contains("突击"),"deleting selected folder returns to All and keeps other folders");
  }
  void NewChecks(){
   var state=GameComponent_CommandDeck163.Current;var l=state.Layout(first);var other=state.Layout(second);
   Select(first);NinjaCommandDeck163.Open(first);
   FolderChecks();
   Select();NinjaCommandDeck163.SyncSelection();
   Check(!Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Any()&&l.panelOpen,"deselecting hides panel and preserves open preference");
   Select(first);NinjaCommandDeck163.SyncSelection();
   Check(Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Single().Pawn==first,"reselecting open character restores panel");
   Select(second);NinjaCommandDeck163.SyncSelection();
   Check(!Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Any()&&!other.panelOpen,"closed second character does not inherit first panel");
   Select(first);NinjaCommandDeck163.SyncSelection();Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Single().Close(false);
   Select(second);NinjaCommandDeck163.SyncSelection();Select(first);NinjaCommandDeck163.SyncSelection();
   Check(!l.panelOpen&&!Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Any(),"manual close remains closed after selecting away and back");
   NinjaCommandDeck163.Open(first);Select(first,second);NinjaCommandDeck163.Open(second);
   Check(Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().Single().Pawn==second&&l.panelOpen&&other.panelOpen,"multi-select actor switch keeps independent open memories");
   Select(first);NinjaCommandDeck163.SyncSelection();
   var fire=first.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_GreatFireball"));
   var levelState=Current.Game.GetComponent<GameComponent_NinjutsuCastLevels>();
   NinjutsuCastLevel.Options(fire,()=>{},true)[1].action();
   Check(levelState.Level(first,fire.def.defName)==2&&levelState.Level(second,fire.def.defName)==5,"right-click cast tier stores only this character's level");
   var command=new Command_NinjutsuGroupCast(fire,first,true);command.ProcessInput(new Event());
   Check(Find.Targeter.IsTargeting&&Find.WindowStack.FloatMenu==null,"left-click immediately targets using remembered level without tier popup");Find.Targeter.StopTargeting();
   Check(command.RightClickFloatMenuOptions.Count()==5,"native skill right-click exposes five restricted tiers");
   var pinned=first.GetGizmos().OfType<DeckPinned163>().First();Check(pinned.RightClickFloatMenuOptions.Count()==2,"outside pinned skill also offers default cast level");
   Check(NinjutsuCastLevel.BaseLevel(first,fire.def.defName)==2,"actual combat scaling uses selected tier");
   // Real flash impact, native stun blast, and flesh-only control effects.
   var flashCell=origin+new IntVec3(-10,0,0);second.jobs.StopAll();second.Position=flashCell+IntVec3.East;second.Notify_Teleported(false,false);
   mech=PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed("Mech_Scyther"),Faction.OfPlayer,forceGenerateNewPawn:true,forceNoIdeo:true));
   GenSpawn.Spawn(mech,flashCell+IntVec3.West,map);mech.jobs.StopAll();
   var flashP=(Projectile)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_ProjFlashBomb"));GenSpawn.Spawn(flashP,flashCell,map);
   flashP.Launch(first,flashCell.ToVector3Shifted(),new LocalTargetInfo(flashCell),new LocalTargetInfo(flashCell),ProjectileHitFlags.All,false);
   AccessTools.Method(typeof(Projectile_FlashBomb),"Explode").Invoke(flashP,null);
   Check(map.listerThings.AllThings.OfType<Explosion>().Any(e=>e.damType==DamageDefOf.Stun&&e.radius==2.5f),"flash impact creates native stun explosion");
   Check(second.stances.stunner.Stunned&&second.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("NS_FlashBlinded")),"flash applies biological blind and stun");
   var smokeCell=origin+new IntVec3(12,0,-10);NinjaToolBursts164.Smoke(smokeCell,map,first);
   Check(map.listerThings.AllThings.OfType<Explosion>().Any(e=>e.damType==DamageDefOf.Smoke&&e.postExplosionGasType==GasType.BlindSmoke),"smoke burst uses native debug-menu smoke and BlindSmoke gas");
   // Injury outside range: cancel once, then carry out the same real order.
   second.Position=origin+new IntVec3(13,0,0);second.Notify_Teleported(false,false);second.jobs.StopAll();
   second.health.AddHediff(HediffDefOf.Cut,second.RaceProps.body.corePart).Severity=10f;
   NinjaDebugCommands.RestoreAll(first);heal=first.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_MysticalPalm"));heal.ResetCooldown();
   healStart=first.Position;beforeHeal=ChakraUtility.Comp(first).chakra;injuryBefore=second.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(i=>i.Severity);
   Check(!heal.verb.CanHitTarget(second)&&NinjutsuGroupCastUtility.Valid(heal,second),"out-of-range reachable patient can be selected without extending actual range");
   var healing=new Command_NinjutsuGroupCast(heal,first,true);Check(healing.ConfirmTarget(second)==1&&first.CurJob.def.defName=="NS_ApproachCast","distant palm target queues genuine walking job");
   first.jobs.StopAll();Check(ChakraUtility.Comp(first).chakra==beforeHeal&&!heal.OnCooldown,"canceling approach spends no chakra and starts no cooldown");
   Check(healing.ConfirmTarget(second)==1,"healing can be ordered again after cancelled approach");
  }
  void ReadyForPlayer(){
   first.jobs.StopAll();second.jobs.StopAll();NinjaDebugCommands.RestoreAll(first);NinjaDebugCommands.RestoreAll(second);NinjaDebugCommands.ResetCooldowns(first);NinjaDebugCommands.ResetCooldowns(second);
   Select(first);Find.TickManager.Pause();Prefs.DevMode=false;
   var l=GameComponent_CommandDeck163.Current.Layout(first);
   foreach(string key in new[]{"a:NS_ShadowClone","a:NS_MysticalPalm","a:NS_BodyFlicker","t:NS_SmokeBomb"})l.Item(key).favorite=true;
   Find.CameraDriver.JumpToCurrentMapLoc(first.Position);
   l.panelOpen=true;GameDataSaveLoader.SaveGame("CommandDeck164Test");Check(File.Exists(GenFilePaths.FilePathForSavedGame("CommandDeck164Test")),"isolated native test save created");
   NinjaCommandDeck163.Open(first);Write("PLAYER READY");End();
  }
  void Reload(){
   Find.TickManager.Pause();Prefs.DevMode=false;first=map.mapPawns.FreeColonistsSpawned.First(p=>p.LabelShort=="苍岚");second=map.mapPawns.FreeColonistsSpawned.First(p=>p.LabelShort=="红叶");
   var state=GameComponent_CommandDeck163.Current;var l=state.Layout(first);
   Check(l.Item("a:NS_GreatFireball").pinned&&l.Item("a:NS_GreatFireball").favorite&&l.Item("a:NS_GreatFireball").folder=="突击","native reload retains pin favorite and custom folder");
   Check(!state.Layout(second).Item("a:NS_GreatFireball").pinned,"native reload preserves actor separation");
   Check(l.folders.Contains("突击"),"native reload retains folder name");
   Select(first);Check(first.GetGizmos().OfType<DeckPinned163>().Any(),"native reload restores fixed outside skill");
   Check(NinjaCommandDeck163.Entries(first).Count(e=>e.category=="Tools")>=7,"native reload restores equipment actions");
   foreach(string id in new[]{"NS_SmokeBomb","NS_FlashBomb","NS_ExplosiveTag"}){
    if(!map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed(id)).Any(t=>t.Spawned)){
     var stock=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(id));stock.stackCount=50;
     GenSpawn.Spawn(stock,CellFinder.RandomClosewalkCellNear(map.Center+new IntVec3(8,0,0),map,3),map);
    }
   }
   Check(l.panelOpen,"reload retains per-character panel-open memory");
   Check(Current.Game.GetComponent<GameComponent_NinjutsuCastLevels>().Level(first,"NS_GreatFireball")==2,"reload retains default cast level");
   NinjaCommandDeck163.Open(first);Find.CameraDriver.JumpToCurrentMapLoc(first.Position);Write("PLAYER READY");End();
  }
  public override void MapComponentUpdate(){
   if(done||!Allowed||Find.CurrentMap!=map||LongEventHandler.ShouldWaitForEvent||Find.TickManager==null)return;
   if(ready<0){ready=Time.realtimeSinceStartup+3;return;}if(Time.realtimeSinceStartup<ready)return;
   try{
    if(!started){started=true;if(Mode=="folders"){
      Find.TickManager.Pause();first=map.mapPawns.FreeColonistsSpawned.First(p=>p.LabelShort=="苍岚");Select(first);NinjaCommandDeck163.Open(first);FolderChecks();End();return;
     }if(Mode!="fresh"){Reload();return;}Setup();return;}
    int ticks=Find.TickManager.TicksGame-wait;if(ticks<160)return;
    if(phase==1){
     Check(smoke.stackCount==9,"native inventory smoke job consumes exactly one");
     Check(map.GetComponent<MapComponent_NinjaSmoke>().zones.Count>0,"native thrown smoke projectile creates zone");
     Check(first.equipment.Primary==oldWeapon,"smoke throw preserves primary weapon");
     first.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_UseInventoryNinjaTool"),origin+new IntVec3(-4,0,-5),flash));phase=2;
    }else if(phase==2){
     Check(flash.stackCount==9&&first.equipment.Primary==oldWeapon,"native flash throw consumes one and preserves weapon");
     first.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_UseInventoryNinjaTool"),origin+new IntVec3(0,0,5),tag));phase=3;
    }else if(phase==3){
     Check(tag.stackCount==9&&map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamed("NS_ExplosiveTagTrap")).Any(),"native tag job walks to target and places one trap");
     var l=GameComponent_CommandDeck163.Current.Layout(first);l.smokeTarget=12;l.flashTarget=0;l.tagTarget=0;
     Check(InventoryLoadout163.Job(first)==null,"drafted characters never auto-restock during combat");
     first.drafter.Drafted=false;
     supply=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_SmokeBomb"));supply.stackCount=20;GenSpawn.Spawn(supply,first.Position+new IntVec3(2,0,0),map);
     var pickup=InventoryLoadout163.Job(first);
     Check(pickup!=null&&pickup.def==JobDefOf.TakeInventory&&pickup.count==3,"restock chooses exact shortage from real map stock");
     first.jobs.StartJob(pickup,JobCondition.InterruptForced);phase=4;
    }else if(phase==4){
     Check(InventoryLoadout163.Count(first,"NS_SmokeBomb")==12&&supply.stackCount==17,"native restock transfers three without creating items");
     var l=GameComponent_CommandDeck163.Current.Layout(first);l.smokeTarget=0;
     Check(InventoryLoadout163.Job(first)==null,"target zero disables auto replacement");
     l.smokeTarget=14;l.autoRestock=false;Check(InventoryLoadout163.Job(first)==null,"auto-restock switch prevents pickup jobs");
     l.autoRestock=true;
     Check(NinjaInventoryTools.CommandFor(first,smoke) is DeckAction163 countCommand&&countCommand.countLabel=="12","tool command shows actual carried count");
     l.smokeTarget=12;l.flashTarget=10;l.tagTarget=10;
     first.drafter.Drafted=true;NewChecks();phase=5;
    }else if(phase==5){
     if(first.CurJob?.ability==heal&&ticks<1200)return;
     Check(first.Position!=healStart&&first.Position.DistanceTo(second.Position)<=heal.verb.EffectiveRange+1,"Mystical Palm walks into actual legal casting distance");
     Check(second.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(i=>i.Severity)<injuryBefore,"Mystical Palm heals only after walking and native warmup");
     Check(ChakraUtility.Comp(first).chakra<beforeHeal,"Mystical Palm pays chakra on completed native cast");
     Check(!mech.stances.stunner.Stunned&&!mech.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamed("NS_FlashBlinded")),"native flash burst leaves machinery immune");
     if(mech.Spawned)mech.Destroy();ReadyForPlayer();
    }
    wait=Find.TickManager.TicksGame;
   }catch(Exception e){done=true;Write("FATAL "+e);if(NinjutsuSystem.NinjaLaunchArguments216.Passed("Headless"))Application.Quit();}
  }
 }
}