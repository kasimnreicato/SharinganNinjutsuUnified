using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NinjutsuSystem;
using RimWorld;
using Verse;
using Verse.Sound;

namespace SharinganCybernetics
{
    // ────────────────────────────────────────────────────────────────
    // 飞雷神之术
    //   术式标记：近身刻写永久术式，远处通过投掷苦无建立落点，也可近身标记人物/生物；
    //             标记永久存在（可手动解除），数量不限。
    //   瞬 移：从标记列表中选择目标瞬间传送。零冷却，仅消耗少量查克拉；
    //             传送不打断当前工作与施法——可在咏唱其他忍术时同步发动。
    // ────────────────────────────────────────────────────────────────

    /// <summary>仅校准已通过卷轴学习的飞雷神能力，不再自动赠予。</summary>
    [HarmonyPatch(typeof(HediffComp_Chakra), "CompPostTick")]
    public static class FlyingRaijinGrantPatch
    {
        public static void Postfix(HediffComp_Chakra __instance)
        {
            Pawn pawn = __instance.Pawn;
            if (pawn == null || pawn.Dead || pawn.abilities == null) return;
            if (!pawn.IsColonistPlayerControlled) return;
            if (!pawn.IsHashIntervalTick(600)) return;
            FlyingRaijinLearning.Sync(pawn);
        }
    }

    /// <summary>飞雷神通用工具。</summary>
    public static class FlyingRaijinUtility
    {
        public const float BlinkChakraCost = 15f;

        public static void PlayMarkSound(IntVec3 cell, Map map)
        {
            if (map == null) return;
            if(NinjutsuStageAudio.Handles("SC_FlyingRaijinMark","release")){NinjutsuStageAudio.Profile("SC_FlyingRaijinMark").release.PlayOneShot(new TargetInfo(cell,map));return;}
            DefDatabase<SoundDef>.GetNamedSilentFail("SC_FlyingRaijinMarkSound")
                ?.PlayOneShot(new TargetInfo(cell, map));
        }

        public static void PlayTeleportSound(IntVec3 cell, Map map, Pawn caster=null, string ability="SC_FlyingRaijinBlink")
        {
            if (map == null) return;
            if(caster!=null && NinjutsuStageAudio.Handles(ability,"release")){NinjutsuStageAudio.Release(caster,ability);return;}
            DefDatabase<SoundDef>.GetNamedSilentFail("SC_FlyingRaijinTeleportSound")
                ?.PlayOneShot(new TargetInfo(cell, map));
        }

        private static ThingDef markThingDef;
        private static HediffDef markHediffDef;

        public static ThingDef MarkThingDef =>
            markThingDef ?? (markThingDef = DefDatabase<ThingDef>.GetNamedSilentFail("SC_FlyingRaijinMark"));

        public static HediffDef MarkHediffDef =>
            markHediffDef ?? (markHediffDef = DefDatabase<HediffDef>.GetNamedSilentFail("SC_FlyingRaijinMarkHediff"));

        /// <summary>标记的创建者及其本体来源。</summary>
        public static Pawn SharedOwner(Pawn pawn)=>pawn==null?null:NinjutsuSystem.CloneTacticsPolicy.Source(pawn)??pawn;
        public static bool SameNetwork(Pawn a,Pawn b)=>a!=null&&b!=null&&SharedOwner(a)==SharedOwner(b);
        // Coordinate access is shared by trained users in the same faction.
        // Keep creator references for save compatibility and clone ownership.
        public static bool SharedCoordinateNetwork(Pawn owner,Pawn caster)
        {
            if(SameNetwork(owner,caster))return true;
            Pawn source=SharedOwner(owner),user=SharedOwner(caster);
            return source?.Faction!=null&&source.Faction==user?.Faction&&
                FlyingRaijinLearning.CanUse(caster,out _);
        }
        public static List<FlyingRaijinMarkInfo> CollectMarks(Pawn caster, Map map)
        {
            List<FlyingRaijinMarkInfo> marks = new List<FlyingRaijinMarkInfo>();
            if (caster == null || map == null) return marks;

            // 坐标标记
            ThingDef def = MarkThingDef;
            if (def != null)
            {
                foreach (Thing thing in map.listerThings.ThingsOfDef(def).Concat(map.listerThings.ThingsOfDef(ThingDef.Named(FlyingRaijinTools178.Lodged))))
                {
                    CompFlyingRaijinMarkThing comp = thing.TryGetComp<CompFlyingRaijinMarkThing>();
                    if (comp != null && SharedCoordinateNetwork(comp.Caster,caster))
                    {
                        marks.Add(new FlyingRaijinMarkInfo
                        {
                            Label = thing.LabelCap + " (" + thing.Position.x + ", " + thing.Position.z + ")",
                            Cell = thing.Position
                        });
                    }
                }
            }

            // 生物标记
            HediffDef hediffDef = MarkHediffDef;
            if (hediffDef != null)
            {
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned)
                {
                    if (pawn == caster || pawn.Dead) continue;
                    Hediff hediff = pawn.health?.hediffSet?.GetFirstHediffOfDef(hediffDef);
                    HediffComp_FlyingRaijinMark comp = hediff?.TryGetComp<HediffComp_FlyingRaijinMark>();
                    if (comp != null && SharedCoordinateNetwork(comp.Caster,caster))
                    {
                        marks.Add(new FlyingRaijinMarkInfo
                        {
                            Label = pawn.LabelShort + NinjutsuSystem.NinjaLocalization.T("NAR_F2EC58D2225D"),
                            Cell = pawn.Position
                        });
                    }
                }
            }
            return marks;
        }

        /// <summary>查找点击位置附近的自有标记（坐标标记物或带标记生物），返回其当前格。</summary>
        public static IntVec3? FindMarkCellNear(Pawn caster, Map map, IntVec3 clickCell, float maxDist)
        {
            IntVec3? best = null;
            float bestDist = maxDist;
            foreach (FlyingRaijinMarkInfo mark in CollectMarks(caster, map))
            {
                float dist = mark.Cell.DistanceTo(clickCell);
                if (dist <= bestDist)
                {
                    bestDist = dist;
                    best = mark.Cell;
                }
            }
            return best;
        }

        /// <summary>执行瞬移：不打断当前工作与施法（endCurrentJob: false）。</summary>
        public static bool SafeLanding(Pawn caster,IntVec3 cell,Map map,bool respectArea=false)
        {
            return caster?.Spawned==true&&caster.Map==map&&cell.InBounds(map)&&
                WaterCloneUtility.Standable(caster,cell)&&
                (cell.GetFirstPawn(map)==null||cell.GetFirstPawn(map)==caster)&&
                !cell.GetThingList(map).Any(t=>t is Fire)&&
                (!respectArea||cell.InAllowedArea(caster)&&!cell.Fogged(map));
        }
        public static bool TryFindLanding(Pawn caster,IntVec3 cell,Map map,out IntVec3 dest,bool respectArea=false)
        {
            dest=GenRadial.RadialCellsAround(cell,2f,true)
                .Where(c=>SafeLanding(caster,c,map,respectArea))
                .OrderBy(c=>c.DistanceToSquared(cell)).DefaultIfEmpty(IntVec3.Invalid).First();
            return dest.IsValid;
        }
        public static bool TryTeleportExact(Pawn caster,IntVec3 dest,Map map,bool spendChakra=false)
        {
            if(!SafeLanding(caster,dest,map))return false;
            if(spendChakra&&!ChakraUtility.TrySpend(caster,BlinkChakraCost))return false;
            return TeleportUnchecked(caster,dest,map);
        }
        public static bool TryTeleportWithReserve(Pawn caster,IntVec3 cell,Map map,float rawAmount,
            float reserveFraction,float minActual=0)
        {
            if(!SafeLanding(caster,cell,map,true)||
                !ChakraUtility.TrySpendWithReserve(caster,rawAmount,reserveFraction,minActual))return false;
            return TeleportUnchecked(caster,cell,map);
        }
        private static bool TeleportUnchecked(Pawn caster,IntVec3 dest,Map map)
        {
            FleckMaker.Static(caster.Position, map, FleckDefOf.PsycastAreaEffect, 1.6f);
            caster.Position = dest;
            caster.Notify_Teleported(false, true);
            FleckMaker.Static(dest, map, FleckDefOf.PsycastAreaEffect, 1.6f);
            PlayTeleportSound(dest, map, caster);
            return true;
        }
        public static bool TryTeleport(Pawn caster,IntVec3 cell,Map map,bool spendChakra=false)
        {
            return TryFindLanding(caster,cell,map,out IntVec3 dest)&&TryTeleportExact(caster,dest,map,spendChakra);
        }
        // Preserve the existing public signature for combinations and old saves.
        public static void TeleportTo(Pawn caster, IntVec3 cell, Map map)
        {
            TryTeleport(caster,cell,map);
        }
    }

    /// <summary>一枚可用标记的描述。</summary>
    public struct FlyingRaijinMarkInfo
    {
        public string Label;
        public IntVec3 Cell;
    }

    // ── 术式标记能力 ────────────────────────────────────────────────

    public class CompProperties_FlyingRaijinMark : CompProperties_AbilityEffect
    {
        public CompProperties_FlyingRaijinMark()
        {
            compClass = typeof(CompAbilityEffect_FlyingRaijinMark);
        }
    }

    /// <summary>术式标记：坐标放置标记物，人物/生物附加标记 hediff。</summary>
    public class CompAbilityEffect_FlyingRaijinMark : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target,bool throwMessages=false)
        {bool valid=(FlyingRaijinTools178.CanEtch(parent.pawn,target)||ApproachCasting.CheckingTarget==parent&&Raijin205.CanPlanEtch(parent.pawn,target))&&base.Valid(target,throwMessages);if(!valid&&throwMessages)Messages.Message(FlyingRaijinTools178.T("EtchNear"),MessageTypeDefOf.RejectInput,false);return valid;}
        public override bool AICanTargetNow(LocalTargetInfo target)=>false;
        public override bool GizmoDisabled(out string reason)
        {
            if (!FlyingRaijinLearning.CanUse(parent.pawn, out reason)) return true;
            return base.GizmoDisabled(out reason);
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!FlyingRaijinLearning.CanUse(parent.pawn, out _) || !Valid(target,false)) return;
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.Map;

            // 标记人物/生物
            if (target.Pawn != null && target.Pawn != caster)
            {
                Pawn markTarget = target.Pawn;
                HediffDef hediffDef = FlyingRaijinUtility.MarkHediffDef;
                if (hediffDef == null) return;
                Hediff hediff = markTarget.health.hediffSet.GetFirstHediffOfDef(hediffDef);
                if (hediff == null)
                    hediff = markTarget.health.AddHediff(hediffDef);
                HediffComp_FlyingRaijinMark comp = hediff.TryGetComp<HediffComp_FlyingRaijinMark>();
                if (comp != null)
                {
                    comp.Caster = FlyingRaijinUtility.SharedOwner(caster);
                    comp.kunaiOnly205=false;
                }
                FlyingRaijinUtility.PlayMarkSound(markTarget.Position, map);
                Messages.Message(
                    NinjutsuSystem.NinjaLocalization.T("NAR_A48901506444") + markTarget.LabelShort + NinjutsuSystem.NinjaLocalization.T("NAR_78720B369D3F"),
                    markTarget, MessageTypeDefOf.PositiveEvent);
                return;
            }

            // 标记坐标（近处已有标记则不重复放置）
            IntVec3 cell = target.Cell;
            ThingDef markDef = FlyingRaijinUtility.MarkThingDef;
            if (markDef == null || !cell.InBounds(map) || !NinjutsuSystem.WaterCloneUtility.Standable(caster,cell)) return;
            bool exists = map.listerThings.ThingsOfDef(markDef)
                .Any(t => t.Position.DistanceToSquared(cell) <= 4
                    && FlyingRaijinUtility.SameNetwork(t.TryGetComp<CompFlyingRaijinMarkThing>()?.Caster,caster));
            if (exists)
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_6CE0F9B234CB"), caster, MessageTypeDefOf.RejectInput);
                return;
            }
            Thing mark = GenSpawn.Spawn(markDef, cell, map);
            CompFlyingRaijinMarkThing markComp = mark.TryGetComp<CompFlyingRaijinMarkThing>();
            if (markComp != null)
                markComp.Caster = FlyingRaijinUtility.SharedOwner(caster);
            FlyingRaijinUtility.PlayMarkSound(cell, map);
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_6D5B614A11C6") + cell.x + ", " + cell.z + NinjutsuSystem.NinjaLocalization.T("NAR_439A207087B3"),
                new TargetInfo(cell, map), MessageTypeDefOf.PositiveEvent);
        }
    }

    // ── 瞬移能力 ───────────────────────────────────────────────────

    public class CompProperties_FlyingRaijinBlink : CompProperties_AbilityEffect
    {
        public CompProperties_FlyingRaijinBlink()
        {
            compClass = typeof(CompAbilityEffect_FlyingRaijinBlink);
        }
    }

    /// <summary>瞬移：进入选点模式后高亮全部自有标记，点击标记位置瞬间传送。零冷却、瞬发。</summary>
    public class CompAbilityEffect_FlyingRaijinBlink : CompAbilityEffect
    {
        /// <summary>点击判定半径：点中标记 3 格内即视为选中该标记。</summary>
        private const float ClickRadius = 3f;

        public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
        {
            Pawn caster = parent.pawn;
            if(caster?.Map==null||FlyingRaijinUtility.FindMarkCellNear(caster,caster.Map,target.Cell,ClickRadius)==null)return false;
            if (WaterCloneUtility.IsWater(caster))
            {
                IntVec3? mark = FlyingRaijinUtility.FindMarkCellNear(caster, caster.Map, target.Cell, ClickRadius);
                if (mark == null || !WaterLanding(caster, mark.Value))
                {
                    if (throwMessages) Messages.Message(NinjaLocalization.T("NWC_WaterLanding"), caster, MessageTypeDefOf.RejectInput, false);
                    return false;
                }
            }
            return base.Valid(target, throwMessages);
        }
        private static bool WaterLanding(Pawn caster, IntVec3 mark) => GenRadial.RadialCellsAround(mark, 2f, true)
            .Any(c => WaterCloneUtility.Standable(caster,c) && (c.GetFirstPawn(caster.Map) == null || c.GetFirstPawn(caster.Map) == caster) && !c.GetThingList(caster.Map).Any(t => t is Fire));

        public override bool GizmoDisabled(out string reason)
        {
            if (!FlyingRaijinLearning.CanUse(parent.pawn, out reason)) return true;
            if (!ChakraUtility.CanPay(parent.pawn, FlyingRaijinUtility.BlinkChakraCost))
            {
                reason = NinjutsuSystem.NinjaLocalization.T("NAR_AE0C2ADC3983") + FlyingRaijinUtility.BlinkChakraCost.ToString("F0") + NinjutsuSystem.NinjaLocalization.T("NAR_E7AC9F92CCAA");
                return true;
            }
            return base.GizmoDisabled(out reason);
        }

        /// <summary>选点期间持续高亮地图上所有自有术式标记（目标框 + 微光环）。</summary>
        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            base.DrawEffectPreview(target);
            Pawn caster = parent.pawn;
            if (caster?.Map == null) return;
            foreach (FlyingRaijinMarkInfo mark in FlyingRaijinUtility.CollectMarks(caster, caster.Map))
            {
                GenDraw.DrawTargetHighlight(mark.Cell);
                GenDraw.DrawRadiusRing(mark.Cell, 0.9f);
            }
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            if (!FlyingRaijinLearning.CanUse(parent.pawn, out _) || !Valid(target,false)) return;
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.Map;
            if (FlyingRaijinUtility.CollectMarks(caster, map).Count == 0)
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_4C6366BB4B09"),
                    caster, MessageTypeDefOf.RejectInput);
                return;
            }

            IntVec3? markCell = FlyingRaijinUtility.FindMarkCellNear(caster, map, target.Cell, ClickRadius);
            if (markCell == null)
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_B8CA8E21B0A1"), caster, MessageTypeDefOf.RejectInput);
                return;
            }
            if (WaterCloneUtility.IsWater(caster) && !WaterLanding(caster, markCell.Value)) return;
            if(!FlyingRaijinUtility.TryFindLanding(caster,markCell.Value,map,out IntVec3 landing))
            {
                Messages.Message("NAR_RaijinNoLanding186".Translate(),caster,MessageTypeDefOf.RejectInput,false);
                return;
            }
            if (!FlyingRaijinUtility.TryTeleportExact(caster,landing,map,true))
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_4C0327177F96"), caster, MessageTypeDefOf.RejectInput);
                return;
            }
        }
    }

    // ── 坐标标记物 ─────────────────────────────────────────────────

    public class CompProperties_FlyingRaijinMarkThing : CompProperties
    {
        public CompProperties_FlyingRaijinMarkThing()
        {
            compClass = typeof(CompFlyingRaijinMarkThing);
        }
    }

    /// <summary>坐标术式标记：记录归属施术者，周期性发出术式微光，可手动解除。</summary>
    public class CompFlyingRaijinMarkThing : ThingComp
    {
        public Pawn Caster;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref Caster, "caster");
        }

        public override void CompTick()
        {
            base.CompTick();
            // 无周期视觉效果：术式纹理持续可见，瞬移选点时额外高亮
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            foreach (Gizmo gizmo in base.CompGetGizmosExtra())
                yield return gizmo;
            if (Caster == null || Caster.Faction != Faction.OfPlayer || parent.def.defName==FlyingRaijinTools178.Lodged) yield break;
            yield return new Command_Action
            {
                defaultLabel = NinjutsuSystem.NinjaLocalization.T("NAR_2B7B157E2BEA"),
                defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_2B1F9C0091FA"),
                icon = parent.def.uiIcon,
                action = () => parent.Destroy(DestroyMode.Vanish)
            };
        }
    }

    // ── 生物标记 hediff ────────────────────────────────────────────

    public class HediffCompProperties_FlyingRaijinMark : HediffCompProperties
    {
        public HediffCompProperties_FlyingRaijinMark()
        {
            compClass = typeof(HediffComp_FlyingRaijinMark);
        }
    }

    /// <summary>生物身上的飞雷神术式：仅记录归属施术者，无任何减益。</summary>
    public class HediffComp_FlyingRaijinMark : HediffComp
    {
        public Pawn Caster;
        public bool kunaiOnly205;
        public int lodgedKunai205;

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref Caster, "caster");
            Scribe_Values.Look(ref kunaiOnly205,"kunaiOnly205");
            Scribe_Values.Look(ref lodgedKunai205,"lodgedKunai205");
        }

        public override string CompTipStringExtra =>
            Caster != null ? NinjutsuSystem.NinjaLocalization.T("NAR_35830E199D25") + Caster.LabelShort + "）" : null;
    }
}
