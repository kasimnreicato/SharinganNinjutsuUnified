using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public class CompProperties_EightGates : CompProperties_AbilityEffect
    {
        public HediffDef activeHediff;
        public CompProperties_EightGates() => compClass = typeof(CompAbilityEffect_EightGates);
    }

    public class CompAbilityEffect_EightGates : CompAbilityEffect
    {
        public override bool AICanTargetNow(LocalTargetInfo target) => false;
        public new CompProperties_EightGates Props => (CompProperties_EightGates)props;
        private static readonly string[] Names = { "NAR_9B48F1CB9D5A", "NAR_7F57BFFC743A", "NAR_853D447D9323", "NAR_C147054EECFC", "NAR_4936E81E93C4", "NAR_7BB58EB63D5B", "NAR_484B5D7E4CBA", "NAR_10144CCE401F", "NAR_8FB395D61C0E" };
        private static readonly string[] Notes =
        {
            NinjutsuSystem.NinjaLocalization.T("NAR_BC7A75F48BD6"),
            NinjutsuSystem.NinjaLocalization.T("NAR_7AFA12E4DE05"),
            NinjutsuSystem.NinjaLocalization.T("NAR_0C0929A76A32"),
            NinjutsuSystem.NinjaLocalization.T("NAR_28C96912F9AE"),
            NinjutsuSystem.NinjaLocalization.T("NAR_93F001238451"),
            NinjutsuSystem.NinjaLocalization.T("NAR_A3435B014B1B"),
            NinjutsuSystem.NinjaLocalization.T("NAR_00E67E8B9204"),
            NinjutsuSystem.NinjaLocalization.T("NAR_83DED6288064"),
            NinjutsuSystem.NinjaLocalization.T("NAR_C96753CC5463")
        };

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn pawn = parent.pawn;
            if (pawn == null || Props.activeHediff == null) return;
            if (!EightGatesTrainingUtility.HasLearned(pawn))
            {
                Messages.Message(NinjaLocalization.T("NAR_GatesNeedLearning"), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            EightGatesTrainingUtility.Ensure(pawn);
            Hediff current = pawn.health.hediffSet.GetFirstHediffOfDef(Props.activeHediff);
            int currentGate = current == null ? 0 : Mathf.Clamp(Mathf.RoundToInt(current.Severity), 1, 8);
            if (currentGate == 8)
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_C75A3D76C11E"), pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }

            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (int gate = 0; gate <= 8; gate++)
            {
                int selected = gate;
                string prefix = selected == currentGate ? NinjutsuSystem.NinjaLocalization.T("NAR_6FBC49EC2DD2") : string.Empty;
                string label = selected == 0 ? prefix + NinjutsuSystem.NinjaLocalization.T(Names[selected]) : prefix + NinjutsuSystem.NinjaLocalization.T("NAR_86E9A7CBBCD6", selected, NinjutsuSystem.NinjaLocalization.T(Names[selected]));
                bool allowed = EightGatesTrainingUtility.CanOpen(pawn, selected, out string reason);
                if (!allowed) label += NinjutsuSystem.NinjaLocalization.T("NAR_25D5BB083E4B");
                System.Action action = allowed ? () => SetGate(pawn, selected) : (System.Action)null;
                options.Add(new FloatMenuOption(label, action, MenuOptionPriority.Default, null, null, 29f, rect =>
                {
                    NinjaTooltip167.Region(rect, NinjaLocalization.T("NUI_GateHelp") + (allowed ? string.Empty : "\n" + reason));
                    return false;
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private void SetGate(Pawn pawn, int gate)
        {
            if (!EightGatesTrainingUtility.CanOpen(pawn, gate, out string reason))
            {
                Messages.Message(reason, pawn, MessageTypeDefOf.RejectInput, false);
                return;
            }
            Hediff current = pawn.health.hediffSet.GetFirstHediffOfDef(Props.activeHediff);
            if (gate == 0)
            {
                if (current != null) pawn.health.RemoveHediff(current);
                EightGatesTrainingUtility.NotifyGateChanged(pawn, 0);
                EightGatesVisualUtility.Sync(pawn, 0);
                EightGatesVisualUtility.StopNightGuy(pawn);
                pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                return;
            }
            if (current != null && Mathf.RoundToInt(current.Severity) == gate) return;
            if (!TaijutsuUtility.Ensure(pawn).Spend(TaijutsuUtility.GateRequirements[gate] * .25f)) return;
            if (current == null)
            {
                current = HediffMaker.MakeHediff(Props.activeHediff, pawn);
                current.Severity = gate;
                pawn.health.AddHediff(current);
            }
            else current.Severity = gate;
            EightGatesTrainingUtility.NotifyGateChanged(pawn, gate);
            EightGatesVisualUtility.Sync(pawn, gate);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            ChakraUtility.Comp(pawn)?.RecordUse(parent.def.defName);
            if (pawn.Spawned)
                EightGatesVisualUtility.EmitVapor(pawn, gate, Mathf.Min(12, gate + 5));
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_4600E440E6A0", pawn.LabelShort, gate, NinjutsuSystem.NinjaLocalization.T(Names[gate])), pawn, gate >= 7 ? MessageTypeDefOf.ThreatBig : MessageTypeDefOf.PositiveEvent, false);
        }

    }

    public class HediffCompProperties_EightGates : HediffCompProperties
    {
        public HediffCompProperties_EightGates() => compClass = typeof(HediffComp_EightGates);
    }

    public class HediffComp_EightGates : HediffComp
    {
        private int ticks;
        private int deathGateTicks;
        private int Gate => Mathf.Clamp(Mathf.RoundToInt(parent.Severity), 1, 8);

        public override string CompTipStringExtra => Gate == 8
            ? NinjutsuSystem.NinjaLocalization.T("NAR_AB61C9AFDC23", Mathf.Max(0, 3600 - deathGateTicks) / 60f)
            : NinjutsuSystem.NinjaLocalization.T("NAR_E2E83E8E2E95", Gate);

        internal void CopyRuntimeFrom(HediffComp_EightGates source)
        {
            if (source == null) return;
            ticks = source.ticks;
            deathGateTicks = source.deathGateTicks;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref ticks, "eightGatesTicks");
            Scribe_Values.Look(ref deathGateTicks, "deathGateTicks");
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn == null || !EightGatesTrainingUtility.SynchronizeActiveState(pawn, parent)) return;
            ticks++;
            int gate = Gate;
            var stamina = TaijutsuUtility.Ensure(pawn);
            if (stamina != null)
            {
                stamina.stamina = Mathf.Max(0f, stamina.stamina - TaijutsuUtility.GateDrain(gate, pawn) / 60f);
                if (gate < 8 && stamina.stamina <= .001f)
                {
                    pawn.health.RemoveHediff(parent);
                    if (pawn.IsColonistPlayerControlled) Messages.Message(NinjaLocalization.T("NAR_StaminaGateClosed", pawn.LabelShort), pawn, MessageTypeDefOf.NeutralEvent, false);
                    return;
                }
            }
            if (ticks % 60 == 0) EightGatesVisualUtility.Sync(pawn, gate);
            int particleInterval = gate <= 2 ? 9 : gate <= 6 ? 6 : 4;
            if (pawn.Spawned && ticks % particleInterval == 0)
            {
                int count = gate <= 2 ? 2 : gate <= 6 ? 3 : 4;
                EightGatesVisualUtility.EmitVapor(pawn, gate, count);
            }
            if (gate >= 4 && ticks % 300 == 0)
            {
                float damage = new[] { 0f, 0f, 0f, 0f, 0.5f, 0.9f, 1.4f, 2f, 2.5f }[gate];
                pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt, damage, 2f, -1f, pawn));
            }
            if (gate == 8)
            {
                deathGateTicks++;
                if (deathGateTicks >= 3600 && !pawn.Dead)
                {
                    Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_001B953E1C4F", pawn.LabelShort), pawn, MessageTypeDefOf.ThreatBig, false);
                    EightGatesVisualUtility.Sync(pawn, 0);
                    pawn.health.RemoveHediff(parent);
                    pawn.Drawer?.renderer?.SetAllGraphicsDirty();
                    pawn.Kill(null);
                }
            }
            else deathGateTicks = 0;
        }

        public override void CompPostPostRemoved()
        {
            base.CompPostPostRemoved();
            EightGatesTrainingUtility.NotifyGateRemoved(parent.pawn, Gate);
            EightGatesVisualUtility.Sync(parent.pawn, 0);
            EightGatesVisualUtility.StopNightGuy(parent.pawn);
        }
    }

    public static class EightGatesVisualUtility
    {
        public static System.Action<Pawn, int> GreenParticles;
        public static System.Action<Pawn, int, int> AuraParticles;
        private static readonly string[] VisualDefs = { "NS_EightGatesAuraGreen", "NS_EightGatesAuraBlue", "NS_EightGatesAuraRed" };

        public static void Sync(Pawn pawn, int gate)
        {
            if (pawn?.health?.hediffSet == null) return;
            string wanted = gate >= 8 ? VisualDefs[2] : gate == 7 ? VisualDefs[1] : gate >= 1 ? VisualDefs[0] : null;
            bool changed = false;
            foreach (string name in VisualDefs)
            {
                HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
                if (def == null) continue;
                Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(def);
                if (name == wanted)
                {
                    if (existing == null) { pawn.health.AddHediff(def); changed = true; }
                }
                else if (existing != null) { pawn.health.RemoveHediff(existing); changed = true; }
            }
            if (changed) pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        public static void EmitVapor(Pawn pawn, int gate, int count)
        {
            if (pawn?.Spawned != true || pawn.Map == null || gate <= 0) return;
            if (AuraParticles != null) { AuraParticles(pawn, count, gate <= 6 ? 0 : gate == 7 ? 1 : 2); return; }
            if (gate <= 6) { GreenParticles?.Invoke(pawn, count); return; }
            Color color = gate >= 8 ? new Color(1f, 0.1f, 0.05f, 0.78f)
                : gate == 7 ? new Color(0.1f, 0.55f, 1f, 0.78f)
                : new Color(0.12f, 0.95f, 0.28f, 0.78f);
            for (int i = 0; i < count * 5; i++)
            {
                float angle = Rand.Range(0f, 360f);
                float radians = angle * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
                Vector3 pos = pawn.DrawPos + radial * Rand.Range(0.82f, 1.15f);
                if (!pos.ToIntVec3().InBounds(pawn.Map)) continue;
                FleckCreationData fleck = FleckMaker.GetDataStatic(pos, pawn.Map,
                    FleckDefOf.DustPuffThick, Rand.Range(0.38f, 0.55f));
                fleck.instanceColor = color;
                fleck.velocityAngle = angle;
                fleck.velocitySpeed = 1.6f;
                fleck.solidTimeOverride = 0.22f;
                pawn.Map.flecks.CreateFleck(fleck);
            }
        }

        public static void StopNightGuy(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null) return;
            HediffDef dashDef = DefDatabase<HediffDef>.GetNamedSilentFail("SC_NightGuyDash");
            Hediff dash = dashDef == null ? null : pawn.health.hediffSet.GetFirstHediffOfDef(dashDef);
            if (dash != null) pawn.health.RemoveHediff(dash);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(PawnCapacityUtility), nameof(PawnCapacityUtility.CalculateCapacityLevel))]
    public static class EightGatesMovingCapacityPatch
    {
        public static void Postfix(HediffSet diffSet, PawnCapacityDef capacity, ref float __result)
        {
            if (capacity != PawnCapacityDefOf.Moving || diffSet?.pawn == null) return;
            Hediff gates = diffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamedSilentFail("NS_EightGatesActive"));
            int gate = gates == null ? 0 : Mathf.RoundToInt(gates.Severity);
            if (gate < 6) return;
            float minimum = gate == 6 ? 2.2f : gate == 7 ? 2.7f : 3.5f;
            __result = Mathf.Max(__result, minimum);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class EightGatesDeathCleanupPatch
    {
        public static void Prefix(Pawn __instance)
        {
            if (__instance?.health?.hediffSet == null) return;
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("NS_EightGatesActive");
            Hediff gates = def == null ? null : __instance.health.hediffSet.GetFirstHediffOfDef(def);
            if (gates != null) __instance.health.RemoveHediff(gates);
            EightGatesVisualUtility.Sync(__instance, 0);
            __instance.Drawer?.renderer?.SetAllGraphicsDirty();
        }
    }
}
