using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace SharinganCybernetics
{
    /// <summary>Night Guy's open pressure bow. This component only draws effects.</summary>
    [StaticConstructorOnStartup]
    public static class NightGuyShockwaveVisual
    {
        private const int Segments = 64;
        private const int Phases = 20;
        private const int FadeSteps = 16;
        private const int Layers = 4;
        private const int RingSegments = 96;
        private static readonly Mesh[,] Meshes = new Mesh[Phases, Layers];
        private static readonly Material[,] Materials = new Material[FadeSteps, Layers];
        private static readonly Mesh[,] RingMeshes = new Mesh[Phases, Layers];
        private static readonly Material[,] RingMaterials = new Material[FadeSteps, Layers];
        private static readonly float[] Inner = { .69f, .83f, .985f, .94f };
        private static readonly float[] Outer = { 1.07f, 1.045f, 1.08f, .985f };
        private static readonly Color[] Colors =
        {
            new Color(1f, .91f, .78f, .24f),
            new Color(1f, .98f, .90f, .50f),
            new Color(1f, 1f, .96f, .94f),
            new Color(1f, .36f, .20f, .65f)
        };
        private static readonly float[] RingInner = { .78f, .90f, .965f, .935f };
        private static readonly float[] RingOuter = { .955f, .997f, 1f, .955f };
        private static readonly Color[] RingColors =
        {
            new Color(.64f, .55f, .42f, .20f),
            new Color(.95f, .85f, .67f, .33f),
            new Color(1f, .98f, .90f, .91f),
            new Color(.53f, .46f, .37f, .28f)
        };

        static NightGuyShockwaveVisual()
        {
            // Geometry and fade materials are shared by all casts. None are
            // recreated in Update, even while a paused game keeps drawing.
            for (int phase = 0; phase < Phases; phase++)
                for (int layer = 0; layer < Layers; layer++)
                {
                    Meshes[phase, layer] = CreateArc(phase, layer);
                    RingMeshes[phase, layer] = CreateRing(phase, layer);
                }
            for (int fade = 0; fade < FadeSteps; fade++)
                for (int layer = 0; layer < Layers; layer++)
                {
                    Color color = Colors[layer];
                    color.a *= (fade + 1f) / FadeSteps;
                    Materials[fade, layer] = MaterialPool.MatFrom(
                        BaseContent.WhiteTex, ShaderDatabase.Transparent, color);
                    color = RingColors[layer];
                    color.a *= (fade + 1f) / FadeSteps;
                    RingMaterials[fade, layer] = MaterialPool.MatFrom(
                        BaseContent.WhiteTex, ShaderDatabase.Transparent, color);
                }
        }

        public static void TrackDash(Pawn pawn, Vector3 direction)
        {
            if (pawn?.Spawned != true || pawn.Map == null) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NightGuyPressureVisual>(Current.Game))?.Track(pawn, direction);
        }

        public static void LaunchFollowThrough(Pawn caster, Map map,
            IntVec3 impact, Vector3 direction)
        {
            if (map == null || !impact.InBounds(map)) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NightGuyPressureVisual>(Current.Game))?.Launch(
                caster, map, impact.ToVector3Shifted(), direction);
        }

        public static void TrackImpactRing(Map map, IntVec3 center, float radius, float progress)
        {
            if (map == null || !center.InBounds(map) || radius <= 0f) return;
            (global::NinjutsuSystem.NinjaMapComponents225.Get<GameComponent_NightGuyPressureVisual>(Current.Game))?.TrackImpact(
                map, center, radius, Mathf.Clamp01(progress));
        }

        internal static Vector3 Heading(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude < .001f ? Vector3.right : direction.normalized;
        }

        internal static void Draw(Vector3 front, Vector3 direction, float radius,
            float opacity, int tick, bool ripples)
        {
            if (opacity < .01f || radius < .1f) return;
            direction = Heading(direction);
            Vector3 center = front - direction * radius;
            Quaternion rotation = Quaternion.Euler(0f,
                Mathf.Atan2(-direction.z, direction.x) * Mathf.Rad2Deg, 0f);
            DrawArc(center, rotation, radius, opacity, tick);
            if (!ripples) return;
            DrawArc(center - direction * radius * .16f, rotation,
                radius * .83f, opacity * .66f, tick - 3);
            DrawArc(center - direction * radius * .32f, rotation,
                radius * .66f, opacity * .36f, tick - 6);
        }

        private static void DrawArc(Vector3 center, Quaternion rotation,
            float radius, float opacity, int tick)
        {
            int phase = ((tick / 2 % Phases) + Phases) % Phases;
            int fade = Mathf.Clamp(Mathf.CeilToInt(opacity * FadeSteps) - 1, 0, FadeSteps - 1);
            for (int layer = 0; layer < Layers; layer++)
            {
                Vector3 position = center;
                position.y = .465f + layer * .006f;
                Graphics.DrawMesh(Meshes[phase, layer],
                    Matrix4x4.TRS(position, rotation, new Vector3(radius, 1f, radius)),
                    Materials[fade, layer], 0);
            }
        }

        private static Mesh CreateArc(int phase, int layer)
        {
            Vector3[] vertices = new Vector3[(Segments + 1) * 2];
            Vector2[] uv = new Vector2[vertices.Length];
            Color[] vertexColors = new Color[vertices.Length];
            int[] triangles = new int[Segments * 6];
            float time = phase * Mathf.PI * 2f / Phases;
            for (int i = 0; i <= Segments; i++)
            {
                float progress = (float)i / Segments;
                float angle = -.5f * Mathf.PI + Mathf.PI * progress;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float taper = .40f + .60f * Mathf.Sin(Mathf.PI * progress);
                float uneven = .018f * Mathf.Sin(i * .42f + time)
                    + .009f * Mathf.Sin(i * 1.19f - time * 1.8f);
                float outer = Outer[layer] + uneven;
                float inner = outer - (Outer[layer] - Inner[layer]) * taper;
                vertices[i * 2] = radial * inner;
                vertices[i * 2 + 1] = radial * outer;
                uv[i * 2] = new Vector2(progress, 0f);
                uv[i * 2 + 1] = new Vector2(progress, 1f);
                Color vertexColor = new Color(1f, 1f, 1f, taper);
                vertexColors[i * 2] = vertexColor;
                vertexColors[i * 2 + 1] = vertexColor;
                if (i == Segments) continue;
                int tri = i * 6, a = i * 2, b = (i + 1) * 2;
                triangles[tri] = a; triangles[tri + 1] = b; triangles[tri + 2] = a + 1;
                triangles[tri + 3] = a + 1; triangles[tri + 4] = b; triangles[tri + 5] = b + 1;
            }
            Mesh mesh = new Mesh
            {
                name = "Night Guy open pressure arc " + phase + "/" + layer,
                vertices = vertices, uv = uv, colors = vertexColors, triangles = triangles
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static void DrawImpactRing(Vector3 center, float radius, float opacity, int tick)
        {
            if (opacity < .01f || radius < .05f) return;
            int phase = ((tick / 2 % Phases) + Phases) % Phases;
            int fade = Mathf.Clamp(Mathf.CeilToInt(opacity * FadeSteps) - 1, 0, FadeSteps - 1);
            // The outer bright edge follows the actual expanding damage radius;
            // all broad dust-colored bands are behind it, never a filled disk.
            for (int layer = 0; layer < Layers; layer++)
            {
                Vector3 position = center;
                position.y = .47f + layer * .006f;
                Graphics.DrawMesh(RingMeshes[phase, layer],
                    Matrix4x4.TRS(position, Quaternion.identity, new Vector3(radius, 1f, radius)),
                    RingMaterials[fade, layer], 0);
            }
        }

        private static Mesh CreateRing(int phase, int layer)
        {
            Vector3[] vertices = new Vector3[(RingSegments + 1) * 2];
            Vector2[] uv = new Vector2[vertices.Length];
            Color[] vertexColors = new Color[vertices.Length];
            int[] triangles = new int[RingSegments * 6];
            float time = phase * Mathf.PI * 2f / Phases;
            for (int i = 0; i <= RingSegments; i++)
            {
                float progress = (float)i / RingSegments;
                float angle = Mathf.PI * 2f * progress;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                // Integer frequencies close seamlessly while the small edge
                // ripples move around the ring with the animation phase.
                float uneven = .005f * Mathf.Sin(angle * 11f + time)
                    + .003f * Mathf.Sin(angle * 23f - time * 1.5f);
                float band = 1f + .17f * Mathf.Sin(angle * 7f + time);
                float outer = RingOuter[layer] + uneven;
                float inner = outer - (RingOuter[layer] - RingInner[layer]) * band;
                vertices[i * 2] = radial * inner;
                vertices[i * 2 + 1] = radial * outer;
                uv[i * 2] = new Vector2(progress, 0f);
                uv[i * 2 + 1] = new Vector2(progress, 1f);
                vertexColors[i * 2] = Color.white;
                vertexColors[i * 2 + 1] = Color.white;
                if (i == RingSegments) continue;
                int tri = i * 6, a = i * 2, b = (i + 1) * 2;
                triangles[tri] = a; triangles[tri + 1] = b; triangles[tri + 2] = a + 1;
                triangles[tri + 3] = a + 1; triangles[tri + 4] = b; triangles[tri + 5] = b + 1;
            }
            Mesh mesh = new Mesh
            {
                name = "Night Guy impact pressure ring " + phase + "/" + layer,
                vertices = vertices, uv = uv, colors = vertexColors, triangles = triangles
            };
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    // Follow-through keeps its own origin and heading and does not consult the
    // caster after launch. Death/despawning cannot interrupt the visible tail.
    public sealed class GameComponent_NightGuyPressureVisual : GameComponent
    {
        private const int MaximumDashStates = 24;
        private const int MaximumFollowWaves = 8;
        private const int MaximumImpactRings = 8;
        private const int ImpactFadeTicks = 34;
        private const int FollowDuration = 90;
        private const float FollowDistance = 22f;

        private sealed class DashState
        {
            public int pawnId, lastTick;
            public Map map;
            public Vector3 position, direction;
        }

        private sealed class FollowWave
        {
            public Map map;
            public Vector3 origin, direction;
            public int startTick;
            public float maximumDistance, traveled;
        }

        private sealed class ImpactRing
        {
            public Map map;
            public IntVec3 center;
            public float radius;
            public int lastTick, completeTick = -1;
        }

        private readonly List<DashState> dashes = new List<DashState>();
        private readonly List<FollowWave> followWaves = new List<FollowWave>();
        private readonly List<ImpactRing> impactRings = new List<ImpactRing>();
        private FleckDef dustDef, heavyDustDef;

        public GameComponent_NightGuyPressureVisual(Game game) { }

        internal void Track(Pawn pawn, Vector3 direction)
        {
            int now = Find.TickManager.TicksGame;
            DashState state = null;
            for (int i = 0; i < dashes.Count; i++)
                if (dashes[i].pawnId == pawn.thingIDNumber) { state = dashes[i]; break; }
            if (state == null)
            {
                if (dashes.Count >= MaximumDashStates) dashes.RemoveAt(0);
                state = new DashState { pawnId = pawn.thingIDNumber };
                dashes.Add(state);
            }
            state.map = pawn.Map;
            state.position = pawn.DrawPos;
            state.direction = NightGuyShockwaveVisual.Heading(direction);
            state.lastTick = now;
            // A small bow of dust is secondary to the bright leading arc;
            // the dense red wake is provided by NightGuySteamVisual.EmitDash.
            if ((now + state.pawnId) % 2 == 0)
                EmitBowDust(state.map, state.position + state.direction * 2.2f,
                    state.direction, 4.4f, 18, .58f);
        }

        internal void Launch(Pawn caster, Map map, Vector3 origin, Vector3 direction)
        {
            for (int i = dashes.Count - 1; i >= 0; i--)
                if (caster != null && dashes[i].pawnId == caster.thingIDNumber) dashes.RemoveAt(i);
            direction = NightGuyShockwaveVisual.Heading(direction);
            float safeDistance = 0f;
            for (float distance = .5f; distance <= FollowDistance; distance += .5f)
            {
                if (!(origin + direction * distance).ToIntVec3().InBounds(map)) break;
                safeDistance = distance;
            }
            if (followWaves.Count >= MaximumFollowWaves) followWaves.RemoveAt(0);
            FollowWave wave = new FollowWave
            {
                map = map, origin = origin, direction = direction,
                startTick = Find.TickManager.TicksGame, maximumDistance = safeDistance
            };
            followWaves.Add(wave);
            EmitBowDust(map, origin, direction, 4.4f, 44, 1f);
        }

        internal void TrackImpact(Map map, IntVec3 center, float radius, float progress)
        {
            int now = Find.TickManager.TicksGame;
            ImpactRing ring = null;
            for (int i = 0; i < impactRings.Count; i++)
                if (impactRings[i].map == map && impactRings[i].center == center)
                {
                    ring = impactRings[i];
                    break;
                }
            if (ring == null)
            {
                if (impactRings.Count >= MaximumImpactRings) impactRings.RemoveAt(0);
                ring = new ImpactRing { map = map, center = center };
                impactRings.Add(ring);
            }
            else if (radius < ring.radius - .5f)
            {
                // A later cast at the same cell starts a fresh visual lifetime.
                ring.completeTick = -1;
            }
            ring.radius = radius;
            ring.lastTick = now;
            if (progress >= .999f && ring.completeTick < 0) ring.completeTick = now;
        }

        public override void GameComponentTick()
        {
            base.GameComponentTick();
            int now = Find.TickManager.TicksGame;
            for (int i = dashes.Count - 1; i >= 0; i--)
                if (dashes[i].map == null || now - dashes[i].lastTick > 2)
                    dashes.RemoveAt(i);
            for (int i = impactRings.Count - 1; i >= 0; i--)
            {
                ImpactRing ring = impactRings[i];
                int fadeStart = ring.completeTick >= 0 ? ring.completeTick : ring.lastTick + 3;
                if (ring.map == null || now - fadeStart >= ImpactFadeTicks || now < ring.lastTick)
                    impactRings.RemoveAt(i);
            }
            for (int i = followWaves.Count - 1; i >= 0; i--)
            {
                FollowWave wave = followWaves[i];
                int age = now - wave.startTick;
                if (wave.map == null || age < 0 || age >= FollowDuration)
                {
                    followWaves.RemoveAt(i);
                    continue;
                }
                float progress = Mathf.Clamp01(age / 76f);
                // Fast initial continuation, gradually slowing as pressure dissipates.
                wave.traveled = wave.maximumDistance * (1f - (1f - progress) * (1f - progress));
                if (age <= 76 && age % 3 == 0)
                {
                    float radius = 4.4f + wave.traveled * .31f;
                    int count = Mathf.Clamp(Mathf.RoundToInt(radius * 6f), 28, 68);
                    EmitBowDust(wave.map, wave.origin + wave.direction * wave.traveled,
                        wave.direction, radius, count, 1f);
                }
            }
        }

        public override void GameComponentUpdate()
        {
            base.GameComponentUpdate();
            Map visibleMap = Find.CurrentMap;
            if (visibleMap == null) return;
            int now = Find.TickManager.TicksGame;
            for (int i = 0; i < dashes.Count; i++)
            {
                DashState dash = dashes[i];
                if (dash.map != visibleMap || now - dash.lastTick > 2) continue;
                NightGuyShockwaveVisual.Draw(dash.position + dash.direction * 2.2f,
                    dash.direction, 4.4f, 1f, now, true);
            }
            for (int i = 0; i < followWaves.Count; i++)
            {
                FollowWave wave = followWaves[i];
                if (wave.map != visibleMap) continue;
                int age = now - wave.startTick;
                float fade = age > 76 ? Mathf.Clamp01((FollowDuration - age) / 14f) : 1f;
                NightGuyShockwaveVisual.Draw(wave.origin + wave.direction * wave.traveled,
                    wave.direction, 4.4f + wave.traveled * .31f, fade, now, true);
            }
            for (int i = 0; i < impactRings.Count; i++)
            {
                ImpactRing ring = impactRings[i];
                if (ring.map != visibleMap) continue;
                int fadeStart = ring.completeTick >= 0 ? ring.completeTick : ring.lastTick + 3;
                float fade = Mathf.Clamp01(1f - Mathf.Max(0, now - fadeStart) / (float)ImpactFadeTicks);
                NightGuyShockwaveVisual.DrawImpactRing(ring.center.ToVector3Shifted(),
                    ring.radius, fade, now);
            }
        }

        private void EmitBowDust(Map map, Vector3 front, Vector3 direction,
            float radius, int count, float densityScale)
        {
            if (map == null) return;
            if (dustDef == null) dustDef = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraDust")
                ?? FleckDefOf.DustPuffThick;
            if (heavyDustDef == null) heavyDustDef = DefDatabase<FleckDef>.GetNamedSilentFail("SC_SuperShinraHeavyDust")
                ?? FleckDefOf.DustPuffThick;
            Vector3 center = front - direction * radius;
            Vector3 side = new Vector3(-direction.z, 0f, direction.x);
            for (int i = 0; i < count; i++)
            {
                float angle = Mathf.Lerp(-.5f * Mathf.PI, .5f * Mathf.PI,
                    (i + Rand.Range(.1f, .9f)) / count);
                Vector3 radial = direction * Mathf.Cos(angle) + side * Mathf.Sin(angle);
                Vector3 edge = center + radial * (radius + Rand.Range(-.35f, .4f));
                ThrowDust(map, edge - direction * Rand.Range(.45f, 1.3f),
                    radial, dustDef, Rand.Range(1.5f, 2.3f) * densityScale, false);
                if (i % 2 == 0)
                    ThrowDust(map, edge - direction * Rand.Range(1.25f, 3.4f),
                        radial, heavyDustDef, Rand.Range(2.4f, 3.7f) * densityScale, true);
            }
        }

        private static void ThrowDust(Map map, Vector3 position, Vector3 radial,
            FleckDef def, float size, bool heavy)
        {
            if (!position.ToIntVec3().InBounds(map)) return;
            FleckCreationData dust = FleckMaker.GetDataStatic(position, map, def, size);
            dust.velocityAngle = Mathf.Atan2(radial.x, radial.z) * Mathf.Rad2Deg;
            dust.velocitySpeed = heavy ? 2.2f : 4.1f;
            dust.solidTimeOverride = heavy ? .15f : .08f;
            map.flecks.CreateFleck(dust);
        }
    }
}
