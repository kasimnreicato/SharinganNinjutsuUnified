using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public static class TailedBeastGameplay
    {
        public const string ControlStatus = "NS_TailedBeastControlled";
        public const string HostStatus = "NS_TailedBeastHost";
        public const int ControlTicks = 6000;
        internal static bool HasHostMarkerDef => DefDatabase<HediffDef>.GetNamedSilentFail(HostStatus) != null;
        internal static bool HasHostStatus(Pawn host) => host?.health?.hediffSet?.hediffs.Any(h =>
            h.def?.defName == HostStatus && !h.ShouldRemove) == true;
        public static HediffComp_TailedBeastControl Control(Pawn beast) => beast?.health?.hediffSet?.hediffs
            .Select(h => h.TryGetComp<HediffComp_TailedBeastControl>()).FirstOrDefault(c => c != null && !c.CompShouldRemove);
        public static bool HasControlEye(Pawn caster) => caster?.health?.hediffSet?.hediffs.Any(h =>
            !h.ShouldRemove && (h.def.defName == "SC_MangekyoHediff" ||
                h.def.defName == "SC_EternalMangekyoHediff" || h.def.defName == "SC_RinneganHediff") &&
            (h.Part == null || !caster.health.hediffSet.PartIsMissing(h.Part))) == true;
        public static bool CanControl(Pawn caster, Pawn beast, out string reason)
        {
            reason = null;
            if (!TailedBeasts.IsUnique(beast)) return true;
            if (caster?.Spawned != true || beast?.Spawned != true || beast.Dead || caster.Map != beast.Map)
            { reason = NinjaLocalization.T("NSTBQ_InvalidBeast"); return false; }
            if (!HasControlEye(caster))
            { reason = NinjaLocalization.T("NSTBQ_EyeRequired"); return false; }
            return true;
        }
        public static bool TryControl(Pawn caster, Pawn beast)
        {
            if (!CanControl(caster, beast, out string reason))
            { if (!string.IsNullOrEmpty(reason)) Messages.Message(reason, caster, MessageTypeDefOf.RejectInput, false); return false; }
            if (!TailedBeasts.IsUnique(beast)) return false;
            HediffDef def = DefDatabase<HediffDef>.GetNamed(ControlStatus);
            Hediff h = beast.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null) h = beast.health.AddHediff(def);
            h.TryGetComp<HediffComp_TailedBeastControl>().Begin(caster, Find.TickManager.TicksGame + ControlTicks);
            beast.Map.designationManager.RemoveAllDesignationsOn(beast);
            beast.mindState?.mentalStateHandler?.Reset();
            beast.jobs?.StopAll();
            beast.pather?.StopDead();
            if (beast.Faction != caster.Faction) beast.SetFaction(caster.Faction);
            NinjutsuPractice.Record(caster, "SC_SharinganGenjutsu");
            Messages.Message(NinjaLocalization.T("NSTBQ_ControlSuccess", beast.LabelShort), beast, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }
        public static IEnumerable<Pawn> Receivers(Pawn caster, Pawn beast) =>
            beast.Map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.Humanlike && !p.Dead &&
                p.Faction == caster.Faction && !CloneTacticsPolicy.IsClone(p) &&
                p.Position.InHorDistOf(beast.Position, 6f));
        public static bool CanSeal(Pawn caster, Pawn beast, out string reason)
        {
            reason = null;
            if (caster?.Spawned != true || beast?.Spawned != true || caster.Map != beast.Map || beast.Dead)
            { reason = NinjaLocalization.T("NSTBQ_InvalidBeast"); return false; }
            HediffComp_TailedBeastControl control = Control(beast);
            if (control?.controller == null || control.controller.Faction != caster?.Faction)
            { reason = NinjaLocalization.T("NSTBQ_ControlFirst"); return false; }
            if (!Receivers(caster, beast).Any())
            { reason = NinjaLocalization.T("NSTBQ_NoReceiver"); return false; }
            return true;
        }
        public static void SelectReceiver(Pawn caster, Pawn beast)
        {
            if (!CanSeal(caster, beast, out string reason))
            { Messages.Message(reason, caster, MessageTypeDefOf.RejectInput, false); return; }
            List<FloatMenuOption> choices = Receivers(caster, beast).OrderBy(p => p != caster).Select(host =>
                new FloatMenuOption(NinjaLocalization.T(host == caster ? "NSTBQ_SealSelf" : "NSTBQ_SealOther", host.LabelShort),
                    () => Seal(caster, beast, host))).ToList();
            if (caster.Faction == Faction.OfPlayer) Find.WindowStack.Add(new FloatMenu(choices));
            else if (Receivers(caster, beast).Contains(caster)) Seal(caster, beast, caster);
        }
        public static bool Seal(Pawn caster, Pawn beast, Pawn host)
        {
            if (caster?.Spawned != true || beast?.Spawned != true || caster.Map != beast.Map ||
                !CanSeal(caster, beast, out _) || !Receivers(caster, beast).Contains(host)) return false;
            // Remove hypnosis before storage so its timer cannot later overwrite
            // the original beast's faction while it is inside the host.
            HediffComp_TailedBeastControl comp = Control(beast);
            comp.suppressRage = true;
            beast.health.RemoveHediff(comp.parent);
            if (TailedBeasts.Registry.TrySealInto(host, beast))
            {
                FleckMaker.ThrowDustPuff(host.DrawPos, host.Map, 2f);
                Messages.Message(NinjaLocalization.T("NSTBQ_SealSuccess", beast.LabelShort, host.LabelShort),
                    host, MessageTypeDefOf.PositiveEvent, false);
                return true;
            }
            // Failed transfers leave the original creature on the map.
            TryControl(caster, beast);
            return false;
        }
        public static void AddHostStatus(Pawn host)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(HostStatus);
            if(def==null)return;
            Hediff existing=host.health.hediffSet.GetFirstHediffOfDef(def);
            // Saved HediffWithComps instances retain their old runtime class.
            // Migrate the marker, while energy/rage stay on the registry record.
            if(existing!=null&&!(existing is Hediff_TailedBeastHost))
            {
                JinchurikiHost.markerMigration++;
                try { host.health.RemoveHediff(existing);existing=null; }
                finally { JinchurikiHost.markerMigration--; }
            }
            if(existing==null)host.health.AddHediff(def);
        }
        public static void RemoveHostStatus(Pawn host)
        {
            if(host?.health?.hediffSet==null||JinchurikiHost.HasAnyBinding(host))return;
            foreach (Hediff h in host.health.hediffSet.hediffs.Where(h => h.def.defName == HostStatus).ToList())
                host.health.RemoveHediff(h);
        }
        public static void Enrage(Pawn beast, Pawn instigator = null, bool taming = false)
        {
            if (beast?.Spawned != true || beast.Dead || !TailedBeasts.IsUnique(beast)) return;
            CompTailedBeastBody body = beast.TryGetComp<CompTailedBeastBody>();
            if (body != null) body.enraged = true;
            HediffComp_TailedBeastControl control = Control(beast);
            if (control == null && beast.MentalStateDef == MentalStateDefOf.ManhunterPermanent && !taming) return;
            if (control != null)
            {
                if (!taming) return;
                control.suppressRage = true;
                beast.health.RemoveHediff(control.parent);
            }
            beast.Map.designationManager.RemoveAllDesignationsOn(beast);
            beast.jobs?.StopAll();
            beast.pather?.StopDead();
            beast.mindState?.mentalStateHandler?.Reset();
            beast.mindState?.mentalStateHandler?.TryStartMentalState(
                MentalStateDefOf.ManhunterPermanent, forced: true, forceWake: true);
            if (taming) Messages.Message(NinjaLocalization.T("NSTBQ_TameAnger", beast.LabelShort),
                beast, MessageTypeDefOf.ThreatBig, false);
        }
    }

    public sealed class CompProperties_TailedBeastBody : CompProperties
    { public CompProperties_TailedBeastBody() { compClass = typeof(CompTailedBeastBody); } }
    public sealed class CompTailedBeastBody : ThingComp
    {
        public bool enraged;
        public override void PostExposeData() { base.PostExposeData(); Scribe_Values.Look(ref enraged, "beastEnraged"); }
        public override void CompTick()
        {
            if (!(parent is Pawn pawn) || pawn.Dead || !pawn.IsHashIntervalTick(60)) return;
            float remaining = 24f;
            foreach (Hediff_Injury injury in pawn.health.hediffSet.hediffs.OfType<Hediff_Injury>()
                .Where(i => !i.IsPermanent()).OrderByDescending(i => i.Severity).ToList())
            {
                float amount = Mathf.Min(remaining, injury.Severity);
                injury.Heal(amount); remaining -= amount;
                if (remaining <= 0f) break;
            }
        }
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (!(parent is Pawn pawn) || pawn.Faction != Faction.OfPlayer || TailedBeastGameplay.Control(pawn) == null) yield break;
            yield return new Command_Action
            {
                defaultLabel = NinjaLocalization.T("NSTBQ_Move"),
                defaultDesc = NinjaLocalization.T("NSTBQ_ControlOrder"),
                icon = ContentFinder<Texture2D>.Get("UI/Abilities/SharinganInsight"),
                action = () => Find.Targeter.BeginTargeting(new TargetingParameters { canTargetLocations = true, canTargetPawns = false },
                    target => { if (pawn.Spawned && TailedBeastGameplay.Control(pawn) != null &&
                        target.Cell.InBounds(pawn.Map) && target.Cell.Standable(pawn.Map))
                        pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, target.Cell), JobTag.Misc); })
            };
            yield return new Command_Action
            {
                defaultLabel = NinjaLocalization.T("NSTBQ_Attack"),
                defaultDesc = NinjaLocalization.T("NSTBQ_ControlOrder"),
                icon = ContentFinder<Texture2D>.Get("UI/Abilities/SharinganInsight"),
                action = () => Find.Targeter.BeginTargeting(new TargetingParameters
                    { canTargetPawns = true, canTargetBuildings = true, canTargetLocations = false },
                    target => { if (pawn.Spawned && TailedBeastGameplay.Control(pawn) != null && target.HasThing &&
                        target.Thing.Map == pawn.Map && target.Thing != pawn)
                        pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.AttackMelee, target), JobTag.Misc); })
            };
        }
    }
    public sealed class HediffCompProperties_TailedBeastControl : HediffCompProperties
    { public HediffCompProperties_TailedBeastControl() { compClass = typeof(HediffComp_TailedBeastControl); } }
    public sealed class HediffComp_TailedBeastControl : HediffComp
    {
        public Pawn controller;
        private Faction originalFaction;
        private bool captured;
        public bool suppressRage;
        private int expires = -1;
        public void Begin(Pawn caster, int until)
        {
            if (!captured) { originalFaction = parent.pawn.Faction; captured = true; }
            controller = caster; expires = until;
        }
        public override bool CompShouldRemove => expires >= 0 &&
            (Find.TickManager.TicksGame >= expires || controller == null || controller.Dead || controller.Destroyed);
        public override string CompTipStringExtra => NinjaLocalization.T("NSTBQ_ControlTip",
            controller?.LabelShort ?? "?", Mathf.Max(0, expires - Find.TickManager.TicksGame) / 60f);
        public override void CompPostPostRemoved()
        {
            Pawn pawn = parent.pawn;
            if (captured && !pawn.Destroyed)
            {
                pawn.jobs?.StopAll();
                if (pawn.Faction != originalFaction) pawn.SetFaction(originalFaction);
            }
            base.CompPostPostRemoved();
            if (!suppressRage && pawn.Spawned && !pawn.Dead) TailedBeastGameplay.Enrage(pawn);
        }
        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref controller, "controller");
            Scribe_References.Look(ref originalFaction, "originalFaction");
            Scribe_Values.Look(ref captured, "captured");
            Scribe_Values.Look(ref expires, "expires", -1);
        }
    }
    public sealed class HediffCompProperties_TailedBeastHost : HediffCompProperties
    { public HediffCompProperties_TailedBeastHost() { compClass = typeof(HediffComp_TailedBeastHost); } }
    public sealed partial class HediffComp_TailedBeastHost : HediffComp
    {
        public override string CompLabelInBracketsExtra => JinchurikiHost.BindingLabel(parent.pawn, JinchurikiHost.Record(parent.pawn));
        public override string CompTipStringExtra => JinchurikiHost.Description(parent.pawn);
        public override void CompPostTick(ref float severityAdjustment)
        { base.CompPostTick(ref severityAdjustment);JinchurikiHost.Tick(parent.pawn); }
        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            if(JinchurikiHost.markerMigration>0)return;
            Pawn host = parent.pawn;
            if (host?.health?.hediffSet == null || host.health.hediffSet.hediffs.Any(h =>
                h != parent && h.def?.defName == TailedBeastGameplay.HostStatus && !h.ShouldRemove)) return;
            var registry = TailedBeasts.Registry;
            if (registry != null)
                foreach (var record in registry.RecordsForHost(host).ToArray()) JinchurikiHost.ClearHost(host, record);
            if (!host.Dead && !host.Destroyed && JinchurikiHost.PersonalRecord(host) != null)
                TailedBeastGameplay.AddHostStatus(host);
        }
    }
    public sealed class CompProperties_TailedBeastGenjutsuGate : CompProperties_AbilityEffect
    { public CompProperties_TailedBeastGenjutsuGate() { compClass = typeof(CompAbilityEffect_TailedBeastGenjutsuGate); } }
    public sealed class CompAbilityEffect_TailedBeastGenjutsuGate : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if ((parent.def.defName == "SC_Kotoamatsukami" || parent.def.defName == "SC_Tsukuyomi") &&
                target.Pawn?.RaceProps.Animal == true && !TailedBeasts.IsUnique(target.Pawn)) return false;
            bool ok = TailedBeastGameplay.CanControl(parent.pawn, target.Pawn, out string reason);
            if (!ok && throwMessages) Messages.Message(reason, parent.pawn, MessageTypeDefOf.RejectInput, false);
            return ok;
        }
        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest) => Valid(target);
    }

    [HarmonyPatch(typeof(Designator_Tame), nameof(Designator_Tame.CanDesignateThing), new[] { typeof(Thing) })]
    public static class BeastTameDesignationAvailabilityPatch
    {
        public static bool Prefix(Thing t, ref AcceptanceReport __result)
        {
            if (!(t is Pawn pawn) || !TailedBeasts.IsUnique(pawn)) return true;
            __result = pawn.Spawned && !pawn.Dead;
            return false;
        }
    }
    [HarmonyPatch(typeof(Designator_Tame), nameof(Designator_Tame.DesignateThing), new[] { typeof(Thing) })]
    public static class BeastTameClickPatch
    {
        public static bool Prefix(Thing t)
        {
            if (!(t is Pawn pawn) || !TailedBeasts.IsUnique(pawn)) return true;
            TailedBeastGameplay.Enrage(pawn, taming: true);
            return false;
        }
    }
    [HarmonyPatch(typeof(DesignationManager), nameof(DesignationManager.AddDesignation), new[] { typeof(Designation) })]
    public static class BeastTameAssignmentPatch
    {
        public static bool Prefix(Designation newDes)
        {
            if (newDes?.def != DesignationDefOf.Tame || !(newDes.target.Thing is Pawn pawn) || !TailedBeasts.IsUnique(pawn)) return true;
            TailedBeastGameplay.Enrage(pawn, taming: true);
            return false;
        }
    }
    [HarmonyPatch]
    public static class BeastRecruitGuardPatch
    {
        public static IEnumerable<MethodBase> TargetMethods() => typeof(InteractionWorker_RecruitAttempt)
            .GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name == "DoRecruit" &&
                m.GetParameters().Length >= 2 && m.GetParameters()[1].ParameterType == typeof(Pawn));
        public static bool Prefix(Pawn recruiter, Pawn recruitee, object[] __args)
        {
            if (!TailedBeasts.IsUnique(recruitee)) return true;
            for (int i = 2; i < __args.Length; i++)
                if (__args[i] == null || __args[i] is string) __args[i] = null;
            TailedBeastGameplay.Enrage(recruitee, recruiter, true); return false;
        }
    }
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.PostApplyDamage), new[] { typeof(DamageInfo), typeof(float) })]
    public static class BeastDamageAngerPatch
    {
        public static void Postfix(Pawn __instance, DamageInfo dinfo, float totalDamageDealt)
        {
            if (totalDamageDealt > 0 && TailedBeasts.IsUnique(__instance) && !__instance.Dead)
                TailedBeastGameplay.Enrage(__instance, dinfo.Instigator as Pawn);
        }
    }
    [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "ApplyMeleeDamageToTarget", new[] { typeof(LocalTargetInfo) })]
    public static class BeastMeleeAreaPatch
    {
        [ThreadStatic] private static bool splashing;
        public static void Prefix(LocalTargetInfo target, out IntVec3 __state) { __state = target.Cell; }
        public static void Postfix(Verb_MeleeAttackDamage __instance, LocalTargetInfo target, DamageWorker.DamageResult __result, IntVec3 __state)
        {
            Pawn beast = __instance.CasterPawn;
            if (splashing || beast?.Spawned != true || !TailedBeasts.IsUnique(beast) ||
                __result.totalDamageDealt <= 0) return;
            CompTailedBeastBody body = beast.TryGetComp<CompTailedBeastBody>();
            if (body != null) body.enraged = true;
            var hit = new HashSet<Thing>();
            Map map = beast.Map; IntVec3 center = __state;
            float damage = Mathf.Max(30f, __instance.verbProps.AdjustedMeleeDamageAmount(__instance, beast) * .5f);
            try
            {
                splashing = true;
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, 3.5f, true))
                {
                    if (!cell.InBounds(map)) continue;
                    foreach (Thing thing in cell.GetThingList(map).ToList())
                    {
                        if (thing == beast || thing == target.Thing || thing.Destroyed ||
                            !(thing is Pawn || thing is Building) || !hit.Add(thing) ||
                            TailedBeastGameplay.Control(beast) != null && thing.Faction == beast.Faction ||
                            !GenSight.LineOfSight(center, cell, map, skipFirstCell: true)) continue;
                        ShadowCloneNinjutsuSafety.Hit(thing,new DamageInfo(DamageDefOf.Blunt, damage, .6f, -1, beast));
                    }
                }
                FleckMaker.ThrowDustPuff(center.ToVector3Shifted(), map, 3.5f);
            }
            finally { splashing = false; }
        }
    }
}
