using System;
using System.Collections.Generic;
using RoadsterRace.Core.Track;
using P = RoadsterRace.Core.Track.TrackPoint;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Geometry
{
    public sealed partial class TrackQueries
    {
        private readonly Box[] boxes;
        private readonly struct Box
        {
            private readonly double x0, x1, z0, z1;
            public readonly double Area;
            public Box(IReadOnlyList<P> v)
            {
                x0 = x1 = v[0].X;
                z0 = z1 = v[0].Z;
                Area = 0;
                for (int i = 0; i < v.Count; i++)
                {
                    var a = v[i];
                    var b = v[(i + 1) % v.Count];
                    x0 = Min(x0, a.X);
                    x1 = Max(x1, a.X);
                    z0 = Min(z0, a.Z);
                    z1 = Max(z1, a.Z);
                    Area = Area + a.X * b.Z - b.X * a.Z;
                }
            }
            public bool Overlaps(P a, P b, double radius) =>
                Max(a.X, b.X) + radius >= x0 && Min(a.X, b.X) - radius <= x1 &&
                Max(a.Z, b.Z) + radius >= z0 && Min(a.Z, b.Z) - radius <= z1;
        }

        private static P Closest(P p, P a, P b) => Mix(a, b, Clamp(Fraction(p, a, b)));

        private static (P Axis, P Edge, double Gap) Pair(P a, P b, P c, P d)
        {
            double x = b.X - a.X, z = b.Z - a.Z, u = d.X - c.X, v = d.Z - c.Z, cross = x * v - z * u;
            if (Math.Abs(cross) > 1e-9)
            {
                double t = ((c.X - a.X) * v - (c.Z - a.Z) * u) / cross;
                double s = ((c.X - a.X) * z - (c.Z - a.Z) * x) / cross;
                if (t >= 0 && t <= 1 && s >= 0 && s <= 1)
                {
                    var p = Mix(a, b, t);
                    return (p, p, 0);
                }
            }
            (P, P, double) best = (default, default, double.PositiveInfinity);
            void Consider(P p, P q)
            {
                double gap = Distance(p, q);
                if (gap < best.Item3) best = (p, q, gap);
            }
            Consider(a, Closest(a, c, d));
            Consider(b, Closest(b, c, d));
            Consider(Closest(c, a, b), c);
            Consider(Closest(d, a, b), d);
            return best;
        }

        private bool Blocks(TrackBarrier wall, P p, P axis, double radius, double elevation,
            bool flight, IReadOnlyList<string> permitted)
        {
            if (wall.DeckSurfaceId != null && !flight && track.Decks != null) return false;
            bool cliff = wall.Kind == "cliff-face", sameSection = wall.SectionId == p.SectionId;
            if (cliff && sameSection) return false;
            double bottom = wall.BaseHeight ?? 0, top = bottom + wall.Height;
            var f = wall.SlopedFace;
            if (f != null)
            {
                double dx = f.Lip.X - f.Toe.X, dz = f.Lip.Z - f.Toe.Z, length = Nonzero(Hypot(dx, dz));
                double reach = Math.Abs(axis.X * dx + axis.Z * dz) / length + radius;
                double x = p.X + dx / length * reach, z = p.Z + dz / length * reach;
                top = Lerp(f.ToeHeight, f.LipHeight, Clamp(((x - f.Toe.X) * dx + (z - f.Toe.Z) * dz) / (length * length)));
            }
            bool allowed = false;
            for (int i = 0; permitted != null && i < permitted.Count; i++)
                if (permitted[i] == wall.Id) { allowed = true; break; }
            if (flight && !allowed && top > (f == null ? 0 : p.Y ?? 0) + 1e-6 &&
                (track.Sections == null || wall.Kind == "infield" || cliff || sameSection)) return true;
            return elevation < top + (allowed && !cliff ? .15 : 0) - 1e-6 && elevation + 1.388625 > bottom;
        }

        public (TrackBarrier Barrier, double Depth, P Point, P Normal)? BarrierContact(P p, double heading,
            double clearance = 0, double elevation = 0, bool protectFlight = false,
            IReadOnlyList<string> permitted = null)
        {
            double radius = track.CarWidth / 2 + clearance, half = (track.CarLength - track.CarWidth) / 2;
            var axis = new P(Sin(heading) * half, Cos(heading) * half);
            var a = new P(p.X - axis.X, p.Z - axis.Z);
            var b = new P(p.X + axis.X, p.Z + axis.Z);
            (TrackBarrier Barrier, double Depth, P Point, P Normal)? result = null;
            for (int k = 0; k < boxes.Length; k++)
            {
                if (!boxes[k].Overlaps(a, b, radius)) continue;
                var wall = track.Barriers[k];
                if (!Blocks(wall, p, axis, radius, elevation, protectFlight, permitted)) continue;
                var v = wall.Footprint;
                bool inside = Inside(p, v);
                P outward = default;
                (P Axis, P Edge, double Gap) nearest = (default, default, double.PositiveInfinity);
                for (int i = 0; i < v.Count; i++)
                {
                    var c = v[i];
                    var d = v[(i + 1) % v.Count];
                    var pair = Pair(a, b, c, d);
                    if (pair.Gap >= nearest.Gap) continue;
                    nearest = pair;
                    double length = Nonzero(Distance(d, c)), sign = boxes[k].Area >= 0 ? 1 : -1;
                    outward = new P((d.Z - c.Z) / length * sign, -(d.X - c.X) / length * sign);
                }
                double gap = nearest.Gap, depth = inside ? radius + gap : radius - gap;
                if (depth < -1e-7 || (result.HasValue && depth <= result.Value.Depth)) continue;
                var normal = gap > 1e-7 && !inside ?
                    new P((nearest.Axis.X - nearest.Edge.X) / gap, (nearest.Axis.Z - nearest.Edge.Z) / gap) : outward;
                result = (wall, depth, nearest.Edge, normal);
            }
            return result;
        }
    }
}
