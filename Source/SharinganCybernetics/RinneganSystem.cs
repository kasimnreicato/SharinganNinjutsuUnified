using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace SharinganCybernetics
{
    public class Thing_ChibakuCore : Building
    {
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            CompChibakuCore core = GetComp<CompChibakuCore>();
            if (core != null) ChibakuVisuals.Draw(this, core);
            else base.DrawAt(drawLoc, flip);
        }
    }

    public class GameComponent_ShriRaWaves : GameComponent
    {
        private class Wave
        {
            public Pawn caster;
            public Map map;
            public IntVec3 origin;
            public Vector3 direction;
            public int age;
            public HashSet<int> affected = new HashSet<int>();
        }

        private readonly List<Wave> waves = new List<Wave>();
        public GameComponent_ShriRaWaves(Game game) { }

        public static void Launch(Pawn caster, IntVec3 target)
        {
            if (caster?.Spawned != true || !target.IsValid) return;
            Vector3 direction = (target - caster.Position).ToVector3();
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.01f) return;
            direction.Normalize();
            // Resolve the component from this game; do not retain a prior game's
            // singleton or use an instant damage fallback without flight visuals.
            (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_ShriRaWaves>(Current.Game))?.waves.Add(new Wave
                { caster = caster, map = caster.Map, origin = caster.Position, direction = direction });
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            for (int i = waves.Count - 1; i >= 0; i--)
            {
                Wave wave = waves[i];
                if (wave.map == null || !Find.Maps.Contains(wave.map))
                { waves.RemoveAt(i); continue; }
                wave.age++;
                float distance = ShinraWaveProfile.Distance(wave.age);
                Vector3 front = wave.origin.ToVector3Shifted() + wave.direction * distance;
                IntVec3 center = front.ToIntVec3();
                if (wave.age >= ShinraWaveProfile.Lifetime || !center.InBounds(wave.map))
                { waves.RemoveAt(i); continue; }
                float width = ShinraWaveProfile.Width(distance);
                if (ShinraWaveProfile.DealsDamage(wave.age) && wave.caster != null &&
                    !wave.caster.Destroyed && wave.caster.Map == wave.map)
                    RinneganUtility.ApplyDirectionalWaveSlice(wave.caster, center,
                        width, wave.direction, wave.affected,
                        NinjutsuSystem.ElementalRepulsion.Directional(center.ToVector3Shifted(), width, wave.direction, wave));
                // The pressure front keeps moving after the damaging portion,
                // slows down and fades rather than vanishing at the range limit.
                if (wave.age == 1 || wave.age % 3 == 0)
                    RinneganUtility.DrawDirectionalWaveSlice(wave.map, front, width,
                        wave.direction, ShinraWaveProfile.Opacity(wave.age));
            }
        }
    }

    public class HediffCompProperties_Rinnegan : HediffCompProperties
    {
        public HediffCompProperties_Rinnegan() => compClass = typeof(HediffComp_Rinnegan);
    }

    internal static class RinneganAwakening
    {
        internal static bool HasHashiramaPower(Pawn pawn) =>
            pawn?.health?.hediffSet != null &&
            (pawn.health.hediffSet.hediffs.Any(h => h.def.defName == "SC_HashiramaCellsHediff") ||
             NinjutsuSystem.NinjaBloodlines.HasHashiramaCompat(pawn));

        internal static bool EligibleEye(Hediff h) =>
            h?.Part != null &&
            (h.def.defName == "SC_MangekyoHediff" || h.def.defName == "SC_EternalMangekyoHediff");

        internal static bool TryAwakenAll(Pawn pawn)
        {
            if (Scribe.mode != LoadSaveMode.Inactive) return false;
            if (SharinganModEntry.Settings?.enableAutomaticRinnegan == false) return false;
            if (pawn?.health?.hediffSet == null || pawn.Dead || !HasHashiramaPower(pawn))
                return false;

            List<Hediff> eligibleEyes = pawn.health.hediffSet.hediffs
                .Where(EligibleEye)
                .ToList();
            if (eligibleEyes.Count == 0) return false;

            HediffDef rinneganDef = DefDatabase<HediffDef>.GetNamed("SC_RinneganHediff");
            int evolvedCount = 0;
            foreach (Hediff eye in eligibleEyes)
            {
                if (EvolveEye(pawn, eye, rinneganDef))
                    evolvedCount++;
            }
            if (evolvedCount == 0) return false;
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            SharinganAbilityUtility.Sync(pawn);
            Find.LetterStack.ReceiveLetter(NinjutsuSystem.NinjaLocalization.T("NAR_55213D0DE8DB"),
                NinjutsuSystem.NinjaLocalization.T("NAR_F11A06505A8B", pawn.LabelShort),
                LetterDefOf.PositiveEvent, pawn);
            return true;
        }

        internal static bool EvolveEye(Pawn pawn, Hediff oldEye, HediffDef rinneganDef)
        {
            if (pawn?.health?.hediffSet == null || oldEye?.Part == null || rinneganDef == null ||
                !pawn.health.hediffSet.hediffs.Contains(oldEye))
                return false;
            HediffComp_MangekyoTechnique source = oldEye.TryGetComp<HediffComp_MangekyoTechnique>();
            List<Thing> transfer = source?.TakeKamuiContents() ?? new List<Thing>();
            try
            {
                BodyPartRecord part = oldEye.Part;
                ThingDef oldSpawn = oldEye.def.spawnThingOnRemoved;
                oldEye.def.spawnThingOnRemoved = null;
                try { pawn.health.RemoveHediff(oldEye); }
                finally { oldEye.def.spawnThingOnRemoved = oldSpawn; }
                bool oldSuppression = SharinganAbilityUtility.SuppressCloneSetup;
                Hediff rinnegan;
                SharinganAbilityUtility.SuppressCloneSetup = true;
                try { rinnegan = pawn.health.AddHediff(rinneganDef, part); }
                finally { SharinganAbilityUtility.SuppressCloneSetup = oldSuppression; }
                HediffComp_Rinnegan destination = rinnegan?.TryGetComp<HediffComp_Rinnegan>();
                if (destination == null) throw new InvalidOperationException(NinjutsuSystem.NinjaLocalization.T("NAR_399EE9148812"));
                destination.InitializeFrom(source);
                destination.ReceiveKamuiContents(transfer);
                return pawn.health.hediffSet.hediffs.Contains(rinnegan);
            }
            catch
            {
                KamuiContentsLifetime.Release(pawn, transfer, pawn.MapHeld, pawn.PositionHeld);
                throw;
            }
        }
    }

    public class HediffComp_Rinnegan : HediffComp
    {
        private bool amenotejikara;
        private List<int> inheritedTechniques = new List<int>();
        private Pawn originPawn;
        private string originPartLabel;
        private int eternalAwakenTick = -1;
        // 瞳术来源标记：进化/移植流程写入 vs 玩家手动选择（用于旧存档重新自选）
        private bool provenanceFromEvolution;
        private bool provenanceChosen;
        private bool izanagiInheritanceRecorded;
        public int EternalAwakenTick => eternalAwakenTick;
        public void CopyForWoodClone(HediffComp_Rinnegan source)
        {
            if (source == null) return;
            amenotejikara = source.amenotejikara;
            inheritedTechniques = new List<int>(source.inheritedTechniques ?? new List<int>());
            originPawn = source.originPawn ?? source.parent.pawn;
            originPartLabel = source.originPartLabel;
            eternalAwakenTick = source.eternalAwakenTick;
            provenanceFromEvolution = source.provenanceFromEvolution;
            provenanceChosen = source.provenanceChosen;
            izanagiInheritanceRecorded = true;
            kamuiContents = new List<Thing>();
        }
        public Pawn OriginPawn => originPawn;
        internal string OriginPartLabel => originPartLabel ?? parent.Part?.Label;
        internal void RebindEdoIdentity(Pawn dead,Pawn reanimated)
        { if(originPawn==null||originPawn==dead)originPawn=reanimated; }
        public IEnumerable<MangekyoTechnique> InheritedTechniques =>
            (inheritedTechniques ?? new List<int>()).Select(x => (MangekyoTechnique)x);
        internal MangekyoTechnique? PrimaryInheritedTechnique => inheritedTechniques?.Count > 0
            ? (MangekyoTechnique)inheritedTechniques[0]
            : (MangekyoTechnique?)null;
        private int kotoCooldownUntil;
        internal int KotoCooldownRemaining => Math.Max(0, kotoCooldownUntil - GenTicks.TicksGame);
        internal void SetKotoCooldown(int ticks) => kotoCooldownUntil = GenTicks.TicksGame + ticks;

        public bool HasAmenotejikara => amenotejikara;
        public bool HasTechnique(MangekyoTechnique technique) =>
            inheritedTechniques?.Contains((int)technique) == true;

        internal void GrantIzanagi()
        {
            if (HasTechnique(MangekyoTechnique.Izanagi)) return;
            inheritedTechniques ??= new List<int>();
            inheritedTechniques.Add((int)MangekyoTechnique.Izanagi);
        }

        internal void RecoverLegacyIzanagi(bool previouslyAwakened)
        {
            if (izanagiInheritanceRecorded) return;
            izanagiInheritanceRecorded = true;
            if (!previouslyAwakened || !provenanceFromEvolution || originPawn != parent.pawn ||
                parent.Part == null || parent.pawn.health.hediffSet.PartIsMissing(parent.Part) ||
                HasTechnique(MangekyoTechnique.Izanagi)) return;

            GrantIzanagi();
        }

        internal void ConsumeIzanagiEye()
        {
            Pawn pawn = parent.pawn;
            BodyPartRecord part = parent.Part;
            SharinganEvolution.RemoveWithoutDropping(parent);
            pawn.health.AddHediff(DefDatabase<HediffDef>.GetNamed("SC_BlindRinneganHediff"), part);
            SharinganAbilityUtility.Sync(pawn);
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
        }
        /// <summary>
        /// 是否记录了任何继承瞳术。直接移植/替换获得的轮回眼没有任何继承记录，
        /// 需按觉醒规则补录（见 EnsureProvenance / SharinganAbilityUtility.Sync）。
        /// </summary>
        public bool HasAnyInheritedTechnique =>
            inheritedTechniques != null && inheritedTechniques.Count > 0;

        /// <summary>
        /// 无继承记录的轮回眼（直接移植/生成）补录瞳术：
        /// 玩家殖民者弹出选择菜单由玩家自选一种（每只眼一种，即融合规则）；
        /// NPC 随机分配一种。结果写入存档，之后永久固定。
        /// 若选择了天照，同步获得天手力资格。
        /// </summary>
        public void EnsureProvenance()
        {
            // Keep any existing inherited or assigned technique; direct editor additions roll once.
            if (inheritedTechniques != null && inheritedTechniques.Count > 0)
            { provenanceChosen = true; return; }
            AssignTechnique(Enum.GetValues(typeof(MangekyoTechnique)).Cast<MangekyoTechnique>()
                .Where(t => t != MangekyoTechnique.Izanagi).RandomElement());
        }
        private void AssignTechnique(MangekyoTechnique technique)
        {
            inheritedTechniques = new List<int> { (int)technique };
            amenotejikara = technique == MangekyoTechnique.Amaterasu;
            provenanceChosen = true;
        }

        // ── 神威异空间存储（轮回眼版，逻辑与万花筒 comp 一致） ──────────
        private List<Thing> kamuiContents = new List<Thing>();

        public bool HasKamuiContents => (kamuiContents != null && kamuiContents.Count > 0) || KamuiDimensionUtility.Registry?.HasContents == true;
        internal List<Thing> TakeKamuiContents() => KamuiContentsLifetime.Take(ref kamuiContents);
        internal void ReceiveKamuiContents(List<Thing> contents) => KamuiContentsLifetime.Move(contents, kamuiContents);

        public bool TryStoreInKamui(Thing thing)
        {
            bool result = KamuiDimensionUtility.Registry?.Absorb(parent.pawn, thing) == true;
            if (result) SharinganAbilityUtility.Sync(parent.pawn);
            return result;
        }

        public bool TryReleaseFromKamui(IntVec3 cell, Map map)
        {
            KamuiDimensionUtility.Registry?.Migrate(parent.pawn, kamuiContents);
            bool result = KamuiDimensionUtility.Registry?.Release(parent.pawn, map, cell) == true;
            if (result) SharinganAbilityUtility.Sync(parent.pawn);
            return result;
        }

        public void InitializeFrom(HediffComp_MangekyoTechnique source)
        {
            originPawn = source?.OriginPawn ?? parent.pawn;
            originPartLabel = source?.OriginPartLabel ?? parent.Part?.Label;
            eternalAwakenTick = source?.EternalAwakenTick ?? Find.TickManager.TicksGame;
            amenotejikara = source != null && source.HasTechnique(MangekyoTechnique.Amaterasu);
            if (source?.HasTechnique(MangekyoTechnique.Kotoamatsukami) == true)
                SetKotoCooldown(source.CooldownRemaining);
            inheritedTechniques = source == null
                ? new List<int>()
                : Enum.GetValues(typeof(MangekyoTechnique)).Cast<MangekyoTechnique>()
                    .Where(source.HasTechnique)
                    .Select(t => (int)t).ToList();
            provenanceFromEvolution = true;
            izanagiInheritanceRecorded = true;
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public void InitializeFrom(CompRinneganData data)
        {
            if (data == null) return;
            originPawn = data.OriginPawn;
            originPartLabel = data.SourcePartLabel;
            if (data.EternalAwakenTick >= 0) eternalAwakenTick = data.EternalAwakenTick;
            amenotejikara = data.HasAmenotejikara;
            inheritedTechniques = data.Techniques.Select(x => (int)x).Distinct().ToList();
            provenanceFromEvolution = true;
            izanagiInheritanceRecorded = true;
        }

        public override string CompTipStringExtra =>
            RinneganDataUtility.Describe(originPawn, OriginPartLabel, amenotejikara, InheritedTechniques) +
            "\n" + "SC_RinneganMentalImmunity235".Translate() +
            (HasTechnique(MangekyoTechnique.Izanagi) ? "\n" + GameComponent_IzanagiAwakening.PassiveTip : "");

        public override void CompPostPostAdd(DamageInfo? dinfo)
        {
            base.CompPostPostAdd(dinfo);
            if (Scribe.mode == LoadSaveMode.Inactive) izanagiInheritanceRecorded = true;
            RinneganMentalImmunity235.ClearExisting(parent.pawn);
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            if (kamuiContents.Count > 0 && parent.pawn.IsHashIntervalTick(120)) KamuiDimensionUtility.Registry?.Migrate(parent.pawn, kamuiContents);
            if (eternalAwakenTick < 0) eternalAwakenTick = Find.TickManager.TicksGame;
        }

        public override void CompPostPostRemoved()
        {
            KamuiContentsLifetime.Release(parent.pawn, TakeKamuiContents(),
                parent.pawn.MapHeld, parent.pawn.PositionHeld);
            base.CompPostPostRemoved();
            SharinganAbilityUtility.Sync(parent.pawn);
        }

        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref amenotejikara, "rinneganAmenotejikara", false);
            Scribe_Values.Look(ref kotoCooldownUntil, "rinneganKotoCooldownUntil");
            Scribe_References.Look(ref originPawn, "rinneganOriginPawn");
            Scribe_Values.Look(ref originPartLabel, "rinneganOriginPartLabel");
            Scribe_Values.Look(ref eternalAwakenTick, "rinneganEternalAwakenTick", -1);
            Scribe_Collections.Look(ref inheritedTechniques, "rinneganInheritedTechniques", LookMode.Value);
            Scribe_Values.Look(ref provenanceFromEvolution, "rinneganProvenanceFromEvolution", false);
            Scribe_Values.Look(ref provenanceChosen, "rinneganProvenanceChosen", false);
            Scribe_Values.Look(ref izanagiInheritanceRecorded, "rinneganIzanagiInheritanceRecorded", false);
            Scribe_Collections.Look(ref kamuiContents, "rinneganKamuiContents", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                inheritedTechniques ??= new List<int>();
                kamuiContents ??= new List<Thing>();
                kamuiContents.RemoveAll(thing => thing == null);
            }
        }
    }

    public class Recipe_EvolveRinnegan : Recipe_InstallArtificialBodyPart
    {
        public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe) =>
            RinneganAwakening.HasHashiramaPower(pawn)
            ? pawn.health.hediffSet.hediffs
                .Where(RinneganAwakening.EligibleEye)
                .Select(h => h.Part)
            : Enumerable.Empty<BodyPartRecord>();

        public override void ApplyOnPawn(Pawn pawn, BodyPartRecord part, Pawn billDoer,
            List<Thing> ingredients, Bill bill)
        {
            if (!RinneganAwakening.HasHashiramaPower(pawn))
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_16D533D5BB20"), pawn,
                    MessageTypeDefOf.RejectInput, false);
                return;
            }
            Hediff oldEye = pawn.health.hediffSet.hediffs.FirstOrDefault(h =>
                RinneganAwakening.EligibleEye(h) && h.Part == part);
            if (oldEye == null) return;

            RinneganAwakening.EvolveEye(pawn, oldEye, DefDatabase<HediffDef>.GetNamed("SC_RinneganHediff"));
            pawn.Drawer?.renderer?.SetAllGraphicsDirty();
            SharinganAbilityUtility.Sync(pawn);
        }
    }

    internal static class RinneganUtility
    {
        internal static bool HasRinnegan(Pawn pawn) => pawn?.health?.hediffSet?.hediffs
            .Any(h => h.def.defName == "SC_RinneganHediff") == true || NinjutsuSystem.Puppets227.SixReceiver(pawn);

        internal static bool HasAmenotejikara(Pawn pawn) => pawn?.health?.hediffSet?.hediffs
            .Where(h => h.def.defName == "SC_RinneganHediff")
            .Select(h => h.TryGetComp<HediffComp_Rinnegan>())
            .Any(c => c?.HasAmenotejikara == true) == true;

        internal static void MoveThing(Thing thing, IntVec3 destination, Map map)
        {
            if (thing == null || !thing.Spawned || map == null || !destination.InBounds(map)) return;
            IntVec3 cell = CellFinder.StandableCellNear(destination, map, 2f);
            if (thing is Pawn pawn)
            {
                pawn.pather?.StopDead();
                pawn.Position = cell;
                pawn.Notify_Teleported(false, false);
            }
            else
            {
                thing.DeSpawn(DestroyMode.Vanish);
                GenPlace.TryPlaceThing(thing, cell, map, ThingPlaceMode.Near);
            }
        }

        internal static IntVec3 StepToward(IntVec3 from, IntVec3 toward, Map map, int distance = 2)
        {
            Vector3 delta = (toward - from).ToVector3();
            if (delta.sqrMagnitude < 0.01f) return from;
            IntVec3 wanted = from + (delta.normalized * distance).ToIntVec3();
            return wanted.InBounds(map) ? wanted : from;
        }

        internal static void RadialRepulse(Pawn caster, IntVec3 center, float radius)
        {
            Map map = caster.Map;
            var pulse = NinjutsuSystem.ElementalRepulsion.Radial(center, 0f, radius, 1f, false, new object());
            PushElementalAttacks(map, pulse);
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(center, map, radius, true).ToList())
            {
                if (thing == caster || !thing.Spawned ||
                    NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, thing)) continue;
                if (pulse.PushFire(thing)) continue;
                if (thing is Projectile projectile)
                {
                    RepelProjectile(projectile, pulse);
                    continue;
                }
                if (thing is Pawn || thing.def.category == ThingCategory.Item)
                {
                    IntVec3 direction = thing.Position - center;
                    IntVec3 destination = thing.Position + new IntVec3(
                        Math.Sign(direction.x) * 7, 0, Math.Sign(direction.z) * 7);
                    MoveThing(thing, destination, map);
                    if (thing is Pawn pawn && pawn.HostileTo(caster))
                        NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(pawn, new DamageInfo(DamageDefOf.Blunt, 12f, 0.2f, -1f, caster));
                }
            }
            FleckMaker.Static(center, map, FleckDefOf.PsycastAreaEffect, radius);
        }

        internal static bool RepelProjectile(Projectile projectile, NinjutsuSystem.ElementalRepulsion pulse)
        {
            if ((int)NinjutsuSystem.ElementalPressure.ProjectileNature(projectile) >= 0)
                return projectile is NinjutsuSystem.BeastNinjutsuProjectile elemental && elemental.TryRepel(pulse);
            projectile.Destroy(DestroyMode.Vanish);
            return true;
        }

        internal static void PushElementalAttacks(Map map, NinjutsuSystem.ElementalRepulsion pulse)
        {
            pulse.PushAttacks(map);
            NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_Amaterasu>(map)?.ExtinguishIn(pulse);
        }

        internal static bool Threatens(Projectile projectile, Pawn guard) =>
            (projectile.Launcher == null || projectile.Launcher.Faction != guard.Faction) &&
            (!(projectile is NinjutsuSystem.BeastNinjutsuProjectile elemental) ||
             elemental.RepulsionRevision == 0 || elemental.Approaching(guard.Position));

        internal static bool ShinraReady(Pawn pawn)
        {
            AbilityDef activeDef = DefDatabase<AbilityDef>.GetNamedSilentFail("SC_ShriRaTensei");
            AbilityDef guardDef = DefDatabase<AbilityDef>.GetNamedSilentFail("SC_ShriRaGuard");
            Ability active = activeDef == null ? null : pawn?.abilities?.GetAbility(activeDef);
            Ability guard = guardDef == null ? null : pawn?.abilities?.GetAbility(guardDef);
            return (active == null || !active.OnCooldown) && (guard == null || !guard.OnCooldown);
        }

        internal static void StartShinraCooldown(Pawn pawn)
        {
            foreach (string name in new[] { "SC_ShriRaTensei", "SC_ShriRaGuard" })
            {
                AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(name);
                Ability ability = def == null ? null : pawn?.abilities?.GetAbility(def);
                ability?.StartCooldown(300);
            }
            Hediff guardHediff = pawn?.health?.hediffSet?.hediffs.FirstOrDefault(h =>
                h.def.defName == "SC_ShriRaGuardActive");
            guardHediff?.TryGetComp<HediffComp_AutoShinra>()?.StartCooldown();
        }

        private static Hediff ShinraGuard(Pawn pawn)
        {
            var hediffs = pawn?.health?.hediffSet?.hediffs;
            if (hediffs == null) return null;
            for (int i = 0; i < hediffs.Count; i++)
                if (hediffs[i].def.defName == "SC_ShriRaGuardActive") return hediffs[i];
            return null;
        }

        internal static bool HasShinraGuard(Pawn pawn) => ShinraGuard(pawn) != null;

        internal static bool AutoProtectionActive(Pawn guard)
        {
            return ShinraGuard(guard)?.TryGetComp<HediffComp_AutoShinra>()?.ProtectionActive == true;
        }

        internal static bool HasHostileProjectileNear(Pawn guard)
        {
            Map map = guard.Map;
            IntVec3 center = guard.Position;
            int cells = GenRadial.NumCellsInRadius(5f);
            for (int i = 0; i < cells; i++)
            {
                IntVec3 cell = center + GenRadial.RadialPattern[i];
                if (!cell.InBounds(map)) continue;
                List<Thing> things = cell.GetThingList(map);
                for (int j = 0; j < things.Count; j++)
                    if (things[j] is Projectile projectile && projectile.Spawned
                        && projectile.Position.DistanceToSquared(center) <= 25
                        && Threatens(projectile, guard))
                        return true;
            }
            return false;
        }

        internal static bool TryAutoShinra(Pawn guard, bool confirmedAttack = false)
        {
            Hediff guardHediff = ShinraGuard(guard);
            HediffComp_AutoShinra state = guardHediff?.TryGetComp<HediffComp_AutoShinra>();
            if (guardHediff == null || state == null || !state.Ready || guard.Map == null ||
                guard.Dead || guard.Downed) return false;

            if (!confirmedAttack && !HasHostileProjectileNear(guard)) return false;
            if (!TryPayLinked(guard, LinkedShinraCost)) return false;
            // Reserve the cooldown before dealing counter-damage; two guards must
            // not recursively trigger one another while both are still ready.
            StartShinraCooldown(guard);
            RadialRepulse(guard, guard.Position, 4.5f);
            DefDatabase<SoundDef>.GetNamedSilentFail("SC_ShinraTenseiSound")
                ?.PlayOneShot(new TargetInfo(guard.Position, guard.Map));
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_RinneganGuardVisuals>(guard.Map))?.Burst(guard.Position);
            return true;
        }

        internal static void DirectionalRepulse(Pawn caster, IntVec3 targetCell)
        {
            GameComponent_ShriRaWaves.Launch(caster, targetCell);
        }

        internal static void ApplyDirectionalWaveSlice(Pawn caster, IntVec3 center,
            float width, Vector3 direction, HashSet<int> affected, NinjutsuSystem.ElementalRepulsion pulse)
        {
            Map map = caster.Map;
            PushElementalAttacks(map, pulse);
            List<Thing> things = GenRadial.RadialCellsAround(center, width, true)
                .Where(cell => cell.InBounds(map))
                .SelectMany(cell => cell.GetThingList(map))
                .Distinct().ToList();
            foreach (Thing thing in things)
            {
                if (thing == caster || !thing.Spawned ||
                    NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, thing) ||
                    !affected.Add(thing.thingIDNumber)) continue;
                if (pulse.PushFire(thing)) continue;
                if (thing is Projectile projectile)
                {
                    RepelProjectile(projectile, pulse);
                }
                else if (thing is Pawn || thing.def.category == ThingCategory.Item)
                {
                    IntVec3 destination = thing.Position + (direction * 9f).ToIntVec3();
                    MoveThing(thing, destination, map);
                    if (thing is Pawn pawn)
                        NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(pawn, new DamageInfo(DamageDefOf.Blunt, 10f, 0.15f, -1f, caster));
                }
                else if (thing.def.category == ThingCategory.Building)
                    NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(thing, new DamageInfo(DamageDefOf.Blunt, 35f, 0.25f, -1f, caster));
            }
        }

        internal static void DrawDirectionalWaveSlice(Map map, Vector3 center, float width,
            Vector3 direction, float opacity)
        {
            if (map == null || opacity <= .005f || !center.ToIntVec3().InBounds(map)) return;
            FleckCreationData pressure = FleckMaker.GetDataStatic(center, map,
                FleckDefOf.PsycastAreaEffect, width * 1.4f);
            pressure.instanceColor = new Color(1f, 1f, 1f, opacity);
            pressure.velocityAngle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            pressure.velocitySpeed = 3f * opacity;
            map.flecks.CreateFleck(pressure);
            FleckCreationData dust = FleckMaker.GetDataStatic(center, map,
                FleckDefOf.DustPuffThick, width * .8f);
            dust.instanceColor = new Color(.82f, .72f, 1f, .85f * opacity);
            dust.velocityAngle = pressure.velocityAngle;
            dust.velocitySpeed = pressure.velocitySpeed;
            map.flecks.CreateFleck(dust);
        }

        internal static bool TryPay(Pawn pawn, float focus) => OcularPowerUtility.TryPay(pawn, focus, true);

        internal const float LinkedShinraCost = .10f;
        internal const float LinkedSuperShinraCost = .30f;
        internal static bool CanPayLinked(Pawn caster, float cost) =>
            !NinjutsuSystem.Puppets227.IsSixPaths(caster) || OcularPowerUtility.CanPay(caster, cost, false);
        internal static bool TryPayLinked(Pawn caster, float cost) =>
            !NinjutsuSystem.Puppets227.IsSixPaths(caster) || OcularPowerUtility.TryPay(caster, cost, false);
        internal static bool LinkedGizmoDisabled(Pawn caster, float cost, out string reason)
        {
            reason = null;
            if (CanPayLinked(caster, cost)) return false;
            reason = NinjutsuSystem.NinjaLocalization.T("NAR_BBE1504184EE") + " / " +
                NinjutsuSystem.NinjaLocalization.T("NAR_111AA9F5F8C4", cost * 100f);
            return true;
        }
    }

    public class CompProperties_ShriRaTensei : CompProperties_AbilityEffect
    { public CompProperties_ShriRaTensei() => compClass = typeof(CompAbilityEffect_ShriRaTensei); }
    public class CompAbilityEffect_ShriRaTensei : CompAbilityEffect
    {
        public override bool GizmoDisabled(out string reason) =>
            RinneganUtility.LinkedGizmoDisabled(parent.pawn, RinneganUtility.LinkedShinraCost, out reason) ||
            base.GizmoDisabled(out reason);
        public override bool CanApplyOn(LocalTargetInfo target, LocalTargetInfo dest) =>
            RinneganUtility.CanPayLinked(parent.pawn, RinneganUtility.LinkedShinraCost) && base.CanApplyOn(target, dest);
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) =>
            target.IsValid && target.Cell.IsValid;
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            if (!RinneganUtility.TryPayLinked(caster, RinneganUtility.LinkedShinraCost)) return;
            base.Apply(target, dest);
            RinneganUtility.DirectionalRepulse(caster, target.Cell);
            RinneganUtility.StartShinraCooldown(caster);
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_7593EF54D5A7", caster.LabelShort), caster,
                MessageTypeDefOf.NeutralEvent, false);
        }
    }

    public class CompProperties_ShriRaGuard : CompProperties_AbilityEffect
    { public HediffDef hediffDef; public CompProperties_ShriRaGuard() => compClass = typeof(CompAbilityEffect_ShriRaGuard); }
    public class CompAbilityEffect_ShriRaGuard : CompAbilityEffect
    {
        public new CompProperties_ShriRaGuard Props => (CompProperties_ShriRaGuard)props;
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn pawn = parent.pawn;
            Hediff active = pawn.health.hediffSet.GetFirstHediffOfDef(Props.hediffDef);
            if (active != null) pawn.health.RemoveHediff(active); else pawn.health.AddHediff(Props.hediffDef);
        }
    }

    public class HediffCompProperties_AutoShinra : HediffCompProperties
    {
        public HediffCompProperties_AutoShinra() => compClass = typeof(HediffComp_AutoShinra);
    }

    public class HediffComp_AutoShinra : HediffComp
    {
        private int readyTick;
        private int protectionUntilTick;
        public bool Ready => Find.TickManager.TicksGame >= readyTick;
        public bool ProtectionActive => Find.TickManager.TicksGame < protectionUntilTick;
        public void StartCooldown()
        {
            readyTick = Find.TickManager.TicksGame + 300;
            protectionUntilTick = Find.TickManager.TicksGame + 90;
        }
        public override void CompExposeData()
        {
            base.CompExposeData();
            Scribe_Values.Look(ref readyTick, "autoShinraReadyTick", 0);
            Scribe_Values.Look(ref protectionUntilTick, "autoShinraProtectionUntilTick", 0);
        }
    }

    [HarmonyPatch(typeof(Projectile), "Tick")]
    internal static class RinneganProjectileGuardPatch
    {
        private static void Postfix(Projectile __instance)
        {
            if (__instance == null || __instance.Destroyed || !__instance.Spawned) return;
            Pawn guard = __instance.Map.mapPawns.AllPawnsSpawned.FirstOrDefault(p =>
                RinneganUtility.HasShinraGuard(p) &&
                p.Position.DistanceToSquared(__instance.Position) <= 16 &&
                RinneganUtility.Threatens(__instance, p));
            if (guard != null) RinneganUtility.TryAutoShinra(guard);
        }
    }

    [HarmonyPatch]
    internal static class RinneganProjectileImpactGuardPatch
    {
        private static readonly Dictionary<System.Reflection.MethodBase, bool> readableImpacts =
            new Dictionary<System.Reflection.MethodBase, bool>();

        private static bool ReadableImpact(System.Reflection.MethodInfo method)
        {
            if (readableImpacts.TryGetValue(method, out bool readable)) return readable;
            try
            {
                // Harmony must resolve the body's references before it can patch
                // a method. A projectile built for an older game may have a valid
                // Impact signature but call a removed explosion API inside it.
                PatchProcessor.GetOriginalInstructions(method);
                readableImpacts[method] = true;
                return true;
            }
            catch (Exception error) when (ExternalDependencyFailure(method, error))
            {
                readableImpacts[method] = false;
                Log.Warning("[NinjutsuCompatibility] Skipped incompatible projectile Impact: " +
                    method.DeclaringType.FullName + " (" + method.Module.Assembly.GetName().Name +
                    "). Other projectile guards remain enabled. " + error.GetType().Name + ": " + error.Message);
                return false;
            }
        }

        private static bool ExternalDependencyFailure(System.Reflection.MethodInfo method, Exception error)
        {
            var assembly = method.Module.Assembly;
            if (assembly == typeof(Projectile).Assembly || assembly == typeof(RinneganProjectileImpactGuardPatch).Assembly ||
                assembly == typeof(NinjutsuSystem.ChakraUtility).Assembly) return false;
            return error is MissingMemberException || error is TypeLoadException ||
                error is System.Reflection.ReflectionTypeLoadException || error is System.IO.FileNotFoundException ||
                error is System.IO.FileLoadException || error is BadImageFormatException;
        }

        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            IEnumerable<Type> types = new[] { typeof(Projectile) }
                .Concat(GenTypes.AllSubclasses(typeof(Projectile)));
            foreach (Type type in types)
            {
                foreach (System.Reflection.MethodBase method in ImpactMethods(type)) yield return method;
            }
        }

        internal static IEnumerable<System.Reflection.MethodBase> ImpactMethods(Type type)
        {
            if (type == null || !typeof(Projectile).IsAssignableFrom(type)) yield break;
            // Projectile subclasses from other mods may add unrelated Impact
            // overloads. Only patch concrete declarations of the native contract.
            foreach (System.Reflection.MethodInfo method in type.GetMethods(
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.Public |
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.DeclaredOnly))
            {
                if (method.Name != "Impact" || method.ReturnType != typeof(void) ||
                    method.IsAbstract || method.ContainsGenericParameters) continue;
                System.Reflection.ParameterInfo[] parameters = method.GetParameters();
                if (parameters.Length == 2 && parameters[0].ParameterType == typeof(Thing) &&
                    parameters[1].ParameterType == typeof(bool) && ReadableImpact(method)) yield return method;
            }
        }

        private static bool Prefix(Projectile __instance)
        {
            if (__instance == null || __instance.Destroyed || __instance.Map == null) return true;
            Pawn guard = __instance.Map.mapPawns.AllPawnsSpawned.FirstOrDefault(pawn =>
                RinneganUtility.HasShinraGuard(pawn) &&
                pawn.Position.DistanceToSquared(__instance.Position) <= 25 &&
                RinneganUtility.Threatens(__instance, pawn));
            if (guard == null) return true;
            var elemental = __instance as NinjutsuSystem.BeastNinjutsuProjectile;
            int revision = elemental?.RepulsionRevision ?? 0;
            bool blocked = RinneganUtility.AutoProtectionActive(guard) ||
                           RinneganUtility.TryAutoShinra(guard, true);
            if (!blocked) return true;
            if (__instance.Destroyed || elemental != null && elemental.RepulsionRevision != revision) return false;
            return !RinneganUtility.RepelProjectile(__instance,
                NinjutsuSystem.ElementalRepulsion.Radial(guard.Position, 0f, 5f, 1f, false, null));
        }
    }

    [HarmonyPatch(typeof(Pawn), "Tick")]
    internal static class RinneganMeleeGuardPatch
    {
        private static void Postfix(Pawn __instance)
        {
            if (__instance != null && RinneganUtility.HasShinraGuard(__instance) &&
                __instance.IsHashIntervalTick(5))
                RinneganUtility.TryAutoShinra(__instance);
        }
    }

    public class CompProperties_BanshoTenin : CompProperties_AbilityEffect
    { public CompProperties_BanshoTenin() => compClass = typeof(CompAbilityEffect_BanshoTenin); }
    public class CompAbilityEffect_BanshoTenin : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) => target.HasThing;
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Thing thing = target.Thing;
            Pawn caster = parent.pawn;
            if (thing == null || !thing.Spawned) return;
            base.Apply(target, dest);
            TargetingParameters parameters = new TargetingParameters
            {
                canTargetSelf = true,
                canTargetPawns = true,
                canTargetHumans = true,
                canTargetAnimals = true,
                canTargetMechs = true,
                canTargetItems = true,
                canTargetBuildings = true,
                canTargetLocations = true,
                mapObjectTargetsMustBeAutoAttackable = false,
                mustBeSelectable = false
            };
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_C2DE12A1AD5E"),
                caster, MessageTypeDefOf.NeutralEvent, false);
            Find.Targeter.BeginTargeting(parameters, destinationTarget =>
            {
                Thing destinationThing = destinationTarget.Thing;
                if (!destinationTarget.IsValid || destinationThing == thing ||
                    (destinationThing != null && !destinationThing.Spawned)) return;
                if (NinjutsuSystem.ShadowCloneNinjutsuSafety.Protects(caster, thing)) return;
                if(!NinjutsuSystem.NinjutsuStageAudio.LegacyRelease(caster,"SC_BanshoTenin"))DefDatabase<SoundDef>.GetNamedSilentFail("SC_BanshoTeninSound")
                    ?.PlayOneShot(new TargetInfo(caster.Position, caster.Map));
                IntVec3 old = thing.Position;
                IntVec3 destination = destinationThing?.Position ?? destinationTarget.Cell;
                if (!destination.InBounds(caster.Map) || destination == thing.Position) return;
                bool collision = destinationThing is Building ||
                                 destinationThing?.def.category == ThingCategory.Building;
                float travel = old.DistanceTo(destination);
                IntVec3 impactCell = collision
                    ? CellFinder.StandableCellNear(destination, caster.Map, 2f)
                    : destination;
                RinneganUtility.MoveThing(thing, impactCell, caster.Map);
                NinjutsuSystem.NinjutsuStageAudio.Impact(caster,"SC_BanshoTenin",impactCell,caster.Map);NinjutsuSystem.NinjutsuStageAudio.Finish(caster,"SC_BanshoTenin");
                if (collision && thing is Pawn pawn)
                {
                    float damage = Mathf.Clamp(12f + travel * 2.5f, 18f, 70f);
                    NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(pawn, new DamageInfo(DamageDefOf.Crush, damage, 0.4f, -1f, caster));
                    if (destinationThing != null)
                        NinjutsuSystem.ShadowCloneNinjutsuSafety.Hit(destinationThing, new DamageInfo(DamageDefOf.Blunt, damage * 0.6f, 0.1f, -1f, caster));
                    Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_427541E18F36", pawn.LabelShort, destinationThing.LabelShort, damage),
                        pawn, MessageTypeDefOf.NegativeEvent, false);
                }
            }, caster, null, null, false);
        }
    }

    public class CompProperties_Amenotejikara : CompProperties_AbilityEffect
    { public CompProperties_Amenotejikara() => compClass = typeof(CompAbilityEffect_Amenotejikara); }
    public class CompAbilityEffect_Amenotejikara : CompAbilityEffect
    {
        public override bool Valid(LocalTargetInfo target, bool throwMessages = false) => target.HasThing;
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            Thing a = target.Thing;
            TargetingParameters parameters = TargetingParameters.ForThing();
            parameters.canTargetSelf = true;
            parameters.canTargetPawns = true;
            parameters.canTargetHumans = true;
            parameters.canTargetAnimals = true;
            parameters.canTargetMechs = true;
            parameters.canTargetItems = true;
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_A6F422F2C7DC"),
                caster, MessageTypeDefOf.NeutralEvent, false);
            Find.Targeter.BeginTargeting(parameters, second =>
            {
                Thing b = second.Thing;
                if (b == null || b == a || !b.Spawned || b.Map != caster.Map) return;
                if (!RinneganUtility.TryPay(caster, 0.06f)) return;
                IntVec3 ac = a.Position, bc = b.Position;
                RinneganUtility.MoveThing(a, bc, caster.Map);
                RinneganUtility.MoveThing(b, ac, caster.Map);
            }, caster, null, null, false);
            base.Apply(target, dest);
        }
    }

    public class CompProperties_ChibakuTensei : CompProperties_AbilityEffect
    { public CompProperties_ChibakuTensei() => compClass = typeof(CompAbilityEffect_ChibakuTensei); }
    public class CompAbilityEffect_ChibakuTensei : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            IntVec3 cell = target.Cell;
            List<FloatMenuOption> choices = new List<FloatMenuOption>
            {
                new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_2D188C492966"), () => SpawnCore(caster, cell, 16f)),
                new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_21DBE8E6D987"), () => SpawnCore(caster, cell, 24f)),
                new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_691D4115559D"), () => SpawnCore(caster, cell, 32f))
            };
            Find.WindowStack.Add(new FloatMenu(choices));
            base.Apply(target, dest);
        }

        private static void SpawnCore(Pawn caster, IntVec3 cell, float radius)
        {
            Thing core = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("SC_ChibakuCore"));
            if (caster?.Spawned != true || !cell.InBounds(caster.Map)) return;
            GenSpawn.Spawn(core, cell, caster.Map);
            core.TryGetComp<CompChibakuCore>()?.Launch(caster, radius);
        }
    }

    public class CompProperties_ChibakuCore : CompProperties
    { public CompProperties_ChibakuCore() => compClass = typeof(CompChibakuCore); }
    public class CompChibakuCore : ThingComp
    {
        private Pawn caster;
        private int bornTick;
        private int launchedTick, flightTicks;
        private Vector3 flightOrigin;
        private int absorbed;
        private float radius = 16f;
        private List<Pawn> sealedPawns = new List<Pawn>();
        private List<Pawn> legacySealedPawns;
        private readonly RetainedPawnRelease<Pawn> pawnRelease = new RetainedPawnRelease<Pawn>();
        private bool releasePrepared;
        private List<Thing> storedBuildings = new List<Thing>();
        private bool impactStarted;
        private int releaseTick;
        private List<ChibakuDebris> debris = new List<ChibakuDebris>();
        private bool collapsing;
        private int collapseTick, collapseAge;
        public const int FormationTicks = 1200;
        internal IEnumerable<ChibakuDebris> Debris => debris;
        internal bool Collapsing => collapsing;
        internal int VisualAge => collapsing ? collapseAge : Age;
        internal float FallProgress => collapsing ? Mathf.Clamp01((Find.TickManager.TicksGame - collapseTick) / 90f) : 0f;
        internal bool Formed => !Flying && Age >= FormationTicks;
        internal int Age => Mathf.Max(0, Find.TickManager.TicksGame - bornTick);
        internal int Absorbed => absorbed;
        internal float Radius => radius;
        internal bool Flying => flightTicks > 0 && Find.TickManager.TicksGame < bornTick;
        internal float FlightProgress => flightTicks <= 0 ? 1f : Mathf.Clamp01((Find.TickManager.TicksGame - launchedTick) / (float)flightTicks);
        internal Vector3 FlightOrigin => flightOrigin;
        public void Launch(Pawn source, float selectedRadius)
        {
            Initialize(source, selectedRadius);
            launchedTick = Find.TickManager.TicksGame;
            Vector3 direction = (parent.Position - source.Position).ToVector3().normalized;
            flightOrigin = source.DrawPos + direction * .45f + new Vector3(0, 0, .25f);
            flightTicks = Mathf.Clamp(Mathf.CeilToInt(source.Position.DistanceTo(parent.Position) / 24f * 60f), 30, 150);
            bornTick = launchedTick + flightTicks;
        }
        public void Initialize(Pawn source, float selectedRadius)
        { caster = source; radius = Mathf.Clamp(selectedRadius, 10f, 40f); bornTick = Find.TickManager.TicksGame; }
        public override void PostSpawnSetup(bool respawningAfterLoad)
        {
            base.PostSpawnSetup(respawningAfterLoad);
            foreach (Pawn pawn in sealedPawns) RetainSealedPawn(pawn);
        }
        public override void CompTick()
        {
            base.CompTick();
            if (parent.Map == null) return;
            if (collapsing)
            {
                if (!impactStarted && FallProgress >= 1f) Impact();
                else if (impactStarted && Find.TickManager.TicksGame >= releaseTick)
                {
                    if (!releasePrepared)
                    {
                        PlaceRubble(parent.Map, parent.Position);
                        ReleaseBuildings(parent.Map, parent.Position);
                        releasePrepared = true;
                    }
                    ReleaseSealedPawns(parent.Map, parent.Position);
                    if (sealedPawns.Count > 0)
                    { releaseTick = Find.TickManager.TicksGame + 60; return; }
                    parent.Destroy(DestroyMode.Vanish);
                }
                return;
            }
            if (Flying)
            {
                if (parent.IsHashIntervalTick(4)) ChibakuVisuals.FlightTrail(parent, this);
                return;
            }
            if (!parent.IsHashIntervalTick(20)) return;
            int age = Find.TickManager.TicksGame - bornTick;
            if (Formed)
            {
                if (age > 1800) parent.HitPoints = parent.MaxHitPoints;
                return;
            }
            ChibakuVisuals.PullDust(parent, age, radius);
            debris.RemoveAll(d => Find.TickManager.TicksGame - d.startTick > d.duration);
            foreach (IntVec3 ground in GenRadial.RadialCellsAround(parent.Position, radius, true))
            {
                if (!ground.InBounds(parent.Map) || age < ground.DistanceTo(parent.Position) / radius * 480f) continue;
                if (parent.Map.terrainGrid.CanRemoveTopLayerAt(ground))
                {
                    parent.Map.terrainGrid.RemoveTopLayer(ground);
                    absorbed++;
                    if ((ground.x + ground.z) % 4 == 0) ChibakuVisuals.UprootDust(ground, parent.Map, 1);
                }
            }
            foreach (Thing thing in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, radius, true).ToList())
            {
                if (thing == parent || thing == caster || !thing.Spawned) continue;
                bool enemy = thing is Pawn p && caster != null && p.HostileTo(caster);
                if(!NinjutsuSystem.NinjutsuDestruction.Allows(thing))continue;
                // Uproot fixed structures rather than respawning multi-cell buildings across occupied cells.
                bool fixedMatter = thing is Plant || thing.def.category == ThingCategory.Building;
                bool matter = thing.def.category == ThingCategory.Item ||
                              thing.def.category == ThingCategory.Filth || fixedMatter;
                if (!enemy && !matter) continue;
                if (fixedMatter)
                {
                    if (age < thing.Position.DistanceTo(parent.Position) / radius * 480f) continue;
                    debris.Add(new ChibakuDebris {
                        def = thing.def, origin = thing.DrawPos, startTick = Find.TickManager.TicksGame,
                        duration = Mathf.Clamp(Mathf.RoundToInt(thing.Position.DistanceTo(parent.Position) * 5f), 60, 150),
                        size = Mathf.Clamp(Mathf.Max(thing.def.graphicData?.drawSize.x ?? 1f,
                            thing.def.graphicData?.drawSize.y ?? 1f), 1f, 5f)
                    });
                    ChibakuVisuals.UprootDust(thing.Position, parent.Map, thing.def.size.x * thing.def.size.z);
                    absorbed += Mathf.Max(1, thing.def.size.x * thing.def.size.z);
                    if (thing is Building)
                        foreach (IntVec3 occupied in thing.OccupiedRect())
                            if (occupied.InBounds(parent.Map)) parent.Map.roofGrid.SetRoof(occupied, null);
                    if (thing is Building)
                    {
                        thing.DeSpawn(DestroyMode.Vanish);
                        storedBuildings.Add(thing);
                    }
                    else thing.Destroy(DestroyMode.Vanish);
                    continue;
                }
                if (thing.Position.DistanceToSquared(parent.Position) <= 4)
                {
                    if (enemy && age > 600)
                    {
                        Pawn pawn = (Pawn)thing;
                        ChibakuCaptiveRelations.Remember(pawn,caster);
                        pawn.DeSpawn(DestroyMode.Vanish);
                        sealedPawns.Add(pawn);
                        RetainSealedPawn(pawn);
                    }
                    else if (matter)
                    {
                        absorbed += thing.stackCount;
                        thing.Destroy(DestroyMode.Vanish);
                    }
                }
                else RinneganUtility.MoveThing(thing,
                    RinneganUtility.StepToward(thing.Position, parent.Position, parent.Map, 2), parent.Map);
            }
            if (age > 1800) parent.HitPoints = parent.MaxHitPoints;
        }
        public override string CompInspectStringExtra() =>
            NinjutsuSystem.NinjaLocalization.T("NAR_00ACECD1794A", radius, absorbed, sealedPawns.Count);
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (caster?.Faction == Faction.OfPlayer)
            {
                yield return new Command_Action
                {
                    defaultLabel = NinjutsuSystem.NinjaLocalization.T("NAR_6FCC57444923"),
                    defaultDesc = NinjutsuSystem.NinjaLocalization.T("NAR_2C7F77025E77"),
                    icon = ContentFinder<Texture2D>.Get("UI/Abilities/Rinnegan"),
                    action = ReleaseAndDestroy
                };
            }
        }
        private void ReleaseAndDestroy()
        {
            if (collapsing || parent.Map == null) return;
            if (!Flying && Age > 90)
            {
                collapsing = true;
                collapseTick = Find.TickManager.TicksGame;
                collapseAge = Age;
                debris.Clear();
                return;
            }
            Map map = parent.Map;
            IntVec3 cell = parent.Position;
            int count = ReleaseSealedPawns(map, cell);
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_5D64DE7881EE", count), parent,
                MessageTypeDefOf.NeutralEvent, false);
            if (sealedPawns.Count == 0) parent.Destroy(DestroyMode.Vanish);
        }

        private void Impact()
        {
            impactStarted = true;
            releaseTick = Find.TickManager.TicksGame + 90;
            Map map = parent.Map;
            IntVec3 cell = parent.Position;
            float diameter = ChibakuVisuals.Diameter(collapseAge, radius);
            float impactRadius = Mathf.Max(2f, diameter * .5f + 2f);
            int damage = Mathf.RoundToInt(Mathf.Lerp(45f, 360f,
                Mathf.Clamp01(collapseAge / (float)FormationTicks)));
            // Keep the container until the impact finishes; its sealed pawns are released afterwards.
            using(NinjutsuSystem.ShadowCloneNinjutsuSafety.Begin(caster))
            GenExplosion.DoExplosion(cell, map, impactRadius, DamageDefOf.Crush, caster,
                damage, 1f, explosionSound: DefDatabase<SoundDef>.GetNamedSilentFail("Explosion_Bomb"),
                ignoredThings: new List<Thing> { parent }, doVisualEffects: true);
            ChibakuVisuals.ImpactDust(cell, map, impactRadius);
            int count = sealedPawns.Count;
            Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_5D64DE7881EE", count),
                new TargetInfo(cell, map), MessageTypeDefOf.NeutralEvent, false);
        }

        private void PlaceRubble(Map map, IntVec3 cell)
        {
            float diameter = ChibakuVisuals.Diameter(collapseAge, radius);
            float impactRadius = Mathf.Max(2f, diameter * .5f + 2f);
            int chunks = Mathf.Clamp(Mathf.RoundToInt(diameter * 2f), 6, 44);
            ThingDef chunkDef = DefDatabase<ThingDef>.GetNamed("ChunkGranite");
            for (int i = 0; i < chunks; i++)
            {
                IntVec3 spot = cell + (Rand.InsideUnitCircle * impactRadius).ToVector3().ToIntVec3();
                if (!spot.InBounds(map) || !spot.Standable(map)) continue;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(chunkDef), spot, map, ThingPlaceMode.Near);
            }
        }

        // Destruction is the end of the container's lifetime. Ordinary despawning
        // and loading keep the sealed pawns inside this core.
        public override void PostDestroy(DestroyMode mode, Map previousMap)
        {
            base.PostDestroy(mode, previousMap);
            ReleaseBuildings(previousMap, parent.Position);
            ReleaseSealedPawns(previousMap, parent.Position);
        }

        private void ReleaseBuildings(Map map, IntVec3 center)
        {
            if (map == null) return;
            foreach (Thing building in storedBuildings.ToList())
            {
                if (building == null || building.Destroyed || building.Spawned)
                { storedBuildings.Remove(building); continue; }
                IntVec3 destination = GenRadial.RadialCellsAround(center, Mathf.Min(40f, GenRadial.MaxRadialPatternRadius - 1f), true)
                    .FirstOrDefault(c => GenAdj.OccupiedRect(c, building.Rotation, building.def.size).All(t =>
                        t.InBounds(map) && t.Standable(map) && t.GetFirstPawn(map) == null && t.GetEdifice(map) == null));
                if (destination == default(IntVec3)) continue;
                GenSpawn.Spawn(building, destination, map, building.Rotation, WipeMode.Vanish);
                storedBuildings.Remove(building);
            }
            // Do not discard an unplaced structure. Try the broad map area when the impact site is packed.
            foreach (Thing building in storedBuildings.ToList())
                foreach (IntVec3 cell in map.AllCells)
                    if (GenAdj.OccupiedRect(cell, building.Rotation, building.def.size).All(c =>
                        c.InBounds(map) && c.Standable(map) && c.GetFirstPawn(map) == null && c.GetEdifice(map) == null))
                    { GenSpawn.Spawn(building, cell, map, building.Rotation, WipeMode.Vanish); storedBuildings.Remove(building); break; }
        }

        private int ReleaseSealedPawns(Map map, IntVec3 cell)
        {
            return pawnRelease.Release(sealedPawns, pawn =>
            {
                if (pawn.Destroyed) return true;
                if (NinjutsuSystem.TailedBeasts.IsUnique(pawn))
                {
                    var registry = NinjutsuSystem.TailedBeasts.Registry;
                    if (registry == null) return false;
                    if (registry.Record(NinjutsuSystem.TailedBeasts.Number(pawn))?.chibakuHeld != true)
                        if (!registry.RetainInChibaku(pawn, parent)) return false;
                    return registry.ReleaseFromChibaku(pawn, parent, map, cell);
                }
                if (pawn.Spawned || pawn.Corpse?.Spawned == true) return true;
                if (map == null)
                {
                    RetainSealedPawn(pawn);
                    return Find.WorldPawns?.Contains(pawn) == true;
                }
                if (!CellFinder.TryFindRandomCellNear(cell, map, 12,
                    c => c.Standable(map) && c.GetFirstPawn(map) == null && c.GetEdifice(map) == null,
                    out IntVec3 destination)) return false;
                GenSpawn.Spawn(pawn, destination, map, Rot4.South, WipeMode.VanishOrMoveAside);
                bool accepted = pawn.Spawned || pawn.Corpse?.Spawned == true;
                if (pawn.Spawned) pawn.Notify_Teleported(false, false);
                return accepted;
            }, (pawn, ex) => Log.Warning("[SharinganCybernetics] Chibaku release retained for retry: " + ex.Message));
        }
        private void RetainSealedPawn(Pawn pawn)
        {
            if (pawn == null || pawn.Destroyed || pawn.Spawned) return;
            ChibakuCaptiveRelations.Remember(pawn,caster,true);
            if (NinjutsuSystem.TailedBeasts.IsUnique(pawn))
                NinjutsuSystem.TailedBeasts.Registry?.RetainInChibaku(pawn, parent);
            if (Find.WorldPawns != null && !Find.WorldPawns.Contains(pawn))
                Find.WorldPawns.PassToWorld(pawn, RimWorld.Planet.PawnDiscardDecideMode.KeepForever);
            Find.WorldPawns?.ForcefullyKeptPawns.Add(pawn);
        }
        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref caster, "chibakuCaster");
            Scribe_Values.Look(ref bornTick, "chibakuBornTick");
            Scribe_Values.Look(ref launchedTick, "chibakuLaunchedTick", 0);
            Scribe_Values.Look(ref flightTicks, "chibakuFlightTicks", 0);
            Scribe_Values.Look(ref flightOrigin, "chibakuFlightOrigin", Vector3.zero);
            Scribe_Values.Look(ref absorbed, "chibakuAbsorbed");
            Scribe_Values.Look(ref radius, "chibakuRadius", 16f);
            Scribe_Values.Look(ref collapsing, "chibakuCollapsing", false);
            Scribe_Values.Look(ref collapseTick, "chibakuCollapseTick", 0);
            Scribe_Values.Look(ref collapseAge, "chibakuCollapseAge", 0);
            Scribe_Collections.Look(ref debris, "chibakuFlyingDebris", LookMode.Deep);
            Scribe_Collections.Look(ref storedBuildings, "chibakuStoredBuildings", LookMode.Deep);
            storedBuildings ??= new List<Thing>();
            Scribe_Values.Look(ref impactStarted, "chibakuImpactStarted", false);
            Scribe_Values.Look(ref releaseTick, "chibakuReleaseTick", 0);
            Scribe_Values.Look(ref releasePrepared, "chibakuReleasePrepared", false);
            debris ??= new List<ChibakuDebris>();
            // WorldPawns owns the original pawn once. The core stores references,
            // avoiding a second deep copy that conflicts with unique beast IDs.
            Scribe_Collections.Look(ref sealedPawns, "chibakuCaptives", LookMode.Reference);
            if (Scribe.mode != LoadSaveMode.Saving)
                Scribe_Collections.Look(ref legacySealedPawns, "chibakuSealedPawns", LookMode.Deep);
            sealedPawns ??= new List<Pawn>();
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (legacySealedPawns != null)
                    foreach (Pawn pawn in legacySealedPawns)
                        if (pawn != null && !sealedPawns.Contains(pawn)) sealedPawns.Add(pawn);
                legacySealedPawns = null;
                foreach (Pawn pawn in sealedPawns) RetainSealedPawn(pawn);
            }
        }
    }

    public class CompProperties_RinneTensei : CompProperties_AbilityEffect
    { public CompProperties_RinneTensei() => compClass = typeof(CompAbilityEffect_RinneTensei); }
    public class CompAbilityEffect_RinneTensei : CompAbilityEffect
    {
        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            Pawn caster = parent.pawn;
            List<Corpse> corpses = GenRadial.RadialDistinctThingsAround(target.Cell, caster.Map, 15f, true)
                .OfType<Corpse>().Where(c => c.InnerPawn != null && c.InnerPawn.RaceProps.Humanlike).Take(20).ToList();
            if (corpses.Count == 0)
            {
                Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_050F7A9802E8"), caster, MessageTypeDefOf.RejectInput, false);
                return;
            }
            List<FloatMenuOption> options = new List<FloatMenuOption>();
            for (int i = 1; i <= corpses.Count; i++)
            {
                int count = i;
                float focus = 0.04f * count;
                options.Add(new FloatMenuOption(NinjutsuSystem.NinjaLocalization.T("NAR_16F375C6B3F2", count, OcularPowerUtility.CostFor(caster, focus) * 100f, focus * 100f), () =>
                {
                    if (!RinneganUtility.TryPay(caster, focus)) return;
                    int revived = 0;
                    foreach (Corpse corpse in corpses.Take(count).ToList())
                        if (corpse?.InnerPawn != null && ResurrectionUtility.TryResurrectWithSideEffects(corpse.InnerPawn)) revived++;
                    Messages.Message(NinjutsuSystem.NinjaLocalization.T("NAR_B61EBF098CA3", revived), caster, MessageTypeDefOf.PositiveEvent, false);
                    if (count >= 20 && !caster.Dead)
                        caster.Kill(new DamageInfo(DamageDefOf.ExecutionCut, 99999f, 999f, -1f, caster));
                }));
            }
            Find.WindowStack.Add(new FloatMenu(options));
            base.Apply(target, dest);
        }
    }
}
