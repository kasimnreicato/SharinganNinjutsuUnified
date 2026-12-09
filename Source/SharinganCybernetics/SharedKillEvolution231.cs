using System;
using System.Collections.Generic;
using System.Linq;
using NinjutsuSystem;
using Verse;

namespace SharinganCybernetics
{
    /// <summary>
    /// 一个角色只有一份击杀总数。各在用阶段记录进入该阶段时的总数，
    /// 因此同阶段双眼共享进度，不会把一次击杀分给左眼或右眼。
    /// 不同阶段的眼睛也读取同一个总数，但分别使用各阶段的升级门槛。
    /// </summary>
    public sealed class SharinganKillPool231 : IExposable
    {
        public int kills;
        public Dictionary<string,int> stageStarts=new Dictionary<string,int>();
        private List<string> keys;
        private List<int> values;

        public int Progress(string stage)=>stageStarts.TryGetValue(stage,out int start)?Math.Max(0,kills-start):0;

        public void ExposeData()
        {
            Scribe_Values.Look(ref kills,"kills",0);
            Scribe_Collections.Look(ref stageStarts,"stageStarts",LookMode.Value,LookMode.Value,ref keys,ref values);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                kills=Math.Max(0,kills);
                stageStarts=stageStarts??new Dictionary<string,int>();
            }
        }
    }

    /// <summary>
    /// 只在实际击杀或显示眼睛说明时访问；没有 Tick、地图扫描或每眼轮询。
    /// 字典跟随角色保存，离图、存取眼睛和重载不会复制或丢失整份击杀池。
    /// </summary>
    public sealed class GameComponent_SharinganKillEvolution231 : GameComponent
    {
        private Dictionary<Pawn,SharinganKillPool231> pools=new Dictionary<Pawn,SharinganKillPool231>();
        private List<Pawn> keys;
        private List<SharinganKillPool231> values;
        public GameComponent_SharinganKillEvolution231(Game game){}
        public static GameComponent_SharinganKillEvolution231 Current=>NinjaMapComponents225.Get<GameComponent_SharinganKillEvolution231>(Verse.Current.Game);
        public int Total(Pawn pawn)=>pawn!=null&&pools.TryGetValue(pawn,out var pool)?pool.kills:0;

        private static List<Hediff> Eyes(Pawn pawn)=>pawn.health.hediffSet.hediffs
            .Where(h=>h.Part!=null&&SharinganKillRules.EligibleTier(h.def.defName,true)&&h.TryGetComp<HediffComp_SharinganEvolution>()!=null).ToList();

        /// <summary>兼容旧存档：同阶段旧进度取较大值，不相加制造额外进度。</summary>
        private static void Synchronize(SharinganKillPool231 pool,List<Hediff> eyes)
        {
            var active=new HashSet<string>(eyes.Select(h=>h.def.defName));
            foreach(string gone in pool.stageStarts.Keys.Where(k=>!active.Contains(k)).ToArray())pool.stageStarts.Remove(gone);
            foreach(var group in eyes.GroupBy(h=>h.def.defName))
                if(!pool.stageStarts.ContainsKey(group.Key))
                    pool.stageStarts[group.Key]=pool.kills-group.Max(h=>h.TryGetComp<HediffComp_SharinganEvolution>().Progress);
        }

        public int Progress(Pawn pawn,Hediff eye)
        {
            if(pawn==null||eye==null)return 0;
            if(pools.TryGetValue(pawn,out var pool)&&pool.stageStarts.ContainsKey(eye.def.defName))return pool.Progress(eye.def.defName);
            // 尚未发生新击杀时，说明也正确展示同阶段双眼已保存的共享值。
            return Eyes(pawn).Where(h=>h.def==eye.def).Select(h=>h.TryGetComp<HediffComp_SharinganEvolution>().Progress).DefaultIfEmpty(0).Max();
        }

        public bool RecordKill(Pawn killer,Pawn victim)
        {
            killer=CloneTacticsPolicy.Source(killer)??killer;
            // 保留旧版有效目标规则；只由原生 Pawn.Kill 的新死亡事件入口调用。
            if(SharinganModEntry.Settings?.enableKillEvolution!=true||killer?.health?.hediffSet==null||
                killer.Dead||killer.Destroyed||victim==null||!victim.Dead||killer==victim||
                killer.Faction==null||victim.Faction==killer.Faction)return false;
            var eyes=Eyes(killer);
            if(eyes.Count==0)return false;
            if(!pools.TryGetValue(killer,out var pool))pools[killer]=pool=new SharinganKillPool231();
            Synchronize(pool,eyes);
            // 无论佩戴几只眼睛，本次真实击杀只在角色池中记一次。
            if(pool.kills<int.MaxValue)pool.kills++;
            var completed=new HashSet<string>();
            foreach(var eye in eyes)
            {
                var comp=eye.TryGetComp<HediffComp_SharinganEvolution>();
                int progress=pool.Progress(eye.def.defName);
                comp.SetSharedProgress231(progress);
                if(comp.Props.threshold>0&&progress>=comp.Props.threshold&&
                    SharinganEvolution.TryEvolve(killer,eye,NinjaLocalization.T("NAR_4AA44DA4F14B")))completed.Add(eye.def.defName);
            }
            // 同次击杀最多提升每只眼睛一阶。刚升入的新阶段从零开始，
            // 不把刚花完的旧阶段进度再次用于更高阶段或后来移植的低阶眼。
            foreach(string stage in completed)pool.stageStarts.Remove(stage);
            var after=Eyes(killer);
            Synchronize(pool,after);
            foreach(var eye in after)eye.TryGetComp<HediffComp_SharinganEvolution>().SetSharedProgress231(pool.Progress(eye.def.defName));
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref pools,"sharinganSharedKillPools231",LookMode.Reference,LookMode.Deep,ref keys,ref values);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
                pools=(pools??new Dictionary<Pawn,SharinganKillPool231>()).Where(p=>p.Key!=null&&!p.Key.Destroyed&&p.Value!=null).ToDictionary(p=>p.Key,p=>p.Value);
        }
    }
}
