using System;
using System.Collections.Generic;
using RoadsterRace.Core.Track;
using P = RoadsterRace.Core.Track.TrackPoint;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Geometry
{
    internal static class Planar
    {
        public static double Clamp(double x, double hi = 1) => Max(0, Min(hi, x));
        public static double Lerp(double a, double b, double t) => a + (b - a) * t;
        public static P Mix(P a, P b, double t) => new P(Lerp(a.X, b.X, t), Lerp(a.Z, b.Z, t));
        public static double Distance(P a, P b) => Hypot(a.X - b.X, a.Z - b.Z);
        public static double Nonzero(double x) => x == 0 ? 1 : x;
        public static double Fraction(P p, P a, P b)
        {
            double x = b.X - a.X, z = b.Z - a.Z;
            return ((p.X - a.X) * x + (p.Z - a.Z) * z) / Nonzero(x * x + z * z);
        }

        public static bool Inside(P p, IReadOnlyList<P> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                var a = polygon[i];
                var b = polygon[j];
                if ((a.Z > p.Z) != (b.Z > p.Z) && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z) + a.X)
                    inside = !inside;
            }
            return inside;
        }
    }

    // One immutable index per polyline. Search state stays local to the caller.
    public sealed class SegmentGrid
    {
        private const int Cell = 16;
        private readonly double minX = double.PositiveInfinity, minZ = double.PositiveInfinity;
        private readonly Dictionary<(int, int), List<int>> cells = new Dictionary<(int, int), List<int>>();
        private readonly List<(P A, P B, double From, double To, HopShortcut Branch)> segments =
            new List<(P, P, double, double, HopShortcut)>();
        private readonly Dictionary<int, List<int>> bins = new Dictionary<int, List<int>>();
        private static int Bin(double x) => (int)Math.Floor(x / Cell);

        public SegmentGrid(IReadOnlyList<P> path, IReadOnlyList<double> distances,
            IReadOnlyList<HopShortcut> branches = null)
        {
            for (int i = 1; i < path.Count; i++)
                segments.Add((path[i - 1], path[i], distances[i - 1], distances[i], null));
            if (branches != null) foreach (var h in branches)
            {
                var ds = new double[h.Branch.Count];
                for (int i = 1; i < ds.Length; i++)
                    ds[i] = ds[i - 1] + Distance(h.Branch[i - 1], h.Branch[i]);
                // Terrain construction caches the branch stations under native V8
                // math before Q146 injection. Preserve those imported bits when
                // the entire annotation describes this branch. At shared forks
                // (LAX) some points are annotated with main-road progress instead.
                double Station(int i) => Lerp(h.EntryProgress, h.ExitProgress, ds[i] / ds[ds.Length - 1]);
                bool canonical = true;
                for (int i = 0; i < ds.Length; i++)
                {
                    if (h.Branch[i].CourseProgress is double s && Math.Abs(s - Station(i)) <= 1e-9) continue;
                    canonical = false;
                    break;
                }
                double At(int i) => canonical ? h.Branch[i].CourseProgress.Value : Station(i);
                for (int i = 1; i < ds.Length; i++)
                    segments.Add((h.Branch[i - 1], h.Branch[i], At(i - 1), At(i), h));
            }
            foreach (var s in segments)
            {
                minX = Min(minX, s.A.X, s.B.X);
                minZ = Min(minZ, s.A.Z, s.B.Z);
            }
            for (int i = 0; i < segments.Count; i++)
            {
                var s = segments[i];
                for (int bin = Bin(s.From); bin <= Bin(s.To); bin++)
                {
                    if (!bins.TryGetValue(bin, out var indices)) bins[bin] = indices = new List<int>();
                    indices.Add(i);
                }
                for (int z = Bin(Min(s.A.Z, s.B.Z) - minZ); z <= Bin(Max(s.A.Z, s.B.Z) - minZ); z++)
                    for (int x = Bin(Min(s.A.X, s.B.X) - minX); x <= Bin(Max(s.A.X, s.B.X) - minX); x++)
                    {
                        if (!cells.TryGetValue((x, z), out var list)) cells[(x, z)] = list = new List<int>();
                        list.Add(i);
                    }
            }
        }

        public (double Distance, double Progress, P Point) Project(P p)
        {
            var r = Search(p, null, 0, 0);
            return (r.Distance, r.Progress, r.Point);
        }

        internal (double Distance, double Progress, P Point, double Score, HopShortcut Branch)
            Search(P p, double? hint, double length, double span, double window = 12)
        {
            double best = double.PositiveInfinity, gap = best, progress = 0;
            P point = segments[0].A;
            HopShortcut branch = null;
            int winner = -1;
            void Score(int i)
            {
                var s = segments[i];
                double t = Clamp(Fraction(p, s.A, s.B));
                var q = Mix(s.A, s.B, t);
                double d = Distance(p, q), at = Lerp(s.From, s.To, t), score = d;
                if (hint.HasValue)
                {
                    at += Round((hint.Value - at) / length) * length;
                    score += Max(0, Math.Abs(at - hint.Value) - window) * 2;
                }
                // Ring order differs from course order. Hinted scans already follow TS bin order.
                if (score > best || (score == best && (hint.HasValue || i >= winner))) return;
                best = score;
                winner = i;
                gap = d;
                point = q;
                progress = at;
                branch = s.Branch;
            }

            if (hint.HasValue)
            {
                double h = hint.Value, near = ((h % length) + length) % length;
                for (int lap = -1; lap <= 1; lap++)
                    for (int bin = Bin(near - span + lap * length); bin <= Bin(near + span + lap * length); bin++)
                    {
                        if (!bins.TryGetValue(bin, out var indices)) continue;
                        foreach (int i in indices)
                        {
                            var s = segments[i];
                            double mid = (s.From + s.To) / 2;
                            if (Math.Abs(mid + Round((h - mid) / length) * length - h) <= span + (s.To - s.From) / 2)
                                Score(i);
                        }
                    }
            }
            else
            {
                int x = Bin(p.X - minX), z = Bin(p.Z - minZ);
                for (int r = 0; ; r++)
                {
                    if ((2 * r + 1) * (2 * r + 1) > segments.Count)
                    {
                        for (int i = 0; i < segments.Count; i++) Score(i);
                        break;
                    }
                    for (int j = -r; j <= r; j++)
                        for (int k = -r; k <= r; k += Math.Abs(j) == r ? 1 : 2 * r)
                            if (cells.TryGetValue((x + k, z + j), out var list))
                                foreach (int i in list) Score(i);
                    // Every unvisited segment is outside the block, at least r cells away.
                    if (best < r * Cell - 1e-6) break;
                }
            }
            return (gap, progress, point, best, branch);
        }
    }
}
