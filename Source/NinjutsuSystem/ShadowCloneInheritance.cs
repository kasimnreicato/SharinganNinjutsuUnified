using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace NinjutsuSystem
{
    internal static class ShadowCloneInheritance
    {
        internal static void Copy(Pawn source, Pawn clone)
        {
            CopyIdentity(source, clone);
            // Do not keep implants or random health conditions created by PawnGenerator.
            foreach (Hediff h in clone.health.hediffSet.hediffs.ToList())
                if (h is Hediff_AddedPart || h is Hediff_Implant || h is Hediff_MissingPart ||
                    h is Hediff_Injury || h.def.isBad || h.def.defName == "PsychicAmplifier" ||
                    h.def.defName == "SC_HashiramaCellsHediff")
                    clone.health.RemoveHediff(h);
            ChakraAffinityUtility.Copy(source, clone);
            ChakraUtility.Comp(clone)?.CopyForWoodClone(ChakraUtility.Comp(source));
            if (source.abilities != null && clone.abilities != null)
            {
                foreach (Ability old in clone.abilities.abilities.ToList())
                    if (old.def.defName.StartsWith("NS_") || old.def.defName.StartsWith("SC_"))
                        clone.abilities.RemoveAbility(old.def);
                foreach (Ability ability in source.abilities.abilities)
                {
                    // Ocular and implant techniques still require the corresponding organs.
                    if (!ability.def.defName.StartsWith("NS_") || CloneCreationRules.IsCreation(ability.def.defName)) continue;
                    clone.abilities.GainAbility(ability.def);
                    if (ability.CooldownTicksRemaining > 0)
                        NinjutsuMasteryCooldownPatch.CopyRemaining(clone.abilities.GetAbility(ability.def),ability.CooldownTicksRemaining);
                }
            }
            // Inherit a separate permanent record plus the current high-gate
            // session/active state. Summoning cannot refresh spent uses or rest.
            EightGatesTrainingUtility.CopyProgress(source, clone);
            TaijutsuUtility.Ensure(clone)?.CopyFrom(TaijutsuUtility.Ensure(source));
            if (source.workSettings?.Initialized == true && clone.workSettings != null)
            {
                clone.Notify_DisabledWorkTypesChanged();
                clone.workSettings.EnableAndInitializeIfNotAlreadyInitialized();
                foreach (WorkTypeDef work in DefDatabase<WorkTypeDef>.AllDefsListForReading)
                    if(!clone.WorkTypeIsDisabled(work))
                        clone.workSettings.SetPriority(work, source.WorkTypeIsDisabled(work)?0:source.workSettings.GetPriority(work));
            }
            if (source.timetable != null && clone.timetable != null)
                for (int hour = 0; hour < 24; hour++)
                    clone.timetable.SetAssignment(hour, source.timetable.GetAssignment(hour));
            CopyGear(source, clone);
            clone.Drawer?.renderer?.SetAllGraphicsDirty();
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
            CopyHarAppearance(source, clone);
        }

        private static readonly string[] HarScalarFields =
        {
            "customDrawSize", "customHeadDrawSize", "customPortraitDrawSize", "customPortraitHeadDrawSize",
            "bodyVariant", "headVariant", "headMaskVariant", "bodyMaskVariant"
        };

        internal static void CopyHarAppearance(Pawn source, Pawn target)
        {
            if (source?.AllComps == null || target?.AllComps == null) return;
            try
            {
                ThingComp srcComp = source.AllComps.FirstOrDefault(c => c?.GetType().FullName == "AlienRace.AlienPartGenerator+AlienComp");
                ThingComp dstComp = target.AllComps.FirstOrDefault(c => c?.GetType().FullName == "AlienRace.AlienPartGenerator+AlienComp");
                if (srcComp == null || dstComp == null || srcComp.GetType() != dstComp.GetType()) return;
                System.Type compType = srcComp.GetType();
                foreach (string name in HarScalarFields)
                {
                    var f = HarmonyLib.AccessTools.Field(compType, name);
                    if (f != null) f.SetValue(dstComp, f.GetValue(srcComp));
                }
                var variantsField = HarmonyLib.AccessTools.Field(compType, "addonVariants");
                if (variantsField?.GetValue(srcComp) is System.Collections.IList srcVariants)
                {
                    var dstVariants = (System.Collections.IList)System.Activator.CreateInstance(srcVariants.GetType());
                    foreach (object v in srcVariants) dstVariants.Add(v);
                    variantsField.SetValue(dstComp, dstVariants);
                }
                var channelsField = HarmonyLib.AccessTools.Field(compType, "colorChannels");
                if (channelsField?.GetValue(srcComp) is System.Collections.IDictionary srcChannels)
                {
                    var dstChannels = (System.Collections.IDictionary)System.Activator.CreateInstance(srcChannels.GetType());
                    var cloneMethod = HarmonyLib.AccessTools.Method(typeof(object), "MemberwiseClone");
                    foreach (System.Collections.DictionaryEntry entry in srcChannels)
                        dstChannels[entry.Key] = entry.Value != null ? cloneMethod.Invoke(entry.Value, null) : null;
                    channelsField.SetValue(dstComp, dstChannels);
                }
                var linksField = HarmonyLib.AccessTools.Field(compType, "colorChannelLinks");
                if (linksField?.GetValue(srcComp) is System.Collections.IDictionary srcLinks)
                {
                    var dstLinks = (System.Collections.IDictionary)System.Activator.CreateInstance(srcLinks.GetType());
                    foreach (System.Collections.DictionaryEntry entry in srcLinks) dstLinks[entry.Key] = entry.Value;
                    linksField.SetValue(dstComp, dstLinks);
                }
            }
            catch { }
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

    }
}
