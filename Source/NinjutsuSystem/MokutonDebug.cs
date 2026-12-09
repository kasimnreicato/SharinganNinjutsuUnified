using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    public static class MokutonDebug
    {
        private static Pawn[] Selected()=>!Prefs.DevMode?new Pawn[0]:Find.Selector.SelectedObjects.OfType<Pawn>().Where(p=>NinjaDebugCommands.Usable(p)).ToArray();
        [DebugAction("Ninjutsu","木遁：赋予水与土",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Natures(){foreach(var p in Selected()){var a=ChakraAffinityUtility.Ensure(p);a.noChakra=false;a.Unlock(ChakraNature.Water,false);a.Unlock(ChakraNature.Earth,false);ChakraUtility.Ensure(p);Mokuton.Refresh(p);}}
        [DebugAction("Ninjutsu","木遁：植入柱间细胞",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Cells(){foreach(var p in Selected())if(!Mokuton.HasCells(p))p.health.AddHediff(DefDatabase<HediffDef>.GetNamed(Mokuton.Cells));}
        [DebugAction("Ninjutsu","木遁：天生资格（开发测试）",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Innate(){foreach(var p in Selected())if(!Mokuton.NativeTalent(p))p.health.AddHediff(DefDatabase<HediffDef>.GetNamed(Mokuton.Native));}
        [DebugAction("Ninjutsu","木遁：学习全部技能",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Learn()
        {foreach(var p in Selected()){if(!Mokuton.Eligible(p,out _))continue;var c=ChakraUtility.Comp(p);foreach(var art in DefDatabase<WoodArtDef>.AllDefsListForReading.Where(a=>a.art!=WoodArt.BuddhaAssault)){var def=DefDatabase<AbilityDef>.GetNamedSilentFail(art.defName);if(def==null)continue;c.DebugLearn(art.defName);p.abilities.GainAbility(def);}}}
        [DebugAction("Ninjutsu","木遁：设置技能等级",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Levels()
        {var options=Enumerable.Range(1,5).Select(level=>new FloatMenuOption("Lv."+level,()=>{foreach(var p in Selected())foreach(var art in DefDatabase<WoodArtDef>.AllDefsListForReading)SetLevel(p,art.defName,level);})).ToList();Find.WindowStack.Add(new FloatMenu(options));}
        public static void SetLevel(Pawn pawn,string id,int level)
        {
            if(!Prefs.DevMode)return;
            MokutonHeroAPI.SetLevel(pawn,id,level);
        }
        [DebugAction("Ninjutsu","木遁：检查资格与费用",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Inspect()
        {foreach(var p in Selected()){Mokuton.Eligible(p,out string reason);Log.Message("[Mokuton] "+p.LabelShort+": "+(reason??"eligible")+"; "+string.Join("; ",DefDatabase<WoodArtDef>.AllDefsListForReading.Select(a=>a.defName+" Lv."+Mokuton.Level(p,a.defName)+" cost="+MokutonCosts.Quote(p,a.defName))));}}
        [DebugAction("Ninjutsu","木遁：恢复查克拉",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Restore(){foreach(var p in Selected()){var c=ChakraUtility.Comp(p);if(c!=null){c.chakra=c.Maximum;c.naturalEnergy=c.NaturalEnergyMaximum;}}}
        [DebugAction("Ninjutsu","木遁：测试仙人模式",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Sage(){foreach(var p in Selected()){var def=DefDatabase<HediffDef>.GetNamed("NS_SageModeActive");if(!p.health.hediffSet.HasHediff(def))p.health.AddHediff(def);var c=ChakraUtility.Comp(p);if(c!=null)c.naturalEnergy=c.NaturalEnergyMaximum;}}
        [DebugAction("Ninjutsu","木遁：查看当前造物",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void List(){if(!Prefs.DevMode)return;Log.Message("[Mokuton constructs] "+string.Join("\n",NinjaMapComponents225.Get<MapComponent_Mokuton>(Find.CurrentMap).Active.Select(c=>c.UniqueId+" "+c.ArtId+" Lv."+c.SkillLevel+" owner="+c.Owner?.LabelShort+" expires="+c.ExpiresAt+" entity="+c.Entity)));}
        [DebugAction("Ninjutsu","木遁：清理全部临时造物",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void Clear(){if(!Prefs.DevMode)return;foreach(var source in NinjaMapComponents225.Get<MapComponent_Mokuton>(Find.CurrentMap).Active.ToArray())source.Dismiss();}
        [DebugAction("Ninjutsu","木遁：生成测试单位",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        public static void TestPawn()
        {
            if(!Prefs.DevMode)return;var map=Find.CurrentMap;var cell=GenRadial.RadialCellsAround(map.Center,20,true).Where(c=>WoodCombat.Free(c,map)).DefaultIfEmpty(IntVec3.Invalid).First();if(!cell.IsValid)return;
            var p=PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist,Faction.OfPlayer,forceGenerateNewPawn:true,forceNoGear:true,canGeneratePawnRelations:false,fixedBiologicalAge:24));
            MokutonHeroAPI.GrantInnate(p);foreach(var art in DefDatabase<WoodArtDef>.AllDefsListForReading)MokutonHeroAPI.GrantSkill(p,art.defName,5);GenSpawn.Spawn(p,cell,map);p.drafter.Drafted=true;Find.Selector.Select(p);Restore();
        }
    }
}
