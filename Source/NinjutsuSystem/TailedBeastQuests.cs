using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;
using Verse.Grammar;

namespace NinjutsuSystem
{
    public static class TailedBeastMissions
    {
        public static bool Reserved(int tails) =>
            Find.QuestManager?.QuestsListForReading.Any(q => !q.Historical &&
                q.PartsListForReading.OfType<QuestPart_TailedBeastMission>().Any(p => p.tails == tails)) == true;
        public static List<PawnKindDef> Available()=>Available(0);
        public static List<PawnKindDef> Available(int requested) => DefDatabase<PawnKindDef>.AllDefsListForReading
            .Where(k => (requested==0||TailedBeasts.Number(k.race)==requested)&&TailedBeastLedger.Valid(TailedBeasts.Number(k.race)) &&
                TailedBeasts.CanGenerate(k.race) && !Reserved(TailedBeasts.Number(k.race))).ToList();
    }

    public sealed class QuestNode_Root_TailedBeast : QuestNode
    {
        protected override bool TestRunInt(Slate slate)
        {
            Map home = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return home?.IsPlayerHome == true && TailedBeastMissions.Available(slate.Get<int>(TailedBeastRebirthQuests.SlateKey)).Count > 0 &&
                TileFinder.TryFindNewSiteTile(out _, home.Tile, 2, 8, false);
        }
        protected override void RunInt()
        {
            Map home = QuestGen.slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            if (home == null || !TailedBeastMissions.Available(QuestGen.slate.Get<int>(TailedBeastRebirthQuests.SlateKey)).TryRandomElement(out PawnKindDef kind) ||
                !TileFinder.TryFindNewSiteTile(out var tile, home.Tile, 2, 8, false)) return;
            Quest quest = QuestGen.quest;
            var site = (TailedBeastSite)QuestGen_Sites.GenerateSite(
                new[] { new SitePartDefWithParams(DefDatabase<SitePartDef>.GetNamed("NS_TailedBeastLair"),
                    new SitePartParams { points = 0, threatPoints = 0 }) },
                tile, null, worldObjectDef: DefDatabase<WorldObjectDef>.GetNamed("NS_TailedBeastSite"));
            site.tails = TailedBeasts.Number(kind.race);
            site.incarnation=TailedBeasts.Registry?.Record(site.tails)?.incarnation??0;
            site.mission = quest;
            QuestGen.slate.Set("map", home);
            QuestGen.slate.Set("site", site);
            QuestGen.slate.Set("beastName", kind.label);
            QuestGen.AddQuestNameRules(new List<Rule> { new Rule_String("beastName", kind.label) });
            QuestGen.AddQuestDescriptionRules(new List<Rule> { new Rule_String("beastName", kind.label) });
            quest.SpawnWorldObject(site);
            quest.AddPart(new QuestPart_TailedBeastMission
            {
                tails = site.tails, site = site,
                inSignalEnable = QuestGen.slate.Get<string>("inSignal"),
                signalListenMode = QuestPart.SignalListenMode.OngoingOrNotYetAccepted
            });
        }
    }

    public sealed class TailedBeastSite : Site
    {
        public int tails,incarnation;
        public Quest mission;
        public bool generated;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tails, "tailedBeast");
            Scribe_Values.Look(ref incarnation,"beastIncarnation");
            Scribe_References.Look(ref mission, "beastMission");
            Scribe_Values.Look(ref generated, "beastGenerated");
        }
        public override void PostMapGenerate()
        {
            base.PostMapGenerate();
            if(TailedBeasts.Registry?.CurrentIncarnation(tails,incarnation)!=true)return;
            Pawn existing = TailedBeasts.Registry?.Existing(tails);
            if (existing != null)
            {
                // Re-entering a discarded encounter map restores its original
                // beast, unless it is sealed, dead, elsewhere or in a caravan.
                if (existing.Spawned || existing.Dead || existing.Destroyed ||
                    TailedBeasts.Registry.Record(tails)?.host != null ||
                    TailedBeasts.Registry.Record(tails)?.chibakuHeld == true || existing.GetCaravan() != null) return;
                if (FindCell(out IntVec3 returnCell))
                    GenSpawn.Spawn(existing, returnCell, Map, Rot4.South, WipeMode.VanishOrMoveAside);
                return;
            }
            if (mission?.State != QuestState.Ongoing) return;
            if (generated || TailedBeasts.Registry?.Occupied(tails) != false) return;
            PawnKindDef kind = DefDatabase<PawnKindDef>.AllDefsListForReading
                .FirstOrDefault(k => TailedBeasts.Number(k.race) == tails);
            if (kind != null && FindCell(out IntVec3 cell))
                generated = TailedBeasts.TrySpawn(kind, cell, Map) != null;
        }
        private bool FindCell(out IntVec3 cell) =>
            CellFinder.TryFindRandomCellNear(Map.Center, Map, 35,
                c => c.Standable(Map) && !c.Roofed(Map) && c.GetFirstPawn(Map) == null, out cell);
        public override bool ShouldRemoveMapNow(out bool alsoRemoveWorldObject)
        {
            bool remove = base.ShouldRemoveMapNow(out alsoRemoveWorldObject);
            Pawn beast = TailedBeasts.Registry?.Existing(tails);
            if (TailedBeasts.Registry?.CurrentIncarnation(tails,incarnation)==true&&(mission?.State == QuestState.Ongoing ||
                beast != null && !beast.Dead && !beast.Destroyed && TailedBeasts.Registry.Record(tails)?.host == null))
                alsoRemoveWorldObject = false;
            return remove;
        }
    }

    public sealed class QuestPart_TailedBeastMission : QuestPartActivable
    {
        public int tails;
        public TailedBeastSite site;
        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get { if (site != null && !site.Destroyed) yield return site; }
        }
        public override void QuestPartTick()
        {
            if (Find.TickManager.TicksGame % 250 != 0 || quest.State != QuestState.Ongoing) return;
            TailedBeastRecord record = TailedBeasts.Registry?.Record(tails);
            if(record!=null&&site!=null&&record.incarnation!=site.incarnation){quest.End(QuestEndOutcome.Fail);return;}
            if (record?.host != null)
                quest.End(QuestEndOutcome.Success);
            else if (site?.generated == true && record != null && record.beast == null ||
                record?.beast?.Dead == true || record?.beast?.Destroyed == true || site?.Destroyed == true)
                quest.End(QuestEndOutcome.Fail);
        }
        public override void Cleanup()
        {
            base.Cleanup();
            // Preserve an occupied map for any visiting pawns. Native map cleanup
            // removes the site when they leave after this mission has ended.
            if (site != null && !site.Destroyed && !site.HasMap && !site.generated) site.Destroy();
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tails, "tailedBeast");
            Scribe_References.Look(ref site, "beastSite");
        }
    }
}
