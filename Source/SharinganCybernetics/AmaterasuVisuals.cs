using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    [StaticConstructorOnStartup]
    internal static class AmaterasuVisuals
    {
        private static Graphic blackFire;
        internal static void Draw(Thing target, Map map)
        {
            if (target == null || !target.Spawned || target.Destroyed || target.Map != map) return;
            blackFire ??= GraphicDatabase.Get<Graphic_Flicker>("Things/Special/Fire",
                ShaderDatabase.TransparentPostLight, Vector2.one,
                new Color(0.045f, 0.02f, 0.065f, 0.9f));
            Pawn pawn = target as Pawn ?? (target as Corpse)?.InnerPawn;
            float size = pawn != null ? Mathf.Clamp(Mathf.Sqrt(pawn.BodySize), 0.65f, 1.6f) : 1f;
            Material material = blackFire.MatAt(Rot4.North, target);
            for (int i = 0; i < 3; i++)
            {
                Vector3 pos = target.DrawPos + new Vector3((i - 1) * 0.24f * size, 0, i == 1 ? -0.12f : 0.12f);
                pos.y = AltitudeLayer.MoteOverhead.AltitudeFor() + i * 0.001f;
                float pulse = 1f + 0.08f * Mathf.Sin(Find.TickManager.TicksGame * 0.2f + i * 2f);
                Graphics.DrawMesh(MeshPool.plane10,
                    Matrix4x4.TRS(pos, Quaternion.identity, new Vector3(0.65f * size * pulse, 1, 0.9f * size * pulse)),
                    material, 0);
            }
        }

        internal static void Burn(Thing target, Map map, bool smoke)
        {
            if (target == null || !target.Spawned || target.Destroyed || map == null) return;
            FleckDef soot = DefDatabase<FleckDef>.GetNamedSilentFail("SC_AmaterasuBlackSmoke");
            Pawn pawn = target as Pawn ?? (target as Corpse)?.InnerPawn;
            float size = pawn != null ? Mathf.Clamp(Mathf.Sqrt(pawn.BodySize), 0.65f, 2.4f)
                : Mathf.Clamp(Mathf.Max(target.def.size.x, target.def.size.z), 0.8f, 2.4f);
            Vector3 center = target.DrawPos;
            if (smoke && soot != null)
            {
                FleckCreationData data = FleckMaker.GetDataStatic(center + new Vector3(0, 0, 0.35f * size), map, soot, 0.55f * size);
                data.instanceColor = new Color(0.04f, 0.04f, 0.05f, 0.32f);
                data.velocityAngle = Rand.Range(-15f, 15f);
                data.velocitySpeed = 0.65f;
                map.flecks.CreateFleck(data);
            }
        }
    }
}
