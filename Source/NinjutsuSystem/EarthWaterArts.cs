using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace NinjutsuSystem
{
    public static class EarthWaterArts
    {
        public static void Cast(Pawn caster, string ability, LocalTargetInfo target)
        {
            if (caster?.Spawned != true || !target.Cell.InBounds(caster.Map)) return;
            MapComponent_EarthWaterArts effects = (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(caster.Map));
            effects.Begin(caster, ability, target);
        }

        public static bool InWaterVortex(Pawn pawn)
        {
            return pawn?.Spawned == true && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(pawn.Map)).HasWater(pawn.Position) &&
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(pawn.Map)).VortexContains(pawn.Position);
        }

        public static bool WaterAmplified(Pawn caster)
        {
            return FiveElementUtility.WaterTerrain(caster);
        }

        internal static bool Enemy(Pawn caster, Thing target, Thing explicitTarget = null)
        {
            return target != null && target != caster && !target.Destroyed &&
                !ShadowCloneNinjutsuSafety.Protects(caster, target) &&
                (target == explicitTarget || target.HostileTo(caster));
        }

        internal static void Splash(Vector3 position, Map map, float scale)
        {
            if (!position.ToIntVec3().InBounds(map)) return;
            SharedWaterVisuals.Ripple(position, map, scale, 1.5f);
            // WaterSplash uses the native water shader and is invisible on dry ground.
            // GroundWaterSplash is the stock dry-ground spray used by the old water surge.
            SharedWaterVisuals.Static("GroundWaterSplash", position, map, scale * 1.2f);
        }

        internal static void Spray(Vector3 position, Map map, float scale, Vector3 velocity, bool foam = false)
        {
            if (!position.ToIntVec3().InBounds(map)) return;
            SharedWaterVisuals.Spray(position, map, scale, velocity, foam);
        }

        internal static bool Has(Pawn pawn, string name)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
            return def != null && pawn?.health?.hediffSet.HasHediff(def) == true;
        }
    }

    // Effects use stock water splashes, dust, stone chunks and explosion flashes.
    // Actual flight fronts and status expiry are saved, so loading cannot repeat impact damage.
    [StaticConstructorOnStartup]
    public partial class MapComponent_EarthWaterArts : MapComponent
    {
        private List<EarthWaterCast> casts = new List<EarthWaterCast>();
        private readonly WaterMeshBatch waterMeshes = new WaterMeshBatch();
        private readonly WaterArtMeshDrawer artDrawer = new WaterArtMeshDrawer();
        public bool AreaActive(Pawn pawn) => casts.Any(c => c.caster == pawn && ShadowCloneAreaCoordinator.IsArea(c.ability) && c.endTick > Find.TickManager.TicksGame);
        private static Material rippleMat;
        private static Material sprayMat;
        private static Graphic rockGraphic;
        public MapComponent_EarthWaterArts(Map map) : base(map) { }
        public bool InFlight(Pawn pawn) => casts.Any(c => c.caster == pawn && !c.impacted &&
            (c.ability == "NS_EarthBoulder" || c.ability == "NS_WaterWildWave" ||
             c.ability == "NS_GreatWaterfall" || c.ability == "NS_WaterBullet"));

        private static Material RippleMat => rippleMat ?? (rippleMat = MaterialPool.MatFrom(
            "Things/Mote/WaterRipple", ShaderDatabase.Transparent, Visuals215.PreviewLook.Water(new Color(.49f, .68f, .75f, .8f))));
        private static Material SprayMat => sprayMat ?? (sprayMat = MaterialPool.MatFrom(
            "Things/Mote/GroundSplash/GroundSplashA", ShaderDatabase.Transparent, Visuals215.PreviewLook.Water(new Color(.25f, .48f, .59f, .65f))));
        private static Graphic RockGraphic
        {
            get
            {
                if (rockGraphic == null)
                {
                    ThingDef rock = DefDatabase<ThingDef>.GetNamedSilentFail("ChunkGranite") ??
                        DefDatabase<ThingDef>.GetNamedSilentFail("ChunkSandstone");
                    if (rock?.graphicData != null) rockGraphic = rock.graphicData.Graphic;
                }
                return rockGraphic;
            }
        }

        public bool VortexContains(IntVec3 cell)
        {
            int now = Find.TickManager.TicksGame;
            return casts.Any(c => c.ability == "NS_WaterVortex" && c.endTick > now &&
                c.caster?.Spawned == true && !c.caster.Dead && c.caster.Map == map &&
                c.caster.Position.DistanceTo(cell) <= CastRadius(c, 3f));
        }

        public bool ConductiveWaterContains(IntVec3 cell)
        {
            if (!(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)).HasWater(cell)) return false;
            if (VortexContains(cell)) return true;
            int now = Find.TickManager.TicksGame;
            return casts.Any(c => c.endTick > now &&
                (c.ability == "NS_WaterWildWave" || c.ability == "NS_GreatWaterfall") && c.waterCells.Contains(cell));
        }

        public void Begin(Pawn caster, string ability, LocalTargetInfo target)
        {
            int now = Find.TickManager.TicksGame;
            EarthWaterCast cast = new EarthWaterCast
            {
                caster = caster, ability = ability, origin = caster.Position, target = target.Cell,
                snapshot=BeastNinjutsuBoost.Capture(caster,ability),
                pressure = ElementalPressure.Strength(caster, NatureUtility.NatureOf(ability)),
                targetThing = target.Thing, startTick = now, endTick = now + 120,
                volley = now ^ caster.thingIDNumber ^ ability.GetHashCode()
            };
            // Cell-targeted arts may intentionally aim at a neutral animal.
            // Preserve that explicit target without making the whole cone friendly fire.
            if (cast.targetThing == null)
                cast.targetThing = target.Cell.GetFirstPawn(map);
            switch (ability)
            {
                case "NS_EarthFlowSurge":
                    cast.radius = NinjutsuGrowth.EffectRadius(caster,ability,3f);
                    PrepareEarthSurge(cast);
                    cast.endTick = now + 76;
                    casts.Add(cast);
                    break;
                case "NS_EarthFist":
                    FiveElementUtility.AddStatus(caster, "NS_EarthFistArmor", 1800, 1f, caster);
                    FleckMaker.ThrowDustPuff(caster.DrawPos, map, 1.8f);
                    if(EarthPresentation.Enabled)
                    {
                        casts.RemoveAll(c=>c.caster==caster&&c.ability==ability);
                        cast.endTick=now+1800;
                        casts.Add(cast);
                    }
                    break;
                case "NS_EarthPrisonArt":
                case "NS_WaterPrisonArt":
                    Pawn captive = target.Pawn;
                    if (captive?.Spawned != true || captive.Map != map || captive == caster) {AttackTargets214.EmptyImpact(caster,ability,target.Cell,ability=="NS_EarthPrisonArt"?12f:8f,DamageDefOf.Blunt);break;}
                    bool earth = ability == "NS_EarthPrisonArt";
                    if(earth&&EarthPresentation.Enabled)
                    {
                        cast.earthAnimated=true;
                        cast.endTick=now+PrisonCloseAge+PrisonHoldAge+28;
                        casts.Add(cast);
                        break;
                    }
                    if (FiveElementUtility.Hit(captive, caster, ability, earth ? ChakraNature.Earth : ChakraNature.Water,
                        DamageDefOf.Blunt, earth ? 12f : 8f, .15f, cast.volley) && !captive.Dead)
                    {
                        cast.endTick = now + (earth ? 720 : 600);
                        FiveElementUtility.AddStatus(captive, earth ? "NS_EarthPrison" : "NS_WaterPrison",
                            cast.endTick - now, 1f, caster);
                        if (!earth) FiveElementUtility.Wet(captive, 900, caster);
                        casts.Add(cast);
                    }
                    break;
                case "NS_EarthBoulder":
                    cast.radius = NinjutsuGrowth.EffectRadius(caster,ability,4.5f);
                    cast.endTick = now + 90; // A visible falling chunk, followed by impact at tick 60.
                    casts.Add(cast);
                    break;
                case "NS_WaterCuttingWave":
                    Thing victim = target.Thing ?? target.Cell.GetThingList(map).FirstOrDefault(t => t is Pawn && t != caster);
                    if (victim != null && FiveElementUtility.Hit(victim, caster, ability, ChakraNature.Water,
                        DamageDefOf.Cut, 52f, .70f, cast.volley) && victim is Pawn cut && !cut.Dead)
                    {
                        FiveElementUtility.Wet(cut, 900, caster);
                        FiveElementUtility.Bleed(cut, 2.5f, 600, caster);
                    }
                    cast.endTick = now + 22;
                    casts.Add(cast);
                    Vector3 cutStart = caster.DrawPos, cutEnd = target.Cell.ToVector3Shifted();
                    float cutLength = Vector3.Distance(cutStart, cutEnd);
                    for (float step = 0f; step <= cutLength; step += .4f)
                        FiveElementUtility.Extinguish(Vector3.Lerp(cutStart, cutEnd, step / Mathf.Max(.01f, cutLength)).ToIntVec3(), map, caster);
                    DrawWaterLine(cutStart, cutEnd, .55f);
                    break;
                case "NS_WaterVortex":
                    casts.RemoveAll(c => c.ability == ability && c.caster == caster);
                    cast.radius = NinjutsuGrowth.EffectRadius(caster,ability,3f);
                    cast.endTick = now + Mathf.RoundToInt(1200f*ChakraTrainingRules.DurationFactor(caster,ChakraNature.Water));
                    casts.Add(cast);
                    TickVortex(cast, now);
                    break;
                case "NS_WaterWildWave":
                    cast.radius = Mathf.Min(NinjutsuRangeUtility.Current(caster, ability),
                        caster.Position.DistanceTo(target.Cell));
                    cast.endTick = now + Mathf.CeilToInt(cast.radius / .65f) + 75;
                    casts.Add(cast);
                    break;
                case "NS_GreatWaterfall":
                    cast.radius = WaterRadius(caster, ability);
                    cast.amplified = EarthWaterArts.WaterAmplified(caster);
                    cast.endTick = now + Mathf.CeilToInt(caster.Position.DistanceTo(target.Cell) / .65f) + 75;
                    casts.Add(cast);
                    break;
                case "NS_WaterBullet":
                    cast.endTick = now + Mathf.CeilToInt(caster.Position.DistanceTo(target.Cell) / 1.5f) + 20;
                    casts.Add(cast);
                    break;
            }
        }

        public static float WaterRadius(Pawn caster, string ability)
        {
            return NinjutsuGrowth.EffectRadius(caster,ability,6.5f * (EarthWaterArts.WaterAmplified(caster) ? 1.4f : 1f));
        }

        // Old in-flight saves did not store radii for these stationary/falling arts.
        // Preserve their original area instead of recalculating them from current skill.
        private static float CastRadius(EarthWaterCast cast, float originalRadius)
        { return cast.radius > 0f ? cast.radius : originalRadius; }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            int now = Find.TickManager.TicksGame;
            for(int i=earthBursts.Count-1;i>=0;i--)
                if(now-earthBursts[i].start>=66)earthBursts.RemoveAt(i);
            for (int i = casts.Count - 1; i >= 0; i--)
            {
                EarthWaterCast cast = casts[i];
                using var boostScope=BeastNinjutsuBoost.Enter(cast.caster,cast.ability,cast.snapshot);
                if (now >= cast.endTick) { RemoveCast(i); continue; }
                // Finished projectiles keep their visual aftermath even if the caster dies.
                if (cast.caster == null || cast.caster.Destroyed) { RemoveCast(i); continue; }
                foreach(IntVec3 contact in cast.blockedWater.ToList())
                    if(contact.InBounds(map)&&FiveElementUtility.Extinguish(contact,map,cast.caster,cast.pressure))
                    {cast.clip.Release((contact-cast.origin).ToVector3(),Direction(cast));cast.blockedWater.Remove(contact);}

                if(now%3==0&&(cast.ability=="NS_WaterWildWave"||cast.ability=="NS_GreatWaterfall"))
                    foreach(IntVec3 cell in cast.waterCells)
                        if(cell.InBounds(map))FiveElementUtility.Extinguish(cell,map,cast.caster,cast.pressure);
                switch (cast.ability)
                {
                    case "NS_EarthWall":
                        TickEarthWall(cast,now-cast.startTick);
                        break;
                    case "NS_EarthFlowSurge":
                        if(cast.earthAnimated)TickEarthSurge(cast,now-cast.startTick);
                        else if ((now - cast.startTick) % 6 == 0)
                            foreach (IntVec3 cell in cast.earthCells.Where((c, k) => k % 3 == (now / 6) % 3))
                                FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted(), map, .7f,
                                    new Color(.59f, .52f, .43f));
                        break;
                    case "NS_EarthFist":
                        if(cast.caster?.Spawned!=true||cast.caster.Map!=map||cast.caster.Dead||
                            !EarthWaterArts.Has(cast.caster,"NS_EarthFistArmor"))RemoveCast(i);
                        break;
                    case "NS_WaterVortex":
                        if (cast.caster.Dead || !cast.caster.Spawned || cast.caster.Map != map) { RemoveCast(i); break; }
                        if ((now - cast.startTick) % 12 == 0) TickVortex(cast, now);
                        break;
                    case "NS_EarthPrisonArt":
                    case "NS_WaterPrisonArt":
                        if(cast.ability=="NS_EarthPrisonArt"&&cast.earthAnimated)
                        {TickEarthPrison(cast,now);break;}
                        Pawn captive = cast.targetThing as Pawn;
                        bool earth = cast.ability == "NS_EarthPrisonArt";
                        if (captive?.Spawned != true || captive.Map != map || captive.Dead ||
                            !EarthWaterArts.Has(captive, earth ? "NS_EarthPrison" : "NS_WaterPrison"))
                        { RemoveCast(i); break; }
                        cast.target = captive.Position;
                        if ((now - cast.startTick) % 12 == 0)
                        {
                            if (earth) FleckMaker.ThrowDustPuff(captive.DrawPos + Rand.InsideUnitCircleVec3 * .6f, map, .65f);
                            else
                            {
                                for (int k = 0; k < 8; k++)
                                {
                                    Vector3 radial = Vector3Utility.HorizontalVectorFromAngle(k * 45f + now * 2f);
                                    EarthWaterArts.Spray(captive.DrawPos + radial * .65f, map, .8f,
                                        new Vector3(-radial.z, 0f, radial.x) * .6f, k % 2 == 0);
                                }
                            }
                        }
                        break;
                    case "NS_EarthBoulder":
                        if (!cast.impacted && now - cast.startTick >= BoulderImpactAge)
                        {
                            cast.impacted = true;
                            BoulderImpact(cast);
                        }
                        break;
                    case "NS_WaterWildWave":
                        if (!cast.impacted) TickWaterCone(cast);
                        else InterceptFireballs(cast);
                        break;
                    case "NS_GreatWaterfall":
                        if (!cast.impacted) TickWaterfall(cast);

                        break;
                    case "NS_WaterBullet":
                        if (!cast.impacted) TickPressureCannon(cast);
                        break;
                }
            }
        }

        private void TickVortex(EarthWaterCast cast, int now)
        {
            IntVec3 center = cast.caster.Position;
            float fieldRadius = CastRadius(cast, 3f);
            float scale = fieldRadius / 3f;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, fieldRadius, true))
            {
                if (!cell.InBounds(map)) continue;
                if (!FiveElementUtility.Extinguish(cell, map, cast.caster, cast.pressure)) continue;
                foreach (Pawn pawn in cell.GetThingList(map).OfType<Pawn>().ToList())
                {
                    FiveElementUtility.Wet(pawn, 120, cast.caster);
                    if (EarthWaterArts.Enemy(cast.caster, pawn))
                    {
                        if (MarkHit(cast, pawn) && FiveElementUtility.Hit(pawn, cast.caster, cast.ability,
                            ChakraNature.Water, DamageDefOf.Blunt, .01f, 0f, cast.volley))
                            cast.allowedIds.Add(pawn.thingIDNumber);
                        if (cast.allowedIds.Contains(pawn.thingIDNumber))
                            FiveElementUtility.AddStatus(pawn, "NS_WaterVortexSlow", 24, 1f, cast.caster);
                    }
                }
            }
            for (int k = 0; k < 24; k++)
            {
                Vector3 radial = Vector3Utility.HorizontalVectorFromAngle(k * 15f + now * 2f);
                float radius = (k % 3 == 0 ? 1.2f : k % 3 == 1 ? 2.1f : 2.8f) * scale;
                Vector3 offset = radial * radius;
                EarthWaterArts.Spray(cast.caster.DrawPos + offset, map, (k % 3 == 0 ? 1.1f : 1.5f) * scale,
                    new Vector3(-radial.z, 0f, radial.x) * (1.5f * scale), k % 2 == 0);
                if (k % 4 == 0) EarthWaterArts.Splash(cast.caster.DrawPos + offset, map, 1.2f * scale);
            }
        }

        private void BoulderImpact(EarthWaterCast cast)
        {
            using var direct=NinjutsuWalls204.Direct();
            float impactRadius = CastRadius(cast, 4.5f);
            float scale = impactRadius / 4.5f;
            FleckMaker.Static(cast.target, map, FleckDefOf.ExplosionFlash, 6f * scale);
            EarthPresentation.Burst(map,cast.target.ToVector3Shifted(),3.4f*scale,cast.volley,Vector3.zero);
            if(EarthPresentation.Enabled)
                for(int i=0;i<6;i++)
                {
                    Vector3 direction=Vector3Utility.HorizontalVectorFromAngle(i*60f);
                    EarthPresentation.Burst(map,cast.target.ToVector3Shifted()+direction*(1.5f*scale),
                        1.64f*scale,cast.volley+i*43,direction);
                }
            HashSet<Thing> hit = new HashSet<Thing>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(cast.target, impactRadius, true))
            {
                if (!cell.InBounds(map)) continue;
                FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted(), map, Rand.Range(1.7f, 3.2f), new Color(.57f, .52f, .42f));
                ThingDef rubble = DefDatabase<ThingDef>.GetNamedSilentFail("Filth_RubbleRock");
                if (rubble != null && cell.Walkable(map) && (cell.DistanceTo(cast.target) <= 2.2f * scale || Rand.Chance(.30f)))
                    FilthMaker.TryMakeFilth(cell, map, rubble, Rand.RangeInclusive(1, 2));
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (thing == cast.caster || !hit.Add(thing) || (!thing.def.useHitPoints && !(thing is Pawn))) continue;
                    if (thing is Pawn && !EarthWaterArts.Enemy(cast.caster, thing, cast.targetThing)) continue;
                    float amount = thing is Building ? Mathf.Clamp(thing.MaxHitPoints * .55f, 90f, 420f) : 60f;
                    if (FiveElementUtility.Hit(thing, cast.caster, cast.ability, ChakraNature.Earth,
                        DamageDefOf.Blunt, amount, .65f, cast.volley) && thing is Pawn pawn && !pawn.Dead)
                        pawn.stances?.stunner?.StunFor(120, cast.caster, false);
                }
            }
            ThingDef chunkDef = DefDatabase<ThingDef>.GetNamedSilentFail("ChunkGranite") ??
                DefDatabase<ThingDef>.GetNamedSilentFail("ChunkSandstone");
            if (chunkDef != null)
            {
                int count = Rand.RangeInclusive(5, 8);
                foreach (IntVec3 cell in GenRadial.RadialCellsAround(cast.target, 3.5f * scale, true).InRandomOrder())
                {
                    if (count <= 0) break;
                    if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetFirstPawn(map) != null || cell.GetEdifice(map) != null ||
                        cell.GetThingList(map).Any(t => t.def == chunkDef)) continue;
                    Thing chunk = ThingMaker.MakeThing(chunkDef);
                    if (GenPlace.TryPlaceThing(chunk, cell, map, ThingPlaceMode.Near)) count--;
                    else chunk.Destroy(DestroyMode.Vanish);
                }
            }
            SoundDefOf.Thunder_OnMap.PlayOneShot(new TargetInfo(cast.target, map));
        }

        private void TickWaterCone(EarthWaterCast cast)
        {
            float previous = cast.progress;
            cast.progress = Mathf.Min(cast.radius, cast.progress + .65f);
            Vector3 direction = Direction(cast);
            if (!FiveElementUtility.Extinguish((cast.origin.ToVector3Shifted() + direction * cast.progress).ToIntVec3(), map, cast.caster, cast.pressure))
            { cast.impacted = true; cast.endTick = Find.TickManager.TicksGame; return; }
            foreach (IntVec3 cell in WaterFrontGeometry.Band(map,cast.origin,direction,previous,cast.progress))
            {
                if (!cell.InBounds(map)) continue;
                Vector3 offset = cell.ToVector3Shifted() - cast.origin.ToVector3Shifted();
                float distance = offset.magnitude;
                if (distance > cast.progress || distance < previous - .6f || Vector3.Angle(direction, offset) > 45f) continue;
                if (!AcceptWater(cast, cell)) continue;
                AddWaterCell(cast, cell);
                EarthWaterArts.Splash(cell.ToVector3Shifted(), map, 1.5f);
                if (Find.TickManager.TicksGame % 2 == 0)
                {
                    EarthWaterArts.Spray(cell.ToVector3Shifted(), map, 2.1f, direction * 2.1f);
                    EarthWaterArts.Spray(cell.ToVector3Shifted() + direction * .3f, map, 1.8f, direction * 2.6f, true);
                }
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (thing is Projectile_GreatFireball fireball)
                    {
                        Pawn fireCaster = fireball.Launcher as Pawn;
                        if (fireball.Launcher != cast.caster && (fireCaster == null || fireCaster.HostileTo(cast.caster)) &&
                            (fireCaster == null || ElementalPressure.Overcomes(ElementalPressure.Strength(cast.caster, ChakraNature.Water), ChakraNature.Water,
                                ElementalPressure.Strength(fireCaster, ChakraNature.Fire), ChakraNature.Fire)))
                            fireball.Destroy(DestroyMode.Vanish);
                        continue;
                    }
                    if (!(thing is Pawn pawn) || !EarthWaterArts.Enemy(cast.caster, pawn, cast.targetThing) || !MarkHit(cast, pawn)) continue;
                    if (FiveElementUtility.Hit(pawn, cast.caster, cast.ability, ChakraNature.Water,
                        DamageDefOf.Blunt, 26f, .15f, cast.volley) && !pawn.Dead) FiveElementUtility.Wet(pawn, 1200, cast.caster);
                }
            }
            // Continue intercepting projectiles throughout the water curtain's lifetime.
            InterceptFireballs(cast);
            if (cast.progress >= cast.radius) cast.impacted = true;
        }

        private void InterceptFireballs(EarthWaterCast cast)
        {
            // Re-evaluate the whole existing curtain, not just its destination
            // or newly visited leading edge, while the water remains active.
            Vector3 direction = Direction(cast);
            foreach (Projectile_GreatFireball fireball in map.listerThings.AllThings.OfType<Projectile_GreatFireball>().ToList())
            {
                Vector3 offset = fireball.DrawPos - cast.origin.ToVector3Shifted(); offset.y = 0f;
                if (offset.magnitude > cast.progress + 1f || Vector3.Angle(direction, offset) > 45f) continue;
                Pawn fireCaster = fireball.Launcher as Pawn;
                if (fireCaster == cast.caster || (fireCaster != null && !fireCaster.HostileTo(cast.caster))) continue;
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalSteam>(map)).Contact(fireball.DrawPos.ToIntVec3());
                if (fireCaster != null && !ElementalPressure.Overcomes(ElementalPressure.Strength(cast.caster, ChakraNature.Water), ChakraNature.Water,
                    ElementalPressure.Strength(fireCaster, ChakraNature.Fire), ChakraNature.Fire)) continue;
                EarthWaterArts.Splash(fireball.DrawPos, map, 2.8f);
                fireball.Destroy(DestroyMode.Vanish);
            }
        }

        private void TickWaterfall(EarthWaterCast cast)
        {
            float distance = cast.origin.DistanceTo(cast.target);
            cast.progress = Mathf.Min(distance, cast.progress + .65f);
            Vector3 direction = Direction(cast);
            if (!FiveElementUtility.Extinguish((cast.origin.ToVector3Shifted() + direction * cast.progress).ToIntVec3(), map, cast.caster, cast.pressure))
            { cast.impacted = true; cast.endTick = Find.TickManager.TicksGame; return; }
            Vector3 side = new Vector3(-direction.z, 0f, direction.x);
            Vector3 front = cast.origin.ToVector3Shifted() + direction * cast.progress;
            float halfWidth = Mathf.Lerp(1.5f, cast.radius, distance <= 0f ? 1f : cast.progress / distance);
            HashSet<IntVec3> cells = new HashSet<IntVec3>();
            for (float x = -halfWidth; x <= halfWidth; x += .7f)
            {
                Vector3 position = front + side * x;
                IntVec3 cell = position.ToIntVec3();
                if (!cell.InBounds(map) || !cells.Add(cell)) continue;
                if (!AcceptWater(cast, cell)) continue;
                AddWaterCell(cast, cell);
                EarthWaterArts.Splash(position, map, 2.3f);
                if (Find.TickManager.TicksGame % 2 == 0)
                    for (int layer = 0; layer < 3; layer++)
                    {
                        Vector3 crest = position - direction * (layer * .75f) + side * Mathf.Sin(x * 1.4f + layer + cast.progress) * .25f;
                        EarthWaterArts.Spray(crest, map, 2.7f - layer * .3f, direction * (2.8f - layer * .4f));
                        if (layer == 0) EarthWaterArts.Spray(crest + direction * .35f, map, 2.3f, direction * 3.4f, true);
                    }
                foreach (Pawn pawn in cell.GetThingList(map).OfType<Pawn>().ToList())
                {
                    if (!EarthWaterArts.Enemy(cast.caster, pawn, cast.targetThing) || !MarkHit(cast, pawn)) continue;
                    if (!FiveElementUtility.Hit(pawn, cast.caster, cast.ability, ChakraNature.Water,
                        DamageDefOf.Blunt, 38f, .25f, cast.volley) || pawn.Dead) continue;
                    FiveElementUtility.Wet(pawn, 1200, cast.caster);
                    FiveElementUtility.Push(pawn, cast.origin, pawn.BodySize <= 1.5f ? 6 : 2, cast.caster);
                }
            }
            if (cast.progress < distance) return;
            cast.impacted = true;
            cast.endTick = Find.TickManager.TicksGame + 45;
            HashSet<Pawn> impactVictims = new HashSet<Pawn>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(cast.target, cast.radius, true))
            {
                if (!cell.InBounds(map)) continue;
                if (!AcceptWater(cast, cell)) continue;
                AddWaterCell(cast, cell);
                foreach (Pawn pawn in cell.GetThingList(map).OfType<Pawn>().ToList())
                {
                    if (!impactVictims.Add(pawn) || !EarthWaterArts.Enemy(cast.caster, pawn, cast.targetThing)) continue;
                    if (!FiveElementUtility.Hit(pawn, cast.caster, cast.ability, ChakraNature.Water,
                        DamageDefOf.Blunt, 68f, .30f, cast.volley) || pawn.Dead) continue;
                    FiveElementUtility.Wet(pawn, 1500, cast.caster);
                    FiveElementUtility.Push(pawn, cast.origin, pawn.BodySize <= 1.5f ? 8 : 3, cast.caster);
                }
            }
        }

        private void TickPressureCannon(EarthWaterCast cast)
        {
            float distance = cast.origin.DistanceTo(cast.target);
            float previous = cast.progress;
            cast.progress = Mathf.Min(distance, previous + 1.5f);
            Vector3 direction = Direction(cast);
            for (float step = previous; step <= cast.progress; step += .35f)
            {
                Vector3 point = cast.origin.ToVector3Shifted() + direction * step;
                IntVec3 cell = point.ToIntVec3();
                if (!cell.InBounds(map)) { cast.impacted = true; return; }
                if (!FiveElementUtility.Extinguish(cell, map, cast.caster, cast.pressure))
                { cast.impacted = true; cast.endTick = Find.TickManager.TicksGame; return; }
                EarthWaterArts.Splash(point, map, 1.05f);
                if (step == previous) EarthWaterArts.Spray(point, map, 1.15f, direction * 2.5f, true);
                Thing victim = cell.GetThingList(map).FirstOrDefault(t => t is Pawn && EarthWaterArts.Enemy(cast.caster, t, cast.targetThing));
                Building wall = cell.GetEdifice(map);
                if (victim == null && wall != null && wall.def.passability == Traversability.Impassable && step > .8f) victim = wall;
                if (victim == null) continue;
                PressureImpact(cast, victim, cell);
                if(victim==wall && !NinjutsuWalls204.Blocks(wall)) {cast.impacted=false;continue;}
                return;
            }
            if (cast.progress >= distance)
            {
                Thing victim = cast.targetThing?.Spawned == true && cast.targetThing.Map == map &&
                    cast.targetThing.Position.DistanceTo(cast.target) <= 1.5f ? cast.targetThing :
                    cast.target.GetThingList(map).FirstOrDefault(t => t is Pawn && EarthWaterArts.Enemy(cast.caster, t, cast.targetThing));
                PressureImpact(cast, victim, cast.target);
            }
        }

        private void PressureImpact(EarthWaterCast cast, Thing victim, IntVec3 cell)
        {
            cast.impacted = true;
            EarthWaterArts.Splash(cell.ToVector3Shifted(), map, 2.7f);
            for (int k = 0; k < 14; k++)
            {
                Vector3 radial = Vector3Utility.HorizontalVectorFromAngle(k * (360f / 14f));
                EarthWaterArts.Spray(cell.ToVector3Shifted() + radial * .4f, map, 1.5f, radial * 2.4f, k % 2 == 0);
            }
            if (victim != null && FiveElementUtility.Hit(victim, cast.caster, cast.ability, ChakraNature.Water,
                DamageDefOf.Blunt, 62f, .45f, cast.volley) && victim is Pawn pawn && !pawn.Dead)
            {
                FiveElementUtility.Wet(pawn, 1200, cast.caster);
                FiveElementUtility.Push(pawn, cast.origin, 2, cast.caster);
            }
        }

        private static bool MarkHit(EarthWaterCast cast, Thing thing)
        {
            if (cast.hitIds.Contains(thing.thingIDNumber)) return false;
            cast.hitIds.Add(thing.thingIDNumber); return true;
        }

        private bool AcceptWater(EarthWaterCast cast, IntVec3 cell)
        {
            Vector3 offset = cell.ToVector3Shifted() - cast.origin.ToVector3Shifted();
            Vector3 direction = Direction(cast);
            if (!cast.clip.Allows(offset, direction)) return false;
            if (FiveElementUtility.Extinguish(cell, map, cast.caster, cast.pressure)) return true;
            cast.clip.Block(offset, direction);
            if(!cast.blockedWater.Contains(cell))cast.blockedWater.Add(cell);
            FleckMaker.ThrowSmoke(cell.ToVector3Shifted(), map, 1.2f);
            return false;
        }
        private bool DrawWaterAllowed(EarthWaterCast cast, Vector3 position)
        {
            return cast.clip.Allows(position - cast.origin.ToVector3Shifted(), Direction(cast)) &&
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)).CanPass(ChakraNature.Water, cast.pressure, position.ToIntVec3());
        }
        private static void AddWaterCell(EarthWaterCast cast, IntVec3 cell)
        {
            cast.RememberWater(cell);
        }

        private static Vector3 Direction(EarthWaterCast cast)
        {
            Vector3 direction = cast.target.ToVector3Shifted() - cast.origin.ToVector3Shifted();
            direction.y = 0f;
            return direction.sqrMagnitude < .01f ? Vector3.forward : direction.normalized;
        }

        private void DrawWaterLine(Vector3 start, Vector3 end, float scale)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt((end - start).magnitude * 2f));
            Vector3 velocity = (end - start).normalized * 3.5f; velocity.y = 0f;
            for (int i = 0; i <= steps; i++)
            {
                Vector3 position = Vector3.Lerp(start, end, (float)i / steps);
                EarthWaterArts.Splash(position, map, scale);
                EarthWaterArts.Spray(position, map, scale * 1.8f, velocity, true);
            }
        }

        public override void MapComponentDraw()
        {
            base.MapComponentDraw();
            waterMeshes.Clear();
            artDrawer.Clear();
            int now = Find.TickManager.TicksGame;
            bool earthVisual=EarthPresentation.Enabled&&Find.CurrentMap==map;
            if(earthVisual)foreach(EarthBurst burst in earthBursts)burst.Draw(now);
            foreach (EarthWaterCast cast in casts)
            {
                float fade = Mathf.Clamp01((cast.endTick - now) / 15f);
                Vector3 center = cast.target.ToVector3Shifted(); center.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                switch (cast.ability)
                {
                    case "NS_EarthWall":
                        if(earthVisual)DrawEarthWall(cast,now-cast.startTick);
                        break;
                    case "NS_EarthFist":
                        if(earthVisual)DrawEarthFist(cast,now-cast.startTick,now);
                        break;
                    case "NS_EarthFlowSurge":
                        if(earthVisual&&cast.earthAnimated){DrawEarthSurge(cast,now-cast.startTick);break;}
                        if (RockGraphic == null) break;
                        float erupt = Mathf.Clamp01((now - cast.startTick) / 60f);
                        for (int k = 0; k < cast.earthCells.Count; k++)
                        {
                            if (k % 2 != 0) continue;
                            float lift = Mathf.Sin(erupt * Mathf.PI) * (.3f + (k % 3) * .16f);
                            Vector3 earthPosition = cast.earthCells[k].ToVector3Shifted();
                            earthPosition.y = AltitudeLayer.MoteLow.AltitudeFor();
                            earthPosition.z += lift;
                            float size = (.58f + (k % 4) * .13f) * Mathf.Clamp01((cast.endTick - now) / 15f);
                            Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(size, size)), earthPosition,
                                Quaternion.AngleAxis(k * 41f, Vector3.up), RockGraphic.MatSingle, 0);
                        }
                        break;
                    case "NS_EarthBoulder":
                        if(earthVisual){DrawEarthBoulder(cast,now-cast.startTick);break;}
                        if (cast.impacted || RockGraphic == null) break;
                        float descent = Mathf.Clamp01((now - cast.startTick) / 60f);
                        Vector3 falling = center + Vector3.forward * (1f - descent) * 10f;
                        float boulderSize = 5f * CastRadius(cast, 4.5f) / 4.5f;
                        Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(boulderSize, boulderSize)), falling,
                            Quaternion.AngleAxis((now - cast.startTick) * 2.5f, Vector3.up), RockGraphic.MatSingle, 0);
                        break;
                    case "NS_EarthPrisonArt":
                        if(earthVisual&&cast.earthAnimated){DrawEarthPrison(cast,now-cast.startTick,now);break;}
                        if (RockGraphic == null) break;
                        for (int k = 0; k < 4; k++)
                        {
                            Vector3 offset = Vector3Utility.HorizontalVectorFromAngle(k * 90f + 45f) * .65f;
                            Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(.9f, 1.3f)), center + offset,
                                Quaternion.identity, RockGraphic.MatSingle, 0);
                        }
                        break;
                    case "NS_WaterPrisonArt":
                        Vector3 prisonCenter = cast.targetThing is Pawn prisonPawn && prisonPawn.Spawned && prisonPawn.Map == map
                            ? prisonPawn.DrawPos
                            : center;
                        WaterArtVisuals.DrawPrison(artDrawer, prisonCenter, now - cast.startTick, fade, now);
                        break;
                    case "NS_WaterVortex":
                        if (cast.caster?.Spawned != true || cast.caster.Map != map) break;
                        WaterArtVisuals.DrawVortex(artDrawer, cast.caster.DrawPos, CastRadius(cast, 3f), now - cast.startTick, fade, now);
                        break;
                    case "NS_WaterBullet":
                        if (cast.impacted) break;
                        center = cast.origin.ToVector3Shifted() + Direction(cast) * cast.progress;
                        WaterArtVisuals.DrawLegacyBullet(artDrawer, center, Direction(cast), now);
                        break;
                    case "NS_WaterWildWave":
                    case "NS_GreatWaterfall":
                        cast.curtain??=new WaterCurtainVisual();
                        float curtainFade=cast.impacted?Mathf.Clamp01((cast.endTick-now)/45f):1f;
                        cast.curtain.Draw(cast.waterCells,map,Direction(cast),curtainFade,now,
                            position=>DrawWaterAllowed(cast,position));
                        break;
                }
            }
            waterMeshes.Draw();
            artDrawer.Draw();
        }

        private void RemoveCast(int index){casts[index].curtain?.Clear();casts.RemoveAt(index);}
        public override void MapRemoved(){foreach(EarthWaterCast cast in casts)cast.curtain?.Clear();artDrawer.Dispose();base.MapRemoved();}
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref casts, "earthWaterArtCasts", LookMode.Deep);
            if (casts == null) casts = new List<EarthWaterCast>();
        }
    }

    public class EarthWaterCast : IExposable
    {
        internal object repelledBy;
        internal Vector3 boulderRepelOffset;
        internal int boulderRepelAge = -1;
        public NinjutsuCastSnapshot snapshot;
        public Pawn caster;
        public Thing targetThing;
        public string ability;
        public IntVec3 origin, target;
        public int startTick, endTick, volley;
        public float progress, radius;
        public float pressure = -1f;
        public ElementalWaveClip clip = new ElementalWaveClip();
        public bool impacted, amplified;
        public List<int> hitIds = new List<int>();
        public List<int> allowedIds = new List<int>();
        public List<IntVec3> earthCells = new List<IntVec3>();
        public List<IntVec3> earthPlan = new List<IntVec3>();
        public bool earthAnimated;
        public int earthNext,earthBreakTick=-1;
        public List<IntVec3> waterCells = new List<IntVec3>();
        public List<IntVec3> blockedWater = new List<IntVec3>();
        private HashSet<IntVec3> waterIndex;
        internal WaterCurtainVisual curtain;
        internal void RememberWater(IntVec3 cell)
        {if(waterIndex==null)waterIndex=new HashSet<IntVec3>(waterCells);if(waterIndex.Add(cell))waterCells.Add(cell);}
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_References.Look(ref targetThing, "targetThing");
            Scribe_Deep.Look(ref snapshot,"beastNinjutsuSnapshot");
            Scribe_Values.Look(ref ability, "ability");
            Scribe_Values.Look(ref origin, "origin");
            Scribe_Values.Look(ref target, "target");
            Scribe_Values.Look(ref startTick, "startTick");
            Scribe_Values.Look(ref endTick, "endTick");
            Scribe_Values.Look(ref volley, "volley");
            Scribe_Values.Look(ref progress, "progress");
            Scribe_Values.Look(ref pressure, "wavePressure", -1f);
            Scribe_Deep.Look(ref clip, "waveClip");
            if (clip == null) clip = new ElementalWaveClip();
            if (pressure < 0f && caster != null) pressure = ElementalPressure.Strength(caster, NatureUtility.NatureOf(ability));
            Scribe_Values.Look(ref radius, "radius");
            Scribe_Values.Look(ref impacted, "impacted");
            Scribe_Values.Look(ref amplified, "amplified");
            Scribe_Collections.Look(ref hitIds, "hitIds", LookMode.Value);
            Scribe_Collections.Look(ref allowedIds, "allowedIds", LookMode.Value);
            Scribe_Collections.Look(ref earthCells, "earthCells", LookMode.Value);
            Scribe_Collections.Look(ref earthPlan,"earthPlan221",LookMode.Value);
            Scribe_Values.Look(ref earthAnimated,"earthAnimated221");
            Scribe_Values.Look(ref earthNext,"earthNext221");
            Scribe_Values.Look(ref earthBreakTick,"earthBreakTick221",-1);
            Scribe_Values.Look(ref boulderRepelOffset, "boulderRepelOffset238");
            Scribe_Values.Look(ref boulderRepelAge, "boulderRepelAge238", -1);
            Scribe_Collections.Look(ref waterCells, "waterCells", LookMode.Value);
            Scribe_Collections.Look(ref blockedWater,"blockedWater",LookMode.Value);
            if(blockedWater==null)blockedWater=new List<IntVec3>();
            waterIndex=null;
            if (hitIds == null) hitIds = new List<int>();
            if (allowedIds == null) allowedIds = new List<int>();
            if (earthCells == null) earthCells = new List<IntVec3>();
            if (earthPlan == null) earthPlan = new List<IntVec3>();
            if (waterCells == null) waterCells = new List<IntVec3>();
        }
    }

    [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "ApplyMeleeDamageToTarget")]
    public static class EarthFistMeleePatch
    {
        public static void Postfix(Verb_MeleeAttackDamage __instance, LocalTargetInfo target, DamageWorker.DamageResult __result)
        {
            Pawn caster = __instance.CasterPawn;
            if (caster?.Spawned != true || target.Thing == null || __result == null || __result.totalDamageDealt <= 0f ||
                !EarthWaterArts.Has(caster, "NS_EarthFistArmor")) return;
            Thing victim = target.Thing;
            if(EarthPresentation.Enabled)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_EarthWaterArts>(caster.Map)).RecordEarthFistImpact(caster,target.Cell);
            if(victim.Destroyed)return;
            float damage = victim is Building wall && wall.def.passability == Traversability.Impassable && wall.MaxHitPoints <= 650 ?
                Mathf.Clamp(wall.MaxHitPoints * .35f, 36f, 120f) : 36f;
            FiveElementUtility.Hit(victim, caster, "NS_EarthFist", ChakraNature.Earth, DamageDefOf.Blunt, damage, .4f);
            FleckMaker.ThrowDustPuff(target.Cell, caster.Map, Mathf.Clamp(NinjutsuGrowth.EffectRadius(caster,"NS_EarthFist",1.6f),.7f,5f));
        }
    }
}

