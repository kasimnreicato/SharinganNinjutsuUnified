using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
namespace NinjutsuSystem
{
    public sealed class NorthFit195Diagnostics:MapComponent
    {
        bool done;float ready=-1;
        public NorthFit195Diagnostics(Map m):base(m){}
        public override void MapComponentUpdate()
        {
            if(done||!NinjutsuSystem.NinjaLaunchArguments216.Passed("northfit195test")||!NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest")||!GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/clan-catalog-195-test",StringComparison.OrdinalIgnoreCase))return;
            if(ready<0){ready=Time.realtimeSinceStartup+12;return;}if(Time.realtimeSinceStartup<ready)return;done=true;Find.TickManager.Pause();
            try{
                var models=new List<Pawn>();
                foreach(string id in new[]{"Human","Ratkin","Kiiro","Axolotl","Wolfein_Race"}){
                    var race=DefDatabase<ThingDef>.GetNamedSilentFail(id)??DefDatabase<ThingDef>.AllDefsListForReading.FirstOrDefault(d=>d.race?.Humanlike==true&&d.defName.IndexOf(id,StringComparison.OrdinalIgnoreCase)>=0);
                    if(race==null){Log.Error("[NorthFit195] Missing test race "+id);continue;}
                    var kind=id=="Human"?PawnKindDefOf.Colonist:DefDatabase<PawnKindDef>.AllDefsListForReading.First(k=>k.race==race);
                    Pawn baseline=null;
                    for(int i=0;i<2;i++){
                        var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(kind,Faction.OfPlayer,forceGenerateNewPawn:true,canGeneratePawnRelations:false,forceNoGear:true,fixedGender:Gender.Female));
                        if(baseline==null){baseline=p;EverydayNorthFit195.PreviewBaselines.Add(p.thingIDNumber);}else{p.story.hairDef=baseline.story.hairDef;p.story.HairColor=baseline.story.HairColor;p.story.bodyType=baseline.story.bodyType;p.story.headType=baseline.story.headType;}
                        GenSpawn.Spawn(p,CellFinder.RandomClosewalkCellNear(map.Center,map,8),map);p.Rotation=Rot4.North;p.apparel.DestroyAll();p.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("NS_RogueRobe")),false);p.Drawer.renderer.SetAllGraphicsDirty();models.Add(p);
                    }
                }
                Find.WindowStack.Add(new NorthFit195Preview(models));Log.Message("[NorthFit195] preview models="+models.Count);
            }catch(Exception e){Log.Error("[NorthFit195] FAIL "+e);}
        }
    }
    public sealed class NorthFit195Preview:Window
    {
        readonly List<Pawn> pawns;int direction;int outfit;
        readonly string[] outfits={"NS_RogueRobe","NS_ClanRobe","NS_FieldCloak"};
        public NorthFit195Preview(List<Pawn> pawns){this.pawns=pawns;doCloseX=true;draggable=true;forcePause=true;}
        public override Vector2 InitialSize=>new Vector2(Math.Min(1150,UI.screenWidth-36),Math.Min(800,UI.screenHeight-36));
        public override void DoWindowContents(Rect r)
        {
            Widgets.Label(new Rect(0,0,r.width-35,32),"背面穿戴适配对照 / North apparel fit: upper = original, lower = adjusted");
            for(int i=0;i<3;i++){if(Widgets.ButtonText(new Rect(i*185,38,180,28),DefDatabase<ThingDef>.GetNamed(outfits[i]).LabelCap)){outfit=i;foreach(var p in pawns){p.apparel.DestroyAll();p.apparel.Wear((Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(outfits[i])),false);PortraitsCache.SetDirty(p);}}}
            if(Widgets.ButtonText(new Rect(r.width-170,38,165,28),direction==0?"North / 背面":"South / 正面")){direction=1-direction;foreach(var p in pawns)PortraitsCache.SetDirty(p);}
            float width=r.width/5,height=(r.height-112)/2;
            for(int i=0;i<pawns.Count;i++){
                int column=i/2,row=i%2;float x=column*width,y=105+row*height;
                if(row==0)Widgets.Label(new Rect(x,76,width,26),pawns[i].def.LabelCap);
                GUI.DrawTexture(new Rect(x,y,width,height-12),PortraitsCache.Get(pawns[i],new Vector2(width,height-12),direction==0?Rot4.North:Rot4.South),ScaleMode.ScaleToFit);
            }
        }
    }
}
