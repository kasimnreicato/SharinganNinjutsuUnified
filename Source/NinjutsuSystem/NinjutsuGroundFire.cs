using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Legacy save type only. New ground burning always uses vanilla Fire, whose
    // own ticker handles fuel, spread, heat, rain and firefighting.
    public class NinjutsuGroundFire : Thing
    {
        private int age;
        private int expireAt = 360;
        private Pawn caster;

        internal static void Ignite(IntVec3 cell, Map map, Pawn source, int duration)
        {
            // Retain this signature for old callers. A natural fire does not
            // have an artificial duration; it ends when its fuel is consumed.
            TryIgniteNative(cell, map, source, .7f);
        }

        public static bool TryIgniteNative(IntVec3 cell, Map map, Thing source, float size = .7f)
        {
            if (map == null || !cell.InBounds(map)) return false;
            if (!NinjutsuWalls204.AllowsCell(source as Pawn,cell,map)) return false;
            if (!ElementalPressure.Touch(source as Pawn, ChakraNature.Fire, cell, map, 10)) return false;
            // TryStartFireIn refuses duplicate Fire, fire-suppressing filth and
            // cells without real fuel. Never force-spawn fire on bare dirt.
            bool started;
            using (NinjutsuAsh.Begin())
            using (ShadowCloneNinjutsuSafety.Begin(source as Pawn))
                started = FireUtility.TryStartFireIn(cell, map, Mathf.Clamp(size, .1f, 1.75f), source);
            if (cell.GetFirstThing<Fire>(map) is Fire fire)
            {
                NinjutsuAsh.Mark(fire,map);
                (global::NinjutsuSystem.NinjaMapComponents225.Get<MapComponent_ElementalPressure>(map)).MarkNativeFire(cell);
            }
            return started;
        }

        protected override void Tick()
        {
            if (!Spawned) return;
            if (age < expireAt) TryIgniteNative(Position, Map, caster, .7f);
            Destroy(DestroyMode.Vanish);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref age, "age", 0);
            Scribe_Values.Look(ref expireAt, "expireAt", 360);
            Scribe_References.Look(ref caster, "caster");
        }
    }
}
