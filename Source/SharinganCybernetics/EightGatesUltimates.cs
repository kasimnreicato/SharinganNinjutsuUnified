using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SharinganCybernetics
{
    // ────────────────────────────────────────────────────────────────
    // 八门遁甲奥义扩展
    //   第六门·景门 —— 朝孔雀：连续十轮火焰弹群齐射（孔雀开屏）
    //   第七门·惊门 —— 昼虎：压缩空气弹以神罗天征式行进波推向目标后剧烈爆破
    //   第八门·死门 —— 夕象：远程空气炮五连击（行进波），每次攻击后快速
    //                         移位（可见高速移动，非瞬移）继续炮击
    //   第八门·死门 —— 夜凯：生命凝聚红色巨龙，超远距离冲刺，沿途完整毁灭
    //                         并烧出焦土走廊，终点小范围必杀（不伤及自身）
    // 能力在开启对应门数时自动习得（只需开过一次），但施放时必须处于
    // 对应门数及以上的开启状态。
    // ────────────────────────────────────────────────────────────────

    /// <summary>读取八门遁甲当前门数的工具。</summary>
    public static class EightGatesUltimateUtility
    {
        private static HediffDef gatesHediffDef;
        private static PropertyInfo gateProp;

        /// <summary>当前开启的门数，未开启返回 0。</summary>
        public static int CurrentGate(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return 0;
            if (gatesHediffDef == null)
                gatesHediffDef = DefDatabase<HediffDef>.GetNamedSilentFail("NS_EightGatesActive");
            if (gatesHediffDef == null) return 0;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(gatesHediffDef);
            if (h == null) return 0;
            HediffComp_EightGates comp = h.TryGetComp<HediffComp_EightGates>();
            if (comp == null) return 0;
            if (gateProp == null)
                gateProp = AccessTools.Property(typeof(HediffComp_EightGates), "Gate");
            if (gateProp == null) return 0;
            try { return (int)gateProp.GetValue(comp); }
            catch { return 0; }
        }

        public static string GateLabel(int gate)
        {
            return gate > 0 ? NinjutsuSystem.NinjaLocalization.T("NAR_AF50A0FE2A50") + gate + NinjutsuSystem.NinjaLocalization.T("NAR_C0F31A102088") : NinjutsuSystem.NinjaLocalization.T("NAR_3CFFA9757B69");
        }
    }

    /// <summary>
    /// 开门授权补丁：门数达到 6/7/8 时自动习得对应奥义（习得后永久保留）。
    /// </summary>
    [HarmonyPatch(typeof(HediffComp_EightGates), "CompPostTick")]
    public static class EightGatesUltimateGrantPatch
    {
        private static readonly PropertyInfo GateProp =
            AccessTools.Property(typeof(HediffComp_EightGates), "Gate");

        public static void Postfix(HediffComp_EightGates __instance)
        {
            Pawn pawn = __instance.Pawn;
            if (pawn == null || pawn.Dead || pawn.abilities == null) return;
            if (!pawn.IsHashIntervalTick(240)) return;
            Sync(pawn);
        }

        internal static void Sync(Pawn pawn)
        {
            if(pawn==null||pawn.Dead||pawn.abilities==null||!EightGatesTrainingUtility.HasLearned(pawn))return;
            int gate=EightGatesUltimateUtility.CurrentGate(pawn);
            if (gate >= 6) Grant(pawn, "SC_Asakujaku", NinjutsuSystem.NinjaLocalization.T("NAR_4BA13D3E7842"));
            if (gate >= 7) Grant(pawn, "SC_Hirudora", NinjutsuSystem.NinjaLocalization.T("NAR_AD34C9AF4E7E"));
            if (gate >= 8)
            {
                Grant(pawn, "SC_Sekizo", NinjutsuSystem.NinjaLocalization.T("NAR_3CEE50B36EF3"));
                Grant(pawn, "SC_NightGuy", NinjutsuSystem.NinjaLocalization.T("NAR_2C2F727664EB"));
            }
        }

        private static void Grant(Pawn pawn, string defName, string label)
        {
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(defName);
            if (def == null || pawn.abilities.GetAbility(def) != null || !TaijutsuUtility.MeetsLearningRequirement(pawn, defName)) return;
            pawn.abilities.GainAbility(def);
            Messages.Message(
                pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_7A782BDE4052") + label + "」！",
                pawn, MessageTypeDefOf.PositiveEvent);
        }
    }

    [HarmonyPatch(typeof(CompAbilityEffect_EightGates), "SetGate")]
    internal static class EightGatesImmediateUltimateGrant
    {
        private static void Postfix(Pawn pawn)=>EightGatesUltimateGrantPatch.Sync(pawn);
    }

    /// <summary>八门奥义基类：施放时校验门数门槛。</summary>
    public abstract class CompAbilityEffect_GateTechnique : CompAbilityEffect
    {
        public abstract int RequiredGate { get; }
        protected virtual string TrainingTechnique => null;

        public override bool GizmoDisabled(out string reason)
        {
            int gate = EightGatesUltimateUtility.CurrentGate(parent.pawn);
            if (gate < RequiredGate)
            {
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_E9DFA900F935") + RequiredGate + NinjutsuSystem.NinjaLocalization.T("NAR_18E7DE69F45D")
                    + EightGatesUltimateUtility.GateLabel(gate) + "）";
                return true;
            }
            if (TrainingTechnique != null && !EightGatesTrainingUtility.CanUseTechnique(
                parent.pawn, TrainingTechnique, out reason)) return true;
            return base.GizmoDisabled(out reason);
        }
    }

    // ── 空气炮行进波（神罗天征式推进效果） ─────────────────────────────
    // 昼虎与夕象共用：冲击波以固定速度从施术者推向目标，沿途留下压缩
    // 空气视觉轨迹，到达终点后按类型结算（昼虎大爆破 / 夕象小范围重击）。

    public class GameComponent_AirCannonWaves : GameComponent
    {
        public enum WaveKind { Hirudora, Sekizo }
        private const float SekizoVisualOverrun = 12f;

        private class AirWave
        {
            public Pawn caster;
            public Map map;
            public IntVec3 targetCell;
            public Vector3 origin;
            public Vector3 direction;
            public Vector3 visualEnd;
            public float impactDistance;
            public float totalDistance;
            public float traveled;
            public bool impacted;
            public float speed;
            public float width;
            public float damage;
            public WaveKind kind;
            public int sequenceId;
            public int strikeNumber;
            public float nextBlastDistance = 2f;
            public readonly HashSet<Pawn> carriedPawns = new HashSet<Pawn>();
        }

        private sealed class SekizoTrail
        {
            public Map map;
            public int sequenceId;
            public Vector3 start;
            public Vector3 end;
            public int expiresAt;
            public Mesh mesh;
        }

        private static GameComponent_AirCannonWaves current;
        private readonly List<AirWave> waves = new List<AirWave>();
        private readonly List<SekizoTrail> sekizoTrails = new List<SekizoTrail>();
        private List<HirudoraDiffraction> hirudoraDiffractions = new List<HirudoraDiffraction>();

        private sealed class HirudoraDiffraction : IExposable
        {
            public Pawn caster;
            public Map map;
            public IntVec3 center;
            public Vector3 direction;
            public int startTick;
            public float blastRadius = 15f, fanLength = 24f, power = 1f;
            public HashSet<IntVec3> affectedCells = new HashSet<IntVec3>();
            public HashSet<int> affectedThings = new HashSet<int>();

            public void ExposeData()
            {
                Scribe_References.Look(ref caster, "caster");
                Scribe_References.Look(ref map, "map");
                Scribe_Values.Look(ref center, "center", IntVec3.Invalid);
                Scribe_Values.Look(ref direction, "direction");
                Scribe_Values.Look(ref startTick, "startTick");
                Scribe_Values.Look(ref blastRadius,"blastRadius",15f);
                Scribe_Values.Look(ref fanLength,"fanLength",24f);
                Scribe_Values.Look(ref power,"growthPower",1f);
                Scribe_Collections.Look(ref affectedCells, "affectedCells", LookMode.Value);
                Scribe_Collections.Look(ref affectedThings, "affectedThings", LookMode.Value);
                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    if (affectedCells == null) affectedCells = new HashSet<IntVec3>();
                    if (affectedThings == null) affectedThings = new HashSet<int>();
                }
            }
        }

        public GameComponent_AirCannonWaves(Game game) { current = this; }

        /// <summary>昼虎：重型压缩空气弹，缓慢推进后剧烈爆破。</summary>
        public static bool LaunchHirudora(Pawn caster, IntVec3 target)
        {
            if (caster?.Spawned != true || caster.Dead || caster.Map == null
                || !target.InBounds(caster.Map) || EightGatesUltimateUtility.CurrentGate(caster) < 7
                || !EightGatesTrainingUtility.CanUseTechnique(caster, "SC_Hirudora", out string reason)) return false;
            AddWave(new AirWave
            {
                caster = caster, map = caster.Map, targetCell = target,
                speed = 0.6f, width = 3.4f * NinjutsuSystem.NinjutsuGrowth.Range(caster,"SC_Hirudora"), kind = WaveKind.Hirudora
            });
            return true;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref hirudoraDiffractions, "hirudoraDiffractions", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (hirudoraDiffractions == null) hirudoraDiffractions = new List<HirudoraDiffraction>();
                hirudoraDiffractions.RemoveAll(w => w == null || w.map == null || !w.center.InBounds(w.map));
                current = this;
            }
        }

        /// <summary>夕象：轻型空气炮，快速推进后小范围重击。</summary>
        public static void LaunchSekizo(Pawn caster, IntVec3 target, float damage,
            int sequenceId, int strikeNumber)
        {
            AddWave(new AirWave
            {
                caster = caster, map = caster.Map, targetCell = target,
                speed = 1.3f, width = 1.0f, damage = damage*NinjutsuSystem.BeastBondGameplay.Physical(caster), kind = WaveKind.Sekizo,
                sequenceId = sequenceId, strikeNumber = strikeNumber
            });
        }

        private static void AddWave(AirWave wave)
        {
            if (wave.caster == null || wave.map == null) return;
            wave.origin = wave.caster.Position.ToVector3();
            if (wave.kind == WaveKind.Hirudora) wave.origin = wave.caster.Position.ToVector3Shifted();
            wave.visualEnd = wave.targetCell.ToVector3Shifted();
            Vector3 dir = (wave.targetCell - wave.caster.Position).ToVector3();
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.04f)
            {
                wave.origin = wave.caster.DrawPos;
                if (wave.kind == WaveKind.Hirudora) wave.direction = Vector3.forward;
                Impact(wave); // 贴身距离直接结算
                return;
            }
            wave.impactDistance = dir.magnitude;
            wave.totalDistance = wave.impactDistance;
            dir.Normalize();
            wave.direction = dir;
            if (wave.kind == WaveKind.Sekizo)
            {
                // The impact stays on the selected cell; only the white air
                // front and persistent tapered corridor continue beyond it.
                for (float extra = SekizoVisualOverrun; extra >= 0.5f; extra -= 0.5f)
                {
                    if (!(wave.targetCell.ToVector3() + dir * extra).ToIntVec3().InBounds(wave.map))
                        continue;
                    wave.totalDistance += extra;
                    wave.visualEnd += dir * extra;
                    break;
                }
            }
            if (current != null) current.waves.Add(wave);
            else Impact(wave); // 兜底：组件不可用时直接结算
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            int now = Find.TickManager.TicksGame;
            for (int i = hirudoraDiffractions.Count - 1; i >= 0; i--)
            {
                HirudoraDiffraction diffraction = hirudoraDiffractions[i];
                int age = now - diffraction.startTick;
                if (diffraction.map == null || age < 0)
                {
                    hirudoraDiffractions.RemoveAt(i);
                    continue;
                }
                float radius = diffraction.fanLength * Mathf.Clamp01((age + 1f) / 24f);
                ApplyHirudoraDiffraction(diffraction, radius);
                HirudoraPressureVisual.TrackDiffraction(diffraction.map, diffraction.GetHashCode(),
                    diffraction.center, diffraction.direction, radius);
                if (age >= 23) hirudoraDiffractions.RemoveAt(i);
            }
            for (int i = sekizoTrails.Count - 1; i >= 0; i--)
                if (sekizoTrails[i].map == null || now >= sekizoTrails[i].expiresAt)
                {
                    if (sekizoTrails[i].mesh != null) UnityEngine.Object.Destroy(sekizoTrails[i].mesh);
                    sekizoTrails.RemoveAt(i);
                }
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                AirWave wave = waves[i];
                if (wave.map == null || wave.caster == null || wave.caster.Destroyed)
                {
                    waves.RemoveAt(i);
                    continue;
                }
                wave.traveled = Mathf.Min(wave.totalDistance, wave.traveled + wave.speed);
                IntVec3 cell = (wave.origin + wave.direction * wave.traveled).ToIntVec3();

                // The white air front is rendered above walls and keeps moving
                // toward the selected cell even if the path crosses a wall.
                if (cell.InBounds(wave.map))
                {
                    if (wave.kind == WaveKind.Hirudora)
                    {
                        HirudoraPressureVisual.TrackTravel(wave.map, wave.GetHashCode(),
                            wave.origin + wave.direction * wave.traveled, wave.direction);
                        WhiteAirWaveVisual.Emit(cell, wave.map, wave.width);
                        PushHirudoraPawns(wave, cell);
                        if (wave.traveled >= wave.nextBlastDistance
                            && wave.traveled < wave.totalDistance - 1f)
                        {
                            // The travelling front is visual only; all damage
                            // is reserved for the final target-cell explosion.
                            WhiteAirWaveVisual.Burst(cell, wave.map, 2.5f);
                            wave.nextBlastDistance += 2.5f;
                        }
                    }
                    else
                    {
                        FleckMaker.Static(cell, wave.map, FleckDefOf.PsycastAreaEffect, wave.width);
                        FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted(), wave.map,
                            wave.width * 0.7f, new Color(1f, 1f, 1f, 0.65f));
                    }
                }

                if (wave.kind == WaveKind.Sekizo && !wave.impacted
                    && wave.traveled >= wave.impactDistance)
                {
                    wave.impacted = true;
                    Impact(wave);
                }

                if (wave.traveled >= wave.totalDistance)
                {
                    waves.RemoveAt(i);
                    if (!wave.impacted) Impact(wave);
                }
            }
        }

        public override void GameComponentUpdate()
        {
            base.GameComponentUpdate();
            Map visibleMap = Find.CurrentMap;
            if (visibleMap == null) return;
            int now = Find.TickManager.TicksGame;
            foreach (SekizoTrail trail in sekizoTrails)
            {
                if (trail.map != visibleMap) continue;
                SekizoTrailVisual.Draw(trail.mesh);
            }
        }

        private static void Impact(AirWave wave)
        {
            if (wave.map == null) return;
            IntVec3 center = wave.targetCell;
            NinjutsuSystem.NinjutsuStageAudio.Impact(wave.caster,wave.kind==WaveKind.Hirudora?"SC_Hirudora":"SC_Sekizo",center,wave.map);
            if (wave.kind == WaveKind.Hirudora)
            {
                PushHirudoraPawns(wave, center);
                DetonateHirudora(wave.caster, wave.map, center, wave.direction);
                return;
            }

            // Every foot lands in an actual explosion at its aimed cell.
            using (NinjutsuSystem.ShadowCloneNinjutsuSafety.Begin(wave.caster))
                GenExplosion.DoExplosion(center, wave.map, 1.45f, DamageDefOf.Bomb,
                    wave.caster, Mathf.RoundToInt(wave.damage), 0.75f,
                    ignoredThings: NinjutsuSystem.ShadowCloneNinjutsuSafety.ExplosionIgnored(wave.caster, wave.map));
            WhiteAirWaveVisual.Burst(center, wave.map, 2.8f);
            FleckMaker.ThrowAirPuffUp(center.ToVector3Shifted(), wave.map);
            if (current != null && wave.strikeNumber > 0)
                current.RecordSekizoTrail(wave);
            string[] labels = { NinjutsuSystem.NinjaLocalization.T("NAR_8D2F5B984ACD"), NinjutsuSystem.NinjaLocalization.T("NAR_B1AE9192BB61"), NinjutsuSystem.NinjaLocalization.T("NAR_8C1E3F64AB01"), NinjutsuSystem.NinjaLocalization.T("NAR_B9300D143F4F"), NinjutsuSystem.NinjaLocalization.T("NAR_E7938D8F2A70") };
            if (wave.strikeNumber >= 1 && wave.strikeNumber <= labels.Length)
                MoteMaker.ThrowText(center.ToVector3Shifted(), wave.map,
                    labels[wave.strikeNumber - 1], Color.white, 2.6f);
        }

        private static void PushHirudoraPawns(AirWave wave, IntVec3 front)
        {
            if (!front.InBounds(wave.map)) return;
            foreach (IntVec3 scan in GenRadial.RadialCellsAround(front, wave.width + 0.5f, true))
            {
                if (!scan.InBounds(wave.map)) continue;
                foreach (Thing thing in scan.GetThingList(wave.map))
                {
                    Pawn pawn = thing as Pawn;
                    if (pawn != null && pawn != wave.caster && pawn.Spawned && !pawn.Dead &&
                        !NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(wave.caster, pawn))
                        wave.carriedPawns.Add(pawn);
                }
            }
            IntVec3 destination = front;
            if (!destination.Standable(wave.map))
                destination = GenRadial.RadialCellsAround(front, 8f, true)
                    .Where(c => c.InBounds(wave.map) && c.Standable(wave.map))
                    .OrderBy(c => c.DistanceToSquared(front))
                    .FirstOrDefault();
            if (!destination.IsValid || !destination.Standable(wave.map)) return;
            foreach (Pawn pawn in wave.carriedPawns.ToList())
            {
                if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map != wave.map ||
                    NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(wave.caster, pawn))
                {
                    wave.carriedPawns.Remove(pawn);
                    continue;
                }
                if (pawn.Position == destination) continue;
                pawn.pather?.StopDead();
                pawn.Position = destination;
                pawn.Notify_Teleported(true, false);
            }
        }

        private void RecordSekizoTrail(AirWave wave)
        {
            int now = Find.TickManager.TicksGame;
            sekizoTrails.Add(new SekizoTrail
            {
                map = wave.map, sequenceId = wave.sequenceId,
                start = wave.origin, end = wave.visualEnd,
                expiresAt = now + 600,
                mesh = SekizoTrailVisual.Create(wave.origin, wave.visualEnd)
            });
            if (wave.strikeNumber == 5)
            {
                foreach (SekizoTrail trail in sekizoTrails)
                    if (trail.sequenceId == wave.sequenceId && trail.map == wave.map)
                        trail.expiresAt = now + 30;
            }
        }

        /// <summary>昼虎着弹：大范围高额爆破（施术者在远处，不受波及）。</summary>
        private static void DetonateHirudora(Pawn caster, Map map, IntVec3 cell, Vector3 direction)
        {
            if (map == null || !cell.InBounds(map)) return;
            HirudoraDiffraction diffraction = new HirudoraDiffraction
            {
                caster = caster, map = map, center = cell,
                direction = HirudoraPressureUtility.Heading(direction),
                startTick = Find.TickManager.TicksGame,
                blastRadius = HirudoraPressureUtility.BlastFor(caster), fanLength = HirudoraPressureUtility.FanFor(caster),
                power = NinjutsuSystem.NinjutsuGrowth.Power(caster,"SC_Hirudora")
            };
            // The vanilla explosion resolves over several ticks. Reserve every
            // Thing in its circle before it starts, including multi-cell buildings,
            // so moving victims cannot also take the fan's extra pressure damage.
            foreach (IntVec3 blastCell in GenRadial.RadialCellsAround(cell,
                diffraction.blastRadius, true))
                if (blastCell.InBounds(map))
                    foreach (Thing thing in blastCell.GetThingList(map))
                        diffraction.affectedThings.Add(thing.thingIDNumber);
            using (NinjutsuSystem.ShadowCloneNinjutsuSafety.Begin(caster))
                GenExplosion.DoExplosion(cell, map, diffraction.blastRadius,
                    DamageDefOf.Bomb, caster, Mathf.RoundToInt(260 * diffraction.power), 0.6f,
                    ignoredThings: NinjutsuSystem.ShadowCloneNinjutsuSafety.ExplosionIgnored(caster, map));
            WhiteAirWaveVisual.Burst(cell, map, 8f * NinjutsuSystem.NinjutsuGrowth.Range(caster,"SC_Hirudora"));
            HirudoraPressureVisual.EmitImpact(map, cell);
            if (current != null) current.hirudoraDiffractions.Add(diffraction);
            else ApplyHirudoraDiffraction(diffraction, diffraction.fanLength);
        }

        private static void ApplyHirudoraDiffraction(HirudoraDiffraction wave, float radius)
        {
            foreach (IntVec3 cell in HirudoraPressureUtility.FanCells(wave.center,
                wave.direction, wave.map, radius, includeBlast: false, blastRadius: wave.blastRadius))
            {
                if (!wave.affectedCells.Add(cell)) continue;
                float distance = cell.DistanceTo(wave.center);
                float damage = Mathf.Lerp(220f, 110f, Mathf.InverseLerp(
                    wave.blastRadius, wave.fanLength, distance));
                foreach (Thing thing in cell.GetThingList(wave.map).ToList())
                {
                    if (thing == null || thing.Destroyed || thing == wave.caster || !thing.def.destroyable
                        || NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(wave.caster, thing)
                        || !wave.affectedThings.Add(thing.thingIDNumber)) continue;
                    if (thing is Pawn pawn && pawn.Dead) continue;
                    NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(thing,
                        new DamageInfo(DamageDefOf.Blunt, damage * wave.power, 0.7f, -1f, wave.caster));
                }
            }
        }
    }

    // ── 第六门·朝孔雀（连续十轮齐射） ─────────────────────────────────

    public class CompProperties_Asakujaku : CompProperties_AbilityEffect
    {
        public HediffDef channelHediff;

        public CompProperties_Asakujaku()
        {
            compClass = typeof(CompAbilityEffect_Asakujaku);
        }
    }

    /// <summary>朝孔雀：启动十轮连续火焰弹齐射。</summary>
    public class CompAbilityEffect_Asakujaku : CompAbilityEffect_GateTechnique
    {
        public override int RequiredGate => 6;
        protected override string TrainingTechnique => "SC_Asakujaku";
        private new CompProperties_Asakujaku Props => (CompProperties_Asakujaku)props;

        public override bool GizmoDisabled(out string reason)
        {
            if (Props.channelHediff != null && parent.pawn?.health?.hediffSet
                .GetFirstHediffOfDef(Props.channelHediff) != null)
            {
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_D004389DA976");
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn pawn = parent.pawn;
            if (pawn?.Spawned != true || pawn.Dead || Props.channelHediff == null
                || !target.Cell.InBounds(pawn.Map) || GizmoDisabled(out string reason)) return;
            base.Apply(target, dest);
            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(Props.channelHediff);
            if (hediff != null) return;
            hediff = pawn.health.AddHediff(Props.channelHediff);
            HediffComp_AsakujakuChannel comp = hediff.TryGetComp<HediffComp_AsakujakuChannel>();
            if (comp == null || !comp.Begin(target.Cell))
            {
                pawn.health.RemoveHediff(hediff);
                return;
            }
            EightGatesTrainingUtility.RecordTechniqueUse(pawn, TrainingTechnique);
            NinjutsuSystem.NinjutsuPractice.Record(pawn,TrainingTechnique);
            FleckMaker.ThrowDustPuff(pawn.Position, pawn.Map, 1.6f);
        }
    }

    public class HediffCompProperties_AsakujakuChannel : HediffCompProperties
    {
        public ThingDef projectileDef;
        public int projectileCount = 10;  // 每轮弹数
        public float spreadRadius = 2.8f;
        public int volleyCount = 10;      // 齐射轮数
        public int intervalTicks = 15;    // 轮间隔

        public HediffCompProperties_AsakujakuChannel()
        {
            compClass = typeof(HediffComp_AsakujakuChannel);
        }
    }

    /// <summary>朝孔雀齐射状态机：按间隔连续释放十轮火焰弹群。</summary>
    public class HediffComp_AsakujakuChannel : HediffComp
    {
        public IntVec3 targetCell = IntVec3.Invalid;
        public int volleysFired;
        public int nextVolleyTick = -1;

        private HediffCompProperties_AsakujakuChannel Props =>
            (HediffCompProperties_AsakujakuChannel)props;

        public bool Begin(IntVec3 cell)
        {
            if (nextVolleyTick >= 0 || Pawn?.Spawned != true || Pawn.Dead
                || !cell.InBounds(Pawn.Map) || EightGatesUltimateUtility.CurrentGate(Pawn) < 6
                || !EightGatesTrainingUtility.CanUseTechnique(Pawn, "SC_Asakujaku", out string reason)
                || (Props.projectileDef ?? DefDatabase<ThingDef>.GetNamedSilentFail(
                    "SC_AsakujakuProjectile")) == null) return false;
            targetCell = cell;
            volleysFired = 0;
            nextVolleyTick = Find.TickManager.TicksGame + 5;
            return true;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref targetCell, "targetCell", IntVec3.Invalid);
            Scribe_Values.Look(ref volleysFired, "volleysFired");
            Scribe_Values.Look(ref nextVolleyTick, "nextVolleyTick", -1);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.Downed || pawn.Map == null || !targetCell.IsValid
                || EightGatesUltimateUtility.CurrentGate(pawn) < 6)
            {
                RemoveSelf(pawn);
                return;
            }
            if (nextVolleyTick < 0 || Find.TickManager.TicksGame < nextVolleyTick) return;
            FireVolley(pawn);
        }

        private void FireVolley(Pawn pawn)
        {
            Map map = pawn.Map;
            ThingDef projDef = Props.projectileDef
                ?? DefDatabase<ThingDef>.GetNamedSilentFail("SC_AsakujakuProjectile");
            if (projDef == null)
            {
                RemoveSelf(pawn);
                return;
            }

            // 一轮孔雀开屏式火焰弹群
            for (int i = 0; i < Props.projectileCount; i++)
            {
                Vector2 off = Rand.UnitVector2 * Rand.Range(0.3f, Props.spreadRadius * NinjutsuSystem.NinjutsuGrowth.Range(pawn,"SC_Asakujaku"));
                IntVec3 aim = targetCell + new IntVec3((int)Math.Round(off.x), 0, (int)Math.Round(off.y));
                aim.x = Mathf.Clamp(aim.x, 0, map.Size.x - 1);
                aim.z = Mathf.Clamp(aim.z, 0, map.Size.z - 1);
                Projectile proj = (Projectile)GenSpawn.Spawn(projDef, pawn.Position, map);
                proj.Launch(pawn, pawn.DrawPos, aim, aim, ProjectileHitFlags.All, false);
            }
            // 每轮齐射直接在落区引燃数处火点，保证范围燃烧效果
            for (int i = 0; i < 4; i++)
            {
                Vector2 off = Rand.UnitVector2 * Rand.Range(0f, Props.spreadRadius * NinjutsuSystem.NinjutsuGrowth.Range(pawn,"SC_Asakujaku"));
                IntVec3 burnCell = targetCell + new IntVec3((int)Math.Round(off.x), 0, (int)Math.Round(off.y));
                if (burnCell.InBounds(map))
                    NinjutsuSystem.NinjutsuGroundFire.TryIgniteNative(burnCell, map, pawn, 0.9f);
            }
            FleckMaker.ThrowDustPuff(pawn.Position, map, 1.4f);

            volleysFired++;
            if (volleysFired >= Props.volleyCount)
            {
                RemoveSelf(pawn);
            }
            else
            {
                nextVolleyTick = Find.TickManager.TicksGame + Props.intervalTicks;
            }
        }

        private void RemoveSelf(Pawn pawn)
        {
            if (pawn != null && parent != null && pawn.health != null
                && pawn.health.hediffSet.hediffs.Contains(parent))
                pawn.health.RemoveHediff(parent);
        }

        public override string CompTipStringExtra =>
            NinjutsuSystem.NinjaLocalization.T("NAR_612442641E8A") + (volleysFired + 1) + " / " + Props.volleyCount + NinjutsuSystem.NinjaLocalization.T("NAR_C3AF8AAFB1CC");
    }

    /// <summary>朝孔雀火焰弹：每发在落点形成一格火焰爆炸。</summary>
    public class Projectile_Asakujaku : Bullet
    {
        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            // Bullet.Impact destroys the projectile; capture map and cell first.
            Map map = Map;
            IntVec3 cell = Position;
            Thing source = launcher;
            base.Impact(hitThing, blockedByShield);
            if (blockedByShield || map == null || !cell.InBounds(map)) return;
            NinjutsuSystem.NinjutsuStageAudio.Impact(source as Pawn,"SC_Asakujaku",cell,map);
            using (NinjutsuSystem.ShadowCloneNinjutsuSafety.Begin(source as Pawn))
                GenExplosion.DoExplosion(cell, map, NinjutsuSystem.NinjutsuGrowth.Range(source as Pawn,"SC_Asakujaku"), DamageDefOf.Flame, source, Mathf.RoundToInt(26 * NinjutsuSystem.NinjutsuGrowth.Power(source as Pawn,"SC_Asakujaku")), 0f,
                    weapon: def, projectile: def,
                    ignoredThings: NinjutsuSystem.ShadowCloneNinjutsuSafety.ExplosionIgnored(source as Pawn, map));
            NinjutsuSystem.NinjutsuGroundFire.TryIgniteNative(cell, map, source, 0.8f);
        }
    }

    // ── 第七门·昼虎（行进波压缩空气炮） ────────────────────────────────

    /// <summary>昼虎：打出压缩空气弹，以可见的推进波飞向目标后剧烈爆破。</summary>
    public class CompAbilityEffect_Hirudora : CompAbilityEffect_GateTechnique
    {
        public override int RequiredGate => 7;
        protected override string TrainingTechnique => "SC_Hirudora";

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            base.DrawEffectPreview(target);
            if (target.IsValid && parent.pawn?.Map != null)
            {
                Pawn pawn = parent.pawn;
                GenDraw.DrawFieldEdges(HirudoraPressureUtility.PreviewCells(pawn.Position,
                    target.Cell, pawn.Map), Color.white);
            }
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn pawn = parent.pawn;
            if (pawn?.Spawned != true || pawn.Dead || !target.Cell.InBounds(pawn.Map)
                || GizmoDisabled(out string reason)) return;
            base.Apply(target, dest);
            if (!GameComponent_AirCannonWaves.LaunchHirudora(pawn, target.Cell)) return;
            EightGatesTrainingUtility.RecordTechniqueUse(pawn, TrainingTechnique);
            NinjutsuSystem.NinjutsuPractice.Record(pawn,TrainingTechnique);
            FleckMaker.ThrowDustPuff(pawn.Position, pawn.Map, 2f);
            FleckMaker.Static(pawn.Position, pawn.Map, FleckDefOf.PsycastAreaEffect, 2.5f);
            Messages.Message(
                pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_FE0C13348B55"),
                pawn, MessageTypeDefOf.ThreatBig);
        }
    }

    // ── 第八门·夕象（远程空气炮 + 快速移位） ───────────────────────────

    /// <summary>夕象：对目标发动五次远程空气炮，每次攻击后快速移位继续炮击。</summary>
    public class CompAbilityEffect_Sekizo : CompAbilityEffect_GateTechnique
    {
        public override int RequiredGate => 8;
        private static HediffDef channelDef;

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn pawn = parent.pawn;
            if (pawn?.Spawned != true || !target.IsValid || !target.Cell.InBounds(pawn.Map)) return;
            base.Apply(target, dest);
            if (channelDef == null)
                channelDef = DefDatabase<HediffDef>.GetNamedSilentFail("SC_SekizoChannel");
            if (channelDef == null)
            {
                Log.Error(NinjutsuSystem.NinjaLocalization.T("NAR_2717EE8BA9F5"));
                return;
            }

            Hediff hediff = pawn.health.hediffSet.GetFirstHediffOfDef(channelDef);
            if (hediff == null)
                hediff = pawn.health.AddHediff(channelDef);
            HediffComp_SekizoChannel comp = hediff.TryGetComp<HediffComp_SekizoChannel>();
            if (comp != null)
                comp.Begin(target);

            FleckMaker.ThrowDustPuff(pawn.Position, pawn.Map, 2f);
        }
    }

    public class HediffCompProperties_SekizoChannel : HediffCompProperties
    {
        public HediffCompProperties_SekizoChannel()
        {
            compClass = typeof(HediffComp_SekizoChannel);
        }
    }

    /// <summary>夕象连击状态机：远程空气炮 + 可见的高速环绕移位。</summary>
    public class HediffComp_SekizoChannel : HediffComp
    {
        public Thing target;
        public IntVec3 lastTargetCell = IntVec3.Invalid;
        public IntVec3 lastFiringCell = IntVec3.Invalid;
        public int strikes;
        public int nextStrikeTick = -1;
        public int sequenceId;
        private bool repositionAfterPause;

        private const int PauseTicks = 60;
        private const int MaxStrikes = 5;
        private const float DashSpeed = 2f;     // 移位速度（可见高速移动，非瞬移）
        private const float MinFireRange = 10f; // 距目标的随机站位范围
        private const float MaxFireRange = 15f;

        private bool dashing;
        private Vector3 dashPos;
        private IntVec3 dashDest = IntVec3.Invalid;
        private float orbitAngle = -1f;

        public void Begin(Pawn newTarget) => Begin(new LocalTargetInfo(newTarget));

        public void Begin(LocalTargetInfo newTarget)
        {
            target = newTarget.Thing;
            lastTargetCell = newTarget.Cell;
            lastFiringCell = IntVec3.Invalid;
            strikes = 0;
            sequenceId = Gen.HashCombineInt(target?.thingIDNumber ?? lastTargetCell.GetHashCode(), Find.TickManager.TicksGame);
            nextStrikeTick = Find.TickManager.TicksGame + 8;
            dashing = false;
            repositionAfterPause = false;
            dashDest = IntVec3.Invalid;
            orbitAngle = -1f;
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref target, "target");
            Scribe_Values.Look(ref lastTargetCell, "lastTargetCell", IntVec3.Invalid);
            Scribe_Values.Look(ref lastFiringCell, "lastFiringCell", IntVec3.Invalid);
            Scribe_Values.Look(ref strikes, "strikes");
            Scribe_Values.Look(ref nextStrikeTick, "nextStrikeTick", -1);
            Scribe_Values.Look(ref sequenceId, "sequenceId");
            Scribe_Values.Look(ref repositionAfterPause, "repositionAfterPause");
            Scribe_Values.Look(ref dashing, "dashing");
            Scribe_Values.Look(ref dashPos, "dashPos");
            Scribe_Values.Look(ref dashDest, "dashDest", IntVec3.Invalid);
            Scribe_Values.Look(ref orbitAngle, "orbitAngle", -1f);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.Map == null) { RemoveSelf(pawn); return; }
            if (target != null && !target.Destroyed && target.Map == pawn.Map)
                lastTargetCell = target.Position;
            if (!lastTargetCell.IsValid) { RemoveSelf(pawn); return; }

            if (nextStrikeTick < 0 || Find.TickManager.TicksGame < nextStrikeTick) return;
            if (repositionAfterPause)
            {
                if (!StartDash(pawn))
                {
                    // Never allow a second shot from the same cell. Try another
                    // firing spot shortly if this area is temporarily blocked.
                    nextStrikeTick = Find.TickManager.TicksGame + 15;
                    return;
                }
                repositionAfterPause = false;
            }
            if (dashing)
            {
                AdvanceDash(pawn);
                if (dashing) return;
            }
            if (strikes > 0 && pawn.Position == lastFiringCell)
            {
                repositionAfterPause = true;
                nextStrikeTick = Find.TickManager.TicksGame + 15;
                return;
            }
            Strike(pawn);
        }

        private void Strike(Pawn pawn)
        {
            int idx = strikes;
            lastFiringCell = pawn.Position;

            // 远程空气炮：行进波射向目标当前位置（伤害逐击递增）
            float dmg = 65f + 45f * idx;
            GameComponent_AirCannonWaves.LaunchSekizo(pawn, lastTargetCell,
                dmg, sequenceId, idx + 1);

            strikes++;
            if (strikes >= MaxStrikes)
            {
                RemoveSelf(pawn);
                return;
            }
            // Start the one-second pause after this wave reaches its target.
            int flightTicks = Mathf.CeilToInt(pawn.Position.DistanceTo(lastTargetCell) / 1.3f);
            nextStrikeTick = Find.TickManager.TicksGame + flightTicks + PauseTicks;
            repositionAfterPause = true;
        }

        /// <summary>在目标周围随机角度与随机距离选炮击位，并开始高速移位。</summary>
        private bool StartDash(Pawn pawn)
        {
            Map map = pawn.Map;
            if (orbitAngle < 0f)
            {
                Vector3 fromTarget = (pawn.Position - lastTargetCell).ToVector3();
                orbitAngle = Mathf.Atan2(fromTarget.z, fromTarget.x);
            }
            IntVec3 dest = IntVec3.Invalid;
            Vector3 center = lastTargetCell.ToVector3();
            float minRangeSq = MinFireRange * MinFireRange;
            float maxRangeSq = MaxFireRange * MaxFireRange;
            for (int attempt = 0; attempt < 16 && !dest.IsValid; attempt++)
            {
                float angle = orbitAngle + Mathf.Deg2Rad * Rand.Range(45f, 315f);
                float radius = Rand.Range(MinFireRange, MaxFireRange);
                IntVec3 desired = (center + new Vector3(
                    Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius).ToIntVec3();
                foreach (IntVec3 c in GenRadial.RadialCellsAround(desired, 2f, true)
                    .OrderBy(c => c.DistanceToSquared(desired)))
                {
                    if (!c.InBounds(map) || !c.Standable(map) || c.Fogged(map)
                        || c.DistanceToSquared(lastTargetCell) < minRangeSq
                        || c.DistanceToSquared(lastTargetCell) > maxRangeSq
                        || c.DistanceToSquared(pawn.Position) < 9
                        || c.DistanceToSquared(lastFiringCell) < 9) continue;
                    dest = c;
                    break;
                }
            }
            if (!dest.IsValid)
            {
                List<IntVec3> fallback = GenRadial.RadialCellsAround(lastTargetCell,
                        MaxFireRange, false)
                    .Where(c => c.InBounds(map) && c.Standable(map) && !c.Fogged(map)
                        && c.DistanceToSquared(lastTargetCell) >= minRangeSq
                        && c.DistanceToSquared(pawn.Position) >= 9
                        && c.DistanceToSquared(lastFiringCell) >= 9)
                    .ToList();
                if (fallback.Count > 0) dest = fallback.RandomElement();
            }
            if (!dest.IsValid) return false;
            Vector3 fromTargetAtDest = (dest - lastTargetCell).ToVector3();
            orbitAngle = Mathf.Atan2(fromTargetAtDest.z, fromTargetAtDest.x);
            dashing = true;
            dashDest = dest;
            dashPos = pawn.Position.ToVector3();
            pawn.pather.StopDead();
            return true;
        }

        /// <summary>以可见的高速步伐移向新炮击位（每 tick 2 格）。</summary>
        private void AdvanceDash(Pawn pawn)
        {
            Map map = pawn.Map;
            Vector3 destV = dashDest.ToVector3();
            Vector3 delta = destV - dashPos;
            delta.y = 0f;
            if (delta.magnitude <= DashSpeed)
            {
                pawn.Position = dashDest;
                pawn.Notify_Teleported(true, false);
                FleckMaker.ThrowDustPuff(dashDest, map, 1.4f);
                dashing = false;
                return;
            }
            dashPos += delta.normalized * DashSpeed;
            IntVec3 cell = dashPos.ToIntVec3();
            if (cell != pawn.Position && cell.InBounds(map) && cell.Walkable(map))
            {
                FleckMaker.ThrowDustPuff(pawn.Position, map, 1.2f);
                pawn.Position = cell;
                pawn.Notify_Teleported(true, false);
            }
        }

        private void RemoveSelf(Pawn pawn)
        {
            if (pawn != null && parent != null && pawn.health != null
                && pawn.health.hediffSet.hediffs.Contains(parent))
                pawn.health.RemoveHediff(parent);
        }

        public override string CompTipStringExtra
        {
            get
            {
                if (target == null) return null;
                return NinjutsuSystem.NinjaLocalization.T("NAR_0FBCA1125B4A") + target.LabelShort + NinjutsuSystem.NinjaLocalization.T("NAR_8C41BFB8ECB9") + (strikes + 1) + " / " + MaxStrikes + NinjutsuSystem.NinjaLocalization.T("NAR_6E2604AD09AA");
            }
        }
    }

    // ── 第八门·夜凯 ─────────────────────────────────────────────────

    /// <summary>夜凯：集气时涌出红色蒸汽，随后超远距离冲刺并在终点结算。</summary>
    public class CompAbilityEffect_NightGuy : CompAbilityEffect_GateTechnique
    {
        public override int RequiredGate => 8;
        private static HediffDef dashDef;

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            base.DrawEffectPreview(target);
            if (target.IsValid && parent.pawn?.Map != null)
                GenDraw.DrawRadiusRing(target.Cell, GameComponent_NightGuyImpactWave.MaxRadius);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            if (EightGatesUltimateUtility.CurrentGate(pawn) < 8) return;
            if (dashDef == null)
                dashDef = DefDatabase<HediffDef>.GetNamedSilentFail("SC_NightGuyDash");
            if (dashDef == null)
            {
                Log.Error(NinjutsuSystem.NinjaLocalization.T("NAR_9C936B948B8D"));
                return;
            }

            Hediff old = pawn.health.hediffSet.GetFirstHediffOfDef(dashDef);
            if (old != null) pawn.health.RemoveHediff(old);

            Hediff hediff = pawn.health.AddHediff(dashDef);
            HediffComp_NightGuyDash comp = hediff.TryGetComp<HediffComp_NightGuyDash>();
            if (comp != null)
                comp.Begin(target.Cell);

            Messages.Message(
                pawn.LabelShortCap + NinjutsuSystem.NinjaLocalization.T("NAR_1C102DE77C87"),
                pawn, MessageTypeDefOf.ThreatBig);
        }
    }

    public class HediffCompProperties_NightGuyDash : HediffCompProperties
    {
        public HediffCompProperties_NightGuyDash()
        {
            compClass = typeof(HediffComp_NightGuyDash);
        }
    }

    /// <summary>夜凯冲刺状态机：高速推进，沿途逐格完整毁灭并烧出焦土走廊，终点结算。</summary>
    public class HediffComp_NightGuyDash : HediffComp
    {
        public IntVec3 targetCell = IntVec3.Invalid;
        private const int ChargeTicks = 180;
        private int chargeTicksRemaining;
        internal bool IsCharging => chargeTicksRemaining > 0;
        internal float ChargeProgress => 1f - chargeTicksRemaining / (float)ChargeTicks;

        // 冲刺速度由慢到快：起步 0.35 格/tick，接近终点时线性加速到 1.6 格/tick
        private const float StartSpeed = 0.35f;
        private const float MaxSpeed = 1.6f;
        private const float ArriveDistance = 1.3f;
        private const float CorridorRadius = 2.0f; // 沿途范围伤害半径（已翻倍）
        private Vector3 exactPos;
        private Vector3 dashDirection;
        private float initialDistance = -1f;
        private static ThingDef ashFilth;

        public void Begin(IntVec3 cell)
        {
            targetCell = cell;
            exactPos = Pawn.Position.ToVector3();
            dashDirection = (cell - Pawn.Position).ToVector3().normalized;
            initialDistance = Pawn.Position.DistanceTo(cell);
            chargeTicksRemaining = ChargeTicks;
            NightGuySteamVisual.EmitCharge(Pawn, 0f, dashDirection, initialDistance);
            if (Pawn != null && Pawn.pather != null)
                Pawn.pather.StopDead();
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref targetCell, "targetCell", IntVec3.Invalid);
            Scribe_Values.Look(ref exactPos, "exactPos");
            Scribe_Values.Look(ref dashDirection, "nightGuyDirection");
            Scribe_Values.Look(ref initialDistance, "initialDistance", -1f);
            Scribe_Values.Look(ref chargeTicksRemaining, "nightGuyChargeTicksRemaining", 0);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = Pawn;
            if (pawn == null || pawn.Dead || pawn.Map == null || !targetCell.IsValid)
            {
                RemoveSelf(pawn);
                return;
            }
            if (EightGatesUltimateUtility.CurrentGate(pawn) < 8)
            {
                RemoveSelf(pawn);
                return;
            }
            if (exactPos == default(Vector3))
                exactPos = pawn.Position.ToVector3();
            if (initialDistance < 0f)
                initialDistance = pawn.Position.DistanceTo(targetCell);
            // Old saves did not record heading. Retain the original heading
            // once available so the follow-through still travels forward at arrival.
            if (dashDirection.sqrMagnitude < 0.001f)
            {
                dashDirection = (targetCell - pawn.Position).ToVector3().normalized;
                if (dashDirection.sqrMagnitude < 0.001f) dashDirection = Vector3.forward;
            }

            if (chargeTicksRemaining > 0)
            {
                pawn.pather?.StopDead();
                NightGuySteamVisual.EmitCharge(pawn,
                    ChargeProgress, dashDirection, initialDistance);
                chargeTicksRemaining--;
                if (chargeTicksRemaining == 0)
                {
                    exactPos = pawn.Position.ToVector3();
                    initialDistance = pawn.Position.DistanceTo(targetCell);
                    dashDirection = (targetCell - pawn.Position).ToVector3().normalized;
                    if (dashDirection.sqrMagnitude < 0.001f) dashDirection = Vector3.forward;
                }
                return;
            }

            Map map = pawn.Map;
            if (pawn.Position.DistanceTo(targetCell) <= ArriveDistance)
            {
                FinalStrike(pawn, map, targetCell);
                RemoveSelf(pawn);
                return;
            }
            Vector3 previousDrawPos = pawn.DrawPos;
            StepOnce(pawn, map);
            if (pawn.Spawned && pawn.health.hediffSet.hediffs.Contains(parent))
            {
                float dashProgress = initialDistance > .01f
                    ? Mathf.Clamp01(1f - pawn.Position.DistanceTo(targetCell) / initialDistance)
                    : 1f;
                NightGuySteamVisual.EmitDash(pawn, previousDrawPos, pawn.DrawPos, dashDirection,
                    initialDistance, dashProgress);
                NightGuyShockwaveVisual.TrackDash(pawn, dashDirection);
            }
        }

        /// <summary>当前冲刺速度：由慢到快，随行程进度线性提升。</summary>
        private float CurrentSpeed(Pawn pawn)
        {
            if (initialDistance <= 0.01f) return MaxSpeed;
            float remaining = pawn.Position.DistanceTo(targetCell);
            float progress = Mathf.Clamp01(1f - remaining / initialDistance);
            return Mathf.Lerp(StartSpeed, MaxSpeed, progress);
        }

        /// <summary>向目标推进，并对途经的每一格（含加宽走廊）完整毁灭与烧焦。</summary>
        private void StepOnce(Pawn pawn, Map map)
        {
            IntVec3 prevCell = pawn.Position;
            Vector3 dir = (targetCell - prevCell).ToVector3();
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return;
            dir.Normalize();

            exactPos += dir * CurrentSpeed(pawn);
            IntVec3 newCell = exactPos.ToIntVec3();
            if (newCell == prevCell) return; // 本 tick 尚未跨格

            // 沿途伤害：从角色到目标的完整路径，逐格+插值格结算，范围半径翻倍
            foreach (IntVec3 c in LineCells(prevCell, newCell))
            {
                foreach (IntVec3 n in GenRadial.RadialCellsAround(c, CorridorRadius, true))
                {
                    DestroyAt(pawn, n, map, killPawns: true);
                    Scorch(n, map);
                }
            }

            if (newCell.InBounds(map) && newCell.Walkable(map))
            {
                pawn.Position = newCell;
                // resetTweenedPos: true——角色贴图同步重置到冲击轨迹前端，不再落后于动画
                pawn.Notify_Teleported(true, true);
            }
            else
            {
                // 前方彻底无法通行（如深水），在当前位置提前结算
                FinalStrike(pawn, map, prevCell);
                RemoveSelf(pawn);
            }
        }

        /// <summary>两点之间的完整插值格序列，保证路径无遗漏。</summary>
        private static IEnumerable<IntVec3> LineCells(IntVec3 a, IntVec3 b)
        {
            Vector3 start = a.ToVector3();
            Vector3 end = b.ToVector3();
            float dist = (end - start).magnitude;
            int steps = Math.Max(1, Mathf.CeilToInt(dist * 2f));
            HashSet<IntVec3> seen = new HashSet<IntVec3>();
            for (int i = 0; i <= steps; i++)
            {
                IntVec3 c = Vector3.Lerp(start, end, i / (float)steps).ToIntVec3();
                if (seen.Add(c)) yield return c;
            }
        }

        /// <summary>毁灭指定格内的建筑、植物与物品；killPawns 时顺带格杀生物。</summary>
        internal static void DestroyAt(Pawn caster, IntVec3 cell, Map map, bool killPawns)
        {
            if (!cell.InBounds(map)) return;
            List<Thing> things = cell.GetThingList(map);
            for (int i = things.Count - 1; i >= 0; i--)
            {
                Thing t = things[i];
                if (t == null || t.Destroyed || t == caster) continue;
                if (t is Pawn p)
                {
                    if (NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, p)) continue;
                    if (killPawns && !p.Dead)
                        NinjutsuSystem.NinjutsuNonlethal.KnockOut(p,caster);
                    continue;
                }
                if (!t.def.destroyable || !NinjutsuSystem.NinjutsuDestruction.Allows(t)) continue;
                // 毁灭沿途一切物体：建筑、植物、物品
                if (t.def.category == ThingCategory.Building
                    || t.def.category == ThingCategory.Plant
                    || t.def.category == ThingCategory.Item)
                {
                    t.Destroy(DestroyMode.Vanish);
                }
            }
        }

        /// <summary>夜凯沿途与落点留下可清扫的原版灰烬。</summary>
        internal static void Scorch(IntVec3 cell, Map map)
        {
            if (!cell.InBounds(map)) return;
            TerrainDef current = cell.GetTerrain(map);
            if (current == null || current.HasTag("Water")) return;
            ashFilth = ashFilth ?? DefDatabase<ThingDef>.GetNamedSilentFail("Filth_Ash");
            if (ashFilth == null) return;
            FilthMaker.TryMakeFilth(cell, map, ashFilth);
            FilthMaker.TryMakeFilth(cell, map, ashFilth);
        }

        /// <summary>
        /// 终点结算：启动向外扩散的冲击波，再处理自身反噬。
        /// 全程排除施术者——夜凯的范围伤害不会杀死自己。
        /// </summary>
        private void FinalStrike(Pawn pawn, Map map, IntVec3 center)
        {
            GameComponent_NightGuyImpactWave.Launch(pawn, map, center);
            bool dragonSteam = NightGuySteamVisual.Strike(pawn);
            NightGuyVaporVisual.EmitImpactBurst(center, map, !dragonSteam);
            NightGuyShockwaveVisual.LaunchFollowThrough(pawn, map, center, dashDirection);
            DefDatabase<SoundDef>.GetNamedSilentFail("Explosion_Bomb")
                ?.PlayOneShot(new TargetInfo(center, map));

            // 反噬：双腿重创 + 严重虚脱
            foreach (BodyPartRecord part in pawn.RaceProps.body.GetPartsWithDef(BodyPartDefOf.Leg))
            {
                pawn.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 22f, 0.5f, -1f, null, part));
            }
            HediffDef recoil = DefDatabase<HediffDef>.GetNamedSilentFail("SC_NightGuyRecoil");
            if (recoil != null) pawn.health.AddHediff(recoil);

            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_6C867996C981"), new TargetInfo(center, map), MessageTypeDefOf.ThreatBig);
        }

        internal static void ApplyMoveLock(Pawn p, int ticks)
        {
            HediffDef lockDef = DefDatabase<HediffDef>.GetNamedSilentFail("SC_NightGuyLock");
            if (lockDef == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(lockDef);
            if (h == null)
                h = p.health.AddHediff(lockDef);
            HediffComp_Disappears dis = h.TryGetComp<HediffComp_Disappears>();
            if (dis != null) dis.ticksToDisappear = ticks;
        }

        private void RemoveSelf(Pawn pawn)
        {
            if (pawn != null && parent != null && pawn.health != null
                && pawn.health.hediffSet.hediffs.Contains(parent))
                pawn.health.RemoveHediff(parent);
        }

        public override string CompTipStringExtra => chargeTicksRemaining > 0
            ? NinjutsuSystem.NinjaLocalization.T("NAR_3CFE0CFA8C7E", chargeTicksRemaining / 60f)
            : NinjutsuSystem.NinjaLocalization.T("NAR_477201306758");
    }

    // Each cell is resolved only when the expanding red ring reaches it.
    // Keeping this in a GameComponent lets the impact finish if the caster dies.
    public class GameComponent_NightGuyImpactWave : GameComponent
    {
        internal const float MaxRadius = 20f;
        private const float LethalRadius = 2.9f;
        private const int ExpansionTicks = 75;
        private const int VisualHoldTicks = 12;

        private sealed class ImpactWave : IExposable
        {
            public Pawn caster;
            public Map map;
            public IntVec3 center;
            public int startTick;
            public float radius;
            public HashSet<IntVec3> affectedCells = new HashSet<IntVec3>();
            public HashSet<Pawn> affectedPawns = new HashSet<Pawn>();

            public void ExposeData()
            {
                // Dead/discarded victims can lose their corpse during the blast;
                // only living victims need to survive in the once-hit set.
                if (Scribe.mode == LoadSaveMode.Saving)
                    affectedPawns.RemoveWhere(p => p == null || p.Destroyed || p.Dead);
                Scribe_References.Look(ref caster, "caster");
                Scribe_References.Look(ref map, "map");
                Scribe_Values.Look(ref center, "center", IntVec3.Invalid);
                Scribe_Values.Look(ref startTick, "startTick");
                Scribe_Values.Look(ref radius, "radius");
                Scribe_Collections.Look(ref affectedCells, "affectedCells", LookMode.Value);
                Scribe_Collections.Look(ref affectedPawns, "affectedPawns", LookMode.Reference);
                if (Scribe.mode == LoadSaveMode.PostLoadInit)
                {
                    if (affectedCells == null) affectedCells = new HashSet<IntVec3>();
                    if (affectedPawns == null) affectedPawns = new HashSet<Pawn>();
                    affectedPawns.Remove(null);
                }
            }
        }

        private static GameComponent_NightGuyImpactWave current;
        private List<ImpactWave> waves = new List<ImpactWave>();

        public GameComponent_NightGuyImpactWave(Game game) { current = this; }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref waves, "nightGuyImpactWaves", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (waves == null) waves = new List<ImpactWave>();
                waves.RemoveAll(w => w == null || w.map == null || !w.center.InBounds(w.map));
                current = this;
            }
        }

        public static void Launch(Pawn caster, Map map, IntVec3 center)
        {
            if (map == null || !center.InBounds(map)) return;
            ImpactWave wave = new ImpactWave
            {
                caster = caster, map = map, center = center,
                startTick = Find.TickManager.TicksGame
            };
            if (current != null) current.waves.Add(wave);
            else ApplyRadius(wave, MaxRadius);
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            int now = Find.TickManager.TicksGame;
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                ImpactWave wave = waves[i];
                if (wave.map == null || now - wave.startTick > ExpansionTicks + VisualHoldTicks)
                {
                    waves.RemoveAt(i);
                    continue;
                }
                float progress = Mathf.Clamp01((now - wave.startTick + 1f) / ExpansionTicks);
                wave.radius = MaxRadius * progress;
                ApplyRadius(wave, wave.radius);
                NightGuyShockwaveVisual.TrackImpactRing(wave.map, wave.center, wave.radius, progress);
                if (now % 2 == 0)
                    NightGuyVaporVisual.EmitImpactEdge(wave.center, wave.map, wave.radius);
            }
        }

        private static void ApplyRadius(ImpactWave wave, float radius)
        {
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(wave.center, radius, true))
            {
                if (!cell.InBounds(wave.map) || !wave.affectedCells.Add(cell)) continue;
                float distance = cell.DistanceTo(wave.center);
                foreach (Pawn victim in cell.GetThingList(wave.map).OfType<Pawn>().ToList())
                {
                    if (victim == wave.caster || victim.Dead ||
                        NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(wave.caster, victim) ||
                        !wave.affectedPawns.Add(victim))
                        continue;
                    HediffComp_NightGuyDash.ApplyMoveLock(victim, 240);
                    if (distance <= LethalRadius)
                        NinjutsuSystem.NinjutsuNonlethal.KnockOut(victim,wave.caster);
                    else
                        NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(victim, new DamageInfo(DamageDefOf.Blunt,
                            Mathf.Lerp(900f, 325f, distance / MaxRadius), 1f, -1f, wave.caster));
                }
                HediffComp_NightGuyDash.DestroyAt(wave.caster, cell, wave.map, false);
                HediffComp_NightGuyDash.Scorch(cell, wave.map);
            }
        }
    }
}
