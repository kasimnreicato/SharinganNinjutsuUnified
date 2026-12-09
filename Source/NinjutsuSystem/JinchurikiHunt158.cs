using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
namespace NinjutsuSystem
{
 public enum BeastHuntPhase158 { Hunting, Captive, Rescued, Failed, Repelled }
 public sealed class BeastHunt158:IExposable,IThingHolder,ISuspendableThingHolder{
  public int id,tails,beastId,started,deadline=-1,nextFollowup=-1,homeMapId,nextSiteTry;
  public Pawn target,enemyHost;public List<Pawn> hunters=new List<Pawn>();
  public List<int> opened=new List<int>();public List<int> outfitted160=new List<int>();public Dictionary<int,int> castAt=new Dictionary<int,int>();
  public bool normalRaid162;public BeastHuntPhase158 phase;public Quest quest;public BeastRescueSite158 site;
  public IThingHolder ParentHolder=>GameComponent_BeastHunts158.Current;
  public ThingOwner<Thing> custody;public bool IsContentsSuspended=>true;
  public BeastHunt158(){custody=new ThingOwner<Thing>(this,false,LookMode.Deep);}
  public ThingOwner GetDirectlyHeldThings()=>custody;
  public void GetChildHolders(List<IThingHolder> children)=>ThingOwnerUtility.AppendThingHoldersFromThings(children,custody);
  public bool Active=>phase==BeastHuntPhase158.Hunting||phase==BeastHuntPhase158.Captive;
  public void ExposeData(){
   Scribe_Values.Look(ref id,"id");Scribe_Values.Look(ref tails,"tails");Scribe_Values.Look(ref beastId,"beastIdentity");Scribe_Values.Look(ref started,"started");Scribe_Values.Look(ref deadline,"deadline",-1);
   Scribe_Values.Look(ref nextFollowup,"nextFollowup",-1);Scribe_Values.Look(ref homeMapId,"homeMapId");Scribe_Values.Look(ref nextSiteTry,"nextSiteTry");
   Scribe_Values.Look(ref normalRaid162,"normalRaid162");Scribe_Values.Look(ref phase,"phase");Scribe_References.Look(ref target,"target");Scribe_References.Look(ref enemyHost,"enemyHost");
   Scribe_References.Look(ref quest,"quest");Scribe_References.Look(ref site,"site");Scribe_Collections.Look(ref hunters,"hunters",LookMode.Reference);
   Scribe_Collections.Look(ref opened,"opened",LookMode.Value);Scribe_Collections.Look(ref outfitted160,"outfittedHunters160",LookMode.Value);Scribe_Collections.Look(ref castAt,"castAt",LookMode.Value,LookMode.Value);
   Scribe_Deep.Look(ref custody,"custody",this);
   if(Scribe.mode==LoadSaveMode.PostLoadInit){hunters??=new List<Pawn>();opened??=new List<int>();outfitted160??=new List<int>();castAt??=new Dictionary<int,int>();custody??=new ThingOwner<Thing>(this,false,LookMode.Deep);}
  }
 }
 public sealed class GameComponent_BeastHunts158:GameComponent,IThingHolder{
  public List<BeastHunt158> operations=new List<BeastHunt158>();public int serial,nextHuntCheck=-1;bool cleaned162;
  public static GameComponent_BeastHunts158 Current=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_BeastHunts158>(Verse.Current.Game));
  public IThingHolder ParentHolder=>null;
  public GameComponent_BeastHunts158(Game g){}
  public ThingOwner GetDirectlyHeldThings()=>null;
  public void GetChildHolders(List<IThingHolder> children){foreach(var op in operations)children.Add(op);}
  public override void ExposeData(){
   Scribe_Collections.Look(ref operations,"jinchurikiHunts158",LookMode.Deep);Scribe_Values.Look(ref serial,"huntSerial158");
   Scribe_Values.Look(ref nextHuntCheck,"nextHuntCheck158",-1);if(Scribe.mode==LoadSaveMode.PostLoadInit)operations??=new List<BeastHunt158>();
  }
  public override void GameComponentTick(){
   int now=Find.TickManager.TicksGame;if(now%30!=0)return;
   if(!cleaned162){EliteRaid162.CleanLoadedGame();cleaned162=true;}
   foreach(var op in operations.ToList()){JinchurikiHunt158.Tick(op,now);HunterDeployment160.Maintain(op);if(now%250==0)DefeatedHunterVessel158.Release(op);}
   if(now%250!=0)return;
   if(nextHuntCheck<0){nextHuntCheck=now+Rand.RangeInclusive(60000,180000);return;}
   if(now<nextHuntCheck||operations.Any(o=>o.Active))return;
   var map=Find.Maps.FirstOrDefault(JinchurikiHunt158.EligibleMap);
   if(map!=null&&JinchurikiHunt158.Launch(map)){nextHuntCheck=now+30*60000;return;}
   nextHuntCheck=now+2500;
  }
 }
 public static partial class JinchurikiHunt158{
  public const int Day=60000,RescueTicks=10*Day;
  public static int Now=>Find.TickManager.TicksGame;
  public static BeastHunt158 For(Pawn p)=>p==null?null:GameComponent_BeastHunts158.Current?.operations.FirstOrDefault(o=>o.hunters.Contains(p)&&o.Active&&p.Faction?.HostileTo(Faction.OfPlayer)==true&&!p.IsPrisoner);
  public static bool ActiveHunter(Pawn p)=>false; // Legacy capture AI is retired.
  public static BeastHunt158 Captivity(Pawn p)=>GameComponent_BeastHunts158.Current?.operations.FirstOrDefault(o=>o.phase==BeastHuntPhase158.Captive&&o.target==p);
  public static bool EligibleWealth(float wealth)=>wealth>=200000;
  public static List<Pawn> Hosts(Map map)=>map?.mapPawns.FreeColonistsSpawned.Where(p=>!p.Dead&&!p.IsPrisoner&&UniqueTailedBeastSealProvider.ExtractableBindings(p).Any()).ToList()??new List<Pawn>();
  internal static TailedBeastRecord BoundBeast(BeastHunt158 op,Pawn host){
   if(op==null||host==null)return null;
   var registry=TailedBeasts.Registry;var record=registry?.Record(op.tails);
   return record?.host==host&&(op.beastId==0||op.beastId==record.pawnId)&&registry.RegisteredBinding(host,record.beast)==record?record:null;
  }
  public static bool EligibleMap(Map map)=>map?.IsPlayerHome==true&&EligibleWealth(map.wealthWatcher.WealthTotal)&&Hosts(map).Any();
  public static Faction EnemyFaction()=>Faction.OfAncientsHostile;
  static void Bridge(string method,Pawn p)=>AccessTools.Method(AccessTools.TypeByName("SharinganCybernetics.JinchurikiHunterBridge158"),method)?.Invoke(null,new object[]{p});
  public static void Open160(Pawn p)=>Bridge("Open",p);
  public static Pawn Elite(Faction faction=null)=>EliteForMap160(faction,null);
  public static Pawn EliteForMap160(Faction faction,Map outfitMap){
   Pawn p=null;
   for(int i=0;i<12;i++){
    p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,faction??EnemyFaction(),forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoIdeo:true,forceNoGear:true));
    if(!p.WorkTagIsDisabled(WorkTags.Violent))break;
    Find.WorldPawns.PassToWorld(p,PawnDiscardDecideMode.KeepForever);
   }
   Bridge("Prepare",p);NinjaOriginUtility.Prepare(p,1200f,18,16,false);
   var affinity=ChakraAffinityUtility.Ensure(p);affinity.noChakra=false;
   for(int n=0;n<5;n++)if(!affinity.Knows((ChakraNature)n))affinity.Unlock((ChakraNature)n,false);
   foreach(var def in DefDatabase<AbilityDef>.AllDefs.Where(d=>d.defName.StartsWith("NS_")&&
    d.defName!="NS_HunterBinding158"&&(d.hostile||d.defName=="NS_BodyFlicker"||d.defName=="NS_WaterWalking"||d.defName=="NS_MysticalPalm")&&
    !DraftedAutoCasting.ManualOnly(d.defName)&&!SealingRules.IsSeal(d.defName)&&!d.defName.Contains("Clone")&&!d.defName.Contains("Summon")&&!d.defName.Contains("Transformation"))){
    if(p.abilities.GetAbility(def)==null)p.abilities.GainAbility(def);
   }
   if(p.equipment.Primary==null){var blade=(ThingWithComps)ThingMaker.MakeThing(ThingDef.Named("NS_Tachi"));blade.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Good,ArtGenerationContext.Outsider);p.equipment.AddEquipment(blade);}
   HunterDeployment160.Equip(p,outfitMap);
   p.skills.GetSkill(SkillDefOf.Melee).Level=16;p.skills.GetSkill(SkillDefOf.Shooting).Level=15;
   ChakraUtility.Comp(p).chakra=ChakraUtility.Comp(p).Maximum;return p;
  }
  public static bool Launch(Map map){
   var ledger=GameComponent_BeastHunts158.Current;if(ledger==null||ledger.operations.Any(o=>o.Active)||!EligibleMap(map))return false;
   var host=Hosts(map).RandomElement();if(!CellFinder.TryFindRandomEdgeCellWith(c=>c.Standable(map)&&map.reachability.CanReach(c,host,PathEndMode.Touch,TraverseParms.For(TraverseMode.PassDoors)),map,CellFinder.EdgeRoadChance_Neutral,out var edge))return false;
   var record=GentleBeastTransfer.PreferredBinding(host);if(record==null)return false;
   var op=new BeastHunt158{id=++ledger.serial,tails=record.tails,beastId=record.pawnId,target=host,homeMapId=map.uniqueID,started=Now,normalRaid162=true};
   ledger.operations.Add(op);
   try{
    for(int i=0;i<2;i++){
     var p=EliteForMap160(null,map);op.hunters.Add(p);var cell=CellFinder.RandomClosewalkCellNear(edge,map,4);
     GenSpawn.Spawn(p,cell,map);HunterDeployment160.Enter(op,p);
    }
   }catch{op.phase=BeastHuntPhase158.Repelled;throw;}
   EliteRaid162.Assault(op);
   ledger.nextHuntCheck=Now+30*Day;
   Find.LetterStack.ReceiveLetter("NH_HuntTitle158".Translate(),"NH_HuntText158".Translate(host.LabelShortCap),LetterDefOf.ThreatBig,new LookTargets(op.hunters));return true;
  }
  public static void Tick(BeastHunt158 op,int now)=>EliteRaid162.Tick(op,now);
  static void End(BeastHunt158 op,BeastHuntPhase158 phase){
   op.phase=phase;
   foreach(var p in op.hunters.Where(p=>p!=null&&!p.Spawned))Find.WorldPawns.ForcefullyKeptPawns.Remove(p);
   if(op.quest!=null&&!op.quest.Historical)op.quest.End(phase==BeastHuntPhase158.Rescued?QuestEndOutcome.Success:QuestEndOutcome.Fail,false,false);
   if(op.site!=null&&!op.site.Destroyed&&!op.site.HasMap)op.site.Destroy();
  }
  public static bool Abduct(BeastHunt158 op,Pawn carrier,Pawn host)=>false;
  public static void Bound(Pawn p,bool add){
   var def=DefDatabase<HediffDef>.GetNamed("NS_HostageSeal158");var old=p.health.hediffSet.GetFirstHediffOfDef(def);
   if(add){if(old==null)p.health.AddHediff(def);}
   else if(old!=null)p.health.RemoveHediff(old);
  }
  public static bool Transfer(BeastHunt158 op,Pawn vessel){
   var record=BoundBeast(op,op?.target);
   if(record==null||TailedBeasts.Registry?.TransferRegistered(op.target,vessel,record)!=true)return false;
   op.beastId=record.pawnId;return true;
  }
  public static void Fail(BeastHunt158 op){} // Kept only for old-save/API compatibility; never kill or transfer hosts.
  static bool Followup(BeastHunt158 op)=>false;

 }
 public sealed class IncidentWorker_BeastHunters158:IncidentWorker{
  protected override bool CanFireNowSub(IncidentParms parms)=>parms.target is Map map&&JinchurikiHunt158.EligibleMap(map)&&GameComponent_BeastHunts158.Current?.operations.Any(o=>o.Active)==false;
  protected override bool TryExecuteWorker(IncidentParms parms)=>CanFireNowSub(parms)&&JinchurikiHunt158.Launch((Map)parms.target);
 }
}
