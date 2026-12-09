using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace NinjaSpecialHeroes
{
    public static class NarutoOriginalSurvival
    {
        private static readonly Action<Pawn_HealthTracker,DamageInfo?,Hediff> Down=
            AccessTools.MethodDelegate<Action<Pawn_HealthTracker,DamageInfo?,Hediff>>(
                AccessTools.Method(typeof(Pawn_HealthTracker),"MakeDowned"));

        public static void KnockOut(Pawn_NarutoOriginal pawn)
        {
            if(pawn?.health?.hediffSet==null||pawn.protectingHealth||pawn.Destroyed)return;
            pawn.protectingHealth=true;
            try
            {
                // Some direct death effects advance an existing disease instead of adding
                // an injury. Stabilize that fatal condition before applying a real downed state.
                for(int pass=0;pass<5&&pawn.health.ShouldBeDead();pass++)
                {
                    foreach(var h in pawn.health.hediffSet.hediffs.ToArray())
                    {
                        // Blood loss kills through a capacity curve, not lethalSeverity.
                        // It must be stabilized explicitly even without a Biotech regeneration gene.
                        if(h.def==HediffDefOf.BloodLoss&&h.Severity>.6f)h.Severity=.6f;
                        // A vital-organ scar plus blood loss can also zero a
                        // required capacity. Emergency stabilization must include
                        // permanent injuries, while retaining their scar identity.
                        else if(h is Hediff_Injury injury)injury.Heal(injury.Severity*.6f);
                        else if(h.def.lethalSeverity>0&&h.def.lethalSeverity<float.MaxValue*.5f&&h.Severity>=h.def.lethalSeverity)
                            h.Severity=h.def.lethalSeverity*.75f;
                    }
                }
                if(pawn.health.ShouldBeDead())
                    foreach(var missing in pawn.health.hediffSet.hediffs.OfType<Hediff_MissingPart>().ToArray())
                    {
                        pawn.health.RestorePart(missing.Part);
                        if(!pawn.health.ShouldBeDead())break;
                    }
                var def=DefDatabase<HediffDef>.GetNamed("NH_NarutoKnockedOut");
                if(!pawn.health.hediffSet.HasHediff(def))pawn.health.AddHediff(def);
                if(!pawn.Downed)Down(pawn.health,null,null);
                pawn.MarkDefeated();
            }
            finally {pawn.protectingHealth=false;}
        }

        private static void EndEncounterKnockout(Pawn_NarutoOriginal pawn)
        {
            var knockout = DefDatabase<HediffDef>.GetNamed("NH_NarutoKnockedOut");
            var marker = pawn.health.hediffSet.GetFirstHediffOfDef(knockout);
            if (marker != null) pawn.health.RemoveHediff(marker);
        }

        internal static void CheckCaptureRecovery(Pawn_NarutoOriginal pawn)
        {
            // Vanilla sets prisoner status before the warden starts carrying the pawn.
            // Wait until Naruto is spawned again so the capture job can finish.
            if (pawn.captureRecoveryChecked || !pawn.Spawned || Current.ProgramState != ProgramState.Playing) return;
            pawn.captureRecoveryChecked = true;
            if (!InColonyCare(pawn)) return;
            EndEncounterKnockout(pawn);
            RestoreIdlePosture(pawn);
        }

        private static bool InColonyCare(Pawn_NarutoOriginal pawn)
            => pawn.IsPrisonerOfColony || (pawn.defeated && pawn.Faction == Faction.OfPlayer);

        internal static void RestoreIdlePosture(Pawn_NarutoOriginal pawn)
        {
            if (Current.ProgramState != ProgramState.Playing || !pawn.initialized || !pawn.Spawned ||
                pawn.Downed || pawn.Dead || !InColonyCare(pawn) || pawn.CurJob != null ||
                pawn.jobs == null || pawn.jobs.posture == PawnPosture.Standing ||
                !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving)) return;

            // A recovered original can retain a lying posture without any bed-rest job.
            pawn.jobs.posture = PawnPosture.Standing;
            pawn.jobs.CheckForJobOverride();
        }

        internal static bool ProtectIncoming(Pawn_NarutoOriginal pawn,Hediff incoming,BodyPartRecord part,out bool lethal)
        {
            lethal=false;
            if(!pawn.initialized||pawn.protectingHealth||incoming==null)return true;
            if(part!=null)incoming.Part=part;
            if(!pawn.health.WouldDieAfterAddingHediff(incoming))return true;
            lethal=true;
            if(incoming is Hediff_MissingPart)return false;
            float severity=incoming.Severity;
            if(incoming.Part!=null)
                severity=Math.Min(severity,Math.Max(0,pawn.health.hediffSet.GetPartHealth(incoming.Part)-.5f));
            if(incoming.def.lethalSeverity>0&&incoming.def.lethalSeverity<float.MaxValue*.5f)
                severity=Math.Min(severity,incoming.def.lethalSeverity*.75f);
            incoming.Severity=severity;
            for(int i=0;i<20&&incoming.Severity>.001f&&pawn.health.WouldDieAfterAddingHediff(incoming);i++)
                incoming.Severity*=.5f;
            return incoming.Severity>.001f&&!pawn.health.WouldDieAfterAddingHediff(incoming);
        }
    }

    [HarmonyPatch(typeof(Pawn_HealthTracker),nameof(Pawn_HealthTracker.AddHediff),
        new[]{typeof(Hediff),typeof(BodyPartRecord),typeof(DamageInfo?),typeof(DamageWorker.DamageResult)})]
    internal static class NarutoFatalInjuryProtection
    {
        [HarmonyPriority(Priority.First+100)]
        private static bool Prefix(Pawn ___pawn,Hediff hediff,BodyPartRecord part,out bool __state)
        {
            __state=false;
            return !(___pawn is Pawn_NarutoOriginal original)||NarutoOriginalSurvival.ProtectIncoming(original,hediff,part,out __state);
        }
        private static void Postfix(Pawn ___pawn,bool __state)
        {if(__state&&___pawn is Pawn_NarutoOriginal original)NarutoOriginalSurvival.KnockOut(original);}
    }
    [HarmonyPatch(typeof(Pawn_HealthTracker),"MakeDowned")]
    internal static class NarutoDefeatedOnDowning
    {
        private static void Postfix(Pawn ___pawn)
        {if(___pawn is Pawn_NarutoOriginal original&&original.Downed)original.MarkDefeated();}
    }
    [HarmonyPatch(typeof(Pawn_HealthTracker), "MakeUndowned")]
    internal static class NarutoRecoveredFromDowning
    {
        private static void Postfix(Pawn ___pawn)
        {
            if (___pawn is Pawn_NarutoOriginal original)
                NarutoOriginalSurvival.RestoreIdlePosture(original);
        }
    }
    [HarmonyPatch(typeof(Pawn_HealthTracker),nameof(Pawn_HealthTracker.SetDead))]
    internal static class NarutoCannotSetDead
    {
        private static bool Prefix(Pawn ___pawn)
        {if(!(___pawn is Pawn_NarutoOriginal original))return true;NarutoOriginalSurvival.KnockOut(original);return false;}
    }
    // Severity can advance without adding a Hediff, including while already
    // downed. Keep the living body viable after native health progression too.
    [HarmonyPatch]
    internal static class NarutoProgressingFatalCondition
    {
        private static IEnumerable<MethodBase> TargetMethods()=>typeof(Pawn_HealthTracker)
            .GetMethods(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)
            .Where(m=>m.Name=="HealthTick"||m.Name=="HealthTickInterval");
        private static void Postfix(Pawn ___pawn)
        {
            if (!(___pawn is Pawn_NarutoOriginal original) || !original.initialized ||
                original.Destroyed || original.Dead || original.protectingHealth) return;

            NarutoOriginalSurvival.CheckCaptureRecovery(original);
            if (original.health.ShouldBeDead()) NarutoOriginalSurvival.KnockOut(original);
        }
    }
}
