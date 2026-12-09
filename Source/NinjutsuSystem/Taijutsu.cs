using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public class Hediff_Taijutsu : HediffWithComps
    { public override bool Visible => false; public override bool ShouldRemove => false; }
    public class HediffCompProperties_Taijutsu : HediffCompProperties
    { public HediffCompProperties_Taijutsu() { compClass = typeof(HediffComp_Taijutsu); } }
    public class HediffComp_Taijutsu : HediffComp
    {
        public float stamina = 100f;
        public float strength, agility, endurance;
        public int trainingDirection = 2;
        public int meleeAttacksRemaining;
        private int trainingDay = -1, trainingTicks;
        private double strengthResidue, agilityResidue, enduranceResidue;
        internal TaijutsuTravelState TravelState() => new TaijutsuTravelState
        {
            stamina=stamina,strength=strength,agility=agility,endurance=endurance,
            trainingDirection=trainingDirection,trainingDay=trainingDay,trainingTicks=trainingTicks,
            dailyPlanInitialized=dailyPlanInitialized,
            trainingWorkInitialized185=trainingWorkInitialized185,
            requireDailyTraining=requireDailyTraining,
            aptitudeQuotaMultiplier175=aptitudeQuotaMultiplier175,
            allocation=dailyAllocation==null?new List<int>():new List<int>(dailyAllocation),
            spent=dailySpent==null?new List<double>():new List<double>(dailySpent),
            strengthResidue=strengthResidue,agilityResidue=agilityResidue,enduranceResidue=enduranceResidue
        };
        internal bool EmptyTrainingState => strength==0f&&agility==0f&&endurance==0f&&!dailyPlanInitialized;
        internal void RestoreTravelState(TaijutsuTravelState state)
        {
            stamina=state.stamina;strength=state.strength;agility=state.agility;endurance=state.endurance;
            trainingDirection=state.trainingDirection;trainingDay=state.trainingDay;trainingTicks=state.trainingTicks;
            dailyPlanInitialized=state.dailyPlanInitialized;
            trainingWorkInitialized185=state.trainingWorkInitialized185;
            requireDailyTraining=state.requireDailyTraining;
            aptitudeQuotaMultiplier175=state.aptitudeQuotaMultiplier175;
            dailyAllocation=new List<int>(state.allocation);dailySpent=new List<double>(state.spent);
            strengthResidue=state.strengthResidue;agilityResidue=state.agilityResidue;enduranceResidue=state.enduranceResidue;
            stamina=Mathf.Clamp(stamina,0f,Maximum);
        }
        public float Maximum => (100f + strength + agility + endurance) * NinjutsuBalance.S.staminaCapacity;
        public float Today { get { PrepareTraining(); return (float)dailySpent.Skip(1).Take(3).Sum(); } }
        public int TodayTicks => trainingDay == TaijutsuUtility.Now / 60000 ? trainingTicks : 0;
        public List<int> dailyAllocation = new List<int>();
        public List<double> dailySpent = new List<double>();
        private bool dailyPlanInitialized;
        public bool trainingWorkInitialized185;
        public bool requireDailyTraining;
        private int aptitudeQuotaMultiplier175 = 1;
        private static float Curve(float value, float coefficient) => coefficient * 1000f * Mathf.Log(1f + Mathf.Max(0, value) / 1000f);
        public float Fitness => 0f;
        internal float StrengthDamageBonus => Curve(strength, .0005f);
        internal float EnduranceDamageBonus => .25f * ChakraTrainingRules.Progress(endurance);
        public float DamageFactor => (1f + StrengthDamageBonus + EnduranceDamageBonus)
            * BeastBondGameplay.Physical(parent?.pawn);
        public float ArmorPenetrationBonus => .25f * ChakraTrainingRules.Progress(endurance);
        public float AttackSpeedFactor => 1f + Curve(agility, .0003f);
        public float WalkSpeedFactor => 1f + Curve(agility, .0002f);
        public float DodgeBonus => 0f;
        public float AgilityFactor => 1f + Curve(agility, .0002f);
        public float CostFactor => 1f / (1f + Curve(endurance, .0005f));
        public float RecoveryFactor => 1f + Curve(endurance, .0003f);
        public void PrepareTraining()
        {
            int day = TaijutsuUtility.Now / 60000;
            if (!dailyPlanInitialized || dailyAllocation == null || !(dailyAllocation.Count == 4 || dailyAllocation.Count == 6 || dailyAllocation.Count == 7 || dailyAllocation.Count == DailyTraining.Count) || dailySpent == null || !(dailySpent.Count == 4 || dailySpent.Count == 6 || dailySpent.Count == 7 || dailySpent.Count == DailyTraining.Count))
            {
                dailyAllocation = DailyTraining.CreateDefaultPlan(parent.pawn);
                dailySpent = new List<double>(new double[DailyTraining.Count]);
                if (trainingDay == day) dailySpent[Mathf.Clamp(trainingDirection, 0, 2) + 1] = trainingTicks * .001d;
                dailySpent[0] = (ChakraUtility.Comp(parent.pawn)?.TrainingTicksToday ?? 0) * .001d;
                dailyPlanInitialized = true;
                trainingDay = day;
            }
            DailyTrainingLedger.Expand(dailyAllocation,dailySpent);
            int desiredMultiplier=MentorTraining175.Endurance(parent.pawn);
            if(aptitudeQuotaMultiplier175!=desiredMultiplier)
            {
                for(int i=0;i<dailyAllocation.Count;i++)dailyAllocation[i]=dailyAllocation[i]*desiredMultiplier/Math.Max(1,aptitudeQuotaMultiplier175);
                aptitudeQuotaMultiplier175=desiredMultiplier;
            }
            if (day != trainingDay) { trainingDay = day; trainingTicks = 0; dailySpent = new List<double>(new double[DailyTraining.Count]); }
            if (NinjaAttributes.Knowledge(parent.pawn) == NinjaAttributes.MaxLevel)
                dailyAllocation[DailyTraining.Knowledge] = 0;
            if (ChakraAffinityUtility.Get(parent.pawn)?.HasNoChakra == true)
                foreach(int i in DailyTraining.ChakraBranches) { dailyAllocation[3]+=dailyAllocation[i];dailyAllocation[i]=0; }
        }
        public double TrainingRemaining(int category)
        { PrepareTraining(); return NinjaResearch156.Remaining(parent.pawn,dailyAllocation,dailySpent,category); }
        public double SpendTraining(int category, double request)
        {
            double amount = Math.Min(Math.Max(0, request), TrainingRemaining(category));
            if (amount < .0000001) return 0;
            dailySpent[category] += amount;
            return amount;
        }
        public int NextBodyTraining()
        { for (int i = 0; i < 3; i++) if (TrainingRemaining(i + 1) > .0000001) return i; return -1; }
        internal void ReadCloneTraining(double[] points)
        {points[1]=strength+strengthResidue;points[2]=agility+agilityResidue;points[3]=endurance+enduranceResidue;}
        internal void ReceiveCloneTraining(double[] points)
        {
            Accumulate(ref strength,ref strengthResidue,points[1]);
            Accumulate(ref agility,ref agilityResidue,points[2]);
            Accumulate(ref endurance,ref enduranceResidue,points[3]);
        }
        public override string CompTipStringExtra => TaijutsuUtility.Summary(parent.pawn);
        public bool Spend(float amount)
        { if (stamina + .001f < amount) return false; stamina = Mathf.Max(0f, stamina - amount); return true; }
        public void TrainTick(int direction)
        {
            if (direction < 0 || direction > 2) return;
            double gain = SpendTraining(direction + 1, .001d * NinjaResearch156.TrainingSpeed(parent.pawn,true) * EverydayGear192.Weights(parent.pawn,direction));
            if (gain <= 0) return;
            trainingTicks++;
            stamina = Mathf.Max(0f, stamina - .002f);
            if (direction == 0) Accumulate(ref strength, ref strengthResidue, gain);
            else if (direction == 1) Accumulate(ref agility, ref agilityResidue, gain);
            else Accumulate(ref endurance, ref enduranceResidue, gain);
            parent.pawn.skills?.Learn(SkillDefOf.Melee, .06f);
        }
        private static void Accumulate(ref float value, ref double residue, double gain)
        { double exact = value + residue + gain; value = (float)exact; residue = exact - value; }
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            stamina = Mathf.Clamp(stamina, 0f, Maximum);
            if (pawn.Dead) return;
            if (pawn.Spawned && pawn.CurJob?.def.defName == "NS_TaijutsuTraining" && pawn.pather?.Moving != true &&
                pawn.CurJob.targetA.Thing != null && pawn.Position.AdjacentTo8WayOrInside(pawn.CurJob.targetA.Thing.Position) && !pawn.Drafted && !pawn.Downed && stamina > 0f)
                TrainTick(pawn.CurJob.count);
            if (pawn.IsHashIntervalTick(60))
            {
                if (EightGatesTrainingUtility.CurrentGate(pawn) == 0)
                {
                    bool resting = pawn.CurJob?.def == JobDefOf.LayDown;
                    float condition = Mathf.Clamp01(pawn.health.capacities.GetLevel(PawnCapacityDefOf.Breathing)) *
                        Mathf.Clamp01(pawn.health.capacities.GetLevel(PawnCapacityDefOf.Consciousness));
                    if (pawn.needs?.food?.CurLevelPercentage < .15f) condition *= .3f;
                    float gain = Maximum * (resting ? .02f : pawn.Drafted || pawn.pather?.Moving == true ? .00066f : .00333f) * condition;
                    if (pawn.CurJob?.def.defName == "NS_TaijutsuTraining") gain = 0f;
                    stamina = Mathf.Min(Maximum, stamina + gain * RecoveryFactor * NinjutsuBalance.S.staminaRecovery);
                }
                TaijutsuUtility.Unlock(pawn);

            }
        }
        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref stamina, "taijutsuStamina", 100f);
            Scribe_Values.Look(ref strength, "taijutsuStrength");
            Scribe_Values.Look(ref agility, "taijutsuAgility");
            Scribe_Values.Look(ref endurance, "taijutsuEndurance");
            Scribe_Values.Look(ref trainingDirection, "taijutsuTrainingDirection", 2);
            Scribe_Values.Look(ref meleeAttacksRemaining, "taijutsuMeleeAttacksRemaining");
            Scribe_Values.Look(ref trainingDay, "taijutsuTrainingDay", -1);
            Scribe_Values.Look(ref trainingTicks, "taijutsuTrainingTicks");
            Scribe_Values.Look(ref dailyPlanInitialized, "dailyPlanInitialized", false);
            Scribe_Values.Look(ref trainingWorkInitialized185, "trainingWorkInitialized185", false);
            Scribe_Values.Look(ref requireDailyTraining, "requireDailyTraining");
            Scribe_Values.Look(ref aptitudeQuotaMultiplier175,"aptitudeQuotaMultiplier175",1);
            Scribe_Collections.Look(ref dailyAllocation, "dailyTrainingAllocation", LookMode.Value);
            Scribe_Collections.Look(ref dailySpent, "dailyTrainingSpent", LookMode.Value);
            Scribe_Values.Look(ref strengthResidue, "taijutsuStrengthResidue");
            Scribe_Values.Look(ref agilityResidue, "taijutsuAgilityResidue");
            Scribe_Values.Look(ref enduranceResidue, "taijutsuEnduranceResidue");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            { stamina = Mathf.Clamp(stamina, 0f, Maximum); trainingDirection = Mathf.Clamp(trainingDirection, 0, 2); trainingTicks = Mathf.Clamp(trainingTicks, 0, 10000); }
        }
        public void CopyFrom(HediffComp_Taijutsu source)
        {
            if (source == null || source == this) return;
            stamina = source.stamina; strength = source.strength; agility = source.agility; endurance = source.endurance;
            source.PrepareTraining();
            trainingDirection = source.trainingDirection; trainingDay = source.trainingDay; trainingTicks = source.trainingTicks;
            dailyAllocation = new List<int>(source.dailyAllocation); dailySpent = new List<double>(source.dailySpent); dailyPlanInitialized = true;
            trainingWorkInitialized185 = source.trainingWorkInitialized185;
            aptitudeQuotaMultiplier175=source.aptitudeQuotaMultiplier175;
            strengthResidue = source.strengthResidue; agilityResidue = source.agilityResidue; enduranceResidue = source.enduranceResidue;
        }
    }
    public static class TaijutsuUtility
    {
        public static readonly string[] Skills = { "NS_LeafWhirlwind", "NS_DynamicEntry", "NS_DancingLeaf", "NS_LionsBarrage" };
        private static readonly Dictionary<string, (int body, int secondary, bool speed)> LearningRequirements =
            new Dictionary<string, (int, int, bool)>
            {
                { "NS_LeafWhirlwind", (2, 2, false) },
                { "NS_DynamicEntry", (3, 4, true) },
                { "NS_DancingLeaf", (5, 6, true) },
                { "NS_LionsBarrage", (7, 8, false) },
                { "NS_EightGates", (8, 6, false) },
                { "SC_Asakujaku", (12, 8, true) },
                { "SC_Hirudora", (14, 10, false) },
                { "SC_Sekizo", (16, 12, false) },
                { "SC_NightGuy", (16, 12, true) }
            };

        internal static bool TryGetLearningRequirement(string ability, out (int body, int secondary, bool speed) requirement) =>
            LearningRequirements.TryGetValue(ability ?? string.Empty, out requirement);

        public static bool MeetsLearningRequirement(Pawn pawn, string ability)
        {
            if (!TryGetLearningRequirement(ability, out var requirement)) return false;
            var body = Get(pawn);
            return NinjaAttributes.DisplayLevel(body?.endurance ?? 0f) >= requirement.body &&
                NinjaAttributes.DisplayLevel((requirement.speed ? body?.agility : body?.strength) ?? 0f) >= requirement.secondary;
        }

        public static string LearningRequirement(Pawn pawn, string ability)
        {
            if (!TryGetLearningRequirement(ability, out var requirement)) return string.Empty;
            var body = Get(pawn);
            return NinjaLocalization.T(requirement.speed ? "NUI_BodySpeedRequirement" : "NUI_BodyStrengthRequirement",
                requirement.body, requirement.secondary, NinjaAttributes.DisplayLevel(body?.endurance ?? 0f),
                NinjaAttributes.DisplayLevel((requirement.speed ? body?.agility : body?.strength) ?? 0f));
        }
        public static readonly float[] GateRequirements = { 0, 40, 80, 140, 220, 320, 440, 1000, 1300 };
        public static int Now => Find.TickManager?.TicksGame ?? 0;
        public static bool IsSkill(string id) => Skills.Contains(id);
        public static HediffComp_Taijutsu Get(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return null;
            for (int i = 0; i < hediffs.Count; i++)
            { var comp = hediffs[i].TryGetComp<HediffComp_Taijutsu>(); if (comp != null) return comp; }
            return null;
        }
        public static HediffComp_Taijutsu Ensure(Pawn pawn)
        {
            if (pawn?.RaceProps.Humanlike != true || pawn.RaceProps.IsMechanoid || pawn.health == null) return null;
            var comp = Get(pawn);
            EightGatesTrainingUtility.Ensure(pawn);
            if (comp != null)
            {
                if(comp.EmptyTrainingState)(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_TaijutsuTravel>(Current.Game))?.Restore(pawn,comp);
                return comp;
            }
            var def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_TaijutsuBody");
            comp=def == null ? null : pawn.health.AddHediff(def).TryGetComp<HediffComp_Taijutsu>();
            if(comp!=null)(global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_TaijutsuTravel>(Current.Game))?.Restore(pawn,comp);
            return comp;
        }
        public static bool CanOpen(Pawn pawn, int gate, out string reason)
        {
            reason = null;
            if (gate == 0) return true;
            if (!EightGatesTrainingUtility.HasLearned(pawn))
            { reason = NinjaLocalization.T("NAR_GatesNeedLearning"); return false; }
            if (EightGatesTrainingUtility.CurrentGate(pawn) == gate) return true;
            float requirement = GateRequirements[Mathf.Clamp(gate, 0, 8)];
            if ((Ensure(pawn)?.stamina ?? 0f) + .001f >= requirement) return true;
            reason = NinjaLocalization.T("NAR_StaminaGateNeed", requirement, Get(pawn)?.stamina ?? 0f);
            return false;
        }
        public static float GateDrain(int gate, Pawn pawn = null) => GateRequirements[Mathf.Clamp(gate, 0, 8)] / 40f * NinjutsuBalance.S.gateDrain * (Get(pawn)?.CostFactor ?? 1f) * NinjaBloodlines.GateDrainFactor(pawn);
        public static void Unlock(Pawn pawn)
        {
            var comp = Get(pawn);
            if (comp == null || pawn.abilities == null) return;
            for (int i = 0; i < Skills.Length; i++)
            {
                var def = DefDatabase<AbilityDef>.GetNamedSilentFail(Skills[i]);
                if (def != null && pawn.abilities.GetAbility(def) == null && MeetsLearningRequirement(pawn, Skills[i])) pawn.abilities.GainAbility(def);
            }
        }
        public static string TrainingTooltip(Pawn pawn, int category)
        {
            var comp = Get(pawn);
            if (comp == null || category < 1 || category > 3) return string.Empty;
            string help = category == 1
                ? NinjaLocalization.T("NTR_StrengthHelp", (comp.DamageFactor - 1f) * 100f)
                : category == 2
                    ? NinjaLocalization.T("NTR_AgilityHelp", (comp.WalkSpeedFactor - 1f) * 100f, (comp.AttackSpeedFactor - 1f) * 100f)
                    : NinjaLocalization.T("NTR_EnduranceHelp", (1f - comp.CostFactor) * 100f, (comp.RecoveryFactor - 1f) * 100f, 100f * comp.ArmorPenetrationBonus);
            var lines = new List<string> { help, NinjaLocalization.T("NTR_BodyGrowthHelp"), "", NinjaLocalization.T("NTR_BodyUnlockHelp") };
            for (int i = 0; i < Skills.Length; i++)
            {
                var def = DefDatabase<AbilityDef>.GetNamedSilentFail(Skills[i]);
                if (def == null) continue;
                bool learned = pawn.abilities?.GetAbility(def) != null;
                lines.Add(NinjaLocalization.T("NTR_BodyUnlockEntry", def.LabelCap, LearningRequirement(pawn, Skills[i]),
                    NinjaLocalization.T(learned ? "NUI_Unlocked" : "NTR_Locked")));
            }
            return string.Join("\n", lines);
        }
        public static string Summary(Pawn pawn)
        {
            var comp = Ensure(pawn);
            if (comp == null) return string.Empty;
            return NinjaLocalization.T("NUI_StaminaValue",comp.stamina,comp.Maximum)
                + "\n" + DailyTraining.Summary(pawn)
                + "\n" + NinjaLocalization.T("NUI_BodyStats",comp.DamageFactor,comp.AttackSpeedFactor,comp.WalkSpeedFactor,comp.DodgeBonus*100f)
                + "\n\n" + NinjaLocalization.T("NUI_BodyHelp");
        }
        public static bool CanTrain(Pawn pawn) => pawn?.IsColonistPlayerControlled == true && !pawn.Drafted &&
            !pawn.Downed && !pawn.Dead && Ensure(pawn)?.NextBodyTraining() >= 0 && Get(pawn).stamina > 10f;
        public static void TryCombat(Pawn pawn)
        {
            // One decision owner handles body skills, jutsu, ordinary attacks and movement.
            AutomaticCombatStrategy.Tick(pawn);
        }
        private static void StartMelee(Pawn pawn, Pawn target, int attacks)
        {
            // Let the native melee job approach, attack and finish without restarting it each second.
            if (pawn.CurJob?.def == JobDefOf.AttackMelee || pawn.Position.DistanceTo(target.Position) > 8f
                || !pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly)) return;
            Job melee = JobMaker.MakeJob(JobDefOf.AttackMelee, target);
            melee.maxNumMeleeAttacks = attacks;
            melee.expiryInterval = 900;
            Get(pawn).meleeAttacksRemaining = attacks;
            pawn.jobs.StartJob(melee, JobCondition.InterruptForced);
        }
    }
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.SpawnSetup))]
    public static class TaijutsuSpawnPatch
    { public static void Postfix(Pawn __instance) { TaijutsuUtility.Ensure(__instance); } }
    [StaticConstructorOnStartup]
    public class Building_TaijutsuTrainingSpot : Building
    {
        public bool TryStartTraining(Pawn pawn, int direction)
        {
            if (direction < 0 || direction > 2 || !TaijutsuUtility.CanTrain(pawn) || !DailyTraining.Can(pawn,direction+1)
                || !pawn.CanReserveAndReach(this,PathEndMode.Touch,Danger.None)) return false;
            TaijutsuUtility.Ensure(pawn).trainingDirection=direction;
            Job job=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_TaijutsuTraining"),this);
            job.count=direction; job.playerForced=true;
            return pawn.jobs.TryTakeOrderedJob(job);
        }
        private static readonly Material Wood = SolidColorMaterials.SimpleSolidColorMaterial(new Color(.47f,.29f,.12f));
        private static readonly Material Shade = SolidColorMaterials.SimpleSolidColorMaterial(new Color(.27f,.16f,.07f));
        private static readonly Material Top = SolidColorMaterials.SimpleSolidColorMaterial(new Color(.69f,.49f,.26f));
        private static void Plank(Vector3 pos, Vector2 size, Material mat)
            => Graphics.DrawMesh(MeshPool.GridPlane(size), pos, Quaternion.identity, mat, 0);
        protected override void DrawAt(Vector3 drawLoc, bool flip=false)
        {
            drawLoc.y = AltitudeLayer.Building.AltitudeFor();
            Plank(drawLoc + new Vector3(0,0,-.20f),new Vector2(.68f,.22f),Shade);
            Plank(drawLoc + new Vector3(0,.005f,.23f),new Vector2(.34f,1.05f),Wood);
            Plank(drawLoc + new Vector3(.13f,.01f,.23f),new Vector2(.07f,1.05f),Shade);
            Plank(drawLoc + new Vector3(0,.015f,.48f),new Vector2(.82f,.14f),Wood);
            Plank(drawLoc + new Vector3(0,.02f,.76f),new Vector2(.34f,.13f),Top);
            Plank(drawLoc + new Vector3(-.06f,.025f,.25f),new Vector2(.025f,.74f),Shade);
        }
        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn pawn)
        {
            foreach (var option in base.GetFloatMenuOptions(pawn)) yield return option;
            yield return new FloatMenuOption(NinjaLocalization.T("NTR_Title"), () => DailyTraining.Open(pawn));
            for (int i = 0; i < 3; i++)
            {
                int direction = i;
                bool allowed = TaijutsuUtility.CanTrain(pawn) && DailyTraining.Can(pawn, direction + 1) && pawn.CanReserveAndReach(this, PathEndMode.Touch, Danger.None);
                yield return new FloatMenuOption(NinjaLocalization.T("NAR_BodyTrain", DailyTraining.Label(direction + 1)), allowed ? () =>
                {
                    TryStartTraining(pawn,direction);
                } : (Action)null);
            }
        }
    }
    public class JobGiver_TaijutsuTraining : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn)
        {
            // Old idle references must never bypass the Work tab.
            return null;
        }
    }
    public class JobDriver_TaijutsuTraining : JobDriver
    {
        public override bool IsContinuation(Job other) => other?.def == job.def && other.targetA == job.targetA
            && other.count == job.count && other.workGiverDef == job.workGiverDef;
        public override bool TryMakePreToilReservations(bool errorOnFailed) => pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => NinjaTrainingWork185.ShouldStop(pawn, job));
            this.FailOn(() => pawn.Drafted || pawn.Downed || !DailyTraining.Can(pawn, job.count + 1) || TaijutsuUtility.Get(pawn).stamina <= 0f);
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            Toil train = Toils_General.Wait(10000);
            train.tickAction = () => {
                if (NinjaTrainingRecreation.GainJoy(pawn, job)) return;
                pawn.rotationTracker.FaceTarget(job.targetA);
                if (pawn.IsHashIntervalTick(60)) {
                    pawn.Drawer.Notify_MeleeAttackOn(job.targetA.Thing);
                    FleckMaker.ThrowDustPuff(job.targetA.Thing.DrawPos, pawn.Map, .45f);
                    FleckMaker.Static(job.targetA.Thing.DrawPos, pawn.Map, FleckDefOf.ExplosionFlash, .22f);
                }
            };
            yield return train;
        }
    }
    [StaticConstructorOnStartup]
    public class Gizmo_Stamina : Gizmo
    {
        private readonly HediffComp_Taijutsu comp;
        private static readonly Texture2D Full = SolidColorMaterials.NewSolidColorTexture(new Color(.92f, .65f, .15f));
        private static readonly Texture2D Empty = SolidColorMaterials.NewSolidColorTexture(new Color(.13f, .09f, .03f));
        public Gizmo_Stamina(HediffComp_Taijutsu comp) { this.comp = comp; Order = -98.5f; }
        public override float GetWidth(float maxWidth) => 150f;
        public override GizmoResult GizmoOnGUI(Vector2 pos, float maxWidth, GizmoRenderParms parms)
        {
            Rect box = new Rect(pos.x, pos.y, 150f, 75f); Widgets.DrawWindowBackground(box);
            Text.Font = GameFont.Tiny; Widgets.Label(new Rect(box.x + 7, box.y + 7, 136, 23), NinjaLocalization.T("NAR_Stamina"));
            Rect bar = new Rect(box.x + 7, box.y + 36, 136, 27);
            Widgets.FillableBar(bar, comp.stamina / comp.Maximum, Full, Empty, false);
            Text.Anchor = TextAnchor.MiddleCenter; Text.Font = GameFont.Small;
            Widgets.Label(bar, $"{comp.stamina:0}/{comp.Maximum:0}"); Text.Anchor = TextAnchor.UpperLeft;
            NinjaTooltip167.Region(box, comp.CompTipStringExtra + "\n" + NinjaLocalization.T("NTR_Click"));
            if (Widgets.ButtonInvisible(box)) DailyTraining.Open(comp.parent.pawn);
            return new GizmoResult(GizmoState.Clear);
        }
    }
    public class CompProperties_Taijutsu : CompProperties_AbilityEffect
    {
        public float staminaCost = 15f, damage = 20f;
        public bool dash;
        public CompProperties_Taijutsu() { compClass = typeof(CompAbilityEffect_Taijutsu); }
    }
    public class CompAbilityEffect_Taijutsu : CompAbilityEffect
    {
        public new CompProperties_Taijutsu Props => (CompProperties_Taijutsu)props;
        public float Cost => Props.staminaCost * (TaijutsuUtility.Get(parent.pawn)?.CostFactor ?? 1f);
        public override bool GizmoDisabled(out string reason)
        {
            reason = null;
            if (parent.pawn.Downed || parent.pawn.health.capacities.GetLevel(PawnCapacityDefOf.Moving) < .3f)
            { reason = NinjaLocalization.T("NAR_BodyCannotMove"); return true; }
            if ((TaijutsuUtility.Ensure(parent.pawn)?.stamina ?? 0) < Cost)
            { reason = NinjaLocalization.T("NAR_BodyCost", Cost); return true; }
            return false;
        }
        internal static bool Strikeable(Pawn caster, Thing thing) =>
            caster?.Spawned == true && thing?.Spawned == true && !thing.Destroyed && thing != caster &&
            thing.Map == caster.Map && (thing is Pawn target ? !target.Dead : thing.def.useHitPoints);

        internal static bool WithinReach(Pawn caster, Thing thing, float range)
        {
            float sq=range*range;
            if (thing is Pawn) return caster.Position.DistanceToSquared(thing.Position)<=sq;
            foreach (IntVec3 cell in thing.OccupiedRect())
                if (caster.Position.DistanceToSquared(cell)<=sq) return true;
            return false;
        }

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn caster=parent.pawn;
            return Strikeable(caster,target.Thing) && caster.CanReach(target,PathEndMode.Touch,Danger.Deadly) &&
                (ApproachCasting.CheckingTarget==parent || WithinReach(caster,target.Thing,parent.verb.EffectiveRange+.01f)) && !GizmoDisabled(out _);
        }
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!Valid(target) || !TaijutsuUtility.Ensure(parent.pawn).Spend(Cost)) return;
            Job job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_TaijutsuStrike"), target);
            job.count = Array.IndexOf(TaijutsuUtility.Skills, parent.def.defName);
            bool automatic=ShadowCloneCombatUtility.IsAutomaticJob(parent.pawn.CurJob);
            job.playerForced = !automatic;job.ability=parent;
            if(automatic)job.dutyTag=ShadowCloneCombatUtility.AutomaticJobTag;
            job.locomotionUrgency = LocomotionUrgency.Sprint;
            parent.pawn.jobs.StartJob(job, JobCondition.InterruptForced);
        }
        public void Strike(Pawn victim) => Strike((Thing)victim);

        public void Strike(Thing victim)
        {
            Pawn caster=parent.pawn;
            if (!Strikeable(caster,victim) || !WithinReach(caster,victim,2f)) return;
            int index=Array.IndexOf(TaijutsuUtility.Skills,parent.def.defName);
            int stage=NinjutsuGrowth.Stage(NinjutsuPractice.Value(caster,parent.def.defName));
            caster.Drawer.Notify_MeleeAttackOn(victim);
            TaijutsuVisual.Play(caster,victim,index,stage);
            var body=TaijutsuUtility.Ensure(caster);
            if (body==null) return;
            float damage=Props.damage*(1f+stage*.3f)*body.DamageFactor;
            var victims=new List<Thing>{victim};
            if (index==0)
            {
                float radius=3f+stage*.35f;
                foreach (Pawn other in caster.Map.mapPawns.AllPawnsSpawned)
                    if (other!=victim && Strikeable(caster,other) && other.HostileTo(caster) &&
                        WithinReach(caster,other,radius) && GenSight.LineOfSight(caster.Position,other.Position,caster.Map))
                        victims.Add(other);
            }
            foreach (Thing target in victims)
            {
                if (!Strikeable(caster,target)) continue;
                Vector3 impact=target.DrawPos;
                bool connected=ShadowCloneNinjutsuSafety.Hit(target,new DamageInfo(DamageDefOf.Blunt,damage,.25f+body.ArmorPenetrationBonus,-1,caster))?.totalDamageDealt>0f;
                FleckMaker.ThrowDustPuff(impact,caster.Map,1.2f+stage*.2f);
                FleckMaker.Static(impact,caster.Map,FleckDefOf.ExplosionFlash,1f+stage*.15f);
                if (!connected || !(target is Pawn pawn) || !Strikeable(caster,pawn)) continue;
                pawn.stances?.stunner?.StunFor(index==2?90+stage*15:30,caster);
                if (index==0 || index==1)
                {
                    IntVec3 direction=new IntVec3(Math.Sign(pawn.Position.x-caster.Position.x),0,Math.Sign(pawn.Position.z-caster.Position.z));
                    IntVec3 next=pawn.Position+direction;
                    if (direction!=IntVec3.Zero && next.InBounds(caster.Map) && next.Standable(caster.Map) && next.GetFirstPawn(caster.Map)==null)
                        NinjaKnockbackMovement.Move(pawn,next);
                }
            }            NinjutsuPractice.Record(caster, parent.def.defName);
            TaijutsuUtility.Get(caster).meleeAttacksRemaining = 2;
            caster.skills?.Learn(SkillDefOf.Melee, 12f);
        }
    }
    public class JobDriver_TaijutsuStrike : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed) => true;
        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);
            this.FailOn(() => pawn.Downed || !CompAbilityEffect_Taijutsu.Strikeable(pawn,job.targetA.Thing) || pawn.Position.DistanceTo(job.targetA.Cell)>45f);
            Toil approach = Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            approach.AddPreTickAction(() => { if (job.count == 1 && pawn.IsHashIntervalTick(3))
                { FleckMaker.ThrowDustPuff(pawn.DrawPos, pawn.Map, .7f);
                  WindFlowVisual.Fleck("NS_WindFlowAir", pawn.DrawPos, (pawn.DrawPos - job.targetA.Thing.DrawPos).normalized, pawn.Map, .75f, .75f); } });
            yield return approach;
            // Barrage unfolds over several ticks; all state lives in the saved job/toils.
            int strikes = job.count == 3 ? 3 + NinjutsuGrowth.Stage(NinjutsuPractice.Value(pawn, TaijutsuUtility.Skills[3])) : 1;
            for (int i = 0; i < strikes - 1; i++)
            {
                Toil hit = ToilMaker.MakeToil(); hit.defaultCompleteMode = ToilCompleteMode.Instant;
                hit.initAction=() =>
                {
                    Thing target=job.targetA.Thing;
                    if (!CompAbilityEffect_Taijutsu.Strikeable(pawn,target) || !CompAbilityEffect_Taijutsu.WithinReach(pawn,target,2f)) return;
                    Vector3 impact=target.DrawPos;
                    pawn.Drawer.Notify_MeleeAttackOn(target);
                    TaijutsuVisual.Play(pawn,target,3,0);
                    var body=TaijutsuUtility.Get(pawn);
                    ShadowCloneNinjutsuSafety.Hit(target,new DamageInfo(DamageDefOf.Blunt,
                        4.5f*(body?.DamageFactor??1f),.15f+(body?.ArmorPenetrationBonus??0f),-1,pawn));
                    FleckMaker.ThrowDustPuff(impact,pawn.Map,.6f);
                };
                yield return hit; yield return Toils_General.Wait(Mathf.Max(1, Mathf.RoundToInt(8f / (TaijutsuUtility.Get(pawn)?.AttackSpeedFactor ?? 1f))));
            }
            Toil finish = ToilMaker.MakeToil(); finish.defaultCompleteMode = ToilCompleteMode.Instant;
            finish.initAction = () => pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed(TaijutsuUtility.Skills[Mathf.Clamp(job.count, 0, 3)]))
                ?.comps.OfType<CompAbilityEffect_Taijutsu>().FirstOrDefault()?.Strike(job.targetA.Thing);
            yield return finish;
        }
    }
    [HarmonyPatch(typeof(Pawn_MeleeVerbs), nameof(Pawn_MeleeVerbs.TryMeleeAttack))]
    public static class TaijutsuMeleeFollowupPatch
    {
        private static readonly AccessTools.FieldRef<Pawn_MeleeVerbs, Pawn> Owner =
            AccessTools.FieldRefAccess<Pawn_MeleeVerbs, Pawn>("pawn");
        public static void Postfix(Pawn_MeleeVerbs __instance, bool __result)
        {
            var body = TaijutsuUtility.Get(Owner(__instance));
            if (__result && body != null && body.meleeAttacksRemaining > 0) body.meleeAttacksRemaining--;
        }
    }
    [HarmonyPatch(typeof(StatExtension), nameof(StatExtension.GetStatValue))]
    public static class TaijutsuDashSpeedPatch
    {
        public static void Postfix(Thing thing, StatDef stat, ref float __result)
        {
            if (!(thing is Pawn pawn)) return;
            var comp = TaijutsuUtility.Get(pawn);
            if (comp == null) return;
            if (stat == StatDefOf.MeleeDamageFactor) __result *= comp.DamageFactor;
            if (stat == StatDefOf.MeleeCooldownFactor) __result /= comp.AttackSpeedFactor;
            if (stat == StatDefOf.MeleeDodgeChance) __result = Mathf.Min(.95f, __result + comp.DodgeBonus);
            if (stat == StatDefOf.MoveSpeed) __result *= comp.WalkSpeedFactor;
            if (stat == StatDefOf.MoveSpeed && pawn.CurJob?.def.defName == "NS_TaijutsuStrike" && pawn.CurJob.count == 1)
                __result *= 3f * comp.AgilityFactor;
        }
    }
    [HarmonyPatch(typeof(Verb), "get_EffectiveRange")]
    public static class TaijutsuAgilityRangePatch
    {
        public static void Postfix(Verb __instance, ref float __result)
        { if (__instance is Verb_CastAbility cast && cast.Ability?.def.defName == "NS_DynamicEntry")
            __result *= TaijutsuUtility.Get(cast.Ability.pawn)?.AgilityFactor ?? 1f; }
    }
}
