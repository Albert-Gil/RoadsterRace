using System;

namespace RoadsterRace.Game.Cameras
{
    /// <summary>Where a camera looks: a point on the ground and the distance to it.</summary>
    public readonly struct CameraPose
    {
        public Vec3 Center { get; }
        public double Distance { get; }

        public CameraPose(Vec3 center, double distance)
        {
            Center = center;
            Distance = distance;
        }
    }

    /// <summary>
    /// CourseFrame in src/presentation/race-camera.ts: the direction from which a circuit is shown on one screen, the safe
    /// rectangle and the whole-course pose. Every view of the circuit on that screen keeps this direction; only its pose moves.
    /// </summary>
    public sealed class CourseFrame
    {
        public Vec3 Away { get; }
        public Vec3 Right { get; }
        public Vec3 Up { get; }
        /// <summary>The rectangle's offset from the middle of the screen, as shares of half its size.</summary>
        public double Cx { get; }
        public double Cy { get; }
        /// <summary>The usable shares of the screen's width and height.</summary>
        public double Rx { get; }
        public double Ry { get; }
        /// <summary>Tangent of half the vertical field of view.</summary>
        public double Tangent { get; }
        public double Aspect { get; }
        /// <summary>The whole-course fit.</summary>
        public CameraPose Course { get; }

        public CourseFrame(Vec3 away, Vec3 right, Vec3 up, double cx, double cy, double rx, double ry, double tangent, double aspect, CameraPose course)
        {
            Away = away;
            Right = right;
            Up = up;
            Cx = cx;
            Cy = cy;
            Rx = rx;
            Ry = ry;
            Tangent = tangent;
            Aspect = aspect;
            Course = course;
        }

        /// <summary>The camera position of a pose: the center appears in the middle of the safe rectangle, not of the screen.</summary>
        public Vec3 Position(CameraPose pose) => Away * pose.Distance + Target(pose);

        /// <summary>What lies in the middle of the screen, at the pose's distance.</summary>
        public Vec3 Target(CameraPose pose) =>
            Right * (-Cx * Tangent * Aspect * pose.Distance) + Up * (-Cy * Tangent * pose.Distance) + pose.Center;

        /// <summary>The distance from the pose's center at which a point just touches the safe rectangle, shrunk by a share.</summary>
        internal double Needed(Vec3 fromCenter, double share = 1)
        {
            double depth = Vec3.Dot(fromCenter, Away);
            return depth + Math.Max(
                Math.Abs(Vec3.Dot(fromCenter, Right) + Cx * Tangent * Aspect * depth) / (Tangent * Aspect * Rx * share),
                Math.Abs(Vec3.Dot(fromCenter, Up) + Cy * Tangent * depth) / (Tangent * Ry * share));
        }

        /// <summary>The direction, not normalised, from the camera through a point of the screen (0 to 1 from the bottom left).</summary>
        public Vec3 Ray(double x, double y) => Right * ((2 * x - 1) * Tangent * Aspect) + Up * ((2 * y - 1) * Tangent) - Away;

        /// <summary>Where a point appears for a camera at this position, 0 to 1 from the bottom left.</summary>
        public (double X, double Y) Project(Vec3 point, Vec3 camera)
        {
            var v = point - camera;
            double depth = -Vec3.Dot(v, Away);
            return ((Vec3.Dot(v, Right) / (depth * Tangent * Aspect) + 1) / 2, (Vec3.Dot(v, Up) / (depth * Tangent) + 1) / 2);
        }
    }
}
