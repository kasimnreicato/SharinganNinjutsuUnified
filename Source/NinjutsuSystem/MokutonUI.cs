using System;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class MokutonWindowState { public string search="",branch="";public Vector2 scroll; }
    public static class MokutonUI
    {
        public static void Draw(Pawn pawn,Rect rect,MokutonWindowState state)
        {
            bool eligible=Mokuton.Eligible(pawn,out string reason);var pool=ChakraUtility.Comp(pawn);
            GUI.DrawTexture(new Rect(rect.x,rect.y,40,40),ContentFinder<Texture2D>.Get("UI/Abilities/Mokuton/MokutonBloodline"));
            Widgets.Label(new Rect(rect.x+50,rect.y,rect.width-50,50),eligible?"MW_BloodlineHelp".Translate().ToString():reason);
            Widgets.Label(new Rect(rect.x,rect.y+54,rect.width,26),"MW_Reservoir".Translate(pool?.chakra??0f,pool?.Maximum??0f));
            state.search=Widgets.TextField(new Rect(rect.x,rect.y+84,rect.width-190,30),state.search);
            if(Widgets.ButtonText(new Rect(rect.xMax-180,rect.y+84,180,30),string.IsNullOrEmpty(state.branch)?"MW_All".Translate():Branch(state.branch)))
            {
                var options=DefDatabase<WoodArtDef>.AllDefsListForReading.Select(a=>a.branch).Distinct().Select(b=>new FloatMenuOption(Branch(b),()=>{state.branch=b;state.scroll=Vector2.zero;})).ToList();
                options.Insert(0,new FloatMenuOption("MW_All".Translate(),()=>{state.branch="";state.scroll=Vector2.zero;}));Find.WindowStack.Add(new FloatMenu(options));
            }
            var arts=DefDatabase<WoodArtDef>.AllDefsListForReading.Where(a=>(a.art!=WoodArt.BuddhaAssault||WoodAdvanced.Buddha(pawn)!=null)&&(state.branch==""||state.branch==a.branch)&&(state.search==""||a.LabelCap.ToString().IndexOf(state.search,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
            Rect outer=new Rect(rect.x,rect.y+126,rect.width,rect.height-126);float width=outer.width-18;
            Widgets.BeginScrollView(outer,ref state.scroll,new Rect(0,0,width,arts.Count*126));float y=0;
            foreach(var art in arts)
            {
                var def=DefDatabase<AbilityDef>.GetNamedSilentFail(art.defName);var ability=def==null?null:pawn.abilities?.GetAbility(def);int level=Mokuton.Level(pawn,art.defName);
                Widgets.DrawAltRect(new Rect(0,y,width,120));GUI.DrawTexture(new Rect(8,y+8,34,34),def?.uiIcon??ContentFinder<Texture2D>.Get(art.iconPath));
                Widgets.Label(new Rect(52,y+6,width-60,26),art.LabelCap+" · Lv."+level+" · "+(100f*(pool?.Mastery(art.art==WoodArt.BuddhaAssault?"NS_WoodBuddha":art.defName)??0f)).ToString("0")+"%");
                float cost=MokutonCosts.Quote(pawn,art.defName);
                Widgets.Label(new Rect(12,y+38,width-24,24),Branch(art.branch)+"｜"+"MW_CatalogMetrics".Translate(MokutonCosts.Finite(cost)?cost:0f,MokutonProgression.Range(pawn,art),MasteryUtility.ActualCooldownSeconds(pawn,art.defName),MokutonProgression.Duration(pawn,art)/60f));
                string blocked=null;bool ready=ability!=null&&MokutonCosts.Ready(pawn,art.defName,out blocked);
                if(ability==null)blocked=NinjaRankUtility.CanLearn(pawn,art.defName,out string learning)?"MW_RequiresLearning".Translate().ToString():learning;
                Widgets.Label(new Rect(12,y+66,width-24,44),ready?"MW_ArtReady".Translate().ToString():blocked??reason);
                TooltipHandler.TipRegion(new Rect(0,y,width,120),art.description+"\n"+(def?.description??"MW_RequiresLearning".Translate().ToString()));y+=126;
            }
            Widgets.EndScrollView();
        }
        private static string Branch(string key)=>("MW_Branch"+key).Translate();
    }
}
