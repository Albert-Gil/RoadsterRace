using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;

namespace RoadsterRace.Core.Vehicle
{
    public readonly struct RouteSample
    {
        public TrackPoint Point { get; }
        public double DesiredSpeed { get; }
        public double Curvature { get; }
        public double Heading { get; }

        public RouteSample(TrackPoint point, double desiredSpeed, double curvature, double heading)
        {
            Point = point;
            DesiredSpeed = desiredSpeed;
            Curvature = curvature;
            Heading = heading;
        }
    }

    // sampleRoute in src/core/route.ts: the route at a distance, wrapped to one lap.
    public static class RouteSampler
    {
        public static RouteSample Sample(CompiledRoute route, double value)
        {
            var points = route.Points;
            double s = Polyline.Modulo(value, route.Length);
            double index = Max(0, Min(points.Count - 2, System.Math.Floor(s / route.Length * (points.Count - 1))));
            var a = points[(int)index];
            var b = points[(int)index + 1];
            double span = b.Distance - a.Distance;
            if (span == 0 || double.IsNaN(span)) span = 1;
            double t = Max(0, Min(1, (s - a.Distance) / span));
            return new RouteSample(DrawSample.Interpolate(a.Point, b.Point, t), Lerp(a.DesiredSpeed, b.DesiredSpeed, t),
                Lerp(a.Curvature, b.Curvature, t), Atan2(b.Point.X - a.Point.X, b.Point.Z - a.Point.Z));
        }

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    }
}
