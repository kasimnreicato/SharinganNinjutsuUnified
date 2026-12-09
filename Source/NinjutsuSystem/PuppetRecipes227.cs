using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    /// <summary>指定实例而不是仅限尸体Def；失效后不自动替换成其他尸体。</summary>
    public sealed class Bill_Puppet227:Bill_ProductionWithUft
    {
        public Corpse corpse;public Thing_PuppetVessel227 vessel;public ThingDef metal;public ThingDef appearanceRace;public PuppetPath227 path;
        public Bill_Puppet227(){}
        public Bill_Puppet227(RecipeDef recipe,Precept_ThingStyle style=null):base(recipe,style){metal=ThingDefOf.Steel;}
        public override void ExposeData(){base.ExposeData();Scribe_References.Look(ref corpse,"specificCorpse227");Scribe_References.Look(ref vessel,"specificPuppet227");Scribe_Defs.Look(ref metal,"puppetMetal227");Scribe_Defs.Look(ref appearanceRace,"puppetAppearanceRace229");Scribe_Values.Look(ref path,"puppetPath227");}
        public override string LabelCap=>base.LabelCap+(recipe.GetModExtension<PuppetRecipe227>() is PuppetRecipe227 e&&!e.corpse&&!e.repair&&!e.upgrade?"":((corpse!=null&&!corpse.Destroyed)?" ["+corpse.InnerPawn?.LabelShort+"]":vessel?.Puppet!=null?" ["+vessel.Puppet.LabelShort+"]":" [选择目标]"));
        public override bool IsFixedOrAllowedIngredient(Thing thing)
        {
            var ext=recipe.GetModExtension<PuppetRecipe227>();if(ext==null)return base.IsFixedOrAllowedIngredient(thing);
            if(thing is Corpse c)return ext.corpse&&corpse==c&&PuppetProduction227.ValidCorpse(c);
            if(thing is Thing_PuppetVessel227 v)return vessel==v&&PuppetProduction227.ValidVessel(v,ext);
            ThingDef chosen=ext.repair&&vessel?.Puppet!=null?Puppets227.Profile(vessel.Puppet)?.material:metal;
            if(ext.tier==PuppetTier227.SixPaths&&thing.def.IsStuff&&thing.def.stuffProps.categories.Contains(StuffCategoryDefOf.Metallic)&&chosen!=null&&thing.def!=chosen)return false;
            return base.IsFixedOrAllowedIngredient(thing);
        }
        public override Bill Clone(){var copy=(Bill_Puppet227)base.Clone();copy.corpse=corpse;copy.vessel=vessel;copy.metal=metal;copy.path=path;copy.appearanceRace=appearanceRace;return copy;}
    }
    /// <summary>取消加工时，唯一尸体/傀儡原样退回，不套用原版75%的随机材料返还率。</summary>
    public sealed class UnfinishedPuppet227:UnfinishedThing
    {
        public override void Destroy(DestroyMode mode=DestroyMode.Vanish)
        {
            if(mode==DestroyMode.Cancel)foreach(var t in ingredients.Where(t=>t is Corpse||t is Thing_PuppetVessel227).ToList())
            {ingredients.Remove(t);GameComponent_Puppets227.Current.Secure(t,Creator,MapHeld,PositionHeld);}
            base.Destroy(mode);
        }
    }
    public sealed class RecipeWorker_Puppet227:RecipeWorker
    {
        public override void ConsumeIngredient(Thing ingredient,RecipeDef recipe,Map map){if(ingredient==null||ingredient.Destroyed)return;if(ingredient is Thing_PuppetVessel227 v&&v.Puppet!=null)throw new InvalidOperationException("拒绝消耗仍含傀儡数据的容器");base.ConsumeIngredient(ingredient,recipe,map);}
    }
    [HarmonyPatch(typeof(BillUtility),nameof(BillUtility.MakeNewBill))]
    public static class PuppetBillFactory227
    {
        static bool Prefix(RecipeDef recipe,Precept_ThingStyle precept,ref Bill __result)
        {if(recipe.GetModExtension<PuppetRecipe227>()==null)return true;__result=new Bill_Puppet227(recipe,precept);return false;}
    }
    [HarmonyPatch(typeof(BillStack),nameof(BillStack.AddBill))]
    public static class PuppetBillSelect227
    {
        static void Postfix(Bill bill){if(bill is Bill_Puppet227 b&&b.recipe.GetModExtension<PuppetRecipe227>() is PuppetRecipe227 e&&Current.ProgramState==ProgramState.Playing&&!GenCommandLine.CommandLineArgPassed("puppet227"))Find.WindowStack.Add(new Window_PuppetBill227(b));}
    }
    [HarmonyPatch(typeof(GenRecipe),nameof(GenRecipe.MakeRecipeProducts))]
    public static class PuppetRecipeProducts227
    {
        static bool Prefix(RecipeDef recipeDef,Pawn worker,List<Thing> ingredients,Thing dominantIngredient,IBillGiver billGiver,ref IEnumerable<Thing> __result)
        {
            if(recipeDef.GetModExtension<PuppetRecipe227>()==null)return true;
            var bill=worker?.CurJob?.bill as Bill_Puppet227;
            try{__result=new[]{PuppetProduction227.Produce(recipeDef,ingredients,bill,worker)};return false;}
            catch
            {
                // 原版结束加工前先移除未完成品。异常时把脱离容器的原料退回，避免成为不可存档的悬空实例。
                foreach(var t in ingredients)if(t!=null&&!t.Destroyed&&!t.Spawned&&t.holdingOwner==null)GameComponent_Puppets227.Current.Secure(t,worker,worker?.Map,worker?.Position??IntVec3.Invalid);
                throw;
            }
        }
    }
    public static class PuppetProduction227
    {
        public static bool ValidCorpse(Corpse corpse)=>corpse?.InnerPawn?.RaceProps.Humanlike==true&&!corpse.Destroyed&&!corpse.InnerPawn.Discarded&&Puppets227.Profile(corpse.InnerPawn)==null&&!(corpse is UnnaturalCorpse);
        public static bool ValidVessel(Thing_PuppetVessel227 vessel,PuppetRecipe227 ext)
        {
            if(vessel?.Puppet==null||vessel.Destroyed)return false;var d=Puppets227.Profile(vessel.Puppet);if(d==null)return false;
            if(ext.repair)return vessel.Broken&&d.tier==ext.tier;
            if(!ext.upgrade||vessel.Broken||(int)d.tier!=(int)ext.tier-1)return false;
            if(ext.tier==PuppetTier227.SixPaths&&d.master!=null&&(!Puppets227.HasRinnegan(d.master)||GameComponent_Puppets227.Current.Owned(d.master).Count(p=>Puppets227.Profile(p).tier==PuppetTier227.SixPaths)>=6))return false;
            return true;
        }
        /// <summary>产品立即物化一次，随后原版才消耗原料；容器取出原实例后才允许被消耗。</summary>
        public static Thing_PuppetVessel227 Produce(RecipeDef recipe,List<Thing> ingredients,Bill_Puppet227 bill=null,Pawn worker=null)
        {
            var ext=recipe.GetModExtension<PuppetRecipe227>()??throw new InvalidOperationException("不是傀儡配方");
            Corpse corpse=ingredients.OfType<Corpse>().SingleOrDefault();var old=ingredients.OfType<Thing_PuppetVessel227>().SingleOrDefault();
            if(ext.corpse&&(!ValidCorpse(corpse)||bill!=null&&bill.corpse!=corpse))throw new InvalidOperationException("指定的人形尸体不可用");
            if((ext.repair||ext.upgrade)&&(!ValidVessel(old,ext)||bill!=null&&bill.vessel!=old))throw new InvalidOperationException("指定傀儡与清单不匹配");
            ThingDef material=ext.repair?Puppets227.Profile(old.Puppet).material:ext.tier==PuppetTier227.Basic?ThingDefOf.WoodLog:ext.tier==PuppetTier227.Intermediate?ThingDefOf.Steel:ext.tier==PuppetTier227.Human?ThingDefOf.Plasteel:bill?.metal??ingredients.FirstOrDefault(t=>t.def.IsStuff&&t.def.stuffProps.categories.Contains(StuffCategoryDefOf.Metallic))?.def;
            if(material?.IsStuff!=true)throw new InvalidOperationException("制作材质无效");
            if(ext.tier==PuppetTier227.SixPaths&&!ext.repair&&!ingredients.Any(t=>t.def==material))throw new InvalidOperationException("缺少清单指定金属");
            var output=(Thing_PuppetVessel227)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed(PuppetStorage227.ScrollDef(ext.tier)),material);
            Pawn pawn=null,frame=null;
            try
            {
                if(ext.corpse)pawn=PuppetFactory227.FromCorpse(corpse,ext.tier,material,worker);
                else if(old!=null)pawn=old.Take();
                else pawn=PuppetFactory227.Artificial(ext.tier,material,bill?.appearanceRace??worker?.def);
                if(pawn==null)throw new InvalidOperationException("产品没有傀儡实例");
                var d=Puppets227.Profile(pawn);Pawn previousMaster=null;
                if(ext.corpse&&old?.Puppet!=null)
                {
                    frame=old.Take();previousMaster=Puppets227.Profile(frame).master;PuppetFactory227.TransferEquipment(frame,pawn);Puppets227.Profile(frame).discarding=true;frame.Destroy(DestroyMode.Vanish);
                }
                d.tier=ext.tier;d.material=material;pawn.Drawer?.renderer?.SetAllGraphicsDirty();if(!ext.repair&&ext.tier==PuppetTier227.SixPaths&&bill!=null)d.path=bill.path;d.pendingBreak=false;d.wanted=false;
                if(d.tier==PuppetTier227.SixPaths&&d.master!=null&&GameComponent_Puppets227.Current.HasSixPath(d.master,d.path,pawn))d.master=null;
                if(previousMaster!=null&&!GameComponent_Puppets227.Current.Bind(pawn,previousMaster,out _))d.master=null;
                if(ext.repair){Puppets227.RestoreStructure(pawn);d.pendingBreak=false;}else if(ext.upgrade)Puppets227.Template(pawn,ext.tier);
                Puppets227.Shutdown(pawn,"已封存");if(pawn.Spawned)pawn.DeSpawn();if(!output.Hold(pawn))throw new InvalidOperationException("产品无法收纳傀儡");
                if(bill!=null){bill.corpse=null;bill.vessel=null;}return output;
            }
            catch
            {
                // 意外失败时保住已经取出的唯一Pawn，避免丢失眼睛、装备和来源数据。
                if(frame!=null&&!frame.Destroyed&&!frame.Spawned&&frame.holdingOwner==null&&old!=null)old.Hold(frame);
                if(pawn!=null&&!pawn.Destroyed&&!pawn.Spawned&&pawn.holdingOwner==null)output.Hold(pawn);
                if(output.Puppet!=null){var map=Find.CurrentMap;GameComponent_Puppets227.Current.Secure(output,Puppets227.Profile(output.Puppet)?.master,map,map?.Center??IntVec3.Invalid);}
                else output.Destroy();throw;
            }
        }
    }
    public sealed class Building_PuppetBench227:Building_WorkTable
    {
        public void AddBillMenu()
        {
            var options=def.AllRecipes.Where(r=>r.AvailableNow&&r.defName!="NS_MakePuppetManual227").Select(r=>new FloatMenuOption(r.LabelCap,()=>BillStack.AddBill(r.MakeNewBill()))).ToList();
            Find.WindowStack.Add(new FloatMenu(options.Count>0?options:new List<FloatMenuOption>{new FloatMenuOption("尚未解锁傀儡制作研究",null)}));
        }
        public override string GetInspectString()=>base.GetInspectString()+(BillStack.Count==0?"\n尚未添加制作清单：选择本工作站后点击“添加制作清单”。\n由开启锻造工作的殖民者加工；初级傀儡需要手工3级。":"");
        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach(var option in base.GetFloatMenuOptions(selPawn))yield return option;
            if(selPawn?.Faction!=Faction.OfPlayer||Puppets227.Profile(selPawn)!=null)yield break;
            yield return new FloatMenuOption("添加傀儡制作清单…",AddBillMenu);
        }
        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            yield return new Command_Action{icon=PuppetBehaviour228.Icon("Activate"),defaultLabel="添加制作清单",defaultDesc="选择要制作的傀儡或机关部件。添加后由开启锻造工作的殖民者自动加工。",action=AddBillMenu};
            yield return new Command_Action{icon=PuppetBehaviour228.Icon("Bind"),defaultLabel="傀儡清单设置",action=()=>{var opts=BillStack.Bills.OfType<Bill_Puppet227>().Select(b=>new FloatMenuOption(b.LabelCap,()=>Find.WindowStack.Add(new Window_PuppetBill227(b)))).ToList();Find.WindowStack.Add(new FloatMenu(opts.Count>0?opts:new List<FloatMenuOption>{new FloatMenuOption("先添加需要尸体、晋升或维修目标的清单",null)}));}};
        }
    }
    public sealed class Window_PuppetBill227:Window
    {
        readonly Bill_Puppet227 bill;public override Vector2 InitialSize=>new Vector2(600,480);
        public Window_PuppetBill227(Bill_Puppet227 b){bill=b;doCloseX=true;absorbInputAroundWindow=true;}
        public override void DoWindowContents(Rect rect)
        {
            var ext=bill.recipe.GetModExtension<PuppetRecipe227>();var map=(bill.billStack?.billGiver as Thing)?.Map;var l=new Listing_Standard();l.Begin(rect.ContractedBy(12));l.Label(bill.recipe.LabelCap);l.GapLine();
            if(!ext.corpse&&!ext.repair&&!ext.upgrade)
            {
                if(l.ButtonText("外观种族："+(bill.appearanceRace?.LabelCap??"默认（随制作者种族）")))
                {
                    var choices=new List<FloatMenuOption>{new FloatMenuOption("默认（随制作者种族）",()=>bill.appearanceRace=null)};
                    choices.AddRange(PuppetAppearance229.Sources.Select(r=>new FloatMenuOption(r.LabelCap,()=>bill.appearanceRace=r)));
                    Find.WindowStack.Add(new FloatMenu(choices));
                }
                l.Label("使用该种族原有的人形、发型、耳尾及服装显示。傀儡师提供控制，傀儡不会生成随机人类身世或生活需求。");
            }
            if(ext.corpse&&l.ButtonText("尸体："+(bill.corpse?.InnerPawn?.LabelShort??"必须指定")))
            {
                var options=(map?.listerThings.ThingsInGroup(ThingRequestGroup.Corpse)??new List<Thing>()).OfType<Corpse>().Where(Valid).Select(c=>new FloatMenuOption(c.InnerPawn.LabelShortCap+" · "+c.Position,()=>bill.corpse=c)).ToList();
                Find.WindowStack.Add(new FloatMenu(options.Count>0?options:new List<FloatMenuOption>{new FloatMenuOption("地图上没有可用人形尸体",null)}));
            }
            if((ext.repair||ext.upgrade)&&l.ButtonText("傀儡："+(bill.vessel?.Puppet?.LabelShort??"必须指定")))
            {
                var options=PuppetChanges230.Vessels(map,ext).Select(v=>new FloatMenuOption(v.Puppet.LabelShortCap+" · "+PuppetChanges230.Location(v),()=>{if(!PuppetChanges230.SelectVessel(bill,v,out var why))Messages.Message(why,MessageTypeDefOf.RejectInput,false);})).ToList();Find.WindowStack.Add(new FloatMenu(options.Count>0?options:new List<FloatMenuOption>{new FloatMenuOption("没有符合阶级的已封存/损坏傀儡（含同地图背包）",null)}));
            }
            if(ext.tier==PuppetTier227.SixPaths&&!ext.repair)
            {
                if(l.ButtonText("金属："+(bill.metal?.LabelCap??"钢铁")))Find.WindowStack.Add(new FloatMenu(DefDatabase<ThingDef>.AllDefsListForReading.Where(d=>d.IsStuff&&d.stuffProps.categories.Contains(StuffCategoryDefOf.Metallic)).OrderBy(d=>d.label).Select(d=>new FloatMenuOption(d.LabelCap,()=>bill.metal=d)).ToList()));
                Pawn vesselMaster=bill.vessel?.Puppet!=null?Puppets227.Profile(bill.vessel.Puppet)?.master:null;
                if(l.ButtonText("六道类型："+Puppets227.PathName(bill.path)))Find.WindowStack.Add(new FloatMenu(Enum.GetValues(typeof(PuppetPath227)).Cast<PuppetPath227>().Select(p=>{bool taken=vesselMaster!=null&&GameComponent_Puppets227.Current?.HasSixPath(vesselMaster,p,bill.vessel?.Puppet)==true;return new FloatMenuOption(Puppets227.PathName(p)+(taken?"（原主人已拥有，制成后将解绑）":""),()=>bill.path=p);}).ToList()));
            }
            l.Label("背包中的卷轴选中后会放到携带者脚边供制作人搬取。清单只接受指定实例；目标丢失后暂停，不会改用其他尸体或傀儡。加工可中断，进度和原料保存在未完成构件中。");l.End();
        }
        static bool Valid(Corpse c)=>PuppetProduction227.ValidCorpse(c);
    }
}
