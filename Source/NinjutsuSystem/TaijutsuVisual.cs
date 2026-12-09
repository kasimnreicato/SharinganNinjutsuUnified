using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Short native air trails and dust; cosmetic state never deals damage or blocks combat.
    public class TaijutsuVisual : MapComponent
    {
        private class Strike { public Vector3 origin, target; public int kind, stage, tick; }
        private readonly List<Strike> strikes = new List<Strike>();
        public TaijutsuVisual(Map map) : base(map) { }
        public static void Play(Pawn caster, Pawn target, int kind, int stage) => Play(caster,(Thing)target,kind,stage);
        public static void Play(Pawn caster, Thing target, int kind, int stage)
        {
            if (caster?.Map == null || target == null) return;
            var visual = (global::NinjutsuSystem.NinjaMapComponents225.Get<TaijutsuVisual>(caster.Map));
            var strike = new Strike { origin = caster.DrawPos, target = target.DrawPos, kind = kind, stage = stage };
            visual.strikes.Add(strike);
            visual.Draw(strike);
        }
        public override void MapComponentTick()
        {
            for (int i = strikes.Count - 1; i >= 0; i--)
            {
                var strike = strikes[i];
                if (++strike.tick > 18) { strikes.RemoveAt(i); continue; }
                if (strike.tick % 3 == 0) Draw(strike);
            }
        }
        private void Draw(Strike strike)
        {
            float phase = strike.tick / 18f;
            Vector3 direction = strike.target - strike.origin; direction.y = 0;
            direction = direction.sqrMagnitude > .01f ? direction.normalized : Vector3.forward;
            Vector3 side = new Vector3(-direction.z, 0, direction.x);
            if (strike.kind == 0)
            {
                for (int i = 0; i < 7; i++)
                {
                    float angle = phase * 360f + i * 18f;
                    Vector3 radial = Vector3Utility.HorizontalVectorFromAngle(angle);
                    Vector3 point = strike.origin + radial * (1f + phase * (2f + strike.stage * .35f));
                    WindFlowVisual.Fleck("NS_WindFlowAir", point, radial, map, .65f, .8f * (1f - phase));
                    if (i % 3 == 0) FleckMaker.ThrowDustPuff(point, map, .55f);
                }
            }
            else
            {
                Vector3 point = Vector3.Lerp(strike.origin, strike.target, Mathf.Min(1f, phase * 2f));
                // The uppercut rises above the target; other blows leave compact forward trails.
                if (strike.kind == 2) point.z += phase * .8f;
                for (int i = -1; i <= 1; i++)
                    WindFlowVisual.Fleck("NS_WindFlowAir", point + side * i * .18f, direction, map, .6f, .8f * (1f - phase));
                if (strike.tick == 0) FleckMaker.Static(strike.target, map, FleckDefOf.ExplosionFlash, .9f);
                if (strike.tick % 6 == 0) FleckMaker.ThrowDustPuff(strike.target, map, .8f);
            }
        }
    }
}
