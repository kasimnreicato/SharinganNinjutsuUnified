using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    [StaticConstructorOnStartup]
    public static class Bootstrap
    {
        static Bootstrap()
        {
            PatchStartup193.Apply(new Harmony("KasiNotFound.NinjutsuSystem"), typeof(Bootstrap).Assembly);
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                UniqueTailedBeastSealProvider.Register();
                NinjutsuBalance.ConfigureAllCooldowns();
                ScrollText214.ApplyRankedNames();
                Log.Message("[NinjutsuSystem] Save folder: " + GenFilePaths.SaveDataFolderPath);
            });
        }
    }

    public class HediffCompProperties_Chakra : HediffCompProperties
    { public HediffCompProperties_Chakra() { compClass = typeof(HediffComp_Chakra); } }

    public class HediffComp_Chakra : HediffComp
    {
        public float chakra;
        public float naturalEnergy;
        private int nature=-1;
        private Dictionary<string,float> learning = new Dictionary<string,float>();
        private Dictionary<string,int> masteryUses = new Dictionary<string,int>();
        private float trainingPoints;
        private float trainedCapacity;
        private double trainedCapacityRemainder;
        public float sealControl, natureMastery;
        private double sealResidue, natureResidue;
        private float genjutsuTraining;
        private double genjutsuResidue;
        public float GenjutsuTraining => genjutsuTraining;
        private float knowledgeTraining;
        private double knowledgeResidue;
        public float KnowledgeTraining => knowledgeTraining;
        private float legacyChakraCapacity;
        public float LegacyChakraCapacity => legacyChakraCapacity;

        public void AddNinjutsuTraining(double points)
        {
            if (points > 0d && !double.IsInfinity(points))
                AccumulateTraining(ref natureMastery, ref natureResidue, points);
        }

        public void EnsureNinjutsuLevel(float level)
        {
            float points = Mathf.Clamp(level, 0f, NinjaAttributes.MaxLevel) * NinjaAttributes.PointsPerLevel;
            if (natureMastery < points)
                AddNinjutsuTraining(points - (double)natureMastery - natureResidue);
        }

        internal void ImportLegacyControl(int level, float experience)
        {
            if (level <= 0 && experience <= 0f) return;
            legacyChakraCapacity = 50f * Mathf.Max(0, level);
            EnsureNinjutsuLevel(level);
            if (experience > 0f)
                AddNinjutsuTraining(Mathf.Min(experience, 12499f) / 500d);
        }

        public void SetKnowledgeLevel(float level)
        {
            knowledgeTraining = Mathf.Clamp(level, 0f, NinjaAttributes.MaxLevel) * NinjaAttributes.PointsPerLevel;
            knowledgeResidue = 0d;
        }
        public int trainingBranch;
        private int trainingTicksToday;
        private int lastTrainingDay = -1;
        private float legacyMeridianExperience;
        private int ninjutsuUses;
        private int ninjaRank;
        private int ninjaCareerStartTick=-1;
        private float legacyRankCapacityBonus;
        private bool rankCapacityMigrated;
        public float IntellectualFactor => Mathf.Clamp01(parent.pawn.skills.GetSkill(SkillDefOf.Intellectual).Level/20f);
        public float ExperienceFactor
        {
            get
            {
                var skills=parent.pawn.skills.skills;long sum=0;
                for(int i=0;i<skills.Count;i++)sum+=skills[i].Level;
                if(skills.Count==0)throw new System.InvalidOperationException("Sequence contains no elements");
                return Mathf.Clamp01((float)((double)sum/skills.Count)/20f);
            }
        }
        public float TrainingFactor => Mathf.Clamp01(trainingPoints/25000f);
        public float UsageFactor => Mathf.Clamp01(ninjutsuUses/100f);
        public float GrowthFactor => IntellectualFactor*.2f+ExperienceFactor*.3f+TrainingFactor*.3f+UsageFactor*.2f;
        public NinjaRank Rank=>(NinjaRank)Mathf.Clamp(ninjaRank,0,4);
        public float TrainedCapacity => trainedCapacity;
        public int TrainingTicksToday => lastTrainingDay == Find.TickManager.TicksGame / 60000 ? trainingTicksToday : 0;
        public float TrainedToday { get { var b = DailyTraining.Body(parent.pawn); b.PrepareTraining(); return (float)(b.dailySpent[0] + b.dailySpent[4] + b.dailySpent[5] + b.dailySpent[DailyTraining.Genjutsu] + b.dailySpent[DailyTraining.Knowledge]); } }
        private float BaseCapacity => (100f + 300f*GrowthFactor)*NinjutsuBalance.S.chakraCapacity;
        public float LegacyCapacityBonus { get { MigrateLegacyRankCapacity(); return legacyRankCapacityBonus; } }
        public float OcularCapacityBonus => OcularChakraCapacity.Bonus(parent?.pawn);
        public float Maximum { get { LegacyChakraControlMigration.Apply(this); var edo=EdoTenseiUtility.Comp(parent?.pawn);if(edo?.OriginalCapacity>=0)return edo.OriginalCapacity;MigrateLegacyRankCapacity(); return (BaseCapacity + trainedCapacity + legacyRankCapacityBonus + OcularCapacityBonus + NinjaBloodlines.CapacityBonus(parent?.pawn) + legacyChakraCapacity)*NinjaRules214.CapacityFactor(parent?.pawn); } }
        // Preserve the capacity already earned in older saves as a fixed bonus.
        // Rank no longer controls future growth, learning or promotions.
        public void MigrateLegacyRankCapacity()
        {
            if(rankCapacityMigrated || parent?.pawn?.skills == null)return;
            float[] oldMultipliers={1f,1.25f,1.6f,2.1f,3f};
            legacyRankCapacityBonus=Mathf.Max(0f,BaseCapacity*(oldMultipliers[Mathf.Clamp(ninjaRank,0,4)]-1f));
            rankCapacityMigrated=true;
        }
        public float NaturalEnergyMaximum => Maximum * 0.5f;
        private const float RoutineRecoveryFactor = 0.25f;

        private static bool UsesRoutineRecovery(Pawn pawn) =>
            !CloneTacticsPolicy.IsClone(pawn) && Puppets227.Profile(pawn) == null;

        private static float CurrentRecoveryFactor(Pawn pawn)
        {
            if (pawn.CurJob?.def == JobDefOf.LayDown || NinjaBloodlines.RecoveryFactor(pawn) > 1f)
                return 1f;
            if (pawn.Spawned && !pawn.Drafted && !pawn.Downed && !pawn.InMentalState &&
                !ShadowCloneCombatUtility.IsCombatJob(pawn.CurJob) && UsesRoutineRecovery(pawn))
                return RoutineRecoveryFactor;
            return 0f;
        }

        public float RecoveryPerDay => (90f + parent.pawn.GetStatValue(StatDefOf.PsychicSensitivity) * 30f)*NinjutsuBalance.S.chakraRecovery*NinjaBloodlines.RecoveryFactor(parent.pawn)*NinjaResearch156.Recovery(parent.pawn)*Mokuton.RecoveryFactor(parent.pawn)*(ChakraUtility.IsFullySealed(parent.pawn)?0f:1f);
        public override string CompLabelInBracketsExtra => $"{chakra:0}/{Maximum:0}";
        public ChakraNature LegacyNature=>(ChakraNature)Mathf.Clamp(nature,0,4);
        public ChakraNature Nature=>(ChakraNature)(ChakraAffinityUtility.Get(parent.pawn)?.primary??nature);
        public override string CompTipStringExtra => NinjaLocalization.T("NCT_Reservoir",chakra,Maximum,RecoveryPerDay)+(NinjaBloodlines.RecoveryFactor(parent.pawn)<=1f&&UsesRoutineRecovery(parent.pawn)?"\n"+NinjaLocalization.T("NS_RoutineChakraRecovery235",RecoveryPerDay*RoutineRecoveryFactor):"")+"\n"+ChakraTrainingRules.Summary(parent.pawn)+"\n"+DailyTraining.Summary(parent.pawn)+(NinjaRules214.ForeignEye(parent.pawn)?"\n"+NinjaLocalization.T("NE214_ForeignEyeHelp"):"");
        private string MasterySummary(){IEnumerable<Ability> abilities=parent.pawn.abilities?.AllAbilitiesForReading??Enumerable.Empty<Ability>();string text=string.Join("\n",abilities.Where(a=>a.def.defName.StartsWith("NS_")).OrderBy(a=>a.def.label).Select(a=>$"  {a.def.LabelCap}：{MasteryRank(a.def.defName)} {Mastery(a.def.defName)*100f:0}%"));return string.IsNullOrEmpty(text)?NinjutsuSystem.NinjaLocalization.T("NAR_F96BF459D073"):text;}
        public string MasteryRank(string ability)=>MasteryUtility.Rank(Mastery(ability));
        public float NinjaCareerDays=>0f;
        public int MasteryCount(float threshold){HashSet<string> known=new HashSet<string>((parent.pawn.abilities?.AllAbilitiesForReading??Enumerable.Empty<Ability>()).Select(a=>a.def.defName));return NinjutsuLearning.All.Count(name=>known.Contains(name)&&Mastery(name)>=threshold);}
        public void SetRank(NinjaRank rank) { }
        public override void CompPostPostAdd(DamageInfo? dinfo) { base.CompPostPostAdd(dinfo);if(nature<0)nature=Rand.RangeInclusive(0,4);rankCapacityMigrated=true;chakra=Maximum; }
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            float maximum=Maximum;
            if(EdoTenseiUtility.InfiniteChakra(parent.pawn)){chakra=maximum;naturalEnergy=maximum*.5f;return;}
            chakra = Mathf.Min(chakra, maximum);
            if (chakra < maximum && parent.pawn.IsHashIntervalTick(60))
            {
                float recovery = CurrentRecoveryFactor(parent.pawn);
                if (recovery > 0f)
                    chakra = Mathf.Min(maximum, chakra + RecoveryPerDay * recovery / 1000f);
            }
            ChakraMeridian.TrainTick(this);
            if(parent.pawn.IsHashIntervalTick(120))ChakraUtility.UpdateExhaustion(parent.pawn,this);
        }
        public float Spend(float value) { if(EdoTenseiUtility.InfiniteChakra(parent.pawn))return Mathf.Max(0f,value);float used=Mathf.Min(chakra,Mathf.Max(0f,value));chakra-=used;return used; }
        public float Learn(string ability,float value) { value*=NinjutsuBalance.S.learningSpeed*MentorTraining175.Talent(parent.pawn)*NinjaBloodlines.ElementalLearningFactor(parent.pawn);learning.TryGetValue(ability,out float old);trainingPoints+=Mathf.Max(0f,value);if(!ChakraAffinityUtility.IsTaijutsu(ability))AddNinjutsuTraining(value*.0004d);return learning[ability]=old+value; }
        public void RecordUse(string ability){if(ability=="NS_OdamaRasengan")ability="NS_Rasengan";ninjutsuUses=NinjutsuPractice.Increment(ninjutsuUses);masteryUses.TryGetValue(ability,out int count);masteryUses[ability]=NinjutsuPractice.Increment(count);ChakraAffinityUtility.Get(parent.pawn)?.RecordUse(ability);if(ability=="NS_Rasengan")RasenganMastery.Sync(parent.pawn);}
        public void TrainCapacityTick() => TrainBranchTick(0);
        public void TrainBranchTick(int category)
        {
            if (!DailyTraining.ChakraCategory(category) ||
                category == DailyTraining.Knowledge && knowledgeTraining >= NinjaAttributes.MaxLevel * NinjaAttributes.PointsPerLevel) return;
            int today=Find.TickManager.TicksGame/60000;
            if(lastTrainingDay!=today){lastTrainingDay=today;trainingTicksToday=0;}
            double request = .001d * NinjaResearch156.TrainingSpeed(parent.pawn, false);
            if (category == DailyTraining.Knowledge)
                request = System.Math.Min(request, NinjaAttributes.MaxLevel * NinjaAttributes.PointsPerLevel - knowledgeTraining - knowledgeResidue);
            double gain = DailyTraining.Body(parent.pawn).SpendTraining(category, request);
            if(gain<=0)return;
            trainingTicksToday++;
            if(category==0)AccumulateTraining(ref trainedCapacity,ref trainedCapacityRemainder,gain);
            else if(category==4)AccumulateTraining(ref sealControl,ref sealResidue,gain);
            else if (category == DailyTraining.Genjutsu) AccumulateTraining(ref genjutsuTraining, ref genjutsuResidue, gain);
            else if (category == DailyTraining.Knowledge) AccumulateTraining(ref knowledgeTraining, ref knowledgeResidue, gain);
            else {AccumulateTraining(ref natureMastery,ref natureResidue,gain);var affinity=ChakraAffinityUtility.Get(parent.pawn);if(affinity?.trainingNature>=0)affinity.Study((ChakraNature)affinity.trainingNature,(float)(gain*1000d));}
        }
        private static void AccumulateTraining(ref float value,ref double residue,double gain)
        { double exact=value+residue+gain;value=(float)exact;residue=exact-value; }
        public float Mastery(string ability){if(ability=="NS_OdamaRasengan")ability="NS_Rasengan";masteryUses.TryGetValue(ability,out int count);return NinjutsuPractice.FromUses(count,NinjutsuBalance.S.masterySpeed);}
        internal void DebugMaster(string ability){masteryUses[ability=="NS_OdamaRasengan"?"NS_Rasengan":ability]=int.MaxValue;}
        internal void DebugLearn(string ability){learning[ability]=Mathf.Max(Progress(ability),1000000f);}
        internal void DebugCapacity(float value)
        {
            if(float.IsNaN(value)||float.IsInfinity(value))return;float old=trainedCapacity;
            trainedCapacity=Mathf.Clamp(value,0,10000000f);trainedCapacityRemainder=0;
            var edo=EdoTenseiUtility.Comp(parent?.pawn);
            if(edo?.OriginalCapacity>=0)edo.SetCapacity(Mathf.Max(0,edo.OriginalCapacity+trainedCapacity-old));
            chakra=Mathf.Min(chakra,Maximum);
        }
        public float Progress(string ability) { learning.TryGetValue(ability,out float value);return value; }
        internal void ReadCloneTraining(double[] points)
        {
            points[0]=trainedCapacity+trainedCapacityRemainder;
            points[4]=sealControl+sealResidue;points[5]=natureMastery+natureResidue;
            points[DailyTraining.Genjutsu]=genjutsuTraining+genjutsuResidue;
            points[DailyTraining.Knowledge]=knowledgeTraining+knowledgeResidue;
        }
        internal void ReceiveCloneTraining(double[] points)
        {
            AccumulateTraining(ref trainedCapacity,ref trainedCapacityRemainder,points[0]);
            AccumulateTraining(ref sealControl,ref sealResidue,points[4]);
            AccumulateTraining(ref natureMastery,ref natureResidue,points[5]);
            AccumulateTraining(ref genjutsuTraining,ref genjutsuResidue,points[DailyTraining.Genjutsu]);
            double knowledge=Math.Min(points[DailyTraining.Knowledge],Math.Max(0,NinjaAttributes.MaxLevel*NinjaAttributes.PointsPerLevel-knowledgeTraining-knowledgeResidue));
            AccumulateTraining(ref knowledgeTraining,ref knowledgeResidue,knowledge);
        }
        // 六道只同步知识，不重填查克拉，不共享字典或冷却实例。
        public void CopyPuppetKnowledge227(HediffComp_Chakra source)
        {
            if(source==null||ReferenceEquals(source,this))return;
            nature=source.nature;sealControl=source.sealControl;natureMastery=source.natureMastery;
            genjutsuTraining = source.genjutsuTraining;
            genjutsuResidue = source.genjutsuResidue;
            knowledgeTraining = source.knowledgeTraining;
            knowledgeResidue = source.knowledgeResidue;
            masteryUses.Clear();foreach(var pair in source.masteryUses)masteryUses[pair.Key]=pair.Value;
            learning.Clear();foreach(var pair in source.learning)learning[pair.Key]=pair.Value;
        }
        // 木分身继承修炼进度，但字典必须独立，避免分身施法改变本体的数据。
        public void CopyForWoodClone(HediffComp_Chakra source)
        {
            if (source == null) return;
            chakra = source.chakra;
            naturalEnergy = source.naturalEnergy;
            nature = source.nature;
            learning = new Dictionary<string, float>(source.learning ?? new Dictionary<string, float>());
            masteryUses = new Dictionary<string, int>(source.masteryUses ?? new Dictionary<string, int>());
            trainingPoints = source.trainingPoints;
            trainedCapacity = source.trainedCapacity;
            legacyChakraCapacity = source.legacyChakraCapacity;
            trainedCapacityRemainder = source.trainedCapacityRemainder;
            sealControl=source.sealControl;natureMastery=source.natureMastery;sealResidue=source.sealResidue;natureResidue=source.natureResidue;trainingBranch=source.trainingBranch;
            genjutsuTraining = source.genjutsuTraining;
            genjutsuResidue = source.genjutsuResidue;
            knowledgeTraining = source.knowledgeTraining;
            knowledgeResidue = source.knowledgeResidue;
            trainingTicksToday = source.trainingTicksToday;
            lastTrainingDay = source.lastTrainingDay;
            ninjutsuUses = source.ninjutsuUses;
            ninjaRank = source.ninjaRank;
            ninjaCareerStartTick = source.ninjaCareerStartTick;
            source.MigrateLegacyRankCapacity();
            legacyRankCapacityBonus = source.legacyRankCapacityBonus;
            rankCapacityMigrated = source.rankCapacityMigrated;
        }
        public override void CompExposeData()
        {
            base.CompExposeData();
            if (Scribe.mode == LoadSaveMode.Saving || Scribe.mode == LoadSaveMode.PostLoadInit)
                LegacyChakraControlMigration.Apply(this);
            Scribe_Values.Look(ref chakra,"chakra",0f);
            Scribe_Values.Look(ref naturalEnergy,"naturalEnergy",0f);
            Scribe_Values.Look(ref nature,"chakraNature",-1);if(Scribe.mode==LoadSaveMode.PostLoadInit&&nature<0)nature=Rand.RangeInclusive(0,4);
            Scribe_Values.Look(ref trainingPoints,"chakraTrainingPoints",0f);
            Scribe_Values.Look(ref trainedCapacity,"chakraTrainedCapacity",0f);
            // The original float key remains readable by old saves. This new
            // double stores only its rounding residue, defaulting to zero.
            Scribe_Values.Look(ref trainedCapacityRemainder,"chakraTrainedCapacityRemainder",0d);
            Scribe_Values.Look(ref sealControl,"chakraSealControl",0f);Scribe_Values.Look(ref natureMastery,"chakraNatureMastery",0f);
            Scribe_Values.Look(ref sealResidue,"chakraSealResidue",0d);Scribe_Values.Look(ref natureResidue,"chakraNatureResidue",0d);
            Scribe_Values.Look(ref genjutsuTraining, "genjutsuTraining");
            Scribe_Values.Look(ref genjutsuResidue, "genjutsuTrainingResidue");
            Scribe_Values.Look(ref knowledgeTraining, "ninjaKnowledgeTraining");
            Scribe_Values.Look(ref legacyChakraCapacity, "legacyChakraCapacity");
            Scribe_Values.Look(ref knowledgeResidue, "ninjaKnowledgeResidue");
            Scribe_Values.Look(ref trainingBranch,"chakraTrainingBranch",0);
            Scribe_Values.Look(ref trainingTicksToday,"chakraTrainingTicksToday",0);
            Scribe_Values.Look(ref lastTrainingDay,"chakraLastTrainingDay",-1);
            Scribe_Values.Look(ref legacyMeridianExperience,"chakraMeridianExperience",0f);
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&trainedCapacity<=0f&&legacyMeridianExperience>0f)trainedCapacity=legacyMeridianExperience/50f;
            Scribe_Values.Look(ref ninjutsuUses,"ninjutsuUses",0);
            Scribe_Values.Look(ref ninjaRank,"ninjaRank",0);Scribe_Values.Look(ref ninjaCareerStartTick,"ninjaCareerStartTick",-1);
            Scribe_Values.Look(ref legacyRankCapacityBonus,"legacyRankCapacityBonus",0f);
            Scribe_Values.Look(ref rankCapacityMigrated,"rankCapacityMigrated",false);
            Scribe_Collections.Look(ref masteryUses,"ninjutsuMasteryUses",LookMode.Value,LookMode.Value);
            Scribe_Collections.Look(ref learning,"ninjutsuLearning",LookMode.Value,LookMode.Value);
            if(Scribe.mode==LoadSaveMode.PostLoadInit && learning==null)learning=new Dictionary<string,float>();
            if(Scribe.mode==LoadSaveMode.PostLoadInit && masteryUses==null)masteryUses=new Dictionary<string,int>();
            if(Scribe.mode==LoadSaveMode.PostLoadInit){MigrateLegacyRankCapacity();if(!DailyTraining.ChakraCategory(trainingBranch))trainingBranch=0;}
        }
    }

    public static class ChakraUtility
    {
        public static HediffComp_Chakra Comp(Pawn pawn)
        {
            List<Hediff> hediffs=pawn?.health?.hediffSet?.hediffs;
            if(hediffs==null)return null;
            for(int i=0;i<hediffs.Count;i++)
            {
                HediffComp_Chakra comp=hediffs[i].TryGetComp<HediffComp_Chakra>();
                if(comp!=null)return comp;
            }
            return null;
        }
        public static void Ensure(Pawn pawn)
        {
            if(pawn?.RaceProps?.Humanlike!=true||pawn.health?.hediffSet==null)return;
            var affinity=ChakraAffinityUtility.Ensure(pawn);
            if(affinity==null||affinity.HasNoChakra)
            {
                foreach(Hediff h in pawn.health.hediffSet.hediffs.Where(h=>h.def.defName=="NS_ChakraSystem"||h.def.defName=="NS_ChakraExhaustion").ToList())pawn.health.RemoveHediff(h);
                return;
            }
            HediffDef def=DefDatabase<HediffDef>.GetNamedSilentFail("NS_ChakraSystem");
            if(def!=null&&Comp(pawn)==null)pawn.health.AddHediff(def);
        }
        private static HediffDef hyugaSealDef;
        public static bool IsFullySealed(Pawn pawn)
        {
            var set = pawn?.health?.hediffSet;
            if (set == null) return false;
            var seal = hyugaSealDef ?? (hyugaSealDef = DefDatabase<HediffDef>.GetNamedSilentFail("SC_HyugaSealedPoints"));
            return seal != null && set.HasHediff(seal);
        }

        public static HediffComp_Chakra PaymentComp(Pawn pawn) => Comp(Puppets227.ResourceOwner(pawn));
        public static float AvailableFocus(Pawn pawn)
        {
            if (IsFullySealed(pawn)) return 0f;
            Pawn payer = Puppets227.ResourceOwner(pawn);
            float divisor = 100f*Mathf.Max(.01f,NinjutsuBalance.S.chakraCost);
            if (payer != pawn) return IsFullySealed(payer) ? 0f : Mathf.Max(0f, Comp(payer)?.chakra ?? 0f)/divisor;
            return EdoTenseiUtility.InfiniteChakra(pawn)?float.MaxValue/100f:((Comp(pawn)?.chakra??0f)+JinchurikiHost.Available(pawn))/divisor;
        }
        public static float AvailableChakra(Pawn pawn)
        {
            if (IsFullySealed(pawn)) return 0f;
            Pawn payer = Puppets227.ResourceOwner(pawn);
            if (payer != pawn) return IsFullySealed(payer) ? 0f : Mathf.Max(0f, Comp(payer)?.chakra ?? 0f);
            return EdoTenseiUtility.InfiniteChakra(pawn)?float.MaxValue/100f:Mathf.Max(0,Comp(pawn)?.chakra??0)+JinchurikiHost.Available(pawn);
        }
        // Raw upkeep and shields already apply their own cost scaling.
        public static float SpendChakra(Pawn pawn,float amount)
        {
            if (IsFullySealed(pawn)) return 0f;
            if(amount<=0||float.IsNaN(amount)||float.IsInfinity(amount))return 0;
            Pawn payer = Puppets227.ResourceOwner(pawn);
            if (payer != pawn) return IsFullySealed(payer) ? 0f : Comp(payer)?.Spend(amount) ?? 0f;
            if(EdoTenseiUtility.InfiniteChakra(pawn))return amount;
            float used=JinchurikiHost.SpendAvailable(pawn,amount);return used+(Comp(pawn)?.Spend(Mathf.Max(0,amount-used))??0);
        }
        public static float SpendFocus(Pawn pawn,float focus)
        {
            if (IsFullySealed(pawn)) return 0f;
            if(!Puppets227.IsSixPaths(pawn)&&EdoTenseiUtility.InfiniteChakra(pawn))return Mathf.Max(0f,focus);
            float wanted=Mathf.Max(0,focus*100f*NinjutsuBalance.S.chakraCost);
            return SpendChakra(pawn,wanted)/(100f*Mathf.Max(.01f,NinjutsuBalance.S.chakraCost));
        }
        public static bool TrySpend(Pawn pawn,float amount)
        {
            if (IsFullySealed(pawn)) return false;
            if(amount<0||float.IsNaN(amount)||float.IsInfinity(amount))return false;
            Pawn payer = Puppets227.ResourceOwner(pawn);
            if (payer != pawn)
            {
                float cost = CostWithMinimum(amount);
                var pool = Comp(payer);
                if (IsFullySealed(payer) || !PersonalCanPay(pool, cost)) return false;
                pool.Spend(cost);
                return true;
            }
            if(EdoTenseiUtility.InfiniteChakra(pawn))return true;
            amount*=NinjutsuBalance.S.chakraCost;if(JinchurikiHost.Cover(pawn,amount))return true;HediffComp_Chakra comp=Comp(pawn);if(comp==null)return false;if(comp.chakra+0.001f>=amount){comp.Spend(amount);SageModeUtility.SpendNaturalEnergyForNinjutsu(pawn,amount);return true;}
            float shortage=amount-comp.chakra-JinchurikiHost.Available(pawn);if(NinjutsuBalance.S.allowOverdraw&&shortage<=comp.Maximum*NinjutsuBalance.S.overdrawLimit){JinchurikiHost.SpendAvailable(pawn,amount);comp.chakra=0f;HediffDef def=DefDatabase<HediffDef>.GetNamedSilentFail("NS_ChakraExhaustion");if(def!=null){Hediff h=pawn.health.hediffSet.GetFirstHediffOfDef(def)??pawn.health.AddHediff(def);h.Severity=Mathf.Clamp01(h.Severity+shortage/Mathf.Max(1f,comp.Maximum)*ChakraTrainingRules.RecoilFactor(pawn));}SageModeUtility.SpendNaturalEnergyForNinjutsu(pawn,amount);return true;}
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_F6F9E91F7FAD", amount),pawn,MessageTypeDefOf.RejectInput,false);return false;
        }
        public static bool CanPayWithoutOverdraw(Pawn pawn,float amount)
        {
            if (IsFullySealed(pawn)) return false;
            if(pawn==null||amount<0||float.IsNaN(amount)||float.IsInfinity(amount))return false;
            Pawn payer = Puppets227.ResourceOwner(pawn);
            if (payer != pawn) return !IsFullySealed(payer) && PersonalCanPay(Comp(payer), CostWithMinimum(amount));
            if(EdoTenseiUtility.InfiniteChakra(pawn))return true;
            amount*=NinjutsuBalance.S.chakraCost;
            if(amount<0||float.IsNaN(amount)||float.IsInfinity(amount))return false;
            HediffComp_Chakra chakra=Comp(pawn);
            return JinchurikiHost.CanCover(pawn,amount)||chakra!=null&&chakra.chakra+.001f>=amount;
        }
        public static float CostWithMinimum(float amount,float minimumCost=0f)
        {
            if(amount<0||minimumCost<0||float.IsNaN(amount)||float.IsInfinity(amount)||
                float.IsNaN(minimumCost)||float.IsInfinity(minimumCost))return float.NaN;
            float cost=amount*NinjutsuBalance.S.chakraCost;
            return cost<0||float.IsNaN(cost)||float.IsInfinity(cost)?float.NaN:Mathf.Max(minimumCost,cost);
        }
        // Optional automation can reserve personal chakra without changing the
        // ordinary/manual casting and overdraw policy. Borrowing may pay first,
        // but may never hide a personal pool already below the retained amount.
        public static bool CanPayWithReserve(Pawn pawn,float amount,float reserveFraction,float minimumCost=0f)
        {
            if (IsFullySealed(pawn)) return false;
            float cost=CostWithMinimum(amount,minimumCost);
            if(pawn==null||float.IsNaN(cost)||float.IsNaN(reserveFraction)||float.IsInfinity(reserveFraction))return false;
            Pawn payer = Puppets227.ResourceOwner(pawn);
            if(IsFullySealed(payer))return false;
            if(payer==pawn&&EdoTenseiUtility.InfiniteChakra(pawn))return true;
            HediffComp_Chakra chakra=Comp(payer);if(chakra==null)return false;
            float reserve=chakra.Maximum*Mathf.Clamp01(reserveFraction);
            if(chakra.chakra<reserve)return false;
            float personalCost=payer==pawn?JinchurikiHost.PersonalCost(pawn,cost):cost;
            return chakra.chakra-personalCost+.0001f>=reserve;
        }
        public static bool TrySpendWithReserve(Pawn pawn,float amount,float reserveFraction,float minimumCost=0f)
        {
            if(!CanPayWithReserve(pawn,amount,reserveFraction,minimumCost))return false;
            float cost=CostWithMinimum(amount,minimumCost);
            Pawn payer = Puppets227.ResourceOwner(pawn);
            if (payer != pawn)
            {
                Comp(payer).Spend(cost);
                return true;
            }
            if(EdoTenseiUtility.InfiniteChakra(pawn))return true;
            if(JinchurikiHost.Cover(pawn,cost))return true;
            Comp(pawn).Spend(cost);
            SageModeUtility.SpendNaturalEnergyForNinjutsu(pawn,cost);
            return true;
        }
        private static bool PersonalCanPay(HediffComp_Chakra pool, float cost) =>
            pool != null && !float.IsNaN(cost) && pool.chakra >= cost;
        public static bool CanPay(Pawn pawn,float amount)
        {
            if (IsFullySealed(pawn)) return false;
            if(amount<0||float.IsNaN(amount)||float.IsInfinity(amount))return false;
            Pawn payer = Puppets227.ResourceOwner(pawn);
            if(payer!=pawn)return !IsFullySealed(payer)&&PersonalCanPay(Comp(payer),CostWithMinimum(amount));
            if(EdoTenseiUtility.InfiniteChakra(pawn))return true;HediffComp_Chakra c=Comp(pawn);amount*=NinjutsuBalance.S.chakraCost;return JinchurikiHost.CanCover(pawn,amount)||c!=null&&(c.chakra>=amount||(NinjutsuBalance.S.allowOverdraw&&c.chakra+JinchurikiHost.Available(pawn)+c.Maximum*NinjutsuBalance.S.overdrawLimit>=amount));
        }
        public static void UpdateExhaustion(Pawn pawn,HediffComp_Chakra c){HediffDef d=DefDatabase<HediffDef>.GetNamedSilentFail("NS_ChakraExhaustion");if(d==null)return;Hediff h=pawn.health.hediffSet.GetFirstHediffOfDef(d);if(c.chakra/c.Maximum<.1f){if(h==null)h=pawn.health.AddHediff(d);h.Severity=Mathf.Max(h.Severity,.25f);}else if(h!=null){h.Severity-=.02f*ChakraTrainingRules.ExhaustionRecovery(pawn);if(h.Severity<=.01f)pawn.health.RemoveHediff(h);}}
    }

    public static class NinjutsuCastState
    {
        private const int InterruptTicks = 15;
        private sealed class DamageStamp { internal int Tick; }
        // Readying an older save recreates pawns with the same persistent IDs.
        // Only the live pawn owns its transient interruption window.
        private static readonly ConditionalWeakTable<Pawn, DamageStamp> LastDamage = new ConditionalWeakTable<Pawn, DamageStamp>();
        public static void MarkDamaged(Pawn pawn)
        {
            if(pawn==null)return;
            string ability=NinjutsuCastFeedback.CurrentAbility(pawn)??((pawn.stances?.curStance as Stance_Warmup)?.verb as Verb_CastAbility)?.Ability?.def?.defName;
            var affinity=ChakraAffinityUtility.Get(pawn);
            float chance=affinity!=null&&NatureUtility.TryNatureOf(ability,out ChakraNature n)?
                ChakraAffinityRules.InterruptChance(affinity.innate.Contains((int)n),affinity.acquired.IndexOf((int)n),affinity.Practice(n)):1f;
            if(ChakraTrainingRules.ComplexStable(pawn,ability))chance=0f;
            else if(ChakraTrainingRules.Applies(ability))chance*=ChakraTrainingRules.InterruptFactor(pawn);
            if(!Rand.Chance(chance))return;
            ForceInterrupt(pawn);
        }

        public static void ForceInterrupt(Pawn pawn)
        {
            var timer = Find.TickManager;
            if (pawn == null || timer == null) return;
            LastDamage.GetValue(pawn, _ => new DamageStamp()).Tick = timer.TicksGame;
        }

        public static bool Interrupted(Pawn pawn)
        {
            if (pawn == null || pawn.Downed || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Consciousness))
                return true;
            var timer = Find.TickManager;
            if (timer == null || !LastDamage.TryGetValue(pawn, out DamageStamp damage))
                return false;

            int age = timer.TicksGame - damage.Tick;
            if (age >= 0 && age <= InterruptTicks) return true;
            LastDamage.Remove(pawn);
            return false;
        }
    }

    public static class NinjutsuCastFeedback
    {
        private class CastInfo { public string label; public string defName; public float progress; public bool custom; public int lastTick; }
        private static readonly ConditionalWeakTable<Pawn, CastInfo> Active = new ConditionalWeakTable<Pawn, CastInfo>();
        private static readonly HashSet<string> CustomAbilities=new HashSet<string>{"NS_Chidori","NS_GroundLightning","NS_Rasenshuriken"};
        public static string CurrentAbility(Pawn pawn)=>pawn!=null&&Active.TryGetValue(pawn,out CastInfo info)?info.defName:null;
        public static void BeginCustom(Pawn pawn,string defName)
        {
            AbilityDef def=DefDatabase<AbilityDef>.GetNamedSilentFail(defName);Begin(pawn,defName,def?.LabelCap??NinjutsuSystem.NinjaLocalization.T("NAR_86CFC9ABA42D"),true);
        }
        public static void BeginCustom(Pawn pawn,string defName,string label) => Begin(pawn,defName,label,true);
        public static void UpdateCustom(Pawn pawn,float progress)
        {
            if(pawn!=null&&Active.TryGetValue(pawn,out CastInfo info)&&info.custom){info.progress=Mathf.Clamp01(progress);NinjutsuStageAudio.Progress(pawn,info.progress);info.lastTick=Find.TickManager.TicksGame;Emit(pawn,info);}
        }
        public static void EndCustom(Pawn pawn,bool interrupted)
        {
            NinjutsuStageAudio.EndCharge(pawn,interrupted);
            if(pawn==null)return;if(Active.TryGetValue(pawn,out CastInfo info)&&info.custom){if(interrupted&&pawn.Spawned)Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_35A8914027EE", pawn.LabelShort, info.label),pawn,MessageTypeDefOf.NegativeEvent,false);Active.Remove(pawn);}
        }
        private static CastInfo Begin(Pawn pawn, string defName, string label, bool custom)
        {
            NinjutsuStageAudio.BeginCharge(pawn, defName);
            if (pawn?.Spawned != true) return null;

            CastInfo info = Active.GetValue(pawn, _ => new CastInfo());
            info.label = label;
            info.defName = defName;
            info.progress = 0f;
            info.custom = custom;
            info.lastTick = Find.TickManager.TicksGame;
            MoteMaker.ThrowText(pawn.DrawPos, pawn.Map,
                NinjaLocalization.T("NAR_6D38F5119846", label), new Color(.55f, .8f, 1f));
            return info;
        }
        public static void TickPawn(Pawn pawn)
        {
            if(pawn==null)return;Stance_Warmup warmup=pawn.stances?.curStance as Stance_Warmup;Verb_CastAbility cast=warmup?.verb as Verb_CastAbility;Ability ability=cast?.Ability;string defName=ability?.def?.defName;
            if(defName!=null&&defName.StartsWith("NS_")&&!CustomAbilities.Contains(defName)&&cast.WarmupTime>.15f)
            {
                if (!Active.TryGetValue(pawn, out CastInfo info) || info.custom || info.defName != defName)
                    info = Begin(pawn, defName, ability.def.LabelCap, false);
                if (info == null) return;
                info.progress=Mathf.Clamp01(cast.WarmupProgress);info.lastTick=Find.TickManager.TicksGame;Emit(pawn,info);return;
            }
            if(Active.TryGetValue(pawn,out CastInfo old)&&!old.custom&&Find.TickManager.TicksGame-old.lastTick>1){if(old.progress<.9f&&pawn.Spawned&&!pawn.Dead)Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_D27FC3A37901", pawn.LabelShort, old.label),pawn,MessageTypeDefOf.NegativeEvent,false);Active.Remove(pawn);}
        }
        private static void Emit(Pawn pawn,CastInfo info)
        {
            if(!pawn.Spawned||Find.TickManager.TicksGame%6!=pawn.thingIDNumber%6)return;Vector3 pos=pawn.DrawPos;string n=info.defName??"";FleckDef fleck=n.Contains("Fire")||n.Contains("Phoenix")?DefDatabase<FleckDef>.GetNamedSilentFail("FireGlow"):n.Contains("Water")?DefDatabase<FleckDef>.GetNamedSilentFail("WaterSplash"):n.Contains("Earth")||n.Contains("Swamp")?DefDatabase<FleckDef>.GetNamedSilentFail("DustPuff"):n.Contains("Wind")||n.Contains("Rasen")?DefDatabase<FleckDef>.GetNamedSilentFail("AirPuff"):n.Contains("Chidori")||n.Contains("Lightning")?DefDatabase<FleckDef>.GetNamedSilentFail("ElectricalSpark"):DefDatabase<FleckDef>.GetNamedSilentFail("PsycastAreaEffect");if(fleck!=null)FleckMaker.Static(pos,pawn.Map,fleck,.55f+info.progress*.55f);FleckMaker.ThrowMicroSparks(pos,pawn.Map);
        }
        public static bool TryGet(Pawn pawn,out string label,out float progress)
        {if(pawn!=null&&Active.TryGetValue(pawn,out CastInfo info)){label=info.label;progress=info.progress;return true;}label=null;progress=0f;return false;}
    }

    [HarmonyPatch(typeof(Pawn),"Tick")]
    public static class NinjutsuCastFeedbackPatch
    {public static void Postfix(Pawn __instance){NinjutsuCastFeedback.TickPawn(__instance);}}

    [HarmonyPatch(typeof(Thing),nameof(Thing.TakeDamage))]
    public static class NinjutsuDamageInterruptPatch
    {public static void Postfix(Thing __instance,DamageInfo dinfo){if(__instance is Pawn pawn&&dinfo.Amount>0f&&!ShadowCloneNinjutsuSafety.TryProtectDamage(__instance,dinfo))NinjutsuCastState.MarkDamaged(pawn);}}

    public class NinjutsuScroll:Book
    {
        private static readonly System.Reflection.FieldInfo TitleField=AccessTools.Field(typeof(Book),"title");
        private static readonly System.Reflection.FieldInfo FlavorField=AccessTools.Field(typeof(Book),"descriptionFlavor");
        private static readonly System.Reflection.FieldInfo DescriptionField=AccessTools.Field(typeof(Book),"description");
        private static readonly System.Reflection.FieldInfo InvalidField=AccessTools.Field(typeof(Book),"descCanBeInvalidated");
        private void EnsureScrollText()
        {
            ScrollText214.Ensure(this);
            string name=def?.LabelCap.ToString();if(string.IsNullOrWhiteSpace(name))name=def?.defName??nameof(NinjutsuScroll);
            if(string.IsNullOrWhiteSpace(TitleField.GetValue(this) as string))TitleField.SetValue(this,name);
            string description=string.IsNullOrWhiteSpace(def?.description)?name:def.description;
            if(string.IsNullOrWhiteSpace(FlavorField.GetValue(this) as string))FlavorField.SetValue(this,description);
            if(string.IsNullOrWhiteSpace(DescriptionField.GetValue(this) as string))DescriptionField.SetValue(this,description);
            InvalidField.SetValue(this,false);
        }
        public override void PostPostMake(){base.PostPostMake();EnsureScrollText();}
        public override void ExposeData(){base.ExposeData();if(Scribe.mode==LoadSaveMode.PostLoadInit)EnsureScrollText();}
        public override string LabelNoCount {get{EnsureScrollText();return base.LabelNoCount;}}
        public override string LabelNoParenthesis {get{EnsureScrollText();return base.LabelNoParenthesis;}}
        public override string DescriptionDetailed {get{EnsureScrollText();return base.DescriptionDetailed;}}

        public override void GenerateBook(Pawn author,long? fixedDate=null)
        {
            TitleField.SetValue(this,def.label.CapitalizeFirst());
            FlavorField.SetValue(this,def.description);
            DescriptionField.SetValue(this,def.description);
            InvalidField.SetValue(this,false);
            EnsureScrollText();
        }
    }

    [HarmonyPatch(typeof(Pawn),nameof(Pawn.SpawnSetup))]
    public static class PawnChakraPatch
    {
        public static void Postfix(Pawn __instance)
        {
            ChakraUtility.Ensure(__instance);NinjutsuLearning.Sync(__instance);if(__instance.abilities==null)return;
            foreach(Ability old in __instance.abilities.AllAbilitiesForReading.Where(a=>(a.def.defName.StartsWith("NS_")||ChakraAffinityUtility.IsTaijutsu(a.def.defName))&&a.GetType()!=a.def.abilityClass).ToList())
            {AbilityDef def=old.def;int remaining=old.CooldownTicksRemaining;__instance.abilities.RemoveAbility(def);__instance.abilities.GainAbility(def);Ability replacement=__instance.abilities.GetAbility(def);if(replacement!=null&&remaining>0)NinjutsuMasteryCooldownPatch.CopyRemaining(replacement,remaining);}
            foreach(Ability ability in __instance.abilities.AllAbilitiesForReading.Where(a=>a.def.defName.StartsWith("NS_")))NinjutsuBalance.ConfigureCooldown(ability);
        }
    }

    [HarmonyPatch(typeof(Pawn),nameof(Pawn.GetGizmos))]
    public static class ChakraGizmoPatch
    {
        public static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            __result = __result.Where(g => !(g is Command_Ability command && command.Ability?.def?.defName == "NS_WaterWalking"));
            var chakra = ChakraUtility.Comp(__instance);
            var added = new List<Gizmo>();
            var stamina = TaijutsuUtility.Ensure(__instance);
            if (NinjaResourceLayout.ShowForSelection &&
                (chakra != null || stamina != null && __instance.IsColonistPlayerControlled || JinchurikiHost.Record(__instance) != null))
                added.Add(new Gizmo_NinjaResources(__instance));
            if (chakra != null || (__instance?.IsColonistPlayerControlled == true &&
                (ChakraAffinityUtility.Get(__instance) != null ||
                 (__instance.abilities?.AllAbilitiesForReading.Any(a => a.def.defName == "NS_EightGates") ?? false) ||
                 EightGatesTrainingUtility.Get(__instance) != null)))
                added.Add(new Command_Action
                {
                    defaultLabel = NinjutsuSystem.NinjaLocalization.T("NAR_698FEFEF3BB3"), Order = -96f,
                    defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_D307F53F4CAE"),
                    icon = TexButton.Info,
                    action = () => Find.WindowStack.Add(new Dialog_NinjaInformation(__instance))
                });
            __result = __result.Concat(added);
            if (NinjutsuCastFeedback.TryGet(__instance, out string label, out float progress))
                __result = __result.Concat(new[] { (Gizmo)new Gizmo_NinjutsuCast(label, progress) });
        }
    }

    [HarmonyPatch(typeof(Ability),nameof(Ability.StartCooldown),new Type[]{typeof(int)})]
    public static class NinjutsuMasteryCooldownPatch
    {
        private static readonly HashSet<Ability> Copying=new HashSet<Ability>();
        public static void CopyRemaining(Ability destination,int ticks)
        {if(destination==null)return;Copying.Add(destination);try{destination.StartCooldown(ticks);}finally{Copying.Remove(destination);}}
        public static void Prefix(Ability __instance,ref int ticks){if(!Copying.Contains(__instance)&&__instance?.def!=null&&(__instance.def.defName.StartsWith("NS_")||Mokuton.Art(__instance.def.defName)!=null))ticks=Mathf.Max(1,Mathf.RoundToInt(ticks*MasteryUtility.CooldownFactor(__instance.pawn,__instance.def.defName)));}
    }

    [StaticConstructorOnStartup]
    public class Gizmo_Chakra:Gizmo
    {
        private readonly HediffComp_Chakra comp;private static readonly Texture2D Full=SolidColorMaterials.NewSolidColorTexture(new Color(.1f,.45f,.9f));private static readonly Texture2D Empty=SolidColorMaterials.NewSolidColorTexture(new Color(.03f,.08f,.14f));
        public Gizmo_Chakra(HediffComp_Chakra c){comp=c;Order=-98f;}public override float GetWidth(float maxWidth)=>150f;
        public override GizmoResult GizmoOnGUI(Vector2 p,float maxWidth,GizmoRenderParms parms){Rect o=new Rect(p.x,p.y,150f,75f);Widgets.DrawWindowBackground(o);Rect i=o.ContractedBy(7f);Text.Font=GameFont.Tiny;Widgets.Label(new Rect(i.x,i.y,i.width,24f),NinjutsuSystem.NinjaLocalization.T("NAR_90094E7D65AA", comp.TrainedToday));Rect b=new Rect(i.x,i.y+29f,i.width,27f);Widgets.FillableBar(b,comp.chakra/Mathf.Max(1f,comp.Maximum),Full,Empty,false);Text.Anchor=TextAnchor.MiddleCenter;Text.Font=GameFont.Small;Widgets.Label(b,$"{comp.chakra:0}/{comp.Maximum:0}");Text.Anchor=TextAnchor.UpperLeft;NinjaTooltip167.Region(o,ChakraTrainingRules.Summary(comp.parent.pawn)+"\n"+NinjaLocalization.T("NTR_Click"));if(Widgets.ButtonInvisible(o))DailyTraining.Open(comp.parent.pawn);return new GizmoResult(GizmoState.Clear);}
    }

    [StaticConstructorOnStartup]
    public class Gizmo_NaturalEnergy:Gizmo
    {
        private readonly HediffComp_Chakra comp;
        private static readonly Texture2D Full=SolidColorMaterials.NewSolidColorTexture(new Color(.95f,.55f,.08f));
        private static readonly Texture2D Empty=SolidColorMaterials.NewSolidColorTexture(new Color(.16f,.09f,.03f));
        public Gizmo_NaturalEnergy(HediffComp_Chakra c){comp=c;Order=-97f;}
        public override float GetWidth(float maxWidth)=>150f;
        public override GizmoResult GizmoOnGUI(Vector2 p,float maxWidth,GizmoRenderParms parms)
        {
            Rect o=new Rect(p.x,p.y,150f,75f);Widgets.DrawWindowBackground(o);Rect i=o.ContractedBy(7f);Text.Font=GameFont.Tiny;Widgets.Label(new Rect(i.x,i.y,i.width,24f),NinjutsuSystem.NinjaLocalization.T("NAR_9A3D28AC013A"));Rect b=new Rect(i.x,i.y+29f,i.width,27f);Widgets.FillableBar(b,comp.naturalEnergy/Mathf.Max(1f,comp.NaturalEnergyMaximum),Full,Empty,false);Text.Anchor=TextAnchor.MiddleCenter;Text.Font=GameFont.Small;Widgets.Label(b,$"{comp.naturalEnergy:0}/{comp.NaturalEnergyMaximum:0}");Text.Anchor=TextAnchor.UpperLeft;NinjaTooltip167.Region(o,NinjutsuSystem.NinjaLocalization.T("NAR_0EC2302A7D16"));return new GizmoResult(GizmoState.Clear);
        }
    }

    [StaticConstructorOnStartup]
    public class Gizmo_NinjutsuCast:Gizmo
    {
        private readonly string label;private readonly float progress;private static readonly Texture2D Full=SolidColorMaterials.NewSolidColorTexture(new Color(.2f,.65f,1f));private static readonly Texture2D Empty=SolidColorMaterials.NewSolidColorTexture(new Color(.04f,.08f,.13f));
        public Gizmo_NinjutsuCast(string label,float progress){this.label=label;this.progress=progress;Order=-97f;}public override float GetWidth(float maxWidth)=>180f;
        public override GizmoResult GizmoOnGUI(Vector2 p,float maxWidth,GizmoRenderParms parms){Rect o=new Rect(p.x,p.y,180f,75f);Widgets.DrawWindowBackground(o);Rect i=o.ContractedBy(7f);Text.Font=GameFont.Tiny;Widgets.Label(new Rect(i.x,i.y,i.width,24f),NinjutsuSystem.NinjaLocalization.T("NAR_679C0F2824DF", label));Rect b=new Rect(i.x,i.y+29f,i.width,27f);Widgets.FillableBar(b,progress,Full,Empty,false);Text.Anchor=TextAnchor.MiddleCenter;Text.Font=GameFont.Small;Widgets.Label(b,$"{progress*100f:0}%");Text.Anchor=TextAnchor.UpperLeft;return new GizmoResult(GizmoState.Clear);}
    }

    // Retain the old public window type for callers in other assemblies.
    public class Dialog_NinjutsuMastery : Dialog_NinjaInformation
    {
        public Dialog_NinjutsuMastery(Pawn pawn) : base(pawn) { }
    }

    public class BookOutcomeProperties_LearnNinjutsu:BookOutcomeProperties
    { public string abilityDef;public float learningRequired=2500f;public override Type DoerClass=>typeof(BookOutcomeDoer_LearnNinjutsu); }
    public class BookOutcomeDoer_LearnNinjutsu:BookOutcomeDoer
    {
        public new BookOutcomeProperties_LearnNinjutsu Props=>(BookOutcomeProperties_LearnNinjutsu)base.Props;
        public override bool DoesProvidesOutcome(Pawn pawn)
        {
            if (Props.abilityDef == "NS_EightGates") EightGatesTrainingUtility.Ensure(pawn);
            return pawn?.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(Props.abilityDef))==null&&NinjaRankUtility.CanLearn(pawn,Props.abilityDef,out _);
        }
        public override string GetBenefitsString(Pawn pawn)
        {
            string ability = Props.abilityDef;
            if (pawn == null) return ScrollText214.Requirements(ability);
            var affinity = ChakraAffinityUtility.Get(pawn);
            float progress = ChakraAffinityUtility.IsTaijutsu(ability) && affinity?.HasNoChakra == true
                ? affinity.taijutsuStudy : ChakraUtility.Comp(pawn)?.Progress(ability) ?? 0f;
            return ScrollText214.Requirements(ability, pawn) + "\n" +
                NinjaLocalization.T("NS_ScrollReaderProgress", UnityEngine.Mathf.Clamp01(progress / Props.learningRequired));
        }
        public override void OnReadingTick(Pawn pawn,float factor)
        {
            if(!NinjutsuManualScroll.IsManual(pawn,Book)||!NinjaRankUtility.CanLearn(pawn,Props.abilityDef,out _))return;
            var affinity=ChakraAffinityUtility.Ensure(pawn);
            if(affinity!=null&&affinity.HasNoChakra&&ChakraAffinityUtility.IsTaijutsu(Props.abilityDef))
            {
                affinity.taijutsuStudy+=Mathf.Max(.1f,factor)*NinjutsuBalance.S.learningSpeed;
                AbilityDef taijutsu=DefDatabase<AbilityDef>.GetNamedSilentFail(Props.abilityDef);
                if(affinity.taijutsuStudy>=Props.learningRequired&&taijutsu!=null&&pawn.abilities?.GetAbility(taijutsu)==null)pawn.abilities?.GainAbility(taijutsu);
                return;
            }
            ChakraUtility.Ensure(pawn);var c=ChakraUtility.Comp(pawn);if(c==null)return;
            if(!NinjaRankUtility.CanLearn(pawn,Props.abilityDef,out string blocked)){if(blocked!=null&&pawn.IsHashIntervalTick(600))Messages.Message(blocked,pawn,MessageTypeDefOf.RejectInput,false);return;}
            if(pawn.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamedSilentFail(Props.abilityDef))!=null)return;
            float progress=c.Learn(Props.abilityDef,Mathf.Max(.1f,factor));
            if(progress>=Props.learningRequired){AbilityDef def=DefDatabase<AbilityDef>.GetNamedSilentFail(Props.abilityDef);if(def!=null&&pawn.abilities.GetAbility(def)==null){pawn.abilities.GainAbility(def);Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_16334C9DB5EB", pawn.LabelShort, def.LabelCap),pawn,MessageTypeDefOf.PositiveEvent,false);}}
        }
    }

    public static class NinjutsuLearning
    {
        public static readonly HashSet<string> All=new HashSet<string>{"NS_WaterWalking","NS_Transformation","NS_GreatFireball","NS_WaterBullet","NS_BodyFlicker","NS_MysticalPalm","NS_ShadowClone","NS_MultiShadowClone","NS_Rasengan","NS_PhoenixFire","NS_GreatFireAnnihilation","NS_EarthWall","NS_EarthBullet","NS_Rasenshuriken","NS_WaterWall","NS_WaterShockwave","NS_Swamp","NS_WindBreakthrough","NS_Chidori","NS_GroundLightning","NS_LightningChakraMode","NS_EightGates","NS_SageMode"};
        private static readonly Dictionary<string,float> Required=new Dictionary<string,float>{{"NS_WaterWalking",1200f},{"NS_Transformation",1500f},{"NS_ShadowClone",4000f},{"NS_MultiShadowClone",12000f},{"NS_Rasengan",6000f},{"NS_PhoenixFire",3500f},{"NS_GreatFireAnnihilation",7000f},{"NS_EarthWall",3500f},{"NS_EarthBullet",3500f},{"NS_Rasenshuriken",9000f},{"NS_WaterWall",4500f},{"NS_WaterShockwave",8000f},{"NS_Swamp",5000f},{"NS_WindBreakthrough",3500f},{"NS_Chidori",6500f},{"NS_GroundLightning",5000f},{"NS_LightningChakraMode",9000f},{"NS_EightGates",12000f},{"NS_SageMode",14000f}};
        static NinjutsuLearning(){All.Add("NS_PuppetControl227");Required["NS_PuppetControl227"]=3000f;All.UnionWith(FiveElementCatalog.Arts.Keys);All.Add("SC_FlyingRaijinMark");All.Add("NS_WaterClone");Required["NS_WaterClone"]=3500f;Required["SC_FlyingRaijinMark"]=12000f;}
        public static void Sync(Pawn pawn){if(pawn?.abilities==null)return;EightGatesTrainingUtility.Ensure(pawn);var c=ChakraUtility.Comp(pawn);if(c==null)return;foreach(string n in All){AbilityDef d=DefDatabase<AbilityDef>.GetNamedSilentFail(n);float req=Mokuton.Art(n)?.learningRequired??(Required.TryGetValue(n,out float v)?v:n=="NS_WaterBullet"?2500f:FiveElementCatalog.Get(n)?.Learning??2500f);if(d!=null&&c.Progress(n)>=req&&pawn.abilities.GetAbility(d)==null&&NinjaRankUtility.CanLearn(pawn,n,out _)&&ChakraAffinityUtility.Allowed(pawn,n,out _))pawn.abilities.GainAbility(d);}}
    }

    public class CompProperties_Ninjutsu:CompProperties_AbilityEffect
    { public float chakraCost;public string kind;public CompProperties_Ninjutsu(){compClass=typeof(CompAbilityEffect_Ninjutsu);} }
    public class CompAbilityEffect_Ninjutsu:CompAbilityEffect
    {
        public new CompProperties_Ninjutsu Props=>(CompProperties_Ninjutsu)props;
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            if (Props.kind == "edo") return EdoTenseiUtility.Valid(parent.pawn,target.Thing as Corpse,out _);
            if(Props.kind=="heal"&&target.Pawn!=null&&!ChakraUtility.CanPay(parent.pawn,NatureUtility.Cost(parent.pawn,parent.def.defName,ResearchHealing156.Cost(parent.pawn,target.Pawn,Props.chakraCost)))){
             if(throwMessages)Messages.Message("NR_HealingCost156".Translate(),parent.pawn,MessageTypeDefOf.RejectInput,false);return false;}
            if (Props.kind == "flicker" && !AutoBodyFlicker.Landing(parent.pawn, target.Cell))
            {
                if (throwMessages) Messages.Message(NinjaLocalization.T("NS_FlickerVisibleLanding"), parent.pawn, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            return base.Valid(target, throwMessages);
        }
        public override bool GizmoDisabled(out string reason)
        {
            NinjutsuBalance.ConfigureCooldown(parent);
            float adjusted=NatureUtility.Cost(parent.pawn,parent.def.defName,Props.chakraCost);float cost=adjusted*NinjutsuBalance.S.chakraCost;HediffComp_Chakra chakra=ChakraUtility.PaymentComp(parent.pawn);
            if(chakra==null){reason=NinjutsuSystem.NinjaLocalization.T("NAR_EA5613245976");return true;}
            if(!ChakraUtility.CanPay(parent.pawn,adjusted)){reason=NinjutsuSystem.NinjaLocalization.T("NAR_9AB187352E29", chakra.chakra, cost);return true;}
            reason=null;return false;
        }
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest){Pawn p=parent.pawn;IntVec3 cell=target.Cell;
            if(Props.kind=="edo")
            {
                parent.ResetCooldown();
                if(!EdoTenseiUtility.Valid(p,target.Thing as Corpse,out string reason))
                    Messages.Message(reason??NinjaLocalization.T("EDO_NeedHumanCorpse"),p,MessageTypeDefOf.RejectInput,false);
                else EdoTenseiUtility.BeginVesselSelection(p,(Corpse)target.Thing,parent);
                return;
            }
            float fireMastery=Props.kind=="fire"?(ChakraUtility.Comp(p)?.Mastery(parent.def.defName)??0f):0f;
            float fireRange=NinjutsuRangeUtility.Current(p,parent.def.defName);
            if(Props.kind=="fire"&&!NinjutsuRangeUtility.Contains(p,parent.def.defName,target)){Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_9683E110FF63", fireRange),p,MessageTypeDefOf.RejectInput,false);return;}
            if (Props.kind == "flicker" && !AutoBodyFlicker.Landing(p, cell))
            {
                parent.ResetCooldown();
                return;
            }
        // 冷却在 PreActivate 就已启动，判定失败必须显式清零，避免空放一次吃掉 30 秒。
        Map castMap=p.Map;
            if(!ElementalPressure.Spend(p,parent.def.defName,NatureUtility.Cost(p,parent.def.defName,Props.kind=="heal"?ResearchHealing156.Cost(p,target.Pawn,Props.chakraCost):Props.chakraCost)))return;base.Apply(target,dest);
            MapComponent_NinjutsuEffects effects=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(p.Map));
            if(Props.kind=="fire")
            {
                effects.StartDelayedCast(p,parent.def.defName,120,()=>effects.StartGreatFireball(p,cell));
            }
            else if(Props.kind=="water")effects.StartDelayedCast(p,parent.def.defName,105,()=>effects.StartWaterBullets(p,cell));
            else if (Props.kind == "flicker")
                effects.StartDelayedCast(p, parent.def.defName, 45, () =>
                {
                    if (p.Map == castMap && AutoBodyFlicker.Landing(p, cell)) AutoBodyFlicker.Move(p, cell);
                });
            else if(Props.kind=="heal"&&target.Pawn!=null)ResearchHealing156.Heal(p,target.Pawn);
            ChakraUtility.Comp(p)?.RecordUse(parent.def.defName);
        }
    }

    public partial class MapComponent_NinjutsuEffects:MapComponent
    {
        private readonly List<FireStream> streams=new List<FireStream>();
        public bool AreaActive(Pawn pawn) => streams.Any(c => c.caster == pawn) ||
            delayedCasts.Any(c => c.caster == pawn && ShadowCloneAreaCoordinator.IsArea(c.ability)) ||
            windWaves.Any(c => c.caster == pawn) ||
            scheduledShots.Any(c => c.caster == pawn && c.defName != "NS_WaterBulletProjectile");
        private readonly List<DelayedCast> delayedCasts=new List<DelayedCast>();
        internal bool Preparing(Pawn pawn) => delayedCasts.Any(c => c.caster == pawn && !c.cancelled155);
        public MapComponent_NinjutsuEffects(Map map):base(map){}
        public void StartDelayedCast(Pawn caster,string defName,int ticks,Action effect)
        {
            if(caster?.Spawned!=true||effect==null)return;ticks=Mathf.Max(1,Mathf.RoundToInt(ticks*MasteryUtility.ChargeFactor(caster,defName)));caster.pather.StopDead();NinjutsuCastFeedback.BeginCustom(caster,defName);delayedCasts.Add(new DelayedCast{caster=caster,ability=defName,ticks=ticks,totalTicks=ticks,effect=BeastNinjutsuBoost.Preserve(caster,defName,effect)});
        }
        public void StartGreatFireball(Pawn caster,IntVec3 target)
        {
            if(caster?.Spawned==true&&target.InBounds(map))AdvancedProjectileUtility.Launch(caster,new LocalTargetInfo(target),"NS_GreatFireballProjectile");
        }
        public void StartWaterBullets(Pawn caster,IntVec3 target)
        {
            if(caster?.Spawned!=true)return;
            int count=8+Mathf.FloorToInt(4f*BeastNinjutsuBoost.Mastery(caster,"NS_WaterBullet"));
            for(int i=0;i<count;i++)
            {
                IntVec3 aim=target+GenRadial.RadialPattern[i%9];
                if(aim.InBounds(map))scheduledShots.Add(new ScheduledShot{caster=caster,target=aim,ticks=i*4,defName="NS_WaterBulletProjectile",snapshot=BeastNinjutsuBoost.Capture(caster,"NS_WaterBullet")});
            }
        }
        public override void MapComponentTick()
        {
            base.MapComponentTick();
            TickDelayedCasts();
            TickScheduledShots();
            for(int i=streams.Count-1;i>=0;i--)if(!TickStream(streams[i]))streams.RemoveAt(i);
        }
        private void TickDelayedCasts()
        {
            for(int i=delayedCasts.Count-1;i>=0;i--){DelayedCast cast=delayedCasts[i];if(cast.cancelled155||cast.caster?.Spawned!=true||cast.caster.Map!=map||NinjutsuCastState.Interrupted(cast.caster)){NinjutsuCastFeedback.EndCustom(cast.caster,true);delayedCasts.RemoveAt(i);continue;}cast.caster.pather.StopDead();NinjutsuCastFeedback.UpdateCustom(cast.caster,1f-cast.ticks/(float)Mathf.Max(1,cast.totalTicks));if(--cast.ticks>0)continue;NinjutsuCastFeedback.EndCustom(cast.caster,false);NinjutsuStageAudio.Release(cast.caster,cast.ability);cast.effect();delayedCasts.RemoveAt(i);}
        }
        private bool TickStream(FireStream s)
        {
            if(s.caster==null||s.caster.Dead||s.caster.Map!=map)return false;
            int now = Find.TickManager.TicksGame;
            if(s.visualUntil==0)s.visualUntil=FirePresentationRules.StreamEnd(now,s.maxDistance,s.tail,s.speed);
            s.front+=s.speed;
            float endHalfWidth=s.endHalfWidth;
            float visualStart=Mathf.Max(.5f,s.front-s.tail);
            var pressure=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map));
            // A continuous stream keeps meeting the same barrier even after
            // its angular lane has been clipped from drawing and damage.
            foreach(IntVec3 contact in s.contacts.ToList())
                if(contact.InBounds(map)&&pressure.Touch(s.caster,ChakraNature.Fire,contact,10,s.pressure))
                {s.clip.Release((contact-s.origin).ToVector3(),s.direction);s.contacts.Remove(contact);}
            // Only inspect the live band, rather than rescanning the entire
            // travelled cone. This also works beyond vanilla's radial table.
            foreach(IntVec3 c in FireStreamCells.Band(map,s.origin,s.direction,visualStart,
                Mathf.Min(s.front,s.maxDistance),.28f+endHalfWidth).OrderBy(c=>Vector3.Dot((c-s.origin).ToVector3(),s.direction)))
            {
                if(!c.InBounds(map))continue;Vector3 v=(c-s.origin).ToVector3();v.y=0f;float forward=Vector3.Dot(v,s.direction);
                if(forward<visualStart||forward>s.front||forward>s.maxDistance)continue;
                float side=(v-s.direction*forward).magnitude;float allowed=FireStreamCells.HalfWidth(forward,s.maxDistance,endHalfWidth);if(side>allowed||!NinjutsuWaveSight.Clear(s.origin,c,map))continue;
                if(!s.clip.Allows(v,s.direction))continue;
                // Resolve the live wave before particles, fire, or damage. A lost
                // angular lane stays clipped for the rest of this whole cast.
                if(!pressure.Touch(s.caster,ChakraNature.Fire,c,Mathf.Max(10,s.visualUntil-now),s.pressure))
                { s.contacts.Add(c); s.clip.Block(v,s.direction); FleckMaker.ThrowSmoke(c.ToVector3Shifted(),map,1.1f); continue; }
                float core=Mathf.Clamp01(1f-side/Mathf.Max(.1f,allowed));
                // The moving band still owns collision and damage. Accepted
                // cells keep their shared visual until the whole stream ends.
                SharedFireVisuals.Hold(c.ToVector3Shifted(),map,.55f+core*.75f+s.mastery*.25f,s.visualUntil);
                if(forward<=s.front&&forward>s.front-.65f&&s.hit.Add(c))
                {
                    // Leave real spreading fire throughout the flame-covered
                    // area when native fuel rules allow it; do not burn the
                    // new Fire instance as one of the attack's targets.
                    NinjutsuGroundFire.TryIgniteNative(c,map,s.caster,.75f+.25f*s.mastery);
                    foreach(Thing thing in c.GetThingList(map).Where(t=>t!=s.caster&&!(t is Fire)&&!(t is NinjutsuGroundFire)).ToList()){float wet=thing is Pawn wp&&wp.health.hediffSet.HasHediff(DefDatabase<HediffDef>.GetNamedSilentFail("NS_Wet"))?.7f:1f;NatureCombat.Hit(thing,new DamageInfo(DamageDefOf.Flame,s.damage*wet,0f,-1f,s.caster),ChakraNature.Fire,s.GetHashCode());}
                }
            }
            return s.front<s.maxDistance+s.tail;
        }
        private class FireStream
        {
            public Pawn caster;public IntVec3 origin;public Vector3 direction;public float maxDistance;public float mastery;public float front;public float endHalfWidth;public float damage;public float igniteChance;public float speed;public float tail;
            public float pressure;
            public int visualUntil;
            public object repelledBy;
            public ElementalWaveClip clip=new ElementalWaveClip();
            public readonly HashSet<IntVec3> hit=new HashSet<IntVec3>();
            public readonly HashSet<IntVec3> contacts=new HashSet<IntVec3>();
        }
        private class DelayedCast{public bool cancelled155;public Pawn caster;public string ability;public int ticks;public int totalTicks;public Action effect;}
    }
}
