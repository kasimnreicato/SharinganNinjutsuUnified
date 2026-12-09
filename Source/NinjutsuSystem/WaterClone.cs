using System;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class WaterCloneRules
    {
        public static int Count(float chakra, float reserve) => float.IsNaN(chakra) || float.IsInfinity(chakra) ? 0 :
            Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(0, chakra - reserve) / 15f), 0, 5);
        public static float Share(float chakra, float reserve, int count) => count <= 0 ? 0 :
            Mathf.Max(0, chakra - Mathf.Max(reserve, chakra / (count + 1))) / count * .5f;
    }

    public static class WaterCloneUtility
    {
        public static bool IsWater(Pawn pawn) => pawn?.health?.hediffSet?.hediffs.Any(h => h.TryGetComp<HediffComp_WaterClone>() != null) == true;
        private static readonly string[] WaterNames={"WaterShallow","WaterDeep","ShallowWater","DeepWater","LakeWater","RiverWater","OceanWater"};
        internal static bool NaturalWater(TerrainDef terrain)
        {
            if(terrain==null)return false;
            if(terrain.IsWater||terrain.IsRiver||terrain.IsOcean||terrain.HasTag("Lake"))return true;
            // Compatibility for water terrains whose third-party definitions omit stock tags.
            string name=terrain.defName??"";
            if(name.IndexOf("Water",StringComparison.OrdinalIgnoreCase)<0)return false;
            if(name.EndsWith("Water",StringComparison.OrdinalIgnoreCase))return true;
            foreach(string token in WaterNames)if(name.IndexOf(token,StringComparison.OrdinalIgnoreCase)>=0)return true;
            return false;
        }
        public static bool WaterCell(Map map,IntVec3 c) => WaterCellWithSource(map,c,(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)));
        internal static bool WaterCellWithSource(Map map,IntVec3 c,MapComponent_ElementalPressure water)
        {
            if(map==null||!c.InBounds(map)||c.GetEdifice(map)?.def.passability==Traversability.Impassable)return false;
            return NaturalWater(c.GetTerrain(map)) || water?.HasWater(c)==true;
        }
        public static bool CanOccupy(Pawn pawn, IntVec3 c) => !IsWater(pawn) || WaterCell(pawn.Map, c);
        public static bool Standable(Pawn pawn, IntVec3 c) => c.InBounds(pawn.Map) &&
            (IsWater(pawn) ? WaterCell(pawn.Map, c) : c.Standable(pawn.Map));
        public static bool FindSpawn(Pawn pawn, out IntVec3 c)
        {
            c = GenRadial.RadialCellsAround(pawn.Position, 3f, false)
                .Where(v => WaterCell(pawn.Map, v) && v.GetFirstPawn(pawn.Map) == null).DefaultIfEmpty(IntVec3.Invalid).First();
            return c.IsValid;
        }
        public static bool HasDismissible(Pawn pawn) => pawn?.Spawned == true && !CloneTacticsPolicy.IsClone(pawn) &&
            ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).WaterBusy(pawn) ||
             Find.Maps.SelectMany(m => m.mapPawns.AllPawnsSpawned).Any(p => IsWater(p) && ShadowCloneCombatUtility.Source(p) == pawn));
        public static void Dismiss(Pawn pawn)
        {
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).Cancel(pawn, true);
            foreach (Pawn clone in Find.Maps.SelectMany(m => m.mapPawns.AllPawnsSpawned)
                .Where(p => IsWater(p) && ShadowCloneCombatUtility.Source(p) == pawn).ToList()) ShadowCloneUtility.Dissipate(clone, true);
            pawn.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_WaterClone"))?.ResetCooldown();
        }
        public static bool CanRequest(Pawn pawn, out string reason)
        {
            reason = null;
            if(pawn?.Spawned!=true||pawn.Dead||pawn.Downed){reason=NinjaLocalization.T("NWC_NotReady");return false;}
            if (CloneCreationRules.IsTemporaryClone(pawn)) { reason = NinjaLocalization.T("NCD_CloneCannotCreate"); return false; }
            if(!WaterCell(pawn.Map,pawn.Position))
            {reason=NinjaLocalization.T("NWC_RequiresWater",pawn.Position.GetTerrain(pawn.Map)?.label??NinjaLocalization.T("NWC_UnknownTerrain"));return false;}
            if (SealingArts.Blocked(pawn, "NS_WaterClone", out reason)) return false;
            if ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).Busy(pawn)) { reason = NinjaLocalization.T("NWC_Busy"); return false; }
            float chakra = ChakraUtility.PaymentComp(pawn)?.chakra ?? 0;
            if (WaterCloneRules.Count(chakra, ShadowCloneRules.SourceReserve) == 0) { reason = NinjaLocalization.T("NWC_NeedChakra", ShadowCloneRules.SourceReserve + 15f); return false; }
            if (!FindSpawn(pawn, out _)) { reason = NinjaLocalization.T("NWC_NoSpace"); return false; }
            reason = null; return true;
        }
        internal static void Splash(Pawn pawn)
        {
            if (pawn?.Spawned != true) return;
            Vector3 pos = pawn.DrawPos;
            Map map = pawn.Map;
            SharedWaterVisuals.Ripple(pos, map, 1.85f, 2.2f);
            SharedWaterVisuals.Static("WaterSplash", pos, map, 1.7f);
            SharedWaterVisuals.Static("GroundWaterSplash", pos, map, 1.35f);
            for (int k = 0; k < 6; k++)
            {
                Vector3 dir = Vector3Utility.HorizontalVectorFromAngle(k * 60f + (pawn.thingIDNumber % 37));
                SharedWaterVisuals.Spray(pos + dir * .28f, map, 1.05f, dir * 2.1f, k % 2 == 0);
            }
        }
    }

    public class CompProperties_WaterClone : CompProperties_AbilityEffect
    { public CompProperties_WaterClone() { compClass = typeof(CompAbilityEffect_WaterClone); } }
    public class CompAbilityEffect_WaterClone : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            NinjutsuBalance.ConfigureCooldown(parent);
            if (WaterCloneUtility.HasDismissible(parent.pawn)) { reason = null; return false; }
            return !WaterCloneUtility.CanRequest(parent.pawn, out reason);
        }
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (WaterCloneUtility.HasDismissible(parent.pawn)) { WaterCloneUtility.Dismiss(parent.pawn); return; }
            if (!WaterCloneUtility.CanRequest(parent.pawn, out _)) { parent.ResetCooldown(); return; }
            base.Apply(target, dest);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(parent.pawn.Map)).StartCast(parent.pawn, false, true);
        }
    }
    public class HediffCompProperties_WaterClone : HediffCompProperties
    { public HediffCompProperties_WaterClone() { compClass = typeof(HediffComp_WaterClone); } }
    public class HediffComp_WaterClone : HediffComp_ShadowClone
    {
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            // If the water itself is drained or replaced, the clone cannot survive on land.
            if (pawn?.Spawned == true && pawn.IsHashIntervalTick(15) && !WaterCloneUtility.WaterCell(pawn.Map, pawn.Position))
                ShadowCloneUtility.Dissipate(pawn, false);
        }
    }
    [HarmonyPatch(typeof(Thing), "set_Position")]
    internal static class WaterClonePositionGuard
    {
        private static bool Prefix(Thing __instance, IntVec3 value) => !(__instance is Pawn pawn) ||
            !pawn.Spawned || WaterCloneUtility.CanOccupy(pawn, value);
    }
    [HarmonyPatch(typeof(PawnRenderNodeWorker), nameof(PawnRenderNodeWorker.GetMaterialPropertyBlock))]
    internal static class WaterCloneTint
    {
        internal static void Apply(MaterialPropertyBlock block, PawnDrawParms parms)
        {
            if (block == null || !WaterCloneUtility.IsWater(parms.pawn)) return;
            Color old = block.GetColor(ShaderPropertyIDs.Color);
            if (old.a <= 0.001f && parms.tint.a > 0.001f) old = parms.tint;
            Color water = new Color(.28f, .72f, .95f, 1f);
            water.a = old.a;
            Color tint = Color.Lerp(old, water, .46f);
            block.SetColor(ShaderPropertyIDs.Color, tint);
        }
        private static void Postfix(MaterialPropertyBlock __result, PawnDrawParms parms) => Apply(__result, parms);
    }
    [HarmonyPatch(typeof(PawnRenderNodeWorker), nameof(PawnRenderNodeWorker.PreDraw))]
    internal static class WaterClonePreDrawTint
    { private static void Postfix(PawnRenderNode node, PawnDrawParms parms) => WaterCloneTint.Apply(node.MatPropBlock, parms); }
}
