using System;
using NinjutsuSystem;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    /// <summary>
    /// 木遁体系：柱间细胞解锁的两种血继限界能力。
    /// 1. 木遁·树界降临：在指定地点生成一圈树木，敌人在树区内移动减速。
    /// 2. 木遁·木分身：复制施术者的经历、技能、性格与外观；死亡或手动解除时消散。
    /// </summary>
    internal static class WoodReleaseUtility
    {
        internal static bool HasHashiramaCells(Pawn pawn) =>
            pawn?.health?.hediffSet?.hediffs
                .Any(h => h.def.defName == "SC_HashiramaCellsHediff") == true;

        internal static bool IsWoodClone(Pawn pawn) => CloneCreationRules.IsWoodClone(pawn);
    }

    // ─── 木遁·树界降临 ──────────────────────────────────────────────
    public class CompProperties_WoodReleaseForest : CompProperties_AbilityEffect
    {
        public CompProperties_WoodReleaseForest() => compClass = typeof(CompAbilityEffect_WoodReleaseForest);
    }

    public class CompAbilityEffect_WoodReleaseForest : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason)=>!MokutonCosts.Ready(parent.pawn,parent.def.defName,out reason);
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false)=>parent.pawn?.Spawned==true&&target.Cell.InBounds(parent.pawn.Map);
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        {
            Pawn caster=parent.pawn;Map map=caster?.Map;if(map==null||!target.Cell.InBounds(map))return;
            var made=new List<Thing>();var art=Mokuton.Art(parent.def.defName);int level=Mokuton.Level(caster,parent.def.defName);
            float radius=Mathf.Min(Mokuton.Config.ForestRadius,art.radius*art.At(art.radiusLevels,level));
            bool ok=MokutonCosts.Commit(caster,parent.def.defName,()=>
            {
                var treeDef=DefDatabase<ThingDef>.GetNamed("Plant_TreeOak");
                var cells=GenRadial.RadialCellsAround(target.Cell,radius,true).Where(c=>c.InBounds(map)&&c.Standable(map)&&!c.Roofed(map)&&
                    map.fertilityGrid.FertilityAt(c)>=treeDef.plant.fertilityMin&&!c.GetThingList(map).Any(t=>t is Pawn||t.def.category==ThingCategory.Item||t.def.category==ThingCategory.Building||t is Plant))
                    .Where(c=>(c.x+c.z)%2==0).Take(Mokuton.Config.ForestTreeLimit).ToList();
                if(cells.Count<2)return false;
                var zone=ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SC_WoodReleaseZone"));
                zone.SetFaction(caster.Faction);GenSpawn.Spawn(zone,cells[0],map);made.Add(zone);zone.TryGetComp<CompWoodReleaseZone>().Initialize(caster,radius);
                foreach(var cell in cells.Skip(1))
                {
                    var tree=(Plant)ThingMaker.MakeThing(treeDef);tree.Growth=.02f;GenSpawn.Spawn(tree,cell,map);made.Add(tree);
                    NinjaMapComponents225.Get<MapComponent_WoodForestGrowth>(map).Add(tree,Mathf.RoundToInt(cell.DistanceTo(target.Cell)*1.5f),level,art.defName);
                }
                return made.Count>1;
            },()=>{foreach(var thing in made)if(!thing.Destroyed)thing.Destroy(DestroyMode.Vanish);},out string reason);
            if(!ok){Messages.Message(reason,caster,MessageTypeDefOf.RejectInput,false);parent.ResetCooldown();return;}
            base.Apply(target,dest);
            WoodVisuals.At(map,WoodMotion.Erupt,target.Cell,Mathf.Min(2.7f,radius*.38f));
        }
    }

    // 减速区 ThingComp：持续存在，敌人在半径内移动速度下降，可由玩家主动移除。
    public class CompProperties_WoodReleaseZone : CompProperties
    {
        public CompProperties_WoodReleaseZone() => compClass = typeof(CompWoodReleaseZone);
    }

    public class CompWoodReleaseZone : ThingComp
    {
        private Pawn caster;
        private float radius = 12f;

        public void Initialize(Pawn source, float r)
        {
            caster=source;radius=r;
            var construct=parent.TryGetComp<CompWoodConstruct>();
            if(construct!=null)
            {
                if(string.IsNullOrEmpty(construct.uid))construct.Initialize(source,"SC_WoodReleaseForest",Mokuton.Level(source,"SC_WoodReleaseForest"));
                construct.radius=r;
            }
        }
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {base.PostSpawnSetup(respawningAfterLoad);if(caster!=null)Initialize(caster,radius);}
        public override void CompTick()
        {
            base.CompTick();if(!parent.IsHashIntervalTick(30)||parent.Map==null||caster==null)return;
            var construct=parent.TryGetComp<CompWoodConstruct>();if(construct==null)return;
            foreach(var pawn in parent.Map.mapPawns.AllPawnsSpawned)
                if(pawn!=caster&&!pawn.Dead&&pawn.HostileTo(caster)&&pawn.Position.DistanceToSquared(parent.Position)<=radius*radius)
                    construct.Bind(pawn,WoodBindFlags.Movement);
        }

        public override string CompInspectStringExtra() =>
            NinjutsuSystem.NinjaLocalization.T("NAR_ADAAA43FB707", radius);

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if(parent.TryGetComp<CompWoodConstruct>()!=null)yield break;
            if (caster?.Faction == Faction.OfPlayer)
            {
                yield return new Command_Action
                {
                    defaultLabel = NinjutsuSystem.NinjaLocalization.T("NAR_49AB7431E75D"),
                    defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_11524707BDBD"),
                    icon = ContentFinder<Texture2D>.Get("UI/Abilities/SharinganInsight"),
                    action = () => parent.Destroy(DestroyMode.Vanish)
                };
            }
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref caster, "woodZoneCaster");
            Scribe_Values.Look(ref radius, "woodZoneRadius", 12f);
        }
    }

    // ─── 木遁·木分身 ──────────────────────────────────────────────
    public class CompProperties_WoodClone : CompProperties_AbilityEffect
    {
        public CompProperties_WoodClone() => compClass = typeof(CompAbilityEffect_WoodClone);
    }

    public class CompAbilityEffect_WoodClone : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false)=>parent.pawn?.Spawned==true;
        public override bool GizmoDisabled(out string reason)
        {
            if(CloneCreationRules.IsTemporaryClone(parent.pawn)){reason="NCD_CloneCannotCreate".Translate();return true;}
            if(WoodCloneUtility.ExistingClones(parent.pawn)>=Mokuton.Config.MaxClones){reason="MW_AtCloneLimit".Translate();return true;}
            return !MokutonCosts.Ready(parent.pawn,parent.def.defName,out reason);
        }
        public override void Apply(LocalTargetInfo target,LocalTargetInfo dest)
        {
            Pawn caster=parent.pawn;if(caster?.Spawned!=true||GizmoDisabled(out _))return;
            Pawn clone=null;
            bool ok=MokutonCosts.Commit(caster,parent.def.defName,()=>
            {
                if(!CellFinder.TryFindRandomCellNear(caster.Position,caster.Map,3,c=>c.Standable(caster.Map)&&c.GetFirstPawn(caster.Map)==null,out var cell))return false;
                clone=WoodCloneUtility.SpawnClone(caster,cell);return clone?.Spawned==true;
            },()=>{if(clone!=null&&!clone.Destroyed){clone.health.hediffSet.hediffs.Select(h=>h.TryGetComp<HediffComp_WoodClone>()).FirstOrDefault(c=>c!=null)?.AbortWoodLease();WoodCloneUtility.Dissipate(clone);}},out string reason);
            if(!ok){Messages.Message(reason,caster,MessageTypeDefOf.RejectInput,false);parent.ResetCooldown();return;}
            WoodVisuals.At(clone.Map,WoodMotion.Growth,clone.Position,1.26f);
            base.Apply(target,dest);
        }
    }

    internal static class WoodCloneUtility
    {
        internal static void Dissipate(Pawn clone)
        {
            if (clone == null || clone.Destroyed) return;
            var map = clone.MapHeld;
            clone.health?.hediffSet?.hediffs.FirstOrDefault(h=>h.def.defName=="SC_WoodCloneHediff")?.TryGetComp<HediffComp_WoodClone>()?.BeforeWoodDismiss();
            var cell = clone.PositionHeld;
            clone.health.hediffSet.hediffs
                .FirstOrDefault(h => h.def.defName == "SC_WoodCloneHediff")
                ?.TryGetComp<HediffComp_WoodClone>()?.RemoveCopiedGear();
            clone.Destroy(DestroyMode.Vanish);
            if (map != null && cell.InBounds(map)) WoodVisuals.At(map,WoodMotion.Break,cell,1.18f);
        }

        internal static int ExistingClones(Pawn caster)
        {
            if (caster?.Map == null) return 0;
            return caster.Map.mapPawns.AllPawnsSpawned.Count(p =>
                p != null && !p.Dead && p.Faction == caster.Faction &&
                p.health?.hediffSet?.hediffs.Any(h =>
                    h.def.defName == "SC_WoodCloneHediff" &&
                    h.TryGetComp<HediffComp_WoodClone>()?.Original == caster) == true);
        }

        internal static Pawn SpawnClone(Pawn caster, IntVec3 cell)
        {
            if (caster?.Map == null || NinjutsuSystem.CloneCreationRules.IsTemporaryClone(caster) || NinjutsuSystem.TailedBeasts.IsUnique(caster)) return null;

            PawnGenerationRequest request = new PawnGenerationRequest(
                caster.kindDef, caster.Faction, PawnGenerationContext.NonPlayer,
                caster.Map.Tile, forceGenerateNewPawn: true, canGeneratePawnRelations: false,
                fixedBiologicalAge: caster.ageTracker.AgeBiologicalYearsFloat,
                fixedChronologicalAge: caster.ageTracker.AgeChronologicalYearsFloat);

            Pawn clone = PawnGenerator.GeneratePawn(request);
            if (clone == null) return null;

            try
            {
            CopyIdentity(caster, clone);
            List<Thing> copiedGear = CopyGear(caster, clone);

            clone.SetFaction(caster.Faction);
            GenSpawn.Spawn(clone, cell, caster.Map, caster.Rotation);

            // 清除分身的初始伤痕与健康问题：分身应是本体的干净复制。
            ClearCloneInjuries(clone);

            // Mark before copying implants, so removal/provenance hooks already
            // know these are temporary copies during initialization.
            Hediff cloneMark = HediffMaker.MakeHediff(
                DefDatabase<HediffDef>.GetNamed("SC_WoodCloneHediff"), clone);
            clone.health.AddHediff(cloneMark);

            // 义体和瞳术状态必须先于能力同步；须佐阶段取决于眼部组件的觉醒时间。
            CopyPermanentHediffs(caster, clone);

            // 复制查克拉经络与查克拉量（反射调用忍术系统的公开 ChakraUtility）。
            CopyChakra(caster, clone);

            // 复制已学忍术及瞳术能力。
            CopyNinjutsu(caster, clone);

            // 木分身标记 hediff + 强韧属性：高生命、被击不消失。
            cloneMark.TryGetComp<HediffComp_WoodClone>()?.Bind(caster, copiedGear);
            SharinganAbilityUtility.Sync(clone);
            OcularPowerUtility.Comp(clone)?.CopyForWoodClone(OcularPowerUtility.Comp(caster));

            clone.Drawer?.renderer?.SetAllGraphicsDirty();
            if(clone.drafter!=null)clone.drafter.Drafted=caster.Drafted;

            return clone;
            }
            catch
            {
                clone.inventory?.DestroyAll();clone.equipment?.DestroyAllEquipment();clone.apparel?.DestroyAll();
                if(!clone.Destroyed)clone.Destroy(DestroyMode.Vanish);throw;
            }
        }

        internal static void CopyIdentity(Pawn source, Pawn clone)
        {
            clone.gender = source.gender;
            clone.Name = source.Name;
            clone.ageTracker.AgeBiologicalTicks = source.ageTracker.AgeBiologicalTicks;
            clone.ageTracker.AgeChronologicalTicks = source.ageTracker.AgeChronologicalTicks;

            if (source.genes != null && clone.genes != null)
            {
                clone.genes.SetXenotypeDirect(source.genes.Xenotype);
                foreach (Gene gene in clone.genes.GenesListForReading.ToList())
                    clone.genes.RemoveGene(gene);
                foreach (Gene gene in source.genes.GenesListForReading)
                    clone.genes.AddGene(gene.def, source.genes.Xenogenes.Contains(gene));
            }

            if (source.story != null && clone.story != null)
            {
                clone.story.Childhood = source.story.Childhood;
                clone.story.Adulthood = source.story.Adulthood;
                clone.story.bodyType = source.story.bodyType;
                clone.story.headType = source.story.headType;
                clone.story.hairDef = source.story.hairDef;
                clone.story.HairColor = source.story.HairColor;
                clone.story.SkinColorBase = source.story.SkinColorBase;
                clone.story.skinColorOverride = source.story.skinColorOverride;
                clone.story.favoriteColor = source.story.favoriteColor;
                foreach (Trait trait in clone.story.traits.allTraits.ToList())
                    clone.story.traits.RemoveTrait(trait);
                foreach (Trait trait in source.story.traits.allTraits)
                    clone.story.traits.GainTrait(new Trait(trait.def, trait.Degree, trait.ScenForced));
            }

            if (source.style != null && clone.style != null)
            {
                clone.style.beardDef = source.style.beardDef;
                clone.style.FaceTattoo = source.style.FaceTattoo;
                clone.style.BodyTattoo = source.style.BodyTattoo;
            }
            if (source.Ideo != null && clone.ideo != null)
                clone.ideo.SetIdeo(source.Ideo);

            if (source.skills != null && clone.skills != null)
            {
                foreach (SkillRecord skill in source.skills.skills)
                {
                    SkillRecord copy = clone.skills.GetSkill(skill.def);
                    if (copy == null) continue;
                    copy.Level = skill.Level;
                    copy.passion = skill.passion;
                    copy.xpSinceLastLevel = skill.xpSinceLastLevel;
                    copy.xpSinceMidnight = skill.xpSinceMidnight;
                }
                clone.skills.Notify_SkillDisablesChanged();
            }
        }

        internal static List<Thing> CopyGear(Pawn source, Pawn clone)
        {
            var copied = new List<Thing>();
            clone.inventory?.DestroyAll(DestroyMode.Vanish);
            if (source.apparel != null && clone.apparel != null)
            {
                clone.apparel.DestroyAll(DestroyMode.Vanish);
                foreach (Apparel worn in source.apparel.WornApparel)
                {
                    Apparel item = ThingMaker.MakeThing(worn.def, worn.Stuff) as Apparel;
                    if (item == null) continue;
                    CopyThingAppearance(worn, item);
                    clone.apparel.Wear(item, false, false);
                    copied.Add(item);
                }
            }
            if (clone.equipment != null)
            {
                clone.equipment.DestroyAllEquipment(DestroyMode.Vanish);
                if (source.equipment?.Primary != null)
                {
                    ThingWithComps weapon = ThingMaker.MakeThing(source.equipment.Primary.def,
                        source.equipment.Primary.Stuff) as ThingWithComps;
                    if (weapon != null)
                    {
                        CopyThingAppearance(source.equipment.Primary, weapon);
                        clone.equipment.AddEquipment(weapon);
                        copied.Add(weapon);
                    }
                }
            }
            return copied;
        }

        private static void CopyThingAppearance(Thing source, Thing copy)
        {
            if (source.def.useHitPoints) copy.HitPoints = source.HitPoints;
            CompColorable sourceColor = source.TryGetComp<CompColorable>();
            CompColorable cloneColor = copy.TryGetComp<CompColorable>();
            if (sourceColor != null && cloneColor != null)
                cloneColor.SetColor(sourceColor.Color);
            CompStyleable sourceStyle = source.TryGetComp<CompStyleable>();
            CompStyleable cloneStyle = copy.TryGetComp<CompStyleable>();
            if (sourceStyle != null && cloneStyle != null)
                cloneStyle.styleDef = sourceStyle.styleDef;
            CompQuality originalQuality = source.TryGetComp<CompQuality>();
            CompQuality clonedQuality = copy.TryGetComp<CompQuality>();
            if (originalQuality != null && clonedQuality != null)
                clonedQuality.SetQuality(originalQuality.Quality, null);
        }

        private static void ClearCloneInjuries(Pawn clone)
        {
            if (clone?.health?.hediffSet == null) return;
            List<Hediff> toRemove = clone.health.hediffSet.hediffs
                .Where(h => h is Hediff_Injury ||
                            h is Hediff_MissingPart ||
                            (h.def.isBad && h.def.defName != "SC_WoodCloneHediff"))
                .ToList();
            foreach (Hediff hediff in toRemove)
            {
                clone.health.RemoveHediff(hediff);
            }
        }

        internal static void CopyPermanentHediffs(Pawn source, Pawn clone)
        {
            if (source?.health?.hediffSet == null || clone?.health?.hediffSet == null) return;
            var body = clone.RaceProps.body.AllParts;
            var sourceBody = source.RaceProps.body.AllParts;
            bool priorSync = SharinganAbilityUtility.SuppressCloneSetup;
            SharinganAbilityUtility.SuppressCloneSetup = true;
            try
            {

            // 生成器可能给随机分身安装义体，先清掉，再按本体逐一复制。
            foreach (Hediff old in clone.health.hediffSet.hediffs.ToList())
                if (IsCopiedImplant(old)) clone.health.RemoveHediff(old);

            foreach (Hediff original in source.health.hediffSet.hediffs.ToList())
            {
                if (!IsCopiedImplant(original)) continue;
                int index = original.Part == null ? -1 : sourceBody.IndexOf(original.Part);
                if (original.Part != null && (index < 0 || index >= body.Count)) continue;
                BodyPartRecord part = index < 0 ? null : body[index];
                Hediff copy;
                bool prior = HediffComp_MangekyoTechnique.SuppressAutomaticAwakening;
                HediffComp_MangekyoTechnique.SuppressAutomaticAwakening = true;
                try { copy = clone.health.AddHediff(original.def, part); }
                finally { HediffComp_MangekyoTechnique.SuppressAutomaticAwakening = prior; }
                if (copy == null) continue;
                copy.Severity = original.Severity;
                copy.TryGetComp<HediffComp_SharinganEvolution>()?.CopyForWoodClone(
                    original.TryGetComp<HediffComp_SharinganEvolution>());
                copy.TryGetComp<HediffComp_MangekyoTechnique>()?.CopyForWoodClone(
                    original.TryGetComp<HediffComp_MangekyoTechnique>());
                copy.TryGetComp<HediffComp_Rinnegan>()?.CopyForWoodClone(
                    original.TryGetComp<HediffComp_Rinnegan>());
            }
            }
            finally { SharinganAbilityUtility.SuppressCloneSetup = priorSync; }
        }

        private static bool IsCopiedImplant(Hediff hediff)
        {
            if (hediff == null) return false;
            string name = hediff.def.defName;
            return hediff is Hediff_AddedPart || hediff is Hediff_Implant
                || name == "SC_HashiramaCellsHediff" || name == Mokuton.Native || name == "PsychicAmplifier";
        }

        internal static void CopyChakra(Pawn caster, Pawn clone)
        {
            NinjutsuSystem.ChakraAffinityUtility.Copy(caster, clone);
            NinjutsuSystem.ChakraUtility.Comp(clone)?.CopyForWoodClone(
                NinjutsuSystem.ChakraUtility.Comp(caster));
            // Physical training is a separate system from chakra. Preserve the
            // original's strength/speed/taijutsu too, before capturing a baseline.
            NinjutsuSystem.TaijutsuUtility.Ensure(clone)?.CopyFrom(NinjutsuSystem.TaijutsuUtility.Ensure(caster));
        }

        internal static void CopyNinjutsu(Pawn caster, Pawn clone)
        {
            // Copy gates only after the learned Eight Gates ability is present;
            // the utility copies active state before the independent budget.
            if (caster?.abilities == null || clone?.abilities == null) return;
            foreach (Ability ability in caster.abilities.abilities.ToList())
            {
                string defName = ability.def?.defName;
                if (string.IsNullOrEmpty(defName) ||
                    !(defName.StartsWith("NS_") || defName.StartsWith("SC_")) ||
                    NinjutsuSystem.CloneCreationRules.IsCreation(defName) || defName == "SC_WoodReleaseForest" ||
                    defName.StartsWith("SC_DustRelease")) continue;
                if (clone.abilities.GetAbility(ability.def) == null)
                {
                    clone.abilities.GainAbility(ability.def);
                }
            }
            NinjutsuSystem.EightGatesTrainingUtility.CopyProgress(caster, clone);
        }
    }

    public class HediffCompProperties_WoodClone : HediffCompProperties
    {
        public HediffCompProperties_WoodClone() => compClass = typeof(HediffComp_WoodClone);
    }

    public partial class HediffComp_WoodClone : HediffComp,ICloneTrainingReturn,IWoodConstruct
    {
        private Pawn original;
        private List<Thing> copiedGear = new List<Thing>();
        private bool identitySynced;
        private bool powersSynced;
        private CloneTrainingRecord training;
        public void SettleTraining()=>training?.Settle(Pawn,original);
        public override void CompPostPostRemoved()
        {SettleTraining();base.CompPostPostRemoved();}

        public Pawn Original => original;
        public IEnumerable<Thing> CopiedGear => copiedGear;

        public void Bind(Pawn source, List<Thing> gear)
        {
            original = source;
            copiedGear = gear ?? new List<Thing>();
            identitySynced = true;
            powersSynced = true;
            training=training??CloneTrainingRecord.Capture(Pawn);
            InitializeWoodLease();
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if(Pawn.Spawned&&!leaseRegistered)RegisterWoodLease();
            if (original == null || Pawn == null || Pawn.Dead) return;
            InitializeColonistWork(preserveExisting: true);
            if (!identitySynced)
            {
                WoodCloneUtility.CopyIdentity(original, Pawn);
                copiedGear = WoodCloneUtility.CopyGear(original, Pawn);
                Pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                identitySynced = true;
            }
            if (!powersSynced)
            {
                WoodCloneUtility.CopyPermanentHediffs(original, Pawn);
                WoodCloneUtility.CopyChakra(original, Pawn);
                WoodCloneUtility.CopyNinjutsu(original, Pawn);
                SharinganAbilityUtility.Sync(Pawn);
                OcularPowerUtility.Comp(Pawn)?.CopyForWoodClone(OcularPowerUtility.Comp(original));
                powersSynced = true;
            }
            training=training??CloneTrainingRecord.Capture(Pawn);
        }

        public void RemoveCopiedGear()
        {
            foreach (Thing thing in copiedGear)
                if (thing != null && !thing.Destroyed) thing.Destroy(DestroyMode.Vanish);
            copiedGear.Clear();
        }

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            // 移除分身身上的木遁能力，防止分身再制造分身（无限递归）。
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref original, "woodCloneOriginal");
            ExposeWoodLease();
            Scribe_Collections.Look(ref copiedGear, "woodCloneCopiedGear", LookMode.Reference);
            Scribe_Values.Look(ref identitySynced, "woodCloneIdentitySynced", false);
            Scribe_Values.Look(ref powersSynced, "woodClonePowersSynced", false);
            Scribe_Deep.Look(ref training,"cloneTrainingReturn");
            if(Scribe.mode==LoadSaveMode.PostLoadInit&&identitySynced&&powersSynced)
                training=training??CloneTrainingRecord.Capture(Pawn);
            if (copiedGear == null) copiedGear = new List<Thing>();
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    internal static class WoodCloneDeathPatch
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(Pawn __instance)
        {
            if (!WoodReleaseUtility.IsWoodClone(__instance)) return true;
            WoodCloneUtility.Dissipate(__instance);
            return false;
        }
    }

    // Old saves can already contain a dead clone. Remove its corpse on map load
    // as well as handling new deaths in WoodCloneDeathPatch.
    public class MapComponent_WoodCloneCorpseCleanup : MapComponent
    {
        public MapComponent_WoodCloneCorpseCleanup(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            if (Find.TickManager.TicksGame % 600 != 0) return;
            foreach (Corpse corpse in map.listerThings.ThingsInGroup(ThingRequestGroup.Corpse).OfType<Corpse>().ToList())
                if (corpse.InnerPawn != null && WoodReleaseUtility.IsWoodClone(corpse.InnerPawn))
                    corpse.Destroy(DestroyMode.Vanish);
        }
    }

    // 为木分身注入「解除」命令（HediffComp 不提供 Gizmo 接口，改由 Pawn.GetGizmos 补丁实现）。
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    internal static class WoodCloneDismissGizmoPatch
    {
        private static void Postfix(Pawn __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance?.Faction != Faction.OfPlayer || __result == null) return;
            if (!WoodReleaseUtility.IsWoodClone(__instance)) return;

            __result = __result.Concat(new Gizmo[]
            {
                new Command_Action
                {
                    defaultLabel = NinjutsuSystem.NinjaLocalization.T("NAR_D8B383E0180B"),
                    defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_637D9CA13EA7"),
                    icon = ContentFinder<Texture2D>.Get("UI/Abilities/SharinganInsight"),
                    action = () => WoodCloneUtility.Dissipate(__instance)
                }
            });
        }
    }
}

namespace SharinganCybernetics
{
    [Verse.StaticConstructorOnStartup]
    public static class WoodCloneBattleBridge
    {
        static WoodCloneBattleBridge()
        {
            NinjutsuSystem.SealingArts.PrepareCloneDismiss = p => {
                var marker = p?.health?.hediffSet?.hediffs.FirstOrDefault(h => h.def.defName == "SC_WoodCloneHediff")?.TryGetComp<HediffComp_WoodClone>();
                if (marker == null) return;
                marker.RemoveCopiedGear();
                // Preserve real items collected after the clone was created.
                var gear = (p.equipment?.AllEquipmentListForReading?.Cast<Thing>() ?? Enumerable.Empty<Thing>())
                    .Concat(p.apparel?.WornApparel?.Cast<Thing>() ?? Enumerable.Empty<Thing>())
                    .Concat(p.inventory?.innerContainer?.Cast<Thing>() ?? Enumerable.Empty<Thing>())
                    .Concat(p.carryTracker?.innerContainer?.Cast<Thing>() ?? Enumerable.Empty<Thing>()).ToList();
                foreach (Thing thing in gear)
                    if (thing.holdingOwner != null) thing.holdingOwner.TryDrop(thing,p.Position,p.Map,ThingPlaceMode.Near,out _);
            };
            NinjutsuSystem.CloneTacticsPolicy.WoodSource=OriginalSource;
            NinjutsuSystem.MokutonHooks.GrowTree=(plant,delay,level,artId)=>NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_WoodForestGrowth>(plant.Map).Add(plant,delay,level,artId);
        }
        private static Pawn OriginalSource(Pawn pawn)
        {
            var hediffs=pawn?.health?.hediffSet?.hediffs;
            if(hediffs!=null)for(int i=0;i<hediffs.Count;i++)
                if(hediffs[i].def.defName=="SC_WoodCloneHediff")return hediffs[i].TryGetComp<HediffComp_WoodClone>()?.Original;
            return null;
        }
    }
}
