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
 [StaticConstructorOnStartup]public static class ContractTestBoot166 {
  static bool loading;
  public static bool Allowed=>GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/summoning-166/playtest",StringComparison.OrdinalIgnoreCase);
  static bool Reload=>NinjutsuSystem.NinjaLaunchArguments216.Passed("contract166reload")||NinjutsuSystem.NinjaLaunchArguments216.Passed("contract166show");
  static ContractTestBoot166(){if(!Allowed||!Reload)return;var h=new Harmony("codex.contract166.isolated");h.Patch(AccessTools.Method(typeof(QuickStarter),"CheckQuickStart"),prefix:new HarmonyMethod(typeof(ContractTestBoot166),nameof(Quick)));h.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(ContractTestBoot166),nameof(Update)));}
  static bool Quick(ref bool __result){__result=false;return false;}
  static void Update(){if(loading||LongEventHandler.ShouldWaitForEvent)return;loading=true;GameDataSaveLoader.LoadGame("AnimalContract166Test");}
 }
 public sealed class MapComponent_ContractTest166:MapComponent {
  bool done,started;float ready=-1;int phase,wait,pass,dogId;Pawn owner,other,dog,control,enemy,elephant,tempOwner,goat;AnimalContract166 contract;float initialCost,baseHealth,baseDamage,baseSpeed,baseScale,timeBefore,foodBefore,chakraBefore;List<string> lines=new List<string>();
  GameComponent_AnimalContracts166 State=>GameComponent_AnimalContracts166.Current;
  bool Reload=>NinjutsuSystem.NinjaLaunchArguments216.Passed("contract166reload")||NinjutsuSystem.NinjaLaunchArguments216.Passed("contract166show");
  string Mode=>NinjutsuSystem.NinjaLaunchArguments216.Passed("contract166show")?"show":Reload?"reload":"fresh";
  bool Allowed=>ContractTestBoot166.Allowed&&(Reload||NinjutsuSystem.NinjaLaunchArguments216.Passed("contract166test"));
  public MapComponent_ContractTest166(Map map):base(map){}
  void Write(string s){lines.Add(s);File.WriteAllLines(Path.Combine(GenFilePaths.SaveDataFolderPath,Mode+"-checks.txt"),lines);Log.Message("[CONTRACT166] "+s);}
  void Check(bool okay,string s){if(!okay)throw new Exception(s);pass++;Write("PASS "+s);}
  void End(){done=true;Find.TickManager.Pause();Write("COMPLETE pass="+pass+" fail=0");if(NinjutsuSystem.NinjaLaunchArguments216.Passed("Headless"))Application.Quit();}
  Pawn Make(string kind,string name,Faction faction,IntVec3 cell){var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed(kind),faction,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoIdeo:true,fixedBiologicalAge:kind=="Colonist"?25:3));p.Name=new NameSingle(name);GenSpawn.Spawn(p,cell,map);p.jobs.StopAll();return p;}
  float Scale(Pawn p,PawnRenderFlags flags=PawnRenderFlags.None){var parms=(PawnDrawParms)AccessTools.Method(typeof(PawnRenderer),"GetDrawParms").Invoke(p.Drawer.renderer,new object[]{p.DrawPos,0f,Rot4.South,RotDrawMode.Fresh,flags});return parms.matrix.MultiplyVector(Vector3.right).magnitude;}
  float TotalXP(HediffComp_ContractGrowth166 g){float spent=0;for(int l=1;l<g.level;l++)spent+=100+25*(l-1);return spent+g.experience;}
  void Setup(){
   Find.TickManager.Pause();Prefs.DevMode=true;foreach(var w in Find.WindowStack.Windows.ToList())w.Close(false);
   var center=map.Center;foreach(var c in CellRect.CenteredOn(center,18).ClipInsideMap(map)){
    foreach(var t in c.GetThingList(map).ToList())if(!(t is Pawn)&&t.def.destroyable)t.Destroy();map.terrainGrid.SetTerrain(c,TerrainDefOf.Concrete);map.roofGrid.SetRoof(c,null);map.fogGrid.Unfog(c);
   }
   owner=Make("Colonist","通灵测试者",Faction.OfPlayer,center);other=Make("Colonist","第二契约者",Faction.OfPlayer,center+new IntVec3(0,0,4));
   foreach(var p in new[]{owner,other}){NinjaDebugCommands.AddChakra(p,600);NinjaDebugCommands.RestoreAll(p);p.drafter.Drafted=true;}
   dog=Make("Husky","契约犬",Faction.OfPlayer,center+new IntVec3(7,0,0));dogId=dog.thingIDNumber;
   control=Make("Husky","普通对照犬",Faction.OfPlayer,center+new IntVec3(0,0,-7));
   dog.training.Train(TrainableDefOf.Obedience,owner,true);dog.relations.AddDirectRelation(PawnRelationDefOf.Bond,owner);
   var cargo=ThingMaker.MakeThing(ThingDefOf.Steel);cargo.stackCount=7;dog.inventory.innerContainer.TryAdd(cargo,false);
   baseHealth=dog.HealthScale;baseDamage=dog.GetStatValue(StatDefOf.MeleeDamageFactor);baseSpeed=dog.GetStatValue(StatDefOf.MoveSpeed);baseScale=Scale(dog);initialCost=AnimalContracts166.Cost(dog);
   var active=LoadedModManager.RunningModsListForReading.Select(m=>m.PackageIdPlayerFacing.ToLowerInvariant());Check(active.All(id=>id.StartsWith("ludeon.rimworld")||id=="brrainz.harmony"||id=="kasinotfound.sharinganninjutsuunified"),"only native DLC, Harmony and our mod active");
   Check(AnimalContracts166.CanSign(owner,dog,out _),"healthy tamed animal accepts contract");
   var wild=Make("Wolf_Timber","野狼",null,center+new IntVec3(-8,0,-8));Check(!AnimalContracts166.CanSign(owner,wild,out _),"wild animals cannot be contracted");wild.Destroy();
   Check(AnimalContracts166.SignOption(owner,dog)?.action!=null,"native animal right-click exposes sign command");
   chakraBefore=ChakraUtility.Comp(owner).chakra;AnimalContracts166.OrderSign(owner,dog);Check(owner.CurJob.def.defName=="NS_SignAnimalContract166","sign command starts real approach-and-sign job");phase=1;wait=AnimalContracts166.Now;Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
  }
  void AfterSign(){
   contract=State.Find(dog);if(contract==null)Write("SIGN TRACE owner="+owner.Position+" animal="+dog.Position+" job="+owner.CurJob?.def?.defName+" driver="+owner.jobs.curDriver?.GetType().Name+" allowed="+AnimalContracts166.CanSign(owner,dog,out string reason)+" reason="+reason);Check(contract!=null&&!dog.Spawned&&State.Holds(dog),"native signing stores the original animal off map");
   Check(dog.thingIDNumber==dogId&&dog.LabelShort=="契约犬"&&dog.training.HasLearned(TrainableDefOf.Obedience)&&dog.relations.DirectRelationExists(PawnRelationDefOf.Bond,owner),"identity, name, training and bond survive signing");
   Check(dog.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==7,"inventory cargo stays on the same animal");
   Check(chakraBefore-ChakraUtility.Comp(owner).chakra>24&&chakraBefore-ChakraUtility.Comp(owner).chakra<26,"signing pays chakra once after successful transfer");
   Check(SummonGrowth166.Level(dog)==1,"new contract starts at level one");
   var settings=NinjutsuBalance.S;bool old=settings.allowOverdraw;settings.allowOverdraw=false;ChakraUtility.Comp(owner).chakra=0;
   Check(!AnimalContracts166.CanSummon(contract,out _)&&State.Holds(dog),"insufficient chakra does not create or lose an animal");settings.allowOverdraw=old;NinjaDebugCommands.RestoreAll(owner);
   float before=ChakraUtility.Comp(owner).chakra;Check(AnimalContracts166.Summon(contract),"summoning transfers real pawn back onto map");
   Check(dog.thingIDNumber==dogId&&dog.Spawned&&!State.Holds(dog)&&map.mapPawns.AllPawns.Count(p=>p==dog)==1,"summoning never clones the animal");
   Check(Mathf.Abs(before-ChakraUtility.Comp(owner).chakra-initialCost)<.01f,"summoning spends exact displayed base cost");
   Check(Mathf.Abs(dog.GetStatValue(StatDefOf.MeleeDamageFactor)/baseDamage-1.2f)<.01f,"summoned animal gains 20 percent actual melee damage");
   Check(Mathf.Abs(Scale(dog)/baseScale-1.25f)<.01f,"native pawn rendering is 25 percent larger");
   Check(Mathf.Abs(Scale(dog,PawnRenderFlags.Portrait)/baseScale-1f)<.01f,"portrait scale stays native");
   Check(!AnimalContracts166.CanSign(other,dog,out _)&&State.contracts.Count==1,"another owner cannot duplicate an existing contract");
   Check(!AnimalContracts166.CanSummon(contract,out _),"already deployed animal cannot be summoned twice");
   enemy=Make("Tribal_Warrior","敌方测试者",Faction.OfAncientsHostile,map.Center+new IntVec3(-10,0,0));
   var g=SummonGrowth166.Comp(dog);float xp=TotalXP(g);enemy.TakeDamage(new DamageInfo(DamageDefOf.Bite,8,1,instigator:dog));Check(TotalXP(g)>xp,"actual damage to a hostile pawn grants combat experience");
   xp=TotalXP(g);control.TakeDamage(new DamageInfo(DamageDefOf.Bite,2,1,instigator:dog));Check(Mathf.Abs(TotalXP(g)-xp)<.001f,"friendly damage grants no experience");
   g.AddExperience(10000,true);Check(g.combatToday<=200.01f,"combat experience has daily anti-farming cap");
   Check(AnimalContracts166.Recall(contract)&&State.Holds(dog)&&!dog.Spawned&&!AnimalContracts166.Marked(dog),"manual recall removes deployed buff and retains original animal");
   foodBefore=dog.needs.food.CurLevel;timeBefore=TotalXP(g);contract.lastGrowth=AnimalContracts166.Now-60000;phase=2;wait=AnimalContracts166.Now;
  }
  void Growth(){
   var g=SummonGrowth166.Comp(dog);Check(TotalXP(g)>=timeBefore+39.9f,"signed duration grants experience while animal is stored");
   Check(Mathf.Abs(foodBefore-dog.needs.food.CurLevel)<.001f,"stored animals are safely suspended without starving");
   g.level=10;g.experience=0;dog.health.hediffSet.DirtyCache();
   Check(Mathf.Abs(dog.HealthScale/baseHealth-1.36f)<.01f,"growth level ten raises real maximum health by 36 percent");
   Check(Mathf.Abs(dog.GetStatValue(StatDefOf.MeleeDamageFactor)/baseDamage-1.36f)<.02f,"stored growth damage is separate from summoned buff");
   Check(Mathf.Abs(dog.GetStatValue(StatDefOf.MoveSpeed)/baseSpeed-1.045f)<.02f,"level ten move speed grows by 4.5 percent");
   Check(AnimalContracts166.Cost(dog)==Mathf.Ceil(Mathf.Clamp(20+10*dog.BodySize,20,100)*1.45f)&&AnimalContracts166.Cost(dog)>initialCost,"stronger animal costs more chakra to summon");
   var original=new Dictionary<IntVec3,TerrainDef>();foreach(var c in GenRadial.RadialCellsAround(owner.Position,6,true).Where(c=>c.InBounds(map))){original[c]=map.terrainGrid.TerrainAt(c);map.terrainGrid.SetTerrain(c,TerrainDefOf.WaterDeep);}
   float before=ChakraUtility.Comp(owner).chakra;Check(!AnimalContracts166.CanSummon(contract,out _)&&State.Holds(dog)&&ChakraUtility.Comp(owner).chakra==before,"blocked spawn space neither spends chakra nor drops stored animal");foreach(var pair in original)map.terrainGrid.SetTerrain(pair.Key,pair.Value);
   Check(AnimalContracts166.Summon(contract),"grown animal summons successfully");Check(Mathf.Abs(dog.GetStatValue(StatDefOf.MeleeDamageFactor)/baseDamage-1.632f)<.02f,"growth and summoned damage combine correctly");
   var order=JobMaker.MakeJob(JobDefOf.Goto,dog.Position);order.playerForced=false;dog.jobs.StartJob(order,JobCondition.InterruptForced);
   enemy.Position=owner.Position+new IntVec3(4,0,0);enemy.Notify_Teleported(false,false);AnimalContracts166.Assist(contract);
   Check(dog.CurJob?.def==JobDefOf.AttackMelee&&dog.CurJob.targetA.Thing==enemy,"summoned animal assists owner using a real attack job");
   dog.jobs.StopAll();dog.TakeDamage(new DamageInfo(DamageDefOf.Cut,9999,999,instigator:enemy,hitPart:dog.RaceProps.body.corePart));
   Check(!dog.Dead&&(contract.fatalPending||AnimalContracts166.Fatal(dog)),"lethal damage is intercepted before permanent death");phase=3;wait=AnimalContracts166.Now;
  }
  void Retreat(){
   Check(State.Holds(dog)&&!dog.Spawned&&!dog.Dead&&contract.recoverUntil>AnimalContracts166.Now,"fatal damage automatically retreats into one-day recovery");
   Check(dog.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==7&&dog.training.HasLearned(TrainableDefOf.Obedience)&&dog.relations.DirectRelationExists(PawnRelationDefOf.Bond,owner),"fatal retreat preserves cargo, training and bond");
   Check(!map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>().Any(c=>c.InnerPawn==dog),"fatal retreat leaves no duplicate corpse");
   Check(!AnimalContracts166.CanSummon(contract,out _)&&!AnimalContracts166.Release(contract),"recovery cannot be bypassed by summon or contract release");
   control.TakeDamage(new DamageInfo(DamageDefOf.Cut,9999,999,instigator:enemy,hitPart:control.RaceProps.body.corePart));Check(control.Dead,"ordinary animals keep native lethal behavior");
   contract.recoverUntil=AnimalContracts166.Now-1;Check(AnimalContracts166.Summon(contract)&&!dog.Dead,"recovered animal can return alive with same identity");
   int level=SummonGrowth166.Level(dog);Check(AnimalContracts166.Release(contract)&&dog.Spawned&&State.Find(dog)==null&&!AnimalContracts166.Marked(dog)&&SummonGrowth166.Level(dog)==level,"ending contract returns original pet and preserves growth");
   dog.Position=owner.Position+IntVec3.East;dog.Notify_Teleported(false,false);Check(AnimalContracts166.Sign(owner,dog),"released pet can sign again without losing growth");contract=State.Find(dog);
   elephant=Make("Elephant","契约象",Faction.OfPlayer,other.Position+IntVec3.East);Check(AnimalContracts166.Sign(other,elephant),"second owner signs an independent animal");Check(AnimalContracts166.Summon(State.Find(elephant)),"second animal can be deployed independently");
   tempOwner=Make("Colonist","临时主人",Faction.OfPlayer,map.Center+new IntVec3(-5,0,5));NinjaDebugCommands.AddChakra(tempOwner,600);NinjaDebugCommands.RestoreAll(tempOwner);
   goat=Make("Goat","归还羊",Faction.OfPlayer,tempOwner.Position+IntVec3.East);Check(AnimalContracts166.Sign(tempOwner,goat),"owner-loss safety fixture stores a real animal");tempOwner.Kill(null);phase=4;wait=AnimalContracts166.Now;
  }
  void Finish(){
   Check(goat.Spawned&&goat.Faction==Faction.OfPlayer&&State.Find(goat)==null,"owner death safely returns held animal to colony");
   Check(State.Holds(dog)&&elephant.Spawned&&State.contracts.Count==2,"stored and deployed states coexist without duplicates");
   Check(NinjaCommandDeck163.Summons(owner).Single().animal==dog&&NinjaCommandDeck163.Summons(other).Single().animal==elephant,"command deck lists only each owner's contracted animal");
   foreach(var p in new[]{owner,other}){p.jobs.StopAll();NinjaDebugCommands.RestoreAll(p);}enemy.Destroy();Find.Selector.ClearSelection();Find.Selector.Select(owner);Prefs.DevMode=false;
   var deck=GameComponent_CommandDeck163.Current;deck.width=850;deck.height=620;deck.x=25;deck.y=45;deck.Layout(owner).panelOpen=true;
   GameDataSaveLoader.SaveGame("AnimalContract166Test");Check(File.Exists(GenFilePaths.FilePathForSavedGame("AnimalContract166Test")),"native save serializes held pet and deployed pet");NinjaCommandDeck163.Open(owner);Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().First().SelectTab("Summons");End();
  }
  void Loaded(){
   Find.TickManager.Pause();Prefs.DevMode=false;owner=map.mapPawns.FreeColonistsSpawned.First(p=>p.LabelShort=="通灵测试者");other=map.mapPawns.FreeColonistsSpawned.First(p=>p.LabelShort=="第二契约者");contract=State.contracts.Single(c=>c.owner==owner);dog=contract.animal;elephant=State.contracts.Single(c=>c.owner==other).animal;
   Check(State.Holds(dog)&&!dog.Spawned&&dog.LabelShort=="契约犬","reload restores original held animal and owner link");
   Check(dog.training.HasLearned(TrainableDefOf.Obedience)&&dog.relations.DirectRelationExists(PawnRelationDefOf.Bond,owner)&&dog.inventory.innerContainer.TotalStackCountOfDef(ThingDefOf.Steel)==7,"reload preserves animal training, bond and cargo");
   Check(SummonGrowth166.Level(dog)==10,"reload preserves growth level and experience");Check(elephant.Spawned&&AnimalContracts166.Marked(elephant)&&!State.Holds(elephant),"reload preserves deployed animal with active buff");
   Check(Find.Maps.SelectMany(m=>m.mapPawns.AllPawns).Count(p=>p.thingIDNumber==dog.thingIDNumber)+State.GetDirectlyHeldThings().OfType<Pawn>().Count(p=>p.thingIDNumber==dog.thingIDNumber)==1,"reload has exactly one instance of the contracted animal");
   Check(Mathf.Abs(Scale(elephant)-1.25f)<.01f,"reload retains enlarged native render scale");
   Find.Selector.ClearSelection();Find.Selector.Select(owner);NinjaCommandDeck163.Open(owner);Find.WindowStack.Windows.OfType<Window_NinjaDeck163>().First().SelectTab("Summons");End();
  }
  public override void MapComponentUpdate(){
   if(done||!Allowed||Find.CurrentMap!=map||LongEventHandler.ShouldWaitForEvent)return;if(ready<0){ready=Time.realtimeSinceStartup+3;return;}if(Time.realtimeSinceStartup<ready)return;
   try{if(!started){started=true;if(Reload){Loaded();return;}Setup();return;}
    int elapsed=AnimalContracts166.Now-wait;
    if(phase==1){if(State.Find(dog)==null&&elapsed<1000)return;AfterSign();}
    else if(elapsed>=300){if(phase==2)Growth();else if(phase==3)Retreat();else if(phase==4)Finish();}
   }catch(Exception e){done=true;Write("FATAL "+e);if(NinjutsuSystem.NinjaLaunchArguments216.Passed("Headless"))Application.Quit();}
  }
 }
}
