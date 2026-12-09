using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Providers own host identity and the extraction transaction. The built-in
    // provider releases the registered original, never a newly generated copy.
    public interface ITailedBeastSealProvider
    {
        bool CanExtract(Pawn host, out string reason);
        bool TryExtract(Pawn caster, Pawn host, out Pawn releasedBeast, out string reason);
    }
    public static class TailedBeastSealBridge
    {
        private static readonly List<ITailedBeastSealProvider> providers = new List<ITailedBeastSealProvider>();
        public static bool Available => providers.Count != 0;
        public static void Register(ITailedBeastSealProvider provider)
        { if (provider != null && !providers.Contains(provider)) providers.Add(provider); }
        public static void Unregister(ITailedBeastSealProvider provider) { providers.Remove(provider); }
        public static bool CanExtract(Pawn host, out string reason)
        {
            reason = NinjaLocalization.T("NSE_NoBeastSystem");
            foreach (var provider in providers)
                if (provider.CanExtract(host, out reason)) return true;
            return false;
        }
        public static bool TryExtract(Pawn caster, Pawn host, out Pawn beast, out string reason)
        {
            beast = null; reason = NinjaLocalization.T("NSE_NoBeastSystem");
            foreach (var provider in providers)
                if (provider.CanExtract(host, out reason))
                    return provider.TryExtract(caster, host, out beast, out reason);
            return false;
        }
    }

    public static class SealingArts
    {
        public static Action<Pawn> PrepareCloneDismiss;
        private sealed class SealProfile
        {
            internal int tick = int.MinValue;
            internal bool soul, five, eight, contract;
        }
        private static readonly ConditionalWeakTable<Pawn, SealProfile> profiles = new ConditionalWeakTable<Pawn, SealProfile>();
        private static SealProfile Profile(Pawn pawn)
        {
            if (pawn == null) return null;
            SealProfile profile = profiles.GetValue(pawn, static _ => new SealProfile());
            int now = Find.TickManager?.TicksGame ?? -1;
            if (profile.tick == now) return profile;
            profile.soul = profile.five = profile.eight = profile.contract = false;
            if (pawn.health?.hediffSet?.hediffs != null)
                foreach (Hediff h in pawn.health.hediffSet.hediffs)
                {
                    string id = h.def.defName;
                    if (id != SealingRules.SoulStatus && id != SealingRules.FiveStatus &&
                        id != SealingRules.EightStatus && id != SealingRules.ContractStatus || h.ShouldRemove) continue;
                    profile.soul |= id == SealingRules.SoulStatus;
                    profile.five |= id == SealingRules.FiveStatus;
                    profile.eight |= id == SealingRules.EightStatus;
                    profile.contract |= id == SealingRules.ContractStatus;
                }
            profile.tick = now;
            return profile;
        }
        private static void Invalidate(Pawn pawn)
        { if (pawn != null && profiles.TryGetValue(pawn, out var profile)) profile.tick = int.MinValue; }
        public static bool Has(Pawn pawn, string status) => pawn?.health?.hediffSet?.hediffs.Any(
            h => h.def.defName == status && !h.ShouldRemove) == true;
        public static bool Blocked(Pawn pawn, string ability, out string reason)
        {
            SealProfile profile = Profile(pawn);
            bool active = profile != null && (profile.soul || profile.five || profile.eight || profile.contract);
            bool blocked = active && SealingRules.Blocked(ability, ChakraAffinityUtility.IsTaijutsu(ability),
                profile.soul, profile.five, profile.eight, profile.contract);
            reason = blocked ? NinjaLocalization.T("NSE_Sealed") : null;
            return blocked;
        }
        public static bool CanBegin(Pawn caster, string id, out string reason)
        {
            reason = null;
            if (!SealingRules.IsSeal(id)) return true;
            if (caster?.Spawned != true || caster.Dead || caster.Downed) return false;
            if (SealingRules.Sacrificial(id) && CloneTacticsPolicy.IsClone(caster))
            { reason = NinjaLocalization.T("NSE_OriginalOnly"); return false; }
            if (id == SealingRules.BeastRelease && !TailedBeastSealBridge.Available)
            { reason = NinjaLocalization.T("NSE_NoBeastSystem"); return false; }
            if (id == SealingRules.ReaperRelease && !((global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_ReaperSeals>(Current.Game))?.HasSeals ?? false))
            { reason = NinjaLocalization.T("NSE_NoSouls"); return false; }
            return true;
        }
        public static bool CanTarget(Pawn caster, string id, LocalTargetInfo target, out string reason)
        {
            if (!CanBegin(caster, id, out reason)) return false;
            if (id == SealingRules.ReaperRelease) return true;
            Pawn victim = target.Pawn;
            if (victim == null || !victim.Spawned || victim.Map != caster.Map || victim.Dead ||
                victim.RaceProps.IsMechanoid || !victim.RaceProps.IsFlesh)
            { reason = NinjaLocalization.T("NSE_LivingTarget"); return false; }
            if (id == SealingRules.Reaper && (victim == caster || CloneTacticsPolicy.IsClone(victim)))
            { reason = NinjaLocalization.T("NSE_RealSoulTarget"); return false; }
            if (id == SealingRules.BeastRelease)
                return UniqueTailedBeastSealProvider.ExtractableBindings(victim).Any() || TailedBeastSealBridge.CanExtract(victim, out reason);
            if (id == SealingRules.Four && TailedBeasts.IsUnique(victim))
                return TailedBeastGameplay.CanSeal(caster, victim, out reason);
            if (id != SealingRules.Reaper && id != SealingRules.Contract && ChakraUtility.Comp(victim) == null)
            { reason = NinjaLocalization.T("NSE_NoChakraTarget"); return false; }
            return true;
        }
        public static void Cast(Pawn caster, string id, LocalTargetInfo target)
        {
            if (!CanTarget(caster, id, target, out string reason))
            { if (!string.IsNullOrEmpty(reason)) Messages.Message(reason, caster, MessageTypeDefOf.RejectInput, false); return; }
            if (id == SealingRules.ReaperRelease)
            {
                int count = (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_ReaperSeals>(Current.Game)).ReleaseAll();
                if (count == 0) return;
                Feedback(caster);
                Messages.Message(NinjaLocalization.T("NSE_SoulsReleased", count), caster, MessageTypeDefOf.NeutralEvent, false);
                caster.Kill(new DamageInfo(DamageDefOf.ExecutionCut, 99999f, 999f, -1f, caster));
                return;
            }
            Pawn victim = target.Pawn;
            if (id == SealingRules.Four && TailedBeasts.IsUnique(victim))
            { TailedBeastGameplay.SelectReceiver(caster, victim); return; }
            if (id == SealingRules.Reaper && NinjutsuNonlethal.Enabled)
            { NinjutsuNonlethal.KnockOut(victim,caster);Feedback(victim);return; }
            if (id == SealingRules.Reaper)
            {
                (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_ReaperSeals>(Current.Game)).Bind(caster, victim);
                Feedback(victim);
                // Both seals exist before death, so resurrection callbacks cannot
                // revive one participant during the other participant's Kill.
                try { victim.Kill(new DamageInfo(DamageDefOf.ExecutionCut, 99999f, 999f, -1f, caster)); }
                finally { if (!caster.Dead) caster.Kill(new DamageInfo(DamageDefOf.ExecutionCut, 99999f, 999f, -1f, caster)); }
                return;
            }
            if (id == SealingRules.BeastRelease)
            {
                ReleaseBeast(caster, victim);
                return;
            }
            if (id == SealingRules.Contract)
            {
                Pawn owner = CloneTacticsPolicy.Source(victim) ?? victim;
                ApplyStatus(owner, SealingRules.ContractStatus);
                if (owner.Spawned) (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(owner.Map)).Cancel(owner);
                foreach (Pawn clone in Find.Maps.SelectMany(m => m.mapPawns.AllPawnsSpawned)
                    .Where(p => CloneTacticsPolicy.Source(p) == owner).ToList())
                {
                    PrepareCloneDismiss?.Invoke(clone);
                    ShadowCloneUtility.Dissipate(clone, false);
                }
                if (victim.Spawned) Feedback(victim);
                return;
            }
            if (id == SealingRules.Four || id == SealingRules.Eight)
            {
                string status = SealingRules.PressureStatus(id, Has(victim, SealingRules.FourStatus), Has(victim, SealingRules.EightStatus));
                RemoveStatus(victim, SealingRules.FourStatus);
                ApplyStatus(victim, status);
                ClampChakra(victim);
            }
            else ApplyStatus(victim, SealingRules.FiveStatus);
            if (id == SealingRules.Eight || id == SealingRules.Five || Has(victim, SealingRules.EightStatus))
            {
                victim.stances?.stunner?.StunFor(30, caster, false);
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(victim.Map)).Cancel(victim);
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_MobileRasenganCharge>(victim.Map)).Cancel(victim);
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FlyingRaijinCombo>(victim.Map)).Cancel(victim);
                SuppressEnhancements(victim);
                ClampChakra(victim);
            }
            Feedback(victim);
        }

        private static void ReleaseBeast(Pawn caster, Pawn host)
        {
            var selected = TailedBeasts.Registry?.ForHost(host);
            var choices = UniqueTailedBeastSealProvider.ExtractableBindings(host).OrderBy(r => r != selected)
                .ThenBy(r => r.tails).ToList();
            if (choices.Count == 0)
            {
                if (TailedBeastSealBridge.TryExtract(caster, host, out _, out string reason)) Feedback(host);
                else Messages.Message(reason, caster, MessageTypeDefOf.RejectInput, false);
                return;
            }

            void Release(Pawn expected)
            {
                if (!CanTarget(caster, SealingRules.BeastRelease, host, out string reason))
                {
                    if (!string.IsNullOrEmpty(reason)) Messages.Message(reason, caster, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                if (!NinjutsuRangeUtility.Contains(caster, SealingRules.BeastRelease, host))
                {
                    Messages.Message(NinjaLocalization.T("NAR_00E458731FA7"), caster, MessageTypeDefOf.RejectInput, false);
                    return;
                }
                var record = TailedBeasts.Registry?.RegisteredBinding(host, expected);
                if (UniqueTailedBeastSealProvider.TryExtractSelected(caster, host, record, out _, out reason)) Feedback(host);
                else Messages.Message(reason, caster, MessageTypeDefOf.RejectInput, false);
            }

            if (caster.Faction != Faction.OfPlayer || choices.Count == 1 && choices[0] == selected)
            {
                Release(choices[0].beast);
                return;
            }
            var options = choices.Select(record =>
            {
                Pawn expected = record.beast;
                return new FloatMenuOption(JinchurikiHost.BindingLabel(host, record), () => Release(expected));
            }).ToList();
            Find.WindowStack.Add(new FloatMenu(options));
        }
        public static void ApplyStatus(Pawn pawn, string name)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
            if (def == null) return;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(def) ?? pawn.health.AddHediff(def);
            var timer = h.TryGetComp<HediffComp_Disappears>();
            if (timer != null) timer.ticksToDisappear = Mathf.Max(timer.ticksToDisappear, SealingRules.Duration(name));
            Invalidate(pawn);
        }
        public static void RemoveStatus(Pawn pawn, string name)
        {
            foreach (Hediff h in pawn?.health?.hediffSet?.hediffs.Where(h => h.def.defName == name).ToList() ?? new List<Hediff>())
                pawn.health.RemoveHediff(h);
            Invalidate(pawn);
        }
        internal static void ClampChakra(Pawn pawn)
        {
            var chakra = ChakraUtility.Comp(pawn);
            if (chakra == null) return;
            float fraction = SealingRules.ChakraCeiling(Has(pawn, SealingRules.FourStatus), Has(pawn, SealingRules.EightStatus));
            if (fraction < 1f) chakra.chakra = Mathf.Min(chakra.chakra, chakra.Maximum * fraction);
        }
        private static readonly HashSet<string> enhancements = new HashSet<string> {
            "NS_RasenganBuff", "NS_OdamaRasenganBuff", "NS_LightningChakraModeActive",
            "NS_LightningFangsActive", "NS_EarthFistArmor", "SC_InsightModeBuff", "SC_InsightModeDualBuff",
            "NS_FireStrikeEnchant", "NS_FireDragonClawEnchant", "NS_WindBladeEnchant",
            "SC_SusanooActive", "SC_SusanooHalfActive", "SC_SusanooCompleteActive","SC_SusanooRibsActive","SC_SusanooArmorActive","SC_SusanooLeggedActive", "NS_SageModeActive"
        };
        private static void SuppressEnhancements(Pawn pawn)
        {
            foreach (Hediff h in pawn.health.hediffSet.hediffs.Where(h => enhancements.Contains(h.def.defName)).ToList())
                pawn.health.RemoveHediff(h);
        }
        private static void Feedback(Pawn pawn)
        {
            if (pawn?.Spawned == true) FleckMaker.Static(pawn.DrawPos, pawn.Map, FleckDefOf.PsycastAreaEffect, 2.2f);
        }
    }

    public class CompProperties_SealingStatus : HediffCompProperties
    { public CompProperties_SealingStatus() { compClass = typeof(HediffComp_SealingStatus); } }
    public class HediffComp_SealingStatus : HediffComp
    {
        public override void CompPostTick(ref float severityAdjustment)
        {
            if (parent.pawn.IsHashIntervalTick(15)) SealingArts.ClampChakra(parent.pawn);
        }
    }

    public sealed class ReaperSealRecord : IExposable
    {
        public Pawn caster, victim;
        public string casterName, victimName;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster"); Scribe_References.Look(ref victim, "victim");
            Scribe_Values.Look(ref casterName, "casterName"); Scribe_Values.Look(ref victimName, "victimName");
        }
    }
    public sealed class GameComponent_ReaperSeals : GameComponent
    {
        private List<ReaperSealRecord> records = new List<ReaperSealRecord>();
        public GameComponent_ReaperSeals(Game game) { }
        public bool HasSeals => records.Count != 0;
        public void Bind(Pawn caster, Pawn victim)
        {
            SealingArts.ApplyStatus(caster, SealingRules.SoulStatus);
            SealingArts.ApplyStatus(victim, SealingRules.SoulStatus);
            records.Add(new ReaperSealRecord { caster = caster, victim = victim,
                casterName = caster.LabelShort, victimName = victim.LabelShort });
        }
        public int ReleaseAll()
        {
            int count = records.Count;
            foreach (var record in records)
            {
                SealingArts.RemoveStatus(record.caster, SealingRules.SoulStatus);
                SealingArts.RemoveStatus(record.victim, SealingRules.SoulStatus);
            }
            records.Clear(); return count;
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref records, "reaperSoulSeals", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) records ??= new List<ReaperSealRecord>();
        }
    }

    [HarmonyPatch]
    internal static class ReaperResurrectionGuard
    {
        // Enumerate explicit signatures: TryResurrect has multiple overloads.
        private static IEnumerable<MethodBase> TargetMethods() => typeof(ResurrectionUtility)
            .GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.Name.StartsWith("TryResurrect", StringComparison.Ordinal) && m.ReturnType == typeof(bool)
                && m.GetParameters().Length > 0 && m.GetParameters()[0].ParameterType == typeof(Pawn));
        private static bool Prefix(Pawn __0, ref bool __result)
        {
            if (!SealingArts.Has(__0, SealingRules.SoulStatus)) return true;
            __result = false; return false;
        }
    }
}
