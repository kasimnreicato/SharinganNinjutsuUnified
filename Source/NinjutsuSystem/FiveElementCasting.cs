using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public class CompProperties_FiveElementArt : CompProperties_AbilityEffect
    { public CompProperties_FiveElementArt() { compClass = typeof(CompAbilityEffect_FiveElementArt); } }
    public class CompAbilityEffect_FiveElementArt : CompAbilityEffect
    {
        private FiveElementArtSpec Art => FiveElementCatalog.Get(parent.def.defName);
        public override bool GizmoDisabled(out string reason)
        {
            NinjutsuBalance.ConfigureCooldown(parent);
            if (!SealingArts.CanBegin(parent.pawn, parent.def.defName, out reason)) return true;
            if (!ChakraAffinityUtility.Allowed(parent.pawn, parent.def.defName, out reason)) return true;
            if (FiveElementUtility.Restrained(parent.pawn)) { reason = NinjutsuSystem.NinjaLocalization.T("NAR_ABCE944D1497"); return true; }
            if ((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(parent.pawn.Map))?.Busy(parent.pawn) == true)
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_780B07804D8D"); return true; }
            float cost = NatureUtility.Cost(parent.pawn, parent.def.defName, FiveElementCatalog.BaseCost(parent.pawn, parent.def.defName));
            if (!ChakraUtility.CanPay(parent.pawn, cost)) { reason = NinjutsuSystem.NinjaLocalization.T("NAR_DAF6E729773E", cost * NinjutsuBalance.S.chakraCost); return true; }
            reason = null; return false;
        }
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            bool valid = Art != null && (AttackTargets214.Attack(parent.def.defName) || ((Art.Target != "pawn" || target.Pawn != null) &&
                (Art.Target != "thing" || target.Thing != null)));
            if (!valid && throwMessages) Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_895CBA13914E"), parent.pawn, MessageTypeDefOf.RejectInput, false);
            if (valid && BasicGenjutsu.IsTechnique(parent.def.defName) &&
                !BasicGenjutsu.CanTarget(parent.pawn, parent.def.defName, target.Pawn))
            {
                if (throwMessages) Messages.Message("NS_GenjutsuInvalidTarget".Translate(), target.Thing ?? parent.pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (valid && SealingRules.IsSeal(parent.def.defName) &&
                !SealingArts.CanTarget(parent.pawn, parent.def.defName, target, out string reason))
            {
                if (throwMessages && !string.IsNullOrEmpty(reason)) Messages.Message(reason, parent.pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return valid && base.Valid(target, throwMessages);
        }
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn pawn = parent.pawn;
            if (Art == null || pawn?.Spawned != true || (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(pawn.Map)).Busy(pawn) ||
                FiveElementUtility.Restrained(pawn) || !ChakraAffinityUtility.Allowed(pawn, parent.def.defName, out _)) return;
            if (BasicGenjutsu.IsTechnique(parent.def.defName) &&
                !BasicGenjutsu.CanTarget(pawn, parent.def.defName, target.Pawn)) return;
            if (SealingRules.IsSeal(parent.def.defName) && !SealingArts.CanTarget(pawn, parent.def.defName, target, out _)) return;
            float cost = NatureUtility.Cost(pawn, parent.def.defName, FiveElementCatalog.BaseCost(pawn, parent.def.defName));
            if (!ElementalPressure.Spend(pawn, parent.def.defName, cost)) return;
            base.Apply(target, dest);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FiveElementCasting>(pawn.Map)).Start(pawn, parent.def.defName, target);
        }
    }
    public class MapComponent_FiveElementCasting : MapComponent
    {
        private List<FiveElementPendingCast> pending = new List<FiveElementPendingCast>();
        public MapComponent_FiveElementCasting(Map map) : base(map) { }
        public bool Busy(Pawn pawn) => pending.Any(c => c.caster == pawn);
        public bool Cancel(Pawn pawn, string expectedAbility)
        {
            if (pawn == null || string.IsNullOrEmpty(expectedAbility)) return false;
            bool removed = pending.RemoveAll(c => c.caster == pawn && c.ability == expectedAbility) > 0;
            if (removed && NinjutsuCastFeedback.CurrentAbility(pawn) == expectedAbility)
                NinjutsuCastFeedback.EndCustom(pawn, true);
            return removed;
        }
        public void Start(Pawn pawn, string id, LocalTargetInfo target)
        {
            NinjutsuCastSnapshot snapshot=BeastNinjutsuBoost.Capture(pawn,id);
            FiveElementArtSpec art = FiveElementCatalog.Get(id);
            if(ChakraTrainingRules.Instant(pawn,id,art.ChargeTicks/60f)){NinjutsuStageAudio.Release(pawn,id);FiveElementCatalog.Cast(pawn,id,target);ChakraUtility.Comp(pawn)?.RecordUse(id);return;}
            int ticks = Mathf.Max(1, Mathf.RoundToInt(art.ChargeTicks * MasteryUtility.ChargeFactor(pawn, id)));
            pawn.pather.StopDead(); NinjutsuCastFeedback.BeginCustom(pawn, id);
            pending.Add(new FiveElementPendingCast { caster = pawn, ability = id, origin = pawn.Position,
                targetCell = target.Cell, targetThing = target.Thing, total = ticks, remaining = ticks, snapshot=snapshot });
        }
        public override void MapComponentTick()
        {
            base.MapComponentTick();
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                FiveElementPendingCast cast = pending[i]; Pawn pawn = cast.caster;
                if (pawn?.Spawned != true || pawn.Map != map || pawn.Dead || pawn.Position != cast.origin ||
                    HiddenMist.Blocks(pawn, cast.targetThing) || FiveElementUtility.Restrained(pawn) ||
                    pawn.stances?.stunner?.Stunned==true || NinjutsuCastState.Interrupted(pawn))
                { NinjutsuCastFeedback.EndCustom(pawn, true); pending.RemoveAt(i); continue; }
                pawn.pather.StopDead();
                if (NinjutsuCastFeedback.CurrentAbility(pawn) != cast.ability) NinjutsuCastFeedback.BeginCustom(pawn, cast.ability);
                NinjutsuCastFeedback.UpdateCustom(pawn, 1f - cast.remaining / (float)cast.total);
                if (--cast.remaining > 0) continue;
                pending.RemoveAt(i); NinjutsuCastFeedback.EndCustom(pawn, false);
                using var boostScope=BeastNinjutsuBoost.Enter(pawn,cast.ability,cast.snapshot);
                LocalTargetInfo aim = cast.targetThing?.Spawned == true && cast.targetThing.Map == map
                    ? new LocalTargetInfo(cast.targetThing) : new LocalTargetInfo(cast.targetCell);
                FiveElementArtSpec art=FiveElementCatalog.Get(cast.ability);
                if (!aim.Cell.InBounds(map) || art==null ||
                    !ChakraAffinityUtility.Allowed(pawn,cast.ability,out _) ||
                    (!AttackTargets214.Attack(cast.ability) && ((art.Target=="pawn" && aim.Pawn==null) || (art.Target=="thing" && aim.Thing==null))) ||
                    (art.Range>0f && !NinjutsuRangeUtility.Contains(pawn,cast.ability,aim)))
                {
                    if (art?.Range>0f && !NinjutsuRangeUtility.Contains(pawn,cast.ability,aim))
                        Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_00E458731FA7"), pawn, MessageTypeDefOf.RejectInput, false);
                    continue;
                }
                NinjutsuStageAudio.Release(pawn,cast.ability);
                FiveElementCatalog.Cast(pawn, cast.ability, aim);
                ChakraUtility.Comp(pawn)?.RecordUse(cast.ability);
            }
        }
        public override void ExposeData()
        { base.ExposeData(); Scribe_Collections.Look(ref pending, "fiveElementPendingCasts", LookMode.Deep); if (Scribe.mode == LoadSaveMode.PostLoadInit && pending == null) pending = new List<FiveElementPendingCast>(); }
        public override void MapComponentDraw()
        {
            if(!Visuals215.VfxMod.ActiveAtStartup||pending.Count==0||Find.CurrentMap!=map)return;
            int tick=Find.TickManager.TicksGame;
            foreach(var cast in pending)
            {
                if(cast.caster?.Spawned!=true||cast.caster.Map!=map||
                    !NatureUtility.TryNatureOf(cast.ability,out var nature)||nature!=ChakraNature.Lightning)continue;
                Vector3 offset=(cast.targetCell-cast.caster.Position).ToVector3().Yto0().normalized;
                float progress=1f-cast.remaining/(float)Mathf.Max(1,cast.total);
                LightningVisualArc.DrawCharge(cast.caster.DrawPos+offset*.43f,progress,tick);
                if(cast.ability=="NS_Kirin"&&progress>.7f)
                    LightningVisualArc.DrawKirinOutline(cast.targetCell.ToVector3Shifted(),progress,tick);
            }
        }
    }
    public class FiveElementPendingCast : IExposable
    {
        public Pawn caster; public Thing targetThing; public IntVec3 origin, targetCell;
        public string ability; public int total, remaining;
        public NinjutsuCastSnapshot snapshot;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster"); Scribe_References.Look(ref targetThing, "targetThing");
            Scribe_Values.Look(ref origin, "origin"); Scribe_Values.Look(ref targetCell, "targetCell");
            Scribe_Values.Look(ref ability, "ability"); Scribe_Values.Look(ref total, "total", 1); Scribe_Values.Look(ref remaining, "remaining", 1);
            Scribe_Deep.Look(ref snapshot,"beastNinjutsuSnapshot");
        }
    }
    [HarmonyPatch(typeof(Verb), "get_EffectiveRange")]
    public static class FiveElementRangePatch
    {
        public static void Postfix(Verb __instance, ref float __result)
        { if (__instance is Verb_CastAbility cast && FiveElementCatalog.Get(cast.Ability?.def?.defName) != null)
            __result *= MasteryUtility.RangeFactor(cast.Ability.pawn, cast.Ability.def.defName); }
    }
}
