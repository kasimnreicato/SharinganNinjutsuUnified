using System;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    public sealed class FireFlowWindow : Window
    {
        Pawn pawn;int selected,level=3;
        public override Vector2 InitialSize=>new Vector2(460,580);
        public FireFlowWindow(Pawn caster=null){pawn=caster;doCloseX=true;draggable=true;forcePause=false;absorbInputAroundWindow=false;closeOnClickedOutside=false;}
        public override void DoWindowContents(Rect r)
        {
            var l=new Listing_Standard();l.Begin(r);l.Label("火遁流体试验台 · 2.0.215");l.Label("角色："+(pawn?.LabelShort??"请先选择殖民者"));l.Gap();
            if(l.ButtonText("动画质量："+VisualQuality.Name(VfxMod.Settings.quality)))VfxMod.QualityMenu();
            for(int i=0;i<FlowMap.Names.Length;i++)if(l.RadioButton(FlowMap.Names[i],selected==i))selected=i;
            l.Gap();l.Label("忍术等级："+level+"　大小系数："+FireScene.Size(level).ToString("F2"));
            Rect row=l.GetRect(30);for(int i=1;i<=5;i++){int n=i;if(Widgets.ButtonText(new Rect(row.x+(i-1)*78,row.y,72,28),(level==i?"✓ ":"")+i+"级"))level=n;}
            l.Gap();l.Label("实时气流，每次施放略有变化。无伤害试播不扣查克拉；实战按火焰接触造成伤害、积热后点火。");
            if(l.ButtonText("选择落点 · 无伤害试播"))Target(false);
            if(NinjutsuSystem.NinjaLaunchArguments216.Passed("flowfiretest")&&l.ButtonText("选择落点 · 实际忍术（耗蓝、有伤害）"))Target(true);
            if(l.ButtonText("测试墙体：无 → 直墙 → L形 → U形 → 缺口 → 封闭"))FlowTestFixture.NextWall();
            if(l.ButtonText("清除当前地图特效"))(global::NinjutsuSystem.NinjaMapComponents225.Get<FlowMap>(Find.CurrentMap))?.ClearAll();
            var comp=(global::NinjutsuSystem.NinjaMapComponents225.Get<FlowMap>(Find.CurrentMap));l.Label($"活动：{comp?.ActiveCount??0}　热区：{comp?.LastHotCells??0}　最近计算：{comp?.LastUpdateMs??0:F1} ms");
            l.End();
        }
        void Target(bool actual)
        {
            if(pawn?.Spawned!=true)pawn=Find.Selector.SingleSelectedThing as Pawn;
            if(pawn?.Spawned!=true){Messages.Message("请先选中一个殖民者。",MessageTypeDefOf.RejectInput,false);return;}
            Pawn caster=pawn;string id=FlowMap.Abilities[selected];int chosen=level;
            var parameters=new TargetingParameters{canTargetLocations=true,canTargetPawns=true,canTargetBuildings=true,canTargetItems=false};
            Find.Targeter.BeginTargeting(parameters,target=>
            {
                if(caster?.Spawned!=true||!target.Cell.InBounds(caster.Map))return;
                if(!actual){(global::NinjutsuSystem.NinjaMapComponents225.Get<FlowMap>(caster.Map)).Begin(caster,id,target.Cell.ToVector3Shifted(),chosen,true);return;}
                var ability=caster.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(id));
                if(ability==null){Messages.Message("该角色尚未学会此忍术。",MessageTypeDefOf.RejectInput,false);return;}
                (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game)).Set(caster,id,chosen);
                foreach(var comp in ability.EffectComps)comp.Apply(target,target);
            },null,null,null,false);Close(false);
        }
    }
}
