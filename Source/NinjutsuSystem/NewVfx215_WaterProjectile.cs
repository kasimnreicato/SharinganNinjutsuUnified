using System;
using UnityEngine;

namespace NinjutsuSystem.Visuals215
{
internal readonly struct WaterShotWall
{
    internal readonly float Ax, Ay, Bx, By, Width;
    internal WaterShotWall(float ax,float ay,float bx,float by,float width)
    {Ax=ax;Ay=ay;Bx=bx;By=by;Width=width;}
}
// Water stays cohesive in flight. On the first contact, its existing
// footprint and momentum become the initial state of the fluid solver.
internal sealed class WaterProjectile
{
    private const float Start = .032f, Launch = .068f, Acceleration = .12f, FullSize = .25f;
    private const float TailStretch = 1.31f, TailPinch = .39f;
    private readonly P2 origin, direction, side;
    private readonly float size, width, speed, visualScale;
    private readonly float touchdown;
    private readonly bool hitWall;
    internal P2 Impact { get; }

    private bool released;
    private P2 center;
    private float visualTime, headGrowth, visibility, feed;
    private bool flying;

    internal WaterProjectile(P2 caster, P2 aim, float rangeScale, float widthScale, int level,
        float detail, WaterShotWall[] walls, float visualScale)
    {
        this.visualScale = visualScale;
        P2 delta = aim - caster;
        direction = delta.Unit;
        origin = caster + direction * Math.Min(1.05f * visualScale, delta.Length * .5f);
        side = new(-direction.y, direction.x);
        size = (2.8f + level * .22f) * detail * visualScale;
        width = size * .62f * widthScale;
        speed = (65 + level * 3f) * visualScale;
        float range = Math.Max(0, Math.Min(delta.Length * rangeScale, 115 * visualScale) - (origin - caster).Length);
        touchdown = TimeAtDistance(range);
        Impact = origin + direction * range;
        if (walls.Length == 0) return;

        P2[] outline = new P2[64];
        for (int i = 0; i < outline.Length; i++)
        {
            float angle = i * M.TAU / outline.Length;
            float u = M.Cos(angle);
            if (u < 0) u *= TailStretch;
            float v = M.Sin(angle) / VerticalProfile(u);
            outline[i] = direction * (u * size) + side * (v * width);
        }

        // At launch, both the size and position change. Sweep short
        // intervals until the water reaches its full size.
        float growthEnd = Math.Min(touchdown, FullSize);
        for (float first = Start; first < growthEnd;)
        {
            float last = Math.Min(first + .0125f, growthEnd);
            P2 at = CenterAt(first), end = CenterAt(last);
            if (Sweep(outline, walls, at, end, Growth(first), Growth(last), out float fraction))
            {
                touchdown = first + (last - first) * fraction;
                Impact = at + (end - at) * fraction;
                hitWall = true;
                return;
            }
            first = last;
        }

        if (touchdown > FullSize)
        {
            P2 fullCenter = CenterAt(FullSize);
            if (Sweep(outline, walls, fullCenter, Impact, 1, 1, out float fraction))
            {
                Impact = fullCenter + (Impact - fullCenter) * fraction;
                touchdown = TimeAtDistance(Dot(Impact - origin, direction));
                hitWall = true;
            }
        }
    }

    // A swept separating-axis test between the water outline and each
    // solid rectangle. The ends are flat, like the walls drawn on screen.
    private static bool Sweep(P2[] outline, WaterShotWall[] walls, P2 start, P2 end,
        float initialSize, float finalSize, out float hit)
    {
        hit = float.PositiveInfinity;
        foreach (var wall in walls)
        {
            P2 a = new(wall.Ax, wall.Ay), b = new(wall.Bx, wall.By);
            P2 center = (a + b) * .5f;
            P2 tangent = (b - a).Unit, normal = new(-tangent.y, tangent.x);
            float halfLength = (b - a).Length * .5f, halfWidth = wall.Width * .5f;
            float enter = 0, exit = 1;

            bool Holds(P2 axis)
            {
                float lower = float.PositiveInfinity, upper = float.NegativeInfinity;
                foreach (P2 vertex in outline)
                {
                    float value = Dot(vertex, axis);
                    lower = Math.Min(lower, value);
                    upper = Math.Max(upper, value);
                }

                float extent = Math.Abs(Dot(axis, tangent)) * halfLength +
                    Math.Abs(Dot(axis, normal)) * halfWidth;
                float p0 = Dot(start - center, axis), p1 = Dot(end - center, axis);
                return Restrict(p0 + initialSize * upper + extent, p1 + finalSize * upper + extent, ref enter, ref exit) &&
                    Restrict(extent - p0 - initialSize * lower, extent - p1 - finalSize * lower, ref enter, ref exit);
            }

            if (!Holds(tangent) || !Holds(normal)) continue;
            bool intersects = true;
            for (int i = 0; i < outline.Length; i++)
            {
                P2 edge = outline[(i + 1) % outline.Length] - outline[i];
                if (Holds(new P2(-edge.y, edge.x).Unit)) continue;
                intersects = false;
                break;
            }
            if (intersects) hit = Math.Min(enter, hit);
        }
        return !float.IsInfinity(hit) && !float.IsNaN(hit);
    }

    private static bool Restrict(float start, float end, ref float enter, ref float exit)
    {
        if (start < 0)
        {
            if (end < 0) return false;
            enter = Math.Max(enter, -start / (end - start));
        }
        else if (end < 0)
        {
            exit = Math.Min(exit, start / (start - end));
        }
        return enter <= exit;
    }

    internal float Advance(float time, float elapsed, WaterScene scene, Func<float, float, P2> world,
        float scaleX, float scaleY)
    {
        visualTime = time;
        flying = time > Start && time < touchdown;
        if (flying)
        {
            center = CenterAt(time);
            headGrowth = Growth(time);
            visibility = WMath.Smooth(Start, .165f, time);
            feed = WMath.Smooth(Start, .113f, time) * (1 - WMath.Smooth(.18f, .335f, time));
        }
        if (time < touchdown) return 0;

        if (!released)
        {
            released = true;
            ReleaseToFluid(scene, world, scaleX, scaleY);
        }
        // The new water only advances for the portion of this frame after
        // it detached. Stepping a full frame would add a visible jump.
        return Math.Max(0, Math.Min(elapsed, time - touchdown));
    }

    private void ReleaseToFluid(WaterScene scene, Func<float, float, P2> world, float scaleX, float scaleY)
    {
        WaterLayer layer = scene.jet;
        float growth = Growth(touchdown);
        float flightSpeed = speed * (1 - WMath.Exp(-Math.Max(0, touchdown - Launch) / Acceleration));
        float depth = (.58f + size / visualScale * .13f) * growth;
        float carry = flightSpeed * (hitWall ? .63f : .32f);

        float impactSumX = 0f, impactSumY = 0f;
        int impactCount = 0;

        for (int iy = 0; iy < layer.h; iy++)
        for (int ix = 0; ix < layer.w; ix++)
        {
            int i = iy * layer.w + ix;
            if (layer.solid[i]) continue;
            P2 delta = world(ix + .5f, iy + .5f) - Impact;
            float x = Dot(delta, direction), y = Dot(delta, side);
            float radius = HeadRadius(x / (size * growth), y / (width * growth));
            if (radius >= 1) continue;
            float h = depth * (1 - WMath.Smooth(.45f, 1, radius));
            float spread = hitWall ? 0 : 1.65f;
            layer.depth[i] += h;
            layer.qx[i] += h * (carry + x * spread) / scaleX;
            layer.qy[i] += h * y * spread / scaleY;
            layer.foam[i] = Math.Max(layer.foam[i], .80f * (1 - radius * .70f));
            scene.impact[i] = Math.Max(scene.impact[i], 1.18f * (1 - radius * .55f));
            impactSumX += ix + .5f;
            impactSumY += iy + .5f;
            impactCount++;
        }
        layer.Refresh();

        if (impactCount > 0)
        {
            float cx = impactSumX / impactCount;
            float cy = impactSumY / impactCount;
            int burstDrops = hitWall ? 34 : 26;
            for (int k = 0; k < burstDrops && scene.drops.Count < 260; k++)
            {
                float angle = k * M.TAU / burstDrops + (scene.Random() - .5f) * .28f;
                float spd = (14f + scene.Random() * 24f) * scene.scale;
                scene.drops.Add(new WaterDrop
                {
                    x = cx + M.Cos(angle) * .8f * scene.scale,
                    y = cy + M.Sin(angle) * .8f * scene.scale,
                    z = (.35f + scene.Random() * .4f) * scene.scale,
                    vx = M.Cos(angle) * spd + (hitWall ? -10f : 6f) * scene.scale,
                    vy = M.Sin(angle) * spd,
                    vz = (10f + scene.Random() * 11f) * scene.scale,
                    r = (.19f + scene.Random() * .26f) * scene.scale
                });
            }
            for (int k = 0; k < 10 && scene.crests.Count < 128; k++)
            {
                float angle = k * M.TAU / 10f + scene.Random() * .35f;
                scene.crests.Add(new WaterCrest
                {
                    x = cx + M.Cos(angle) * 1.4f * scene.scale,
                    y = cy + M.Sin(angle) * 1.4f * scene.scale,
                    nx = M.Cos(angle),
                    ny = M.Sin(angle),
                    r = (.95f + scene.Random() * .95f) * scene.scale,
                    life = .34f + scene.Random() * .28f,
                    strength = .95f
                });
            }
        }
    }

    private float TimeAtDistance(float distance)
    {
        float low = 0, high = distance / speed + Acceleration + .02f;
        for (int i = 0; i < 20; i++)
        {
            float mid = (low + high) * .5f;
            if (Travel(mid) < distance) low = mid; else high = mid;
        }
        return Launch + high;
    }

    private float Travel(float seconds) => speed * (seconds - Acceleration * (1 - WMath.Exp(-seconds / Acceleration)));
    private P2 CenterAt(float time) => origin + direction * Travel(Math.Max(0, time - Launch));
    private static float Growth(float time) => .11f + .89f * WMath.Smooth(Start, FullSize, time);
    private static float VerticalProfile(float u) => WMath.Sqrt(u < 0 ? 1 - u * TailPinch : 1);
    private static float HeadRadius(float u, float v)
    {
        float along = u < 0 ? u / TailStretch : u;
        float across = v * VerticalProfile(u);
        return WMath.Sqrt(along * along + across * across);
    }

    internal Color Shade(P2 pixel)
    {
        if (!flying) return Color.clear;
        P2 delta = pixel - center, sourceDelta = pixel - origin;
        float u = Dot(delta, direction) / (size * headGrowth);
        float v = Dot(delta, side) / (width * headGrowth);
        float head = (1 - WMath.Smooth(.86f, 1, HeadRadius(u, v))) * visibility;

        // A narrow mouth-fed neck joins the growing head and pinches off.
        float along = Dot(sourceDelta, direction), lateral = Math.Abs(Dot(sourceDelta, side));
        float reach = Math.Max(.55f * visualScale, (center - origin).Length);
        float neckWidth = visualScale * (.18f + .37f * WMath.Smooth(0, reach, along)) * Math.Max(.22f, feed);
        float edge = 1 - WMath.Smooth(neckWidth * .52f, neckWidth, lateral);
        float neck = feed * edge * WMath.Smooth(-.25f * visualScale, .13f * visualScale, along) * (1 - WMath.Smooth(reach, reach + .35f * visualScale, along));
        if (head < .001f && neck < .001f) return Color.clear;
        float r = HeadRadius(u, v);
        float rim = WMath.Smooth(.58f, .96f, r) * head;
        float specular = WMath.Exp(-((u - .42f) * (u - .42f) * 4.2f + (v + .34f) * (v + .34f) * 16f));
        float helixA = Mathf.Pow(.5f + .5f * M.Sin(u * 16f + v * 5.5f - visualTime * 46f), 4f);
        float helixB = Mathf.Pow(.5f + .5f * M.Sin(u * 12f - v * 6.5f - visualTime * 34f + 1.7f), 5f);
        float frontGlow = WMath.Smooth(.45f, .95f, u) * head;
        float highlight = M.Clamp(specular * .78f + helixA * .26f + helixB * .20f + frontGlow * .34f);
        float lit = Math.Max(highlight, neck * .62f);
        var deep = new Color(.045f, .285f, .595f);
        var aqua = new Color(.22f, .72f, .95f);
        var foam = new Color(.92f, .985f, 1.0f);
        var color = Color.Lerp(deep, aqua, M.Clamp(.32f + lit * .68f + rim * .25f));
        color = Color.Lerp(color, foam, M.Clamp(specular * .85f + frontGlow * .42f + helixA * .30f));
        color.a = Math.Max(head * (.82f + highlight * .16f), neck * .86f);
        return color;
    }

    private P2 previousHead, latestHead;
    private bool hasPassage;
    private float passageLength, firstPassageSize, latestPassageSize;

    internal void PreparePassage(float time, float window)
    {
        float first = Math.Max(Start, time - window), last = Math.Min(time, touchdown);
        hasPassage=last>first;
        if(!hasPassage)return;
        previousHead=CenterAt(first);
        latestHead=CenterAt(last);
        passageLength=(latestHead-previousHead).Length;
        firstPassageSize=Growth(first);
        latestPassageSize=Growth(last);
    }

    internal float Passage(P2 point)
    {
        if(!hasPassage)return 0;
        float progress=passageLength<.001f?1:M.Clamp(Dot(point-previousHead,direction)/passageLength);
        P2 delta=point-(previousHead+(latestHead-previousHead)*progress);
        float growth=M.Lerp(firstPassageSize,latestPassageSize,progress);
        return .62f * (1 - WMath.Smooth(.52f, 1, HeadRadius(
            Dot(delta, direction) / (size * growth), Dot(delta, side) / (width * growth))));
    }

    private static float Dot(P2 a, P2 b) => a.x * b.x + a.y * b.y;
}
}