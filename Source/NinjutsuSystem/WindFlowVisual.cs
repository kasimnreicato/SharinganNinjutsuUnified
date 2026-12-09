using RimWorld;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Other wind attacks follow the approved Great Breakthrough particle row.
    // Great Breakthrough uses one native emitter across its attack and fading tail.
    public static class WindFlowVisual
    {
        public static void Emit(Vector3 front, Vector3 direction, Map map, float halfWidth, float opacity = 1f)
        {
            if (map == null || opacity <= .02f) return;
            direction.y = 0f;
            direction = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.forward;
            Vector3 side = new Vector3(-direction.z, 0f, direction.x);
            int count = Mathf.Clamp(Mathf.CeilToInt(halfWidth), 1, 32);
            for (int i = -count; i <= count; i++)
            {
                float x = halfWidth * i / count;
                Vector3 pos = front + side * x;
                float scale = Mathf.Min(3.2f, 1.1f + halfWidth * .45f);
                Fleck("NS_WindFlowAir", pos, direction, map, scale, opacity);
                if (Rand.Chance(.55f))
                    Fleck("NS_WindFlowDust", pos, direction, map, .65f, opacity);
                if (Rand.Chance(.22f))
                    Fleck("NS_WindFlowSmoke", pos, direction, map, .45f, opacity);
            }
        }

        public static void BreakthroughRow(Vector3 pos,Map map,float scale,float opacity)
        {
            Native("AirPuff",pos,map,scale,opacity);
            if(Rand.Chance(.55f))Native("DustPuffLong",pos,map,.65f,opacity);
            if(Rand.Chance(.22f))Native("Smoke",pos,map,.45f,opacity);
        }
        private static void Native(string id,Vector3 pos,Map map,float scale,float opacity)
        {
            FleckDef def=DefDatabase<FleckDef>.GetNamedSilentFail(id);
            if(def==null||map==null||opacity<=.02f||!pos.ToIntVec3().InBounds(map))return;
            var data=FleckMaker.GetDataStatic(pos,map,def,scale);
            data.instanceColor=new Color(1f,1f,1f,opacity);map.flecks.CreateFleck(data);
        }
        public static void PressureBall(Vector3 front, Vector3 direction, Map map, float radius)
        {
            Fleck("NS_WindFlowAir", front, direction, map, radius * 2f, .65f);
            int count = 12;
            for (int i = 0; i < count; i++)
            {
                Vector3 radial = Vector3Utility.HorizontalVectorFromAngle(i * 360f / count + Find.TickManager.TicksGame * 7f);
                Fleck("NS_WindFlowAir", front + radial * radius * .7f, direction, map, 1.2f, .65f);
                if (i % 3 == 0) Fleck("NS_WindFlowDust", front + radial * radius * .8f, direction, map, .8f, .5f);
            }
        }

        public static void AirCannon(Vector3 front, Vector3 direction, Map map, float widthFactor = 1f)
        {
            FleckDef def = DefDatabase<FleckDef>.GetNamedSilentFail("NS_VacuumAirJet");
            if (def == null || map == null) return;
            float angle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            for (int i = 0; i < 3; i++)
            {
                Vector3 pos = front - direction * i * .7f;
                if (!pos.ToIntVec3().InBounds(map)) continue;
                FleckCreationData data = FleckMaker.GetDataStatic(pos, map, def, 1f);
                data.exactScale = new Vector3(.85f * widthFactor, 1f, 2.2f);
                data.rotation = angle;
                data.instanceColor = new Color(1f, 1f, 1f, .65f - i * .15f);
                data.velocityAngle = angle;
                data.velocitySpeed = 30f;
                map.flecks.CreateFleck(data);
            }
        }

        public static void Fleck(string id, Vector3 pos, Vector3 direction, Map map, float scale, float opacity = 1f)
        {
            FleckDef def = DefDatabase<FleckDef>.GetNamedSilentFail(id);
            if (def == null || !pos.ToIntVec3().InBounds(map)) return;
            FleckCreationData data = FleckMaker.GetDataStatic(pos, map, def, scale);
            data.instanceColor = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity));
            data.velocityAngle = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            data.velocitySpeed = 12f;
            map.flecks.CreateFleck(data);
        }
    }
}
