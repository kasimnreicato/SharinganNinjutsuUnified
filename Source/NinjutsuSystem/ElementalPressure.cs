using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    public static class ElementalPressure
    {
        // Equal chakra retains the elemental cycle. Pressure uses a reciprocal
        // 1.5 advantage so the same two attacks cannot both lose the comparison.
        // Damage keeps its separate existing 1.5 / 0.5 multipliers.
        public static bool Overcomes(float incoming, ChakraNature attack, float opposing, ChakraNature defense)
        {
            float counter = ChakraAffinityRules.Counter((int)attack, (int)defense);
            return incoming * (counter == .5f ? 1f / 1.5f : counter) >= opposing;
        }

        public static bool Spend(Pawn pawn, string ability, float cost)
        {
            float available = ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f;
            if (!ChakraUtility.TrySpend(pawn, cost)) return false;
            if (pawn?.Spawned == true && NatureUtility.TryNatureOf(ability, out ChakraNature nature))
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(pawn.Map)).Capture(pawn, ability, nature, available);
            return true;
        }
        public static float Strength(Pawn pawn, ChakraNature nature)
        {
            if (pawn == null) return 1f;
            return (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(pawn.Map))?.Strength(pawn, nature) ??
                Mathf.Max(1f, (ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f) * NatureUtility.Power(pawn, nature));
        }
        public static float DefenseStrength(Pawn pawn, ChakraNature nature) =>
            NatureUtility.NatureOf(NinjutsuCastFeedback.CurrentAbility(pawn)) == nature ? Strength(pawn, nature) :
            Mathf.Max(1f, (ChakraUtility.PaymentComp(pawn)?.chakra ?? 0f) * NatureUtility.Power(pawn, nature));
        public static bool Touch(Pawn caster, ChakraNature nature, IntVec3 cell, Map map, int duration = 600)
            => map != null && cell.InBounds(map) && (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)).Touch(caster, nature, cell, duration);
        public static bool Water(Pawn caster, IntVec3 cell, Map map, float strength = -1f)
        {
            if (caster == null) return true;
            if (map == null || !cell.InBounds(map)) return false;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)).SteamContact(ChakraNature.Water,cell);
            var contents=cell.GetThingList(map);
            for(int i=0;i<contents.Count;i++)if(contents[i] is Pawn pawn&&!StatusContest(caster,ChakraNature.Water,pawn,strength))return false;
            return (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)).Touch(caster, ChakraNature.Water, cell, 1500, strength);
        }
        public static bool StatusContest(Pawn caster, ChakraNature nature, Pawn target) =>
            StatusContest(caster, nature, target, -1f);
        private static bool StatusContest(Pawn caster, ChakraNature nature, Pawn target, float strength)
        {
            if (caster == null || target?.health?.hediffSet == null) return true;
            float power = strength >= 0f ? strength : Strength(caster, nature);
            return !target.health.hediffSet.hediffs.OfType<Hediff_FiveElementStatus>().Any(h =>
                !h.ShouldRemove && (int)h.StatusNature >= 0 && h.StatusNature != nature &&
                !(nature == ChakraNature.Wind && h.StatusNature == ChakraNature.Fire) &&
                ChakraAffinityRules.Counter((int)nature, (int)h.StatusNature) != 1f &&
                !Overcomes(power, nature, h.ElementalStrength, h.StatusNature));
        }
        public static bool Wind(Pawn caster, IntVec3 cell, Map map)
        {
            if (!Touch(caster, ChakraNature.Wind, cell, map)) return false;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)).FeedFire(caster, cell);
            return true;
        }
        public static ChakraNature ProjectileNature(Projectile shot) => shot is Projectile_WaterBullet ? ChakraNature.Water :
            shot is Projectile_GreatFireball || shot is Projectile_PhoenixFire ? ChakraNature.Fire :
            shot is Projectile_EarthBullet ? ChakraNature.Earth : shot is Projectile_Rasenshuriken ? ChakraNature.Wind : (ChakraNature)(-1);
        public static bool ProjectileStep(Projectile shot)
        {
            ChakraNature nature = ProjectileNature(shot);
            if ((int)nature < 0 || !shot.Spawned) return true;
            Pawn caster = shot.Launcher as Pawn;
            IntVec3 cell = shot.DrawPos.ToIntVec3();
            bool accepted = nature == ChakraNature.Water ? FiveElementUtility.Extinguish(cell, shot.Map, caster) :
                nature == ChakraNature.Wind ? Wind(caster, cell, shot.Map) :
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(shot.Map)).TouchProjectile(caster, nature, cell);
            if (accepted) return true;
            FleckMaker.ThrowSmoke(shot.DrawPos, shot.Map, 1.3f);
            shot.Destroy(DestroyMode.Vanish);
            return false;
        }
    }

    public sealed class ElementalPressureRecord : IExposable
    {
        public Pawn caster;
        public ChakraNature nature;
        public IntVec3 cell;
        public float strength;
        public int expires;
        public bool nativeFire;
        public float activeFireStrength;
        public int activeFireUntil;
        public void ExposeData()
        {
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref nature, "nature"); Scribe_Values.Look(ref cell, "cell");
            Scribe_Values.Look(ref strength, "strength", 1f); Scribe_Values.Look(ref expires, "expires");
            Scribe_Values.Look(ref nativeFire, "nativeFire", false);
            Scribe_Values.Look(ref activeFireStrength, "activeFireStrength");
            Scribe_Values.Look(ref activeFireUntil, "activeFireUntil");
        }
    }

    public sealed class MapComponent_ElementalPressure : MapComponent
    {
        private List<ElementalPressureRecord> cells = new List<ElementalPressureRecord>();
        private List<ElementalPressureRecord> casts = new List<ElementalPressureRecord>();
        private readonly Dictionary<IntVec3, ElementalPressureRecord> index = new Dictionary<IntVec3, ElementalPressureRecord>();
        private readonly Dictionary<IntVec3, int> windAt = new Dictionary<IntVec3, int>();
        public MapComponent_ElementalPressure(Map map) : base(map) { }
        private int Now => Find.TickManager.TicksGame;
        public void Capture(Pawn pawn, string ability, ChakraNature nature, float chakra)
        {
            var record = casts.FirstOrDefault(c => c.caster == pawn && c.nature == nature);
            if (record == null) { record = new ElementalPressureRecord { caster = pawn, nature = nature }; casts.Add(record); }
            record.strength = Mathf.Max(1f, chakra * NatureUtility.Power(pawn, nature) * MasteryUtility.PowerFactor(pawn, ability));
        }
        public float Strength(Pawn pawn, ChakraNature nature)
        {
            for(int i=0;i<casts.Count;i++)if(casts[i].caster==pawn&&casts[i].nature==nature)return casts[i].strength;
            return Mathf.Max(1f,(ChakraUtility.PaymentComp(pawn)?.chakra??0f)*NatureUtility.Power(pawn,nature));
        }
        private List<T> Snapshot<T>(IntVec3 cell) where T:Thing
        {
            List<T> result=null;var things=cell.GetThingList(map);
            for(int i=0;i<things.Count;i++)if(things[i] is T found){if(result==null)result=new List<T>();result.Add(found);}
            return result;
        }
        public int WaterRevision {get;private set;}
        public bool HasWater(IntVec3 cell) => index.TryGetValue(cell, out var r) && r.expires > Now && r.nature == ChakraNature.Water;
        public void ReleaseWaterWall(IntVec3 cell,Pawn caster,float strength)
        {
            if(index.TryGetValue(cell,out var r)&&r.nature==ChakraNature.Water&&r.caster==caster&&r.strength<=strength)
            {index.Remove(cell);cells.Remove(r);WaterRevision++;}
        }
        private bool Live(ElementalPressureRecord record)
        {
            if (record.expires <= Now) return false;
            // Native fire must still exist: do not leave invisible fire resistance
            // after rain, firefighting or consumed fuel removes it.
            return !record.nativeFire || NativeFireAt(record.cell);
        }
        // A fire left on the ground retains its source for spread and fire
        // interactions. Only a live cast can oppose water with that cast's chakra.
        private bool Opposes(ChakraNature incoming, ElementalPressureRecord record) =>
            Live(record) && (incoming != ChakraNature.Water || !record.nativeFire || record.activeFireUntil > Now);
        private static float OpposingStrength(ChakraNature incoming, ElementalPressureRecord record) =>
            incoming == ChakraNature.Water && record.nativeFire ? record.activeFireStrength : record.strength;
        internal bool CanDouseFire(IntVec3 cell, float strength) =>
            !index.TryGetValue(cell, out var prior) || prior.nature != ChakraNature.Fire ||
            !Opposes(ChakraNature.Water, prior) ||
            ElementalPressure.Overcomes(strength, ChakraNature.Water,
                OpposingStrength(ChakraNature.Water, prior), ChakraNature.Fire);
        private bool NativeFireAt(IntVec3 cell)
        {
            var things=cell.GetThingList(map);
            for(int i=0;i<things.Count;i++)if(things[i] is Fire||things[i] is Pawn p&&p.GetAttachment(ThingDefOf.Fire) is Fire)return true;
            return false;
        }
        internal void MoveNativeFire(IntVec3 from, IntVec3 destination)
        {
            if (!index.TryGetValue(from, out var fire) || !fire.nativeFire ||
                fire.nature != ChakraNature.Fire || fire.expires <= Now || NativeFireAt(from)) return;
            if (destination.IsValid)
            {
                if (!index.TryGetValue(destination, out var prior))
                {
                    index.Remove(from);
                    fire.cell = destination;
                    fire.activeFireUntil = 0;
                    fire.activeFireStrength = 0;
                    index[destination] = fire;
                    return;
                }
                bool live = Live(prior);
                if (!live || prior.nature == ChakraNature.Fire)
                {
                    if (!live)
                    {
                        prior.activeFireUntil = 0;
                        prior.activeFireStrength = 0;
                    }
                    if (!live || prior.strength < fire.strength)
                    {
                        prior.caster = fire.caster;
                        prior.strength = fire.strength;
                    }
                    prior.nature = ChakraNature.Fire;
                    prior.nativeFire = true;
                    prior.expires = live ? Math.Max(prior.expires, fire.expires) : fire.expires;
                }
            }
            fire.expires = Now;
        }
        public bool CanPass(ChakraNature nature, float strength, IntVec3 cell)
        {
            if (!cell.InBounds(map)) return false;
            SteamContact(nature,cell);
            if (!index.TryGetValue(cell, out var prior) || !Opposes(nature, prior) || prior.nature == nature) return true;
            if (nature == ChakraNature.Wind && prior.nature == ChakraNature.Fire || nature == ChakraNature.Fire && prior.nature == ChakraNature.Wind) return true;
            return ElementalPressure.Overcomes(strength, nature, OpposingStrength(nature, prior), prior.nature) ||
                ChakraAffinityRules.Counter((int)nature, (int)prior.nature) == 1f;
        }
        public bool Touch(Pawn caster, ChakraNature nature, IntVec3 cell, int duration, float capturedStrength = -1f)
            => TouchInternal(caster, nature, cell, duration, capturedStrength, false);
        public bool TouchProjectile(Pawn caster, ChakraNature nature, IntVec3 cell)
            => TouchInternal(caster, nature, cell, 10, -1f, true);
        internal static bool FriendlyWater(Pawn caster, Pawn source) => caster != null && source != null &&
            (caster == source || caster.Faction != null && caster.Faction == source.Faction);
        private bool TouchInternal(Pawn caster, ChakraNature nature, IntVec3 cell, int duration, float capturedStrength, bool projectile)
        {
            if (!cell.InBounds(map)) return false;
            SteamContact(nature,cell);
            float strength = capturedStrength >= 0f ? capturedStrength : caster == null ? 1f : Strength(caster, nature);
            var earthWalls=Snapshot<Building_EarthStyleWall>(cell);
            if(earthWalls!=null)foreach(var wall in earthWalls)if(wall.Intercept(caster,nature,strength))return false;
            if (nature == ChakraNature.Wind)
            {
                NinjaMapComponents225.Get<MapComponent_ElementalSteam>(map).Disperse(cell);
                NinjaMapComponents225.Get<MapComponent_HiddenMist>(map)?.Disperse(cell);
            }
            // The physical wall must participate too, so winning fire actually
            // opens the barrier instead of merely replacing an invisible field.
            if(nature!=ChakraNature.Water && ChakraAffinityRules.Counter((int)nature,(int)ChakraNature.Water)!=1f)
            {
                var waterWalls=Snapshot<Building_WaterWall>(cell);
                if(waterWalls!=null)foreach(var wall in waterWalls)
                {
                    if(!NinjutsuDestruction.Allows(wall)||!ElementalPressure.Overcomes(strength,nature,wall.Pressure,ChakraNature.Water))return false;
                    FleckMaker.ThrowSmoke(wall.DrawPos,map,1.5f);
                    wall.Destroy(DestroyMode.Vanish);
                }
            }
            var projectiles=Snapshot<Projectile>(cell);
            if(projectiles!=null)foreach (Projectile shot in projectiles)
            {
                ChakraNature other = ElementalPressure.ProjectileNature(shot);
                if ((int)other < 0 || other == nature || shot.Launcher == caster) continue;
                if (ChakraAffinityRules.Counter((int)nature, (int)other) == 1f) continue;
                if (nature == ChakraNature.Wind && other == ChakraNature.Fire || nature == ChakraNature.Fire && other == ChakraNature.Wind) continue;
                if (!ElementalPressure.Overcomes(strength, nature, ElementalPressure.Strength(shot.Launcher as Pawn, other), other)) return false;
                FleckMaker.ThrowSmoke(shot.DrawPos, map, 1.2f);
                shot.Destroy(DestroyMode.Vanish);
            }
            if (index.TryGetValue(cell, out var prior) && Opposes(nature, prior) && prior.nature != nature)
            {
                // Old friendly water on the ground may steam, but is not a barrier.
                // Physical water walls and opposing projectiles were checked above.
                if (projectile && nature == ChakraNature.Fire && prior.nature == ChakraNature.Water && FriendlyWater(caster, prior.caster)) return true;
                bool feeds = nature == ChakraNature.Wind && prior.nature == ChakraNature.Fire ||
                    nature == ChakraNature.Fire && prior.nature == ChakraNature.Wind;
                bool contest = ChakraAffinityRules.Counter((int)nature, (int)prior.nature) != 1f;
                // Lightning conducts through water rather than deleting it. Other
                // unrelated elements likewise coexist; only the cycle contests.
                if (!contest && (prior.nature == ChakraNature.Water || nature != ChakraNature.Water)) return true;
                if (contest && !feeds && !ElementalPressure.Overcomes(strength, nature, OpposingStrength(nature, prior), prior.nature))
                {
                    if ((nature == ChakraNature.Fire || nature == ChakraNature.Water) && Now % 12 == 0)
                        FleckMaker.ThrowSmoke(cell.ToVector3Shifted(), map, 1.2f);
                    return false;
                }
                if (nature == ChakraNature.Wind && prior.nature == ChakraNature.Fire) return true;
                if (prior.nature == ChakraNature.Water && nature == ChakraNature.Fire)
                {
                    (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_NinjutsuEffects>(map)).EvaporateFlood(cell);
                    foreach (Pawn pawn in cell.GetThingList(map).OfType<Pawn>().ToList())
                        foreach (Hediff h in pawn.health.hediffSet.hediffs.Where(h => h.def.defName == "NS_Wet" || h.def.defName == "NS_WaterPrison").ToList())
                            pawn.health.RemoveHediff(h);
                    FleckMaker.ThrowSmoke(cell.ToVector3Shifted(), map, 1.5f);
                }
            }
            if (!index.TryGetValue(cell, out var record))
            { record = new ElementalPressureRecord { cell = cell }; index[cell] = record; cells.Add(record); }
            if (nature == ChakraNature.Fire)
            {
                if (record.nature != ChakraNature.Fire || record.activeFireUntil <= Now ||
                    strength >= record.activeFireStrength)
                {
                    int activeUntil = Now + duration;
                    if (record.nature == ChakraNature.Fire && strength == record.activeFireStrength)
                        activeUntil = Math.Max(record.activeFireUntil, activeUntil);
                    record.activeFireStrength = strength;
                    record.activeFireUntil = activeUntil;
                }
            }
            else
            {
                record.activeFireStrength = 0;
                record.activeFireUntil = 0;
            }
            // A weak second attack cannot reduce an existing stronger field.
            if (Live(record) && record.nature == nature && record.strength > strength) return true;
            int expiry = Now + duration;
            bool retainFire = Live(record) && record.nature == nature && record.nativeFire;
            if (Live(record) && record.nature == nature) expiry = Math.Max(expiry, record.expires);
            if((Live(record)&&record.nature==ChakraNature.Water)!=(nature==ChakraNature.Water))WaterRevision++;
            record.caster = caster; record.nature = nature; record.strength = strength; record.expires = expiry;
            record.nativeFire = retainFire;
            return true;
        }
        internal void SteamContact(ChakraNature nature,IntVec3 cell)
        {
            if(nature!=ChakraNature.Fire&&nature!=ChakraNature.Water)return;
            ChakraNature other=nature==ChakraNature.Fire?ChakraNature.Water:ChakraNature.Fire;
            bool collision=index.TryGetValue(cell,out var field)&&Live(field)&&field.nature==other;
            if(!collision)collision=cell.GetThingList(map).Any(t=>
                (other==ChakraNature.Water&&t is Building_WaterWall)||
                (other==ChakraNature.Fire&&(t is Fire||t is NinjutsuGroundFire||t is Pawn p&&p.GetAttachment(ThingDefOf.Fire)!=null))||
                (t is Pawn affected&&affected.health.hediffSet.hediffs.OfType<Hediff_FiveElementStatus>().Any(h=>!h.ShouldRemove&&h.StatusNature==other))||
                (t is Projectile shot&&ElementalPressure.ProjectileNature(shot)==other));
            if(nature==ChakraNature.Fire&&!collision)collision=FiveElementUtility.IsWater(cell,map);
            if(collision)(global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalSteam>(map)).Contact(cell);
        }
        public void MarkNativeFire(IntVec3 cell)
        { if (index.TryGetValue(cell, out var record) && record.nature == ChakraNature.Fire)
            { record.nativeFire = true; record.expires = Math.Max(record.expires, Now + 36000); } }
        public void FeedFire(Pawn caster, IntVec3 cell)
        {
            if (windAt.TryGetValue(cell, out int last) && Now - last < 30) return;
            Fire fire = cell.GetFirstThing<Fire>(map);
            if (fire == null) return;
            windAt[cell] = Now;
            fire.fireSize = Mathf.Min(1.75f, fire.fireSize + .35f * NatureUtility.Power(caster, ChakraNature.Wind));
            Pawn source = index.TryGetValue(cell, out var record) && record.nature == ChakraNature.Fire ? record.caster : caster;
            if (record != null && record.nature == ChakraNature.Fire)
                record.strength = Mathf.Min(record.strength * 1.12f, Mathf.Max(record.strength, Strength(caster, ChakraNature.Wind) * 2f));
            foreach (IntVec3 next in GenAdj.CellsAdjacent8Way(new TargetInfo(cell, map)).InRandomOrder().Take(2))
                if (next.InBounds(map)) NinjutsuGroundFire.TryIgniteNative(next, map, source, fire.fireSize * .4f);
        }
        public override void MapComponentTick()
        {
            if (Now % 120 != 0) return;
            cells.RemoveAll(c => !Live(c));
            index.Clear(); foreach (var c in cells) index[c.cell] = c;
            casts.RemoveAll(c => c.caster == null || c.caster.Destroyed || c.caster.Dead);
            foreach (var cell in windAt.Where(p => Now - p.Value > 120).Select(p => p.Key).ToList()) windAt.Remove(cell);
        }
        public override void ExposeData()
        {
            Scribe_Collections.Look(ref cells, "elementalPressureCells", LookMode.Deep);
            Scribe_Collections.Look(ref casts, "elementalPressureCasts", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                cells = cells ?? new List<ElementalPressureRecord>(); casts = casts ?? new List<ElementalPressureRecord>();
                index.Clear(); foreach (var c in cells) if (c.cell.InBounds(map)) index[c.cell] = c;
            }
        }
    }

    [HarmonyPatch(typeof(Projectile), "Tick")]
    internal static class ElementalProjectilePressurePatch
    {
        private static bool Prefix(Projectile __instance) => ElementalPressure.ProjectileStep(__instance);
    }
}
