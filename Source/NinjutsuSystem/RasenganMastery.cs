using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class RasenganMastery
    {
        internal static bool Qualified(Pawn pawn) => pawn?.abilities != null &&
            ChakraAffinityUtility.Get(pawn)?.HasNoChakra != true &&
            (ChakraUtility.Comp(pawn)?.Mastery("NS_Rasengan") ?? 0f) >= .99999f;

        internal static void Sync(Pawn pawn)
        {
            FlyingRaijinCombo.Sync(pawn);
            if (!Qualified(pawn)) return;
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail("NS_OdamaRasengan");
            if (def != null && pawn.abilities.GetAbility(def) == null) pawn.abilities.GainAbility(def);
        }

        internal static Hediff Ready(Pawn pawn, bool large)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(large ? "NS_OdamaRasenganBuff" : "NS_RasenganBuff");
            return def == null ? null : pawn?.health?.hediffSet?.GetFirstHediffOfDef(def);
        }

        internal static void Arm(Pawn pawn, bool large)
        {
            // Only one charged sphere can empower the next hit.
            foreach (string id in new[] { "NS_RasenganBuff", "NS_OdamaRasenganBuff" })
            {
                HediffDef old = DefDatabase<HediffDef>.GetNamedSilentFail(id);
                if (old == null) continue;
                Hediff existing;
                while ((existing = pawn.health.hediffSet.GetFirstHediffOfDef(old)) != null)
                    pawn.health.RemoveHediff(existing);
            }
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(large ? "NS_OdamaRasenganBuff" : "NS_RasenganBuff");
            if (def != null)
            {
                pawn.health.AddHediff(def).Severity = 1f;
                (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NinjutsuCastLevels>(Current.Game))?.StoreCharge(pawn,large?"NS_OdamaRasengan":"NS_Rasengan");
            }
        }
    }

    [HarmonyPatch(typeof(NinjutsuLearning), nameof(NinjutsuLearning.Sync))]
    internal static class RasenganLearningSync
    { private static void Postfix(Pawn pawn) => RasenganMastery.Sync(pawn); }

    public sealed class GameComponent_RasenganMastery : GameComponent
    {
        public GameComponent_RasenganMastery(Game game) { }
        public override void FinalizeInit()
        {
            base.FinalizeInit();
            foreach (Pawn pawn in PawnsFinder.AllMapsWorldAndTemporary_Alive) RasenganMastery.Sync(pawn);
        }
        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % 250 != 0) return;
            foreach (Map map in Find.Maps)
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned) RasenganMastery.Sync(pawn);
        }
    }

    public sealed class MapComponent_RasenganVisuals : MapComponent
    {
        private Material normal, large;
        public MapComponent_RasenganVisuals(Map map) : base(map) { }
        public override void MapComponentDraw()
        {
            base.MapComponentDraw();
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
            {
                if (pawn.Dead || pawn.Destroyed) continue;
                bool big = RasenganMastery.Ready(pawn, true) != null;
                bool ready = big || RasenganMastery.Ready(pawn, false) != null;
                bool forming = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(map)).Progress(pawn, out string id, out float progress) ||
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(map)).SphereProgress(pawn, out id, out progress);
                if (!ready && !forming) continue;
                if (forming && !ready) big = id == "NS_OdamaRasengan";
                Vector3 forward = pawn.Rotation.FacingCell.ToVector3();
                Vector3 side = new Vector3(forward.z, 0f, -forward.x);
                Vector3 position = pawn.DrawPos + forward * .25f + side * (big ? .8f : .55f);
                position.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                float size = (big ? RasenganImpact205.OrbSize(pawn) : 1.15f) * (1f + .035f * Mathf.Sin(Find.TickManager.TicksGame * .2f));
                if (forming && !ready) size *= .3f + .7f * Mathf.Clamp01(progress);
                Material material = big
                    ? large ?? (large = MaterialPool.MatFrom("Things/Abilities/OdamaRasenganOrb", ShaderDatabase.TransparentPostLight))
                    : normal ?? (normal = MaterialPool.MatFrom("Things/Abilities/RasenganOrb", ShaderDatabase.TransparentPostLight));
                Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(size, size)), position,
                    Quaternion.AngleAxis(Find.TickManager.TicksGame * 18f, Vector3.up), material, 0);
            }
        }
    }
}
