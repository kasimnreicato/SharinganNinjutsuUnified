using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace NinjutsuSystem
{
    // Batched procedural vertex-color water meshes for Water Prison, Water Vortex,
    // Water Wall, and non-fluid fallback Water Bullet / Cutting Wave.
    // All triangles are wound clockwise in XZ so normals point +Y (toward top-down camera).
    internal sealed class WaterArtMeshDrawer : IDisposable
    {
        private const int VertexBudget = 56000;
        private readonly List<Vector3> vertices = new List<Vector3>(2048);
        private readonly List<Color> colors = new List<Color>(2048);
        private readonly List<Vector2> uvs = new List<Vector2>(2048);
        private readonly List<int> indices = new List<int>(4096);
        private Mesh mesh;
        private Material material;

        internal void Clear()
        {
            vertices.Clear();
            colors.Clear();
            uvs.Clear();
            indices.Clear();
        }

        internal bool HasGeometry => indices.Count > 0;

        internal void Draw()
        {
            if (indices.Count == 0) return;
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.MarkDynamic();
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            material ??= MaterialPool.MatFrom(BaseContent.WhiteTex, ShaderDatabase.Transparent, Color.white);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0);
        }

        public void Dispose()
        {
            if (mesh != null)
            {
                UnityEngine.Object.Destroy(mesh);
                mesh = null;
            }
        }

        private void PushVertex(Vector3 p, Color c)
        {
            vertices.Add(p);
            colors.Add(c);
            uvs.Add(new Vector2(.5f, .5f));
        }

        // Filled radial gradient disc. Angle sweeps clockwise in XZ => +Y normal.
        internal void Disc(Vector3 center, float radiusX, float radiusZ, Color inner, Color outer, int segments = 28)
        {
            if (segments < 3 || vertices.Count + segments + 2 > VertexBudget) return;
            int centerIdx = vertices.Count;
            PushVertex(center, inner);
            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i <= segments; i++)
            {
                float a = -i * step;
                PushVertex(new Vector3(center.x + Mathf.Cos(a) * radiusX, center.y, center.z + Mathf.Sin(a) * radiusZ), outer);
            }
            for (int i = 0; i < segments; i++)
            {
                indices.Add(centerIdx);
                indices.Add(centerIdx + 1 + i);
                indices.Add(centerIdx + 2 + i);
            }
        }

        // Annular ring or arc. Sweeps clockwise from startRad by spanRad (>0).
        internal void ArcRing(Vector3 center, float innerR, float outerR, Color inner, Color outer,
            int segments, float startRad = 0f, float spanRad = Mathf.PI * 2f, float stretchX = 1f, float stretchZ = 1f)
        {
            if (segments < 1 || vertices.Count + (segments + 1) * 2 > VertexBudget) return;
            int first = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float a = startRad - t * spanRad;
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                PushVertex(new Vector3(center.x + cos * innerR * stretchX, center.y, center.z + sin * innerR * stretchZ), inner);
                PushVertex(new Vector3(center.x + cos * outerR * stretchX, center.y, center.z + sin * outerR * stretchZ), outer);
            }
            for (int i = 0; i < segments; i++)
            {
                int i0 = first + i * 2;     // inner[i]
                int o0 = i0 + 1;            // outer[i]
                int i1 = i0 + 2;            // inner[i+1]
                int o1 = i0 + 3;            // outer[i+1]
                // inner[i] -> outer[i] -> outer[i+1] has +Y normal when angle decreases
                indices.Add(i0); indices.Add(o0); indices.Add(o1);
                indices.Add(i0); indices.Add(o1); indices.Add(i1);
            }
        }

        // Smooth tapered ribbon along world XZ points.
        internal void Ribbon(Vector3[] pts, int count, float[] halfWidths, Color[] cols)
        {
            if (count < 2 || vertices.Count + count * 2 > VertexBudget) return;
            int first = vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector3 prev = i > 0 ? pts[i - 1] : pts[i];
                Vector3 next = i + 1 < count ? pts[i + 1] : pts[i];
                Vector3 dir = next - prev;
                dir.y = 0f;
                if (dir.sqrMagnitude < 1e-6f) dir = Vector3.right;
                else dir.Normalize();
                Vector3 left = new Vector3(-dir.z, 0f, dir.x);
                float hw = halfWidths[i];
                PushVertex(pts[i] + left * hw, cols[i]);
                PushVertex(pts[i] - left * hw, cols[i]);
            }
            for (int i = 0; i < count - 1; i++)
            {
                int a = first + i * 2, b = a + 1, c = a + 2, d = a + 3;
                indices.Add(a); indices.Add(c); indices.Add(b);
                indices.Add(b); indices.Add(c); indices.Add(d);
            }
        }

        // Oriented quad with distinct top/bottom edge colors (+fwd is "top", +right is "right").
        internal void OrientedQuad(Vector3 center, Vector3 right, Vector3 fwd, float halfW, float halfH,
            Color bottomLeft, Color bottomRight, Color topRight, Color topLeft)
        {
            if (vertices.Count + 4 > VertexBudget) return;
            int first = vertices.Count;
            // Ensure right x fwd points -Y? Check: if right=(1,0,0), fwd=(0,0,1):
            // bl=(-1,0,-1), tl=(-1,0,+1), tr=(+1,0,+1), br=(+1,0,-1).
            // (tl - bl) x (tr - bl) = (0,0,2) x (2,0,2) => y = 2*2 - 0 = +4 > 0 (+Y UPWARD).
            PushVertex(center - right * halfW - fwd * halfH, bottomLeft);
            PushVertex(center - right * halfW + fwd * halfH, topLeft);
            PushVertex(center + right * halfW + fwd * halfH, topRight);
            PushVertex(center + right * halfW - fwd * halfH, bottomRight);
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
            indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
        }

        // Sparkling elongated water droplet (5 verts, 4 tris, +Y normal).
        internal void Droplet(Vector3 pos, Vector3 dir, float radius, float stretch, Color core, Color rim)
        {
            if (vertices.Count + 5 > VertexBudget) return;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
            else dir.Normalize();
            Vector3 left = new Vector3(-dir.z, 0f, dir.x);
            int first = vertices.Count;
            PushVertex(pos, core);
            PushVertex(pos + dir * stretch, rim);
            PushVertex(pos - left * radius, rim);
            PushVertex(pos - dir * stretch * 1.25f, rim);
            PushVertex(pos + left * radius, rim);
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
            indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
            indices.Add(first); indices.Add(first + 3); indices.Add(first + 4);
            indices.Add(first); indices.Add(first + 4); indices.Add(first + 1);
        }
    }

    internal static class WaterArtVisuals
    {
        private static readonly Vector3[] RibbonPts = new Vector3[24];
        private static readonly float[] RibbonWidths = new float[24];
        private static readonly Color[] RibbonCols = new Color[24];

        // Shared luminous anime-water palette matching the upgraded Visuals215 fluid look.
        private static readonly Color DeepOcean = new Color(.035f, .225f, .465f, 1f);
        private static readonly Color Cerulean = new Color(.115f, .545f, .825f, 1f);
        private static readonly Color CrystalAqua = new Color(.42f, .845f, .975f, 1f);
        private static readonly Color FoamWhite = new Color(.92f, .985f, 1.0f, 1f);

        private static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, Mathf.Clamp01(a));

        // 1. Water Prison (水牢之术): 3D pressurized translucent water orb with helical currents,
        //    rising internal bubbles, ground ripples, and crisp crescent specular highlight.
        internal static void DrawPrison(WaterArtMeshDrawer drawer, Vector3 targetPos, int ageTicks, float fade, int now)
        {
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ageTicks / 18f));
            float alpha = fade * grow;
            if (alpha <= .02f) return;

            float time = now / 60f;
            float pulse = 1f + .042f * Mathf.Sin(time * 4.2f);
            float rx = 1.06f * grow * pulse;
            float rz = 1.14f * grow * pulse;

            // Ground refraction pool + expanding ripple ring beneath captive
            Vector3 ground = new Vector3(targetPos.x, AltitudeLayer.MoteLow.AltitudeFor() + .005f, targetPos.z - .18f);
            drawer.Disc(ground, rx * 1.18f, rz * .82f,
                WithAlpha(DeepOcean, .36f * alpha), WithAlpha(Cerulean, 0f), 24);
            float rippleT = (time * .95f) % 1f;
            float rippleR = Mathf.Lerp(.75f, 1.55f, rippleT) * grow;
            float rippleA = (1f - rippleT) * .42f * alpha;
            drawer.ArcRing(ground, rippleR * .86f, rippleR,
                WithAlpha(CrystalAqua, 0f), WithAlpha(FoamWhite, rippleA), 24, 0f, Mathf.PI * 2f, 1f, .76f);

            // Translucent water orb body (clear center so pawn stays readable, rich Fresnel rim)
            Vector3 orb = new Vector3(targetPos.x, AltitudeLayer.MoteOverhead.AltitudeFor() + .006f, targetPos.z + .08f);
            drawer.Disc(orb, rx * .84f, rz * .84f,
                WithAlpha(CrystalAqua, .16f * alpha), WithAlpha(Cerulean, .44f * alpha), 28);
            drawer.ArcRing(orb, rx * .66f, rx * 1.02f,
                WithAlpha(Cerulean, .34f * alpha), WithAlpha(DeepOcean, .66f * alpha), 28, 0f, Mathf.PI * 2f, 1f, rz / Mathf.Max(.01f, rx));
            // Crisp bright outer meniscus rim
            drawer.ArcRing(orb, rx * .92f, rx * 1.04f,
                WithAlpha(CrystalAqua, .58f * alpha), WithAlpha(FoamWhite, 0f), 28, 0f, Mathf.PI * 2f, 1f, rz / Mathf.Max(.01f, rx));

            // 4 helical water currents racing around the orb surface
            Vector3 streamBase = new Vector3(orb.x, orb.y + .004f, orb.z);
            for (int s = 0; s < 4; s++)
            {
                float phase = time * (2.6f + s * .35f) + s * 1.57f;
                float tilt = (s % 2 == 0 ? 1f : -1f) * (.38f + (s / 2) * .22f);
                const int segs = 12;
                for (int k = 0; k < segs; k++)
                {
                    float u = k / (float)(segs - 1);
                    float ang = phase + u * 2.55f;
                    float radial = (.78f + .16f * Mathf.Sin(u * Mathf.PI)) * rx;
                    float lx = Mathf.Cos(ang) * radial;
                    float lz = Mathf.Sin(ang) * radial * (.52f + .38f * Mathf.Abs(Mathf.Sin(phase * .4f + s))) + lx * tilt * .35f;
                    float taper = Mathf.Sin(u * Mathf.PI);
                    RibbonPts[k] = new Vector3(streamBase.x + lx, streamBase.y, streamBase.z + lz);
                    RibbonWidths[k] = (.045f + .085f * taper) * grow;
                    Color baseCol = s % 2 == 0 ? FoamWhite : CrystalAqua;
                    RibbonCols[k] = WithAlpha(baseCol, (.12f + .56f * taper) * alpha);
                }
                drawer.Ribbon(RibbonPts, segs, RibbonWidths, RibbonCols);
            }

            // Rising internal bubbles
            Vector3 bubbleY = new Vector3(orb.x, orb.y + .007f, orb.z);
            for (int b = 0; b < 6; b++)
            {
                float bt = (time * (.72f + (b % 3) * .22f) + b * .173f) % 1f;
                float bx = Mathf.Sin(b * 2.4f + time * 1.8f) * rx * .56f;
                float bz = Mathf.Lerp(-rz * .68f, rz * .66f, bt);
                float br = (.06f + (b % 3) * .028f) * grow;
                float ba = Mathf.Sin(bt * Mathf.PI) * .72f * alpha;
                Vector3 bp = new Vector3(bubbleY.x + bx, bubbleY.y, bubbleY.z + bz);
                drawer.ArcRing(bp, br * .55f, br, WithAlpha(CrystalAqua, ba * .4f), WithAlpha(FoamWhite, ba), 10);
            }

            // Glossy curved specular highlight on upper-left quadrant of the water sphere
            Vector3 specPos = new Vector3(orb.x - rx * .06f, orb.y + .009f, orb.z + rz * .06f);
            drawer.ArcRing(specPos, rx * .62f, rx * .84f,
                WithAlpha(CrystalAqua, .12f * alpha), WithAlpha(FoamWhite, .76f * alpha),
                12, 2.55f, 1.05f, 1f, rz / Mathf.Max(.01f, rx));
        }

        // 2. Water Vortex (水涡流): Multi-arm logarithmic spiral torrent surrounding caster,
        //    with outer breaking whitecaps, swirling eye, and flying spray droplets.
        internal static void DrawVortex(WaterArtMeshDrawer drawer, Vector3 casterPos, float radius, int ageTicks, float fade, int now)
        {
            float grow = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(ageTicks / 16f));
            float alpha = fade * grow;
            if (alpha <= .02f) return;

            float time = now / 60f;
            float r = Mathf.Max(1.4f, radius) * grow;
            Vector3 basePos = new Vector3(casterPos.x, AltitudeLayer.MoteLow.AltitudeFor() + .006f, casterPos.z);

            // Base swirling ocean basin (deep cobalt core -> vibrant cerulean -> feathered outer rim)
            drawer.Disc(basePos, r * .68f, r * .68f,
                WithAlpha(DeepOcean, .52f * alpha), WithAlpha(Cerulean, .42f * alpha), 32);
            drawer.ArcRing(basePos, r * .55f, r * 1.06f,
                WithAlpha(Cerulean, .44f * alpha), WithAlpha(CrystalAqua, 0f), 32);

            // Inner glowing vortex eye ring
            Vector3 eyePos = new Vector3(basePos.x, basePos.y + .003f, basePos.z);
            drawer.ArcRing(eyePos, r * .24f, r * .44f,
                WithAlpha(DeepOcean, .15f * alpha), WithAlpha(CrystalAqua, .56f * alpha), 24);

            // 6 logarithmic spiral current arms spinning rapidly around caster
            Vector3 armPos = new Vector3(basePos.x, basePos.y + .006f, basePos.z);
            const int armCount = 6;
            const int armSegs = 16;
            for (int arm = 0; arm < armCount; arm++)
            {
                bool foamArm = arm % 2 == 0;
                float baseAngle = arm * (Mathf.PI * 2f / armCount) - time * (foamArm ? 3.8f : 3.2f);
                for (int k = 0; k < armSegs; k++)
                {
                    float u = k / (float)(armSegs - 1);
                    float dist = Mathf.Lerp(r * .22f, r * .98f, u);
                    float ang = baseAngle - u * 2.85f + Mathf.Sin(time * 4.5f + arm + u * 4f) * .09f;
                    float taper = Mathf.Sin(u * Mathf.PI);
                    RibbonPts[k] = new Vector3(armPos.x + Mathf.Cos(ang) * dist, armPos.y, armPos.z + Mathf.Sin(ang) * dist);
                    RibbonWidths[k] = r * (foamArm ? .062f : .095f) * (.28f + .82f * taper);
                    Color col = foamArm
                        ? Color.Lerp(CrystalAqua, FoamWhite, .45f + .55f * taper)
                        : Color.Lerp(Cerulean, CrystalAqua, .35f + .55f * taper);
                    RibbonCols[k] = WithAlpha(col, (.14f + (foamArm ? .68f : .48f) * taper) * alpha);
                }
                drawer.Ribbon(RibbonPts, armSegs, RibbonWidths, RibbonCols);
            }

            // Outer whitecap breaking rim arcs
            Vector3 rimPos = new Vector3(basePos.x, basePos.y + .009f, basePos.z);
            for (int k = 0; k < 4; k++)
            {
                float start = time * 2.4f + k * (Mathf.PI * .5f);
                float pulseR = r * (.84f + .06f * Mathf.Sin(time * 5.2f + k * 1.9f));
                drawer.ArcRing(rimPos, pulseR * .86f, pulseR * 1.03f,
                    WithAlpha(CrystalAqua, 0f), WithAlpha(FoamWhite, .62f * alpha), 10, start, .95f);
            }

            // Orbiting spray droplets kicked off the vortex perimeter
            Vector3 dropBase = new Vector3(basePos.x, AltitudeLayer.Projectile.AltitudeFor() + .01f, basePos.z);
            for (int d = 0; d < 12; d++)
            {
                float dt = (time * 1.35f + d * .083f) % 1f;
                float ang = d * .5236f - time * 3.1f - dt * .85f;
                float dist = r * (.55f + .54f * dt);
                float lift = Mathf.Sin(dt * Mathf.PI) * .38f;
                Vector3 dp = new Vector3(dropBase.x + Mathf.Cos(ang) * dist, dropBase.y, dropBase.z + Mathf.Sin(ang) * dist + lift);
                Vector3 tangent = new Vector3(Mathf.Sin(ang), 0f, -Mathf.Cos(ang));
                float da = Mathf.Sin(dt * Mathf.PI) * .82f * alpha;
                drawer.Droplet(dp, tangent, .075f, .17f, WithAlpha(FoamWhite, da), WithAlpha(CrystalAqua, da * .2f));
            }
        }

        // 3. Water Wall (水阵壁): Continuous surging pressurized water curtain with base mist,
        //    vertical rushing caustics, rolling whitecap crest, and erupting droplets.
        internal static void DrawWaterWallSegment(WaterArtMeshDrawer drawer, Vector3 origin,
            float envelope, float phase, float yaw, float width)
        {
            if (envelope <= .02f) return;
            float rad = yaw * Mathf.Deg2Rad;
            // Match Quaternion.Euler(0, yaw, 0) * Vector3.right / Vector3.forward
            // Note: in Unity, Euler(0, yaw, 0) rotates (1,0,0) -> (cos, 0, -sin) and (0,0,1) -> (sin, 0, cos).
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            Vector3 right = new Vector3(cos, 0f, -sin);
            Vector3 fwd = new Vector3(sin, 0f, cos);

            // Slight overlap between adjacent segments so the wall forms one unbroken curtain.
            float halfW = Mathf.Max(.58f, width * .62f);
            float wallThickness = (.72f + .26f * envelope) * (.94f + .06f * Mathf.Sin(phase * 1.4f));
            float lift = (.42f + .58f * envelope);

            // Layer 1: Ground churning base mist & foam cushion
            Vector3 basePos = new Vector3(origin.x, AltitudeLayer.MoteLow.AltitudeFor() + .004f, origin.z);
            drawer.OrientedQuad(basePos, right, fwd, halfW * 1.08f, wallThickness * 1.05f,
                WithAlpha(CrystalAqua, 0f), WithAlpha(CrystalAqua, 0f),
                WithAlpha(FoamWhite, .42f * envelope), WithAlpha(FoamWhite, .42f * envelope));
            drawer.OrientedQuad(basePos - fwd * (wallThickness * .32f), right, fwd, halfW * 1.06f, wallThickness * .55f,
                WithAlpha(DeepOcean, 0f), WithAlpha(DeepOcean, 0f),
                WithAlpha(Cerulean, .48f * envelope), WithAlpha(Cerulean, .48f * envelope));

            // Layer 2: Main pressurized translucent ocean-blue water wall body
            float waveA = .5f + .5f * Mathf.Sin(phase * 2.4f);
            float waveB = .5f + .5f * Mathf.Sin(phase * 2.4f + 1.15f);
            Vector3 bodyPos = new Vector3(origin.x, AltitudeLayer.MoteLow.AltitudeFor() + .010f, origin.z)
                + fwd * (.16f * lift);
            Color botL = WithAlpha(Color.Lerp(DeepOcean, Cerulean, .30f + .25f * waveA), .78f * envelope);
            Color botR = WithAlpha(Color.Lerp(DeepOcean, Cerulean, .30f + .25f * waveB), .78f * envelope);
            Color topL = WithAlpha(Color.Lerp(Cerulean, CrystalAqua, .45f + .35f * waveB), .86f * envelope);
            Color topR = WithAlpha(Color.Lerp(Cerulean, CrystalAqua, .45f + .35f * waveA), .86f * envelope);
            drawer.OrientedQuad(bodyPos, right, fwd, halfW * 1.04f, wallThickness * .78f * lift,
                botL, botR, topR, topL);

            // Layer 3: Animated vertical rushing water streams / caustic ribs inside the curtain
            Vector3 ribBase = new Vector3(origin.x, AltitudeLayer.MoteLow.AltitudeFor() + .014f, origin.z);
            for (int r = -1; r <= 1; r++)
            {
                float lat = r * halfW * .56f + Mathf.Sin(phase * 1.9f + r * 2.1f) * .08f;
                float flow = (phase * .55f + (r + 2) * .31f) % 1f;
                float span = wallThickness * (.48f + .34f * Mathf.Sin(flow * Mathf.PI)) * lift;
                Vector3 rp = ribBase + right * lat + fwd * (Mathf.Lerp(-.28f, .44f, flow) * lift);
                float ra = Mathf.Sin(flow * Mathf.PI) * .56f * envelope;
                drawer.OrientedQuad(rp, right, fwd, .11f, span * .5f,
                    WithAlpha(Cerulean, 0f), WithAlpha(Cerulean, 0f),
                    WithAlpha(FoamWhite, ra), WithAlpha(FoamWhite, ra));
            }

            // Layer 4: Rolling bright whitecap crest ridge along top of the wall
            float crestSway = .08f * Mathf.Sin(phase * 3.1f);
            Vector3 crestPos = new Vector3(origin.x, AltitudeLayer.MoteLow.AltitudeFor() + .018f, origin.z)
                + fwd * ((wallThickness * .66f + .16f) * lift + crestSway);
            drawer.OrientedQuad(crestPos, right, fwd, halfW * 1.06f, .34f * lift,
                WithAlpha(CrystalAqua, .35f * envelope), WithAlpha(CrystalAqua, .35f * envelope),
                WithAlpha(FoamWhite, .84f * envelope), WithAlpha(FoamWhite, .84f * envelope));
            drawer.OrientedQuad(crestPos + fwd * (.22f * lift), right, fwd, halfW * 1.02f, .24f * lift,
                WithAlpha(FoamWhite, .62f * envelope), WithAlpha(FoamWhite, .62f * envelope),
                WithAlpha(FoamWhite, 0f), WithAlpha(FoamWhite, 0f));

            // Layer 5: Periodic surging spray droplets off the wall crest
            for (int d = 0; d < 2; d++)
            {
                float dt = (phase * .42f + d * .5f) % 1f;
                float lat = (d == 0 ? -.42f : .42f) * halfW + Mathf.Sin(phase * 2.7f + d * 3f) * .18f;
                Vector3 dp = crestPos + right * lat + fwd * (dt * .48f * lift) + new Vector3(0f, .005f, 0f);
                float da = Mathf.Sin(dt * Mathf.PI) * .74f * envelope;
                drawer.Droplet(dp, fwd, .06f, .14f, WithAlpha(FoamWhite, da), WithAlpha(CrystalAqua, da * .18f));
            }
        }

        // 4. Legacy non-fluid Water Bullet orb (when Visuals215 is disabled in Mod Settings)
        internal static void DrawLegacyBullet(WaterArtMeshDrawer drawer, Vector3 pos, Vector3 dir, int now)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) dir = Vector3.right;
            else dir.Normalize();
            Vector3 left = new Vector3(-dir.z, 0f, dir.x);
            float time = now / 60f;
            Vector3 p = new Vector3(pos.x, AltitudeLayer.MoteOverhead.AltitudeFor() + .01f, pos.z);

            // Trailing wake ribbon
            const int segs = 6;
            for (int k = 0; k < segs; k++)
            {
                float u = k / (float)(segs - 1);
                float sway = Mathf.Sin(time * 18f - u * 5f) * .12f * u;
                RibbonPts[k] = p - dir * (u * 1.45f) + left * sway;
                RibbonWidths[k] = Mathf.Lerp(.42f, .06f, u);
                RibbonCols[k] = WithAlpha(Color.Lerp(Cerulean, FoamWhite, .35f * (1f - u)), (1f - u) * .68f);
            }
            drawer.Ribbon(RibbonPts, segs, RibbonWidths, RibbonCols);

            // Pressurized orb head
            drawer.Disc(p, .62f, .62f, WithAlpha(CrystalAqua, .92f), WithAlpha(DeepOcean, .68f), 20);
            drawer.ArcRing(p + dir * .08f, .32f, .54f, WithAlpha(CrystalAqua, .2f), WithAlpha(FoamWhite, .85f), 12, .6f, 1.8f);
        }
    }
}
