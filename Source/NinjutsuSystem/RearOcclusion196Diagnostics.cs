using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Isolated visual regression fixture. Never runs in a normal game or save.
    public sealed class RearOcclusion196Diagnostics : MapComponent
    {
        bool done; float ready=-1;
        public RearOcclusion196Diagnostics(Map map):base(map){}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("rearfit196test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/north-fit-196-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+8;return;}if(Time.realtimeSinceStartup<ready)return;done=true;
            try{
                Find.TickManager.Pause();
                foreach(var w in Find.WindowStack.Windows.Where(w=>w.GetType().Name.IndexOf("Update",StringComparison.OrdinalIgnoreCase)>=0).ToArray())w.Close();
                var models=new List<Pawn>();
                foreach(string id in new[]{"Ratkin","Human","Kiiro","Axolotl","Wolfein_Race"}){
                    var race=DefDatabase<ThingDef>.GetNamedSilentFail(id)??DefDatabase<ThingDef>.AllDefsListForReading.First(d=>d.race?.Humanlike==true&&d.defName.IndexOf(id,StringComparison.OrdinalIgnoreCase)>=0);
                    var kind=id=="Human"?PawnKindDefOf.Colonist:DefDatabase<PawnKindDef>.AllDefsListForReading.First(k=>k.race==race);
                    Pawn first=null;
                    for(int i=0;i<2;i++){
                        var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoGear:true,fixedGender:Gender.Female));
                        if(id=="Ratkin"){
                            p.story.hairDef=DefDatabase<HairDef>.GetNamed("RK_CR_Bletilla");p.story.HairColor=new Color(.98f,.98f,.98f);
                            p.story.bodyType=BodyTypeDefOf.Thin;p.story.headType=DefDatabase<HeadTypeDef>.GetNamed("RK_HeadType_Head7");
                        }
                        if(first==null)first=p;else{p.story.hairDef=first.story.hairDef;p.story.HairColor=first.story.HairColor;p.story.bodyType=first.story.bodyType;p.story.headType=first.story.headType;}
                        GenSpawn.Spawn(p,CellFinder.RandomClosewalkCellNear(map.Center,map,8),map);p.Rotation=Rot4.North;p.apparel.DestroyAll();models.Add(p);
                    }
                }
                Find.WindowStack.Add(new RearOcclusion196Preview(models));
                Log.Message("[RearFit196] READY 10 models; Ratkin matches Chenxing hair/head/body from the user's save.");
            }catch(Exception e){Log.Error("[RearFit196] FAIL "+e);}
        }
    }
    public sealed class RearOcclusion196Preview : Window
    {
        readonly List<Pawn> models;readonly Dictionary<string,ThingDef> baseline=new Dictionary<string,ThingDef>();
        readonly string[] outfits={"NS_RogueRobe","NS_ClanRobe","NS_FieldCloak"};int race,outfit,direction;bool checkedLayers;
        public RearOcclusion196Preview(List<Pawn> models){this.models=models;forcePause=true;doCloseX=true;draggable=true;Equip();}
        public override Vector2 InitialSize=>new Vector2(Math.Min(1280,UI.screenWidth-32),Math.Min(850,UI.screenHeight-32));
        ThingDef Before(ThingDef original)
        {
            if(baseline.TryGetValue(original.defName,out var result))return result;
            var clone=AccessTools.Method(typeof(object),"MemberwiseClone");
            result=(ThingDef)clone.Invoke(original,null);result.defName=original.defName+"_IsolatedBefore196";
            result.apparel=(ApparelProperties)clone.Invoke(original.apparel,null);result.apparel.shellRenderedBehindHead=false;
            // HAR resolves ApparelProperties back to an owning registered Def.
            // These comparison definitions exist only in this disposable test world.
            DefDatabase<ThingDef>.Add(result);
            baseline[original.defName]=result;return result;
        }
        void Equip()
        {
            var def=DefDatabase<ThingDef>.GetNamed(outfits[outfit]);
            if(!def.apparel.shellRenderedBehindHead)throw new Exception("Missing shellRenderedBehindHead: "+def.defName);
            for(int i=0;i<models.Count;i++){
                var p=models[i];p.apparel.DestroyAll();var garment=(Apparel)ThingMaker.MakeThing(i%2==0?Before(def):def);
                // Before-only clones are not in Kiiro's startup apparel whitelist.
                // Put that comparison garment directly in its worn holder; real
                // corrected garments must still pass the normal Wear validation.
                if(i%2==0)p.apparel.GetDirectlyHeldThings().TryAdd(garment);
                else p.apparel.Wear(garment,false);
                p.Drawer.renderer.SetAllGraphicsDirty();PortraitsCache.SetDirty(p);
            }
            checkedLayers=false;
        }
        public override void DoWindowContents(Rect r)
        {
            var font=Text.Font;Text.Font=GameFont.Medium;
            Widgets.Label(new Rect(0,0,r.width-35,34),"背面遮挡对照：左侧旧设置，右侧修正 / Rear occlusion");Text.Font=GameFont.Small;
            for(int i=0;i<3;i++)if(Widgets.ButtonText(new Rect(i*190,38,184,30),DefDatabase<ThingDef>.GetNamed(outfits[i]).LabelCap)){outfit=i;Equip();}
            for(int i=0;i<5;i++)if(Widgets.ButtonText(new Rect(i*145,76,138,30),models[i*2].def.LabelCap)){race=i;checkedLayers=false;}
            if(Widgets.ButtonText(new Rect(r.width-145,76,140,30),new[]{"North / 背面","East / 侧面","South / 正面","West / 侧面"}[direction])){direction=(direction+1)%4;checkedLayers=false;}
            float width=r.width/2,height=r.height-155;Rot4 rot=new[]{Rot4.North,Rot4.East,Rot4.South,Rot4.West}[direction];
            for(int i=0;i<2;i++){
                var p=models[race*2+i];Widgets.Label(new Rect(i*width+16,118,width-24,26),i==0?"旧：衣领覆盖后脑 / Before":"新：头发遮住衣领 / After");
                GUI.DrawTexture(new Rect(i*width,147,width-8,height),PortraitsCache.Get(p,new Vector2(width-8,height),rot),ScaleMode.ScaleToFit);
            }
            if(!checkedLayers){checkedLayers=true;CheckLayers(rot);}
            Text.Font=font;
        }
        void CheckLayers(Rot4 rot)
        {
            for(int i=0;i<2;i++){
                var p=models[race*2+i];var parms=new PawnDrawParms{pawn=p,facing=rot};float apparel=-1,head=-1;
                AccessTools.Method(typeof(PawnRenderTree),"TraverseTree").Invoke(p.Drawer.renderer.renderTree,new object[]{(Action<PawnRenderNode>)(n=>{
                    if(n.apparel?.def.defName.StartsWith(outfits[outfit],StringComparison.Ordinal)==true)apparel=n.Worker.LayerFor(n,parms);
                    if(n.Props.tagDef==PawnRenderNodeTagDefOf.Head)head=n.Worker.LayerFor(n,parms);
                })});
                bool pass=rot!=Rot4.North||i==0?apparel>=0:apparel>=0&&head>apparel;
                string message="[RearFit196] "+(pass?"PASS ":"FAIL ")+p.def.defName+" "+outfits[outfit]+" "+rot+" "+(i==0?"before":"after")+" apparelLayer="+apparel+" headLayer="+head;
                if(pass)Log.Message(message);else Log.Error(message);
            }
        }
    }
}
