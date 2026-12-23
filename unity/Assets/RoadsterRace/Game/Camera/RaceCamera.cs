using System;

namespace RoadsterRace.Game.Cameras
{
    /// <summary>
    /// src/presentation/race-camera.ts: where the camera looks while racing, for one followed car or for all cars on a shared
    /// phone. Presentation only. It uses no allocation, so it may run every frame.
    /// </summary>
    public static class RaceCamera
    {
        /// <summary>Metres shown across the shorter side: the default on circuits up to 500 m, and the closest zoom.</summary>
        public const double DefaultSpan = 86, MinSpan = 73;
        /// <summary>Longer circuits widen the default with the square root of their length, up to this factor.</summary>
        public const double ReferenceLength = 500, MaxLengthScale = 1.25;
        public const double LookAheadSeconds = .45, MaxLookAhead = 18;
        /// <summary>Shared view: room around every car, and the tightest it zooms.</summary>
        public const double SharedMargin = 9, SharedMinSpan = 55;
        public const double CenterTauMs = 160, ZoomTauMs = 260;
        /// <summary>Shared view: zoom in only when the needed distance is below this share of the current one.</summary>
        public const double ZoomInHysteresis = .88;

        public static double DefaultSpanFor(double length) =>
            DefaultSpan * Math.Max(1, Math.Min(MaxLengthScale, Math.Sqrt(Math.Max(0, length) / ReferenceLength)));

        /// <summary>The distance that shows this many metres across the shorter side of the safe rectangle, and its inverse.</summary>
        public static double DistanceForSpan(CourseFrame f, double span) => span / (2 * f.Tangent * Math.Min(f.Aspect * f.Rx, f.Ry));
        public static double SpanForDistance(CourseFrame f, double distance) => distance * 2 * f.Tangent * Math.Min(f.Aspect * f.Rx, f.Ry);

        /// <summary>The closest and the widest distance: the smallest span and the whole course.</summary>
        public static (double Min, double Max) DistanceLimits(CourseFrame f) =>
            (Math.Min(f.Course.Distance, DistanceForSpan(f, MinSpan)), f.Course.Distance);

        /// <summary>The spans a player may choose. Both are the whole course where that is smaller than the closest zoom.</summary>
        public static (double Min, double Max) SpanLimits(CourseFrame f)
        {
            double course = SpanForDistance(f, f.Course.Distance);
            return (Math.Min(MinSpan, course), course);
        }

        // Near the whole-course distance the view moves to the course's own center, so the widest zoom is exactly the fixed view.
        private static Vec3 TowardCourse(CourseFrame f, Vec3 center, double distance)
        {
            double t = Math.Max(0, Math.Min(1, (distance / f.Course.Distance - .7) / .3));
            return Vec3.Lerp(center, f.Course.Center, t * t * (3 - 2 * t));
        }

        /// <summary>One car with a short look-ahead along its velocity, at the chosen span.</summary>
        public static CameraPose Follow(CourseFrame f, Vec3 car, double velocityX, double velocityZ, double span)
        {
            var (min, max) = DistanceLimits(f);
            double distance = Math.Max(min, Math.Min(max, DistanceForSpan(f, span)));
            double x = velocityX * LookAheadSeconds, z = velocityZ * LookAheadSeconds, ahead = Math.Sqrt(x * x + z * z);
            if (ahead > MaxLookAhead)
            {
                x *= MaxLookAhead / ahead;
                z *= MaxLookAhead / ahead;
            }
            // Half the car's height: a Hop or a jump stays in view without the camera bobbing along.
            return new CameraPose(TowardCourse(f, new Vec3(car.X + x, car.Y * .5, car.Z + z), distance), distance);
        }

        /// <summary>The closest view that holds every car with its margin; at most the whole course.</summary>
        public static CameraPose Shared(CourseFrame f, ReadOnlySpan<Vec3> cars)
        {
            if (cars.Length == 0) return f.Course;
            double minX = double.PositiveInfinity, minZ = minX, maxX = -minX, maxZ = -minX, y = 0;
            foreach (var p in cars)
            {
                minX = Math.Min(minX, p.X);
                maxX = Math.Max(maxX, p.X);
                minZ = Math.Min(minZ, p.Z);
                maxZ = Math.Max(maxZ, p.Z);
                y += p.Y;
            }
            var center = new Vec3((minX + maxX) / 2, y / cars.Length * .5, (minZ + maxZ) / 2);
            double distance = DistanceForSpan(f, SharedMinSpan);
            foreach (var p in cars)
                for (int corner = 0; corner < 4; corner++)
                    distance = Math.Max(distance, f.Needed(new Vec3(p.X + ((corner & 1) == 0 ? -SharedMargin : SharedMargin) - center.X,
                        p.Y - center.Y, p.Z + (corner < 2 ? -SharedMargin : SharedMargin) - center.Z)));
            distance = Math.Min(f.Course.Distance, distance);
            return new CameraPose(TowardCourse(f, center, distance), distance);
        }

        /// <summary>Moves toward a goal at the same speed for every frame rate. Zoom is eased in proportion to the distance.</summary>
        /// <param name="hysteresis">Shared view: ignore a slightly closer goal, so that a pack does not make the view pump.</param>
        public static CameraPose Smooth(CameraPose current, CameraPose goal, double dtMs, bool hysteresis = false)
        {
            double move = 1 - Math.Exp(-Math.Max(0, dtMs) / CenterTauMs), zoom = 1 - Math.Exp(-Math.Max(0, dtMs) / ZoomTauMs);
            bool wait = hysteresis && goal.Distance < current.Distance && goal.Distance > current.Distance * ZoomInHysteresis;
            double from = Math.Log(current.Distance), to = Math.Log(wait ? current.Distance : goal.Distance);
            return new CameraPose(Vec3.Lerp(current.Center, goal.Center, move), Math.Exp(from + (to - from) * zoom));
        }
    }
}
