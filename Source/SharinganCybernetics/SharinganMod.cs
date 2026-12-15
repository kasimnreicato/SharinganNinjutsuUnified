using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace SharinganCybernetics
{
    [StaticConstructorOnStartup]
    public static class SharinganBootstrap
    {
        static SharinganBootstrap()
        {
            NinjutsuSystem.PatchStartup193.Apply(new Harmony("Codex.SharinganCybernetics.Evolution"), typeof(SharinganBootstrap).Assembly);
            NinjutsuSystem.GameComponent_Puppets227.SixOcularSync=SharinganAbilityUtility.Sync;
            for(int i=0;i<HyugaTaijutsu.Ids.Length;i++)
            {
                int skill=i;
                NinjutsuSystem.MentorSkillTraining.CustomGoals[HyugaTaijutsu.Ids[i]]=pawn=>
                {
                    var gate=HyugaTaijutsu.Gates[skill];var goals=new int[NinjutsuSystem.DailyTraining.Count];
                    goals[3]=gate.Body;goals[2]=gate.Speed;goals[1]=gate.Strength;return goals;
                };
            }
            NinjutsuSystem.NinjaDebugCommands.CompleteSusanoo=SusanooDebugUtility.EnterComplete;
            NinjutsuSystem.NinjaDebugCommands.RefillOcular = pawn =>
            {
                OcularPowerUtility.Ensure(pawn);var comp=OcularPowerUtility.Comp(pawn);
                if(comp==null)return false;comp.DebugRefill();return true;
            };
        }
    }

    public class HediffCompProperties_SharinganEvolution : HediffCompProperties
    {
        public int threshold;

        public HediffCompProperties_SharinganEvolution()
        {
            compClass = typeof(HediffComp_SharinganEvolution);
        }
    }

    public class HediffComp_SharinganEvolution : HediffComp
    {
        private int progress;
        internal bool TripleIzanagi;

        public HediffCompProperties_SharinganEvolution Props =>
            (HediffCompProperties_SharinganEvolution)props;

        public int Progress => progress;
        internal void SetSharedProgress231(int value) { progress = Math.Max(0,value); }
        public void CopyForWoodClone(HediffComp_SharinganEvolution source)
        {
            if (source != null) progress = source.progress;
        }
        public override string CompTipStringExtra
        {
            get
            {
                string rule=parent.def.defName=="SC_SingleTomoeHediff"?"SC_EvolutionSingleRule":
                    parent.def.defName=="SC_DoubleTomoeHediff"?"SC_EvolutionDoubleRule":parent.def.defName=="SC_TripleTomoeHediff"?"SC_EvolutionTripleRule":"SC_EvolutionMangekyoRule";
                string text=NinjutsuSystem.NinjaLocalization.T(SharinganModEntry.Settings?.enableKillEvolution==true?"SC_EvolutionKillEnabled":rule);
                if(SharinganModEntry.Settings?.enableKillEvolution==true)
                {
                    int shared=GameComponent_SharinganKillEvolution231.Current?.Progress(parent.pawn,parent)??progress;
                    text+="\n"+NinjutsuSystem.NinjaLocalization.T("SC_EvolutionSharedProgress231",shared,Props.threshold);
                    text+="\n"+NinjutsuSystem.NinjaLocalization.T("SC_EvolutionEyeCreditRule");
                }
                if (parent.def.defName == GameComponent_IzanagiAwakening.TripleEye)
                    text += "\n" + (GameComponent_IzanagiAwakening.HasTripleIzanagi(parent)
                        ? GameComponent_IzanagiAwakening.PassiveTip : "NS_IzanagiEyeNotAwakened".Translate().ToString());
                return text;
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref progress, "evolutionProgress", 0);
            Scribe_Values.Look(ref TripleIzanagi, "tripleTomoeIzanagi", false);
        }

        public void AddProgress(int amount, string reason)
        {
            progress += amount;
            if (progress >= Props.threshold)
            {
                SharinganEvolution.TryEvolve(parent.pawn, parent, reason);
            }
        }
    }

    public class HediffCompProperties_SharinganAbilities : HediffCompProperties
    {
        public HediffCompProperties_SharinganAbilities()
        {
            compClass = typeof(HediffComp_SharinganAbilities);
        }
    }

    public class HediffComp_SharinganAbilities : HediffComp
    {
        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            // Do NOT call RinneganAwakening.TryAwakenAll here: Hediff_AddedPart.PostAdd runs
            // pawn.health.RestorePart(Part, this, false) right after CompPostPostAdd, which
            // would immediately wipe out a newly created SC_RinneganHediff on the same eye
            // and would also fire before callers copy inherited Mangekyo techniques.
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn != null && Find.TickManager.TicksGame % 120 == pawn.thingIDNumber % 120)
            {
                if (RinneganAwakening.EligibleEye(parent) &&
                    RinneganAwakening.HasHashiramaPower(pawn))
                    RinneganAwakening.TryAwakenAll(pawn);
                SharinganAbilityUtility.Sync(pawn);
            }
        }
    }

    internal static class SharinganAbilityUtility
    {
        [ThreadStatic]
        internal static bool SuppressCloneSetup;
        private static readonly string[] ManagedAbilities =
        {
            Byakugan.Mode,
            HyugaTaijutsu.Palm,
            HyugaTaijutsu.AirPalm,
            HyugaTaijutsu.TwinLions,
            HyugaTaijutsu.Rotation,
            HyugaTaijutsu.OneHundredTwentyEight,
            "SC_InsightMode",
            "SC_InsightModeDual",
            "SC_SharinganGenjutsu",
            "SC_SharinganGenjutsuDual",
            "SC_HypnosisEye",
            "SC_HypnosisEyeDual",
            "SC_Kotoamatsukami",
            "SC_Tsukuyomi",
            "SC_KamuiIntangibility",
            "SC_KamuiWarp",
            "SC_KamuiTravel", "SC_KamuiTransport", "SC_KamuiPortal",
            "SC_KamuiRelease",
            "SC_Amaterasu",
            "SC_Izanagi",
            "SC_Susanoo",
            "SC_ShriRaTensei",
            "SC_SuperShinraTensei",
            "SC_TengaiShinsei",
            "SC_ShriRaGuard",
            "SC_BanshoTenin",
            "SC_ChibakuTensei",
            "SC_Amenotejikara",
            "SC_RinneTensei",
            "SC_NingendoSoulExtract"
        };

        internal static bool Manages(string id)=>ManagedAbilities.Contains(id);

        [StaticConstructorOnStartup]
        private static class OcularGizmoVisibility
        {
            static OcularGizmoVisibility()
            {
                foreach (string id in ManagedAbilities)
                {
                    if (id == "SC_WoodReleaseForest" || id == "SC_WoodClone") continue;
                    var def = DefDatabase<AbilityDef>.GetNamedSilentFail(id);
                    if (def == null) continue;
                    def.displayGizmoWhileUndrafted = true;
                    def.disableGizmoWhileUndrafted = false;
                }
            }
        }
        internal static bool ShouldHave(Pawn pawn,string id)
        {
            bool allowed=false;Reconcile(pawn,(p,name,value)=>{if(name==id)allowed=value;},false);return allowed;
        }
        internal static void Sync(Pawn pawn)=>Reconcile(pawn,SetAbility);
        private static void Reconcile(Pawn pawn,Action<Pawn,string,bool> assign,bool prepare=true)
        {
            if (SuppressCloneSetup) return;
            if (pawn?.abilities == null || pawn.health?.hediffSet == null)
            {
                return;
            }
            if(NinjutsuSystem.Puppets227.SixReceiver(pawn))
            {
                if(prepare)OcularPowerUtility.Ensure(pawn);
                var link=NinjutsuSystem.Puppets227.Profile(pawn);
                var allowed=new HashSet<string>((link.master.abilities?.AllAbilitiesForReading??Enumerable.Empty<Ability>()).Select(a=>a.def.defName));
                foreach(var inherited in link.inherited)allowed.Add(inherited.defName);
                if(link.path==NinjutsuSystem.PuppetPath227.Deva)allowed.Add("SC_ShriRaTensei");
                foreach(var name in ManagedAbilities)
                {
                    int index = Array.IndexOf(HyugaTaijutsu.Ids, name);
                    assign(pawn, name, index < 0 ? allowed.Contains(name) :
                        Byakugan.EyeCount(pawn) > 0 && HyugaTaijutsu.Meets(NinjutsuSystem.TaijutsuUtility.Get(pawn), index));
                }
                return;
            }
            if(prepare)OcularPowerUtility.Ensure(pawn);

            int matureEyes = pawn.health.hediffSet.hediffs.Count(hediff =>
                hediff.def.defName == "SC_TripleTomoeHediff" ||
                hediff.def.defName == "SC_MangekyoHediff" ||
                hediff.def.defName == "SC_EternalMangekyoHediff" ||
                hediff.def.defName == "SC_RinneganHediff");

            bool byakugan = Byakugan.EyeCount(pawn) > 0;
            var body = byakugan ? NinjutsuSystem.TaijutsuUtility.Get(pawn) : null;
            for (int i = 0; i < HyugaTaijutsu.Ids.Length; i++)
                assign(pawn, HyugaTaijutsu.Ids[i], byakugan && HyugaTaijutsu.Meets(body, i));
            bool dual = matureEyes >= 2;
            assign(pawn, "SC_InsightMode", matureEyes == 1);
            assign(pawn, "SC_InsightModeDual", dual);
            int illusionEyes=pawn.health.hediffSet.hediffs.Count(h=>OcularControlRules.Tier(h.def.defName)>0);
            assign(pawn, "SC_SharinganGenjutsu", illusionEyes == 1);
            assign(pawn, "SC_SharinganGenjutsuDual", illusionEyes >= 2);
            assign(pawn, "SC_HypnosisEye", matureEyes == 1);
            assign(pawn, "SC_HypnosisEyeDual", dual);

            List<HediffComp_MangekyoTechnique> mangekyo =
                MangekyoTechniqueUtility.TechniqueComps(pawn).ToList();
            List<HediffComp_Rinnegan> rinnegan = pawn.health.hediffSet.hediffs
                .Where(hediff => hediff.def.defName == "SC_RinneganHediff")
                .Select(hediff => hediff.TryGetComp<HediffComp_Rinnegan>())
                .Where(comp => comp != null).ToList();
            bool hasEternal = pawn.health.hediffSet.hediffs
                .Any(hediff => hediff.def.defName == "SC_EternalMangekyoHediff" ||
                               hediff.def.defName == "SC_RinneganHediff");
            bool canUseMangekyo = mangekyo.Count > 0 || rinnegan.Count > 0;
            // 直接移植/生成的轮回眼没有继承记录：按觉醒规则随机补录一种瞳术（永久固定）
            foreach (HediffComp_Rinnegan comp in rinnegan)
            {
                if (prepare&&!WoodReleaseUtility.IsWoodClone(pawn)) comp.EnsureProvenance();
            }
            foreach (MangekyoTechnique technique in Enum.GetValues(typeof(MangekyoTechnique)))
            {
                foreach (string abilityName in MangekyoTechniqueUtility.AbilityNames(technique))
                {
                    assign(pawn, abilityName,
                        canUseMangekyo &&
                        technique != MangekyoTechnique.Izanagi &&
                        (mangekyo.Any(comp => comp.HasTechnique(technique)) ||
                         rinnegan.Any(comp => comp.HasTechnique(technique))));
                }
            }
            assign(pawn, "SC_KamuiTravel", false); // Retire the separate button in existing saves.
            assign(pawn, "SC_KamuiRelease",
                canUseMangekyo &&
                (mangekyo.Any(comp =>
                    comp.HasTechnique(MangekyoTechnique.Kamui) &&
                    comp.HasKamuiContents) ||
                 rinnegan.Any(comp =>
                    comp.HasTechnique(MangekyoTechnique.Kamui) &&
                    comp.HasKamuiContents)));
            assign(pawn, "SC_Izanagi", false);
            assign(pawn, "SC_Susanoo", hasEternal || mangekyo.Count > 0);
            bool hasRinnegan = RinneganUtility.HasRinnegan(pawn);
            assign(pawn, "SC_ShriRaTensei", hasRinnegan);
            assign(pawn, "SC_SuperShinraTensei", hasRinnegan);
            assign(pawn, "SC_TengaiShinsei", hasRinnegan);
            assign(pawn, "SC_ShriRaGuard", hasRinnegan);
            assign(pawn, "SC_BanshoTenin", hasRinnegan);
            assign(pawn, "SC_ChibakuTensei", hasRinnegan);
            assign(pawn, "SC_Amenotejikara",
                hasRinnegan && RinneganUtility.HasAmenotejikara(pawn));
            assign(pawn, "SC_RinneTensei", hasRinnegan);
            assign(pawn, "SC_NingendoSoulExtract", hasRinnegan);

            // Wood Release eligibility and learning are independent of ocular power.
            // Existing skills remain recorded while conditions are temporarily lost.
            NinjutsuSystem.Mokuton.Refresh(pawn);

            if (matureEyes == 0)
            {
                foreach (string defName in ManagedAbilities)
                {
                    // 木遁能力独立于启灵/写轮眼，不在此处被清空。
                    if (defName == "SC_WoodReleaseForest" || defName == "SC_WoodClone" || Array.IndexOf(HyugaTaijutsu.Ids, defName) >= 0) continue;
                    assign(pawn, defName, false);
                }
            }
        }

        private static void SetAbility(Pawn pawn, string defName, bool shouldHave)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(defName);
            if (def == null)
            {
                return;
            }

            Ability existing = pawn.abilities.GetAbility(def);
            if (shouldHave && existing == null)
            {
                pawn.abilities.GainAbility(def);
            }
            else if (!shouldHave && existing != null)
            {
                pawn.abilities.RemoveAbility(def);
            }
        }
    }

    [HarmonyPatch]
    internal static class PawnHealthTrackerRemoveHediffPatch
    {
        private static readonly FieldInfo PawnField =
            AccessTools.Field(typeof(Pawn_HealthTracker), "pawn");

        private static MethodBase TargetMethod()
        {
            return typeof(Pawn_HealthTracker).GetMethods(AccessTools.all)
                .Where(method => method.Name == "RemoveHediff")
                .OrderByDescending(method => method.GetParameters().Length)
                .First();
        }

        private static void Postfix(Pawn_HealthTracker __instance)
        {
            SharinganAbilityUtility.Sync(PawnField?.GetValue(__instance) as Pawn);
        }
    }

    [HarmonyPatch]
    internal static class PawnTickSharinganAbilityCleanupPatch
    {
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn), "Tick");
        }

        private static void Postfix(Pawn __instance)
        {
            if (__instance != null && __instance.IsHashIntervalTick(120))
            {
                SharinganAbilityUtility.Sync(__instance);
            }
        }
    }

    public class CompAbilityEffect_SharinganSelfHediff : CompAbilityEffect_GiveHediff
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(parent.pawn, dest);
        }
    }

    public class HediffCompProperties_TemporaryPlayerFaction : HediffCompProperties
    {
        public HediffCompProperties_TemporaryPlayerFaction()
        {
            compClass = typeof(HediffComp_TemporaryPlayerFaction);
        }
    }

    public class CompProperties_SharinganHypnosis : CompProperties_AbilityEffect
    {
        public HediffDef hediffDef;
        public int durationTicks;

        public CompProperties_SharinganHypnosis()
        {
            compClass = typeof(CompAbilityEffect_SharinganHypnosis);
        }
    }

    public class CompAbilityEffect_SharinganHypnosis : CompAbilityEffect
    {
        private CompProperties_SharinganHypnosis HypnosisProps =>
            (CompProperties_SharinganHypnosis)props;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if(!OcularControlRules.Allowed(parent.pawn,target.Pawn,true))return;
            if (NinjutsuSystem.TailedBeasts.IsUnique(target.Pawn))
            {
                if(!NinjutsuSystem.TailedBeastGameplay.CanControl(parent.pawn,target.Pawn,out _))return;
                OcularHostility.Apply(this,target,dest);
                if(NinjutsuSystem.TailedBeastGameplay.TryControl(parent.pawn, target.Pawn))OcularControlRules.Mark(target.Pawn); return;
            }
            Pawn victim = target.Pawn;
            if (victim?.health == null || victim.Dead || victim.Faction == Faction.OfPlayer)
            {
                return;
            }

            OcularHostility.Apply(this,target,dest);

            Hediff existing = victim.health.hediffSet.GetFirstHediffOfDef(HypnosisProps.hediffDef);
            if (existing != null)
            {
                victim.health.RemoveHediff(existing);
            }

            Hediff hypnosis = HediffMaker.MakeHediff(HypnosisProps.hediffDef, victim);
            victim.health.AddHediff(hypnosis);
            HediffComp_Disappears disappears = hypnosis.TryGetComp<HediffComp_Disappears>();
            if (disappears != null)
            {
                disappears.ticksToDisappear = OcularControlRules.OrdinaryDuration(parent.pawn,victim,HypnosisProps.durationTicks * NinjutsuSystem.NinjutsuGrowth.Duration(parent.pawn,parent.def.defName));
                NinjutsuSystem.NinjutsuPractice.Record(parent.pawn,parent.def.defName);
            }

            OcularControlRules.Mark(victim);
            FleckMaker.ThrowMetaIcon(victim.Position, victim.Map, FleckDefOf.PsycastAreaEffect);
            Messages.Message(
                NinjutsuSystem.NinjaLocalization.T("NAR_EAFDCA1D9A3C", victim.LabelShort),
                victim,
                MessageTypeDefOf.PositiveEvent,
                false);
        }
    }

    public class HediffComp_TemporaryPlayerFaction : HediffComp
    {
        private Faction originalFaction;

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            Pawn pawn = parent.pawn;
            if (pawn != null && pawn.Faction != Faction.OfPlayer)
            {
                originalFaction = pawn.Faction;
                pawn.SetFaction(Faction.OfPlayer);
            }
        }

        public override void CompPostPostRemoved()
        {
            Pawn pawn = parent.pawn;
            if (pawn != null && originalFaction != null && pawn.Faction == Faction.OfPlayer)
            {
                pawn.SetFaction(originalFaction);
            }
            base.CompPostPostRemoved();
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref originalFaction, "originalFaction");
        }
    }

    internal static class SharinganEvolution
    {
        private static readonly Dictionary<string, string> NextTier = new Dictionary<string, string>
        {
            { "SC_SingleTomoeHediff", "SC_DoubleTomoeHediff" },
            { "SC_DoubleTomoeHediff", "SC_TripleTomoeHediff" },
            { "SC_TripleTomoeHediff", "SC_MangekyoHediff" },
            { "SC_MangekyoHediff", "SC_EternalMangekyoHediff" }
        };

        internal static bool TryEvolve(Pawn pawn, Hediff current, string reason)
        {
            if (pawn == null || current?.Part == null ||
                !NextTier.TryGetValue(current.def.defName, out string nextName))
            {
                return false;
            }

            BodyPartRecord part = current.Part;
            HediffDef nextDef = DefDatabase<HediffDef>.GetNamedSilentFail(nextName);
            if (nextDef == null)
            {
                return false;
            }

            HediffComp_MangekyoTechnique oldTechnique = current.TryGetComp<HediffComp_MangekyoTechnique>();
            int growthAwakened = oldTechnique?.EternalAwakenTick ?? -1;
            bool inheritedIzanagi = oldTechnique?.HasTechnique(MangekyoTechnique.Izanagi) == true ||
                GameComponent_IzanagiAwakening.HasTripleIzanagi(current);
            MangekyoTechnique primary = oldTechnique?.Technique ?? MangekyoTechnique.Izanagi;
            MangekyoTechnique? secondary = oldTechnique == null ? (MangekyoTechnique?)null :
                Enum.GetValues(typeof(MangekyoTechnique)).Cast<MangekyoTechnique>()
                    .Where(t => t != primary && t != MangekyoTechnique.Izanagi && oldTechnique.HasTechnique(t))
                    .Cast<MangekyoTechnique?>().FirstOrDefault();
            RemoveWithoutDropping(current);
            Hediff evolved = pawn.health.AddHediff(nextDef, part);
            var evolvedTechnique = evolved.TryGetComp<HediffComp_MangekyoTechnique>();
            evolvedTechnique?.InheritGrowthClock(growthAwakened);
            if (nextName == GameComponent_IzanagiAwakening.TripleEye)
                GameComponent_IzanagiAwakening.AwakenTriple(pawn, evolved);
            else if (nextName == "SC_EternalMangekyoHediff" && oldTechnique != null)
                evolvedTechnique?.SetInheritedTechniques(primary, secondary, inheritedIzanagi);
            else if (inheritedIzanagi)
                evolvedTechnique?.GrantIzanagi();
            if (nextName == "SC_MangekyoHediff" || nextName == "SC_EternalMangekyoHediff")
                RinneganAwakening.TryAwakenAll(pawn);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();

            if (pawn.Faction == Faction.OfPlayer)
            {
                Find.LetterStack.ReceiveLetter(
                    NinjutsuSystem.NinjaLocalization.T("NAR_EAF9ABA5456C"),
                    NinjutsuSystem.NinjaLocalization.T("NAR_A0580C89C8CB", pawn.LabelShort, reason, nextDef.LabelCap),
                    LetterDefOf.PositiveEvent,
                    pawn);
            }
            return true;
        }

        // Evolution and Izanagi consume the previous implant in place.
        internal static void RemoveWithoutDropping(Hediff eye)
        {
            var previousDrop = eye.def.spawnThingOnRemoved;
            eye.def.spawnThingOnRemoved = null;
            try { eye.pawn.health.RemoveHediff(eye); }
            finally { eye.def.spawnThingOnRemoved = previousDrop; }
        }

        internal static void OnPawnDowned(Pawn pawn)
        {
            EmotionalEvolution214.Trauma(pawn);
        }

        internal static void OnWitnessedDowned(Pawn witness, Pawn victim)
        {
            if(EmotionalEvolution214.NearbyFriend(witness,victim))
                EmotionalEvolution214.Evolve(witness,"SC_DoubleTomoeHediff",NinjutsuSystem.NinjaLocalization.T("NE214_FriendDowned",victim.LabelShort));
        }

        internal static void OnEnemyKilled(Pawn killer, Pawn victim)
        {
            if(SharinganModEntry.Settings?.enableKillEvolution==true)
                GameComponent_SharinganKillEvolution231.Current?.RecordKill(killer,victim);
        }

        internal static void OnClosePawnDied(Pawn deadPawn)
        {
            // Death alone no longer evolves an eye. A resulting mental break can do so.
        }

        private static Hediff FindTier(Pawn pawn, string defName)
        {
            return pawn?.health?.hediffSet?.hediffs
                .Where(hediff => hediff.def.defName == defName)
                .OrderBy(hediff => hediff.TryGetComp<HediffComp_SharinganEvolution>()?.Progress ?? 0)
                .FirstOrDefault();
        }

        private static bool IsCloseRelation(Pawn pawn, Pawn other)
        {
            if (pawn?.relations == null || other == null)
            {
                return false;
            }

            bool directRelation = pawn.relations.DirectRelations
                .Any(relation => relation.otherPawn == other);
            return directRelation || pawn.relations.OpinionOf(other) >= 80;
        }
    }

    [HarmonyPatch]
    internal static class PawnHealthTrackerMakeDownedPatch
    {
        private static readonly FieldInfo PawnField =
            AccessTools.Field(typeof(Pawn_HealthTracker), "pawn");

        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn_HealthTracker), "MakeDowned");
        }

        private static void Postfix(Pawn_HealthTracker __instance)
        {
            Pawn victim = PawnField?.GetValue(__instance) as Pawn;
            if (victim == null)
            {
                return;
            }

            SharinganEvolution.OnPawnDowned(victim);
            if (victim.Spawned)
            {
                foreach (Pawn witness in victim.Map.mapPawns.AllPawnsSpawned)
                {
                    if (witness != victim && witness.Position.DistanceTo(victim.Position) <= 20f)
                    {
                        SharinganEvolution.OnWitnessedDowned(witness, victim);
                    }
                }
            }
        }
    }

    [HarmonyPatch]
    internal static class PawnKillPatch
    {
        [ThreadStatic]private static HashSet<Pawn> activeDeaths;
        private sealed class DeathState
        {
            public bool wasDead, ownsEvent;
            public Pawn killer;
            public NinjutsuSystem.HediffComp_Puppeteer227 puppeteer;
        }
        private static MethodBase TargetMethod()
        {
            return AccessTools.Method(typeof(Pawn),nameof(Pawn.Kill),new[]{typeof(DamageInfo?),typeof(Hediff)});
        }
        private static void Prefix(Pawn __instance,DamageInfo? __0,Hediff __1,out DeathState __state)
        {
            if (NinjutsuSystem.CloneCreationRules.IsTemporaryClone(__instance))
            {
                __state = null;
                return;
            }
            activeDeaths=activeDeaths??new HashSet<Pawn>();
            __state=new DeathState{wasDead=__instance.Dead,ownsEvent=activeDeaths.Add(__instance)};
            __state.killer=GameComponent_SharinganCombatCredit.Owner(__0?.Instigator);
            if(!__0.HasValue)__state.killer=(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_SharinganCombatCredit>(Current.Game))?.DelayedOwner(__instance,__1);
            if (!__state.wasDead && __state.ownsEvent)
                __state.puppeteer = NinjutsuSystem.Puppets227.OperatorForHostileKill(__state.killer, __instance);
        }
        private static void Postfix(Pawn __instance,DeathState __state)
        {
            if (__state==null||!SharinganKillRules.NewDeath(__state.wasDead,__instance.Dead,__state.ownsEvent))
            {
                return;
            }
            (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_SharinganCombatCredit>(Current.Game))?.Forget(__instance);
            if (MangekyoTechniqueUtility.TryTriggerPassiveIzanagi(__instance))
            {
                return;
            }
            __state.puppeteer?.Earn(NinjutsuSystem.Puppets227.KillExperience233);
            SharinganEvolution.OnEnemyKilled(__state.killer, __instance);
            SharinganEvolution.OnClosePawnDied(__instance);
        }
        private static Exception Finalizer(Pawn __instance,DeathState __state,Exception __exception)
        {
            if(__state?.ownsEvent==true)activeDeaths?.Remove(__instance);
            return __exception;
        }
    }

    public class Recipe_InstallSharinganEye : Recipe_InstallArtificialBodyPart
    {
        public override void ApplyOnPawn(Pawn pawn,BodyPartRecord part,Pawn billDoer,List<Thing> ingredients,Bill bill)
        {
            var data=ingredients?.Select(t=>t.TryGetComp<CompTripleTomoeProvenance>()).FirstOrDefault(c=>c!=null);
            if(data==null||recipe.addsHediff?.defName!=GameComponent_IzanagiAwakening.TripleEye)
            {base.ApplyOnPawn(pawn,part,billDoer,ingredients,bill);return;}
            bool awakened=data.HasIzanagi;
            var previous=new HashSet<Hediff>(pawn.health.hediffSet.hediffs);
            base.ApplyOnPawn(pawn,part,billDoer,ingredients,bill);
            var installed=pawn.health.hediffSet.hediffs.FirstOrDefault(h=>h.def==recipe.addsHediff&&h.Part==part&&!previous.Contains(h));
            // Failed surgery cannot overwrite an existing eye. Installing an eye
            // transfers that item's passive; it never rerolls the wearer's chance.
            if(installed!=null)CompTripleTomoeProvenance.Restore(installed,awakened);
        }
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            List<BodyPartRecord> standardParts = base.GetPartsToApplyOn(pawn, recipe).ToList();
            return standardParts.Count > 0
                ? standardParts
                : pawn.RaceProps.body.AllParts.Where(SharinganUtility.IsSightPart);
        }
    }

    public class Recipe_InstallMangekyoEye : Recipe_InstallSharinganEye
    {
        public override void ApplyOnPawn(
            Pawn pawn,
            BodyPartRecord part,
            Pawn billDoer,
            List<Thing> ingredients,
            Bill bill)
        {
            CompMangekyoDonor donor = ingredients
                .Select(thing => thing.TryGetComp<CompMangekyoDonor>())
                .FirstOrDefault(comp => comp != null);

            if (donor?.Donor != null &&
                !string.IsNullOrEmpty(donor.SourcePartLabel) &&
                donor.SourcePartLabel != part.Label)
            {
                Messages.Message(
                    NinjutsuSystem.NinjaLocalization.T("NAR_C2966DC5CDB2", donor.SourcePartLabel),
                    pawn,
                    MessageTypeDefOf.RejectInput,
                    false);
                return;
            }

            var previousEyes = new HashSet<Hediff>(pawn.health.hediffSet.hediffs);
            bool previousSuppression = HediffComp_MangekyoTechnique.SuppressAutomaticAwakening;
            HediffComp_MangekyoTechnique.SuppressAutomaticAwakening = true;
            try
            {
                base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);
            }
            finally
            {
                HediffComp_MangekyoTechnique.SuppressAutomaticAwakening = previousSuppression;
            }
            Hediff installed = pawn.health.hediffSet.hediffs.FirstOrDefault(hediff =>
                hediff.def == recipe.addsHediff &&
                hediff.Part == part);
            // Failed surgery must not overwrite an eye that was already installed.
            if (installed == null || previousEyes.Contains(installed)) return;
            HediffComp_MangekyoTechnique installedComp =
                installed?.TryGetComp<HediffComp_MangekyoTechnique>();
            if (installedComp != null && donor?.Donor != null)
            {
                installedComp.SetInstalledOrigin(
                    donor.Donor,
                    donor.SourcePartLabel,
                    donor.Technique, donor.HasIzanagi);
            }
            else if (!previousSuppression)
                installedComp?.InitializeImplantedTechnique();
            (donor as CompHarvestedEye)?.Restore(installedComp);
            EternalMangekyoFusion.TryFuse(pawn);
            RinneganAwakening.TryAwakenAll(pawn);
        }
    }

    public class Recipe_FuseBloodMangekyo : Recipe_InstallMangekyoEye
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(
            Pawn pawn,
            RecipeDef recipe)
        {
            bool hasOwnMangekyo = pawn.health.hediffSet.hediffs
                .Where(hediff => hediff.def.defName == "SC_MangekyoHediff")
                .Select(hediff => hediff.TryGetComp<HediffComp_MangekyoTechnique>())
                .Any(comp => comp?.OriginPawn == pawn);
            if (!hasOwnMangekyo)
            {
                return Enumerable.Empty<BodyPartRecord>();
            }

            HashSet<BodyPartRecord> occupied = pawn.health.hediffSet.hediffs
                .Where(hediff =>
                    (hediff.def.defName == "SC_MangekyoHediff" ||
                     hediff.def.defName == "SC_EternalMangekyoHediff") &&
                    hediff.Part != null)
                .Select(hediff => hediff.Part)
                .ToHashSet();
            return pawn.RaceProps.body.AllParts
                .Where(SharinganUtility.IsSightPart)
                .Where(part => !occupied.Contains(part));
        }

        public override void ApplyOnPawn(
            Pawn pawn,
            BodyPartRecord part,
            Pawn billDoer,
            List<Thing> ingredients,
            Bill bill)
        {
            CompMangekyoDonor donor = ingredients
                .Select(thing => thing.TryGetComp<CompMangekyoDonor>())
                .FirstOrDefault(comp => comp?.Donor != null);
            if (donor == null ||
                !EternalMangekyoFusion.IsFamily(pawn, donor.Donor))
            {
                Messages.Message(
                    NinjutsuSystem.NinjaLocalization.T("NAR_EBF8408B37BC"),
                    pawn,
                    MessageTypeDefOf.RejectInput,
                    false);
                return;
            }
            if (!string.IsNullOrEmpty(donor.SourcePartLabel) &&
                donor.SourcePartLabel != part.Label)
            {
                Messages.Message(
                    NinjutsuSystem.NinjaLocalization.T("NAR_B0E2B9080960", donor.SourcePartLabel),
                    pawn,
                    MessageTypeDefOf.RejectInput,
                    false);
                return;
            }
            base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);
        }
    }

    public class Recipe_UpgradeToEternalMangekyo : Recipe_InstallArtificialBodyPart
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
        {
            return pawn.health.hediffSet.hediffs
                .Where(hediff => hediff.def.defName == "SC_MangekyoHediff" && hediff.Part != null)
                .Select(hediff => hediff.Part);
        }

        public override void ApplyOnPawn(
            Pawn pawn,
            BodyPartRecord part,
            Pawn billDoer,
            List<Thing> ingredients,
            Bill bill)
        {
            HediffComp_MangekyoTechnique own = pawn.health.hediffSet.hediffs
                .Where(hediff =>
                    hediff.def.defName == "SC_MangekyoHediff" &&
                    hediff.Part == part)
                .Select(hediff => hediff.TryGetComp<HediffComp_MangekyoTechnique>())
                .FirstOrDefault(comp => comp != null);
            CompMangekyoDonor donorData = ingredients
                .Select(thing => thing.TryGetComp<CompMangekyoDonor>())
                .FirstOrDefault(comp => comp?.Donor != null);

            if (own == null || donorData == null ||
                !EternalMangekyoFusion.IsFamily(pawn, donorData.Donor))
            {
                Messages.Message(
                    NinjutsuSystem.NinjaLocalization.T("NAR_C09AA755A74C"),
                    pawn,
                    MessageTypeDefOf.RejectInput,
                    false);
                return;
            }

            MangekyoTechnique ownTechnique = own.Technique;
            int growthAwakened = own.EternalAwakenTick;
            MangekyoTechnique donorTechnique = donorData.Technique;
            bool inheritedIzanagi = own.HasTechnique(MangekyoTechnique.Izanagi) || donorData.HasIzanagi;
            base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);

            Hediff eternal = pawn.health.hediffSet.hediffs.FirstOrDefault(hediff =>
                hediff.def.defName == "SC_EternalMangekyoHediff" &&
                hediff.Part == part);
            eternal?.TryGetComp<HediffComp_MangekyoTechnique>()
                ?.SetInheritedTechniques(ownTechnique, donorTechnique, inheritedIzanagi);
            eternal?.TryGetComp<HediffComp_MangekyoTechnique>()?.InheritGrowthClock(growthAwakened);
            RinneganAwakening.TryAwakenAll(pawn);
        }
    }

    internal static class EternalMangekyoFusion
    {
        internal static bool IsFamily(Pawn pawn, Pawn other)
        {
            return pawn?.relations != null && other != null &&
                   (pawn.relations.FamilyByBlood.Contains(other) ||
                    pawn.relations.DirectRelations.Any(
                        relation => relation.otherPawn == other));
        }

        internal static bool TryFuse(Pawn pawn)
        {
            List<Hediff> eyes = pawn.health.hediffSet.hediffs
                .Where(hediff =>
                    hediff.def.defName == "SC_MangekyoHediff" &&
                    hediff.Part != null)
                .ToList();
            if (eyes.Count < 2)
            {
                return false;
            }

            List<HediffComp_MangekyoTechnique> comps = eyes
                .Select(eye => eye.TryGetComp<HediffComp_MangekyoTechnique>())
                .Where(comp => comp != null)
                .ToList();
            HediffComp_MangekyoTechnique own =
                comps.FirstOrDefault(comp => comp.OriginPawn == pawn);
            HediffComp_MangekyoTechnique blood = comps.FirstOrDefault(comp =>
                comp.OriginPawn != null &&
                comp.OriginPawn != pawn &&
                IsFamily(pawn, comp.OriginPawn));
            if (own == null || blood == null)
            {
                return false;
            }

            List<MangekyoTechnique> inherited = new[]
                {
                    own.Technique,
                    blood.Technique
                }
                .Where(technique => technique != MangekyoTechnique.Izanagi)
                .Distinct()
                .ToList();
            MangekyoTechnique primary = inherited.Count > 0
                ? inherited[0]
                : MangekyoTechnique.Izanagi;
            MangekyoTechnique? secondary = inherited.Count > 1
                ? inherited[1]
                : (MangekyoTechnique?)null;
            List<BodyPartRecord> parts = eyes.Select(eye => eye.Part).ToList();
            int growthAwakened = comps.Min(comp => comp.EternalAwakenTick);
            var izanagiParts = new HashSet<BodyPartRecord>(eyes
                .Where(eye => eye.TryGetComp<HediffComp_MangekyoTechnique>()?.HasTechnique(MangekyoTechnique.Izanagi) == true)
                .Select(eye => eye.Part));

            HediffDef mangekyoDef =
                DefDatabase<HediffDef>.GetNamed("SC_MangekyoHediff");
            ThingDef oldSpawn = mangekyoDef.spawnThingOnRemoved;
            mangekyoDef.spawnThingOnRemoved = null;
            try
            {
                foreach (Hediff eye in eyes)
                {
                    pawn.health.RemoveHediff(eye);
                }
            }
            finally
            {
                mangekyoDef.spawnThingOnRemoved = oldSpawn;
            }

            HediffDef eternalDef =
                DefDatabase<HediffDef>.GetNamed("SC_EternalMangekyoHediff");
            foreach (BodyPartRecord eyePart in parts)
            {
                Hediff eternal = pawn.health.AddHediff(eternalDef, eyePart);
                eternal.TryGetComp<HediffComp_MangekyoTechnique>()
                    ?.SetInheritedTechniques(primary, secondary, izanagiParts.Contains(eyePart));
                eternal.TryGetComp<HediffComp_MangekyoTechnique>()?.InheritGrowthClock(growthAwakened);
            }
            RinneganAwakening.TryAwakenAll(pawn);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            SharinganAbilityUtility.Sync(pawn);
            Find.LetterStack.ReceiveLetter(
                NinjutsuSystem.NinjaLocalization.T("NAR_F4014DF4731C"),
                NinjutsuSystem.NinjaLocalization.T("NAR_20D936CE487D", pawn.LabelShort),
                LetterDefOf.PositiveEvent,
                pawn);
            return true;
        }
    }

    internal static class SharinganUtility
    {
        internal static bool IsSightPart(BodyPartRecord part)
        {
            if (part?.def == null)
            {
                return false;
            }
            string name = part.def.defName ?? string.Empty;
            return name.IndexOf("eye", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   (part.def.tags != null && part.def.tags.Contains(BodyPartTagDefOf.SightSource));
        }
    }

    public class PawnRenderNodeWorker_SharinganEye : PawnRenderNodeWorker_HediffEye
    {
        public override UnityEngine.Vector3 ScaleFor(PawnRenderNode node, PawnDrawParms parms) => base.ScaleFor(node,parms)*.65f;
        public override bool CanDrawNow(PawnRenderNode node, PawnDrawParms parms)
        {
            return SharinganModEntry.Settings?.drawHumanEyeOverlays != false &&
                parms.pawn?.RaceProps?.Humanlike == true && !AnimatedOcular180.HasAnimation(parms.pawn) &&
                TryGetWoundAnchor(node.bodyPart?.woundAnchorTag, parms, out _) && base.CanDrawNow(node, parms);
        }
    }
}
