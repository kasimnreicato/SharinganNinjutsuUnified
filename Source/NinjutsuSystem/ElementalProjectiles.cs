using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // 豪火球是一颗飞行火球；豪火灭却仍由大范围火焰洪流实现。
    public class Projectile_GreatFireball : BeastNinjutsuProjectile
    {
        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Find.TickManager.TicksGame % 2 != thingIDNumber % 2) return;
            // Vanilla FireGlow lasts over two seconds. A short-lived fleck stays
            // with the projectile instead of arriving after the fireball lands.
            SharedFireVisuals.Emit("NS_GreatFireballTrail", DrawPos, Map,
                Vector3.one * (NinjutsuGrowth.FireballSize(Launcher as Pawn) * .28f), true);
        }

        protected override void DrawAt(Vector3 drawLoc, bool flip = false)
        {
            float size = NinjutsuGrowth.FireballSize(Launcher as Pawn);
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(drawLoc, ExactRotation,
                new Vector3(size, 1f, size)), Graphic.MatSingle, 0);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            if (!ElementalPressure.ProjectileStep(this)) return;
            Map map = Map;
            IntVec3 center = Position;
            Pawn caster = Launcher as Pawn;
            base.Impact(hitThing, blockedByShield);
            if (map == null || !center.InBounds(map)) return;

            float mastery = caster == null ? 0f : MasteryUtility.Value(caster, "NS_GreatFireball");
            float radius = NinjutsuGrowth.FireballRadius(caster);
            float damage = 32f * NinjutsuBalance.S.damage *
                (caster == null ? 1f : NatureUtility.Power(caster, ChakraNature.Fire) *
                    MasteryUtility.PowerFactor(caster, "NS_GreatFireball"));
            HashSet<Thing> hit = new HashSet<Thing>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (!cell.InBounds(map)) continue;
                float falloff = Mathf.Lerp(1f, 0.55f, cell.DistanceTo(center) / radius);
                SharedFireVisuals.Impact(cell.ToVector3Shifted(), map, 1.1f + 0.5f * falloff);
                NinjutsuGroundFire.TryIgniteNative(cell, map, caster, .65f);
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (thing == caster || (!(thing is Pawn) && !thing.def.useHitPoints) || !hit.Add(thing)) continue;
                    float wet = thing is Pawn pawn && pawn.health.hediffSet.HasHediff(
                        DefDatabase<HediffDef>.GetNamedSilentFail("NS_Wet")) ? 0.7f : 1f;
                    NatureCombat.Hit(thing, new DamageInfo(DamageDefOf.Flame,
                        damage * falloff * wet, 2f, -1f, caster), ChakraNature.Fire, thingIDNumber);
                }
            }
        }
    }

    public class Projectile_WaterBullet : BeastNinjutsuProjectile
    {
        protected override void Tick()
        {
            base.Tick();
            if (!Spawned || Find.TickManager.TicksGame % 3 != thingIDNumber % 3) return;
            SharedWaterVisuals.Static("WaterSplash", DrawPos, Map, 0.8f);
            // 保留原水弹沿途扑灭普通火焰的效果。
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(Position, NinjutsuGrowth.EffectRadius(Launcher as Pawn,"NS_WaterBullet",1.25f), true))
            {
                if (!cell.InBounds(Map)) continue;
                if (!FiveElementUtility.Extinguish(cell, Map, Launcher as Pawn)) continue;
            }
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            if (!ElementalPressure.ProjectileStep(this)) return;
            Map map = Map;
            IntVec3 center = Position;
            Pawn caster = Launcher as Pawn;
            base.Impact(hitThing, blockedByShield);
            if (map == null || !center.InBounds(map)) return;

            float damage = 18f * NinjutsuBalance.S.damage *
                (caster == null ? 1f : NatureUtility.Power(caster, ChakraNature.Water) *
                    MasteryUtility.PowerFactor(caster, "NS_WaterBullet"));
            HediffDef wetDef = DefDatabase<HediffDef>.GetNamedSilentFail("NS_Wet");
            HashSet<Thing> hit = new HashSet<Thing>();
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(center, NinjutsuGrowth.EffectRadius(caster,"NS_WaterBullet",1.35f), true))
            {
                if (!cell.InBounds(map)) continue;
                SharedWaterVisuals.Static("WaterSplash", cell.ToVector3Shifted(), map, 1.2f);
                SharedWaterVisuals.Static("GroundWaterSplash", cell.ToVector3Shifted(), map, 0.85f);
                if (!FiveElementUtility.Extinguish(cell, map, caster)) continue;
                foreach (Thing thing in cell.GetThingList(map).ToList())
                {
                    if (thing == caster || (!(thing is Pawn) && !thing.def.useHitPoints) || !hit.Add(thing)) continue;
                    bool connected = NatureCombat.Hit(thing, new DamageInfo(DamageDefOf.Blunt, damage, 3f, -1f, caster), ChakraNature.Water, thingIDNumber);
                    if (connected && wetDef != null && thing is Pawn pawn && !pawn.Dead && !ShadowCloneNinjutsuSafety.Protects(caster, pawn))
                    {
                        Hediff old = pawn.health.hediffSet.GetFirstHediffOfDef(wetDef);
                        if (old != null) pawn.health.RemoveHediff(old);
                        pawn.health.AddHediff(wetDef);
                    }
                }
            }
        }
    }
}
