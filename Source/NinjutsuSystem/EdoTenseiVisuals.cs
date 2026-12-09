using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // 秽土转生的三段视觉：现身时骨灰聚形、常驻时皮肤剥落、
    // 倒下与解除时崩解为尘土，失控时黑色查克拉外泄。
    internal static class EdoTenseiVisuals
    {
        private static readonly Color Soil = new Color(.58f, .54f, .46f);
        private static readonly Color Ash = new Color(.76f, .74f, .70f);
        private static readonly Color Dark = new Color(.10f, .06f, .14f);

        private static FleckDef Def(string name) => DefDatabase<FleckDef>.GetNamedSilentFail(name);

        private static void Particle(Map map, FleckDef def, Vector3 position, Color color,
            float scale, float angle, float speed, float rotation)
        {
            FleckCreationData data = FleckMaker.GetDataStatic(position, map, def, scale);
            data.instanceColor = color;
            data.velocityAngle = angle;
            data.velocitySpeed = speed;
            data.rotation = rotation;
            map.flecks.CreateFleck(data);
        }

        // 现身：骨灰自地面卷起并向内聚拢成人形，随后一圈烟尘炸开。
        internal static void Emerge(Pawn pawn)
        {
            if (pawn?.Spawned != true) return;
            Map map = pawn.Map;
            Vector3 center = pawn.DrawPos;
            FleckDef dust = Def("NS_EdoDust"), ash = Def("NS_EdoAsh");
            if (dust != null)
                for (int i = 0; i < 20; i++)
                {
                    float angle = i * Mathf.PI * 2f / 20f;
                    Vector3 at = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Rand.Range(.6f, 1.4f);
                    // 速度取负值表示朝向中心聚拢。
                    Particle(map, dust, at, Soil, Rand.Range(.9f, 1.6f),
                        angle * Mathf.Rad2Deg + 180f, Rand.Range(1.1f, 2.0f), Rand.Range(0f, 360f));
                }
            if (ash != null)
                for (int i = 0; i < 10; i++)
                    Particle(map, ash, center + new Vector3(Rand.Range(-.4f, .4f), 0f, Rand.Range(-.4f, .4f)),
                        Ash, Rand.Range(.5f, 1.0f), Rand.Range(0f, 360f), Rand.Range(.2f, .6f), Rand.Range(0f, 360f));
            FleckMaker.ThrowSmoke(center, map, 2.6f);
            FleckMaker.ThrowDustPuff(center, map, 1.8f);
        }

        // 常驻：每隔数秒从体表剥落少量尘土，提示这具身体正在腐朽。
        internal static void Shed(Pawn pawn)
        {
            if (pawn?.Spawned != true || !pawn.IsHashIntervalTick(150)) return;
            Map map = pawn.Map;
            FleckDef dust = Def("NS_EdoDust");
            if (dust == null) return;
            Vector3 at = pawn.DrawPos + new Vector3(Rand.Range(-.35f, .35f), 0f, Rand.Range(-.35f, .35f));
            Particle(map, dust, at, Soil, Rand.Range(.3f, .6f),
                Rand.Range(0f, 360f), Rand.Range(.10f, .25f), Rand.Range(0f, 360f));
        }

        // 倒下：躯体崩解成大团尘土，随后由快速复原接管。
        internal static void Collapse(Pawn pawn)
        {
            if (pawn?.Spawned != true) return;
            Map map = pawn.Map;
            Vector3 center = pawn.DrawPos;
            FleckDef dust = Def("NS_EdoDust"), ash = Def("NS_EdoAsh");
            if (dust != null)
                for (int i = 0; i < 26; i++)
                {
                    float angle = Rand.Range(0f, 360f);
                    Vector3 at = center + new Vector3(Rand.Range(-.5f, .5f), 0f, Rand.Range(-.5f, .5f));
                    Particle(map, dust, at, Soil, Rand.Range(1.0f, 2.2f), angle, Rand.Range(.8f, 2.4f), Rand.Range(0f, 360f));
                }
            if (ash != null)
                for (int i = 0; i < 14; i++)
                    Particle(map, ash, center + new Vector3(Rand.Range(-.6f, .6f), 0f, Rand.Range(-.6f, .6f)),
                        Ash, Rand.Range(.8f, 1.6f), Rand.Range(0f, 360f), Rand.Range(.4f, 1.2f), Rand.Range(0f, 360f));
            FleckMaker.ThrowSmoke(center, map, 3.2f);
            FleckMaker.ThrowDustPuff(center, map, 2.4f);
        }

        // 复原：尘土回卷，身体重新凝实。
        internal static void Reconstruct(Pawn pawn)
        {
            if (pawn?.Spawned != true) return;
            Map map = pawn.Map;
            Vector3 center = pawn.DrawPos;
            FleckDef dust = Def("NS_EdoDust");
            if (dust != null)
                for (int i = 0; i < 14; i++)
                {
                    float angle = i * Mathf.PI * 2f / 14f;
                    Vector3 at = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Rand.Range(1.0f, 1.8f);
                    Particle(map, dust, at, Soil, Rand.Range(.6f, 1.1f),
                        angle * Mathf.Rad2Deg + 180f, Rand.Range(.9f, 1.6f), Rand.Range(0f, 360f));
                }
            FleckMaker.ThrowDustPuff(center, map, 1.4f);
        }

        // 失控：黑色查克拉自体内涌出。
        internal static void Outbreak(Pawn pawn)
        {
            if (pawn?.Spawned != true) return;
            Map map = pawn.Map;
            Vector3 center = pawn.DrawPos;
            FleckDef aura = Def("NS_EdoDarkAura");
            if (aura != null)
                for (int i = 0; i < 18; i++)
                {
                    float angle = i * Mathf.PI * 2f / 18f;
                    Vector3 at = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Rand.Range(.2f, .9f);
                    Particle(map, aura, at, Dark, Rand.Range(1.2f, 2.4f),
                        angle * Mathf.Rad2Deg, Rand.Range(.6f, 1.6f), Rand.Range(0f, 360f));
                }
            FleckMaker.ThrowSmoke(center, map, 3.4f);
        }

        // 载体下沉：泥土向内塌陷，遗体被地面吞没。
        internal static void Sink(IntVec3 cell, Map map)
        {
            if (map == null || !cell.InBounds(map)) return;
            Vector3 center = cell.ToVector3Shifted();
            FleckDef dust = Def("NS_EdoDust");
            if (dust != null)
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI * 2f / 16f;
                    Vector3 at = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Rand.Range(.7f, 1.1f);
                    // 速度朝向中心，读作被地面吸下去。
                    Particle(map, dust, at, Soil, Rand.Range(.8f, 1.5f),
                        angle * Mathf.Rad2Deg + 180f, Rand.Range(.9f, 1.7f), Rand.Range(0f, 360f));
                }
            FleckMaker.ThrowDustPuff(center, map, 2.0f);
            FleckMaker.ThrowSmoke(center, map, 1.4f);
        }

        // 开棺：木棺崩解为木屑与尘土，秽土体随之现身。
        internal static void CoffinOpen(IntVec3 cell, Map map)
        {
            if (map == null || !cell.InBounds(map)) return;
            Vector3 center = cell.ToVector3Shifted();
            FleckDef dust = Def("NS_EdoDust"), ash = Def("NS_EdoAsh");
            if (dust != null)
                for (int i = 0; i < 20; i++)
                {
                    float angle = Rand.Range(0f, 360f);
                    Vector3 at = center + new Vector3(Rand.Range(-.5f, .5f), 0f, Rand.Range(-.5f, .5f));
                    Particle(map, dust, at, Soil, Rand.Range(.9f, 1.8f), angle, Rand.Range(1.0f, 2.2f), Rand.Range(0f, 360f));
                }
            if (ash != null)
                for (int i = 0; i < 10; i++)
                    Particle(map, ash, center + new Vector3(Rand.Range(-.5f, .5f), 0f, Rand.Range(-.5f, .5f)),
                        Ash, Rand.Range(.6f, 1.2f), Rand.Range(0f, 360f), Rand.Range(.4f, 1.1f), Rand.Range(0f, 360f));
            FleckMaker.ThrowDustPuff(center, map, 2.2f);
        }
    }
}
