using System.Collections.Generic;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Route
{
    // Linear-scan helpers from src/core/geometry.ts, kept in their original order.
    // SegmentGrid is not used here: these scans pick the first strict minimum.
    internal static class Polyline
    {
        internal static double[] Cumulative(IReadOnlyList<TrackPoint> points)
        {
            var values = new double[points.Count];
            for (int i = 1; i < values.Length; i++) values[i] = values[i - 1] + Distance(points[i - 1], points[i]);
            return values;
        }

        internal static TrackPoint Sample(IReadOnlyList<TrackPoint> points, IReadOnlyList<double> distances, double s)
        {
            double length = distances[distances.Count - 1], value = Max(0, Min(length, s));
            int lo = 0, hi = distances.Count - 1;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) / 2;
                if (distances[mid] <= value) lo = mid;
                else hi = mid;
            }
            return DrawSample.Interpolate(points[lo], points[hi],
                (value - distances[lo]) / Max(1e-9, distances[hi] - distances[lo]));
        }

        internal static (double Distance, double Progress) Project(TrackPoint point, IReadOnlyList<TrackPoint> points,
            IReadOnlyList<double> distances)
        {
            double bestGap = double.PositiveInfinity, bestT = 0;
            int bestIndex = 0;
            for (int i = 0; i < points.Count - 1; i++)
            {
                var a = points[i];
                var b = points[i + 1];
                double t = Clamp(Fraction(point, a, b));
                double gap = Hypot(point.X - Lerp(a.X, b.X, t), point.Z - Lerp(a.Z, b.Z, t));
                if (gap < bestGap) { bestGap = gap; bestIndex = i; bestT = t; }
            }
            if (bestGap == double.PositiveInfinity) return (double.PositiveInfinity, 0);
            return (bestGap, Lerp(distances[bestIndex], distances[bestIndex + 1], bestT));
        }

        internal static double Heading(TrackPoint a, TrackPoint b) => Atan2(b.X - a.X, b.Z - a.Z);

        // Heading at index i from its neighbours (support.ts headingAt).
        internal static double HeadingAt(IReadOnlyList<TrackPoint> points, int i) =>
            Heading(points[(int)Max(0, i - 1)], points[(int)Min(points.Count - 1, i + 1)]);

        internal static int Modulo(int v, int n) => ((v % n) + n) % n;

        internal static double Modulo(double v, double n) => ((v % n) + n) % n;

        internal static double AngleDelta(double from, double to) =>
            Modulo(to - from + System.Math.PI, System.Math.PI * 2) - System.Math.PI;
    }
}
