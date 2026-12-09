using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public sealed class Window_Puppets227:Window
    {
        Pawn master;Vector2 scroll;public override Vector2 InitialSize=>new Vector2(860,640);
        public Window_Puppets227(Pawn p){master=p;doCloseX=true;absorbInputAroundWindow=true;}
        public override void DoWindowContents(Rect rect)
        {
            if(master==null||!Puppets227.Qualified(master))
            {Widgets.Label(new Rect(15,15,600,35),"选择学会傀儡操控之术的殖民者");if(Widgets.ButtonText(new Rect(15,60,300,35),"选择傀儡师")){var list=(Find.CurrentMap?.mapPawns.FreeColonistsSpawned??new List<Pawn>()).Where(Puppets227.Qualified).Select(p=>new FloatMenuOption(p.LabelShortCap,()=>master=p)).ToList();if(list.Count>0)Find.WindowStack.Add(new FloatMenu(list));}return;}
            var manager=GameComponent_Puppets227.Current;var data=Puppets227.Operator(master);var all=manager.Owned(master).ToList();
            Widgets.Label(new Rect(15,10,800,32),master.LabelShortCap+" · 傀儡术Lv."+(data?.level??1)+" · 普通容量 "+all.Where(p=>Puppets227.Profile(p).online).Sum(p=>Puppets227.Cost(Puppets227.Profile(p).tier))+"/"+(data?.Capacity??6)+"点 · 六道契约 "+all.Count(p=>Puppets227.Profile(p).tier==PuppetTier227.SixPaths)+"/6");
            if(Widgets.ButtonText(new Rect(15,45,240,30),"绑定背包/附近的未绑定卷轴"))
            {
                var candidates=new List<Thing_PuppetVessel227>();if(master.inventory!=null)candidates.AddRange(master.inventory.innerContainer.OfType<Thing_PuppetVessel227>());
                if(master.Spawned)candidates.AddRange(master.Map.listerThings.AllThings.OfType<Thing_PuppetVessel227>().Where(v=>v.Position.InHorDistOf(master.Position,3)));
                var options=candidates.Where(v=>v.Puppet!=null&&Puppets227.Profile(v.Puppet).master==null).Select(v=>new FloatMenuOption(v.Puppet.LabelShortCap,()=>{if(!manager.Bind(v.Puppet,master,out var why))Messages.Message(why,MessageTypeDefOf.RejectInput,false);})).ToList();
                Find.WindowStack.Add(new FloatMenu(options.Count>0?options:new List<FloatMenuOption>{new FloatMenuOption("没有可绑定的卷轴",null)}));
            }
            if(Widgets.ButtonText(new Rect(270,45,160,30),"一键释放"))foreach(var p in all){var v=PuppetStorage227.Vessel(p);if(v!=null&&!v.Broken)PuppetStorage227.Release(v,out _);}
            if(Widgets.ButtonText(new Rect(445,45,160,30),"一键收回"))foreach(var p in all.Where(p=>p.Spawned))PuppetStorage227.Recall(p,out _);
            var view=new Rect(0,0,rect.width-42,Math.Max(rect.height-110,all.Count*90));Widgets.BeginScrollView(new Rect(10,90,rect.width-20,rect.height-100),ref scroll,view);
            float y=0;foreach(var p in all)
            {
                var d=Puppets227.Profile(p);var v=PuppetStorage227.Vessel(p);Widgets.Label(new Rect(5,y,470,30),p.LabelShortCap+" · "+Puppets227.TierName(d.tier)+(d.tier==PuppetTier227.SixPaths?"/"+Puppets227.PathName(d.path):""));
                string status = v?.Broken == true ? "损坏：搬至制作站维修" : p.Spawned
                    ? d.online ? "已激活" : d.reason
                    : v?.autoReleaseAfterTravel == true ? "随行封存，抵达后自动释放" : "已绑定封存，可从面板释放";
                Widgets.Label(new Rect(5,y+30,470,40),status+" · "+(d.material?.LabelCap??"未知材质"));
                if(Widgets.ButtonText(new Rect(480,y+5,90,30),p.Spawned?d.online?"关机":"激活":"释放"))
                {string why=null;if(p.Spawned){if(d.online)manager.Stop(p);else manager.Activate(p,out why);}else if(v!=null&&!v.Broken)PuppetStorage227.Release(v,out why);if(why!=null)Messages.Message(why,MessageTypeDefOf.RejectInput,false);}
                if(p.Spawned&&Widgets.ButtonText(new Rect(580,y+5,90,30),"收回"))PuppetStorage227.Recall(p,out _);
                if (Widgets.ButtonText(new Rect(680,y+5,100,30),"解除绑定") &&
                    !manager.TryUnbind(p, out var unbindReason))
                    Messages.Message(unbindReason, MessageTypeDefOf.RejectInput, false);
                y += 90;
            }
            Widgets.EndScrollView();
        }
    }
}
