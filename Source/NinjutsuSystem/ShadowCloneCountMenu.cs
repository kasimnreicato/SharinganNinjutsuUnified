using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    internal static class ShadowCloneCountMenu
    {
        // Zero is the old save / autonomous cast default: use the live maximum.
        internal static int ClampCount(int maximum, int requested) =>
            requested <= 0 ? Mathf.Max(0, maximum) : Mathf.Min(Mathf.Max(0, maximum), requested);

        internal static void Open(Ability origin,bool singleActor=false)
        {
            bool multiple = origin.def.defName == "NS_MultiShadowClone", water = origin.def.defName == "NS_WaterClone";
            List<Ability> casters = (singleActor?new List<Ability>{origin}:NinjutsuGroupCastUtility.SelectedAbilities(origin))
                .Where(a => NinjutsuGroupCastUtility.Ready(a, out _) && !(water ? WaterCloneUtility.HasDismissible(a.pawn) : ShadowCloneRules.HasDismissible(a.pawn))).ToList();
            int maximum = casters.Select(a => water ? WaterCloneRules.Count(ChakraUtility.PaymentComp(a.pawn)?.chakra ?? 0f, ShadowCloneRules.SourceReserve) : ShadowCloneRules.Count(ChakraUtility.PaymentComp(a.pawn)?.chakra ?? 0f, multiple))
                .DefaultIfEmpty(0).Max();
            if (maximum == 0) return;
            var options = new List<FloatMenuOption>();
            for (int i = 1; i <= maximum; i++)
            {
                int requested = i;
                string label = NinjutsuSystem.NinjaLocalization.T("NAR_521DE0286F5D", i) + (i == maximum ? NinjutsuSystem.NinjaLocalization.T("NAR_F9E19B5CE4EA") : "");
                if (casters.Count > 1) label += NinjutsuSystem.NinjaLocalization.T("NAR_A81C1E56C9F8");
                options.Add(new FloatMenuOption(label, () => Queue(casters, multiple, requested, water)));
            }
            options.Add(new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_2CD0F3BE8738"), () => { }));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void Queue(List<Ability> casters, bool multiple, int requested, bool water)
        {
            int queued = 0;
            foreach (Ability ability in casters)
            {
                Pawn pawn = ability.pawn;
                if (water ? WaterCloneUtility.HasDismissible(pawn) : ShadowCloneRules.HasDismissible(pawn)) continue;
                LocalTargetInfo target = new LocalTargetInfo(pawn);
                if (!NinjutsuGroupCastUtility.Valid(ability, target)) continue;
                int count = ClampCount(water ? WaterCloneRules.Count(ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f, ShadowCloneRules.SourceReserve) : ShadowCloneRules.Count(ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f, multiple), requested);
                if (count <= 0) continue;
                var oldJobs = new HashSet<int>(pawn.jobs.AllJobs().Select(j => j.loadID));
                ability.QueueCastingJob(target, LocalTargetInfo.Invalid);
                // Associate the choice with the actual job, so cancelled or AI casts
                // cannot accidentally consume a previous player's selection.
                var job = pawn.jobs.AllJobs().FirstOrDefault(j => j.ability == ability && !oldJobs.Contains(j.loadID));
                if (job == null) continue;
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ShadowCloneSequence>(pawn.Map)).SelectCount(pawn, job.loadID, count);
                queued++;
            }
            if (queued == 0)
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_9CEBA8F6C7E9"), MessageTypeDefOf.RejectInput, false);
        }
    }
}
