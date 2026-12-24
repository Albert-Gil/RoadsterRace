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

        /// <summary>
        /// Unity only (U3.2.8.a.1): the web's shared view can lose a car that is far from the course. This is the nearest pose that
        /// holds every car inside the safe rectangle. The view slides over the ground, and moves away only where no view from this
        /// distance holds them all, at most to the whole course. Where even that is too close, the cars come nearer to the edges
        /// than the rectangle allows, on all sides by the same least amount.
        /// </summary>
        public static CameraPose Contain(CourseFrame f, CameraPose pose, ReadOnlySpan<Vec3> cars)
        {
            if (TryContain(f, pose, cars, 0, out var held)) return held;
            // Half a screen more on each side is far beyond any car of a race.
            double tooLittle = 0, enough = 1;
            if (!TryContain(f, pose, cars, enough, out held)) return pose;
            for (int i = 0; i < 24; i++)
            {
                double extra = (tooLittle + enough) / 2;
                if (TryContain(f, pose, cars, extra, out var closer))
                {
                    enough = extra;
                    held = closer;
                }
                else tooLittle = extra;
            }
            return held;
        }

        /// <param name="extra">Enlarges the rectangle on each side, as a share of half the screen's height.</param>
        private static bool TryContain(CourseFrame f, CameraPose pose, ReadOnlySpan<Vec3> cars, double extra, out CameraPose held)
        {
            // The edges of the rectangle as slopes from the camera's axis. Each car limits the camera's place to the right and up,
            // by an amount that depends only on how far away the camera is, so four numbers stand for all cars.
            double rx = f.Rx + extra / f.Aspect, ry = f.Ry + extra;
            double left = (f.Cx - rx) * f.Tangent * f.Aspect, right = (f.Cx + rx) * f.Tangent * f.Aspect;
            double bottom = (f.Cy - ry) * f.Tangent, top = (f.Cy + ry) * f.Tangent;
            double minX = double.NegativeInfinity, maxX = double.PositiveInfinity, minY = minX, maxY = maxX;
            foreach (var p in cars)
            {
                double across = Vec3.Dot(p, f.Right), up = Vec3.Dot(p, f.Up), depth = Vec3.Dot(p, f.Away);
                minX = Math.Max(minX, across + right * depth);
                maxX = Math.Min(maxX, across + left * depth);
                minY = Math.Max(minY, up + top * depth);
                maxY = Math.Min(maxY, up + bottom * depth);
            }
            var eye = f.Position(pose);
            double x = Vec3.Dot(eye, f.Right), y = Vec3.Dot(eye, f.Up), away = Vec3.Dot(eye, f.Away);
            held = pose;
            if (x >= minX - right * away && x <= maxX - left * away && y >= minY - top * away && y <= maxY - bottom * away) return true;

            // A slide up the screen by one metre of ground lifts the view by the camera's steepness and brings it nearer by its slant.
            // The lower limit keeps the highest car in view, the upper ones the lowest car and the width that the cars need.
            double steep = f.Away.Y, slant = f.Up.Y, half = ry * f.Tangent;
            double low = (minY - top * away - y) / (steep - top * slant), lowPerMetre = -half / (steep - top * slant);
            double high = (maxY - bottom * away - y) / (steep - bottom * slant), highPerMetre = half / (steep - bottom * slant);
            double wide = (away - (minX - maxX) / (right - left)) / slant, widePerMetre = 1 / slant;
            double farther = Math.Max(0, Math.Max((low - high) / (highPerMetre - lowPerMetre), (low - wide) / (widePerMetre - lowPerMetre)));
            if (farther > Math.Max(0, f.Course.Distance - pose.Distance)) return false;
            double slide = Math.Max(low + lowPerMetre * farther, Math.Min(0, Math.Min(high + highPerMetre * farther, wide + widePerMetre * farther)));

            away += farther - slant * slide;
            x -= f.Cx * f.Tangent * f.Aspect * farther;
            double sideways = Math.Max(minX - right * away, Math.Min(maxX - left * away, x)) - x;
            var ground = new Vec3(f.Up.X, 0, f.Up.Z) * (slide / steep);
            held = new CameraPose(pose.Center + ground + f.Right * sideways, pose.Distance + farther);
            return true;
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
