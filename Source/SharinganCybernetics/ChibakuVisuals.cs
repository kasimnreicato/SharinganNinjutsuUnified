using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    public sealed class ChibakuDebris : IExposable
    {
        public ThingDef def;
        public Vector3 origin;
        public int startTick, duration;
        public float size;
        public void ExposeData()
        {
            Scribe_Defs.Look(ref def, "def");
            Scribe_Values.Look(ref origin, "origin");
            Scribe_Values.Look(ref startTick, "startTick");
            Scribe_Values.Look(ref duration, "duration", 90);
            Scribe_Values.Look(ref size, "size", 1f);
        }
    }
    [StaticConstructorOnStartup]
    internal static class ChibakuVisuals
    {
        private static readonly Material Black = Circle(false);
        private static readonly Material Halo = Circle(true);
        private static readonly Material Sphere = MaterialPool.MatFrom("Things/Effects/ChibakuRock", ShaderDatabase.TransparentPostLight);
        private static readonly Material Rock = DefDatabase<ThingDef>.GetNamed("ChunkGranite").graphicData.Graphic.MatSingle;
        private static Material Circle(bool halo)
        {
            const int resolution = 128;
            Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
            texture.name = halo ? "Chibaku soft luminous rim" : "Chibaku black sphere";
            texture.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[resolution * resolution];
            for (int y = 0; y < resolution; y++) for (int x = 0; x < resolution; x++)
            {
                float dx = (x + .5f - resolution / 2f) / (resolution / 2f);
                float dy = (y + .5f - resolution / 2f) / (resolution / 2f);
                float radial = Mathf.Sqrt(dx * dx + dy * dy);
                if (halo)
                {
                    float rim = Mathf.Exp(-Mathf.Pow((radial - .60f) / .115f, 2f));
                    pixels[y * resolution + x] = new Color(.85f, .90f, 1f, rim * .85f);
                }
                else
                {
                    float alpha = Mathf.Clamp01((.91f - radial) * 64f);
                    float shade = .006f + .024f * Mathf.Clamp01(1f - radial) + .012f * Mathf.Clamp01(dy - dx);
                    pixels[y * resolution + x] = new Color(shade, shade, shade * 1.15f, alpha);
                }
            }
            texture.SetPixels(pixels); texture.Apply();
            return new Material(ShaderDatabase.TransparentPostLight) { mainTexture = texture };
        }
        internal static float Diameter(int age, float radius) => Mathf.Lerp(.6f, Mathf.Clamp(radius * .6f + 2f, 11f, 22f),
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((age - 90f) / (CompChibakuCore.FormationTicks - 90f))));
        internal static Vector3 Position(Thing core, CompChibakuCore comp)
        {
            Vector3 target = core.DrawPos;
            target.y = AltitudeLayer.MoteOverhead.AltitudeFor();
            if (comp.Flying)
            {
                target.z += 2.2f;
                Vector3 start = comp.FlightOrigin; start.y = target.y;
                Vector3 position = Vector3.Lerp(start, target, comp.FlightProgress);
                position.z += Mathf.Sin(comp.FlightProgress * Mathf.PI) * .6f;
                return position;
            }
            float height = Mathf.Lerp(2.2f, 6f, Mathf.Clamp01(comp.VisualAge / (float)CompChibakuCore.FormationTicks));
            target.z += height * (1f - comp.FallProgress * comp.FallProgress);
            return target;
        }
        private static void DrawPlane(Vector3 position, float size, Material material, float rotation = 0f)
        {
            Graphics.DrawMesh(MeshPool.plane10, Matrix4x4.TRS(position, Quaternion.AngleAxis(rotation, Vector3.up),
                new Vector3(size, 1, size)), material, 0);
        }
        internal static void Draw(Thing core, CompChibakuCore comp)
        {
            Vector3 center = Position(core, comp);
            float pulse = 1f + Mathf.Sin(Find.TickManager.TicksGame * .11f) * .05f;
            if (comp.Flying) { DrawPlane(center, 1.4f * pulse, Halo); center.y += .002f; DrawPlane(center, .9f, Black); return; }
            int age = comp.VisualAge;
            float diameter = Diameter(age, comp.Radius);
            if (age < 240)
            {
                DrawPlane(center, 1.8f * pulse, Halo);
                center.y += .002f;
                DrawPlane(center, 1.1f, Black);
            }
            // The solid sphere slowly grows around the original gravitational seed.
            if (age > 90)
            {
                center.y += .004f;
                DrawPlane(center, diameter, Sphere);
                int shell = Mathf.Clamp(Mathf.RoundToInt(diameter * 3f), 8, 60);
                for (int i = 0; i < shell; i++)
                {
                    float angle = i * Mathf.PI * 2f / shell + .03f * Mathf.Sin(Mathf.Min(age, CompChibakuCore.FormationTicks) * .005f);
                    Vector3 offset = new Vector3(Mathf.Cos(angle), .001f, Mathf.Sin(angle)) * (diameter * .395f);
                    DrawPlane(center + offset, Mathf.Clamp(diameter * .08f, .35f, 1.2f), Rock, i * 73f);
                }
            }
            if (comp.Formed || comp.Collapsing) return;
            foreach (ChibakuDebris piece in comp.Debris)
            {
                if (piece.def?.graphicData == null) continue;
                float t = Mathf.Clamp01((Find.TickManager.TicksGame - piece.startTick) / (float)piece.duration);
                Vector3 position = Vector3.Lerp(piece.origin, center, t * t);
                position.y = center.y + .02f;
                position.z += Mathf.Sin(t * Mathf.PI) * 2f;
                DrawPlane(position, piece.size * (1f - t * .65f), piece.def.graphicData.Graphic.MatSingle, t * 180f);
            }
            // Each visible fragment begins on the ground inside the actual attraction radius.
            int fragments = Mathf.RoundToInt(Mathf.Lerp(12, 96, Mathf.Clamp01(age / 180f)));
            for (int i = 0; i < fragments; i++)
            {
                int lifetime = 100 + (i * 47 % 90);
                int cycleAge = age + i * 31;
                int cycle = cycleAge / lifetime;
                float t = (cycleAge % lifetime) / (float)lifetime;
                float angle = i * 2.399963f + cycle * 1.713f;
                float distance = Mathf.Lerp(3f, comp.Radius, .25f + ((i * 67 + cycle * 29) % 100) * .0075f);
                Vector3 ground = core.DrawPos + new Vector3(Mathf.Cos(angle) * distance, 0, Mathf.Sin(angle) * distance);
                if (!ground.ToIntVec3().InBounds(core.Map)) continue;
                ground.y = center.y + .01f;
                Vector3 contact = center + new Vector3(Mathf.Cos(angle) * diameter * .28f, .01f, Mathf.Sin(angle) * diameter * .28f);
                Vector3 fragment = Vector3.Lerp(ground, contact, t * t);
                fragment.z += Mathf.Sin(t * Mathf.PI) * 1.1f;
                fragment.x += Mathf.Sin(t * Mathf.PI) * Mathf.Sin(angle) * .65f;
                float chunk = (.25f + i % 5 * .13f) * Mathf.Clamp01(t * 12f);
                DrawPlane(fragment, chunk, Rock, cycleAge * (i % 2 == 0 ? 2f : -2f));
            }
        }
        internal static void FlightTrail(Thing core, CompChibakuCore comp)
        {
            Vector3 pos = Position(core, comp);
            FleckCreationData data = FleckMaker.GetDataStatic(pos, core.Map, FleckDefOf.DustPuffThick, .45f);
            data.instanceColor = new Color(.65f, .7f, .8f, .3f);
            core.Map.flecks.CreateFleck(data);
        }
        internal static void PullDust(Thing core, int age, float radius)
        {
            Map map = core.Map;
            for (int i = 0; i < 96; i++)
            {
                float angle = Rand.Range(0f, Mathf.PI * 2f);
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * Rand.Range(2f, radius);
                Vector3 pos = core.DrawPos + offset;
                if (!pos.ToIntVec3().InBounds(map)) continue;
                FleckCreationData dust = FleckMaker.GetDataStatic(pos, map, FleckDefOf.DustPuffThick, Rand.Range(1.1f, 2.1f));
                dust.velocity = -offset.normalized * Rand.Range(5f, 10f);
                dust.instanceColor = new Color(.56f, .50f, .42f, .8f);
                map.flecks.CreateFleck(dust);
            }
        }
        internal static void UprootDust(IntVec3 cell, Map map, int area)
        {
            for (int i = 0; i < Mathf.Clamp(area * 5, 12, 36); i++)
                FleckMaker.ThrowDustPuffThick(cell.ToVector3Shifted() + new Vector3(Rand.Range(-1f, 1f), 0, Rand.Range(-1f, 1f)),
                    map, Rand.Range(1f, 2f), new Color(.60f, .53f, .43f, .85f));
        }
        internal static void ImpactDust(IntVec3 cell, Map map, float radius)
        {
            FleckMaker.Static(cell, map, FleckDefOf.PsycastAreaEffect, radius * 2f);
            for (int i = 0; i < 180; i++)
            {
                float angle = Rand.Range(0f, Mathf.PI * 2f);
                Vector3 outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 position = cell.ToVector3Shifted() + outward * Rand.Range(0f, radius);
                if (!position.ToIntVec3().InBounds(map)) continue;
                FleckCreationData dust = FleckMaker.GetDataStatic(position, map, FleckDefOf.DustPuffThick, Rand.Range(1.5f, 3f));
                dust.velocity = outward * Rand.Range(6f, 12f);
                dust.instanceColor = new Color(.60f, .52f, .43f, .9f);
                map.flecks.CreateFleck(dust);
            }
        }
    }
}
