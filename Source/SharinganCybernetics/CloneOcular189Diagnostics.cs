using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    // Explicit disposable profile only; never runs in a player's save.
    public sealed class MapComponent_CloneOcular189Diagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1;
        private int passed, failed;
        private readonly List<Pawn> fixtures = new List<Pawn>();
        public MapComponent_CloneOcular189Diagnostics(Map map) : base(map) { }
        public override void MapComponentUpdate()
        {
            if (ran || !NinjutsuSystem.NinjaLaunchArguments216.Passed("cloneocular189test") ||
                !NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") ||
                !GenFilePaths.SaveDataFolderPath.Replace('\\', '/').EndsWith("/clone-ocular-189-test", StringComparison.OrdinalIgnoreCase)) return;
            if (readyAt < 0) { readyAt = Time.realtimeSinceStartup + 5; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true;
            Find.TickManager.Pause();
            int oldLimit = SharinganModEntry.Settings.mangekyoStrainLimit;
            try
            {
                Test("organs", Organs);
                Test("strain", Strain);
                Test("hunt", Hunt);
                Test("board", Board);
            }
            finally
            {
                SharinganModEntry.Settings.mangekyoStrainLimit = oldLimit;
                foreach (Pawn p in fixtures) if (p != null && !p.Destroyed) p.Destroy(DestroyMode.Vanish);
                Log.Message($"[CloneOcular189] COMPLETE passed={passed} failed={failed}; disposable quicktest, no colony save written.");
                Find.TickManager.Pause();
            }
        }
        private void Check(bool ok, string name)
        {
            if (ok) { passed++; Log.Message("[CloneOcular189] PASS " + name); }
            else { failed++; Log.Error("[CloneOcular189] FAIL " + name); }
        }
        private void Test(string name, Action run)
        {
            try { run(); } catch (Exception e) { failed++; Log.Error("[CloneOcular189] FAIL " + name + ": " + e); }
        }
        private Pawn Human()
        {
            var p = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoGear: true, forceNoIdeo: true));
            fixtures.Add(p);
            foreach (Hediff h in p.health.hediffSet.hediffs.ToList()) p.health.RemoveHediff(h);
            GenSpawn.Spawn(p, CellFinder.RandomClosewalkCellNear(map.Center, map, 12), map);
            return p;
        }
        private HediffComp_MangekyoTechnique Eye(Pawn p, string id = "SC_MangekyoHediff")
        {
            var part = p.RaceProps.body.AllParts.First(x => SharinganUtility.IsSightPart(x));
            bool before = HediffComp_MangekyoTechnique.SuppressAutomaticAwakening;
            HediffComp_MangekyoTechnique.SuppressAutomaticAwakening = true;
            try
            {
                var comp = p.health.AddHediff(DefDatabase<HediffDef>.GetNamed(id), part).TryGetComp<HediffComp_MangekyoTechnique>();
                comp.SetInheritedTechniques(MangekyoTechnique.Amaterasu, null);
                return comp;
            }
            finally { HediffComp_MangekyoTechnique.SuppressAutomaticAwakening = before; }
        }
        private void Organs()
        {
            Pawn source = Human();
            var arm = source.RaceProps.body.AllParts.First(x => x.def.defName == "Arm");
            var implant = DefDatabase<HediffDef>.GetNamed("BionicArm");
            source.health.AddHediff(implant, arm);
            Pawn clone = WoodCloneUtility.SpawnClone(source, CellFinder.RandomClosewalkCellNear(source.Position, map, 4));
            fixtures.Add(clone);
            Check(CloneOrganSafety189.IsClone(clone), "wood clone marker recognized");
            Check(clone.health.hediffSet.hediffs.Any(h => h.def == implant), "wood clone keeps implant effects");
            int before = map.listerThings.ThingsOfDef(implant.spawnThingOnRemoved).Count;
            MedicalRecipesUtility.SpawnThingsFromHediffs(source, arm, source.Position, map);
            Check(map.listerThings.ThingsOfDef(implant.spawnThingOnRemoved).Count > before, "real pawn native implant output remains");
            before = map.listerThings.ThingsOfDef(implant.spawnThingOnRemoved).Count;
            var copied = clone.health.hediffSet.hediffs.First(h => h.def == implant);
            MedicalRecipesUtility.SpawnThingsFromHediffs(clone, copied.Part, clone.Position, map);
            Check(map.listerThings.ThingsOfDef(implant.spawnThingOnRemoved).Count == before, "wood clone cannot yield copied implant");
            var kidney = source.RaceProps.body.AllParts.First(x => x.def.defName == "Kidney");
            Thing real = MedicalRecipesUtility.SpawnNaturalPartIfClean(source, kidney, source.Position, map);
            Thing copy = MedicalRecipesUtility.SpawnNaturalPartIfClean(clone,
                clone.RaceProps.body.AllParts.First(x => x.def.defName == "Kidney"), clone.Position, map);
            Check(real != null && copy == null, "real natural organ output preserved, clone organ blocked");
            Check(CloneOrganSafety189.DroppableImplant(implant.spawnThingOnRemoved, source) != null &&
                CloneOrganSafety189.DroppableImplant(implant.spawnThingOnRemoved, clone) == null, "direct implant-removal guard is per pawn");
            Check(Harmony.GetPatchInfo(AccessTools.Method(typeof(Recipe_RemoveImplant), "ApplyOnPawn"))?.Transpilers
                .Any(x => x.PatchMethod.DeclaringType == typeof(CloneRemoveImplant189)) == true, "native implant-removal transpiler installed");
            var worker = new Recipe_RemoveImplant { recipe = new RecipeDef { removesHediff = implant } };
            Surgery(() => worker.ApplyOnPawn(clone, copied.Part, source, new List<Thing>(), null));
            Check(!clone.health.hediffSet.hediffs.Contains(copied) &&
                map.listerThings.ThingsOfDef(implant.spawnThingOnRemoved).Count == before, "actual implant-removal surgery removes clone implant without output");
            Surgery(() => worker.ApplyOnPawn(source, arm, source, new List<Thing>(), null));
            Check(!source.health.hediffSet.hediffs.Any(h => h.def == implant) &&
                map.listerThings.ThingsOfDef(implant.spawnThingOnRemoved).Count > before, "actual normal implant-removal surgery still yields implant");
        }
        private void Strain()
        {
            SharinganModEntry.Settings.mangekyoStrainLimit = 40;
            Pawn p = Human(); var eye = Eye(p);
            SetStrain(eye, 11);
            Check(eye.Strain == 11 && !p.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_MangekyoEyestrain"), "old ten-point boundary no longer blinds");
            SetStrain(eye, 12);
            Check(p.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_MangekyoEyestrain" && h.Severity == 1), "mild strain starts at 30 percent");
            SetStrain(eye, 24);
            Check(p.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_MangekyoEyestrain" && h.Severity == 2), "moderate strain starts at 60 percent");
            SetStrain(eye, 36);
            Check(p.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_MangekyoEyestrain" && h.Severity == 3), "severe strain starts at 90 percent");
            SetStrain(eye, 39);
            Check(p.health.hediffSet.hediffs.Contains(eye.parent), "eye usable at 39 of 40 strain");
            SetStrain(eye, 40);
            Check(!p.health.hediffSet.hediffs.Contains(eye.parent) && p.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_BlindMangekyoHediff"), "eye blinds at configured forty-point limit");
            SharinganModEntry.Settings.mangekyoStrainLimit = 80;
            p = Human(); eye = Eye(p); SetStrain(eye, 40);
            Check(p.health.hediffSet.hediffs.Contains(eye.parent), "custom eighty-point threshold applies");
            p = Human(); eye = Eye(p, "SC_EternalMangekyoHediff"); eye.AddStrain(1000);
            Check(eye.Strain == 0 && p.health.hediffSet.hediffs.Contains(eye.parent), "eternal eyes remain immune to accumulated strain");
            SharinganModEntry.Settings.mangekyoStrainLimit = 40;
            p = Human(); eye = Eye(p); eye.AddStrain(10);
            Check(eye.Strain == (int)Math.Floor(10 * NinjaResearch156.OcularStrain(p) + .000001), "research reduction still scales actual added strain");
        }
        private static void SetStrain(HediffComp_MangekyoTechnique eye, int strain)
        {
            AccessTools.Field(typeof(HediffComp_MangekyoTechnique), "strain").SetValue(eye, strain);
            eye.AddStrain(0);
        }
        private void Hunt()
        {
            int occurrences = Enumerable.Range(0, 10000).Count(BountyEternalHunt189.AvailableDay);
            Check(occurrences > 850 && occurrences < 1150, "rare hunt daily rate stays near ten percent");
            var offer = new BountyOffer { id = "189_hunt_fixture", rank = 4, rules = 1, task = BountyTask.Ninja,
                clan = "SC_UzumakiFaction", enemies = 3, eternalHunt189 = true, requiredScore = 220 };
            BountyIntel156.Ensure(offer);
            Check(offer.enemyPlan156.Select(x => x.eye).SequenceEqual(new[] { 3, 2, 2 }), "hunt plan guarantees eternal leader and two Mangekyo guards");
            var plan = offer.enemyPlan156; BountyIntel156.Ensure(offer);
            Check(ReferenceEquals(plan, offer.enemyPlan156), "reopening preserves enemy plan");
            for (int i = 0; i < 3; i++)
            {
                Pawn enemy = BountyFieldOperations.MakeNinja("SC_UchihaFaction", 4, Faction.OfAncientsHostile);
                fixtures.Add(enemy); BountyIntel156.Apply(offer, enemy, i);
                string expected = i == 0 ? "SC_EternalMangekyoHediff" : "SC_MangekyoHediff";
                Check(enemy.health.hediffSet.hediffs.Count(h => h.def.defName == expected) == 2, "generated hunt enemy " + i + " has both planned eyes");
                Check(enemy.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("SC_Susanoo")) != null, "generated hunt enemy " + i + " retains Susanoo");
                if (i == 0)
                {
                    var donorEye = enemy.health.hediffSet.hediffs.First(h => h.def.defName == expected);
                    Thing item = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SC_EternalMangekyoEye"));
                    item.TryGetComp<CompHarvestedEye>().Capture(donorEye.TryGetComp<HediffComp_MangekyoTechnique>(), enemy, donorEye.Part);
                    Pawn patient = Human(), doctor = Human();
                    var sterile = DefDatabase<HediffDef>.GetNamedSilentFail("Sterilized");
                    if (sterile != null) patient.health.AddHediff(sterile);
                    var part = patient.RaceProps.body.AllParts.First(x => x.Label == donorEye.Part.Label);
                    var recipe = DefDatabase<RecipeDef>.GetNamed("SC_InstallEternalMangekyoEye");
                    Surgery(() => recipe.Worker.ApplyOnPawn(patient, part, doctor, new List<Thing> { item }, null));
                    Check(!EternalMangekyoFusion.IsFamily(patient, enemy) &&
                        patient.health.hediffSet.hediffs.Any(h => h.def.defName == expected && h.Part == part), "unrelated patient can transplant captured eternal eye");
                    if (!item.Destroyed) item.Destroy(DestroyMode.Vanish);
                }
            }
            Check(offer.HasSite && BountyOperations.IsElimination(offer), "hunt uses existing assigned-squad combat mission flow");
            Check(BountyIntel156.Summary(offer).Contains("永恒") || BountyIntel156.Summary(offer).Contains("Eternal"), "hunt intel visible without intelligence research");
        }
        private void Board()
        {
            var ledger = GameComponent_NinjaBounties.Current;
            var faction = Find.FactionManager.AllFactionsListForReading.First(f => f.Hidden &&
                BountyCatalog.Clans.Contains(f.def.defName) && !f.defeated && !f.HostileTo(Faction.OfPlayer));
            var progress = ledger.Progress(faction.def.defName);
            int oldMid = progress.midCompleted, oldTrust = progress.trust;
            try
            {
                progress.midCompleted = 12; progress.trust = 12;
                int day = Enumerable.Range(100, 1000).First(BountyEternalHunt189.AvailableDay);
                var offers = new List<BountyOffer>();
                BountyEternalHunt189.Append(offers, day);
                Check(offers.Count == 1 && offers[0].eternalHunt189 && offers[0].rank == 4, "eligible S-rank board generates rare pursuit offer");
                BountyEternalHunt189.Append(offers, day);
                Check(offers.Count == 1, "reopening board cannot duplicate rare offer");
                if (offers.Count > 0)
                {
                    var used = new BountyContract { id = "test189", offer = offers[0], state = BountyState.Claimed };
                    ledger.contracts.Add(used);
                    try { offers.Clear(); BountyEternalHunt189.Append(offers, day); Check(offers.Count == 0, "accepted pursuit cannot respawn on same day"); }
                    finally { ledger.contracts.Remove(used); }
                }
            }
            finally { progress.midCompleted = oldMid; progress.trust = oldTrust; }
        }
        private static void Surgery(Action run)
        {
            var harmony = new Harmony("Sharingan189.IsolatedSurgeryTest");
            MethodInfo method = AccessTools.Method(typeof(Recipe_Surgery), "CheckSurgeryFail");
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(MapComponent_CloneOcular189Diagnostics), nameof(NoSurgeryFailure)));
            try { run(); } finally { harmony.Unpatch(method, HarmonyPatchType.Prefix, harmony.Id); }
        }
        private static bool NoSurgeryFailure(ref bool __result) { __result = false; return false; }
    }
}
