using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class HeadbandWardrobe197Diagnostics:MapComponent
    {
        bool done;float ready=-1;int passed,failed;
        public HeadbandWardrobe197Diagnostics(Map map):base(map){}
        void Check(bool value,string name){if(value){passed++;Log.Message("[Wardrobe197] PASS "+name);}else{failed++;Log.Error("[Wardrobe197] FAIL "+name);}}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("headband197test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/headband-197-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+8;return;}if(Time.realtimeSinceStartup<ready)return;done=true;
            try{
                Find.TickManager.Pause();
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.GetType().Name.IndexOf("Update",StringComparison.OrdinalIgnoreCase)>=0).ToArray())w.Close();
                Check(PatchStartup193.Failures==0,"both assemblies initialize without patch failures");
                AccessTools.Method(AccessTools.TypeByName("SharinganCybernetics.NinjaClanService"),"EnsureMissingFactions").Invoke(null,null);
                foreach(string clan in new[]{"Uchiha","Uzumaki","Senju","Kamakura","Shiomi","Tsubaki","Kazamaki","Toishi"}){
                    var faction=Find.FactionManager.AllFactions.First(f=>f.def.defName=="SC_"+clan+"Faction");
                    foreach(string role in new[]{"Ninja","Elite","Trader"}){
                        var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed("SC_"+clan+role),faction,forceGenerateNewPawn:true,canGeneratePawnRelations:false));
                        Check(p.apparel.WornApparel.Any(a=>a.def.defName=="NS_NinjaHeadband")&&
                            p.apparel.WornApparel.Any(a=>EverydayGear192.Own(a.def)&&a.def.apparel.layers.Contains(ApparelLayerDefOf.OnSkin)),clan+role+" native generation wears mod uniform and headband; actualKind="+p.kindDef.defName+" gear="+string.Join(",",p.apparel.WornApparel.Select(a=>a.def.defName)));
                        Check(!p.apparel.WornApparel.Any(a=>a.def.defName=="NS_RogueRobe"),clan+role+" loyal clan does not get rogue robe");
                    }
                }
                int rolls=Enumerable.Range(1,10000).Count(i=>NinjaWardrobe197.Roll(i)<5);
                Check(rolls>=350&&rolls<=650,"stable five-percent fire-cloud roll: "+rolls+"/10000");
                var renegade=Find.FactionManager.AllFactions.First(f=>f.def.defName=="SC_UchihaRenegadeFaction");
                foreach(bool cloud in new[]{false,true}){
                    var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed("SC_UchihaElite"),renegade,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoGear:true));
                    Check(p.apparel.WornApparel.Count==0,"forceNoGear respected for renegade fixture; gear="+string.Join(",",p.apparel.WornApparel.Select(a=>a.def.defName)));
                    p.thingIDNumber=Enumerable.Range(cloud?910000000:920000000,10000).First(i=>(NinjaWardrobe197.Roll(i)<5)==cloud);
                    Check(NinjaWardrobe197.Rogue(p),"renegade faction recognized");NinjaWardrobe197.Apply(p);
                    Check(p.apparel.WornApparel.Any(a=>a.def.defName=="NS_RogueRobe")==cloud,"renegade robe selection "+cloud);
                }
                var friendly=PawnGenerator.GeneratePawn(new PawnGenerationRequest(DefDatabase<PawnKindDef>.GetNamed("SC_UchihaNinja"),Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false));
                var friendlyGear=friendly.apparel.WornApparel.ToArray();
                NinjaWardrobe197.Apply(friendly);Check(friendlyGear.SequenceEqual(friendly.apparel.WornApparel)&&friendlyGear.All(a=>!a.Destroyed),"player clan pawn equipment unchanged by wardrobe; gear="+string.Join(",",friendlyGear.Select(a=>a.def.defName)));
                var hunter=JinchurikiHunt158.EliteForMap160(renegade,map);
                Check(hunter.apparel.WornApparel.Any(a=>a.def.defName=="NS_AnbuWear")&&hunter.apparel.WornApparel.Any(a=>a.def.defName=="NS_NinjaHeadband"),"actual elite assault generator wears mod gear");
                Check(hunter.apparel.WornApparel.Any(a=>a.def.defName=="NS_RogueRobe")== (NinjaWardrobe197.Roll(hunter.thingIDNumber)<5),"elite assault uses same five-percent cloud chance");
                var models=new List<Pawn>();
                foreach(string id in new[]{"Ratkin","Human","Kiiro","Axolotl","Wolfein_Race"}){
                    var race=DefDatabase<ThingDef>.GetNamedSilentFail(id)??DefDatabase<ThingDef>.AllDefsListForReading.First(d=>d.race?.Humanlike==true&&d.defName.IndexOf(id,StringComparison.OrdinalIgnoreCase)>=0);
                    var kind=id=="Human"?PawnKindDefOf.Colonist:DefDatabase<PawnKindDef>.AllDefsListForReading.First(k=>k.race==race);Pawn first=null;
                    for(int i=0;i<2;i++){
                        var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoGear:true,fixedGender:Gender.Female));
                        if(id=="Ratkin"){p.story.hairDef=DefDatabase<HairDef>.GetNamed("RK_CR_Bletilla");p.story.HairColor=new Color(.98f,.98f,.98f);p.story.bodyType=BodyTypeDefOf.Thin;p.story.headType=DefDatabase<HeadTypeDef>.GetNamed("RK_HeadType_Head7");}
                        if(first==null)first=p;else{p.story.hairDef=first.story.hairDef;p.story.HairColor=first.story.HairColor;p.story.bodyType=first.story.bodyType;p.story.headType=first.story.headType;}
                        GenSpawn.Spawn(p,CellFinder.RandomClosewalkCellNear(map.Center,map,9),map);p.Rotation=Rot4.North;p.apparel.DestroyAll();
                        foreach(string item in new[]{"NS_ScoutWear","NS_TacticalVest"})p.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(item)),false);
                        models.Add(p);
                    }
                }
                Find.WindowStack.Add(new Headband197Preview(models));
                Log.Message("[Wardrobe197] COMPLETE passed="+passed+" failed="+failed);
            }catch(Exception e){Log.Error("[Wardrobe197] FAIL "+e);}
        }
    }
    public sealed class Headband197Preview:Window
    {
        readonly List<Pawn> models;int race,direction;float zoom=1.5f;
        public Headband197Preview(List<Pawn> models)
        {
            this.models=models;forcePause=true;doCloseX=true;draggable=true;
            var real=DefDatabase<ThingDef>.GetNamed("NS_NinjaHeadband");var clone=AccessTools.Method(typeof(object),"MemberwiseClone");
            var old=(ThingDef)clone.Invoke(real,null);old.defName="NS_NinjaHeadband_IsolatedBefore197";old.apparel=(ApparelProperties)clone.Invoke(real.apparel,null);old.apparel.drawData=null;
            old.apparel.wornGraphicPath="UI/Diagnostics197/Headband/NinjaHeadband";DefDatabase<ThingDef>.Add(old);
            for(int i=0;i<models.Count;i++){
                var band=(Apparel)ThingMaker.MakeThing(i%2==0?old:real);
                if(i%2==0)models[i].apparel.GetDirectlyHeldThings().TryAdd(band);else models[i].apparel.Wear(band,false);
                models[i].Drawer.renderer.SetAllGraphicsDirty();PortraitsCache.SetDirty(models[i]);
            }
        }
        public override Vector2 InitialSize=>new Vector2(Math.Min(1280,UI.screenWidth-32),Math.Min(850,UI.screenHeight-32));
        public override void DoWindowContents(Rect r)
        {
            var font=Text.Font;Text.Font=GameFont.Medium;Widgets.Label(new Rect(0,0,r.width-40,35),"护额对照：左侧旧设置，右侧修正 / Headband fit");Text.Font=GameFont.Small;
            for(int i=0;i<5;i++)if(Widgets.ButtonText(new Rect(i*145,45,138,32),models[i*2].def.LabelCap))race=i;
            if(Widgets.ButtonText(new Rect(r.width-160,45,155,32),new[]{"North / 背面","East / 侧面","South / 正面","West / 侧面"}[direction]))direction=(direction+1)%4;
            if(Widgets.ButtonText(new Rect(r.width-160,84,155,30),zoom>1?"全身 / Full body":"放大 / Zoom"))zoom=zoom>1?1:1.5f;
            float width=r.width/2,height=r.height-155;Rot4 rot=new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West}[direction];
            for(int i=0;i<2;i++){
                Widgets.Label(new Rect(i*width+16,94,width-30,26),i==0?"旧 / Before":"新 / After");
                GUI.DrawTexture(new Rect(i*width,125,width-8,height),PortraitsCache.Get(models[race*2+i],new Vector2(width-8,height),rot,new Vector3(0,0,.12f),zoom),ScaleMode.ScaleToFit);
            }
            Text.Font=font;
        }
    }
}
