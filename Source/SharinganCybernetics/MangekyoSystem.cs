using NinjutsuSystem;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using UnityEngine;
using Verse.Sound;

namespace SharinganCybernetics
{
    internal static class KamuiContentsLifetime
    {
        internal static List<Thing> Take(ref List<Thing> contents)
        {
            List<Thing> transfer = contents ?? new List<Thing>();
            contents = new List<Thing>();
            transfer.RemoveAll(thing => thing == null || thing.Destroyed);
            return transfer;
        }

        internal static void Move(List<Thing> source, List<Thing> destination)
        {
            if (source == null) return;
            foreach (Thing thing in source.ToList())
            {
                if (thing != null && !thing.Destroyed && !destination.Contains(thing)) destination.Add(thing);
                source.Remove(thing);
            }
        }

        internal static void Release(Pawn holder, List<Thing> contents, Map map, IntVec3 cell)
        {
            if (contents == null) return;
            foreach (Thing thing in contents.Distinct().ToList())
            {
                if (thing == null || thing.Destroyed || thing.Spawned) { contents.RemoveAll(t => t == thing); continue; }
                bool preserved = false;
                try
                {
                    if (map != null && cell.InBounds(map))
                    {
                        GenSpawn.Spawn(thing, CellFinder.RandomClosewalkCellNear(cell, map, 4), map);
                        preserved = true;
                    }
                }
                catch (Exception error)
                {
                    Log.Warning(NinjutsuSystem.NinjaLocalization.T("NAR_BCA383B8D67B") + error.Message);
                }
                if (!preserved)
                {
                    if (thing is Pawn pawn && Find.WorldPawns != null)
                    {
                        Find.WorldPawns.PassToWorld(pawn, RimWorld.Planet.PawnDiscardDecideMode.KeepForever);
                        preserved = true;
                    }
                    else if (holder?.inventory?.innerContainer != null)
                        preserved = holder.inventory.innerContainer.TryAdd(thing, false);
                }
                if (!preserved) throw new InvalidOperationException(NinjutsuSystem.NinjaLocalization.T("NAR_A839D36C7CA2") + thing);
                contents.RemoveAll(t => t == thing);
            }
        }
    }

    public class CompProperties_MangekyoDonor : CompProperties
    {
        public CompProperties_MangekyoDonor()
        {
            compClass = typeof(CompMangekyoDonor);
        }
    }

    public class CompMangekyoDonor : ThingComp
    {
        private Pawn donor;
        private int technique = -1;
        private string sourcePartLabel;
        private bool bonusIzanagi;

        public Pawn Donor => donor;
        public MangekyoTechnique Technique => (MangekyoTechnique)technique;
        public string SourcePartLabel => sourcePartLabel;
        internal virtual bool HasIzanagi => bonusIzanagi || Technique == MangekyoTechnique.Izanagi;
        protected virtual string TechniqueSummary => MangekyoTechniqueUtility.Label(Technique) +
            (HasIzanagi && Technique != MangekyoTechnique.Izanagi ? "、" +
                MangekyoTechniqueUtility.Label(MangekyoTechnique.Izanagi) : "");

        public override string CompInspectStringExtra()
        {
            if (donor == null || technique < 0)
            {
                return NinjutsuSystem.NinjaLocalization.T("NAR_155D8A687D07");
            }
            return NinjutsuSystem.NinjaLocalization.T("NAR_0F97A20CE42F", donor.LabelShort, sourcePartLabel ?? NinjutsuSystem.NinjaLocalization.T("NAR_D960D0B575D2"), TechniqueSummary);
        }

        public void SetDonor(
            Pawn pawn,
            MangekyoTechnique value,
            string partLabel,
            bool inheritedIzanagi = false)
        {
            donor = pawn;
            technique = (int)value;
            sourcePartLabel = partLabel;
            bonusIzanagi = inheritedIzanagi;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref donor, "mangekyoDonor");
            Scribe_Values.Look(ref technique, "donorMangekyoTechnique", -1);
            Scribe_Values.Look(ref sourcePartLabel, "donorEyePartLabel");
            Scribe_Values.Look(ref bonusIzanagi, "donorBonusIzanagi", false);
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
    internal static class PawnTakeDamageKamuiPatch
    {
        private static bool Prefix(
            Thing __instance,
            ref DamageInfo dinfo,
            ref DamageWorker.DamageResult __result)
        {
            Pawn pawn = __instance as Pawn;
            if (pawn == null)
            {
                return true;
            }
            HediffDef intangible =
                DefDatabase<HediffDef>.GetNamedSilentFail("SC_KamuiIntangible");
            if (intangible != null &&
                pawn.health?.hediffSet?.HasHediff(intangible) == true)
            {
                __result = new DamageWorker.DamageResult();
                return false;
            }
            Pawn attacker = dinfo.Instigator as Pawn;
            if (attacker != null && attacker.HostileTo(pawn) &&
                attacker.Map == pawn.Map &&
                RinneganUtility.HasShinraGuard(pawn))
            {
                bool blocked = RinneganUtility.AutoProtectionActive(pawn) ||
                               RinneganUtility.TryAutoShinra(pawn, true);
                if (blocked)
                {
                    __result = new DamageWorker.DamageResult();
                    return false;
                }
            }
            float cloakAbsorbed=NinjutsuSystem.BeastCloakShield.Absorb(pawn,ref dinfo);
            if(cloakAbsorbed>0&&dinfo.Amount<=.0001f)
            {
                __result=new DamageWorker.DamageResult();
                return false;
            }
            HediffComp_SusanooShield shield = pawn.health?.hediffSet?.hediffs
                .Select(hediff => hediff.TryGetComp<HediffComp_SusanooShield>())
                .FirstOrDefault(comp => comp != null);
            if (shield?.Protecting == true && dinfo.Def.harmsHealth && dinfo.Amount>0 &&
                (dinfo.Instigator != null || dinfo.Def.ExternalViolenceFor(pawn) || dinfo.Def == DamageDefOf.Burn || dinfo.Def == DamageDefOf.Flame))
            {
                shield.Absorb(dinfo.Amount);
                __result = new DamageWorker.DamageResult();
                return false;
            }
            return true;
        }
    }

    public enum MangekyoTechnique
    {
        Kotoamatsukami,
        Tsukuyomi,
        Kamui,
        Amaterasu,
        Izanagi
    }

    public class HediffCompProperties_MangekyoTechnique : HediffCompProperties
    {
        public HediffCompProperties_MangekyoTechnique()
        {
            compClass = typeof(HediffComp_MangekyoTechnique);
        }
    }

    public class HediffComp_MangekyoTechnique : HediffComp
    {
        [ThreadStatic]
        internal static bool SuppressAutomaticAwakening;

        private int technique = -1;
        private int secondaryTechnique = -1;
        private bool bonusIzanagi;
        private bool implantedWithoutDonor;
        private int strain;
        private double researchStrainRemainder156;
        private int cooldownUntilTick;
        private Pawn originPawn;
        private string originPartLabel;
        private int eternalAwakenTick = -1;
        private List<Thing> kamuiContents = new List<Thing>();

        public MangekyoTechnique Technique => (MangekyoTechnique)technique;
        public bool HasTechnique(MangekyoTechnique value) =>
            technique == (int)value || secondaryTechnique == (int)value ||
            (value == MangekyoTechnique.Izanagi && bonusIzanagi);

        internal void GrantIzanagi() => bonusIzanagi = true;
        internal bool IsOwnAwakenedEye(Pawn pawn) =>
            technique >= 0 && originPawn == pawn && !implantedWithoutDonor;

        internal void InitializeImplantedTechnique()
        {
            implantedWithoutDonor = true;
            InitializeTechnique(true);
        }
        public int Strain => strain;
        public static int StrainLimit => Mathf.Clamp(SharinganModEntry.Settings?.mangekyoStrainLimit ?? 40, 10, 100);
        public bool IsReady => CooldownRemaining == 0;
        internal int CooldownRemaining => Math.Max(0, cooldownUntilTick - GenTicks.TicksGame);
        internal void SetCooldownRemaining(int ticks) => cooldownUntilTick = GenTicks.TicksGame + ticks;
        public bool HasKamuiContents => (kamuiContents != null && kamuiContents.Count > 0) || KamuiDimensionUtility.Registry?.HasContents == true;
        internal List<Thing> TakeKamuiContents() => KamuiContentsLifetime.Take(ref kamuiContents);
        public Pawn OriginPawn => originPawn;
        internal string OriginPartLabel => originPartLabel ?? parent.Part?.Label;
        internal void RebindEdoIdentity(Pawn dead,Pawn reanimated)
        { if(originPawn==null||originPawn==dead)originPawn=reanimated; }
        // Keep the legacy serialized key/API: the Susanoo clock starts at ordinary
        // Mangekyo awakening too. Recover old saves from the existing eye's age.
        public int EternalAwakenTick
        {
            get
            {
                if (eternalAwakenTick < 0)
                    eternalAwakenTick = Math.Max(0, GenTicks.TicksGame - Math.Max(0, parent.ageTicks));
                return eternalAwakenTick;
            }
        }
        internal void InheritGrowthClock(int awakened)
        {
            if (awakened >= 0) eternalAwakenTick = Math.Min(EternalAwakenTick, awakened);
        }
        public void RestoreHarvested(int secondary, int previousStrain, int awakened)
        {
            secondaryTechnique = secondary;
            strain = previousStrain;
            eternalAwakenTick = awakened;
            SharinganAbilityUtility.Sync(parent.pawn);
        }
        public void CopyForWoodClone(HediffComp_MangekyoTechnique source)
        {
            if (source == null) return;
            technique = source.technique;
            secondaryTechnique = source.secondaryTechnique;
            strain = source.strain;
            cooldownUntilTick = source.cooldownUntilTick;
            originPawn = source.originPawn ?? source.parent.pawn;
            originPartLabel = source.originPartLabel;
            eternalAwakenTick = source.EternalAwakenTick;
            // 神威异空间内的实物不可共享或复制。
            kamuiContents = new List<Thing>();
        }
        public override string CompTipStringExtra
        {
            get
            {
                string arts = string.Join("、", Enum.GetValues(typeof(MangekyoTechnique)).Cast<MangekyoTechnique>()
                    .Where(HasTechnique).Select(MangekyoTechniqueUtility.Label));
                string text = NinjutsuSystem.NinjaLocalization.T("NAR_13A1FEDC1A11", (string.IsNullOrEmpty(arts) ? NinjutsuSystem.NinjaLocalization.T("NAR_7040FDFA8E5F") : arts), originPawn?.LabelShort ?? parent.pawn.LabelShort);
                if (parent.def.defName == "SC_MangekyoHediff") text += "\n" + NinjutsuSystem.NinjaLocalization.T("SC_MangekyoStrain189", strain, StrainLimit);
                if (HasTechnique(MangekyoTechnique.Izanagi)) text += "\n" + GameComponent_IzanagiAwakening.PassiveTip;
                text += "\n" + SusanooGrowthUtility.Progress(parent.pawn);
                return text;
            }
        }

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            if (!SuppressAutomaticAwakening)
            {
                InitializeTechnique(true);
            }
            _ = EternalAwakenTick;
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (parent.def.defName == "SC_MangekyoHediff" && parent.pawn.IsHashIntervalTick(250)) UpdateStrainHediff();
            if (kamuiContents.Count > 0 && parent.pawn.IsHashIntervalTick(120)) KamuiDimensionUtility.Registry?.Migrate(parent.pawn, kamuiContents);
            _ = EternalAwakenTick;
            if (technique < 0)
            {
                InitializeTechnique(false);
            }
            if (originPawn == null)
            {
                originPawn = parent.pawn;
                originPartLabel = parent.Part?.Label;
            }
        }

        private void InitializeTechnique(bool showMessage)
        {
            HediffComp_MangekyoTechnique other = parent.pawn.health.hediffSet.hediffs
                .Where(hediff => hediff != parent)
                .Select(hediff => hediff.TryGetComp<HediffComp_MangekyoTechnique>())
                .FirstOrDefault(comp => comp != null && comp.technique >= 0);

            var choices = Enum.GetValues(typeof(MangekyoTechnique)).Cast<MangekyoTechnique>()
                .Where(t => t != MangekyoTechnique.Izanagi &&
                    (parent.pawn.Faction == null || parent.pawn.Faction.IsPlayer ||
                     t == MangekyoTechnique.Amaterasu || t == MangekyoTechnique.Tsukuyomi)).ToList();
            technique = other != null && choices.Contains(other.Technique)
                ? other.technique : (int)choices.RandomElement();
            originPawn ??= parent.pawn;
            originPartLabel ??= parent.Part?.Label;
            SharinganAbilityUtility.Sync(parent.pawn);

            if (showMessage && parent.pawn.Faction == Faction.OfPlayer && other == null)
            {
                Messages.Message(
                    NinjutsuSystem.NinjaLocalization.T("NAR_66AE43DE52CD", parent.pawn.LabelShort, MangekyoTechniqueUtility.Label(Technique)),
                    parent.pawn,
                    MessageTypeDefOf.PositiveEvent,
                    false);
            }
        }

        public override void CompPostPostRemoved()
        {
            KamuiContentsLifetime.Release(parent.pawn, TakeKamuiContents(),
                parent.pawn.MapHeld, parent.pawn.PositionHeld);
            base.CompPostPostRemoved();
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Thing legacyStoredThing = null;
            Scribe_Values.Look(ref technique, "mangekyoTechnique", -1);
            Scribe_Values.Look(ref secondaryTechnique, "secondaryMangekyoTechnique", -1);
            Scribe_Values.Look(ref bonusIzanagi, "mangekyoBonusIzanagi", false);
            Scribe_Values.Look(ref implantedWithoutDonor, "mangekyoImplantedWithoutDonor", false);
            Scribe_Values.Look(ref strain, "mangekyoStrain", 0);
            Scribe_Values.Look(ref researchStrainRemainder156,"researchStrainRemainder156");
            Scribe_Values.Look(ref cooldownUntilTick, "mangekyoCooldownUntilTick", 0);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && HasTechnique(MangekyoTechnique.Kotoamatsukami))
                cooldownUntilTick = Math.Min(cooldownUntilTick, GenTicks.TicksGame + CompAbilityEffect_Kotoamatsukami.RecoveryTicks);
            Scribe_References.Look(ref originPawn, "mangekyoOriginPawn");
            Scribe_Values.Look(ref originPartLabel, "mangekyoOriginPartLabel");
            Scribe_Values.Look(ref eternalAwakenTick, "eternalAwakenTick", -1);
            Scribe_Collections.Look(ref kamuiContents, "kamuiContents", LookMode.Deep);
            Scribe_Deep.Look(ref legacyStoredThing, "kamuiStoredThing");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                kamuiContents ??= new List<Thing>();
                kamuiContents.RemoveAll(thing => thing == null);
                if (legacyStoredThing != null)
                {
                    kamuiContents.Add(legacyStoredThing);
                }
            }
        }

        public void AddStrain(int amount)
        {
            if (parent.def.defName == "SC_EternalMangekyoHediff")
            {
                return;
            }
            double scaledStrain=Math.Max(0,amount)*NinjaResearch156.OcularStrain(parent.pawn)*NinjutsuSystem.NinjaBloodlines.OcularStrainFactor(parent.pawn)+researchStrainRemainder156;
            int wholeStrain=(int)Math.Floor(scaledStrain+0.00000001d);researchStrainRemainder156=scaledStrain-wholeStrain;
            strain += wholeStrain;
            if (strain >= StrainLimit)
            {
                BlindEye();
            }
            else
            {
                UpdateStrainHediff();
            }
        }

        public void StartCooldown(int ticks)
        {
            cooldownUntilTick = Find.TickManager.TicksGame + ticks;
        }

        public void SetInheritedTechniques(
            MangekyoTechnique primary,
            MangekyoTechnique? secondary,
            bool inheritedIzanagi = false)
        {
            bonusIzanagi = inheritedIzanagi;
            technique = primary == MangekyoTechnique.Izanagi
                ? -1
                : (int)primary;
            secondaryTechnique = secondary.HasValue &&
                                 secondary.Value != MangekyoTechnique.Izanagi &&
                                 secondary.Value != primary
                ? (int)secondary.Value
                : -1;
            if (technique < 0 && secondaryTechnique >= 0)
            {
                technique = secondaryTechnique;
                secondaryTechnique = -1;
            }
            _ = EternalAwakenTick;
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public void SetInstalledOrigin(
            Pawn origin,
            string partLabel,
            MangekyoTechnique inheritedTechnique,
            bool inheritedIzanagi = false)
        {
            bonusIzanagi = inheritedIzanagi;
            originPawn = origin ?? parent.pawn;
            originPartLabel = partLabel ?? parent.Part?.Label;
            technique = (int)inheritedTechnique;
            secondaryTechnique = -1;
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public bool TryStoreInKamui(Thing thing)
        {
            bool result = KamuiDimensionUtility.Registry?.Absorb(parent.pawn, thing) == true;
            if (result) SharinganAbilityUtility.Sync(parent.pawn);
            return result;
        }

        public bool TryReleaseFromKamui(IntVec3 cell, Map map)
        {
            KamuiDimensionUtility.Registry?.Migrate(parent.pawn, kamuiContents);
            bool result = KamuiDimensionUtility.Registry?.Release(parent.pawn, map, cell) == true;
            if (result) SharinganAbilityUtility.Sync(parent.pawn);
            return result;
        }

        public void ConsumeEye()
        {
            BlindEye();
        }

        private void BlindEye()
        {
            Pawn pawn = parent.pawn;
            BodyPartRecord part = parent.Part;
            HediffDef strainDef =
                DefDatabase<HediffDef>.GetNamedSilentFail("SC_MangekyoEyestrain");
            Hediff strainHediff = strainDef == null
                ? null
                : pawn.health.hediffSet.hediffs.FirstOrDefault(
                    hediff => hediff.def == strainDef && hediff.Part == part);
            if (strainHediff != null)
            {
                pawn.health.RemoveHediff(strainHediff);
            }
            // 透支失明是燃尽而非摘除：抑制 spawnThingOnRemoved，
            // 否则每次失明/伊邪那岐都会掉出一颗完好的万花筒，造成义眼复制漏洞。
            ThingDef blindSpawn = parent.def.spawnThingOnRemoved;
            parent.def.spawnThingOnRemoved = null;
            try { pawn.health.RemoveHediff(parent); }
            finally { parent.def.spawnThingOnRemoved = blindSpawn; }
            HediffDef blindDef = DefDatabase<HediffDef>.GetNamed("SC_BlindMangekyoHediff");
            pawn.health.AddHediff(blindDef, part);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            Messages.Message(
                NinjutsuSystem.NinjaLocalization.T("NAR_87FA2D0204E7", pawn.LabelShort),
                pawn,
                MessageTypeDefOf.NegativeEvent,
                false);
            SharinganAbilityUtility.Sync(pawn);
        }

        private void UpdateStrainHediff()
        {
            float ratio = strain / (float)StrainLimit;
            HediffDef strainDef =
                DefDatabase<HediffDef>.GetNamed("SC_MangekyoEyestrain");
            Hediff strainHediff = parent.pawn.health.hediffSet.hediffs
                .FirstOrDefault(hediff =>
                    hediff.def == strainDef && hediff.Part == parent.Part);
            if (ratio < .3f)
            {
                if (strainHediff != null) parent.pawn.health.RemoveHediff(strainHediff);
                return;
            }
            if (strainHediff == null)
            {
                strainHediff = HediffMaker.MakeHediff(
                    strainDef, parent.pawn, parent.Part);
                parent.pawn.health.AddHediff(strainHediff, parent.Part);
            }
            strainHediff.Severity = ratio >= .9f ? 3f : ratio >= .6f ? 2f : 1f;
        }
    }

    internal static class MangekyoTechniqueUtility
    {
        internal static IEnumerable<HediffComp_MangekyoTechnique> TechniqueComps(Pawn pawn)
        {
            return pawn?.health?.hediffSet?.hediffs
                .Select(hediff => hediff.TryGetComp<HediffComp_MangekyoTechnique>())
                .Where(comp => comp != null)
                ?? Enumerable.Empty<HediffComp_MangekyoTechnique>();
        }
        internal static IEnumerable<string> AbilityNames(MangekyoTechnique technique)
        {
            switch (technique)
            {
                case MangekyoTechnique.Kotoamatsukami:
                    yield return "SC_Kotoamatsukami";
                    break;
                case MangekyoTechnique.Tsukuyomi:
                    yield return "SC_Tsukuyomi";
                    break;
                case MangekyoTechnique.Kamui:
                    yield return "SC_KamuiIntangibility";
                    yield return "SC_KamuiWarp";
                    yield return "SC_KamuiTransport";
                    yield return "SC_KamuiPortal";
                    break;
                case MangekyoTechnique.Amaterasu:
                    yield return "SC_Amaterasu";
                    break;
                case MangekyoTechnique.Izanagi:
                    break;
            }
        }

        internal static string Label(MangekyoTechnique technique)
        {
            switch (technique)
            {
                case MangekyoTechnique.Kotoamatsukami: return NinjutsuSystem.NinjaLocalization.T("NAR_D531DD366B41");
                case MangekyoTechnique.Tsukuyomi: return NinjutsuSystem.NinjaLocalization.T("NAR_6CEE977C6495");
                case MangekyoTechnique.Kamui: return NinjutsuSystem.NinjaLocalization.T("NAR_61F195AB215E");
                case MangekyoTechnique.Amaterasu: return NinjutsuSystem.NinjaLocalization.T("NAR_22A0F31381D8");
                case MangekyoTechnique.Izanagi: return NinjutsuSystem.NinjaLocalization.T("NAR_C12DC6CEB86A");
                default: return technique.ToString();
            }
        }

        internal static HediffComp_MangekyoTechnique SelectEye(Pawn pawn, bool requireReady)
        {
            return TechniqueComps(pawn)
                .Where(comp => !requireReady || comp.IsReady)
                .OrderBy(comp => comp.Strain)
                .FirstOrDefault();
        }

        /// <summary>
        /// 查找继承了指定瞳术的轮回眼。轮回眼没有 HediffComp_MangekyoTechnique，
        /// 万花筒瞳术效果需要以此作为无万花筒眼睛时的回退通道。
        /// </summary>
        internal static HediffComp_Rinnegan SelectRinneganEye(Pawn pawn, MangekyoTechnique technique)
        {
            return pawn?.health?.hediffSet?.hediffs
                .Where(hediff => hediff.def.defName == "SC_RinneganHediff" &&
                    hediff.Part != null && !pawn.health.hediffSet.PartIsMissing(hediff.Part))
                .Select(hediff => hediff.TryGetComp<HediffComp_Rinnegan>())
                .FirstOrDefault(comp => comp != null && comp.HasTechnique(technique));
        }

        internal static bool TryTriggerPassiveIzanagi(Pawn pawn)
        {
            if (pawn?.Dead != true || NinjutsuSystem.CloneCreationRules.IsTemporaryClone(pawn)) return false;
            HediffComp_MangekyoTechnique eye = TechniqueComps(pawn)
                .FirstOrDefault(comp => comp.HasTechnique(MangekyoTechnique.Izanagi) &&
                    GameComponent_IzanagiAwakening.HasUsableEyePart(comp.parent));
            var tripleEye = pawn.health.hediffSet.hediffs.FirstOrDefault(GameComponent_IzanagiAwakening.HasTripleIzanagi);
            var rinneganEye = SelectRinneganEye(pawn, MangekyoTechnique.Izanagi);
            if (eye == null && tripleEye == null && rinneganEye == null)
            {
                return false;
            }
            int chance = GameComponent_IzanagiAwakening.ActivationPercent;
            if (!GameComponent_IzanagiAwakening.RollPercent(chance))
            {
                if (chance > 0 && pawn.Faction == Faction.OfPlayer)
                    Messages.Message("NS_IzanagiActivationRollFailed".Translate(pawn.LabelShort, chance),
                        pawn, MessageTypeDefOf.NeutralEvent, false);
                return false;
            }

            bool resurrected = ResurrectionUtility.TryResurrect(
                pawn,
                new ResurrectionParams
                {
                    restoreMissingParts = true,
                    removeDiedThoughts = true
                });
            if (!resurrected)
            {
                if (pawn.Faction == Faction.OfPlayer)
                    Messages.Message("NS_IzanagiResurrectionUnavailable".Translate(pawn.LabelShort),
                        pawn, MessageTypeDefOf.NeutralEvent, false);
                return false;
            }
            foreach (Hediff_Injury injury in pawn.health.hediffSet.hediffs
                .OfType<Hediff_Injury>().ToList())
            {
                pawn.health.RemoveHediff(injury);
            }
            if (!IzanagiReserveEyes.TryConsume(pawn))
            {
                if (tripleEye != null)
                {
                    var part = tripleEye.Part;
                    SharinganEvolution.RemoveWithoutDropping(tripleEye);
                    pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_BlindTripleTomoeHediff"), part);
                    SharinganAbilityUtility.Sync(pawn);
                    pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                }
                else if (eye != null) eye.ConsumeEye();
                else rinneganEye.ConsumeIzanagiEye();
            }
            Messages.Message(
                NinjutsuSystem.NinjaLocalization.T("NAR_6BD60C2C6285", pawn.LabelShort),
                pawn,
                MessageTypeDefOf.PositiveEvent,
                false);
            return true;
        }
    }

    public class CompProperties_Kotoamatsukami : CompProperties_AbilityEffect
    {
        public CompProperties_Kotoamatsukami()
        {
            compClass = typeof(CompAbilityEffect_Kotoamatsukami);
        }
    }

    public class CompAbilityEffect_Kotoamatsukami : CompAbilityEffect
    {
        internal const int RecoveryTicks = 10 * 60000;

        private IEnumerable<HediffComp> Eyes() => parent.pawn.health.hediffSet.hediffs
            .Where(h => h.Part != null && !parent.pawn.health.hediffSet.PartIsMissing(h.Part))
            .Select(h => (HediffComp)h.TryGetComp<HediffComp_MangekyoTechnique>() ?? h.TryGetComp<HediffComp_Rinnegan>())
            .Where(eye => eye is HediffComp_MangekyoTechnique mangekyo
                ? mangekyo.HasTechnique(MangekyoTechnique.Kotoamatsukami)
                : eye is HediffComp_Rinnegan rinnegan && rinnegan.HasTechnique(MangekyoTechnique.Kotoamatsukami))
            .GroupBy(eye => eye.parent.Part)
            .Select(group => group.OrderByDescending(Remaining).First());

        private static int Remaining(HediffComp eye) => eye is HediffComp_MangekyoTechnique mangekyo
            ? mangekyo.CooldownRemaining : ((HediffComp_Rinnegan)eye).KotoCooldownRemaining;

        private HediffComp ReadyEye() => Eyes().Where(eye => Remaining(eye) == 0)
            .OrderBy(eye => (eye as HediffComp_MangekyoTechnique)?.Strain ?? 0).FirstOrDefault();

        internal void MigrateLegacyCooldown()
        {
            if (!parent.OnCooldown) return;
            int remaining = Math.Min(parent.CooldownTicksRemaining, RecoveryTicks);
            var eye = Eyes().OfType<HediffComp_Rinnegan>().OrderBy(e => e.KotoCooldownRemaining).FirstOrDefault();
            if (eye != null && eye.KotoCooldownRemaining < remaining) eye.SetKotoCooldown(remaining);
            parent.ResetCooldown();
        }

        public override bool GizmoDisabled(out string reason)
        {
            MigrateLegacyCooldown();
            var cooldowns = Eyes().Select(Remaining).ToArray();
            reason = cooldowns.Length == 0 ? NinjaLocalization.T("SC_KotoNeedsEye")
                : cooldowns.Any(t => t == 0) ? null
                : NinjaLocalization.T("SC_KotoRecovery", cooldowns.Min() / 60000f);
            return reason != null;
        }

        public override bool CanCast => !GizmoDisabled(out _);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn victim = target.Pawn;
            Pawn caster = parent.pawn;
            if (victim == null || victim.Dead || victim.Faction == Faction.OfPlayer ||
                !OcularControlRules.Allowed(caster, victim, true)) return;
            var ready = ReadyEye();
            if (ready == null) return;
            if(TailedBeasts.IsUnique(victim)&&!TailedBeastGameplay.CanControl(caster,victim,out _))return;
            OcularHostility.Apply(this,target,dest);
            if (ready is HediffComp_MangekyoTechnique eye)
            {
                eye.StartCooldown(RecoveryTicks);
                eye.AddStrain(3);
            }
            else
            {
                ((HediffComp_Rinnegan)ready).SetKotoCooldown(RecoveryTicks);
            }
            if (NinjutsuSystem.TailedBeasts.IsUnique(victim))
            { if(NinjutsuSystem.TailedBeastGameplay.TryControl(caster,victim))OcularControlRules.Mark(victim); return; }
            victim.mindState?.mentalStateHandler?.Reset();
            victim.SetFaction(Faction.OfPlayer);
            OcularControlRules.Mark(victim);
            Messages.Message(
                NinjutsuSystem.NinjaLocalization.T("NAR_250527680A3B", victim.LabelShort),
                victim,
                MessageTypeDefOf.PositiveEvent,
                false);
        }
    }

    public class CompProperties_Tsukuyomi : CompProperties_AbilityEffect
    {
        public CompProperties_Tsukuyomi()
        {
            compClass = typeof(CompAbilityEffect_Tsukuyomi);
        }
    }

    public class CompAbilityEffect_Tsukuyomi : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if(!OcularControlRules.Allowed(parent.pawn,target.Pawn,true))return;
            if (NinjutsuSystem.TailedBeasts.IsUnique(target.Pawn))
            {
                if(!TailedBeastGameplay.CanControl(parent.pawn,target.Pawn,out _))return;
                OcularHostility.Apply(this,target,dest);
                if(NinjutsuSystem.TailedBeastGameplay.TryControl(parent.pawn,target.Pawn))OcularControlRules.Mark(target.Pawn); return;
            }
            Pawn victim = target.Pawn;
            Pawn caster = parent.pawn;
            HediffComp_MangekyoTechnique eye =
                MangekyoTechniqueUtility.SelectEye(caster, false);
            bool viaRinnegan = eye == null
                && MangekyoTechniqueUtility.SelectRinneganEye(caster, MangekyoTechnique.Tsukuyomi) != null;
            if (victim == null || victim.Dead || (eye == null && !viaRinnegan))
            {
                return;
            }
            if (NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, victim)) return;
            OcularHostility.Apply(this,target,dest);

            // 月读效果按目标心灵敏感度分级：越高越强，最强直接倒地，最低仅减速
            float sensitivity = Math.Max(0f,
                victim.GetStatValue(StatDefOf.PsychicSensitivity));

            MentalStateDef state = sensitivity >= .5f && sensitivity < 1.5f
                ? sensitivity >= 1f
                    ? Rand.Chance(.55f) ? DefDatabase<MentalStateDef>.GetNamedSilentFail("Catatonic") : MentalStateDefOf.Berserk
                    : DefDatabase<MentalStateDef>.GetNamedSilentFail("Wander_Psychotic")
                : null;
            TsukuyomiResult result = TsukuyomiRules.Resolve(sensitivity,
                () => state != null && (victim.mindState?.mentalStateHandler?.TryStartMentalState(
                    state, forced: true, forceWake: true, causedByPsycast: true) ?? false),
                (id, ticks) => ApplyTsukuyomiHediff(victim, id, ticks));
            if (result == TsukuyomiResult.None)
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("SC_TsukuyomiFailed", victim.LabelShort),
                    victim, MessageTypeDefOf.RejectInput, false);
                return;
            }
            OcularControlRules.Mark(victim);
            eye?.AddStrain(sensitivity >= 1f ? 1 : 2);
            string message = result == TsukuyomiResult.Down
                ? NinjutsuSystem.NinjaLocalization.T("NAR_7BFE380B832A", victim.LabelShort)
                : result == TsukuyomiResult.Slow
                    ? NinjutsuSystem.NinjaLocalization.T("NAR_19AC2DB0EB56", victim.LabelShort)
                    : NinjutsuSystem.NinjaLocalization.T(result == TsukuyomiResult.MentalBreak
                        ? "NAR_4711902CC52C" : "NAR_5173BBE2C06E", victim.LabelShort, state.LabelCap);
            Messages.Message(message, victim, MessageTypeDefOf.NegativeEvent, false);
        }

        private static bool ApplyTsukuyomiHediff(Pawn victim, string defName, int ticks)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
            if (def == null || victim?.health?.hediffSet == null) return false;
            Hediff hediff = victim.health.hediffSet.GetFirstHediffOfDef(def);
            if (hediff == null)
            {
                hediff = victim.health.AddHediff(def);
            }
            HediffComp_Disappears disappears = hediff.TryGetComp<HediffComp_Disappears>();
            if (disappears != null)
            {
                disappears.ticksToDisappear = ticks;
            }
            return hediff != null;
        }
    }

    public enum TsukuyomiResult { None, Down, MentalBreak, PsychoticWander, Slow }
    public static class TsukuyomiRules
    {
        public static TsukuyomiResult Resolve(float sensitivity, Func<bool> startMentalState,
            Func<string, int, bool> applyHediff)
        {
            if (applyHediff == null) return TsukuyomiResult.None;
            if (sensitivity >= 1.5f)
                return applyHediff("SC_TsukuyomiDown", 1200) ? TsukuyomiResult.Down : TsukuyomiResult.None;
            if (sensitivity >= .5f && startMentalState?.Invoke() == true)
                return sensitivity >= 1f ? TsukuyomiResult.MentalBreak : TsukuyomiResult.PsychoticWander;
            // A rejected mental state must not silently turn the cast into a no-op.
            return applyHediff("SC_TsukuyomiSlow", 900) ? TsukuyomiResult.Slow : TsukuyomiResult.None;
        }
    }

    public class CompProperties_KamuiIntangibility : CompProperties_AbilityEffect
    {
        public HediffDef hediffDef;
        public int durationTicks;

        public CompProperties_KamuiIntangibility()
        {
            compClass = typeof(CompAbilityEffect_KamuiIntangibility);
        }
    }

    public class CompAbilityEffect_KamuiIntangibility : CompAbilityEffect
    {
        private CompProperties_KamuiIntangibility KamuiProps =>
            (CompProperties_KamuiIntangibility)props;

        public override bool CanCast => KamuiEndGizmo.Active(parent.pawn) == null;
        public override bool GizmoDisabled(out string reason)
        {
            reason = CanCast ? null : NinjutsuSystem.NinjaLocalization.T("SC_KamuiAlreadyActive");
            return reason != null;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!CanCast) return;
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            HediffComp_MangekyoTechnique eye =
                MangekyoTechniqueUtility.SelectEye(caster, false);
            bool viaRinnegan = eye == null
                && MangekyoTechniqueUtility.SelectRinneganEye(caster, MangekyoTechnique.Kamui) != null;
            if (eye == null && !viaRinnegan)
            {
                return;
            }
            Hediff hediff = HediffMaker.MakeHediff(KamuiProps.hediffDef, caster);
            caster.health.AddHediff(hediff);
            HediffComp_Disappears disappears = hediff.TryGetComp<HediffComp_Disappears>();
            if (disappears != null)
            {
                disappears.ticksToDisappear = KamuiProps.durationTicks;
            }
            eye?.AddStrain(2);
            KamuiCastVisuals.Eye(caster);
        }
    }

    public class CompProperties_KamuiWarp : CompProperties_AbilityEffect
    {
        public CompProperties_KamuiWarp()
        {
            compClass = typeof(CompAbilityEffect_KamuiWarp);
        }
    }

    public class CompAbilityEffect_KamuiWarp : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            HediffComp_MangekyoTechnique eye =
                MangekyoTechniqueUtility.SelectEye(caster, false);
            bool viaRinnegan = eye == null
                && MangekyoTechniqueUtility.SelectRinneganEye(caster, MangekyoTechnique.Kamui) != null;
            Thing thing = target.Thing;
            if(eye == null && !viaRinnegan)return;
            if(thing==null) {
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_KamuiCastVisuals>(caster.Map)).Burst(target.Cell.ToVector3Shifted(),1f,true,true);
                eye?.AddStrain(2);return;
            }
            var attack = KamuiHostileAction.Capture(caster, thing);
            if(NinjutsuSystem.MokutonInteractions.Construct(thing)!=null)
            {
                KamuiCastVisuals.Warp(caster,thing);
                if(NinjutsuSystem.MokutonInteractions.Dispel(thing))attack.ReportIfUncharged();
                eye?.AddStrain(2);
                return;
            }
            if(thing is Building) {
                KamuiCastVisuals.Warp(caster,thing);
                NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(thing,new DamageInfo(DamageDefOf.Cut,90f,2f,-1f,caster));
                eye?.AddStrain(2);return;
            }

            if (thing is Pawn victim &&
                !NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, victim))
            {
                KamuiCastVisuals.Warp(caster,victim);
                NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(victim, new DamageInfo(
                    DamageDefOf.Cut, 90f, 2f, -1f, caster));
                attack.ReportIfUncharged();
                eye?.AddStrain(2);
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_6693A977BB01", victim.LabelShort),
                    victim, MessageTypeDefOf.NegativeEvent, false);
            }
        }
    }

    public class CompProperties_KamuiTransport : CompProperties_AbilityEffect
    {
        public CompProperties_KamuiTransport()
        {
            compClass = typeof(CompAbilityEffect_KamuiTransport);
        }
    }

    public class CompAbilityEffect_KamuiTransport : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            Pawn pawn = parent.pawn;
            if (!KamuiDimensionUtility.HasKamui(pawn)) { reason = NinjutsuSystem.NinjaLocalization.T("SC_KamuiRequiresEye"); return true; }
            if (KamuiDimensionUtility.IsDimension(pawn.Map) && KamuiDimensionUtility.Registry?.Destination(pawn, out _, out _) != true)
            { reason = NinjutsuSystem.NinjaLocalization.T("SC_KamuiNoReturn"); return true; }
            reason = null; return false;
        }
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn caster = parent.pawn;
            if (GizmoDisabled(out _) || !KamuiTransportPayment.CanPay(caster, throwMessages)) return false;
            if (target.Thing == caster) return base.Valid(target, throwMessages);
            if (!KamuiDimensionUtility.GroundCargo(target.Thing, caster.Map)) return false;
            return (!KamuiDimensionUtility.IsDimension(caster.Map) ||
                KamuiDimensionUtility.Registry?.CanSendOut(caster, target.Thing) == true) && base.Valid(target, throwMessages);
        }
        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest) =>
            Valid(target) && base.CanApplyOn(target, dest);
        public override string ExtraLabelMouseAttachment(LocalTargetInfo target) =>
            KamuiHostileAction.Capture(parent.pawn, target.Thing).HasOwner
                ? "SC_KamuiHostileTransport".Translate().ToString()
                : base.ExtraLabelMouseAttachment(target);
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            Thing thing = target.Thing;
            var eye = MangekyoTechniqueUtility.TechniqueComps(caster).FirstOrDefault(c => c.HasTechnique(MangekyoTechnique.Kamui));
            var rinneganEye = eye == null ? MangekyoTechniqueUtility.SelectRinneganEye(caster, MangekyoTechnique.Kamui) : null;
            if ((eye == null && rinneganEye == null) || thing == null || !KamuiTransportPayment.CanPay(caster)) return;
            bool outgoing = KamuiDimensionUtility.IsDimension(caster.Map);
            var attack = KamuiHostileAction.Capture(caster, thing);
            bool moved = thing == caster ? KamuiDimensionUtility.Registry?.Travel(caster) == true :
                KamuiDimensionUtility.GroundCargo(thing, caster.Map) && KamuiDimensionUtility.Registry?.TransferTarget(caster, thing) == true;
            if (!moved)
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T(outgoing ? "SC_KamuiSendOutsideFailed" : "SC_KamuiTransferFailed"), MessageTypeDefOf.RejectInput, false);
                return;
            }
            attack.ReportIfUncharged();
            KamuiTransportPayment.Commit(caster);
            base.Apply(target, dest);
            SharinganAbilityUtility.Sync(caster);
            if (thing != caster) KamuiCastVisuals.Eye(caster);
            eye?.AddStrain(1);
            if (thing != caster)
                Messages.Message(NinjutsuSystem.NinjaLocalization.T(outgoing ? "SC_KamuiSentOutside" : "NAR_057265C630DB", thing.LabelCap), caster, MessageTypeDefOf.PositiveEvent, false);
        }
    }

    public class CompProperties_KamuiRelease : CompProperties_AbilityEffect
    {
        public CompProperties_KamuiRelease()
        {
            compClass = typeof(CompAbilityEffect_KamuiRelease);
        }
    }

    public class CompAbilityEffect_KamuiRelease : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)
        {
            bool blocked = KamuiDimensionUtility.IsDimension(parent.pawn.Map);
            reason = blocked ? NinjutsuSystem.NinjaLocalization.T("SC_KamuiCannotAbsorbHere") : null;
            return blocked;
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            HediffComp_MangekyoTechnique eye = MangekyoTechniqueUtility
                .TechniqueComps(caster)
                .FirstOrDefault(comp => comp.HasKamuiContents);
            if (eye != null)
            {
                if (eye.TryReleaseFromKamui(target.Cell, caster.Map)) KamuiCastVisuals.Eye(caster);
                return;
            }
            // 轮回眼的神威异空间
            HediffComp_Rinnegan rinneganEye = caster.health.hediffSet.hediffs
                .Where(h => h.def.defName == "SC_RinneganHediff")
                .Select(h => h.TryGetComp<HediffComp_Rinnegan>())
                .FirstOrDefault(comp => comp != null && comp.HasKamuiContents);
            if (rinneganEye != null)
            {
                if (rinneganEye.TryReleaseFromKamui(target.Cell, caster.Map)) KamuiCastVisuals.Eye(caster);
            }
        }
    }

    public class MapComponent_Amaterasu : MapComponent
    {
        private List<Thing> targets = new List<Thing>();
        private Dictionary<Thing, Pawn> casters = new Dictionary<Thing, Pawn>();
        private List<Thing> casterKeys;
        private List<Pawn> casterValues;

        public MapComponent_Amaterasu(Map map) : base(map)
        {
        }

        public override void MapComponentDraw()
        {
            foreach (Thing target in targets) AmaterasuVisuals.Draw(target, map);
        }

        public void AddTarget(Thing thing) => AddTarget(thing, null);

        public void AddTarget(Thing thing, Pawn caster)
        {
            if (NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, thing)) return;
            if (thing != null && !targets.Contains(thing))
            {
                targets.Add(thing);
            }
            if (thing != null && caster != null) casters[thing] = caster;
        }

        internal bool IsBurning(Thing target) => target != null &&
            (targets.Contains(target) || target is Corpse corpse && targets.Contains(corpse.InnerPawn));

        internal bool Extinguish(Thing target)
        {
            if (target == null) return false;

            bool removed = targets.Remove(target);
            casters.Remove(target);
            // A freshly dead pawn may still own the flame until the next map tick.
            if (target is Corpse corpse && corpse.InnerPawn != null)
            {
                removed |= targets.Remove(corpse.InnerPawn);
                casters.Remove(corpse.InnerPawn);
            }
            return removed;
        }

        internal void ExtinguishIn(ElementalRepulsion wave)
        {
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                Thing entry = targets[i];
                // The next damage tick may not yet have transferred a dead pawn's flame.
                Thing target = entry is Pawn pawn && pawn.Dead ? pawn.Corpse : entry;
                if (target?.Spawned != true || target.Map != map || !wave.Reaches(target.Position)) continue;
                targets.RemoveAt(i);
                casters.Remove(entry);
            }
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            int ticks = Find.TickManager.TicksGame;
            if (ticks % 10 != 0)
            {
                return;
            }

            for (int index = targets.Count - 1; index >= 0; index--)
            {
                Thing target = targets[index];
                Pawn caster = null;
                if (target != null) casters.TryGetValue(target, out caster);
                if (target is Pawn deadPawn && deadPawn.Dead && deadPawn.Corpse != null)
                {
                    target = deadPawn.Corpse;
                    targets[index] = target;
                    casters.Remove(deadPawn);
                    if (caster != null) casters[target] = caster;
                }
                if (target == null || target.Destroyed || !target.Spawned || target.Map != map)
                {
                    targets.RemoveAt(index);
                    if (target != null) casters.Remove(target);
                    continue;
                }
                if (NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, target))
                {
                    targets.RemoveAt(index);
                    casters.Remove(target);
                    continue;
                }
                AmaterasuVisuals.Burn(target, map, ticks % 20 == 0);
                if (ticks % 60 != 0) continue;
                float percentDamage = Math.Max(1f, target.MaxHitPoints * 0.04f);
                NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(target,
                    new DamageInfo(DamageDefOf.Burn, percentDamage, 1.5f, -1f, caster));
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref targets, "amaterasuTargets", LookMode.Reference);
            Scribe_Collections.Look(ref casters, "amaterasuCasters", LookMode.Reference, LookMode.Reference,
                ref casterKeys, ref casterValues);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                targets ??= new List<Thing>();
                targets.RemoveAll(thing => thing == null);
                casters ??= new Dictionary<Thing, Pawn>();
                foreach (Thing thing in casters.Keys.Where(thing => !targets.Contains(thing)).ToList())
                    casters.Remove(thing);
            }
        }
    }

    [HarmonyPatch(typeof(ResearchHealing156), nameof(ResearchHealing156.Heal))]
    internal static class AmaterasuMedicalCleanse
    {
        private static void Postfix(Pawn target)
        {
            if (target?.Spawned != true || target.Dead) return;
            NinjaMapComponents225.Get<MapComponent_Amaterasu>(target.Map)?.Extinguish(target);
        }
    }

    public class CompProperties_Amaterasu : CompProperties_AbilityEffect
    {
        public CompProperties_Amaterasu()
        {
            compClass = typeof(CompAbilityEffect_Amaterasu);
        }
    }

    public class CompAbilityEffect_Amaterasu : CompAbilityEffect
    {
        private static bool Burning(Thing target) => target?.Map != null &&
            NinjaMapComponents225.Get<MapComponent_Amaterasu>(target.Map)?.IsBurning(target) == true;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            (target.Thing != parent.pawn || Burning(target.Thing)) && base.Valid(target, throwMessages);

        public override bool AICanTargetNow(LocalTargetInfo target) =>
            !Burning(target.Thing) && base.AICanTargetNow(target);

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Thing victim = target.Thing;
            var eye = MangekyoTechniqueUtility.SelectEye(caster, false);
            if (victim == null)
            {
                if (caster?.Map == null || !target.Cell.InBounds(caster.Map)) return;
                var smoke = DefDatabase<FleckDef>.GetNamedSilentFail("SC_AmaterasuBlackSmoke");
                if (smoke != null) FleckMaker.Static(target.Cell.ToVector3Shifted(), caster.Map, smoke, 1.6f);
                eye?.AddStrain(2);
                return;
            }
            if (victim.Map == null) return;

            var blackFlames = NinjaMapComponents225.Get<MapComponent_Amaterasu>(victim.Map);
            if (blackFlames.Extinguish(victim))
            {
                eye?.AddStrain(2);
                Messages.Message("NS_AmaterasuExtinguished".Translate(victim.LabelCap),
                    victim, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            if (NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, victim)) return;

            blackFlames.AddTarget(victim, caster);
            AmaterasuVisuals.Burn(victim, victim.Map, true);
            if (!NinjutsuSystem.NinjutsuStageAudio.LegacyRelease(caster, "SC_Amaterasu"))
                DefDatabase<SoundDef>.GetNamedSilentFail("SC_SharinganActivate")
                    ?.PlayOneShot(new TargetInfo(caster.Position, caster.Map));
            eye?.AddStrain(2);
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_459DA418BC99", victim.LabelCap),
                victim, MessageTypeDefOf.NegativeEvent, false);
        }
    }

    public class HediffCompProperties_SusanooShield : HediffCompProperties
    {
        public float shieldHitPoints = 600f;

        public HediffCompProperties_SusanooShield()
        {
            compClass = typeof(HediffComp_SusanooShield);
        }
    }

    public class HediffComp_SusanooShield : HediffComp
    {
        private float hitPoints;
        internal bool Protecting=>hitPoints>0;
        private int shieldRevision=1;
        internal bool majestic;
        internal int majesticStart=-1;
        private int requestedStage=-1,previousForm=-1,phaseStart=-1,lastTick=-1;
        private int paletteTick=-1;
        private SusanooPalette palette;
        internal SusanooPalette VisualPalette(int now)
        {
            if(palette==null||paletteTick!=now)
            {
                palette=SusanooPalette.ForPawn(parent.pawn);
                paletteTick=now;
            }
            return palette;
        }
        internal int Form=>Math.Max(0,SusanooForms.Index(parent.def.defName));
        internal int PreviousForm=>previousForm;
        internal bool IsTransforming=>phaseStart>=0;
        internal float Maximum=>SusanooForms.Shields[Form]*(SharinganModEntry.Settings?.susanooShieldMultiplier??1f);
        internal float VisualProgress(int now)=>phaseStart<0?1f:Mathf.Clamp01((now-phaseStart)/(float)SusanooForms.Duration(Form));
        public override string CompLabelInBracketsExtra=>NinjutsuSystem.NinjaLocalization.T("NAR_E3BAD3052762",SusanooForms.Label(Form),Math.Max(0f,hitPoints),Maximum);
        public override string CompTipStringExtra=>SusanooGrowthUtility.Progress(parent.pawn)+"\n"+NinjutsuSystem.NinjaLocalization.T("SC_SusanooCombat",SusanooCleave.Ranges[Form],SusanooCleave.Amount(Form,0,false),SusanooCleave.Amount(Form,0,true),SusanooCleave.HalfAngles[Form]*2)+"\n"+NinjutsuSystem.NinjaLocalization.T(Form==5?"SC_SusanooWaveHelp":Form==4?"SC_SusanooBlastHelp":"SC_SusanooCleaveHelp")+(IsTransforming?"\n"+NinjutsuSystem.NinjaLocalization.T("SC_SusanooForming",SusanooForms.Label(Form),VisualProgress(Find.TickManager.TicksGame).ToStringPercent()):"");
        internal void AnimateTo(int target,bool fromNothing=false)
        {
            target=Mathf.Clamp(target,0,5);
            if(fromNothing){requestedStage=target;previousForm=-1;phaseStart=Find.TickManager.TicksGame;return;}
            // A repeated click cannot restart the timer or refill the same shield.
            if(Form==target)return;
            ChangeForm(target);
        }
        private void ChangeForm(int target)
        {
            Pawn p=parent.pawn;int old=Form;
            float damage=Math.Max(0,Maximum-hitPoints);
            // Select the actual destination immediately; only its own visual sequence runs.
            p.health.RemoveHediff(parent);
            var added=p.health.AddHediff(DefDatabase<HediffDef>.GetNamed(SusanooForms.Defs[target]));
            var c=added.TryGetComp<HediffComp_SusanooShield>();
            if(c==null)return;
            c.hitPoints=Mathf.Max(0,c.Maximum-damage);
            if(c.hitPoints<=0){c.Absorb(0);return;}
            c.requestedStage=target;c.previousForm=old;c.phaseStart=Find.TickManager.TicksGame;
        }
        internal void Advance(int now)
        {
            if(lastTick==now||!parent.pawn.health.hediffSet.hediffs.Contains(parent))return;lastTick=now;
            if(parent.pawn.Dead||parent.pawn.Downed){parent.pawn.health.RemoveHediff(parent);return;}
            if(!parent.pawn.Spawned)return;
            SusanooProtection177.ClearExternalEffects(parent.pawn);
            if(majestic)
            {
                if(Form!=5||!MajesticSusanoo.Eligible(parent.pawn)){majestic=false;majesticStart=-1;}
                else if(majesticStart>now)majesticStart=now;
            }
            if(phaseStart<0)return;
            if(phaseStart>now)phaseStart=now;
            if(now-phaseStart<SusanooForms.Duration(Form))return;
            if(requestedStage>=0&&Form!=requestedStage)ChangeForm(requestedStage);
            else{phaseStart=-1;previousForm=-1;}
        }
        public override void CompPostTick(ref float severityAdjustment)=>Advance(Find.TickManager.TicksGame);
#if RIMWORLD_1_7
        public override void CompPostTickInterval(ref float severityAdjustment,int delta)=>Advance(Find.TickManager.TicksGame);
#endif
        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            if(hitPoints<=0)hitPoints=Maximum;
            SusanooProtection177.ClearExternalEffects(parent.pawn);
            parent.pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }
        public override void CompPostPostRemoved(){parent.pawn.Drawer?.renderer?.SetAllGraphicsDirty();base.CompPostPostRemoved();}
        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref hitPoints,"susanooShieldHitPoints",0f);
            Scribe_Values.Look(ref shieldRevision,"susanooShieldRevision",0);
            Scribe_Values.Look(ref majestic,"majesticSusanoo");
            Scribe_Values.Look(ref majesticStart,"majesticSusanooStart",-1);
            Scribe_Values.Look(ref requestedStage,"susanooRequestedForm",-1);
            Scribe_Values.Look(ref previousForm,"susanooPreviousForm",-1);
            Scribe_Values.Look(ref phaseStart,"susanooPhaseStart",-1);
            if(Scribe.mode==LoadSaveMode.PostLoadInit)
            {
                requestedStage=Mathf.Clamp(requestedStage,-1,5);previousForm=Mathf.Clamp(previousForm,-1,5);
                // Old saves have no transition fields: retain their active shell.
                if(requestedStage<0)phaseStart=-1;
                if(shieldRevision<1){hitPoints*=2;shieldRevision=1;}
                if(Form!=5){majestic=false;majesticStart=-1;}
                hitPoints=Mathf.Clamp(hitPoints,0,Maximum);lastTick=-1;
            }
        }
        public override IEnumerable<Gizmo> CompGetGizmos()
        {
            Pawn pawn=parent.pawn;
            if(pawn?.Faction!=Faction.OfPlayer||!pawn.Spawned||pawn.Dead||pawn.Downed)yield break;
            if(Form==5&&NinjutsuSystem.JinchurikiHost.Record(pawn)!=null)yield return MajesticSusanoo.Command(pawn);
            yield return new Command_Action{
                defaultLabel=NinjutsuSystem.NinjaLocalization.T("SC_SusanooChoose"),
                defaultDesc=NinjutsuSystem.NinjaLocalization.T("SC_SusanooChooseDesc"),
                icon=ContentFinder<Texture2D>.Get("Things/Pawn/Susanoo/SusanooPerfect",false)??BaseContent.BadTex,
                action=()=>{
                    var list=new List<FloatMenuOption>();
                    int max=SusanooGrowthUtility.Stage(pawn);
                    for(int i=0;i<=max;i++){int selected=i;list.Add(new FloatMenuOption(SusanooForms.Label(i),()=>{
                        GameComponent_SusanooPreference230.Current.Select(pawn,selected);
                        var active=SusanooForms.Active(pawn);
                        active?.AnimateTo(selected);
                    }));}
                    list.Add(new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("SC_SusanooDismiss"),()=>{
                        var active=SusanooForms.Active(pawn);if(active!=null)pawn.health.RemoveHediff(active.parent);
                    }));
                    Find.WindowStack.Add(new FloatMenu(list));
                }};
        }
        public void Absorb(float amount)
        {
            hitPoints-=Math.Max(0f,amount);
            if(hitPoints<=0){
                Pawn p=parent.pawn;p.health.RemoveHediff(parent);
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_CE2D7D6C2BF9",p.LabelShort),p,MessageTypeDefOf.NegativeEvent,false);
            }
        }
    }

    public class CompProperties_Susanoo : CompProperties_AbilityEffect
    {
        public HediffDef hediffDef;

        public CompProperties_Susanoo()
        {
            compClass = typeof(CompAbilityEffect_Susanoo);
        }
    }

    public class CompAbilityEffect_Susanoo : CompAbilityEffect
    {
        private CompProperties_Susanoo SusanooProps =>
            (CompProperties_Susanoo)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Hediff existing = caster.health.hediffSet.hediffs.FirstOrDefault(h =>
                h.def.defName.StartsWith("SC_Susanoo") && h.def.defName.EndsWith("Active"));
            if (existing != null)
            {
                caster.health.RemoveHediff(existing);
                Messages.Message(
                    NinjutsuSystem.NinjaLocalization.T("NAR_0862C42C3E04", caster.LabelShort),
                    caster,
                    MessageTypeDefOf.NeutralEvent,
                    false);
                return;
            }
            if(!NinjutsuSystem.NinjutsuStageAudio.Handles("SC_Susanoo","release"))DefDatabase<SoundDef>.GetNamedSilentFail("SC_SusanooActivateSound")
                ?.PlayOneShot(new TargetInfo(caster.Position, caster.Map));
            SusanooForms.Activate(caster,GameComponent_SusanooPreference230.Current.Get(caster,SusanooGrowthUtility.Stage(caster)));
        }
    }

    public class CompProperties_Izanagi : CompProperties_AbilityEffect
    {
        public HediffDef hediffDef;
        public int durationTicks;

        public CompProperties_Izanagi()
        {
            compClass = typeof(CompAbilityEffect_Izanagi);
        }
    }

    public class CompAbilityEffect_Izanagi : CompAbilityEffect
    {
        private CompProperties_Izanagi IzanagiProps =>
            (CompProperties_Izanagi)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            HediffComp_MangekyoTechnique eye =
                MangekyoTechniqueUtility.SelectEye(caster, false);
            if (eye == null)
            {
                return;
            }
            Hediff hediff = HediffMaker.MakeHediff(IzanagiProps.hediffDef, caster);
            caster.health.AddHediff(hediff);
            HediffComp_Disappears disappears = hediff.TryGetComp<HediffComp_Disappears>();
            if (disappears != null)
            {
                disappears.ticksToDisappear = IzanagiProps.durationTicks;
            }
            eye.ConsumeEye();
        }
    }

}
