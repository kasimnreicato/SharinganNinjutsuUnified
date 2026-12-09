using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [StaticConstructorOnStartup]
    public static class ApparelFitBoot198
    {
        static bool loading;
        public static bool Allowed=>NinjutsuSystem.NinjaLaunchArguments216.Passed("apparel198test")&&
            GenFilePaths.SaveDataFolderPath.Replace('\\','/').TrimEnd('/').EndsWith("/apparel-198-user-test",StringComparison.OrdinalIgnoreCase);
        static ApparelFitBoot198()
        {
            if(!Allowed)return;
            var harmony=new Harmony("codex.apparel198.isolated");
            harmony.Patch(AccessTools.Method(typeof(QuickStarter),"CheckQuickStart"),prefix:new HarmonyMethod(typeof(ApparelFitBoot198),nameof(Quick)));
            harmony.Patch(AccessTools.Method(typeof(Root_Entry),"Update"),postfix:new HarmonyMethod(typeof(ApparelFitBoot198),nameof(Update)));
        }
        static bool Quick(ref bool __result){if(!Allowed)return true;__result=false;return false;}
        static void Update(){if(!Allowed||loading||LongEventHandler.ShouldWaitForEvent)return;loading=true;GameDataSaveLoader.LoadGame("Apparel198UserCopy");}
    }
    public sealed class ApparelFitDiagnostics198:MapComponent
    {
        static bool done;
        public ApparelFitDiagnostics198(Map map):base(map){}
        public override void MapComponentUpdate()
        {
            if(done||!ApparelFitBoot198.Allowed)return;
            Find.TickManager.Pause();
            var all=Find.Maps.SelectMany(m=>m.mapPawns.AllPawnsSpawned).ToList();
            var cat=all.FirstOrDefault(p=>p.ThingID=="Kiiro_Race103106");
            var axo=all.FirstOrDefault(p=>p.ThingID=="Axolotl1946");
            if(cat==null||axo==null)return;done=true;
            try
            {
                var wolf=all.FirstOrDefault(p=>p.Faction==Faction.OfPlayer&&p.def.defName=="Wolfein_Race");
                if(wolf==null)
                {
                    var kind=DefDatabase<PawnKindDef>.AllDefsListForReading.First(k=>k.race.defName=="Wolfein_Race"&&!k.trader);
                    wolf=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,fixedGender:Gender.Female));
                    GenSpawn.Spawn(wolf,CellFinder.RandomClosewalkCellNear(cat.Position,cat.Map,6),cat.Map);
                }
                var rat=all.FirstOrDefault(p=>p.Faction==Faction.OfPlayer&&p.def.defName=="Ratkin"&&p.LabelShort.Contains("晨星"))??all.First(p=>p.Faction==Faction.OfPlayer&&p.def.defName=="Ratkin");
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.GetType().Name.IndexOf("Update",StringComparison.OrdinalIgnoreCase)>=0).ToArray())w.Close();
                var window=new ApparelFitPreview198(new[]{cat,axo,wolf,rat});window.RunChecks();Find.WindowStack.Add(window);
            }
            catch(Exception ex){Log.Error("[Fit198] FAIL "+ex);}
        }
    }
    public sealed class ApparelFitPreview198:Window
    {
        readonly Pawn[] pawns;
        readonly Dictionary<Pawn,Apparel[]> originals=new Dictionary<Pawn,Apparel[]>();
        readonly Dictionary<string,Apparel> garments=new Dictionary<string,Apparel>();
        readonly string[] ids={null,"headband","NS_CasualWear","NS_TrainingWear","NS_WeightedWear","NS_ScoutWear","NS_MedicWear","NS_AnbuWear","NS_TacticalVest","NS_ClanRobe","NS_RogueRobe","NS_FieldCloak",null};
        readonly string[] names={"原有服装","原衣+护额","日常服","修炼服","负重服","侦察服","医疗服","暗部服","战术马甲","氏族袍","火云袍","斗篷","裸身对照"};
        int outfit=5,direction;bool before;float zoom=1.15f;
        public ApparelFitPreview198(Pawn[] pawns)
        {
            this.pawns=pawns;forcePause=true;doCloseX=true;draggable=true;
            foreach(var p in pawns)originals[p]=p.apparel.WornApparel.ToArray();
        }
        static string BodyState(Pawn p)
        {
            var comp=p.AllComps.FirstOrDefault(c=>c.GetType().FullName=="AlienRace.AlienPartGenerator+AlienComp");
            var fields=new[]{"customDrawSize","customPortraitDrawSize","customHeadDrawSize","customPortraitHeadDrawSize"};
            return p.def.defName+"/"+p.story.bodyType.defName+"/"+p.story.headType.defName+"/"+p.BodySize.ToString("R")+"/"+
                string.Join("/",fields.Select(f=>comp==null?"none":AccessTools.Field(comp.GetType(),f)?.GetValue(comp)?.ToString()??"none"))+"/"+
                HumanlikeMeshPoolUtility.GetHumanlikeBodySetForPawn(p).MeshAt(Rot4.South).bounds+"/"+HumanlikeMeshPoolUtility.GetHumanlikeHeadSetForPawn(p).MeshAt(Rot4.South).bounds;
        }
        Apparel Garment(Pawn p,string id)
        {
            string itemId=before?id:EverydayFit198.ForPawn(p,id).defName;
            string key=p.ThingID+"/"+itemId;
            if(!garments.TryGetValue(key,out var item))
            {
                var def=DefDatabase<ThingDef>.GetNamed(itemId);item=(Apparel)ThingMaker.MakeThing(def,def.MadeFromStuff?GenStuff.DefaultStuffFor(def):null);
                garments.Add(key,item);
            }
            return item;
        }
        void Clear(Pawn p){foreach(var a in p.apparel.WornApparel.ToArray())p.apparel.Remove(a);}
        void Dirty(Pawn p){p.Drawer.renderer.SetAllGraphicsDirty();PortraitsCache.SetDirty(p);}
        void Dress(Pawn p,int mode)
        {
            Clear(p);
            if(mode==12){Dirty(p);return;}
            if(mode<=1||mode==8||mode>=9)foreach(var a in originals[p])p.apparel.Wear(a,false);
            if(mode>=2)p.apparel.Wear(Garment(p,ids[mode]),false);
            if(mode>0)p.apparel.Wear(Garment(p,"NS_NinjaHeadband"),false);
            Dirty(p);
        }
        void Refresh(){foreach(var p in pawns)Dress(p,outfit);}
        public void RunChecks()
        {
            int count=0;
            foreach(var p in pawns)
            {
                string initial=BodyState(p);
                for(int i=0;i<ids.Length;i++)
                {
                    Dress(p,i);if(BodyState(p)!=initial)throw new Exception("Body geometry changed for "+p.ThingID+" outfit="+names[i]);
                    if(originals[p].Any(a=>a.Destroyed))throw new Exception("Native apparel destroyed for "+p.ThingID);
                    count++;
                }
                var tree=p.Drawer.renderer.renderTree;var parms=new PawnDrawParms{pawn=p,facing=Rot4.South};
                var bare=new PawnRenderNode_Apparel(p,new PawnRenderNodeProperties(),tree);bare.apparel=null;
                if(EverydayFit198.Scale(bare,parms)!=Vector2.one||EverydayFit198.Offset(bare,parms)!=Vector3.zero)throw new Exception("Naked render node affected");count++;
                before=true;var generic=Garment(p,"NS_NinjaHeadband");before=false;
                var node=new PawnRenderNode_Apparel(p,new PawnRenderNodeProperties(),tree,generic,true);
                if(EverydayFit198.Scale(node,parms)!=Vector2.one||EverydayFit198.Offset(node,parms)!=Vector3.zero)throw new Exception("Generic item changed by race fitting");count++;
                var training=Garment(p,"NS_TrainingWear");Clear(p);p.apparel.Wear(training,false);
                if(Math.Abs(EverydayGear192.Training(p)-1.15f)>.0001f)throw new Exception("Race training outfit lost bonus");count++;
                Clear(p);float nakedTraining=NinjaResearch156.TrainingSpeed(p,false),nakedMass=MassUtility.Capacity(p);
                var stats=new[]{StatDefOf.MoveSpeed,StatDefOf.AimingDelayFactor,StatDefOf.MedicalTendSpeed,StatDefOf.MedicalTendQuality,StatDefOf.CarryingCapacity};
                var nakedStats=stats.Select(s=>p.GetStatValue(s)).ToArray();
                p.apparel.Wear(training,false);
                if(Math.Abs(NinjaResearch156.TrainingSpeed(p,false)/nakedTraining-1.15f)>.001f||training.TryGetComp<CompApparelBenefits199>()?.SpecialDisplayStats().Any()!=true)throw new Exception("Training pipeline or info display missing");count++;
                Clear(p);p.apparel.Wear(Garment(p,"NS_ScoutWear"),false);
                if(p.GetStatValue(stats[0])<=nakedStats[0]||p.GetStatValue(stats[1])>=nakedStats[1])throw new Exception("Scout wearer speed/aim bonus missing");count++;
                Log.Message("[Fit199] STATS "+p.def.defName+" scout MoveSpeed="+nakedStats[0]+" -> "+p.GetStatValue(stats[0])+" AimingDelay="+nakedStats[1]+" -> "+p.GetStatValue(stats[1]));
                Clear(p);p.apparel.Wear(Garment(p,"NS_MedicWear"),false);
                if(p.GetStatValue(stats[2])<=nakedStats[2]||p.GetStatValue(stats[3])<=nakedStats[3])throw new Exception("Medic wearer tend speed/quality bonus missing");count++;
                Log.Message("[Fit199] STATS "+p.def.defName+" medic TendSpeed="+nakedStats[2]+" -> "+p.GetStatValue(stats[2])+" TendQuality="+nakedStats[3]+" -> "+p.GetStatValue(stats[3]));
                Clear(p);p.apparel.Wear(Garment(p,"NS_TacticalVest"),false);
                if(p.GetStatValue(stats[4])<=nakedStats[4]||Math.Abs(MassUtility.Capacity(p)-nakedMass-10f)>.001f)throw new Exception("Vest actual hauling/inventory capacity bonus missing");count++;
                Log.Message("[Fit199] STATS "+p.def.defName+" vest CarryingCapacity="+nakedStats[4]+" -> "+p.GetStatValue(stats[4])+" MassCapacity="+nakedMass+" -> "+MassUtility.Capacity(p));
                Clear(p);p.apparel.Wear(Garment(p,"NS_WeightedWear"),false);
                if(EverydayGear192.Weights(p,0)!=1.35f||EverydayGear192.Weights(p,2)!=1.35f||EverydayGear192.Weights(p,1)!=1f||p.GetStatValue(stats[0])>=nakedStats[0])throw new Exception("Weighted clothing actual effects missing");count++;
                foreach(var first in ids.Skip(2).Where(id=>id!=null))foreach(var second in ids.Skip(2).Where(id=>id!=null)){
                    if(ApparelUtility.CanWearTogether(EverydayFit198.ForPawn(p,first),EverydayFit198.ForPawn(p,second),p.RaceProps.body))throw new Exception("Ninja body garments can overlap");count++;
                }
                foreach(var id in ids.Skip(2).Where(id=>id!=null)){
                    var def=EverydayFit198.ForPawn(p,id);
                    if(ApparelUtility.CanWearTogether(def,ThingDef.Named("Apparel_BasicShirt"),p.RaceProps.body))throw new Exception("Ninja garment accepts another torso shirt");
                    foreach(var original in originals[p].Where(a=>EverydayRules199.Conflicts(def,a.def)))if(ApparelUtility.CanWearTogether(def,original.def,p.RaceProps.body))throw new Exception("Race-native clothing can protrude under ninja outfit");
                    count++;
                }
                Clear(p);p.apparel.Wear(training,false);p.apparel.Wear(Garment(p,"NS_ScoutWear"),false);
                if(p.apparel.WornApparel.Count(a=>EverydayRules199.BodyClothing(a.def))!=1)throw new Exception("Native Wear did not replace conflicting outfit");count++;
                var extra=Garment(p,"NS_WeightedWear");p.apparel.GetDirectlyHeldThings().TryAdd(extra);
                if(EverydayRules199.Reconcile(p)!=1||extra.Destroyed||p.apparel.WornApparel.Count(a=>EverydayRules199.BodyClothing(a.def))!=1)throw new Exception("Legacy overlap cleanup failed to preserve items");count++;
                foreach(var cached in garments.Where(k=>k.Key.StartsWith(p.ThingID+"/")).Select(k=>k.Value))if(p.inventory.innerContainer.Contains(cached))p.inventory.innerContainer.Remove(cached);
                Log.Message("[Fit199] EFFECTS PASS "+p.def.defName+" training / scout speed+aim / medic speed+quality / vest capacity / weighted training / 100 outfit pairs / legacy inventory preservation");
                foreach(var id in ids.Skip(2).Where(id=>id!=null).Concat(new[]{"NS_NinjaHeadband"}))
                {
                    var def=EverydayFit198.ForPawn(p,id);
                    if(def.defName==id||def.GetModExtension<EverydayGearExtension192>()?.baseApparel!=id)throw new Exception("Separate race item missing "+p.def.defName+"/"+id);
                    if(!DefDatabase<ThingDef>.GetNamed("ElectricTailoringBench").AllRecipes.Any(r=>r.products?.Any(product=>product.thingDef==def)==true))throw new Exception("Tailoring bill missing "+def.defName);
                    var other=pawns.First(o=>o.def!=p.def);if(Garment(p,id).PawnCanWear(other))throw new Exception("Wrong race can wear "+def.defName);
                    var harCanWear=AccessTools.Method(AccessTools.TypeByName("AlienRace.RaceRestrictionSettings"),"CanWear");
                    if(!(bool)harCanWear.Invoke(null,new object[]{def,p.def})||(bool)harCanWear.Invoke(null,new object[]{def,ThingDefOf.Human}))throw new Exception("HAR generation restriction invalid "+def.defName);
                    count++;
                }
                foreach(var id in ids.Skip(2).Where(id=>id!=null))foreach(var rot in new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West}){
                    var fittedNode=new PawnRenderNode_Apparel(p,new PawnRenderNodeProperties(),tree,Garment(p,id),false);
                    var draw=new PawnDrawParms{pawn=p,facing=rot};var native=HumanlikeMeshPoolUtility.GetHumanlikeBodySetForPawn(p).MeshAt(rot);
                    var mesh=ApparelContour199.Fitted(fittedNode,draw,native);
                    if(mesh==native||mesh.vertexCount!=130||EverydayFit198.Scale(fittedNode,draw)!=Vector2.one||EverydayFit198.Offset(fittedNode,draw)!=Vector3.zero)throw new Exception("Contour mesh missing/old shrink applied "+p.ThingID+"/"+id+"/"+rot);
                    count++;
                }
                Dress(p,0);Log.Message("[Fit198] PASS actual subject="+p.ThingID+" label="+p.LabelShort+" geometry="+initial);
            }
            var history=NinjaUpdates194.Archives(new[]{"2.0.000","2.0.999","1.9.000","1.9.999","2.0.198"}.Select(v=>new NinjaUpdateDef194{version=v}));
            if(history.Count!=2||history[0].series!="2.0"||history[0].releases.Count!=3||history[0].releases[0].version!="2.0.999"||history[1].releases.Count!=2)throw new Exception("Archive grouping/order invalid");count++;
            if(NinjaUpdates194.Archives(NinjaUpdates194.Releases).Sum(a=>a.releases.Count)!=NinjaUpdates194.Releases.Count)throw new Exception("Update history entries lost");count++;
            if(NinjaUpdates194.Releases.Count<104||DefDatabase<NinjaUpdateDef194>.GetNamedSilentFail("NS_Update_80")?.version!="2.0.80"||DefDatabase<NinjaUpdateDef194>.GetNamedSilentFail("NS_Update_139")?.version!="2.0.139")throw new Exception("Imported historical release definitions not loaded");count++;
            Refresh();Log.Message("[Fit199] COMPLETE pass="+count+" fail=0; native-body contour meshes, archive series boundaries, actual-save subjects and original body/head unchanged");
        }
        public override Vector2 InitialSize=>new Vector2(Math.Min(1700,UI.screenWidth-30),Math.Min(920,UI.screenHeight-30));
        public override void DoWindowContents(Rect r)
        {
            var font=Text.Font;Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,r.width-40,34),"实际存档适配检查：乌尔丽卡 / 圆魄 / 沃芬样本 / 鼠族");Text.Font=GameFont.Small;
            for(int i=0;i<names.Length;i++)if(Widgets.ButtonText(i==12?new Rect(870,45,139,31):new Rect((i%6)*145,45+(i/6)*35,139,31),names[i])){outfit=i;Refresh();}
            if(Widgets.ButtonText(new Rect(1015,45,170,31),"查看更新归档"))NinjaUpdates194.Open(false);
            if(outfit>0&&outfit!=12&&Widgets.ButtonText(new Rect(1190,45,160,31),"鼠族物品信息"))Find.WindowStack.Add(new Dialog_InfoCard(Garment(pawns[3],outfit==1?"NS_NinjaHeadband":ids[outfit])));
            if(Widgets.ButtonText(new Rect(r.width-255,45,250,31),before?"对照：旧通用物品":"当前：独立种族物品")){before=!before;Refresh();}
            if(Widgets.ButtonText(new Rect(r.width-255,81,120,31),new[]{"背面","右侧","正面","左侧"}[direction])){direction=(direction+1)%4;foreach(var p in pawns)PortraitsCache.SetDirty(p);}
            if(Widgets.ButtonText(new Rect(r.width-130,81,125,31),zoom>1?"缩小":"放大")){zoom=zoom>1?.85f:1.15f;foreach(var p in pawns)PortraitsCache.SetDirty(p);}
            Widgets.Label(new Rect(0,120,r.width,28),names[outfit]+" · "+(before?"原来的通用衣服":"独立物品与配方；只调整衣物，身体、头部和头发规则保持不变"));
            float width=r.width/4,height=r.height-192;var rot=new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West}[direction];
            for(int i=0;i<pawns.Length;i++)
            {
                Widgets.Label(new Rect(i*width+8,153,width-16,30),pawns[i].LabelShort+" · "+(outfit>0&&outfit!=12?Garment(pawns[i],outfit==1?"NS_NinjaHeadband":ids[outfit]).LabelCap:pawns[i].def.LabelCap));
                GUI.DrawTexture(new Rect(i*width,185,width-6,height),PortraitsCache.Get(pawns[i],new Vector2(width-6,height),rot,new Vector3(0,0,.12f),zoom),ScaleMode.ScaleToFit);
            }
            Text.Font=font;
        }
        public override void PostClose(){foreach(var p in pawns)Dress(p,0);base.PostClose();}
    }
}
