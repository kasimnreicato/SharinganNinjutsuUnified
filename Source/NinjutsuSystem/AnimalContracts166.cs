using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.Sound;
namespace NinjutsuSystem {
 public sealed class AnimalContract166:IExposable {
  public Pawn owner,animal;public int recoverUntil;public bool fatalPending;public int lastMap=-1;public int lastGrowth;public bool needsBreak194;internal Job assistJob194;internal int assistJobId194=-1;
  public void ExposeData(){Scribe_References.Look(ref owner,"owner");Scribe_References.Look(ref animal,"animal");Scribe_Values.Look(ref recoverUntil,"recoverUntil");Scribe_Values.Look(ref fatalPending,"fatalPending");Scribe_Values.Look(ref lastMap,"lastMap",-1);Scribe_Values.Look(ref lastGrowth,"lastGrowth");Scribe_Values.Look(ref needsBreak194,"needsBreak194");}
 }
 public sealed class GameComponent_AnimalContracts166:GameComponent,IThingHolder,ISuspendableThingHolder {
  public List<AnimalContract166> contracts=new List<AnimalContract166>();ThingOwner<Pawn> animals;
  private readonly List<AnimalContract166> tickContracts = new List<AnimalContract166>();
  public GameComponent_AnimalContracts166(Game game){animals=new ThingOwner<Pawn>(this,false,LookMode.Deep);}
  public static GameComponent_AnimalContracts166 Current=>(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_AnimalContracts166>(Verse.Current.Game));
  public IThingHolder ParentHolder=>null;public bool IsContentsSuspended=>true;
  public ThingOwner GetDirectlyHeldThings()=>animals;
  public void GetChildHolders(List<IThingHolder> children){if(animals!=null)ThingOwnerUtility.AppendThingHoldersFromThings(children,animals);}
  public bool Holds(Pawn p)=>animals.Contains(p);
  public AnimalContract166 Find(Pawn p)=>contracts.FirstOrDefault(c=>c.animal==p);
  public bool Store(AnimalContract166 c,bool fatal){
   Pawn a=c?.animal;if(a==null||a.Destroyed||a.Dead)return false;fatal|=c.fatalPending||AnimalContracts166.Marked(a)&&AnimalContracts166.Fatal(a);
   if(Holds(a)){if(fatal){c.recoverUntil=Math.Max(c.recoverUntil,AnimalContracts166.Now+60000);AnimalContracts166.Stabilize(a);AnimalContracts166.Mark(a,false);}c.fatalPending=false;return true;}
   if(!a.Spawned||a.holdingOwner!=null&&!ReferenceEquals(a.holdingOwner.Owner,a.Map))return false;
   Map map=a.Map;IntVec3 cell=a.Position;c.lastMap=map.uniqueID;
   a.jobs?.StopAll();a.pather?.StopDead();
   if(a.carryTracker?.CarriedThing!=null&&!a.carryTracker.TryDropCarriedThing(cell,ThingPlaceMode.Near,out _))return false;
   try{a.DeSpawn();if(!animals.TryAdd(a,false))throw new InvalidOperationException("Animal contract holder rejected pawn");}
   catch(Exception e){if(!a.Spawned&&!Holds(a)&&!a.Destroyed)GenSpawn.Spawn(a,cell,map);Log.Warning("[NinjutsuSystem] Contract transfer postponed: "+e.Message);return false;}
   if(fatal){c.recoverUntil=AnimalContracts166.Now+60000;AnimalContracts166.Stabilize(a);}
   AnimalContracts166.Mark(a,false);c.fatalPending=false;AnimalContracts166.Poof(cell,map,c.owner,"Contract_Recall");return true;
  }
  public bool Deploy(AnimalContract166 c,Map map,IntVec3 near,bool summon){
   if(c?.animal==null||c.animal.Dead||c.animal.Destroyed||!Holds(c.animal)||map==null)return false;
   var a=c.animal;IntVec3 cell=AnimalContracts166.SpawnCell(a,map,near);if(!cell.IsValid)return false;
   animals.Remove(a);
   try{GenSpawn.Spawn(a,cell,map,WipeMode.VanishOrMoveAside);if(!a.Spawned)throw new InvalidOperationException("Contract animal did not spawn");}
   catch(Exception e){if(!a.Spawned&&!a.Destroyed)animals.TryAdd(a,false);Log.Warning("[NinjutsuSystem] Summon postponed: "+e.Message);return false;}
   c.lastMap=map.uniqueID;AnimalContracts166.Mark(a,summon);AnimalContracts166.Poof(cell,map,c.owner,summon?"Contract_Summon":null);return true;
  }
  public override void ExposeData(){base.ExposeData();Scribe_Deep.Look(ref animals,"contractAnimals166",this);Scribe_Collections.Look(ref contracts,"animalContracts166",LookMode.Deep);
   if(Scribe.mode==LoadSaveMode.PostLoadInit){animals??=new ThingOwner<Pawn>(this,false,LookMode.Deep);contracts??=new List<AnimalContract166>();contracts.RemoveAll(c=>c?.animal==null);foreach(var c in contracts)SummonGrowth166.Bind(c);}
  }
  public override void GameComponentTick(){
   if (contracts.Count == 0 && animals.Count == 0) return;
   int now=AnimalContracts166.Now;
   tickContracts.Clear();
   tickContracts.AddRange(contracts);
   foreach(var c in tickContracts){
    var a=c.animal;if(a==null||a.Destroyed||a.Dead){contracts.Remove(c);continue;}
    if(a.Spawned&&AnimalContracts166.Marked(a)&&(c.fatalPending||ContractHealth225.Fatal(a)))Store(c,true);
    if(now%250!=0)continue;
    if(c.owner!=null&&!c.owner.Dead&&!c.owner.Destroyed&&c.owner.Faction==Faction.OfPlayer){
     SummonGrowth166.Comp(a)?.AddExperience(Mathf.Max(0,now-c.lastGrowth)/60000f*NinjutsuBalance.S.contractTimeExperience,false);c.lastGrowth=now;
    }
    if(Holds(a))foreach(var injury in a.health.hediffSet.hediffs.OfType<Hediff_Injury>().Where(i=>!i.IsPermanent()).ToList())injury.Heal(.5f);
    if(c.owner==null||c.owner.Dead||c.owner.Destroyed||c.owner.Faction!=Faction.OfPlayer){
     if(a.Spawned){AnimalContracts166.Mark(a,false);var growth=SummonGrowth166.Comp(a);growth?.Unbind();contracts.Remove(c);continue;}
     if(now<c.recoverUntil)continue;
     var map=Verse.Find.Maps.FirstOrDefault(m=>m.IsPlayerHome)??Verse.Find.Maps.FirstOrDefault(m=>m.uniqueID==c.lastMap);
     if(map!=null&&Deploy(c,map,map.Center,false)){var growth=SummonGrowth166.Comp(a);growth?.Unbind();contracts.Remove(c);}
    }else if(a.Spawned&&AnimalContracts166.Marked(a))AnimalContracts166.Assist(c);
   }
   tickContracts.Clear();
   // Unlinked held animals are kept, then returned safely rather than discarded.
   if(animals.Count>0&&now%250==0)foreach(var a in animals.Cast<Pawn>().ToList().Where(p=>Find(p)==null)){
    var home=Verse.Find.Maps.FirstOrDefault(m=>m.IsPlayerHome);if(home==null)continue;
    var c=new AnimalContract166{animal=a};if(Deploy(c,home,home.Center,false)){AnimalContracts166.Mark(a,false);SummonGrowth166.Comp(a)?.Unbind();}
   }
  }
 }
 [StaticConstructorOnStartup]public static class AnimalContracts166 {
  // 226：显示与属性倍率改由品阶配置读取，不再统一叠加20%伤害。
  public static int Now=>Find.TickManager?.TicksGame??0;
  public static string T(string k,params NamedArgument[] args)=>("NAC_"+k).Translate(args);
  static AnimalContracts166(){var previous=NinjaCommandDeck163.Summons;NinjaCommandDeck163.Summons=p=>(previous?.Invoke(p)??Enumerable.Empty<DeckSummon163>()).Concat(Entries(p));}
  public static bool OwnerReady(Pawn p)=>p?.Spawned==true&&p.Faction==Faction.OfPlayer&&p.RaceProps.Humanlike&&!p.Dead&&!p.Downed&&!p.InMentalState&&!CloneCreationRules.IsTemporaryClone(p)&&ChakraUtility.Comp(p)!=null;
  public static float Cost(Pawn animal)=>Cost(SummonGrowth166.Comp(animal)?.master??GameComponent_AnimalContracts166.Current?.Find(animal)?.owner,animal);
  public static float Cost(Pawn summoner,Pawn animal)=>SummonTiers226.ChakraCost(summoner,SummonGrowth166.Tier(animal));
  public static bool Marked(Pawn a){var d=DefDatabase<HediffDef>.GetNamedSilentFail("NS_ContractSummon166");return d!=null&&a?.health?.hediffSet.HasHediff(d)==true;}
  public static void Mark(Pawn a,bool active){
   var def=DefDatabase<HediffDef>.GetNamed("NS_ContractSummon166");var h=a.health.hediffSet.GetFirstHediffOfDef(def);
   if(active&&h==null)a.health.AddHediff(def);else if(!active&&h!=null)a.health.RemoveHediff(h);
   a.Drawer?.renderer?.SetAllGraphicsDirty();
  }
  public static bool CanSign(Pawn owner,Pawn animal,out string reason){
   reason=T("NeedTamed");if(!OwnerReady(owner)||animal?.Spawned!=true||animal.Map!=owner.Map||!animal.RaceProps.Animal||animal.Faction!=Faction.OfPlayer||animal.Dead||animal.Downed||animal.InMentalState||TailedBeasts.IsUnique(animal)||CloneCreationRules.IsTemporaryClone(animal))return false;
   if(GameComponent_AnimalContracts166.Current.Find(animal)!=null){reason=T("AlreadyContracted");return false;}
   if(!ChakraUtility.CanPay(owner,25)){reason=T("NeedChakra",25);return false;}
   if(!owner.CanReach(animal,PathEndMode.Touch,Danger.Some)){reason="NoPath".Translate();return false;}
   reason=null;return true;
  }
  public static bool Sign(Pawn owner,Pawn animal){
   if(!CanSign(owner,animal,out _)||owner.Position.DistanceToSquared(animal.Position)>2)return false;
   var state=GameComponent_AnimalContracts166.Current;var c=new AnimalContract166{owner=owner,animal=animal,lastGrowth=Now};state.contracts.Add(c);
   if(!state.Store(c,false)){state.contracts.Remove(c);return false;}
   if(!ChakraUtility.TrySpend(owner,25)){state.Deploy(c,owner.Map,owner.Position,false);state.contracts.Remove(c);return false;}
   SummonGrowth166.Bind(c);return true;
  }
  public static void OrderSign(Pawn owner,Pawn animal){
   if(!CanSign(owner,animal,out var reason)){Messages.Message(reason,MessageTypeDefOf.RejectInput,false);return;}
   owner.jobs.TryTakeOrderedJob(JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_SignAnimalContract166"),animal));
  }
  public static void ChooseAnimal(Pawn owner){
   if(!OwnerReady(owner)){Messages.Message(T("NeedNinja"),MessageTypeDefOf.RejectInput,false);return;}
   Find.Targeter.BeginTargeting(new TargetingParameters{canTargetPawns=true,canTargetAnimals=true,canTargetHumans=false,canTargetMechs=false,
     validator=t=>t.Thing is Pawn a&&CanSign(owner,a,out _)},t=>OrderSign(owner,t.Pawn),caster:owner);
  }
  public static FloatMenuOption SignOption(Pawn owner,Pawn animal){
   if(animal?.RaceProps.Animal!=true||animal.Faction!=Faction.OfPlayer)return null;
   bool enabled=CanSign(owner,animal,out string reason);return new FloatMenuOption(T("Sign")+(enabled?"":" ("+reason+")"),enabled?(Action)(()=>OrderSign(owner,animal)):null);
  }
  public static IntVec3 SpawnCell(Pawn animal,Map map,IntVec3 near){
   if(map==null||!near.InBounds(map))return IntVec3.Invalid;
   return GenRadial.RadialCellsAround(near,6f,true).Where(c=>c.InBounds(map)&&c.Standable(map)&&!c.Fogged(map)&&c.GetEdifice(map)==null&&c.GetFirstPawn(map)==null&&
     !c.GetThingList(map).Any(t=>t is Fire||GenSpawn.SpawningWipes(animal.def,t.def))&&GenSpawn.CanSpawnAt(animal.def,c,map)).DefaultIfEmpty(IntVec3.Invalid).First();
  }
  public static bool CanSummon(AnimalContract166 c,out string reason){
   reason=T("NeedNinja");if(c==null||!OwnerReady(c.owner)||c.animal==null||c.animal.Dead||c.animal.Destroyed)return false;
   if(c.animal.Spawned){reason=T("Deployed");return false;}
   if(Now<c.recoverUntil){reason=T("Recovering",Mathf.CeilToInt((c.recoverUntil-Now)/2500f));return false;}
   if(!GameComponent_AnimalContracts166.Current.Holds(c.animal)){reason=T("Unavailable");return false;}
   var growth=SummonGrowth166.Comp(c.animal);if(growth==null||!growth.tierAssigned226||growth.master!=c.owner)SummonGrowth166.Bind(c);
   if(!SummonTiers226.CanConsumeChakraForSummon(c.owner,SummonGrowth166.Tier(c.animal))){reason=T("NeedChakra",Cost(c.owner,c.animal).ToString("0.##"));return false;}
   if(!SpawnCell(c.animal,c.owner.Map,c.owner.Position).IsValid){reason=T("NoSpace");return false;}
   reason=null;return true;
  }
  public static bool Summon(AnimalContract166 c){
   if(!CanSummon(c,out var reason)){Messages.Message(reason,MessageTypeDefOf.RejectInput,false);return false;}
   if(!GameComponent_AnimalContracts166.Current.Deploy(c,c.owner.Map,c.owner.Position,true))return false;
   if(!SummonTiers226.TryConsumeChakraForSummon(c.owner,SummonGrowth166.Tier(c.animal))){GameComponent_AnimalContracts166.Current.Store(c,false);return false;}return true;
  }
  public static bool Recall(AnimalContract166 c)=>c!=null&&OwnerReady(c.owner)&&GameComponent_AnimalContracts166.Current.Store(c,false);
  public static bool Release(AnimalContract166 c){
   if(c==null||!OwnerReady(c.owner)||Now<c.recoverUntil||c.fatalPending||Fatal(c.animal))return false;
   var state=GameComponent_AnimalContracts166.Current;if(!c.animal.Spawned&&!state.Deploy(c,c.owner.Map,c.owner.Position,false))return false;
   Mark(c.animal,false);var growth=SummonGrowth166.Comp(c.animal);growth?.Unbind();state.contracts.Remove(c);return true;
  }
  public static bool Fatal(Pawn a)=>a.health.ShouldBeDeadFromRequiredCapacity()!=null||a.health.ShouldBeDeadFromLethalDamageThreshold()||PawnCapacityUtility.CalculatePartEfficiency(a.health.hediffSet,a.RaceProps.body.corePart)<=.0001f||a.health.hediffSet.hediffs.Any(h=>h.CauseDeathNow());
  public static void Stabilize(Pawn a){
   // The marker prevents death until the real pawn is safely in the holder.
   // Re-establish viable organs; the forced one-day recovery prevents instant reuse.
   foreach(var h in a.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().ToList())a.health.RestorePart(h.Part,checkStateChange:false);
   foreach(var h in a.health.hediffSet.hediffs.OfType<Hediff_Injury>().ToList())h.Heal(Mathf.Max(0,h.Severity-.1f));
   foreach(var h in a.health.hediffSet.hediffs.Where(h=>h.CauseDeathNow()).ToList())h.Severity*=.25f;
   foreach(var h in a.health.hediffSet.hediffs.Where(h=>h.def.isBad).OrderByDescending(h=>h.Severity).ToList()){if(!Fatal(a))break;a.health.RemoveHediff(h);}
  }
  public static void Poof(IntVec3 cell,Map map,Pawn owner=null,string audio=null){
   if(map==null||!cell.InBounds(map))return;var pos=cell.ToVector3Shifted();FleckMaker.ThrowSmoke(pos,map,2.2f);FleckMaker.ThrowDustPuff(pos,map,1.5f);
   if(audio!=null&&NinjutsuStageAudio.Handles(audio,"release")){if(audio=="Contract_Summon"&&ContractChannel191.Completing)NinjutsuStageAudio.Release(owner,audio);else NinjutsuStageAudio.Manual(owner,audio);return;}
   (DefDatabase<SoundDef>.GetNamedSilentFail("Psycast_Skip_Exit")??SoundDefOf.Psycast_Skip_Entry)?.PlayOneShot(new TargetInfo(cell,map));
  }
  public static void Assist(AnimalContract166 c){
   var a=c.animal;var p=c.owner;if(!a.Spawned||!p.Spawned||a.Map!=p.Map||a.Downed||a.InMentalState||a.stances?.stunner?.Stunned==true||(a.CurJob?.playerForced==true&&!IsAssist194(c,a.CurJob)))return;
   if(YieldForNeeds194(c))return;
   if(a.mindState.lastJobTag==JobTag.SatisfyingNeeds||a.CurJob?.def==JobDefOf.Ingest||a.CurJob?.def==JobDefOf.LayDown||a.CurJob?.def.joyKind!=null)return;
   Pawn foe=p.Map.mapPawns.AllPawnsSpawned.Where(e=>e!=a&&!e.Dead&&!e.Downed&&e.HostileTo(p)&&e.HostileTo(a)&&e.Position.InHorDistOf(p.Position,14)&&GenSight.LineOfSight(a.Position,e.Position,a.Map,true)).OrderBy(e=>e.Position.DistanceToSquared(p.Position)).FirstOrDefault();
   if(foe!=null&&a.CanReach(foe,PathEndMode.Touch,Danger.Deadly)){
    if(a.CurJob?.def==JobDefOf.AttackMelee&&a.CurJob.targetA.Thing==foe)return;
    StartAssist194(c,JobMaker.MakeJob(JobDefOf.AttackMelee,foe));return;
   }
   if(a.Position.InHorDistOf(p.Position,5)||a.pather.Moving)return;
   var cell=SpawnCell(a,p.Map,p.Position);if(cell.IsValid&&a.CanReach(cell,PathEndMode.OnCell,Danger.Some))StartAssist194(c,JobMaker.MakeJob(JobDefOf.Goto,cell));
  }
  internal static bool YieldForNeeds194(AnimalContract166 c){
   var a=c.animal;var n=a.needs;
   if((n?.food?.CurLevelPercentage??1)<.30f||(n?.rest?.CurLevelPercentage??1)<.25f||(n?.joy?.CurLevelPercentage??1)<.25f)c.needsBreak194=true;
   if(c.needsBreak194&&(n?.food==null||n.food.CurCategory==HungerCategory.Fed)&&(n?.rest?.CurLevelPercentage??1)>=.75f&&(n?.joy?.CurLevelPercentage??1)>=.65f)c.needsBreak194=false;
   if(!c.needsBreak194)return false;
   // Only cancel our own follow/attack job; let the animal's original think tree choose food, rest and modded recreation.
   if(IsAssist194(c,a.CurJob)){c.assistJob194=null;c.assistJobId194=-1;a.jobs.EndCurrentJob(JobCondition.InterruptForced);}
   return true;
  }
  static bool IsAssist194(AnimalContract166 c,Job job)=>job!=null&&ReferenceEquals(job,c.assistJob194)&&job.loadID==c.assistJobId194;
  static void StartAssist194(AnimalContract166 c,Job job){job.expiryInterval=250;job.checkOverrideOnExpire=true;c.assistJob194=job;c.assistJobId194=job.loadID;c.animal.jobs.StartJob(job,JobCondition.InterruptForced);}
  static IEnumerable<DeckSummon163> Entries(Pawn p){
   var state=GameComponent_AnimalContracts166.Current;if(state==null)yield break;
   foreach(var c in state.contracts.Where(c=>c.owner==p&&c.animal!=null&&!c.animal.Dead&&!c.animal.Destroyed)){
    bool can=CanSummon(c,out string why);yield return new DeckSummon163{animal=c.animal,growth=SummonGrowth166.Description(c.animal),status=c.animal.Spawned?T("Deployed"):Now<c.recoverUntil?T("Recovering",Mathf.CeilToInt((c.recoverUntil-Now)/2500f)):T("Ready"),
     summon=can?(Action)(()=>ContractChannel191.OrderSummon(c)):null,recall=c.animal.Spawned?(Action)(()=>Recall(c)):null,
     release=OwnerReady(p)&&Now>=c.recoverUntil&&!c.fatalPending&&!Fatal(c.animal)?(Action)(()=>Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(T("ReleaseConfirm",c.animal.LabelShortCap),()=>Release(c)))):null,
     unavailable=why,cost=Cost(c.owner,c.animal)};
   }
  }
 }
 public sealed class JobDriver_SignAnimalContract166:JobDriver {
  public override bool TryMakePreToilReservations(bool errorOnFailed)=>pawn.Reserve(job.targetA,job,1,-1,null,errorOnFailed);
  protected override IEnumerable<Toil> MakeNewToils(){
   this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
   this.FailOn(()=>!AnimalContracts166.OwnerReady(pawn)||job.targetA.Pawn.Dead||job.targetA.Pawn.InMentalState||job.targetA.Pawn.Faction!=Faction.OfPlayer);
   int nextPath=0,started=AnimalContracts166.Now;
   var approach=ToilMaker.MakeToil("ApproachContractAnimal");approach.defaultCompleteMode=ToilCompleteMode.Never;
   Action step=()=>{
    var animal=job.targetA.Pawn;
    if(pawn.Position.DistanceToSquared(animal.Position)<=2){animal.pather?.StopDead();animal.jobs?.StopAll();pawn.pather.StopDead();ReadyForNextToil();return;}
    int now=AnimalContracts166.Now;if(now-started>2500){EndJobWith(JobCondition.Incompletable);return;}
    if(now>=nextPath){nextPath=now+15;pawn.pather.StartPath(animal,PathEndMode.Touch);}
   };
   approach.initAction=step;approach.tickAction=step;yield return approach;
   job.SetTarget(TargetIndex.B,pawn);
   var charge=ContractChannel191.Charge(pawn,"Contract_Sign191",AnimalContracts166.T("Sign"),
    ()=>1f-ticksLeftThisToil/(float)ContractChannel191.Ticks,
    ()=>EndJobWith(JobCondition.Incompletable),
    ()=>AnimalContracts166.CanSign(pawn,job.targetA.Pawn,out _)&&pawn.Position.DistanceToSquared(job.targetA.Pawn.Position)<=2&&pawn.stances?.stunner?.Stunned!=true);
   Job hold=null;charge.initAction+=()=>{hold=JobMaker.MakeJob(JobDefOf.Wait_MaintainPosture);hold.expiryInterval=ContractChannel191.Ticks+5;job.targetA.Pawn.jobs.StartJob(hold,JobCondition.InterruptForced);};
   charge.AddFinishAction(()=>{var a=job.targetA.Pawn;if(a?.CurJob==hold)a.jobs.EndCurrentJob(JobCondition.InterruptForced);});
   yield return charge;
   yield return Toils_General.Do(()=>{if(!AnimalContracts166.Sign(pawn,job.targetA.Pawn))Messages.Message(AnimalContracts166.T("Unavailable"),MessageTypeDefOf.RejectInput,false);});
  }
 }
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.Kill))]public static class ContractLethalRetreat166 {
  [HarmonyPriority(Priority.First)]public static bool Prefix(Pawn __instance){var c=GameComponent_AnimalContracts166.Current?.Find(__instance);if(c==null||!AnimalContracts166.Marked(__instance))return true;c.fatalPending=true;return false;}
 }
 [HarmonyPatch(typeof(Pawn),nameof(Pawn.DropAndForbidEverything))]public static class ContractRetainsEquipment166 {
  public static bool Prefix(Pawn __instance)=>__instance?.RaceProps.Animal!=true||!AnimalContracts166.Marked(__instance)||GameComponent_AnimalContracts166.Current?.Find(__instance)==null;
 }
 [HarmonyPatch(typeof(PawnRenderer),"GetDrawParms")]public static class ContractAnimalScale166 {
  public static void Postfix(Pawn ___pawn,PawnRenderFlags flags,ref PawnDrawParms __result){if((flags&PawnRenderFlags.Portrait)==0&&___pawn?.RaceProps.Animal==true&&AnimalContracts166.Marked(___pawn))__result.matrix=__result.matrix*Matrix4x4.Scale(Vector3.one*SummonGrowth166.DrawScale(___pawn));}
 }
#if RIMWORLD_1_7
 public sealed class FloatMenuOptionProvider_AnimalContract166:FloatMenuOptionProvider {
  protected override bool Drafted=>true;protected override bool Undrafted=>true;protected override bool Multiselect=>false;
  public override IEnumerable<FloatMenuOption> GetOptionsFor(Thing clickedThing,FloatMenuContext context){if(clickedThing is Pawn a){var o=AnimalContracts166.SignOption(context.FirstSelectedPawn,a);if(o!=null)yield return o;}}
 }
#else
 [HarmonyPatch(typeof(Thing),nameof(Thing.GetFloatMenuOptions))]public static class AnimalContractMenu166 {
  public static void Postfix(Thing __instance,Pawn selPawn,ref IEnumerable<FloatMenuOption> __result){if(__instance is Pawn a){var o=AnimalContracts166.SignOption(selPawn,a);if(o!=null)__result=__result.Concat(new[]{o});}}
 }
#endif
}
