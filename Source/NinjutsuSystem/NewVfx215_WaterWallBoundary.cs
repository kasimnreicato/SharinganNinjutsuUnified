using System;
using System.Collections.Generic;
namespace NinjutsuSystem.Visuals215
{
    internal sealed class WaterWallBoundary
    {
        private readonly struct Contact
        {
            internal readonly int Cell, XWall, YWall;
            internal readonly P2 Normal;
            internal Contact(int cell, P2 normal, int xWall, int yWall)
            { Cell=cell;Normal=normal;XWall=xWall;YWall=yWall; }
        }
        private readonly Contact[] contacts;
        private readonly struct Step
        {
            internal readonly int Cell;
            internal readonly float Distance;
            internal Step(int cell, float distance) { Cell=cell;Distance=distance; }
        }
        private readonly (Step Forward, Step Backward)[] wallSteps;
        private readonly (int Cell, float Depth, float X, float Y, float Foam)[] pending;
        private readonly P2[] normals;
        private readonly float scaleX;
        private readonly float scaleY;
        internal double ReflectedImpulse { get; private set; }

        internal WaterWallBoundary(WaterLayer layer, Func<P2, P2> wallNormal, Func<float, float, P2> world,
            P2 forward, P2 side, float scaleX, float scaleY)
        {
            this.scaleX = scaleX;
            this.scaleY = scaleY;
            normals = new P2[layer.n];
            var points = new List<Contact>();

            for (int y = 0; y < layer.h; y++)
            for (int x = 0; x < layer.w; x++)
            {
                int cell = y * layer.w + x;
                if (layer.solid[cell]) continue;
                int xWall = (x + 1 < layer.w && layer.solid[cell + 1] ? 1 : 0)
                          - (x > 0 && layer.solid[cell - 1] ? 1 : 0);
                int yWall = (y + 1 < layer.h && layer.solid[cell + layer.w] ? 1 : 0)
                          - (y > 0 && layer.solid[cell - layer.w] ? 1 : 0);

                P2 p = world(x + .5f, y + .5f);
                P2 normal = wallNormal(p);
                if (normal.Length < .01f) continue;
                P2 local = new(Dot(normal, forward), Dot(normal, side));
                normals[cell] = local;
                if (xWall != 0 || yWall != 0) points.Add(new Contact(cell, local, xWall, yWall));
            }
            contacts = points.ToArray();
            wallSteps = new (Step, Step)[contacts.Length];
            pending = new (int, float, float, float, float)[contacts.Length];
            for (int i = 0; i < contacts.Length; i++)
            {
                Contact contact = contacts[i];
                P2 tangent = new(-contact.Normal.y, contact.Normal.x);
                wallSteps[i] = (NextAlongFace(layer, contact, tangent), NextAlongFace(layer, contact, tangent * -1));
            }
        }

        private Step NextAlongFace(WaterLayer layer, Contact contact, P2 tangent)
        {
            int x = contact.Cell % layer.w, y = contact.Cell / layer.w;
            float best = .78f;
            Step result = new(-1, 0);
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx == 0 && dy == 0) || layer.Blocked(x + dx, y + dy)) continue;
                if (dx != 0 && dy != 0 && layer.Blocked(x + dx, y) && layer.Blocked(x, y + dy)) continue;
                int i = (y + dy) * layer.w + x + dx;
                if (Dot(normals[i], contact.Normal) < .85f) continue;
                P2 displacement = new(dx * scaleX, dy * scaleY);
                float alignment = Dot(displacement.Unit, tangent);
                if (alignment <= best) continue;
                best = alignment;
                result = new(i, Dot(displacement, tangent));
            }
            return result;
        }

        // A diagonal face crosses the Cartesian steps. Carry the slip flux
        // through the next wettable cell along the face in the same layer.
        internal void CarryAlongFace(WaterLayer layer, float dt)
        {
            int transfers = 0;
            for (int index = 0; index < contacts.Length; index++)
            {
                ref readonly Contact contact = ref contacts[index];
                if (Math.Abs(contact.Normal.x * contact.Normal.y) < .06f) continue;
                int i = contact.Cell;
                float depth = layer.depth[i];
                if (depth < .003f) continue;
                float along = (-layer.qx[i] * scaleX * contact.Normal.y + layer.qy[i] * scaleY * contact.Normal.x) / depth;
                Step next = along >= 0 ? wallSteps[index].Forward : wallSteps[index].Backward;
                if (next.Cell < 0) continue;

                float fraction = 1 - WMath.Exp(-4.05f * dt * Math.Abs(along) / next.Distance);
                float h = depth * fraction, x = layer.qx[i] * fraction, y = layer.qy[i] * fraction;
                layer.depth[i] -= h;
                layer.qx[i] -= x;
                layer.qy[i] -= y;
                pending[transfers++] = (next.Cell, h, x, y, h * layer.foam[i]);
            }
            for (int i = 0; i < transfers; i++)
            {
                var move = pending[i];
                float oldDepth = layer.depth[move.Cell];
                float totalDepth = oldDepth + move.Depth;
                if (totalDepth <= 0) continue;
                layer.foam[move.Cell] = (oldDepth * layer.foam[move.Cell] + move.Foam) / totalDepth;
                layer.depth[move.Cell] = totalDepth;
                layer.qx[move.Cell] += move.X;
                layer.qy[move.Cell] += move.Y;
            }
        }

        // The grid still enforces zero mass flux through solid faces. Its
        // reflected momentum is replaced by a single impulse along the true
        // wall normal so an oblique jet keeps its downstream velocity.
        internal void KeepWallPressure(WaterLayer layer, float dt, bool vertical, float[] along, float[] next)
        {
            foreach (var contact in contacts)
            {
                // A grid-aligned face already gets the correct reflection
                // from the original Rusanov flux.
                if (Math.Abs(contact.Normal.x * contact.Normal.y) < .06f) continue;
                int direction = vertical ? contact.YWall : contact.XWall;
                if (direction == 0) continue;
                int i = contact.Cell;
                float h = layer.depth[i];
                if (h < 1e-7f) continue;
                float q = along[i], velocity = q / h;
                float signal = Math.Abs(velocity) + WMath.Sqrt(layer.g * h);
                float reflection = direction * q * velocity + signal * q;
                next[i] += dt * reflection;
            }
        }

        internal void Redirect(WaterLayer layer, float dt)
        {
            for (int index = 0; index < contacts.Length; index++)
            {
                ref readonly Contact contact = ref contacts[index];
                int i = contact.Cell;
                float depth = layer.depth[i];
                if (depth < .0003f) continue;
                P2 normal = contact.Normal;
                bool gridAligned = Math.Abs(normal.x * normal.y) < .06f;
                float worldX = layer.qx[i] * scaleX;
                float worldY = layer.qy[i] * scaleY;
                float normalMomentum = worldX * normal.x + worldY * normal.y;
                if (normalMomentum >= 0) continue;

                float closing = -normalMomentum / depth;
                float wet = WMath.Smooth(.005f, .065f, depth);
                // Energetic backwash rebound off the wall so reflected water actively
                // surges back to meet and collide with the incoming source stream.
                float restitution = .38f * wet * WMath.Smooth(.45f, 4.2f, closing);
                float reach = Math.Abs(normal.x) * scaleX + Math.Abs(normal.y) * scaleY;
                float contactTime = dt * (closing + WMath.Sqrt(layer.g * depth) * reach) / Math.Max(.1f, reach);
                float response = gridAligned ? 3.2f : 10f;
                float impulse = -normalMomentum * (1 + restitution) * (1 - WMath.Exp(-response * contactTime));
                float along = (-worldX * normal.y + worldY * normal.x) / depth;
                float normalAfter = (normalMomentum + impulse) / depth;

                // Oblique impacts turn cleanly downstream; perpendicular (stagnation)
                // impacts fan outward along the wall face down the tangential depth gradient.
                float speed = WMath.Len(along, closing);
                float obliqueTurning = WMath.Smooth(.06f, .40f, Math.Abs(along) / Math.Max(1e-5f, speed));
                var steps = wallSteps[index];
                float dFwd = steps.Forward.Cell >= 0 ? layer.depth[steps.Forward.Cell] : depth;
                float dBwd = steps.Backward.Cell >= 0 ? layer.depth[steps.Backward.Cell] : depth;
                float tangGrad = dBwd - dFwd; // positive => lower depth in +tangent (Forward)
                float gradStrength = WMath.Smooth(.002f, .08f, Math.Abs(tangGrad));
                float turning = Math.Max(obliqueTurning, .58f * gradStrength);

                float dirSign;
                if (Math.Abs(along) > closing * .10f) dirSign = along < 0 ? -1f : 1f;
                else if (Math.Abs(tangGrad) > 1e-4f) dirSign = tangGrad > 0 ? 1f : -1f;
                else dirSign = ((i & 1) == 0) ? 1f : -1f;

                float released = Math.Max(0, closing * closing - normalAfter * normalAfter);
                float alongAfter = dirSign * WMath.Sqrt(along * along + released * turning * .72f);
                float sideways = (alongAfter - along) * depth;
                layer.qx[i] += (normal.x * impulse - normal.y * sideways) / scaleX;
                layer.qy[i] += (normal.y * impulse + normal.x * sideways) / scaleY;
                ReflectedImpulse += impulse;
            }
        }

        internal float Grazing(WaterLayer layer, int i)
        {
            P2 normal = normals[i];
            if (normal.Length < .01f) return 0;
            float x = layer.qx[i] * scaleX, y = layer.qy[i] * scaleY;
            float speed = WMath.Len(x, y);
            if (speed < .00001f) return 0;
            float tangential = Math.Abs(-normal.y * x + normal.x * y) / speed;
            return tangential * WMath.Smooth(2, 14, speed / Math.Max(.002f, layer.depth[i]));
        }

        private static float Dot(P2 a, P2 b) => a.x * b.x + a.y * b.y;
    }
}