using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace NinjutsuSystem
{
    public enum EdoPreparationMode { Direct, Waiting }
    // 秽土转生：先指定复活对象，再指定肉体载体。载体沉入地下后，
    // 一具木棺自地面升起，棺内躺着重塑完成的秽土体，数秒后自行起身。
    internal static class EdoTenseiRules
    {
        internal const string Ability = "NS_EdoTensei";
        internal const string Marker = "NS_EdoTenseiMarker";
        internal const string Slumber = "NS_EdoTenseiSlumber";
        internal const string OutOfControl = "NS_EdoTenseiOutOfControl";
        internal const string Coffin = "NS_EdoCoffin";

        internal const int BaseLimit = 2;                // 基础同时控制数
        internal const int MasteryLimitBonus = 4;        // 大成额外 +4
        internal const float UpkeepPerSecond = 0.1f;     // 每体每秒查克拉维系
        internal const int ChannelTicks = 240;
        internal const float PairRange = 12f, RitualRange = 16f, SummonRange = 30f;
        internal static EdoPreparationMode Mode(int value)=>value==(int)EdoPreparationMode.Waiting?EdoPreparationMode.Waiting:EdoPreparationMode.Direct;
        internal const int RegenInterval = 30;           // 再生/补给的检查间隔
        internal const int ReviveDelayTicks = 180;       // 被打倒后约 3 秒复原
        internal const int CoffinTicks = 180;            // 棺中静卧到自行起身（3 秒）

        internal static int Limit(Pawn caster) =>
            caster == null ? BaseLimit
                : BaseLimit + Mathf.RoundToInt(MasteryLimitBonus * MasteryUtility.Value(caster, Ability));

        // 熟练度降低每个秽土体的维系开销。
        internal static float Upkeep(Pawn caster) =>
            Mathf.Max(0.04f, UpkeepPerSecond * (1f - .35f * (caster == null ? 0f : MasteryUtility.Value(caster, Ability))));
    }

    internal static class EdoTenseiUtility
    {
        internal static HediffComp_EdoTensei Comp(Pawn pawn)
        {
            var hediffs=pawn?.health?.hediffSet?.hediffs;
            if(hediffs!=null)for(int i=0;i<hediffs.Count;i++)
            {var comp=hediffs[i].TryGetComp<HediffComp_EdoTensei>();if(comp!=null)return comp;}
            return null;
        }

        internal static bool IsBound(Pawn pawn) => Comp(pawn) != null;
        internal static bool InfiniteChakra(Pawn pawn) => Comp(pawn) is HediffComp_EdoTensei comp && !comp.Releasing;
        internal static bool Controls(float casterCapacity, float summonedCapacity) => casterCapacity > summonedCapacity;
        internal static bool CanControl(Pawn caster, Pawn summoned) => caster != null && !caster.Dead && !caster.Destroyed &&
            Controls(ChakraUtility.Comp(caster)?.Maximum ?? 0f, Comp(summoned)?.ControlCapacity ?? ChakraUtility.Comp(summoned)?.Maximum ?? 0f);

        internal static bool ValidPair(Pawn caster, Corpse identity, Thing vessel, out string reason)
        {
            if (!ValidIdentity(caster, identity, out reason)) return false;
            if (!identity.Spawned || identity.Map != caster.Map || vessel == null || vessel == identity || vessel == caster ||
                !vessel.Spawned || vessel.Destroyed || vessel.Map != caster.Map)
            { reason = NinjaLocalization.T("EDO_NeedVessel"); return false; }
            Pawn body = vessel is Corpse corpse ? corpse.InnerPawn : vessel as Pawn;
            if (body?.RaceProps?.Humanlike != true || body == identity.InnerPawn || IsBound(body) || !(vessel is Corpse) && body.Dead)
            { reason = NinjaLocalization.T("EDO_NeedVessel"); return false; }
            if (!identity.Position.InHorDistOf(vessel.Position,EdoTenseiRules.PairRange) || identity.Position == vessel.Position)
            { reason = NinjaLocalization.T("EDO_Adjacent"); return false; }
            if (!caster.Position.InHorDistOf(vessel.Position, EdoTenseiRules.RitualRange))
            { reason = NinjaLocalization.T("EDO_TooFar"); return false; }
            return true;
        }

        internal static TargetingParameters VesselParameters(Pawn caster, Corpse identity) => new TargetingParameters
        {
            canTargetItems = true, canTargetPawns = true, canTargetCorpses = true,
            // Native targeting treats wild humans like animals; the validator
            // enforces Humanlike, so keep this broad enough for human wild men.
            canTargetHumans = true, canTargetAnimals = true, canTargetMechs = false,
            canTargetLocations = false, canTargetBuildings = false,
            mapObjectTargetsMustBeAutoAttackable = false,
            validator = t => ValidPair(caster, identity, t.Thing, out _)
        };

        internal static bool Valid(Pawn caster, Corpse identity, out string reason)
        {
            if(!ValidIdentity(caster,identity,out reason))return false;
            if((global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(caster.Map))?.Occupied(caster)>=EdoTenseiRules.Limit(caster))
            {reason=NinjaLocalization.T("EDO_AtLimit",EdoTenseiRules.Limit(caster));return false;}
            return true;
        }
        internal static bool ValidIdentity(Pawn caster, Corpse identity, out string reason)
        {
            reason = null;
            if (caster?.Spawned != true || caster.Dead || identity == null || identity.Destroyed || !identity.Spawned || identity.Map != caster.Map) return false;
            Pawn dead = identity.InnerPawn;
            if (dead == null || !dead.RaceProps.Humanlike)
            { reason = NinjaLocalization.T("EDO_NeedHumanCorpse"); return false; }
            if (caster.Map == null) return false;
            return true;
        }

        // 第一步选定复活对象后，立即进入载体的二次选取。
        internal static void BeginVesselSelection(Pawn caster, Corpse identity, Ability ability)
        {
            if (caster?.Spawned != true || identity == null || identity.Destroyed)
            { ability?.ResetCooldown(); return; }
            // The ability targeter clears its state after Apply returns. Start the
            // second cursor on the next UI update, including while paused.
            (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_EdoSelection>(Current.Game)).Queue(caster, identity, ability);
        }

        internal static void SelectVesselNow(Pawn caster, Corpse identity, Ability ability, EdoPreparationMode mode=EdoPreparationMode.Direct)
        {
            if (!ValidIdentity(caster, identity, out _)) return;
            Messages.Message(NinjaLocalization.T("EDO_NeedVessel"), caster, MessageTypeDefOf.NeutralEvent, false);
            Find.Targeter.BeginTargeting(VesselParameters(caster, identity), t =>
            {
                if (!ValidPair(caster, identity, t.Thing, out string reason))
                {
                    Messages.Message(reason ?? NinjaLocalization.T("EDO_NeedVessel"), caster, MessageTypeDefOf.RejectInput, false);
                    ability?.ResetCooldown();
                    return;
                }
                Job job = JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed("NS_EdoTenseiChannel"), identity, t.Thing);
                job.count=(int)mode;
                caster.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            });
        }

        // 第二步：载体下沉、木棺升起、秽土体静卧其中。
        internal static bool BeginRitual(Pawn caster, Corpse identity, Thing vessel, EdoPreparationMode mode=EdoPreparationMode.Direct)
        {
            if (!ValidPair(caster, identity, vessel, out _)) return false;
            Map map = caster.Map;
            Pawn dead = identity.InnerPawn;
            IntVec3 cell = vessel.Position;
            MapComponent_EdoTensei component = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EdoTensei>(map));
            if(mode==EdoPreparationMode.Direct && component.Occupied(caster)>=EdoTenseiRules.Limit(caster))return false;
            HediffDef marker = DefDatabase<HediffDef>.GetNamedSilentFail(EdoTenseiRules.Marker);
            ThingDef coffinDef = DefDatabase<ThingDef>.GetNamedSilentFail("NS_EdoRitualAnchor");
            if (marker == null || coffinDef?.thingClass != typeof(Thing_EdoCoffin) || !ChakraUtility.CanPay(caster, NatureUtility.Cost(caster,EdoTenseiRules.Ability,150f))) return false;

            PawnGenerationRequest request = new PawnGenerationRequest(dead.kindDef, caster.Faction,
                PawnGenerationContext.NonPlayer, map.Tile, forceGenerateNewPawn: true,
                canGeneratePawnRelations: false,
                fixedBiologicalAge: dead.ageTracker.AgeBiologicalYearsFloat,
                fixedChronologicalAge: dead.ageTracker.AgeChronologicalYearsFloat);
            Pawn reanimated = PawnGenerator.GeneratePawn(request);
            if (reanimated == null) return false;

            // 继承必须在销毁遗体之前完成，避免读到已被清空的对象。
            Inherit(dead, reanimated);
            ChakraUtility.Ensure(reanimated);
            var binding = reanimated.health.AddHediff(marker).TryGetComp<HediffComp_EdoTensei>();
            binding.SetCaster(caster);
            binding.SetCapacity(ChakraUtility.Comp(dead)?.Maximum ?? ChakraUtility.Comp(reanimated)?.Maximum ?? 0f);
            Sustain(reanimated);
            var coffin = (Thing_EdoCoffin)ThingMaker.MakeThing(coffinDef);
            if (!coffin.Prepare(caster, reanimated)) { Release(reanimated); coffin.Destroy(); return false; }
            coffin.SetPreparation(mode);
            GenSpawn.Spawn(coffin, cell, map);
            if (!coffin.Spawned || !ElementalPressure.Spend(caster,EdoTenseiRules.Ability,NatureUtility.Cost(caster,EdoTenseiRules.Ability,150f)))
            { coffin.Abort(); return false; }
            if (caster.Faction != null) coffin.SetFactionDirect(caster.Faction);
            EdoTenseiVisuals.Sink(cell, map);
            coffin.BeginSink(vessel);
            identity.Destroy(DestroyMode.Vanish);
            Ability ability = caster.abilities?.GetAbility(DefDatabase<AbilityDef>.GetNamed(EdoTenseiRules.Ability));
            NinjutsuBalance.ConfigureCooldown(ability);
            ability?.StartCooldown(ability.def.cooldownTicksRange.RandomInRange);
            ChakraUtility.Comp(caster)?.RecordUse(EdoTenseiRules.Ability);
            Find.ColonistBar?.MarkColonistsDirty();
            Messages.Message(NinjaLocalization.T(mode==EdoPreparationMode.Direct?"EDO_DirectForming":"EDO_WaitForming", reanimated.LabelShort),
                coffin, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        // 只继承身份、技能、性质与已学忍术；不复制装备，避免物品重复。
        private static void Inherit(Pawn dead, Pawn reanimated)
        {
            ShadowCloneInheritance.CopyIdentity(dead, reanimated);
            if (dead.skills != null && reanimated.skills != null)
                foreach (SkillRecord record in dead.skills.skills)
                {
                    SkillRecord target = reanimated.skills.GetSkill(record.def);
                    if (target != null) target.Level = record.Level;
                }
            ChakraAffinityUtility.Copy(dead, reanimated);
            var affinity = ChakraAffinityUtility.Get(reanimated);
            if (affinity != null) affinity.noChakra = false;
            ChakraUtility.Ensure(reanimated);
            ChakraUtility.Comp(reanimated)?.CopyForWoodClone(ChakraUtility.Comp(dead));
            if (dead.abilities != null && reanimated.abilities != null)
                foreach (Ability ability in dead.abilities.abilities)
                    if (ability.def.defName.StartsWith("NS_") || ability.def.defName.StartsWith("SC_"))
                        reanimated.abilities.GainAbility(ability.def);
            EightGatesTrainingUtility.CopyProgress(dead, reanimated);
            TaijutsuUtility.Ensure(reanimated)?.CopyFrom(TaijutsuUtility.Ensure(dead));
            reanimated.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        internal static void Regenerate(Pawn pawn)
        {
            if (pawn?.health?.hediffSet == null) return;
            foreach (Hediff hediff in pawn.health.hediffSet.hediffs.ToList())
            {
                // 只清理伤患，保留秽土绑定、静卧与失控标记本身。
                if (hediff.def.defName.StartsWith("NS_EdoTensei")) continue;
                if (hediff is Hediff_Injury injury) injury.Heal(10000f);
                else if (hediff.def.isBad) pawn.health.RemoveHediff(hediff);
            }
            pawn.health.hediffSet.DirtyCache();
        }

        internal static void Sustain(Pawn pawn)
        {
            HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
            if (chakra != null)
            {
                chakra.chakra = chakra.Maximum;
                chakra.naturalEnergy = chakra.NaturalEnergyMaximum;
            }
            EdoBodyRules.FillNeeds(pawn);
            if (pawn.apparel != null)
                foreach (Apparel apparel in pawn.apparel.WornApparel)
                    if (apparel.def.useHitPoints) apparel.HitPoints = apparel.MaxHitPoints;
        }

        internal static void LoseControl(Pawn summoned)
        {
            Comp(summoned)?.MarkUncontrolled();
            if (summoned.drafter != null) summoned.drafter.Drafted = false;
            summoned.SetFaction(null);
            summoned.jobs?.EndCurrentJob(Verse.AI.JobCondition.InterruptForced);
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(EdoTenseiRules.OutOfControl);
            if (def != null && summoned.health.hediffSet.GetFirstHediffOfDef(def) == null)
                summoned.health.AddHediff(def);
            EdoTenseiVisuals.Outbreak(summoned);
            NinjutsuAbilitySound.PlayAtCaster(summoned, "SC_ShinraTenseiSound");
            summoned.mindState?.mentalStateHandler?.TryStartMentalState(
                MentalStateDefOf.Berserk, EdoTenseiRules.Ability, true);
            Messages.Message(NinjaLocalization.T("EDO_OutOfControl", summoned.LabelShort),
                summoned, MessageTypeDefOf.ThreatBig, false);
        }

        // 解除：化为尘土，不留下遗体，也不触发普通死亡流程。
        internal static void Release(Pawn summoned)
        {
            if (summoned == null || summoned.Destroyed) return;
            HediffComp_EdoTensei comp = Comp(summoned);
            if (comp != null) comp.MarkReleasing();
            EdoTenseiVisuals.Collapse(summoned);
            summoned.Destroy(DestroyMode.Vanish);
            Find.ColonistBar?.MarkColonistsDirty();
        }
    }

    public class HediffCompProperties_EdoTensei : HediffCompProperties
    {
        public HediffCompProperties_EdoTensei() { compClass = typeof(HediffComp_EdoTensei); }
    }

    public class HediffComp_EdoTensei : HediffComp
    {
        private Pawn caster;
        private int collapseAt = -1;
        private bool releasing;
        private bool uncontrolled;
        private float sourceCapacity = -1f;

        internal bool Releasing => releasing;
        internal Pawn Caster => caster;
        internal float ControlCapacity => sourceCapacity >= 0 ? sourceCapacity : ChakraUtility.Comp(parent.pawn)?.Maximum ?? 0f;
        internal float OriginalCapacity => sourceCapacity;
        internal bool Uncontrolled => uncontrolled;

        internal void SetCaster(Pawn pawn) { caster = pawn; }
        internal void SetCapacity(float value) { sourceCapacity = value; }
        internal void MarkUncontrolled() { uncontrolled = true; }
        internal void MarkReleasing() { releasing = true; }

        // 阻挡死亡后调用：记录倒下时刻，等待快速复原。
        internal void OnLethal()
        {
            if (collapseAt >= 0) return;
            collapseAt = Find.TickManager.TicksGame;
            Pawn pawn = parent.pawn;
            if (pawn?.Spawned == true) EdoTenseiVisuals.Collapse(pawn);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn == null || pawn.Dead || !pawn.IsHashIntervalTick(EdoTenseiRules.RegenInterval)) return;
            if (collapseAt >= 0 && Find.TickManager.TicksGame - collapseAt >= EdoTenseiRules.ReviveDelayTicks)
            {
                collapseAt = -1;
                EdoTenseiUtility.Regenerate(pawn);
                EdoTenseiVisuals.Reconstruct(pawn);
                return;
            }
            if (collapseAt < 0) EdoTenseiUtility.Regenerate(pawn);
            EdoTenseiUtility.Sustain(pawn);
            EdoTenseiVisuals.Shed(pawn);
        }

        public override string CompTipStringExtra
        {
            get
            {
                float mine = ControlCapacity;
                float theirs = ChakraUtility.Comp(caster)?.Maximum ?? 0f;
                return NinjaLocalization.T("EDO_Suppressed", caster?.LabelShort ?? "—",
                    mine.ToString("0"), theirs.ToString("0"))+"\n"+NinjaLocalization.T("EDR_BodyLimits");
            }
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_References.Look(ref caster, "edoCaster");
            Scribe_Values.Look(ref collapseAt, "edoCollapseAt", -1);
            Scribe_Values.Look(ref sourceCapacity, "edoOriginalCapacity", -1f);
            Scribe_Values.Look(ref uncontrolled, "edoUncontrolled", false);
        }
    }

    public sealed class EdoBinding : IExposable
    {
        public Pawn caster;
        public Pawn summoned;
        public int decay;

        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref summoned, "summoned");
            Scribe_Values.Look(ref decay, "decay", 0);
        }
    }

    // 木棺静卧阶段：棺木尚未开启，秽土体仍躺在其中。
    public sealed class EdoRitual : IExposable
    {
        public Pawn caster;
        public Pawn reanimated;
        public Thing coffin;
        public int wakeAt;

        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref reanimated, "reanimated");
            Scribe_References.Look(ref coffin, "coffin");
            Scribe_Values.Look(ref wakeAt, "wakeAt", 0);
        }
    }

    public sealed class MapComponent_EdoTensei : MapComponent
    {
        private List<EdoBinding> bindings = new List<EdoBinding>();
        private List<EdoRitual> rituals = new List<EdoRitual>();
        private readonly Dictionary<Thing,Thing_EdoCoffin> sinking = new Dictionary<Thing,Thing_EdoCoffin>();
        private readonly Dictionary<int,EdoChannelVisual> channelVisuals=new Dictionary<int,EdoChannelVisual>();
        private static readonly string[] coffinIds={EdoTenseiRules.Coffin,"NS_EdoRitualAnchor"};
        internal void TrackChannel(Pawn caster,Corpse identity,Thing vessel,float progress)
        {
            if(!channelVisuals.TryGetValue(caster.thingIDNumber,out EdoChannelVisual visual))channelVisuals[caster.thingIDNumber]=visual=new EdoChannelVisual();
            visual.source=identity.DrawPos;visual.target=vessel.DrawPos;visual.progress=progress;visual.updated=Find.TickManager.TicksGame;
        }
        internal void CancelChannel(Pawn caster)
        {if(channelVisuals.TryGetValue(caster.thingIDNumber,out EdoChannelVisual visual)){visual.Clear();channelVisuals.Remove(caster.thingIDNumber);}}
        public override void MapComponentDraw()
        {
            int now=Find.TickManager.TicksGame;
            foreach(EdoChannelVisual visual in channelVisuals.Values)if(now-visual.updated<45)EdoRitualDrawing.Channel(visual,now);
        }
        internal void RegisterSink(Thing vessel,Thing_EdoCoffin coffin) { if(vessel!=null)sinking[vessel]=coffin; }
        internal void EndSink(Thing vessel) { if(vessel!=null)sinking.Remove(vessel); }
        internal float SinkOffset(Thing vessel) => sinking.TryGetValue(vessel,out Thing_EdoCoffin coffin) && !coffin.Destroyed ? coffin.SinkOffset : 0f;

        public MapComponent_EdoTensei(Map map) : base(map) { }

        internal void AddRitual(Pawn caster, Pawn reanimated, Thing coffin)
        {
            rituals.Add(new EdoRitual { caster = caster, reanimated = reanimated, coffin = coffin,
                wakeAt = Find.TickManager.TicksGame + EdoTenseiRules.CoffinTicks });
        }

        internal void Bind(Pawn caster, Pawn summoned)
        {
            if (caster == null || summoned == null) return;
            bindings.RemoveAll(b => b.summoned == summoned);
            if (!EdoTenseiUtility.CanControl(caster,summoned)) { EdoTenseiUtility.LoseControl(summoned); return; }
            bindings.Add(new EdoBinding { caster = caster, summoned = summoned, decay = 0 });
        }

        // 生效中的绑定与尚未开棺的仪式都占用控制名额。
        internal int Occupied(Pawn caster) =>
            caster == null ? 0 : bindings.Count(b => b.caster == caster) + rituals.Count(r => r.caster == caster) +
                ClosedCount(caster);
        private int ClosedCount(Pawn caster)
        {
            int count=0;
            foreach(string id in coffinIds)
            {
                ThingDef def=DefDatabase<ThingDef>.GetNamedSilentFail(id);
                if(def==null)continue;
                foreach(Thing thing in map.listerThings.ThingsOfDef(def))
                    if(thing is Thing_EdoCoffin c && c.Caster==caster && c.HasPawn && !c.WaitingPreparation)count++;
            }
            return count;
        }

        internal void Unbind(Pawn body)
        { bindings.RemoveAll(b=>b.summoned==body);rituals.RemoveAll(r=>r.reanimated==body); }

        internal int Count(Pawn caster) => caster == null ? 0 : bindings.Count(b => b.caster == caster);

        internal void ReleaseAll(Pawn caster)
        {
            if (caster == null) return;
            foreach (EdoBinding binding in bindings.Where(b => b.caster == caster).ToList())
                EdoTenseiUtility.Release(binding.summoned);
            bindings.RemoveAll(b => b.caster == caster);
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            foreach(ThingDef def in CoffinDefs.Value)
            {
                List<Thing> list=map.listerThings.ThingsOfDef(def);
                for(int i=list.Count-1;i>=0;i--)if(list[i] is Thing_EdoCoffin coffin)coffin.AdvanceSink();
            }
            if(channelVisuals.Count>0&&Find.TickManager.TicksGame%60==0)
                foreach(int id in channelVisuals.Where(p=>Find.TickManager.TicksGame-p.Value.updated>60).Select(p=>p.Key).ToList())
                {channelVisuals[id].Clear();channelVisuals.Remove(id);}
            if (!map.IsHashIntervalTick(30)) return;
            TickRituals();
            TickBindings();
        }

        private static readonly System.Lazy<ThingDef[]> CoffinDefs = new System.Lazy<ThingDef[]>(() =>
            coffinIds.Select(id => DefDatabase<ThingDef>.GetNamedSilentFail(id)).Where(def => def != null).ToArray());

        private void TickRituals()
        {
            int now = Find.TickManager.TicksGame;
            for (int i = rituals.Count - 1; i >= 0; i--)
            {
                EdoRitual ritual = rituals[i];
                Pawn caster = ritual.caster, summoned = ritual.reanimated;
                bool gone = summoned == null || summoned.Destroyed || summoned.Dead;
                bool casterLost = caster == null || caster.Dead || caster.Destroyed ||
                                  !caster.Spawned || caster.Map != map;
                if (gone || casterLost)
                {
                    if (!gone) EdoTenseiUtility.Release(summoned);
                    if (ritual.coffin != null && !ritual.coffin.Destroyed)
                        ritual.coffin.Destroy(DestroyMode.Vanish);
                    rituals.RemoveAt(i);
                    continue;
                }
                if (now < ritual.wakeAt) continue;
                // 开棺起身。
                HediffDef slumber = DefDatabase<HediffDef>.GetNamedSilentFail(EdoTenseiRules.Slumber);
                if (slumber != null)
                {
                    Hediff lying = summoned.health.hediffSet.GetFirstHediffOfDef(slumber);
                    if (lying != null) summoned.health.RemoveHediff(lying);
                }
                if (ritual.coffin != null && !ritual.coffin.Destroyed)
                {
                    EdoTenseiVisuals.CoffinOpen(ritual.coffin.Position, map);
                    ritual.coffin.Destroy(DestroyMode.Vanish);
                }
                EdoTenseiVisuals.Emerge(summoned);
                Bind(caster, summoned);
                Messages.Message(NinjaLocalization.T("EDO_Summoned", caster.LabelShort, summoned.LabelShort),
                    summoned, MessageTypeDefOf.PositiveEvent, false);
                rituals.RemoveAt(i);
            }
        }

        private void TickBindings()
        {
            for (int i = bindings.Count - 1; i >= 0; i--)
            {
                EdoBinding binding = bindings[i];
                Pawn caster = binding.caster, summoned = binding.summoned;
                // Loss of the caster ends control, not the immortal body's existence.
                if (!EdoTenseiUtility.IsBound(summoned)) { bindings.RemoveAt(i); continue; }
                if (summoned == null || summoned.Destroyed || summoned.Dead ||
                    caster == null || caster.Dead || caster.Destroyed || !caster.Spawned || caster.Map != map)
                {
                    if (summoned != null && !summoned.Destroyed && !summoned.Dead) EdoTenseiUtility.LoseControl(summoned);
                    bindings.RemoveAt(i);
                    continue;
                }
                HediffComp_Chakra casterChakra = ChakraUtility.Comp(caster);
                float upkeep = EdoTenseiRules.Upkeep(caster) * .5f;   // 30 tick 计一次
                if (casterChakra == null || ChakraUtility.AvailableChakra(caster) < upkeep)
                {
                    EdoTenseiUtility.LoseControl(summoned);
                    bindings.RemoveAt(i);
                    continue;
                }
                ChakraUtility.SpendChakra(caster,upkeep);

                if (EdoTenseiUtility.CanControl(caster,summoned))
                {
                    binding.decay = 0;
                    continue;
                }
                EdoTenseiUtility.LoseControl(summoned);
                bindings.RemoveAt(i);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref bindings, "edoBindings", LookMode.Deep);
            Scribe_Collections.Look(ref rituals, "edoRituals", LookMode.Deep);
            if (bindings == null) bindings = new List<EdoBinding>();
            if (rituals == null) rituals = new List<EdoRitual>();
        }
    }

    // 不死：阻挡致死结算，交由绑定组件的快速复原接管。
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill), new[] { typeof(DamageInfo?), typeof(Hediff) })]
    internal static class EdoTenseiImmortalPatch
    {
        private static bool Prefix(Pawn __instance)
        {
            HediffComp_EdoTensei comp = EdoTenseiUtility.Comp(__instance);
            if (comp == null || comp.Releasing) return true;
            comp.OnLethal();
            return false;
        }
    }
}
