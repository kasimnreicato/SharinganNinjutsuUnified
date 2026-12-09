using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public class HediffCompProperties_ChakraAffinity : HediffCompProperties
    { public HediffCompProperties_ChakraAffinity() { compClass = typeof(HediffComp_ChakraAffinity); } }

    // Separate from the energy reservoir: empty energy and no chakra are different states.
    public class HediffComp_ChakraAffinity : HediffComp
    {
        public bool initialized;
        public bool noChakra;
        public bool HasNoChakra => noChakra && !NinjaBloodlines.ProvidesChakra(parent?.pawn);
        public int primary = -1;
        public List<int> innate = new List<int>();
        public List<int> acquired = new List<int>();
        public Dictionary<int, float> studies = new Dictionary<int, float>();
        public Dictionary<int, float> practice = new Dictionary<int, float>();
        public int trainingNature = -1;
        public float taijutsuStudy;
        public int KnownCount => innate.Count + acquired.Count;
        public bool Knows(ChakraNature nature) => !HasNoChakra && (innate.Contains((int)nature) || acquired.Contains((int)nature));
        public float Practice(ChakraNature n) => practice.TryGetValue((int)n, out float v) ? Mathf.Clamp01(v / 500f) : 0f;
        public int NinjutsuLevel => NinjaAttributes.NinjutsuLevel(parent.pawn);
        public bool CanStudy(ChakraNature n) => !HasNoChakra && !Knows(n) && NinjutsuLevel >= ChakraAffinityRules.RequiredNinjutsu(KnownCount);

        public void Initialize(bool newPawn)
        {
            if (initialized) return;
            initialized = true;
            HediffComp_Chakra old = ChakraUtility.Comp(parent.pawn);
            if (!newPawn && old != null)
            {
                // Migrate the already saved nature instead of rolling an existing ninja again.
                primary = (int)old.LegacyNature;
                innate.Add(primary);
                foreach (Ability a in parent.pawn.abilities?.AllAbilitiesForReading ?? Enumerable.Empty<Ability>())
                    if (NatureUtility.TryNatureOf(a.def.defName, out ChakraNature n)) Unlock(n, false);
                return;
            }
            int count = ChakraAffinityRules.InnateCount(Rand.Range(0, 100));
            noChakra = count == 0;
            List<int> pool = new List<int> { 0, 1, 2, 3, 4 };
            for (int i = 0; i < count; i++)
            { int index = Rand.Range(0, pool.Count); innate.Add(pool[index]); pool.RemoveAt(index); }
            if (count > 0) primary = innate[Rand.Range(0, innate.Count)];
        }
        public void Unlock(ChakraNature n, bool notify = true)
        {
            if (HasNoChakra || Knows(n)) return;
            acquired.Add((int)n);
            Mokuton.Refresh(parent.pawn);
            if (trainingNature == (int)n) trainingNature = -1;
            if (notify && parent.pawn.Spawned)
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_4DAD11BBB34D", parent.pawn.LabelShort, NatureUtility.Label(n)), parent.pawn, MessageTypeDefOf.PositiveEvent, false);
        }
        public void Study(ChakraNature n, float amount)
        {
            if (!CanStudy(n)) return;
            studies.TryGetValue((int)n, out float old);
            studies[(int)n] = old + Mathf.Max(0f, amount);
            if (studies[(int)n] >= ChakraAffinityRules.RequiredStudy(KnownCount)) Unlock(n);
        }
        public void RecordUse(string ability)
        {
            if (HasNoChakra || !NatureUtility.TryNatureOf(ability, out ChakraNature n)) return;
            practice.TryGetValue((int)n, out float old); practice[(int)n] = old + 1f;
            ChakraUtility.Comp(parent.pawn)?.AddNinjutsuTraining(.06d);
        }
        public void CopyFrom(HediffComp_ChakraAffinity source)
        {
            if (source == null) return;
            initialized = source.initialized; noChakra = source.noChakra; primary = source.primary;
            innate = new List<int>(source.innate); acquired = new List<int>(source.acquired);
            studies = new Dictionary<int, float>(source.studies); practice = new Dictionary<int, float>(source.practice);
            trainingNature = source.trainingNature; taijutsuStudy = source.taijutsuStudy;
        }
        public override string CompLabelInBracketsExtra => HasNoChakra ? NinjutsuSystem.NinjaLocalization.T("NAR_06A534D0DFCA") : NinjutsuSystem.NinjaLocalization.T("NAR_D9E3246B445E") + NatureUtility.Label((ChakraNature)primary);
        public override string CompTipStringExtra => Description();
        public string Description()
        {
            if (HasNoChakra) return NinjutsuSystem.NinjaLocalization.T("NAR_43474EC61AB0");
            string labels(IEnumerable<int> values) => string.Join("、", values.Select(v => NatureUtility.Label((ChakraNature)v)));
            string result = NinjutsuSystem.NinjaLocalization.T("NAR_43735B3473D7", NatureUtility.Label((ChakraNature)primary), labels(innate), (acquired.Count == 0 ? NinjutsuSystem.NinjaLocalization.T("NAR_484D55613910") : labels(acquired)), NinjutsuLevel);
            foreach (int n in Enumerable.Range(0, 5))
            {
                studies.TryGetValue(n, out float progress);
                result += Knows((ChakraNature)n) ? NinjutsuSystem.NinjaLocalization.T("NAR_70E65B9DF30C", NatureUtility.Label((ChakraNature)n), Practice((ChakraNature)n)) :
                    NinjutsuSystem.NinjaLocalization.T("NAR_839014B9048E", NatureUtility.Label((ChakraNature)n), ChakraAffinityRules.RequiredNinjutsu(KnownCount), progress, ChakraAffinityRules.RequiredStudy(KnownCount));
            }
            return result;
        }
        public override void CompPostTick(ref float severityAdjustment)
        {
            if (parent.pawn.IsHashIntervalTick(600)) Mokuton.Refresh(parent.pawn);
        }
        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref initialized, "affinityInitialized"); Scribe_Values.Look(ref noChakra, "noChakra");
            Scribe_Values.Look(ref primary, "primaryNature", -1); Scribe_Values.Look(ref trainingNature, "trainingNature", -1);
            Scribe_Values.Look(ref taijutsuStudy, "taijutsuStudy");
            Scribe_Collections.Look(ref innate, "innateNatures", LookMode.Value);
            Scribe_Collections.Look(ref acquired, "acquiredNatures", LookMode.Value);
            Scribe_Collections.Look(ref studies, "natureStudies", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref practice, "naturePractice", LookMode.Value, LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            { innate ??= new List<int>(); acquired ??= new List<int>(); studies ??= new Dictionary<int, float>(); practice ??= new Dictionary<int, float>(); LongEventHandler.ExecuteWhenFinished(()=>Mokuton.Refresh(parent.pawn)); }
        }
    }

    public static class ChakraAffinityUtility
    {
        public static HediffComp_ChakraAffinity Get(Pawn p)
        {
            List<Hediff> hediffs = p?.health?.hediffSet?.hediffs;
            if (hediffs == null) return null;
            for (int i = 0; i < hediffs.Count; i++)
            {
                HediffComp_ChakraAffinity comp = hediffs[i].TryGetComp<HediffComp_ChakraAffinity>();
                if (comp != null) return comp;
            }
            return null;
        }
        public static HediffComp_ChakraAffinity Ensure(Pawn p, bool newPawn = false)
        {
            if (p?.RaceProps?.Humanlike != true || p.RaceProps.IsMechanoid || p.health?.hediffSet == null) return null;
            HediffComp_ChakraAffinity c = Get(p);
            if (c == null)
            {
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_ChakraAffinity");
                if (def == null) return null;
                c = p.health.AddHediff(def).TryGetComp<HediffComp_ChakraAffinity>();
            }
            c.Initialize(newPawn); return c;
        }
        public static void Copy(Pawn source, Pawn clone)
        { Ensure(clone)?.CopyFrom(Ensure(source)); ChakraUtility.Ensure(clone); }
        public static bool IsTaijutsu(string ability) => TaijutsuUtility.IsSkill(ability) || ability == "NS_EightGates" || ability == "SC_Asakujaku" || ability == "SC_Hirudora" || ability == "SC_Sekizo" || ability == "SC_NightGuy" || ability?.StartsWith("SC_Hyuga", StringComparison.Ordinal) == true;
        public static bool Allowed(Pawn p, string ability, out string reason)
        {
            reason = null;
            if (ability == null || (!ability.StartsWith("NS_") && !ability.StartsWith("SC_"))) return true;
            if (!CloneCreationRules.Allowed(p, ability)) { reason = NinjaLocalization.T("NCD_CloneCannotCreate"); return false; }
            if (SealingArts.Blocked(p, ability, out reason)) return false;
            if(WoodBindings.BlocksChakra(p)&&!IsTaijutsu(ability)){reason="MW_ChakraBound".Translate();return false;}
            if (IsTaijutsu(ability)) return true;
            if(Mokuton.Art(ability)!=null&&!Mokuton.Eligible(p,out reason))return false;
            HediffComp_ChakraAffinity c = Ensure(p);
            if (c == null || c.HasNoChakra) { reason = NinjutsuSystem.NinjaLocalization.T("NAR_0854378CF4CF"); return false; }
            if (NatureUtility.TryNatureOf(ability, out ChakraNature n) && !c.Knows(n))
            { reason = NinjutsuSystem.NinjaLocalization.T("NAR_C7B8DF0899C8", NatureUtility.Label(n)); return false; }
            return true;
        }
        public static void TrainingTick(Pawn p)
        {
            HediffComp_ChakraAffinity c = Ensure(p); if (c == null || c.HasNoChakra) return;
            ChakraUtility.Comp(p)?.AddNinjutsuTraining(.001d);
            if (c.trainingNature >= 0) c.Study((ChakraNature)c.trainingNature, 1f);
        }
    }

    [HarmonyPatch(typeof(PawnGenerator), nameof(PawnGenerator.GeneratePawn), new Type[] { typeof(PawnGenerationRequest) })]
    public static class ChakraAffinityBirthPatch
    { public static void Postfix(Pawn __result) { ChakraAffinityUtility.Ensure(__result, ChakraUtility.Comp(__result) == null); ChakraUtility.Ensure(__result); Mokuton.Refresh(__result); } }

    [HarmonyPatch(typeof(Verb), "get_WarmupTime")]
    public static class ChakraAffinityWarmupPatch
    {
        public static void Postfix(Verb __instance, ref float __result)
        { if (__instance is Verb_CastAbility cast && cast.Ability != null) __result *= NatureUtility.Charge(cast.Ability.pawn, cast.Ability.def.defName); }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.GizmoDisabled))]
    public static class ChakraAffinityGizmoGate
    {
        public static bool Prefix(Ability __instance, ref string reason, ref bool __result)
        { if (ChakraAffinityUtility.Allowed(__instance.pawn, __instance.def.defName, out string blocked)) return true; reason = blocked; __result = true; return false; }
    }
    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class ChakraAffinityCastGate
    {
        public static bool Prefix(Ability __instance, ref bool __result)
        { if (ChakraAffinityUtility.Allowed(__instance.pawn, __instance.def.defName, out string reason)) return true; Messages.Message(reason, __instance.pawn, MessageTypeDefOf.RejectInput, false); __result = false; return false; }
    }

    [HarmonyPatch(typeof(Psycast), nameof(Psycast.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class ChakraAffinityPsycastGate
    {
        public static bool Prefix(Psycast __instance, ref bool __result)
        { if(FiveElementUtility.Restrained(__instance.pawn)){__result=false;return false;}if (ChakraAffinityUtility.Allowed(__instance.pawn, __instance.def.defName, out string reason)) return true; Messages.Message(reason, __instance.pawn, MessageTypeDefOf.RejectInput, false); __result = false; return false; }
    }

    [HarmonyPatch(typeof(Ability), "get_CanCast")]
    public static class ChakraAffinityAiCastGate
    {
        public static bool Prefix(Ability __instance, ref AcceptanceReport __result)
        { if (ChakraAffinityUtility.Allowed(__instance.pawn, __instance.def.defName, out string reason)) return true; __result = new AcceptanceReport(reason); return false; }
    }

    [HarmonyPatch(typeof(Ability), nameof(Ability.Activate), new Type[] { typeof(LocalTargetInfo), typeof(LocalTargetInfo) })]
    public static class SharinganNatureCopyPatch
    {
        public static void Postfix(Ability __instance, bool __result)
        {
            Pawn caster = __instance?.pawn;
            if (!__result || caster?.Spawned != true || !NatureUtility.TryNatureOf(__instance.def.defName, out ChakraNature nature)) return;
            foreach (Pawn watcher in caster.Map.mapPawns.AllPawnsSpawned)
            {
                if (watcher == caster || watcher.Downed || watcher.Position.DistanceTo(caster.Position) > 25f || watcher.abilities == null ||
                    !GenSight.LineOfSight(watcher.Position, caster.Position, caster.Map)) continue;
                if (!watcher.health.hediffSet.hediffs.Any(h => h.def.defName.StartsWith("SC_") &&
                    (h.def.defName.Contains("Tomoe") || h.def.defName.Contains("Sharingan") || h.def.defName.Contains("Mangekyo")))) continue;
                HediffComp_ChakraAffinity profile = ChakraAffinityUtility.Ensure(watcher);
                if (profile?.HasNoChakra == false && !profile.Knows(nature)) profile.Unlock(nature);
            }
        }
    }

    public static class ChakraAffinityCommands
    {
        public static void OpenDevelopmentMenu(Pawn p)
        {
            if (!Prefs.DevMode) return;
            HediffComp_ChakraAffinity c = ChakraAffinityUtility.Get(p);
            if (c == null) return;
            List<FloatMenuOption> options = new List<FloatMenuOption> { new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_0BF4FB755C7E"), () => Reset(p, c, -1)) };
            for (int i = 0; i < 5; i++) { int n = i; options.Add(new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_A15F7A6F8C88") + NatureUtility.Label((ChakraNature)n), () => Reset(p, c, n))); }
            options.Add(new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_04D79238A369"), c.HasNoChakra ? null : (Action)(() => { for (int i = 0; i < 5; i++) c.Unlock((ChakraNature)i); })));
            Find.WindowStack.Add(new FloatMenu(options));
        }
        private static void Reset(Pawn p, HediffComp_ChakraAffinity c, int n)
        {
            c.noChakra = n < 0; c.primary = n; c.innate.Clear(); c.acquired.Clear(); c.trainingNature = -1;
            if (n >= 0) c.innate.Add(n);
            ChakraUtility.Ensure(p);
        }
    }
}
