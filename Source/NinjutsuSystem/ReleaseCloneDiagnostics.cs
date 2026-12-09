using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Bounded release fixtures run only in the disposable opt-in QA profile.
    public sealed class MapComponent_ReleaseCloneDiagnostics : MapComponent
    {
        private bool ran;
        private float readyAt = -1f;
        private int passed, failed;
        private IntVec3 origin;
        private readonly List<Pawn> pawns = new List<Pawn>();
        private readonly List<Thing> items = new List<Thing>();
        public MapComponent_ReleaseCloneDiagnostics(Map map) : base(map) { }
        private bool Permitted => NinjutsuSystem.NinjaLaunchArguments216.Passed("quicktest") &&
            NinjutsuSystem.NinjaLaunchArguments216.Passed("release-readiness-test") &&
            GenFilePaths.SaveDataFolderPath.Replace('\\', '/').TrimEnd('/').EndsWith("/five-elements-qa", StringComparison.OrdinalIgnoreCase);
        public override void MapComponentUpdate()
        {
            if (ran || !Permitted || Find.CurrentMap != map || Find.TickManager == null) return;
            if (readyAt < 0f) { readyAt = Time.realtimeSinceStartup + 11f; return; }
            if (Time.realtimeSinceStartup < readyAt) return;
            ran = true; Find.TickManager.Pause();
            Log.Message("[ReleaseReadinessClone] BEGIN real clone generation/dissipation; disposable profile; no save writes.");
            Rand.PushState(2601006);
            try
            {
                origin = GenRadial.RadialCellsAround(map.Center, 75f, true).Where(c => c.InBounds(map) &&
                    GenRadial.RadialCellsAround(c, 6f, true).All(p => p.InBounds(map) && p.Standable(map) &&
                        !p.GetThingList(map).Any(t => t is Pawn || t is Fire || t.def.category == ThingCategory.Item)))
                    .Select(c => (IntVec3?)c).FirstOrDefault() ?? IntVec3.Invalid;
                if (!origin.IsValid || !origin.InBounds(map)) throw new InvalidOperationException("No safe release clone fixture area.");
                TestRealGear();
                TestStackedTargets();
            }
            catch (Exception error) { Check(false, "unexpected exception", error.ToString()); }
            finally
            {
                foreach (Pawn clone in pawns.Where(ShadowCloneBarEntriesPatch.IsShadowClone).ToList())
                    if (!clone.Destroyed) ShadowCloneUtility.Dissipate(clone, false);
                foreach (Pawn pawn in pawns) if (!pawn.Destroyed) pawn.Destroy(DestroyMode.Vanish);
                foreach (Thing thing in items) if (!thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
                Rand.PopState(); Find.ColonistBar?.MarkColonistsDirty(); Find.TickManager.Pause();
                Log.Message($"[ReleaseReadinessClone] SUMMARY pass={passed} fail={failed}; clone/item fixtures cleaned; paused; no save written.");
            }
        }
        private Pawn PawnAt(IntVec3 cell, Faction faction)
        {
            Pawn pawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, faction,
                forceGenerateNewPawn: true, canGeneratePawnRelations: false, forceNoIdeo: true,
                forceNoGear: true, allowAddictions: false, forbidAnyTitle: true, mustBeCapableOfViolence: true));
            pawns.Add(pawn);
            if (pawn.Faction != faction) pawn.SetFaction(faction);
            var affinity = ChakraAffinityUtility.Ensure(pawn);
            affinity.initialized = true; affinity.noChakra = false; affinity.primary = (int)ChakraNature.Fire;
            affinity.innate = new List<int> { (int)ChakraNature.Fire }; affinity.acquired.Clear();
            ChakraUtility.Ensure(pawn);
            GenSpawn.Spawn(pawn, cell, map);
            return pawn;
        }
        private Thing Item(ThingDef def, int count = 1, ThingDef stuff = null)
        { Thing thing = ThingMaker.MakeThing(def, stuff); thing.stackCount = count; items.Add(thing); return thing; }
        private Pawn Clone(Pawn source)
        {
            Pawn clone = ShadowCloneUtility.Create(source);
            if (clone == null) throw new InvalidOperationException("Real clone generation failed.");
            pawns.Add(clone); clone.jobs.StopAll(); return clone;
        }
        private void TestRealGear()
        {
            Pawn source = PawnAt(origin, Faction.OfPlayer);
            ThingDef knife = DefDatabase<ThingDef>.GetNamed("MeleeWeapon_Knife");
            ThingWithComps original = (ThingWithComps)Item(knife, 1, ThingDefOf.Steel);
            source.equipment.AddEquipment(original);
            Pawn clone = Clone(source);
            ThingWithComps copy = clone.equipment.Primary;
            items.Add(copy);
            copy.holdingOwner.TryDrop(copy, clone.Position, map, ThingPlaceMode.Near, out _);
            ThingWithComps realWeapon = (ThingWithComps)Item(knife, 1, ThingDefOf.Plasteel);
            clone.equipment.AddEquipment(realWeapon);
            Thing realResource = Item(ThingDefOf.Steel, 17);
            clone.inventory.innerContainer.TryAdd(realResource);
            Thing carried = Item(ThingDefOf.WoodLog, 9);
            clone.carryTracker.innerContainer.TryAdd(carried);
            HediffComp_ShadowClone marker = clone.health.hediffSet.hediffs.Select(h => h.TryGetComp<HediffComp_ShadowClone>()).First(c => c != null);
            marker.RegisterCurrentGear(); // A repeated/legacy call must not enroll real gear.
            Pawn enemy = PawnAt(origin + new IntVec3(5, 0, 0), Faction.OfAncientsHostile);
            clone.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 0f, 0f, -1f, enemy));
            Check(!clone.Destroyed && clone.Spawned, "zero damage probes do not dissipate clone", $"spawned={clone.Spawned}; destroyed={clone.Destroyed}");
            clone.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 1f, 0f, -1f, enemy));
            Check(clone.Destroyed, "enemy damage still dissipates clone", $"destroyed={clone.Destroyed}");
            Check(copy.Destroyed && !original.Destroyed && source.equipment.Primary == original,
                "only copied gear disappears including dropped copy", $"copyDestroyed={copy.Destroyed}; sourceGearIntact={!original.Destroyed}");
            Check(!realWeapon.Destroyed && realWeapon.Spawned, "real replacement weapon survives clone disappearance", $"spawned={realWeapon.Spawned}");
            Check(!realResource.Destroyed && realResource.Spawned && realResource.stackCount == 17,
                "real inventory resources survive", $"spawned={realResource.Spawned}; count={realResource.stackCount}");
            Check(!carried.Destroyed && carried.Spawned && carried.stackCount == 9,
                "real carried resources survive", $"spawned={carried.Spawned}; count={carried.stackCount}");
        }
        private void TestStackedTargets()
        {
            Pawn source = PawnAt(origin + new IntVec3(0, 0, 3), Faction.OfPlayer);
            AbilityDef pulse = DefDatabase<AbilityDef>.GetNamed("NS_LightningPulse");
            source.abilities.GainAbility(pulse);
            Pawn clone = Clone(source);
            var enemies = new List<Pawn>();
            for (int i = 0; i < 3; i++)
            {
                Pawn enemy = PawnAt(origin + new IntVec3(5, 0, 2 + i), Faction.OfAncientsHostile);
                enemy.Position = origin + new IntVec3(5, 0, 3); enemy.Notify_Teleported(false, true); enemies.Add(enemy);
            }
            int hits = ShadowCloneTactics.PredictedHitCount(clone, clone.abilities.GetAbility(pulse), new LocalTargetInfo(enemies[0]), enemies);
            Check(hits == 1, "single-target attacks never qualify as crowd AoE for stacked pawns", $"sameCellEnemies=3; predictedHits={hits}");
        }
        private void Check(bool ok, string name, string detail)
        { if (ok) passed++; else failed++; Log.Message($"[ReleaseReadinessClone] {(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    }
}
