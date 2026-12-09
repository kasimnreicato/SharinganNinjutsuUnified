using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class MapComponent_Maintenance190Diagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1;
        private int passed, failed;
        public MapComponent_Maintenance190Diagnostics(Map map) : base(map) { }
        public override void MapComponentUpdate()
        {
            if (ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("maintenance190test") ||
                !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\','/').EndsWith("/maintenance-190-test",StringComparison.OrdinalIgnoreCase)) return;
            if (readyAt < 0) { readyAt = Time.realtimeSinceStartup + 5; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true; Find.TickManager.Pause();
            Run("currency", Currency); Run("family", Family); Run("animation", Animation);
            Log.Message($"[Maintenance190] COMPLETE passed={passed} failed={failed}; isolated test profile only.");
        }
        private void Check(bool ok, string name)
        {
            if (ok) { passed++; Log.Message("[Maintenance190] PASS " + name); }
            else { failed++; Log.Error("[Maintenance190] FAIL " + name); }
        }
        private void Run(string name, Action action)
        { try { action(); } catch (Exception e) { failed++; Log.Error("[Maintenance190] FAIL " + name + ": " + e); } }
        private void Currency()
        {
            ThingDef coins = RyoEconomy.Currency;
            Check(coins.tradeability == Tradeability.All, "currency passes native sellability filter");
            var ninjaNames = new HashSet<string>(NinjaClanRules.All.Select(p => p.TraderDef));
            foreach (TraderKindDef trader in DefDatabase<TraderKindDef>.AllDefsListForReading.Where(t => ninjaNames.Contains(t.defName)))
            {
                Check(trader.WillTrade(coins) && trader.WillTrade(ThingDefOf.Silver), trader.defName + " accepts both currencies");
                var goods = new ThingSetMaker_TraderStock().Generate(new ThingSetMakerParams { traderDef = trader, tile = map.Tile });
                Check(goods.Any(t => t.def == coins && t.stackCount > 0), trader.defName + " native generated stock retains coins");
                Check(goods.Any(t => t.def == ThingDefOf.Silver && t.stackCount > 0), trader.defName + " native generated stock retains silver");
                foreach (Thing thing in goods) if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
            }
            Check(DefDatabase<TraderKindDef>.AllDefsListForReading.Where(t => !ninjaNames.Contains(t.defName)).All(t => !t.WillTrade(coins)),
                "ordinary traders do not buy or sell clan currency");
        }
        private void Family()
        {
            Pawn child = BountyFieldOperations.MakeNinja("SC_UchihaFaction", 2, Faction.OfAncientsHostile);
            Pawn parent = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoGear: true, forceNoIdeo: true));
            GenSpawn.Spawn(child, CellFinder.RandomClosewalkCellNear(map.Center, map, 10), map);
            child.relations.AddDirectRelation(PawnRelationDefOf.Parent, parent);
            Check(!Find.WorldPawns.Contains(parent) && !parent.Spawned && parent.ParentHolder == null, "reproduced unowned parent referenced by ninja");
            GameDataSaveLoader.SaveGame("Maintenance190-fixture");
            Check(Find.WorldPawns.Contains(parent), "save hook registers orphan parent before serialization");
            string path = GenFilePaths.FilePathForSavedGame("Maintenance190-fixture");
            string xml = File.ReadAllText(path);
            Check(xml.Contains("<id>" + parent.ThingID + "</id>"), "actual isolated save contains parent pawn data");
            Check(NinjaFamilySave190.PreserveFamilyOf(child) == 0, "repeated saving does not register family twice");
            Pawn held = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoGear: true, forceNoIdeo: true));
            GenSpawn.Spawn(held, CellFinder.RandomClosewalkCellNear(map.Center, map, 10), map);
            child.relations.AddDirectRelation(PawnRelationDefOf.Parent, held);
            NinjaFamilySave190.PreserveFamilyOf(child);
            Check(held.Spawned && !Find.WorldPawns.Contains(held), "family guard leaves map-owned pawns in place");
        }
        private void Animation()
        {
            Type manager = AccessTools.TypeByName("AM.Tweaks.TweakDataManager");
            Check(manager != null, "Melee Animation loaded for compatibility check");
            if (manager == null) return;
            var method = AccessTools.Method(manager, "TryGetTweak", new[] { typeof(ThingDef) });
            foreach (string name in new[] { "NS_NinjaSword", "NS_NinjaTanto", "NS_Tachi", "NS_ExecutionerBlade", "NS_Samehada", "NS_ChakraBlade", "NS_Kusanagi" })
            {
                object data = method.Invoke(null, new object[] { DefDatabase<ThingDef>.GetNamed(name) });
                Check(data != null, name + " has loaded animation tweak data");
            }
        }
    }
}
