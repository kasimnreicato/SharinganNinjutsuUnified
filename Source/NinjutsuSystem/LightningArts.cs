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
    /// <summary>Lightning arts share the layered ground-discharge animation used by 地走.</summary>
    public static class LightningArts
    {
        internal const float KirinMainDamage = 152f;
        internal const int KirinMainHits = 3;
        internal const float KirinFollowupDamage = 24f;

        internal static void KirinImpact(Thing target, Pawn caster, float factor, int volley)
        {
            if (target is Building)
            {
                Strike(target, caster, "NS_Kirin", 180f * factor, 360, true, .9f, volley);
                return;
            }
            // Separate lightning contacts distribute the burst over body parts.
            // Stop immediately when a target dies, despawns or leaves this map.
            for (int hit = 0; hit < KirinMainHits && target?.Spawned == true &&
                target.Map == caster?.Map && (!(target is Pawn pawn) || !pawn.Dead); hit++)
                Strike(target, caster, "NS_Kirin", KirinMainDamage / KirinMainHits * factor,
                    360, true, .9f, volley);
        }

        public static void Cast(Pawn caster, string ability, LocalTargetInfo target)
        {
            if (caster?.Spawned != true || !target.Cell.InBounds(caster.Map)) return;
            Map map = caster.Map;
            Thing victim = target.Thing ?? target.Cell.GetFirstPawn(map) as Thing ?? target.Cell.GetFirstBuilding(map);
            switch (ability)
            {
                case MapComponent_LightningArts.SpearId:
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(map)).BeginSpear(caster, target.Cell, victim);
                    break;
                case "NS_Raikiri": if(victim==null)AttackTargets214.EmptyImpact(caster,ability,target.Cell,60f,DamageDefOf.Burn);else Raikiri(caster, victim); break;
                case "NS_FourPillarBind": FourPillars(caster, target.Cell, victim); break;
                case "NS_FalseDarkness":
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(map)).BeginLightningFan(caster, target.Cell, victim);
                    break;
                case "NS_LightningFangs":
                    FiveElementUtility.AddStatus(caster, "NS_LightningFangsActive", 1800, 1f, caster);
                    EmitGroundDischarge(caster.DrawPos, map, 2.5f, true);
                    break;
                case "NS_Kirin":
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(map)).BeginKirin(caster, target.Cell, victim);
                    break;
                case "NS_LightningPulse":
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(map)).BeginPulse(caster, target.Cell, victim);
                    break;
            }
        }

        // Neutral wild animals can be struck; faction allies are protected from incidental area effects.
        internal static bool CanHit(Thing thing, Pawn caster, Thing explicitlyTargeted = null)
        {
            if (thing == null || thing == caster || thing.Destroyed || !thing.Spawned) return false;
            if (ShadowCloneNinjutsuSafety.Protects(caster, thing)) return false;
            if (thing == explicitlyTargeted) return true;
            Pawn pawn = thing as Pawn;
            return pawn != null && !pawn.Dead && (pawn.Faction == null || pawn.HostileTo(caster));
        }

        internal static bool Strike(Thing target, Pawn caster, string ability, float damage, int paralysisTicks,
            bool shutdown = false, float armorPen = .55f, int volley = 0)
        {
            if (target == null || target.Destroyed) return false;
            Map map = target.Map;
            Vector3 position = target.DrawPos;
            bool connected = FiveElementUtility.Hit(target, caster, ability, ChakraNature.Lightning,
                DamageDefOf.Burn, damage, armorPen, volley);
            if (map != null) Spark(position, map, 1.2f);
            if (connected && target is Pawn pawn && !pawn.Dead && !pawn.Destroyed)
            {
                FiveElementUtility.Paralyze(pawn, caster, paralysisTicks,
                    shutdown && pawn.RaceProps.IsMechanoid);
                pawn.stances?.stunner?.StunFor(Math.Min(60, paralysisTicks), caster, false);
            }
            return connected;
        }

        private static void Raikiri(Pawn caster, Thing victim)
        {
            if (victim == null || !victim.Spawned || victim.Map != caster.Map) return;
            IntVec3 impactCell = victim.Position;
            IntVec3 landing = GenAdj.CellsAdjacent8Way(victim)
                .Where(c => c.InBounds(caster.Map) && c.Walkable(caster.Map) &&
                    (c.GetFirstPawn(caster.Map) == null || c.GetFirstPawn(caster.Map) == caster))
                .OrderBy(c => c.DistanceToSquared(caster.Position)).DefaultIfEmpty(IntVec3.Invalid).First();
            if (!landing.IsValid) return;
            IntVec3 origin = caster.Position;
            DrawArc(origin.ToVector3Shifted(), landing.ToVector3Shifted(), caster.Map, 1.3f);
            caster.pather.StopDead();
            caster.Position = landing;
            caster.Notify_Teleported(false, true);
            EmitGroundDischarge(caster.DrawPos, caster.Map, 3.1f, true);
            float damage = 82f * (victim is Pawn mech && mech.RaceProps.IsMechanoid ? 2f : 1f);
            bool connected = FiveElementUtility.Hit(victim, caster, "NS_Raikiri", ChakraNature.Lightning,
                DamageDefOf.Cut, damage, .95f);
            if (connected && victim is Pawn pawn && !pawn.Dead && !pawn.Destroyed)
            {
                FiveElementUtility.Paralyze(pawn, caster, 300, false);
                pawn.stances?.stunner?.StunFor(90, caster, false);
            }
            int volley=LightningBatteryCharging.Volley(caster);
            var direct=new[] {victim};
            bool wet=GenSight.PointsOnLineOfSight(origin,landing).Any(cell=>
                TryWaterContact(caster,"NS_Raikiri",cell,direct,18f,120,volley));
            ConductAtImpact(caster,"NS_Raikiri",impactCell,victim,18f,120,volley,!wet);
        }

        private static void FourPillars(Pawn caster, IntVec3 center, Thing explicitTarget)
        {
            Map map = caster.Map;
            ThingDef fenceDef = DefDatabase<ThingDef>.GetNamedSilentFail("NS_LightningPillarFence");
            if (fenceDef == null) return;
            int volley = LightningBatteryCharging.Volley(caster);
            float factor = MasteryUtility.RangeFactor(caster, "NS_FourPillarBind");
            float captureRadius = 3.1f * factor;
            int edge = Mathf.Max(4, Mathf.RoundToInt(4f * factor));
            // Capture and fence geometry are frozen together for the lifetime of this cast.
            // Existing solid walls remain intact.
            HashSet<IntVec3> boundary = new HashSet<IntVec3>();
            for (int offset = -edge; offset <= edge; offset++)
            {
                boundary.Add(center + new IntVec3(offset, 0, edge));
                boundary.Add(center + new IntVec3(offset, 0, -edge));
                boundary.Add(center + new IntVec3(edge, 0, offset));
                boundary.Add(center + new IntVec3(-edge, 0, offset));
            }
            List<LightningCaptive> captives = new List<LightningCaptive>();
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.Where(p =>
                p.Position.DistanceTo(center) <= captureRadius && CanHit(p, caster, explicitTarget)).ToList())
            {
                if (Strike(pawn, caster, "NS_FourPillarBind", 8f, 120, false, .4f, volley) &&
                    pawn.Spawned && !pawn.Dead)
                    captives.Add(new LightningCaptive { pawn = pawn, lastInside = pawn.Position });
            }
            bool waterContact=false;
            foreach (IntVec3 cell in boundary)
            {
                if (!cell.InBounds(map)) continue;
                Spark(cell.ToVector3Shifted(), map, 1f);
                if (cell.GetEdifice(map) != null || cell.GetFirstPawn(map) != null || !cell.Walkable(map)) continue;
                Building_LightningPillarFence fence = (Building_LightningPillarFence)ThingMaker.MakeThing(fenceDef);
                fence.Set(caster, center, 720, volley, edge, 3.8f * factor);
                GenSpawn.Spawn(fence, cell, map, WipeMode.Vanish);
                if(!waterContact)waterContact=TryWaterContact(caster,"NS_FourPillarBind",cell,
                    captives.Select(c=>c.pawn),8f,100,volley);
            }
            if(!waterContact)TryWaterContact(caster,"NS_FourPillarBind",center,captives.Select(c=>c.pawn),8f,100,volley);
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(map)).BeginCage(caster, center, captives, volley, edge, captureRadius);
        }

        internal const float FalseDarknessConeDot = .82f;

        internal static float FalseDarknessLength(Pawn caster, IntVec3 destination)
        {
            if (caster == null) return 0f;
            const string abilityId = "NS_FalseDarkness";
            float range = NinjutsuRangeUtility.Current(caster, abilityId);
            return Mathf.Min(caster.Position.DistanceTo(destination), Mathf.Max(0f, range));
        }

        internal static void FangsHit(Pawn caster, Thing victim)
        {
            if (caster?.Spawned != true || victim == null || victim.Destroyed || !victim.Spawned ||
                caster.Map != victim.Map) return;
            int volley = LightningBatteryCharging.Volley(caster);
            Strike(victim, caster, "NS_LightningFangs", 23f, 150, false, .6f, volley);
            if (victim.Destroyed || !victim.Spawned) return;
            DrawArc(caster.DrawPos, victim.DrawPos, caster.Map, 1.2f);
            Vector3 direction = (victim.Position - caster.Position).ToVector3();
            if (direction.sqrMagnitude < .01f) return;
            direction.Normalize();
            HashSet<Thing> hit = new HashSet<Thing> { victim };
            List<IntVec3> metal = new List<IntVec3>();
            float radius = NinjutsuGrowth.EffectRadius(caster,"NS_LightningFangs",7f);
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(caster.Position, radius, false))
            {
                if (!cell.InBounds(caster.Map)) continue;
                Vector3 offset = (cell - caster.Position).ToVector3();
                if (Vector3.Dot(offset.normalized, direction) < .82f) continue;
                if (!ElementalPressure.Touch(caster, ChakraNature.Lightning, cell, caster.Map, 60)) continue;
                if (FiveElementUtility.IsMetal(cell, caster.Map) && !FiveElementUtility.IsConductiveWater(cell,caster.Map)) metal.Add(cell);
                foreach (Pawn pawn in cell.GetThingList(caster.Map).OfType<Pawn>().ToList())
                    if (CanHit(pawn, caster) && hit.Add(pawn))
                    {
                        DrawArc(caster.DrawPos, pawn.DrawPos, caster.Map, .6f);
                        Strike(pawn, caster, "NS_LightningFangs", 11f, 90, false, .45f, volley);
                    }
            }
            Conduct(caster, "NS_LightningFangs", metal, hit, 8f, 90, volley, 80, false);
            foreach(IntVec3 cell in GenSight.PointsOnLineOfSight(caster.Position,victim.Position))
                if(TryWaterContact(caster,"NS_LightningFangs",cell,hit,8f,90,volley))break;
        }

        internal static void ConductAtImpact(Pawn caster, string ability, IntVec3 origin, Thing directTarget,
            float damage, int paralysisTicks, int volley, bool allowWater=true)
        {
            if (caster?.Spawned != true || !origin.InBounds(caster.Map)) return;
            HashSet<Thing> struck = new HashSet<Thing>();
            if (directTarget != null) struck.Add(directTarget);
            if(allowWater)TryWaterContact(caster,ability,origin,struck,damage,paralysisTicks,volley,ability=="NS_Kirin");
            List<IntVec3> seeds = GenRadial.RadialCellsAround(origin, 1.45f, true)
                .Where(c => c.InBounds(caster.Map) && FiveElementUtility.IsMetal(c,caster.Map) &&
                    !FiveElementUtility.IsConductiveWater(c,caster.Map)).ToList();
            if(seeds.Count==0)return;
            Conduct(caster, ability, seeds, struck, damage, paralysisTicks, volley, 180, ability == "NS_Kirin");
        }

        internal static void Conduct(Pawn caster, string ability, IEnumerable<IntVec3> seeds,
            HashSet<Thing> struck, float damage, int paralyzeTicks, int volley, int maxCells, bool affectBuildings)
        {
            if (caster?.Spawned != true) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningConduction>(caster.Map)).Begin(caster,ability,seeds,
                struck,damage,paralyzeTicks,volley,maxCells,affectBuildings);
        }

        internal static int Level(Pawn caster, string ability) =>
            Mathf.Clamp(NinjutsuCastLevel.Level(caster, ability), 1, 8);

        internal static bool TryWaterContact(Pawn caster, string ability, IntVec3 cell, IEnumerable<Thing> struck,
            float damage, int paralysis, int volley, bool affectBuildings = false)
        {
            Map map = caster?.Map;
            if (map == null || !cell.InBounds(map) || !FiveElementUtility.IsConductiveWater(cell,map) ||
                !ElementalPressure.Touch(caster,ChakraNature.Lightning,cell,map,60)) return false;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningConduction>(map)).Begin(caster,ability,new[] {cell},struck,
                damage,paralysis,volley,256,affectBuildings,2+Level(caster,ability));
            return true;
        }

        internal static bool IsMetalBuilding(Thing thing)
        {
            if (!(thing is Building)) return false;
            if (thing.Stuff != null) return thing.Stuff.stuffProps?.categories?.Contains(StuffCategoryDefOf.Metallic) == true;
            return thing.def.costList?.Any(c => c.thingDef.stuffProps?.categories?.Contains(StuffCategoryDefOf.Metallic) == true) == true;
        }

        internal static void Spark(Vector3 position, Map map, float scale)
        {
            if (map == null || !position.ToIntVec3().InBounds(map)) return;
            EmitGroundDischarge(position, map, scale, false);
        }

        // Same stock fleck layers and relative scales as the approved 地走 animation.
        internal static void EmitGroundDischarge(Vector3 position, Map map, float scale, bool flash)
        {
            if (map == null || !position.ToIntVec3().InBounds(map)) return;
            FleckDef glow = DefDatabase<FleckDef>.GetNamedSilentFail("LightningGlow");
            FleckDef electric = DefDatabase<FleckDef>.GetNamedSilentFail("ElectricalSpark");
            FleckDef sparkFlash = DefDatabase<FleckDef>.GetNamedSilentFail("SparkFlash");
            FleckDef explosion = DefDatabase<FleckDef>.GetNamedSilentFail("ExplosionFlash");
            if (glow != null) FleckMaker.Static(position, map, glow, scale);
            if (electric != null)
            {
                FleckCreationData electricity = FleckMaker.GetDataStatic(position, map, electric, scale * .8f);
                electricity.rotation = Rand.Range(0f, 360f);
                map.flecks.CreateFleck(electricity);
            }
            if (flash && sparkFlash != null) FleckMaker.Static(position, map, sparkFlash, scale * .7f);
            if (flash && explosion != null) FleckMaker.Static(position, map, explosion, scale * .35f);
            FleckMaker.ThrowMicroSparks(position, map);
        }

        internal static void DrawArc(Vector3 origin, Vector3 destination, Map map, float scale)
        {
            if (map == null) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_LightningArts>(map)).ScheduleArc(origin, destination, scale);
        }

        internal static void NativeBolt(IntVec3 cell, Map map)
        {
            if (!cell.InBounds(map)) return;
            // Vanilla LightningStrike also starts an unfiltered flame explosion.
            // This weather event preserves its mesh/flash/sound while our own hit helper controls damage.
            map.weatherManager.eventHandler.AddEvent(new WeatherEvent_NinjutsuLightning(map, cell));
        }
    }

    [StaticConstructorOnStartup]
    public sealed class WeatherEvent_NinjutsuLightning : WeatherEvent_LightningFlash
    {
        private readonly IntVec3 position;
        private readonly Mesh bolt;
        private static readonly Material LightningMaterial = MatLoader.LoadMat("Weather/LightningBolt");
        public WeatherEvent_NinjutsuLightning(Map map, IntVec3 position) : base(map)
        { this.position = position; bolt = LightningBoltMeshPool.RandomBoltMesh; }
        public override void FireEvent()
        {
            base.FireEvent();
            SoundDefOf.Thunder_OnMap.PlayOneShot(SoundInfo.InMap(new TargetInfo(position, map)));
            LightningArts.Spark(position.ToVector3Shifted(), map, 2.5f);
        }
        public override void WeatherEventDraw() => Graphics.DrawMesh(bolt,
            position.ToVector3ShiftedWithAltitude(AltitudeLayer.Weather), Quaternion.identity,
            FadedMaterialPool.FadedVersionOf(LightningMaterial, LightningBrightness), 0);
    }

    /// <summary>Saving preserves flying pulse balls, active cages and the remaining Kirin strikes.</summary>
    [StaticConstructorOnStartup]
    public sealed partial class MapComponent_LightningArts : MapComponent
    {
        private List<LightningPulseFlight> pulses = new List<LightningPulseFlight>();
        private List<LightningCage> cages = new List<LightningCage>();
        private List<KirinStorm> storms = new List<KirinStorm>();
        private List<LightningGroundNode> groundNodes = new List<LightningGroundNode>();
        private static Material pulseMaterial;
        public MapComponent_LightningArts(Map map) : base(map) { }
        public bool InFlight(Pawn pawn) => pulses.Any(p => p.caster == pawn) || storms.Any(s => s.caster == pawn) ||
            spears.Any(s=>s.caster==pawn) || fans.Any(f=>f.caster==pawn);
        public bool AreaActive(Pawn pawn) => storms.Any(s => s.caster == pawn) || cages.Any(c => c.caster == pawn && c.remaining > 0);

        public void BeginPulse(Pawn caster, IntVec3 destination, Thing target)
        {
            LightningArts.EmitGroundDischarge(caster.DrawPos, map, 2.2f, true);
            pulses.Add(new LightningPulseFlight
            {
                caster = caster, target = target, origin = caster.DrawPos, destination = destination,
                snapshot=BeastNinjutsuBoost.Capture(caster,"NS_LightningPulse"),
                totalTicks = Mathf.Max(3, Mathf.CeilToInt(caster.Position.DistanceTo(destination) / 1.8f)),
                volley = LightningBatteryCharging.Volley(caster)
            });
        }

        public void BeginCage(Pawn caster, IntVec3 center, List<LightningCaptive> captives, int volley,
            int boundaryDistance = 4, float captureRadius = 3.1f) =>
            cages.Add(new LightningCage { caster = caster, center = center, captives = captives,
                snapshot=BeastNinjutsuBoost.Capture(caster,"NS_FourPillarBind"),
                remaining = 720, volley = volley, boundaryDistance = boundaryDistance, captureRadius = captureRadius });

        public void ScheduleNode(Vector3 position, float scale, int delay = 0, bool flash = false, float rotation = 0f)
        {
            if (!position.ToIntVec3().InBounds(map) || groundNodes.Count >= 1800) return;
            groundNodes.Add(new LightningGroundNode
            {
                position = position, scale = scale, flash = flash, rotation = rotation,
                spawnTick = Find.TickManager.TicksGame + Math.Max(0, delay)
            });
        }

        public void ScheduleArc(Vector3 origin, Vector3 destination, float scale)
        {
            if (Visuals215.VfxMod.ActiveAtStartup)
            {
                QueueLightningArc(origin,destination,scale);
                return;
            }
            Vector3 direction = destination - origin;
            direction.y = 0f;
            float distance = direction.magnitude;
            if (distance < .05f) return;
            Vector3 side = Vector3.Cross(direction.normalized, Vector3.up);
            float rotation = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            int count = Mathf.Clamp(Mathf.CeilToInt(distance * 1.5f), 1, 90);
            for (int i = 0; i <= count; i++)
            {
                Vector3 point = Vector3.Lerp(origin, destination, i / (float)count) +
                    side * Mathf.Sin(i * 2.35f) * .22f;
                int delay = Math.Min(i, 24); // Ground discharge visibly advances, without a late floating glow trail.
                ScheduleNode(point, Mathf.Max(.75f, scale * 1.55f), delay, i % 3 == 0, rotation);
                if (i % 4 == 0)
                {
                    Vector3 branch = point + side * (i % 8 == 0 ? .65f : -.65f);
                    ScheduleNode(branch, Mathf.Max(.55f, scale * .9f), delay + 2, false, rotation + 65f);
                }
            }
        }

        public void BeginKirin(Pawn caster, IntVec3 center, Thing explicitTarget)
        {
            LightningArts.NativeBolt(center, map);
            float radius = NinjutsuGrowth.EffectRadius(caster,"NS_Kirin",9f)*(RainLightning.Raining(map)?1.2f:1f);
            float weather = RainLightning.Power(map);
            int volley = LightningBatteryCharging.Volley(caster);
            HashSet<Thing> struck = new HashSet<Thing>();
            List<IntVec3> metal = new List<IntVec3>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map)) continue;
                if (FiveElementUtility.IsMetal(cell, map) && !FiveElementUtility.IsConductiveWater(cell,map)) metal.Add(cell);
                    if (Rand.Chance(.35f)) ScheduleNode(cell.ToVector3Shifted(), 2.15f,
                    Mathf.RoundToInt(cell.DistanceTo(center) * 2f), true);
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    bool building = thing is Building && thing.def.useHitPoints;
                    if ((!LightningArts.CanHit(thing, caster, explicitTarget) && !building) || !struck.Add(thing)) continue;
                    float falloff = Mathf.Lerp(1f, .65f, cell.DistanceTo(center) / radius);
                    LightningArts.KirinImpact(thing, caster, weather * falloff, volley);
                }
            }
            LightningArts.Conduct(caster, "NS_Kirin", metal, struck, 34f * weather, 300, volley, 650, true);
            LightningArts.TryWaterContact(caster,"NS_Kirin",center,struck,34f*weather,300,volley,true);
            for (int spoke = 0; spoke < 12; spoke++)
            {
                Vector3 end = center.ToVector3Shifted() + Vector3Utility.HorizontalVectorFromAngle(spoke * 30f) * radius;
                ScheduleArc(center.ToVector3Shifted(), end, 1.4f);
            }
            storms.Add(new KirinStorm
            {
                caster = caster, center = center, explicitTarget = explicitTarget, radius = radius,
                snapshot=BeastNinjutsuBoost.Capture(caster,"NS_Kirin"),
                weatherFactor = weather, volley = volley, remaining = 30,
                strikesLeft = LightningArts.Level(caster,"NS_Kirin")+(RainLightning.Raining(map)?2:0)
            });
        }

        public override void MapComponentTick()
        {
            base.MapComponentTick();
            TickSpears();
            TickLightningFans();
            if (arcs.Count>0)
            {
                int now=Find.TickManager.TicksGame;
                for(int i=arcs.Count-1;i>=0;i--)if(arcs[i].Expired(now))arcs.RemoveAt(i);
            }
            TickPulses();
            TickCages();
            TickStorms();
            TickGroundDischarges();
        }

        private void TickGroundDischarges()
        {
            if(groundNodes.Count==0)return;
            int now = Find.TickManager.TicksGame;
            FleckDef spark = DefDatabase<FleckDef>.GetNamedSilentFail("ElectricalSpark");
            for (int i = groundNodes.Count - 1; i >= 0; i--)
            {
                LightningGroundNode node = groundNodes[i];
                if (node.spawnTick > now) continue;
                groundNodes.RemoveAt(i);
                if (!node.position.ToIntVec3().InBounds(map)) continue;
                if(node.waterCaster!=null)
                {
                    using var scope=BeastNinjutsuBoost.Enter(node.waterCaster,"NS_GroundLightning",node.snapshot);
                    LightningArts.TryWaterContact(node.waterCaster,"NS_GroundLightning",node.position.ToIntVec3(),
                        null,18f,120,node.volley);
                }
                LightningArts.EmitGroundDischarge(node.position, map, node.scale, node.flash);
                if (spark == null) continue;
                FleckCreationData strand = FleckMaker.GetDataStatic(node.position, map, spark, 1f);
                strand.rotation = node.rotation;
                strand.exactScale = new Vector3(node.scale * .5f, 1f, node.scale * 1.5f);
                map.flecks.CreateFleck(strand);
            }
        }

        private void TickPulses()
        {
            for (int index = pulses.Count - 1; index >= 0; index--)
            {
                LightningPulseFlight pulse = pulses[index];
                using var boostScope=BeastNinjutsuBoost.Enter(pulse.caster,"NS_LightningPulse",pulse.snapshot);
                if (pulse.caster == null || pulse.caster.Destroyed) { pulses.RemoveAt(index); continue; }
                Vector3 oldPosition = pulse.CurrentPosition;
                pulse.elapsed++;
                Vector3 current = pulse.CurrentPosition;
                IntVec3 cell = current.ToIntVec3();
                if (!cell.InBounds(map)) { pulses.RemoveAt(index); continue; }
                LightningArts.EmitGroundDischarge(current, map, 1.8f, pulse.elapsed % 3 == 0);
                ScheduleArc(oldPosition, current, .8f);
                Thing impact = null;
                IntVec3 impactCell = cell;
                int steps = Mathf.Max(1, Mathf.CeilToInt((current - oldPosition).magnitude * 2f));
                for (int step = 1; step <= steps && impact == null; step++)
                {
                    IntVec3 segment = Vector3.Lerp(oldPosition, current, step / (float)steps).ToIntVec3();
                    if (!segment.InBounds(map)) break;
                    Pawn pawn = segment.GetFirstPawn(map);
                    if (LightningArts.CanHit(pawn, pulse.caster, pulse.target)) { impact = pawn; impactCell = segment; }
                    Building wall = segment.GetEdifice(map);
                    if (wall != null && wall.def.fillPercent >= .9f) { impact = wall; impactCell = segment; }
                    else if(!pulse.contactedWater) pulse.contactedWater=LightningArts.TryWaterContact(pulse.caster,
                        "NS_LightningPulse",segment,new[] {impact},16f,120,pulse.volley);
                }
                if (impact == null && pulse.elapsed < pulse.totalTicks) continue;
                impact = impact ?? (pulse.target?.Spawned == true && pulse.target.Map == map &&
                    pulse.target.Position.DistanceTo(cell) <= 1.9f ? pulse.target : cell.GetFirstPawn(map) as Thing ?? cell.GetThingList(map).FirstOrDefault(LightningBatteryCharging.IsBattery));
                if (impact is Pawn && !LightningArts.CanHit(impact, pulse.caster, pulse.target)) impact = null;
                bool connected = impact != null && LightningArts.Strike(impact, pulse.caster, "NS_LightningPulse",
                    44f, 240, true, .65f, pulse.volley);
                if(impact is Building && impact.Destroyed && pulse.elapsed<pulse.totalTicks)
                {LightningArts.EmitGroundDischarge(impactCell.ToVector3Shifted(),map,1.6f,true);continue;}
                // An empty conductive landing still carries the discharge.
                if (connected || (impact == null && ElementalPressure.Touch(pulse.caster,
                    ChakraNature.Lightning, impactCell, map, 60)))
                    LightningArts.ConductAtImpact(pulse.caster, "NS_LightningPulse", impactCell,
                        connected ? impact : null, 16f, 120, pulse.volley,!pulse.contactedWater);
                LightningArts.EmitGroundDischarge(current, map, 3.1f, true);
                for (int branch = 0; branch < 6; branch++)
                    ScheduleArc(current, current + Vector3Utility.HorizontalVectorFromAngle(branch * 60f) * 2f, .75f);
                pulses.RemoveAt(index);
            }
        }

        private void TickCages()
        {
            for (int index = cages.Count - 1; index >= 0; index--)
            {
                LightningCage cage = cages[index];
                using var boostScope=BeastNinjutsuBoost.Enter(cage.caster,"NS_FourPillarBind",cage.snapshot);
                if (--cage.remaining <= 0 || cage.caster == null || cage.caster.Destroyed)
                { cages.RemoveAt(index); continue; }
                int edge = Mathf.Max(4, cage.boundaryDistance);
                if (cage.remaining % 12 == 0)
                {
                    Vector3[] corners =
                    {
                        (cage.center + new IntVec3(-edge, 0, -edge)).ToVector3Shifted(),
                        (cage.center + new IntVec3(-edge, 0, edge)).ToVector3Shifted(),
                        (cage.center + new IntVec3(edge, 0, edge)).ToVector3Shifted(),
                        (cage.center + new IntVec3(edge, 0, -edge)).ToVector3Shifted()
                    };
                    for (int side = 0; side < 4; side++)
                    {
                        IntVec3 cornerCell = corners[side].ToIntVec3();
                        Building_LightningPillarFence corner = cornerCell.InBounds(map)
                            ? cornerCell.GetEdifice(map) as Building_LightningPillarFence : null;
                        if (corner?.BelongsTo(cage.caster, cage.center) == true)
                            LightningArts.EmitGroundDischarge(corners[side], map, 2.4f, true);
                        int segments = edge * 2;
                        for (int step = 0; step < segments; step++)
                        {
                            Vector3 start = Vector3.Lerp(corners[side], corners[(side + 1) % 4], step / (float)segments);
                            Vector3 end = Vector3.Lerp(corners[side], corners[(side + 1) % 4], (step + 1) / (float)segments);
                            IntVec3 first = start.ToIntVec3(), last = end.ToIntVec3();
                            Building_LightningPillarFence firstFence = first.InBounds(map)
                                ? first.GetEdifice(map) as Building_LightningPillarFence : null;
                            Building_LightningPillarFence lastFence = last.InBounds(map)
                                ? last.GetEdifice(map) as Building_LightningPillarFence : null;
                            if (firstFence?.BelongsTo(cage.caster, cage.center) == true &&
                                lastFence?.BelongsTo(cage.caster, cage.center) == true)
                                ScheduleArc(start, end, 1.05f);
                        }
                    }
                }
                foreach (LightningCaptive captive in cage.captives.ToList())
                {
                    Pawn pawn = captive.pawn;
                    if (pawn?.Spawned != true || pawn.Map != map || pawn.Dead)
                    { cage.captives.Remove(captive); continue; }
                    int dx = Math.Abs(pawn.Position.x - cage.center.x);
                    int dz = Math.Abs(pawn.Position.z - cage.center.z);
                    // A knockback or skip cannot step across intact electric fences.
                    if (dx >= edge || dz >= edge)
                    {
                        IntVec3 boundary = cage.center + new IntVec3(
                            Mathf.Clamp(pawn.Position.x - cage.center.x, -edge, edge), 0,
                            Mathf.Clamp(pawn.Position.z - cage.center.z, -edge, edge));
                        Building_LightningPillarFence fence = boundary.InBounds(map)
                            ? boundary.GetEdifice(map) as Building_LightningPillarFence : null;
                        if (fence == null || !fence.BelongsTo(cage.caster, cage.center))
                        { cage.captives.Remove(captive); continue; }
                        if (captive.lastInside.InBounds(map) && captive.lastInside.Walkable(map) &&
                            captive.lastInside.GetFirstPawn(map) == null)
                        { pawn.pather.StopDead(); pawn.Position = captive.lastInside; pawn.Notify_Teleported(false, true); }
                    }
                    else captive.lastInside = pawn.Position;
                    bool touching = dx >= edge - 1 || dz >= edge - 1;
                    if (cage.remaining % 30 != 0 || !touching) continue;
                    if (LightningArts.Strike(pawn, cage.caster, "NS_FourPillarBind", 4f, 75, false, .4f, cage.volley))
                    {
                        HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
                        if (chakra != null) chakra.chakra = Mathf.Max(0f, chakra.chakra - 5f);
                        LightningArts.ConductAtImpact(cage.caster, "NS_FourPillarBind", pawn.Position,
                            pawn, 2.5f, 60, cage.volley,false);
                    }
                }
            }
        }

        private void TickStorms()
        {
            for (int index = storms.Count - 1; index >= 0; index--)
            {
                KirinStorm storm = storms[index];
                using var boostScope=BeastNinjutsuBoost.Enter(storm.caster,"NS_Kirin",storm.snapshot);
                if (storm.strikesLeft <= 0 || storm.caster == null || storm.caster.Destroyed)
                { storms.RemoveAt(index); continue; }
                if (--storm.remaining > 0) continue;
                storm.remaining=16;
                storm.strikesLeft--;
                IntVec3 cell = storm.center + GenRadial.RadialPattern[Rand.Range(0,
                    GenRadial.NumCellsInRadius(storm.radius))];
                if (!cell.InBounds(map)) cell=storm.center;
                LightningArts.NativeBolt(cell, map);
                ScheduleArc(storm.center.ToVector3Shifted(), cell.ToVector3Shifted(), 1.3f);
                var struck=map.mapPawns.AllPawnsSpawned.Where(p => p.Position.DistanceTo(cell) <= 2.2f &&
                    LightningArts.CanHit(p, storm.caster, storm.explicitTarget)).ToList();
                foreach (Pawn pawn in struck)
                    LightningArts.Strike(pawn, storm.caster, "NS_Kirin", LightningArts.KirinFollowupDamage * storm.weatherFactor, 210,
                        true, .65f, storm.volley);
                LightningArts.TryWaterContact(storm.caster,"NS_Kirin",cell,struck,19f*storm.weatherFactor,180,storm.volley,true);
            }
        }

        public override void MapComponentDraw()
        {
            base.MapComponentDraw();
            if (Find.CurrentMap != map) return;
            if (spears.Count > 0) DrawSpears();
            if (arcs.Count > 0) DrawLightningArcs();
            if (pulses.Count == 0) return;
            if (pulseMaterial == null)
                pulseMaterial = MaterialPool.MatFrom("Things/Mote/ElectricalSpark", ShaderDatabase.Transparent,
                    new Color(.7f, .85f, 1f, 1f));
            foreach (LightningPulseFlight pulse in pulses)
            {
                Vector3 position = pulse.CurrentPosition;
                position.y = AltitudeLayer.MoteOverhead.AltitudeFor();
                Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(2.1f, 2.1f)), position,
                    Quaternion.AngleAxis(pulse.elapsed * 31f, Vector3.up),
                    pulseMaterial, 0);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref pulses, "lightningPulseFlights", LookMode.Deep);
            Scribe_Collections.Look(ref cages, "lightningPillarCages", LookMode.Deep);
            Scribe_Collections.Look(ref storms, "kirinStorms", LookMode.Deep);
            Scribe_Collections.Look(ref groundNodes, "lightningGroundDischarges", LookMode.Deep);
            Scribe_Collections.Look(ref spears, "lightningSpearCasts", LookMode.Deep);
            Scribe_Collections.Look(ref fans, "lightningFanCasts", LookMode.Deep);
            if (pulses == null) pulses = new List<LightningPulseFlight>();
            if (cages == null) cages = new List<LightningCage>();
            if (storms == null) storms = new List<KirinStorm>();
            if (groundNodes == null) groundNodes = new List<LightningGroundNode>();
            if (spears == null) spears = new List<LightningSpearCast>();
            if (fans == null) fans = new List<LightningFanCast>();
        }
    }

    public sealed class Building_LightningPillarFence : Building
    {
        private Pawn caster;
        private IntVec3 center;
        private int remaining = 720;
        private int volley;
        private int boundaryDistance = 4;
        private float innerDamageRadius = 3.8f;
        public void Set(Pawn caster, IntVec3 center, int ticks, int volley,
            int boundaryDistance = 4, float innerDamageRadius = 3.8f)
        { this.caster = caster; this.center = center; remaining = ticks; this.volley = volley;
            this.boundaryDistance = boundaryDistance; this.innerDamageRadius = innerDamageRadius; }
        public bool BelongsTo(Pawn source, IntVec3 origin) => caster == source && center == origin;
        protected override void Tick()
        {
            base.Tick();
            if (--remaining <= 0) { Destroy(DestroyMode.Vanish); return; }
            if (remaining % 8 == thingIDNumber % 8)
                LightningArts.EmitGroundDischarge(DrawPos, Map, 1.35f, remaining % 24 == thingIDNumber % 24);
            if (remaining % 30 != thingIDNumber % 30 || caster == null || caster.Destroyed) return;
            foreach (Pawn pawn in GenRadial.RadialCellsAround(Position, 1.1f, true)
                .Where(c => c.InBounds(Map)).SelectMany(c => c.GetThingList(Map).OfType<Pawn>()).Distinct().ToList())
            {
                // Inner-boundary damage is handled once by the cage; this covers enemies touching from outside.
                if (pawn.Position.DistanceTo(center) < innerDamageRadius || !LightningArts.CanHit(pawn, caster)) continue;
                if (LightningArts.Strike(pawn, caster, "NS_FourPillarBind", 3f, 75, false, .4f, volley))
                {
                    HediffComp_Chakra chakra = ChakraUtility.Comp(pawn);
                    if (chakra != null) chakra.chakra = Mathf.Max(0f, chakra.chakra - 2f);
                    LightningArts.ConductAtImpact(caster, "NS_FourPillarBind", pawn.Position,
                        pawn, 2f, 60, volley,false);
                }
            }
        }
        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            float pulse = 1f + .1f * Mathf.Sin(Find.TickManager.TicksGame * .28f + thingIDNumber);
            bool corner = Math.Abs(Position.x - center.x) == boundaryDistance && Math.Abs(Position.z - center.z) == boundaryDistance;
            Graphics.DrawMesh(MeshPool.GridPlane(new Vector2(1.1f, corner ? 2.6f : 1.7f) * pulse), drawLoc,
                Quaternion.AngleAxis((thingIDNumber % 2) * 90f, Vector3.up), Graphic.MatSingle, 0);
        }
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref caster, "lightningFenceCaster");
            Scribe_Values.Look(ref center, "lightningFenceCenter");
            Scribe_Values.Look(ref remaining, "lightningFenceRemaining", 720);
            Scribe_Values.Look(ref volley, "lightningFenceVolley");
            Scribe_Values.Look(ref boundaryDistance, "lightningFenceBoundaryDistance", 4);
            Scribe_Values.Look(ref innerDamageRadius, "lightningFenceInnerDamageRadius", 3.8f);
        }
    }

    public sealed class HediffCompProperties_LightningFangsVisual : HediffCompProperties
    {
        public HediffCompProperties_LightningFangsVisual() => compClass = typeof(HediffComp_LightningFangsVisual);
    }
    public sealed class HediffComp_LightningFangsVisual : HediffComp
    {
        public override void CompPostTick(ref float severityAdjustment)
        {
            base.CompPostTick(ref severityAdjustment);
            Pawn pawn = parent.pawn;
            if (pawn?.Spawned != true || Find.TickManager.TicksGame % 4 != pawn.thingIDNumber % 4) return;
            Vector3 hand = pawn.DrawPos + pawn.Rotation.FacingCell.ToVector3() * .4f;
            LightningArts.EmitGroundDischarge(hand, pawn.Map, 1.05f,
                Find.TickManager.TicksGame % 12 == pawn.thingIDNumber % 12);
            LightningArts.DrawArc(hand - pawn.Rotation.FacingCell.ToVector3() * .3f,
                hand + pawn.Rotation.FacingCell.ToVector3() * .55f, pawn.Map, .65f);
        }
    }

    public sealed class LightningGroundNode : IExposable
    {
        public Vector3 position;
        public float scale;
        public float rotation;
        public bool flash;
        public int spawnTick;
        public Pawn waterCaster;
        public NinjutsuCastSnapshot snapshot;
        public int volley;
        public void ExposeData()
        {
            Scribe_References.Look(ref waterCaster,"waterCaster");
            Scribe_Deep.Look(ref snapshot,"snapshot");
            Scribe_Values.Look(ref volley,"volley");
            Scribe_Values.Look(ref position, "position"); Scribe_Values.Look(ref scale, "scale");
            Scribe_Values.Look(ref rotation, "rotation"); Scribe_Values.Look(ref flash, "flash");
            Scribe_Values.Look(ref spawnTick, "spawnTick");
        }
    }

    public sealed class LightningCaptive : IExposable
    {
        public Pawn pawn;
        public IntVec3 lastInside;
        public void ExposeData()
        { Scribe_References.Look(ref pawn, "pawn"); Scribe_Values.Look(ref lastInside, "lastInside"); }
    }
    public sealed class LightningCage : IExposable
    {
        public NinjutsuCastSnapshot snapshot;
        public Pawn caster;
        public IntVec3 center;
        public List<LightningCaptive> captives = new List<LightningCaptive>();
        public int remaining;
        public int volley;
        public int boundaryDistance = 4;
        public float captureRadius = 3.1f;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster"); Scribe_Values.Look(ref center, "center");
            Scribe_Collections.Look(ref captives, "captives", LookMode.Deep);
            Scribe_Deep.Look(ref snapshot,"beastNinjutsuSnapshot");
            Scribe_Values.Look(ref remaining, "remaining"); Scribe_Values.Look(ref volley, "volley");
            Scribe_Values.Look(ref boundaryDistance, "boundaryDistance", 4);
            Scribe_Values.Look(ref captureRadius, "captureRadius", 3.1f);
            if (captives == null) captives = new List<LightningCaptive>();
        }
    }
    public sealed class LightningPulseFlight : IExposable
    {
        internal object repelledBy;
        public NinjutsuCastSnapshot snapshot;
        public Pawn caster;
        public Thing target;
        public Vector3 origin;
        public IntVec3 destination;
        public int elapsed;
        public int totalTicks;
        public int volley;
        public Vector3 CurrentPosition => Vector3.Lerp(origin, destination.ToVector3Shifted(),
            Mathf.Clamp01(elapsed / (float)Mathf.Max(1, totalTicks)));
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster"); Scribe_References.Look(ref target, "target");
            Scribe_Deep.Look(ref snapshot,"beastNinjutsuSnapshot");
            Scribe_Values.Look(ref origin, "origin"); Scribe_Values.Look(ref destination, "destination");
            Scribe_Values.Look(ref elapsed, "elapsed"); Scribe_Values.Look(ref totalTicks, "totalTicks");
            Scribe_Values.Look(ref volley, "volley");
            Scribe_Values.Look(ref contactedWater,"contactedWater");
        }
        public bool contactedWater;
    }
    public sealed class KirinStorm : IExposable
    {
        public NinjutsuCastSnapshot snapshot;
        public Pawn caster;
        public Thing explicitTarget;
        public IntVec3 center;
        public float radius;
        public float weatherFactor;
        public int remaining;
        public int volley;
        public int strikesLeft=1;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster"); Scribe_References.Look(ref explicitTarget, "explicitTarget");
            Scribe_Deep.Look(ref snapshot,"beastNinjutsuSnapshot");
            Scribe_Values.Look(ref center, "center"); Scribe_Values.Look(ref radius, "radius");
            Scribe_Values.Look(ref weatherFactor, "weatherFactor"); Scribe_Values.Look(ref remaining, "remaining");
            Scribe_Values.Look(ref volley, "volley");
            Scribe_Values.Look(ref strikesLeft,"strikesLeft",1);
        }
    }

    [HarmonyPatch(typeof(Verb_MeleeAttackDamage), "ApplyMeleeDamageToTarget")]
    public static class LightningFangsMeleePatch
    {
        private static readonly Dictionary<Pawn, int> LastArc = new Dictionary<Pawn, int>();
        private static bool applying;
        public static void Postfix(Verb_MeleeAttackDamage __instance, LocalTargetInfo __0,
            DamageWorker.DamageResult __result)
        {
            if (applying || __result == null || __result.totalDamageDealt <= 0f) return;
            Pawn caster = __instance.CasterPawn;
            if (caster?.Spawned != true || caster.health.hediffSet.hediffs.Any(h =>
                h.def.defName == "NS_LightningFangsActive") != true) return;
            int now = Find.TickManager.TicksGame;
            if (LastArc.TryGetValue(caster, out int prior) && now - prior < 25) return;
            LastArc[caster] = now;
            applying = true;
            try { LightningArts.FangsHit(caster, __0.Thing); }
            finally { applying = false; }
            if (LastArc.Count > 200) foreach (Pawn stale in LastArc.Keys.Where(p => p.Destroyed || p.Dead).ToList()) LastArc.Remove(stale);
        }
    }
}
