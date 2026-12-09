using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Fire follows the approved Phoenix/Great Fire Annihilation effects; wind
    // uses native air puffs, with narrow jets for Vacuum Bullets. Damage is independent
    // of flecks, and swept collision cannot skip pawns between visual frames.
    public static class FireWindArts
    {
        public const float GreatFireDestructionBaseRadius = 5f;
        public static void Cast(Pawn caster, string ability, LocalTargetInfo target)
        {
            if (caster?.Spawned != true || caster.Dead) return;
            MapComponent_FireWindArts effects = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FireWindArts>(caster.Map));
            switch (ability)
            {
                case "NS_FireAnnihilationStrike": Enchant(caster, "NS_FireStrikeEnchant", 1800); break;
                case "NS_WindHandBlade": Enchant(caster, "NS_WindBladeEnchant", 1800); break;
                case "NS_FireDragonClaw": Enchant(caster, "NS_FireDragonClawEnchant", 1800); break;
                case "NS_FlameBullet":
                    effects.Launch(caster, ability, target.Cell, target.Thing, 0, 0); break;
                case "NS_FireDragonFlame":
                    effects.Launch(caster, ability, target.Cell, target.Thing, 0, 0); break;
                case "NS_GreatFireDestruction":
                    effects.Launch(caster, ability, target.Cell, target.Thing, 0, 0); break;
                case "NS_WindBlades":
                    for (int i = 0; i < 6; i++) effects.Launch(caster, ability, target.Cell, target.Thing, i * 4, i); break;
                case "NS_GreatVacuumBullet":
                    effects.Launch(caster, ability, target.Cell, target.Thing, 0, 0); break;
                case "NS_VacuumBullets":
                    for (int i = 0; i < 6; i++) effects.Launch(caster, ability, target.Cell, target.Thing, i * 8, i); break;
            }
        }

        public static float VacuumRadius(float travelled) => .5f;

        private static void Enchant(Pawn pawn, string defName, int duration)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(defName);
            if (def == null) return;
            Hediff_FireWindEnchant buff = pawn.health.hediffSet.GetFirstHediffOfDef(def) as Hediff_FireWindEnchant;
            if (buff == null)
            {
                buff = HediffMaker.MakeHediff(def, pawn) as Hediff_FireWindEnchant;
                if (buff == null) return;
                pawn.health.AddHediff(buff);
            }
            buff.expiresAt = Find.TickManager.TicksGame + duration;
            if (defName == "NS_FireStrikeEnchant") TryFireStrike(pawn, null);
        }

        internal static bool ValidTarget(Thing thing, Pawn caster, Thing aimed = null, bool allPawns = false)
        {
            if (thing == null || thing == caster || thing.Destroyed || !thing.Spawned) return false;
            if (thing is Pawn pawn && pawn.Dead) return false;
            if (!(thing is Pawn) && !thing.def.useHitPoints) return false;
            if (allPawns && thing is Pawn) return true;
            return thing == aimed || thing.HostileTo(caster);
        }

        internal static bool FireAffects(Thing thing, Pawn caster)
        {
            if (thing == null || thing == caster || thing.Destroyed || !thing.Spawned) return false;
            if (thing is Pawn pawn) return !pawn.Dead;
            // Trees, crops, neutral walls and dropped flammable objects have no
            // hostile faction. Fire physically burns them regardless of faction.
            return thing.def.useHitPoints && !(thing is Fire) && !(thing is NinjutsuGroundFire);
        }

        internal static void TryFireStrike(Pawn pawn, Thing meleeTarget)
        {
            if (pawn?.Spawned != true || pawn.Dead || pawn.Downed || FiveElementUtility.Restrained(pawn)
                || pawn.stances?.stunner?.Stunned == true) return;
            Hediff_FireWindEnchant buff = pawn.health.hediffSet.hediffs.OfType<Hediff_FireWindEnchant>()
                .FirstOrDefault(h => h.def.defName == "NS_FireStrikeEnchant" && !h.ShouldRemove);
            int now = Find.TickManager.TicksGame;
            if (buff == null || now < buff.nextAttackTick) return;
            Thing target = meleeTarget;
            if (!ValidTarget(target, pawn, meleeTarget) || target.Position.DistanceTo(pawn.Position) > NinjutsuGrowth.EffectRadius(pawn,"NS_FireAnnihilationStrike",3.1f))
                target = pawn.Map.mapPawns.AllPawnsSpawned.Where(p => ValidTarget(p, pawn)
                    && p.Position.DistanceTo(pawn.Position) <= NinjutsuGrowth.EffectRadius(pawn,"NS_FireAnnihilationStrike",3.1f)
                    && GenSight.LineOfSight(pawn.Position, p.Position, pawn.Map))
                    .OrderBy(p => p.Position.DistanceTo(pawn.Position)).FirstOrDefault();
            if (target == null || !GenSight.LineOfSight(pawn.Position, target.Position, pawn.Map)) return;
            buff.nextAttackTick = now + 60;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FireWindArts>(pawn.Map))
                .Launch(pawn, "NS_FireAnnihilationStrike", target.Position, target, 0, now);
        }

        internal static void WindMelee(Pawn pawn, Thing target)
        {
            if (pawn?.Spawned != true || !ValidTarget(target, pawn, target)) return;
            Hediff_FireWindEnchant buff = pawn.health.hediffSet.hediffs.OfType<Hediff_FireWindEnchant>()
                .FirstOrDefault(h => h.def.defName == "NS_WindBladeEnchant" && !h.ShouldRemove);
            int now = Find.TickManager.TicksGame;
            if (buff == null || now < buff.nextAttackTick) return;
            buff.nextAttackTick = now + 45;
            bool connected = FiveElementUtility.Hit(target, pawn, "NS_WindHandBlade", ChakraNature.Wind,
                DamageDefOf.Cut, 38f, .5f, now);
            if (connected && target is Pawn victim && !victim.Dead)
                FiveElementUtility.Bleed(victim, 2f, 900, pawn);
            Vector3 direction = (target.DrawPos - pawn.DrawPos).normalized;
            float radius=NinjutsuGrowth.EffectRadius(pawn,"NS_WindHandBlade",1.85f);
            if(!Visuals215.WindBridge.Enabled||!(NinjaMapComponents225.Get<Visuals215.WindFlowMap>(pawn.Map)?.Gust(pawn,target.DrawPos,direction,radius)??false))
                NinjaMapComponents225.Get<MapComponent_FireWindArts>(pawn.Map).WindPressure(target.DrawPos,direction,radius,20);
        }

        internal static void FireClawMelee(Pawn pawn)
        {
            if (pawn?.Spawned != true || pawn.Dead) return;
            Hediff_FireWindEnchant buff = pawn.health.hediffSet.hediffs.OfType<Hediff_FireWindEnchant>()
                .FirstOrDefault(h => h.def.defName == "NS_FireDragonClawEnchant" && !h.ShouldRemove);
            if (buff == null) return;
            pawn.health.RemoveHediff(buff);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FireWindArts>(pawn.Map))
                .Ring(pawn, "NS_FireDragonClaw", ChakraNature.Fire, 3f, 32f, .1f, true);
        }

        internal static void DispelSmallBuffs(Pawn target)
        {
            if (target?.health == null) return;
            // Major ocular avatars and Eight Gates are intentionally not small barriers.
            foreach (Hediff hediff in target.health.hediffSet.hediffs.ToList())
            {
                string id = hediff.def.defName;
                if (id == "NS_FireStrikeEnchant" || id == "NS_FireDragonClawEnchant" || id == "NS_LightningChakraModeActive"
                    || id == "SC_ShriRaGuardActive" || id == "NS_FireArmor" || id == "NS_FireCloak"
                    || id == "NS_WindBarrier" || id == "NS_ElementalBarrier")
                    target.health.RemoveHediff(hediff);
            }
            foreach (CompShield shield in target.apparel?.WornApparel
                .Select(a => a.TryGetComp<CompShield>()).Where(s => s != null)
                ?? Enumerable.Empty<CompShield>())
                if (shield.ShieldState == ShieldState.Active) AccessTools.Method(typeof(CompShield), "Break")?.Invoke(shield, null);
            target.Drawer?.renderer?.SetAllGraphicsDirty();
        }

        internal static void NativeFleck(string defName, Vector3 pos, Map map, Vector3 size, float angle = 0f)
        {
            if (defName == "NS_FiveElementFireTrail" || defName == "BlastFlame")
            {
                SharedFireVisuals.Emit(defName == "BlastFlame" ? "NS_SharedFireFlame" : defName,
                    pos, map, size, defName != "BlastFlame", angle);
                return;
            }
            FleckDef def = DefDatabase<FleckDef>.GetNamedSilentFail(defName);
            if (def == null || map == null || !pos.ToIntVec3().InBounds(map)) return;
            FleckCreationData data = FleckMaker.GetDataStatic(pos, map, def, 1f);
            data.exactScale = size;
            data.rotation = angle;
            map.flecks.CreateFleck(data);
        }

        internal static void FireFront(Vector3 position, Map map, float scale)
        {
            // FireGlow is Phoenix Fire's familiar soft orange flame core. This
            // short-lived version stays with the head instead of lagging behind.
            NativeFleck("NS_FiveElementFireTrail", position, map, Vector3.one * scale);
            NativeFleck("BlastFlame", position + Rand.InsideUnitCircleVec3 * .15f, map, Vector3.one * scale * .65f);
        }

        internal static void WindFront(Vector3 position, Vector3 direction, Map map, float scale, int halfWidth)
        {
            Vector3 side = new Vector3(-direction.z, 0f, direction.x);
            for (int offset = -halfWidth; offset <= halfWidth; offset++)
            {
                Vector3 pos = position + side * offset * .38f;
                WindFlowVisual.Fleck("NS_WindFlowAir", pos, direction, map, scale);
                if (offset % 2 == 0) WindFlowVisual.Fleck("NS_WindFlowDust", pos, direction, map, scale * .45f);
                if (offset == 0) WindFlowVisual.Fleck("NS_WindFlowDust", pos - direction * .35f, direction, map, scale * .3f);
            }
        }

        internal static void BreakthroughFront(Vector3 front, Vector3 direction, Map map, float radius)
        {
            WindFlowVisual.Emit(front, direction, map, radius);
        }
    }

    public class Hediff_FireWindEnchant : HediffWithComps
    {
        public int expiresAt;
        public int nextAttackTick;
        public override bool ShouldRemove => expiresAt > 0 && Find.TickManager.TicksGame >= expiresAt;
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref expiresAt, "expiresAt");
            Scribe_Values.Look(ref nextAttackTick, "nextAttackTick");
        }
    }

    [HarmonyPatch(typeof(Verb_MeleeAttack), "TryCastShot")]
    internal static class FiveElementFireWindMeleePatch
    {
        private static void Postfix(Verb_MeleeAttack __instance, bool __result)
        {
            if (!__result || __instance.CasterPawn == null) return;
            Pawn caster = __instance.CasterPawn;
            Thing target = __instance.CurrentTarget.Thing;
            FireWindArts.TryFireStrike(caster, target);
            FireWindArts.WindMelee(caster, target);
            FireWindArts.FireClawMelee(caster);
        }
    }

    public class MapComponent_FireWindArts : MapComponent
    {
        // Non-null only inside the manually invoked disposable-save diagnostic.
        internal static HashSet<Pawn> DiagnosticOnlyPawns;
        private List<FireWindMissile> missiles = new List<FireWindMissile>();
        internal void RepelMissiles(ElementalRepulsion pulse)
        {
            foreach (var shot in missiles)
            {
                if (!shot.started || shot.repelledBy == pulse.Wave ||
                    !pulse.PushAt(shot.position, shot.direction, out var direction, .75f)) continue;
                IntVec3 target = ElementalRepulsion.Landing(map, shot.position, direction, pulse.Distance);
                if (!target.IsValid) continue;
                shot.repelledBy = pulse.Wave;
                shot.origin = shot.position;
                shot.target = target;
                shot.aimed = null;
                Vector3 trajectory = (target.ToVector3Shifted() - shot.origin).Yto0();
                shot.length = trajectory.magnitude;
                shot.direction = trajectory.normalized;
                shot.travelled = 0f;
                shot.lastCell = shot.position.ToIntVec3();
            }
        }
        private List<FireWindField> fields = new List<FireWindField>();
        private List<FireWindVisualPulse> visualPulses = new List<FireWindVisualPulse>();
        private List<WindPressurePulse> windPressurePulses = new List<WindPressurePulse>();
        private bool legacyFireMigrationChecked;
        public MapComponent_FireWindArts(Map map) : base(map) { }
        public bool InFlight(Pawn pawn) => missiles.Any(m => m.caster == pawn);
        public bool AreaActive(Pawn pawn) => missiles.Any(m => m.caster == pawn && ShadowCloneAreaCoordinator.IsArea(m.ability)) ||
            fields.Any(f => f.caster == pawn && ShadowCloneAreaCoordinator.IsArea(f.ability) && f.expiresAt > Find.TickManager.TicksGame);

        public void Launch(Pawn caster, string ability, IntVec3 target, Thing aimed, int delay, int volley)
        {
            if (caster?.Spawned != true || caster.Map != map || !target.InBounds(map)) return;
            if (ability == "NS_VacuumBullets")
            {
                List<IntVec3> scatter = GenRadial.RadialCellsAround(target, 2f, true)
                    .Where(c => c.InBounds(map) && NinjutsuRangeUtility.Contains(caster, ability, new LocalTargetInfo(c)))
                    .ToList();
                if (scatter.Count > 0) target = scatter.RandomElement();
                aimed = null; // Each shot keeps its own chosen landing cell.
            }
            missiles.Add(new FireWindMissile { caster = caster, ability = ability, target = target,
                snapshot=BeastNinjutsuBoost.Capture(caster,ability),
                aimed = aimed, origin = caster.DrawPos, delay = delay,
                volley = volley ^ caster.thingIDNumber ^ Find.TickManager.TicksGame });
        }

        public void Ring(Pawn caster, string ability, ChakraNature nature, float radius, float damage, float ap, bool fire)
        {
            radius = NinjutsuGrowth.EffectRadius(caster,ability,radius);
            visualPulses.Add(new FireWindVisualPulse { center = caster.Position, radius = radius,
                startTick = Find.TickManager.TicksGame, fire = fire, direction = caster.Rotation.FacingCell.ToVector3() });
            HashSet<Thing> hit = new HashSet<Thing>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(caster.Position, radius, true))
            {
                if (!cell.InBounds(map) || !GenSight.LineOfSight(caster.Position, cell, map)) continue;
                if (!fire && !ElementalPressure.Wind(caster, cell, map)) continue;
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (!(fire ? FireWindArts.FireAffects(thing, caster) : FireWindArts.ValidTarget(thing, caster)) || !hit.Add(thing)) continue;
                    bool connected = FiveElementUtility.Hit(thing, caster, ability, nature,
                        fire ? DamageDefOf.Flame : DamageDefOf.Cut, damage, ap, Find.TickManager.TicksGame);
                    if (!connected || !(thing is Pawn victim) || victim.Dead) continue;
                    if (fire) FiveElementUtility.Burn(victim, caster, 3f, 900);
                    else { FiveElementUtility.Bleed(victim, 2.5f, 900, caster); FireWindArts.DispelSmallBuffs(victim); }
                }
                if (fire) NinjutsuGroundFire.TryIgniteNative(cell, map, caster, .45f);
            }
        }

        public void WindPressure(Vector3 front, Vector3 direction, float radius, int duration)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < .001f) direction = Vector3.right;
            else direction.Normalize();
            windPressurePulses.Add(new WindPressurePulse { front = front, direction = direction,
                radius = radius, duration = duration, startTick = Find.TickManager.TicksGame });
        }

        public override void MapComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (!legacyFireMigrationChecked || fields.Count > 0)
            {
                MigrateLegacyFireFields();
                legacyFireMigrationChecked = true;
            }
            if (now % 15 == 0)
                foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.ToList())
                    if ((DiagnosticOnlyPawns == null || DiagnosticOnlyPawns.Contains(pawn)) &&
                        (pawn.Drafted || pawn.CurJob?.def == JobDefOf.AttackMelee || pawn.MentalState?.def?.IsAggro == true))
                        FireWindArts.TryFireStrike(pawn, null);
            for (int i = missiles.Count - 1; i >= 0; i--)
                if (!TickMissile(missiles[i])) missiles.RemoveAt(i);
            for (int i = visualPulses.Count - 1; i >= 0; i--)
                if (!TickVisualPulse(visualPulses[i])) visualPulses.RemoveAt(i);
            for (int i = windPressurePulses.Count - 1; i >= 0; i--)
            {
                if (now - windPressurePulses[i].startTick >= windPressurePulses[i].duration)
                    windPressurePulses.RemoveAt(i);
                else if (now % 3 == 0)
                {
                    WindPressurePulse pulse = windPressurePulses[i];
                    int age = now - pulse.startTick;
                    WindFlowVisual.Emit(pulse.front + pulse.direction * age * .85f,
                        pulse.direction, map, pulse.radius * (1f + age * .008f),
                        Mathf.Clamp01(1f - age / (float)pulse.duration));
                }
            }
        }

        private bool TickMissile(FireWindMissile shot)
        {
            bool alive=TickMissileAudioCore(shot);
            var audio=(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuStageAudio>(map));
            if(shot.started && alive)audio.EffectFlight(shot,shot.caster,shot.ability,shot.position.ToIntVec3());
            if(!alive)audio.EndEffect(shot,shot.caster,shot.ability,shot.position.ToIntVec3());
            return alive;
        }
        private bool TickMissileAudioCore(FireWindMissile shot)
        {
            using var boostScope=BeastNinjutsuBoost.Enter(shot.caster,shot.ability,shot.snapshot);
            if (shot.caster == null || shot.caster.Destroyed) return false;
            if (shot.delay-- > 0) return true;
            if (!shot.started)
            {
                shot.started = true;
                if (shot.caster.Spawned && shot.caster.Map == map) shot.origin = shot.caster.DrawPos;
                if (shot.aimed?.Spawned == true && shot.aimed.Map == map) shot.target = shot.aimed.Position;
                if (shot.ability == "NS_WindBlades") SelectArmoredTarget(shot);
                shot.direction = shot.target.ToVector3Shifted() - shot.origin;
                shot.direction.y = 0f;
                shot.length = shot.direction.magnitude;
                if (shot.length < .1f) shot.direction = Vector3.forward;
                else shot.direction /= shot.length;
                if (shot.ability == "NS_FireDragonFlame") shot.length = Mathf.Max(shot.length, NinjutsuGrowth.EffectRadius(shot.caster,shot.ability,60f));
                else if (shot.ability == "NS_FlameBullet") shot.length += 6f;
                else if (!shot.IsFire && shot.ability != "NS_VacuumBullets" && shot.ability != "NS_GreatVacuumBullet") shot.length = Mathf.Max(shot.length, NinjutsuRangeUtility.Current(shot.caster, shot.ability));
                shot.position = shot.origin;
                if (shot.ability == "NS_GreatFireDestruction")
                    FireWindArts.FireFront(shot.origin + shot.direction * .65f, map, 2.5f);
            }
            if (shot.ability == "NS_VacuumBullets") return TickVacuumMissile(shot);
            if (shot.ability == "NS_GreatVacuumBullet") return TickGreatVacuum(shot);
            float speed = shot.ability == "NS_GreatFireDestruction" ? .8f : shot.ability == "NS_FireDragonFlame" ? 1.2f : 1.4f;
            float before = shot.travelled;
            shot.travelled = Mathf.Min(shot.length, shot.travelled + speed);
            for (float travel = before + .25f; travel <= shot.travelled + .2f; travel += .25f)
            {
                IntVec3 cell = (shot.origin + shot.direction * Mathf.Min(travel, shot.travelled)).ToIntVec3();
                if (!cell.InBounds(map)) return false;
                if (shot.lastCell == cell) continue;
                shot.lastCell = cell;
                if (!VisitCell(shot, cell)) return false;
            }
            shot.position = shot.origin + shot.direction * shot.travelled;
            if (!shot.IsFire || Find.TickManager.TicksGame % 2 == 0) EmitMissileVisual(shot);
            if (shot.travelled < shot.length) return true;
            Impact(shot, shot.position.ToIntVec3());
            return false;
        }

        private bool TickVacuumMissile(FireWindMissile shot)
        {
            float after = Mathf.Min(shot.length, shot.travelled + 2f);
            Vector3 side = new Vector3(-shot.direction.z, 0f, shot.direction.x);
            // Sweep at sub-cell intervals, including both edges of the one-cell jet.
            while (shot.travelled < after)
            {
                shot.travelled = Mathf.Min(after, shot.travelled + .2f);
                shot.position = shot.origin + shot.direction * shot.travelled;
                if (!shot.position.ToIntVec3().InBounds(map)) return false;
                bool blocked = false;
                HashSet<IntVec3> cells = new HashSet<IntVec3>();
                for (int lane = -1; lane <= 1; lane++)
                    cells.Add((shot.position + side * lane * .45f * Mathf.Clamp(MasteryUtility.RangeFactor(shot.caster,shot.ability),.8f,3f)).ToIntVec3());
                foreach (IntVec3 cell in cells)
                {
                    if (!cell.InBounds(map) || cell == shot.origin.ToIntVec3()) continue;
                    if (!ElementalPressure.Wind(shot.caster, cell, map)) continue;
                    foreach (Thing thing in cell.GetThingList(map).ToList())
                    {
                        if (thing == shot.caster || thing.Destroyed || !thing.Spawned) continue;
                        Pawn pawn = thing as Pawn;
                        bool rock = thing.def.category == ThingCategory.Item &&
                            (thing.def.defName.StartsWith("Chunk", StringComparison.Ordinal) ||
                             thing.def.thingCategories?.Any(c => c.defName == "StoneChunks") == true);
                        if (!(thing is Plant) && !(thing is Building) && pawn == null && !rock) continue;
                        if (pawn != null && (pawn.Dead || ShadowCloneNinjutsuSafety.Protects(shot.caster, pawn))) continue;
                        if (ShadowCloneNinjutsuSafety.Protects(shot.caster, thing)) continue;
                        if (!shot.hit.Contains(thing.thingIDNumber) && (pawn != null || thing.def.useHitPoints))
                        {
                            shot.hit.Add(thing.thingIDNumber);
                            float damage = pawn != null ? 28f : thing is Plant || rock ? 120f : 90f;
                            if (FiveElementUtility.Hit(thing, shot.caster, shot.ability, ChakraNature.Wind,
                                DamageDefOf.Cut, damage, .6f, shot.volley, false) && pawn != null && !pawn.Dead)
                                FiveElementUtility.Bleed(pawn, .5f, 600, shot.caster);
                        }
                        if (thing is Building && !thing.Destroyed &&
                            (thing.def.passability == Traversability.Impassable || thing.def.fillPercent >= .9f)) blocked = true;
                    }
                }
                if (blocked) { Impact(shot, shot.position.ToIntVec3()); return false; }
            }
            WindFlowVisual.AirCannon(shot.position, shot.direction, map, Mathf.Clamp(MasteryUtility.RangeFactor(shot.caster,shot.ability),.8f,3f));
            if (shot.travelled < shot.length) return true;
            Impact(shot, shot.position.ToIntVec3());
            return false;
        }

        private float GreatVacuumRadius(FireWindMissile shot) =>
            Mathf.Clamp(NinjutsuGrowth.EffectRadius(shot.caster,shot.ability,2.5f), .75f, 16f);

        private bool TickGreatVacuum(FireWindMissile shot)
        {
            float radius = GreatVacuumRadius(shot);
            float after = Mathf.Min(shot.length, shot.travelled + .9f);
            while (shot.travelled < after)
            {
                shot.travelled = Mathf.Min(after, shot.travelled + .3f);
                shot.position = shot.origin + shot.direction * shot.travelled;
                IntVec3 head = shot.position.ToIntVec3();
                if (!head.InBounds(map)) return false;
                Building wall = head.GetEdifice(map);
                if (head != shot.origin.ToIntVec3() && wall != null &&
                    (wall.def.passability == Traversability.Impassable || wall.def.fillPercent >= .9f))
                {
                    FiveElementUtility.Hit(wall,shot.caster,shot.ability,ChakraNature.Wind,DamageDefOf.Blunt,150f,.4f,shot.volley,false);
                    if(NinjutsuWalls204.Blocks(wall)) { GreatVacuumBurst(shot); return false; }
                }
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(head, radius, true))
                {
                    if (!cell.InBounds(map) || !GenSight.LineOfSight(head, cell, map) ||
                        !ElementalPressure.Wind(shot.caster, cell, map)) continue;
                    foreach (Thing thing in cell.GetThingList(map).ToList())
                    {
                        if (thing == shot.caster || thing.Destroyed || !thing.Spawned ||
                            ShadowCloneNinjutsuSafety.Protects(shot.caster, thing)) continue;
                        if (thing is Pawn pawn)
                        {
                            if (!pawn.Dead && !FiveElementUtility.Restrained(pawn)) shot.RememberCarried(pawn);
                        }
                        else if (thing is Corpse || thing.def.category == ThingCategory.Item) shot.RememberCarried(thing);
                    }
                }
                CarryGreatVacuum(shot, radius);
            }
            WindFlowVisual.PressureBall(shot.position, shot.direction, map, radius);
            if (shot.travelled < shot.length) return true;
            GreatVacuumBurst(shot);
            return false;
        }

        private void CarryGreatVacuum(FireWindMissile shot, float radius)
        {
            Vector3 side = new Vector3(-shot.direction.z, 0f, shot.direction.x);
            foreach (Thing thing in shot.CarriedThings(map).ToList())
            {
                if (thing?.Spawned != true || thing.Map != map || thing.Destroyed ||
                    ShadowCloneNinjutsuSafety.Protects(shot.caster, thing)) continue;
                Pawn pawn = thing as Pawn;
                if (pawn != null && (pawn.Dead || FiveElementUtility.Restrained(pawn))) continue;
                Vector3 current = thing.Position.ToVector3Shifted();
                float lateral = Mathf.Clamp(Vector3.Dot(current - shot.origin, side), -radius * .65f, radius * .65f);
                float currentForward = Vector3.Dot(current - shot.origin, shot.direction);
                // Catch the leading edge without pulling targets backwards into the ball.
                Vector3 goal = shot.origin + shot.direction * Mathf.Max(currentForward, shot.travelled) + side * lateral;
                Vector3 delta = goal - current; delta.y = 0f;
                float distance = Mathf.Min(1.2f, delta.magnitude);
                if (distance <= .01f) continue;
                delta.Normalize();
                IntVec3 destination = thing.Position;
                for (float step = .2f; step <= distance + .19f; step += .2f)
                {
                    IntVec3 next = (current + delta * Mathf.Min(step, distance)).ToIntVec3();
                    if (next == destination) continue;
                    if (!next.InBounds(map) || !next.Walkable(map)) break;
                    destination = next;
                }
                if (destination == thing.Position) continue;
                if (pawn != null)
                    NinjaKnockbackMovement.Move(pawn, destination);
                else
                    thing.Position = destination;
            }
        }

        private void GreatVacuumBurst(FireWindMissile shot)
        {
            IntVec3 center = shot.position.ToIntVec3();
            if (!center.InBounds(map)) return;
            float radius = NinjutsuGrowth.EffectRadius(shot.caster,shot.ability,6f);
            HashSet<Thing> hit = new HashSet<Thing>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map) || !GenSight.LineOfSight(center, cell, map) ||
                    !ElementalPressure.Wind(shot.caster, cell, map)) continue;
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (thing == shot.caster || thing.Destroyed || !thing.Spawned || !hit.Add(thing) ||
                        ShadowCloneNinjutsuSafety.Protects(shot.caster, thing) ||
                        (!(thing is Pawn) && !thing.def.useHitPoints)) continue;
                    float damage = thing is Pawn ? 80f : 150f;
                    if (FiveElementUtility.Hit(thing, shot.caster, shot.ability, ChakraNature.Wind,
                        DamageDefOf.Blunt, damage, .4f, shot.volley, false) && thing is Pawn pawn && !pawn.Dead)
                    {
                        FiveElementUtility.Push(pawn, center, 3, shot.caster);
                        FireWindArts.DispelSmallBuffs(pawn);
                    }
                }
                WindFlowVisual.Fleck("NS_WindFlowDust", cell.ToVector3Shifted(), shot.direction, map, 1.3f);
            }
            visualPulses.Add(new FireWindVisualPulse { center = center, radius = radius,
                startTick = Find.TickManager.TicksGame, fire = false, direction = shot.direction });
            FireWindArts.NativeFleck("ExplosionFlash", shot.position, map, Vector3.one * 2.2f);
            WindFlowVisual.PressureBall(shot.position, shot.direction, map, radius * .65f);
        }

        private void SelectArmoredTarget(FireWindMissile shot)
        {
            Pawn candidate = map.mapPawns.AllPawnsSpawned.Where(p => FireWindArts.ValidTarget(p, shot.caster, shot.aimed)
                && p.Position.DistanceTo(shot.target) <= 5f
                && GenSight.LineOfSight(shot.origin.ToIntVec3(), p.Position, map))
                .OrderByDescending(p => p.GetStatValue(StatDefOf.ArmorRating_Sharp))
                .ThenBy(p => p.Position.DistanceTo(shot.target)).FirstOrDefault();
            if (candidate != null) { shot.aimed = candidate; shot.target = candidate.Position; }
        }

        private bool VisitCell(FireWindMissile shot, IntVec3 center)
        {
            // A spell starts in its owner's occupied cell, not in an opposing
            // field ahead of the muzzle. Test every subsequent path cell normally.
            if (center == shot.origin.ToIntVec3()) return true;
            if (shot.IsFire && !ElementalPressure.Touch(shot.caster, ChakraNature.Fire, center, map, 10))
            {
                // Suppression must have visible feedback instead of vanishing
                // before the moving fire effect is ever drawn.
                FleckMaker.ThrowSmoke(center.ToVector3Shifted(), map, 1.8f);
                return false;
            }
            if (!shot.IsFire && !ElementalPressure.Wind(shot.caster, center, map)) return false;
            bool dragon = shot.ability == "NS_FireDragonFlame";
            bool bomb = shot.ability == "NS_GreatFireDestruction";
            if (dragon)
            {
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, NinjutsuGrowth.EffectRadius(shot.caster,shot.ability,1.2f), true))
                {
                    if (!cell.InBounds(map)) continue;
                    if (AddPathFire(shot, cell)) Scorch(cell);
                    foreach (Thing thing in cell.GetThingList(map).ToList()) TryDamageMissile(shot, thing);
                }
                return true;
            }
            // The ground-target fire sea travels through a visual arc; its impact
            // is at the designated cell, rather than stopping on a bystander.
            if (bomb) return true;
            Building edifice = center.GetEdifice(map);
            if (edifice != null && edifice.def.fillPercent >= .9f && center != shot.origin.ToIntVec3())
            {
                TryDamageMissile(shot, edifice);
                Impact(shot, center);
                return false;
            }
            foreach (Pawn pawn in GenRadial.RadialCellsAround(center, .7f, true).Where(c => c.InBounds(map))
                .SelectMany(c => c.GetThingList(map).OfType<Pawn>()).Distinct().ToList())
            {
                if (!TryDamageMissile(shot, pawn)) continue;
                shot.unitsHit++;
                if (shot.ability == "NS_FlameBullet" && shot.unitsHit < 2) continue;
                Impact(shot, center);
                return false;
            }
            return true;
        }

        private bool TryDamageMissile(FireWindMissile shot, Thing thing)
        {
            if (!(shot.ability == "NS_FireDragonFlame" ? FireWindArts.FireAffects(thing, shot.caster)
                    : FireWindArts.ValidTarget(thing, shot.caster, shot.aimed))
                || shot.hit.Contains(thing.thingIDNumber)) return false;
            shot.hit.Add(thing.thingIDNumber);
            float damage = shot.ability == "NS_FireAnnihilationStrike" ? 12f
                : shot.ability == "NS_FlameBullet" ? 55f : shot.ability == "NS_FireDragonFlame" ? 36f
                : shot.ability == "NS_WindBlades" ? 22f : 8f;
            float penetration = shot.IsFire ? .2f : shot.ability == "NS_WindBlades" ? .75f : .3f;
            bool connected = FiveElementUtility.Hit(thing, shot.caster, shot.ability,
                shot.IsFire ? ChakraNature.Fire : ChakraNature.Wind,
                shot.IsFire ? DamageDefOf.Flame : DamageDefOf.Cut, damage, penetration, shot.volley);
            if (connected && thing is Pawn victim && !victim.Dead)
            {
                if (shot.IsFire) FiveElementUtility.Burn(victim, shot.caster,
                    shot.ability == "NS_FireAnnihilationStrike" ? 2f : 3f, 900);
                else FiveElementUtility.Bleed(victim, shot.ability == "NS_WindBlades" ? 1.2f : .35f, 600, shot.caster);
            }
            return true;
        }

        private void Impact(FireWindMissile shot, IntVec3 center)
        {
            NinjutsuStageAudio.Impact(shot.caster,shot.ability,center,map);
            if (!center.InBounds(map)) return;
            if (shot.ability == "NS_VacuumBullets")
            {
                WindFlowVisual.AirCannon(shot.position, shot.direction, map, Mathf.Clamp(MasteryUtility.RangeFactor(shot.caster,shot.ability),.8f,3f));
                WindFlowVisual.Fleck("NS_WindFlowDust", center.ToVector3Shifted(), shot.direction, map, 1.2f, .65f);
                return;
            }
            if (shot.ability == "NS_FlameBullet")
                AddField(shot, center, NinjutsuGrowth.EffectRadius(shot.caster,shot.ability,4f), 900, 8f, 12f);
            else if (shot.ability == "NS_GreatFireDestruction")
                AddField(shot, center, NinjutsuGrowth.EffectRadius(shot.caster,shot.ability,FireWindArts.GreatFireDestructionBaseRadius), 3600, 12f, 55f);
            else if (shot.IsFire)
            {
                SharedFireVisuals.Glow(center.ToVector3Shifted(), map, 1.7f);
                FireWindArts.NativeFleck("BlastFlame", center.ToVector3Shifted(), map, Vector3.one * 1.8f);
                NinjutsuGroundFire.TryIgniteNative(center, map, shot.caster, .65f);
            }
            else WindPressure(center.ToVector3Shifted(), shot.direction,
                (shot.ability == "NS_WindBlades" ? 2.3f : FireWindArts.VacuumRadius(shot.travelled)) * MasteryUtility.RangeFactor(shot.caster, shot.ability), 24);
        }

        private void AddField(FireWindMissile shot, IntVec3 center, float radius, int ticks, float damage, float burst)
        {
            // Initial blast and its approved large flame animation stay intact.
            // Afterwards only vanilla Fire applies ground damage or spreads.
            // No hidden field ticker repeatedly reignites extinguished cells.
            float effectiveRadius = radius * RainRadius;
            HashSet<Thing> hit = new HashSet<Thing>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map) || cell.DistanceTo(center) > effectiveRadius) continue;
                NinjutsuGroundFire.TryIgniteNative(cell, map, shot.caster, .9f * RainDamage);
                Scorch(cell);
                SharedFireVisuals.Impact(cell.ToVector3Shifted(), map, 1.05f,
                    shot.ability == "NS_GreatFireDestruction" ? 120 : 90);
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (!FireWindArts.FireAffects(thing, shot.caster) || !hit.Add(thing)) continue;
                    if (FiveElementUtility.Hit(thing, shot.caster, shot.ability, ChakraNature.Fire, DamageDefOf.Flame,
                        burst * RainDamage, .2f, shot.volley) && thing is Pawn victim && !victim.Dead)
                        FiveElementUtility.Burn(victim, shot.caster, 3f, 900);
                }
            }
        }

        private bool AddPathFire(FireWindMissile shot, IntVec3 cell)
        {
            if (shot.firePathCells.Contains(cell)) return false;
            shot.firePathCells.Add(cell);
            NinjutsuGroundFire.TryIgniteNative(cell, map, shot.caster, .75f * RainDamage);
            return true;
        }

        private float RainRadius => Mathf.Lerp(1f, .6f, Mathf.Clamp01(map.weatherManager.RainRate));
        private float RainDamage => Mathf.Lerp(1f, .4f, Mathf.Clamp01(map.weatherManager.RainRate));

        internal void MigrateLegacyFireFields()
        {
            if (fields.Count == 0 && !map.listerThings.AllThings.OfType<FireWindGroundFlame>().Any()) return;
            int now = Find.TickManager.TicksGame;
            // Old field records remain readable, but are consumed once. Expired,
            // water-suppressed and rain-excluded cells must not be resurrected.
            foreach (FireWindField field in fields)
            {
                if (now >= field.expiresAt) continue;
                foreach (IntVec3 cell in field.cells)
                {
                    if (!cell.InBounds(map) || field.IsSuppressed(cell) || cell.GetTerrain(map)?.IsWater == true ||
                        (!field.line && cell.DistanceTo(field.center) > field.radius * RainRadius)) continue;
                    NinjutsuGroundFire.TryIgniteNative(cell, map, field.caster, .7f * RainDamage);
                }
            }
            foreach (FireWindGroundFlame legacy in map.listerThings.AllThings.OfType<FireWindGroundFlame>().ToList())
            {
                // Orphaned legacy flames also convert when real fuel exists.
                // A known expired/suppressed field was already deliberately
                // rejected above, so do not retry those cells independently.
                if (!fields.Any(f => f.ContainsCell(legacy.Position)))
                    NinjutsuGroundFire.TryIgniteNative(legacy.Position, map, null, .7f * RainDamage);
                legacy.Destroy(DestroyMode.Vanish);
            }
            fields.Clear();
        }

        // Water effects call this so their extinguishing is persistent for the field.
        public void Extinguish(IntVec3 cell)
        {
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_SharedFireVisuals>(map)).Extinguish(cell);
            foreach (FireWindField field in fields)
                if (field.ContainsCell(cell) && !field.IsSuppressed(cell)) field.suppressed.Add(cell);
            foreach (FireWindGroundFlame flame in cell.GetThingList(map).OfType<FireWindGroundFlame>().ToList())
                flame.Destroy(DestroyMode.Vanish);
        }

        public bool IsBurningCell(IntVec3 cell)
        {
            return cell.InBounds(map) && cell.GetThingList(map).OfType<Fire>().Any();
        }

        private void EmitMissileVisual(FireWindMissile shot)
        {
            if (shot.IsFire)
            {
                if (shot.ability == "NS_FireDragonFlame")
                {
                    Vector3 side = new Vector3(-shot.direction.z, 0f, shot.direction.x);
                    // Same bright moving flame tail as Great Fire Annihilation,
                    // kept narrow because this art is a straight piercing beam.
                    for (float distance = Mathf.Max(.4f, shot.travelled - 9f); distance <= shot.travelled; distance += .9f)
                        for (int offset = -1; offset <= 1; offset++)
                            FireWindArts.FireFront(shot.origin + shot.direction * distance + side * offset * .65f,
                                map, (offset == 0 ? 1.9f : 1.4f) * Mathf.Clamp(MasteryUtility.RangeFactor(shot.caster,shot.ability),.5f,3f));
                }
                else
                {
                    float scale = shot.ability == "NS_FireAnnihilationStrike" ? 1.2f : shot.ability == "NS_FlameBullet" ? 2.2f : 3f;
                    for (int i = 0; i < 3; i++)
                        FireWindArts.FireFront(shot.position - shot.direction * i * .4f, map, scale * (1f - i * .2f) * Mathf.Clamp(MasteryUtility.RangeFactor(shot.caster,shot.ability),.5f,3f));
                }
            }
            else
            {
                // Same native AirPuff, dust and smoke front used by Great Breakthrough.
                if (Find.TickManager.TicksGame % 3 == 0)
                    FireWindArts.BreakthroughFront(shot.position, shot.direction, map,
                        (shot.ability == "NS_WindBlades" ? 2.3f : FireWindArts.VacuumRadius(shot.travelled)) *
                        MasteryUtility.RangeFactor(shot.caster, shot.ability));
            }
        }

        private bool TickVisualPulse(FireWindVisualPulse pulse)
        {
            int age = Find.TickManager.TicksGame - pulse.startTick;
            if (age > 30) return false;
            if (age % 2 != 0) return true;
            float radius = Mathf.Lerp(.4f, pulse.radius, Mathf.Clamp01(age / 22f));
            int count = Mathf.Max(16, Mathf.CeilToInt(radius * 14f));
            for (int i = 0; i < count; i++)
            {
                Vector3 direction = Vector3Utility.HorizontalVectorFromAngle(360f * i / count + age * 4f);
                Vector3 position = pulse.center.ToVector3Shifted() + direction * radius;
                if (!position.ToIntVec3().InBounds(map)) continue;
                if (pulse.fire) FireWindArts.FireFront(position, map, 1.35f);
                else FireWindArts.WindFront(position, direction, map, 1.05f, 0);
            }
            return true;
        }

        private void Scorch(IntVec3 cell)
        {
            if(cell.Walkable(map)&&Rand.Chance(.22f))NinjutsuAsh.Leave(cell,map,1);
        }

        private MaterialPropertyBlock fireProjectileTint;

        public override void MapComponentDraw()
        {
            foreach (FireWindMissile shot in missiles)
            {
                if (!shot.started || shot.delay > 0 || !shot.position.ToIntVec3().InBounds(map)) continue;
                if (!shot.IsFire) continue; // Native flecks are emitted on game ticks.
                if (shot.ability == "NS_FireDragonFlame") continue;
                string graphicDef = shot.ability == "NS_FireAnnihilationStrike" ? "NS_PhoenixFireProjectile" : "NS_GreatFireballProjectile";
                Material material = DefDatabase<ThingDef>.GetNamedSilentFail(graphicDef)?.graphicData?.Graphic?.MatSingle;
                if (material == null) continue;
                float size = shot.ability == "NS_FireAnnihilationStrike" ? 1.5f : shot.ability == "NS_FlameBullet" ? 3.8f : 5.5f;
                Vector3 position = shot.position; position.y = AltitudeLayer.Projectile.AltitudeFor() +
                    (shot.ability == "NS_GreatFireDestruction" ? Mathf.Sin(shot.travelled / Mathf.Max(.1f, shot.length) * Mathf.PI) * 2.2f : 0f);
                if (fireProjectileTint == null)
                {
                    fireProjectileTint = new MaterialPropertyBlock();
                    fireProjectileTint.SetColor(ShaderPropertyIDs.Color, new Color(1f, 1.28f, 1f));
                }
                Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(position,
                    Quaternion.identity, Vector3.one * size), material, 0, null, 0, fireProjectileTint);
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref missiles, "fireWindMissiles", LookMode.Deep);
            Scribe_Collections.Look(ref fields, "fireWindFields", LookMode.Deep);
            Scribe_Collections.Look(ref visualPulses, "fireWindVisualPulses", LookMode.Deep);
            Scribe_Collections.Look(ref windPressurePulses, "windPressurePulses", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (missiles == null) missiles = new List<FireWindMissile>();
                if (fields == null) fields = new List<FireWindField>();
                if (visualPulses == null) visualPulses = new List<FireWindVisualPulse>();
                if (windPressurePulses == null) windPressurePulses = new List<WindPressurePulse>();
            }
        }
    }

    // Retained solely for old saves. One conversion removes the old visual and
    // field DoT; the replacement vanilla Fire owns all ongoing ground burning.
    public class FireWindGroundFlame : NinjutsuGroundFire
    {
        protected override void Tick()
        {
            if (!Spawned) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_FireWindArts>(Map)).MigrateLegacyFireFields();
        }
    }

    public class FireWindVisualPulse : IExposable
    {
        public IntVec3 center;
        public float radius;
        public int startTick;
        public bool fire;
        public Vector3 direction;
        public void ExposeData()
        {
            Scribe_Values.Look(ref center, "center"); Scribe_Values.Look(ref radius, "radius");
            Scribe_Values.Look(ref startTick, "startTick"); Scribe_Values.Look(ref fire, "fire");
            Scribe_Values.Look(ref direction, "direction");
        }
    }

    public class FireWindMissile : IExposable
    {
        internal object repelledBy;
        public NinjutsuCastSnapshot snapshot;
        public Pawn caster;
        public Thing aimed;
        public string ability;
        public IntVec3 target, lastCell = IntVec3.Invalid;
        public Vector3 origin, direction, position;
        public int delay, volley, unitsHit;
        public float length, travelled;
        public bool started;
        public List<int> hit = new List<int>();
        public List<int> carried = new List<int>();
        public List<IntVec3> firePathCells = new List<IntVec3>();
        private List<Thing> carriedCache;
        public void RememberCarried(Thing thing)
        {
            if (thing == null || carried.Contains(thing.thingIDNumber)) return;
            carried.Add(thing.thingIDNumber);
            if (carriedCache != null) carriedCache.Add(thing);
        }
        public List<Thing> CarriedThings(Map map)
        {
            if (carriedCache == null)
            {
                HashSet<int> ids = new HashSet<int>(carried);
                carriedCache = map.listerThings.AllThings.Where(t => ids.Contains(t.thingIDNumber)).ToList();
            }
            return carriedCache;
        }
        public bool IsFire => ability == "NS_FireAnnihilationStrike" || ability == "NS_FlameBullet"
            || ability == "NS_FireDragonFlame" || ability == "NS_GreatFireDestruction";
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster"); Scribe_References.Look(ref aimed, "aimed");
            Scribe_Deep.Look(ref snapshot,"beastNinjutsuSnapshot");
            Scribe_Values.Look(ref ability, "ability"); Scribe_Values.Look(ref target, "target");
            Scribe_Values.Look(ref lastCell, "lastCell", IntVec3.Invalid);
            Scribe_Values.Look(ref origin, "origin"); Scribe_Values.Look(ref direction, "direction");
            Scribe_Values.Look(ref position, "position"); Scribe_Values.Look(ref delay, "delay");
            Scribe_Values.Look(ref volley, "volley"); Scribe_Values.Look(ref unitsHit, "unitsHit");
            Scribe_Values.Look(ref length, "length"); Scribe_Values.Look(ref travelled, "travelled");
            Scribe_Values.Look(ref started, "started"); Scribe_Collections.Look(ref hit, "hit", LookMode.Value);
            Scribe_Collections.Look(ref carried, "carried", LookMode.Value);
            Scribe_Collections.Look(ref firePathCells, "firePathCells", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (hit == null) hit = new List<int>();
                if (carried == null) carried = new List<int>();
                if (firePathCells == null) firePathCells = new List<IntVec3>();
                carriedCache = null;
            }
        }
    }

    public class FireWindField : IExposable
    {
        public Pawn caster;
        public string ability;
        public IntVec3 center;
        public bool line;
        public float radius, damage;
        public int expiresAt, volley;
        public List<IntVec3> cells = new List<IntVec3>(), suppressed = new List<IntVec3>();
        private HashSet<IntVec3> cellCache, suppressedCache;
        public bool ContainsCell(IntVec3 cell)
        {
            if (cellCache == null || cellCache.Count != cells.Count) cellCache = new HashSet<IntVec3>(cells);
            return cellCache.Contains(cell);
        }
        public bool IsSuppressed(IntVec3 cell)
        {
            if (suppressedCache == null || suppressedCache.Count != suppressed.Count) suppressedCache = new HashSet<IntVec3>(suppressed);
            return suppressedCache.Contains(cell);
        }
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster"); Scribe_Values.Look(ref ability, "ability");
            Scribe_Values.Look(ref center, "center"); Scribe_Values.Look(ref line, "line");
            Scribe_Values.Look(ref radius, "radius"); Scribe_Values.Look(ref damage, "damage");
            Scribe_Values.Look(ref expiresAt, "expiresAt"); Scribe_Values.Look(ref volley, "volley");
            Scribe_Collections.Look(ref cells, "cells", LookMode.Value);
            Scribe_Collections.Look(ref suppressed, "suppressed", LookMode.Value);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            { if (cells == null) cells = new List<IntVec3>(); if (suppressed == null) suppressed = new List<IntVec3>(); }
        }
    }
}
