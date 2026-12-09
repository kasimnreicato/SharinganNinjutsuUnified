using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public class MapComponent_ShadowCloneSequence : MapComponent
    {
        private List<ShadowCloneBurst> bursts = new List<ShadowCloneBurst>();
        private List<ShadowCloneCharge> charges = new List<ShadowCloneCharge>();
        private List<ShadowCloneSelection> selections = new List<ShadowCloneSelection>();
        public MapComponent_ShadowCloneSequence(Map map) : base(map) { }

        public bool Busy(Pawn caster) => caster != null &&
            (charges.Any(c => c.caster == caster) || bursts.Any(b => b.caster == caster && b.remaining > 0));

        public bool WaterBusy(Pawn caster) => charges.Any(c => c.caster == caster && c.water) || bursts.Any(b => b.caster == caster && b.water);

        // StopDead clears a Goto toil's path without notifying arrival/failure.
        // Hold path ticks instead, so the current job and queued orders can resume.
        public bool HoldsMovement(Pawn caster) => caster != null &&
            charges.Any(c => c.caster == caster && c.ticks > 0);

        public void Cancel(Pawn caster, bool? water = null)
        {
            selections.RemoveAll(c => c.caster == caster);
            charges.RemoveAll(c => c.caster == caster && (!water.HasValue || c.water == water));
            foreach (ShadowCloneBurst burst in bursts.Where(b => b.caster == caster && (!water.HasValue || b.water == water)).ToList())
            { Refund(burst); bursts.Remove(burst); }
            NinjutsuCastFeedback.EndCustom(caster, true);
        }

        public void SelectCount(Pawn caster, int jobId, int count)
        {
            selections.RemoveAll(s => s.caster == caster && s.jobId == jobId);
            selections.Add(new ShadowCloneSelection { caster = caster, jobId = jobId, count = count });
        }

        public bool StartCast(Pawn caster, bool multiple, bool water = false)
        {
            if (!(water ? WaterCloneUtility.CanRequest(caster, out _) : ShadowCloneRules.CanRequest(caster, multiple, out _))) return false;
            ShadowCloneSelection selection = selections.FirstOrDefault(s => s.caster == caster && s.jobId == caster.CurJob?.loadID);
            int requestedCount = selection?.count ?? 0;
            if (selection != null) selections.Remove(selection);
            string ability = water ? "NS_WaterClone" : ShadowCloneRules.AbilityName(multiple);
            int ticks = Mathf.Max(1, Mathf.RoundToInt((multiple ? 180 : 120) * MasteryUtility.ChargeFactor(caster, ability)));
            charges.Add(new ShadowCloneCharge { caster = caster, multiple = multiple, water = water,
                ticks = ticks, totalTicks = ticks, requestedCount = requestedCount, feedbackStarted = true });
            NinjutsuCastFeedback.BeginCustom(caster, ability);
            return true;
        }

        public int Begin(Pawn caster, bool multiple) => Begin(caster, multiple, 0);

        public int Begin(Pawn caster, bool multiple, int requestedCount, bool water = false)
        {
            if (!(water ? WaterCloneUtility.CanRequest(caster, out _) : ShadowCloneRules.CanRequest(caster, multiple, out _))) return 0;
            var chakra = ChakraUtility.PaymentComp(caster);
            int count = water ? WaterCloneRules.Count(chakra?.chakra ?? 0f, ShadowCloneRules.SourceReserve) : ShadowCloneRules.Count(chakra?.chakra ?? 0f, multiple);
            count = ShadowCloneCountMenu.ClampCount(count, requestedCount);
            return Reserve(caster, count, multiple, water) ? count : 0;
        }

        // Preserve the former public entry point. Requested legacy counts cannot
        // bypass the new live-energy thresholds or caps.
        public void Begin(Pawn caster, int count)
        {
            bool multiple = count > 5;
            if (!ShadowCloneRules.CanRequest(caster, multiple, out _)) return;
            int allowed = ShadowCloneRules.Count(ChakraUtility.PaymentComp(caster)?.chakra ?? 0f, multiple);
            Reserve(caster, Mathf.Min(Mathf.Max(0, count), allowed), multiple);
        }

        private bool Reserve(Pawn caster, int count, bool multiple, bool water = false)
        {
            var payer = Puppets227.ResourceOwner(caster);
            var chakra = ChakraUtility.Comp(payer);
            if (count <= 0 || chakra == null || Busy(caster)) return false;
            float sourceShare = Mathf.Max(ShadowCloneRules.SourceReserve, chakra.chakra / (count + 1));
            float share = water ? WaterCloneRules.Share(chakra.chakra, ShadowCloneRules.SourceReserve, count) : Mathf.Max(0f, chakra.chakra - sourceShare) / count;
            float naturalShare = payer == caster ? Mathf.Max(0f, chakra.naturalEnergy) / (count + 1) * (water ? .5f : 1f) : 0f;
            // Reserve the entire burst now. Later casts/spending cannot multiply its energy.
            chakra.chakra -= share * count;
            chakra.naturalEnergy -= naturalShare * count;
            bursts.Add(new ShadowCloneBurst { caster = caster, remaining = count, water = water, multiple = multiple,
                linkedPayment = payer != caster, payer = payer != caster ? payer : null,
                share = share, naturalShare = naturalShare, untilNext = Rand.RangeInclusive(6, 12) });
            ChakraUtility.Comp(caster)?.RecordUse(water ? "NS_WaterClone" : ShadowCloneRules.AbilityName(multiple));
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_C116F5875334", caster.LabelShort, (water ? NinjaLocalization.T("NWC_Name") : multiple ? NinjutsuSystem.NinjaLocalization.T("NAR_B204ADE6521D") : NinjutsuSystem.NinjaLocalization.T("NAR_AC3E57F8B61B")), count),
                caster, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            if (selections.Count > 0 && Find.TickManager.TicksGame % 60 == 0)
                selections.RemoveAll(s => s.caster?.Spawned != true || s.caster.Map != map ||
                    !s.caster.jobs.AllJobs().Any(j => j.loadID == s.jobId));
            for (int i = charges.Count - 1; i >= 0; i--)
            {
                ShadowCloneCharge charge = charges[i];
                Pawn caster = charge.caster;
                if (caster?.Spawned != true || caster.Map != map || caster.Dead || NinjutsuCastState.Interrupted(caster))
                {
                    NinjutsuCastFeedback.EndCustom(caster, true);
                    charges.RemoveAt(i);
                    continue;
                }
                if (!charge.feedbackStarted)
                {
                    NinjutsuCastFeedback.BeginCustom(caster, charge.water ? "NS_WaterClone" : ShadowCloneRules.AbilityName(charge.multiple));
                    charge.feedbackStarted = true;
                }
                NinjutsuCastFeedback.UpdateCustom(caster, 1f - charge.ticks / (float)Mathf.Max(1, charge.totalTicks));
                if (--charge.ticks > 0) continue;
                charges.RemoveAt(i);
                NinjutsuCastFeedback.EndCustom(caster, false);
                // Actual current energy decides the final count; charging never
                // reserves or creates energy before this completion point.
                if (Begin(caster, charge.multiple, charge.requestedCount, charge.water) == 0)
                {
                    if (charge.water) caster.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamed("NS_WaterClone"))?.ResetCooldown();
                    else ShadowCloneRules.ClearFailedCooldown(caster, charge.multiple);
                    Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_BA35520CBEC4"), caster, MessageTypeDefOf.RejectInput, false);
                }
            }
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                ShadowCloneBurst burst = bursts[i];
                if (burst.remaining <= 0) { bursts.RemoveAt(i); continue; }
                if (burst.caster == null || burst.caster.Destroyed || burst.caster.Dead ||
                    !burst.caster.Spawned || burst.caster.Map != map || burst.caster.Downed ||
                    (burst.linkedPayment && (burst.payer == null || Puppets227.ResourceOwner(burst.caster) != burst.payer)))
                {
                    Refund(burst);
                    bursts.RemoveAt(i);
                    continue;
                }
                if (--burst.untilNext > 0) continue;
                Pawn clone = ShadowCloneUtility.Create(burst.caster, burst.water, false, burst.payer);
                if (clone == null)
                {
                    Refund(burst);
                    bursts.RemoveAt(i);
                    continue;
                }
                HediffComp_Chakra chakra = ChakraUtility.Comp(clone);
                if (chakra == null)
                {
                    ShadowCloneUtility.Dissipate(clone, false);
                    Refund(burst);
                    bursts.RemoveAt(i);
                    continue;
                }
                chakra.chakra = Mathf.Min(chakra.Maximum, burst.share);
                // Old serialized bursts have naturalShare=0. They never reserved
                // natural energy, so resuming them must not copy a second pool.
                chakra.naturalEnergy = Mathf.Min(chakra.NaturalEnergyMaximum, burst.naturalShare);
                var sourceChakra = ChakraUtility.Comp(burst.linkedPayment ? burst.payer : burst.caster);
                if (sourceChakra != null)
                {
                    sourceChakra.chakra = Mathf.Min(sourceChakra.Maximum, sourceChakra.chakra + Mathf.Max(0f, burst.share - chakra.chakra));
                    sourceChakra.naturalEnergy = Mathf.Min(sourceChakra.NaturalEnergyMaximum,
                        sourceChakra.naturalEnergy + Mathf.Max(0f, burst.naturalShare - chakra.naturalEnergy));
                }
                if(!burst.water)
                {
                    string ability=ShadowCloneRules.AbilityName(burst.multiple);
                    if(NinjutsuStageAudio.Handles(ability,"release"))
                    {
                        if(!burst.releaseSoundPlayed)
                        {
                            NinjutsuStageAudio.CloneRelease(burst.caster,clone,ability);
                            burst.releaseSoundPlayed=true;
                        }
                    }
                    else NinjutsuAbilitySound.PlayAtCaster(clone,"NS_ShadowClonePuff");
                }
                burst.remaining--;
                if (burst.remaining == 0) bursts.RemoveAt(i);
                else burst.untilNext = Rand.RangeInclusive(6, 12); // 0.1-0.2 seconds at 60 game ticks/s.
            }
        }

        private static void Refund(ShadowCloneBurst burst)
        {
            Pawn payer = burst.linkedPayment ? burst.payer : burst.caster;
            if (payer == null || payer.Dead || payer.Destroyed) return;
            var chakra = ChakraUtility.Comp(payer);
            if (chakra != null)
            {
                chakra.chakra = Mathf.Min(chakra.Maximum, chakra.chakra + burst.share * Mathf.Max(0, burst.remaining));
                chakra.naturalEnergy = Mathf.Min(chakra.NaturalEnergyMaximum,
                    chakra.naturalEnergy + burst.naturalShare * Mathf.Max(0, burst.remaining));
            }
            burst.remaining = 0;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref bursts, "shadowCloneBursts", LookMode.Deep);
            Scribe_Collections.Look(ref charges, "shadowCloneCharges", LookMode.Deep);
            Scribe_Collections.Look(ref selections, "shadowCloneSelections", LookMode.Deep);
            if (selections == null) selections = new List<ShadowCloneSelection>();
            if (bursts == null) bursts = new List<ShadowCloneBurst>();
            if (charges == null) charges = new List<ShadowCloneCharge>();
        }
    }

    [HarmonyPatch(typeof(Pawn_PathFollower), nameof(Pawn_PathFollower.PatherTick), new System.Type[0])]
    internal static class ShadowCloneChargeMovementPatch
    {
        private static bool Prefix(Pawn ___pawn) =>
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(___pawn?.Map))?.HoldsMovement(___pawn) != true;
    }

    public sealed class ShadowCloneSelection : IExposable
    {
        public Pawn caster;
        public int jobId, count;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref jobId, "jobId");
            Scribe_Values.Look(ref count, "count");
        }
    }

    public sealed class ShadowCloneBurst : IExposable
    {
        public Pawn caster;
        public Pawn payer;
        public bool linkedPayment;
        public int remaining;
        public bool water;
        public bool multiple,releaseSoundPlayed;
        public int untilNext;
        public float share;
        public float naturalShare;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref payer, "linkedChakraPayer241");
            Scribe_Values.Look(ref linkedPayment, "usesLinkedChakra241");
            Scribe_Values.Look(ref remaining, "remaining");
            Scribe_Values.Look(ref water, "waterClone", false);
            Scribe_Values.Look(ref multiple,"multipleClone176",false);
            Scribe_Values.Look(ref releaseSoundPlayed,"releaseSoundPlayed176",false);
            Scribe_Values.Look(ref untilNext, "untilNext");
            Scribe_Values.Look(ref share, "share");
            Scribe_Values.Look(ref naturalShare, "naturalShare", 0f);
        }
    }

    public sealed class ShadowCloneCharge : IExposable
    {
        public Pawn caster;
        public bool multiple, water;
        public int ticks, totalTicks, requestedCount;
        public bool feedbackStarted;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref multiple, "multiple", false);
            Scribe_Values.Look(ref water, "waterClone", false);
            Scribe_Values.Look(ref ticks, "ticks");
            Scribe_Values.Look(ref totalTicks, "totalTicks");
            Scribe_Values.Look(ref requestedCount, "requestedCount", 0);
            // Rebuild only the temporary UI feedback after loading; progress and
            // the unfinished generation queue retain their saved values.
            if (Scribe.mode == LoadSaveMode.PostLoadInit) feedbackStarted = false;
        }
    }
}
