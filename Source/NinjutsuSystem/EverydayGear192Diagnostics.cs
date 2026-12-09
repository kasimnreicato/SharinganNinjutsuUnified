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
    public sealed class EverydayGear192Diagnostics : MapComponent
    {
        bool begun,done;float ready=-1;int passed,failed,phase,start;Pawn owner;Thing drink;readonly List<Pawn> models=new List<Pawn>();
        public EverydayGear192Diagnostics(Map map):base(map){}
        void Check(bool ok,string text){if(ok){passed++;Log.Message("[Everyday192] PASS "+text);}else{failed++;Log.Error("[Everyday192] FAIL "+text);}}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("gear192test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/everyday-192-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+5;return;}if(Time.realtimeSinceStartup<ready)return;
            try{
                if(!begun){begun=true;Begin();return;}
                if(phase==1&&drink.stackCount==1&&owner.CurJob?.def!=JobDefOf.Ingest){Check(true,"inventory drink command completes native Ingest job and consumes exactly one bottle");
                    var layout=GameComponent_CommandDeck163.Current.Layout(owner);layout.carryItems=new List<CarryTarget179>();InventoryLoadout163.SetTarget(layout,drink.def.defName,2);
                    Thing stock=ThingMaker.MakeThing(drink.def);stock.stackCount=5;GenSpawn.Spawn(stock,CellFinder.RandomClosewalkCellNear(owner.Position,map,2),map);
                    var job=InventoryLoadout163.Job(owner,true);Check(job?.def==JobDefOf.TakeInventory&&job.count==1,"custom carry target requests exactly one replacement bottle; job="+job+" held="+InventoryLoadout163.Count(owner,drink.def.defName)+" free="+MassUtility.FreeSpace(owner)+" path="+owner.CanReserveAndReach(stock,PathEndMode.Touch,Danger.Some));Finish();}
                else if(Find.TickManager.TicksGame-start>3000){Check(false,"native ingest timeout: "+owner.CurJob);Finish();}
            }catch(Exception e){Check(false,e.ToString());Finish();}
        }
        void Begin()
        {
            Find.TickManager.Pause();var defs=DefDatabase<ThingDef>.AllDefsListForReading.Where(EverydayGear192.Own).ToList();
            Check(defs.Count==14,"fourteen additions resolved");
            var merchandise=AccessTools.TypeByName("SharinganCybernetics.NinjaMerchandise");
            var listed=(string[])AccessTools.Method(merchandise,"ForClan").Invoke(null,new object[]{"Uchiha"});
            Check(defs.All(d=>listed.Contains(d.defName)),"all fourteen additions present in clan merchant catalogue");
            foreach(var d in defs){
                Check(ContentFinder<Texture2D>.Get(d.graphicData.texPath,false)!=null,d.defName+" inventory texture loaded");
                Check(CarryInventory179.Allowed(d),d.defName+" permitted in custom carry list");
                Check(DefDatabase<RecipeDef>.AllDefsListForReading.Any(r=>r.products.Any(p=>p.thingDef==d)),d.defName+" has a crafting recipe");
            }
            var canWear=AccessTools.Method(AccessTools.TypeByName("AlienRace.RaceRestrictionSettings"),"CanWear");
            var races=new[]{"Human","Ratkin","Kiiro","Axolotl","Wolfein_Race"};
            for(int i=0;i<races.Length;i++){
                var race=DefDatabase<ThingDef>.GetNamedSilentFail(races[i]);
                if(race==null&&races[i]=="Kiiro")race=DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d=>d.race?.Humanlike==true&&d.defName.IndexOf("kiiro",StringComparison.OrdinalIgnoreCase)>=0);
                Check(race!=null,"race loaded "+races[i]);if(race==null)continue;
                var kind=races[i]=="Human"?PawnKindDefOf.Colonist:DefDatabase<PawnKindDef>.AllDefsListForReading.First(k=>k.race==race);
                Pawn p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoGear:true));
                GenSpawn.Spawn(p,CellFinder.RandomClosewalkCellNear(map.Center,map,10),map);models.Add(p);p.apparel.DestroyAll();
                foreach(var d in defs.Where(d=>d.IsApparel)){
                    bool allowed=canWear==null||(bool)canWear.Invoke(null,new object[]{d,race});
                    Check(allowed&&ApparelUtility.HasPartsToWear(p,d),race.defName+" anatomy and HAR allow "+d.defName);
                    var a=(Apparel)ThingMaker.MakeThing(d);a.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal,ArtGenerationContext.Colony);
                    p.apparel.DestroyAll();p.apparel.Wear(a,false);
                    Check(p.apparel.WornApparel.Contains(a),race.defName+" native wear "+d.defName);
                    var method=AccessTools.GetDeclaredMethods(typeof(ApparelGraphicRecordGetter)).First(m=>m.Name=="TryGetGraphicApparel");
                    var args=method.GetParameters().Select((q,j)=>j==0?(object)a:j==1?p.story.bodyType:q.ParameterType==typeof(bool)?(object)false:null).ToArray();
                    bool found=(bool)method.Invoke(null,args);var rec=(ApparelGraphicRecord)args[args.Length-1];
                    Check(found&&rec.graphic!=null&&new[]{Rot4.South,Rot4.East,Rot4.North,Rot4.West}.All(rot=>rec.graphic.MatAt(rot)?.mainTexture!=null),race.defName+" four directional worn materials "+d.defName);
                }
                p.apparel.DestroyAll();p.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_TrainingWear")),false);
                p.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_NinjaHeadband")),false);
                Check(p.apparel.WornApparel.Count==2,race.defName+" headband and training suit coexist");
                Check(Math.Abs(EverydayGear192.Training(p)-1.15f)<.001f,race.defName+" training outfit bonus");
            }
            owner=models[0];ChakraAffinityUtility.Ensure(owner).noChakra=false;ChakraUtility.Ensure(owner);var c=ChakraUtility.Comp(owner);c.chakra=0;
            c.DebugCapacity(1000f);float amount=EverydayGear192.Ramune(owner);Check(Math.Abs(amount-c.Maximum*.1f)<.001f&&amount>20f,"ramune restores ten percent without a flat cap");
            Check(EverydayGear192.Ramune(owner)==0,"ramune interval blocks repeated chakra restoration");
            owner.health.RemoveHediff(owner.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("NS_RamuneCooldown")));
            ChakraAffinityUtility.Get(owner).noChakra=true;Check(EverydayGear192.Ramune(owner)==0,"no-chakra pawn cannot gain chakra from ramune");ChakraAffinityUtility.Get(owner).noChakra=false;
            owner.apparel.DestroyAll();owner.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_WeightedWear")),false);
            Check(EverydayGear192.Weights(owner,0)==1.35f&&EverydayGear192.Weights(owner,2)==1.35f&&EverydayGear192.Weights(owner,1)==1f,"weighted outfit boosts strength and endurance only");
            Check(MedicalCareUtility.AllowsMedicine(MedicalCareCategory.HerbalOrWorse,DefDatabase<ThingDef>.GetNamed("NS_BandagePack")),"bandage allowed for herbal-or-worse medical care");
            var bento=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_MissionBento"));Check(bento.TryGetComp<CompRottable>()?.PropsRot.daysToRotStart==12f,"mission bento remains fresh for twelve days");bento.Destroy();
            drink=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_Ramune"));drink.stackCount=2;owner.inventory.innerContainer.TryAdd(drink,false);
            var entry=NinjaCommandDeck163.Entries(owner).FirstOrDefault(e=>e.key=="daily192:NS_Ramune");Check(entry?.category=="Tools"&&entry.count==2,"ramune appears in equipment panel with inventory count");
            ((Command_Action)entry.command).action();phase=1;start=Find.TickManager.TicksGame;Find.TickManager.CurTimeSpeed=TimeSpeed.Superfast;
        }
        void Finish(){done=true;Find.TickManager.Pause();Find.WindowStack.Add(new EverydayPreview192(models));Log.Message($"[Everyday192] COMPLETE passed={passed} failed={failed}");}
    }
    public sealed class EverydayPreview192 : Window
    {
        readonly List<Pawn> pawns;int selected;readonly List<ThingDef> clothes=DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>EverydayGear192.Own(d)&&d.IsApparel).ToList();
        public EverydayPreview192(List<Pawn> pawns){this.pawns=pawns;doCloseX=true;draggable=true;}
        public override Vector2 InitialSize=>new Vector2(1140,680);
        public override void DoWindowContents(Rect r){
            Widgets.Label(new Rect(0,0,r.width,32),"日常忍者用品 / HAR 穿戴预览");
            for(int i=0;i<clothes.Count;i++)if(Widgets.ButtonText(new Rect((i%6)*180,40+(i/6)*36,176,32),clothes[i].LabelCap)){
                selected=i;foreach(var p in pawns){p.apparel.DestroyAll();p.apparel.Wear((Apparel)ThingMaker.MakeThing(clothes[selected]),false);PortraitsCache.SetDirty(p);}
            }
            for(int i=0;i<pawns.Count;i++){
                var p=pawns[i];float x=i*215;
                Widgets.Label(new Rect(x,128,210,32),p.def.LabelCap);
                GUI.DrawTexture(new Rect(x,165,210,240),PortraitsCache.Get(p,new Vector2(210,240),Rot4.South),ScaleMode.ScaleToFit);
                GUI.DrawTexture(new Rect(x,410,210,185),PortraitsCache.Get(p,new Vector2(210,185),Rot4.East),ScaleMode.ScaleToFit);
            }
        }
    }
}
