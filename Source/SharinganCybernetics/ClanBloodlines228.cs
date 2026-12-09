using System.Collections.Generic;
using HarmonyLib;
using System.Linq;
using NinjutsuSystem;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    /// <summary>氏族出身永久保存在训练标记中，招募、囚禁或换派系不会把原生血统改成外族。</summary>
    public static class ClanBloodlines228
    {
        private static readonly System.Reflection.MethodInfo RecheckOverrides=AccessTools.Method(typeof(Pawn_GeneTracker),"CheckForOverrides");
        public static NinjaBloodline Kind(string clan)=>clan=="Uchiha"?NinjaBloodline.Uchiha:clan=="Uzumaki"?NinjaBloodline.Uzumaki:clan=="Senju"?NinjaBloodline.Senju:clan=="Hyuga"?NinjaBloodline.Hyuga:NinjaBloodline.None;
        public static void Ensure(Pawn p,NinjaClanProfile profile=null)
        {
            if(!ModsConfig.BiotechActive||p?.genes==null||!p.RaceProps.Humanlike)return;
            // Override links are saved. Re-evaluate old Hyuga combinations when
            // the newly shared exclusion tag is loaded, retaining their DNA.
            if(p.genes.GenesListForReading.Any(g=>g.def.defName==NinjaBloodlineRules.Hyuga))RecheckOverrides?.Invoke(p.genes,null);
            if(CloneTacticsPolicy.IsClone(p)||Puppets227.Profile(p)!=null)return;
            // Preserve any fused bloodline born through cross-clan inheritance or dev tools.
            if(NinjaBloodlineRules.IsFused(NinjaBloodlines.ActiveKind(p,false)))return;
            var kind=Kind((profile??NinjaClanRules.ForPawn(p))?.Id);
            if(kind==NinjaBloodline.None)
            {
                var x=p.genes.Xenotype?.defName;
                kind=x=="NS_UchihaClan"?NinjaBloodline.Uchiha:x=="NS_UzumakiClan"?NinjaBloodline.Uzumaki:x=="NS_SenjuClan"?NinjaBloodline.Senju:x=="NS_HyugaClan"?NinjaBloodline.Hyuga:NinjaBloodline.None;
            }
            if(kind==NinjaBloodline.None)return;
            string id=NinjaBloodlineRules.DefName(kind);var def=DefDatabase<GeneDef>.GetNamedSilentFail(id);if(def==null)return;
            // Keep legacy Hyuga combinations as stored DNA; native exclusion tags
            // suppress all but one. Do not delete a player's old Hyuga gene.
            // Preserve the established correction policy for the original trio.
            // A freshly initialized clan NPC receives its own lineage instead
            // of a random natural-generation roll from an unrelated clan.
            bool hyuga=kind==NinjaBloodline.Hyuga||p.genes.GenesListForReading.Any(g=>g.def.defName==NinjaBloodlineRules.Hyuga);
            bool freshClan=profile!=null&&NinjaClanPawns.Training(p)?.initialized!=true&&
                p.kindDef?.GetModExtension<NinjaClanPawnExtension>()?.clan==profile.Id;
            if(!hyuga||freshClan)foreach(var g in p.genes.GenesListForReading.Where(g=>NinjaBloodlineRules.Kind(g.def.defName)!=NinjaBloodline.None&&g.def!=def).ToList())p.genes.RemoveGene(g);
            if(!p.genes.GenesListForReading.Any(g=>g.def==def))p.genes.AddGene(def,false);
        }
    }
    public sealed class GameComponent_ClanBloodlines228:GameComponent
    {
        public GameComponent_ClanBloodlines228(Game game){}
        public override void LoadedGame()
        {
            base.LoadedGame();LongEventHandler.ExecuteWhenFinished(()=>
            {
                var seen=new HashSet<Pawn>();
                foreach(var map in Find.Maps)foreach(var p in map.mapPawns.AllPawns)if(seen.Add(p))ClanBloodlines228.Ensure(p);
                if(Find.WorldPawns!=null)foreach(var p in Find.WorldPawns.AllPawnsAliveOrDead)if(seen.Add(p))ClanBloodlines228.Ensure(p);
            });
        }
    }
}
