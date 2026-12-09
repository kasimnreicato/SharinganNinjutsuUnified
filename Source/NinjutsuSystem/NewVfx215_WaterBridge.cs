using System;
using System.Collections.Generic;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem.Visuals215
{
    internal static class WaterBridge
    {
        internal static bool Enabled=>VfxMod.Settings?.waterFlow==true;
        internal static void Install()
        {
            var h=new Harmony("codex.ninjavfx.water");
            h.Patch(AccessTools.DeclaredMethod(typeof(MapComponent_EarthWaterArts),"Begin",new[]{typeof(Pawn),typeof(string),typeof(LocalTargetInfo)}),prefix:new HarmonyMethod(typeof(WaterBridge),nameof(Begin)));
            h.Patch(AccessTools.DeclaredMethod(typeof(MapComponent_NinjutsuEffects),"StartWaterBullets",new[]{typeof(Pawn),typeof(IntVec3)}),prefix:new HarmonyMethod(typeof(WaterBridge),nameof(Bullets)));
            h.Patch(AccessTools.DeclaredMethod(typeof(MapComponent_EarthWaterArts),"ConductiveWaterContains",new[]{typeof(IntVec3)}),postfix:new HarmonyMethod(typeof(WaterBridge),nameof(Conductive)));
            h.Patch(AccessTools.Method(typeof(Pawn),"GetGizmos"),postfix:new HarmonyMethod(typeof(WaterBridge),nameof(Gizmos)));
            Log.Message("[WaterFlow] 2.0.215 ready: canonical water solver; three independent visual qualities; legacy release payloads bypassed.");
        }
        static bool Begin(Pawn caster,string ability,LocalTargetInfo target)
        {
            if(!Enabled||!WaterFlowMap.Kind(ability,out _)||caster?.Spawned!=true||!target.Cell.InBounds(caster.Map))return true;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(caster.Map)).Begin(caster,ability,target.Cell.ToVector3Shifted(),NinjutsuCastLevel.Level(caster,ability),false,target.Thing??target.Cell.GetFirstPawn(caster.Map));return false;
        }
        static bool Bullets(Pawn caster,IntVec3 target)=>Begin(caster,"NS_WaterBullet",new LocalTargetInfo(target));
        static void Conductive(MapComponent_EarthWaterArts __instance,IntVec3 cell,ref bool __result)
        {if(!__result&&Enabled)__result=(global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(__instance.map)).Conductive(cell);}
        static IEnumerable<Gizmo> Append(Pawn pawn,IEnumerable<Gizmo> previous)
        {
            foreach(var g in previous)yield return g;
            if(pawn?.Spawned==true&&QualityBenchmarkFixture.Requested&&ElementalTestFixture.Available){yield return new Command_Action{defaultLabel="三档帧率测试",defaultDesc="同一镜头、同一忍术和固定流场，交替测量三档对撞帧率。",icon=BaseContent.WhiteTex,action=()=>(global::NinjutsuSystem.NinjaMapComponents225.Get<QualityBenchmarkFixture>(pawn.Map)).Start()};yield return new Command_Action{defaultLabel="动画质量："+VisualQuality.Name(VfxMod.Settings.quality),defaultDesc="切换流畅、普通和极致，仅调整显示细节。",icon=BaseContent.WhiteTex,action=VfxMod.QualityMenu};}
            if(pawn?.Spawned==true&&ElementalTestFixture.Available)yield return new Command_Action{defaultLabel="重播水火对撞",defaultDesc="在隔离测试场重新播放水火对撞，接触后自动暂停。",icon=BaseContent.WhiteTex,action=ElementalTestFixture.Replay};
            if(VfxMod.Testing&&pawn?.Spawned==true&&pawn.IsColonistPlayerControlled)yield return new Command_Action{defaultLabel="水遁试验台",defaultDesc="流体水弹、水柱和水浪。实际技能保留结印、耗蓝与冷却。",icon=BaseContent.WhiteTex,action=()=>Find.WindowStack.Add(new WaterFlowWindow(pawn))};
        }
        static void Gizmos(Pawn __instance,ref IEnumerable<Gizmo> __result){__result=Append(__instance,__result);}
    }
    public sealed class WaterFlowWindow:Window
    {
        readonly Pawn pawn;int selected,level=3;
        public override Vector2 InitialSize=>new Vector2(510,450);
        public WaterFlowWindow(Pawn pawn){this.pawn=pawn;doCloseX=true;draggable=true;}
        public override void DoWindowContents(Rect rect)
        {
            var l=new Listing_Standard();l.Begin(rect);l.Label("水遁流体试验台 2.0.215");l.Gap();
            if(l.ButtonText("动画质量："+VisualQuality.Name(VfxMod.Settings.quality)))VfxMod.QualityMenu();
            for(int i=0;i<WaterFlowMap.Names.Length;i++){int index=i;if(l.ButtonText((selected==i?"✓ ":"")+WaterFlowMap.Names[i]))selected=index;}
            if(l.ButtonText("忍术等级："+level+"（点击切换）"))level=level%5+1;
            if(l.ButtonText("选择落点 · 无伤害试播")){Close();Select(true);}
            if(l.ButtonText("使用实际忍术")){Close();Select(false);}
            if(l.ButtonText("清除本图试播积水"))(global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(pawn?.Map))?.ClearAll();
            if(l.ButtonText("测试墙体："+WaterTestFixture.WallName))WaterTestFixture.NextWall();
            l.Label("积水会保留并继续铺开；碰撞处产生破浪与飞沫。");l.End();
        }
        void Select(bool demo)
        {
            if(pawn?.Spawned!=true)return;string id=WaterFlowMap.Abilities[selected];
            Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=true,canTargetBuildings=true,canTargetPawns=true},target=>
            {
                if(!target.Cell.InBounds(pawn.Map))return;
                if(demo)(global::NinjutsuSystem.NinjaMapComponents225.Get<WaterFlowMap>(pawn.Map)).Begin(pawn,id,target.Cell.ToVector3Shifted(),level,true);
                else
                {
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Verse.Current.Game)).Set(pawn,id,level);
                    var ability=pawn.abilities?.GetAbility(DefDatabase<RimWorld.AbilityDef>.GetNamed(id));
                    if(ability==null){Messages.Message("该角色尚未学会此忍术。",RimWorld.MessageTypeDefOf.RejectInput,false);return;}
                    ability.QueueCastingJob(target,target);
                }
            });
        }
    }
}
