using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Drawings;

namespace RoadsterRace.Game.Cameras
{
    /// <summary>
    /// The closer view of phone drawing by sector (applyDrawingFocus in src/presentation/scene.ts): the direction of the whole
    /// course, nearer by the sector zoom, placed to show as much of the road ahead as fits.
    /// </summary>
    public static class DrawingFocus
    {
        // sectorDrawingAppearance in themes.ts.
        private const double AnchorShare = .78, CourseShare = .92, CourseAhead = 360;

        /// <summary>Before the first stroke: the whole start box and the first sector.</summary>
        public static CameraPose Start(DrawingSession session, DrawingQueries course, CourseFrame frame, DrawingSurface surface) =>
            Pose(frame, surface, DrawingSectors.Upcoming(course, -12, Math.Min(session.Sectors[0].To + 22, CourseAhead)), course.StartBox(), session.Zoom);

        /// <summary>After a lift: the end of the line and the road to the end of its sector.</summary>
        /// <param name="covered">Course distance drawn. Call <see cref="DrawingSession.SectorFor"/> with it first.</param>
        public static CameraPose Continue(DrawingSession session, DrawingQueries course, CourseFrame frame, DrawingSurface surface, double covered)
        {
            double ahead = Math.Min(CourseAhead, Math.Max(24, session.Sectors[session.SectorIndex].To - covered + 20));
            return Pose(frame, surface, DrawingSectors.Upcoming(course, covered - 6, ahead), new[] { session.Samples[session.Samples.Count - 1].Point }, session.Zoom);
        }

        /// <summary>The pose that keeps every anchor well inside and shows the longest run of the road from its first point on.</summary>
        public static CameraPose Pose(CourseFrame frame, DrawingSurface surface, IReadOnlyList<TrackPoint> road, IReadOnlyList<TrackPoint> anchors, double zoom)
        {
            double distance = frame.Course.Distance / Math.Max(1, zoom);
            Vec3 Lift(TrackPoint p) => new Vec3(p.X, surface.Height(p), p.Z);
            var course = road.Select(Lift).ToArray();
            var held = anchors.Select(Lift).ToArray();
            var best = course[0];
            int longest = -1;
            foreach (var p in course)
            {
                var center = new Vec3(p.X, 0, p.Z);
                if (held.Any(a => frame.Needed(a - center, AnchorShare) > distance)) continue;
                int run = 0;
                while (run < course.Length && frame.Needed(course[run] - center, CourseShare) <= distance) run++;
                if (run <= longest) continue;
                longest = run;
                best = p;
            }
            return new CameraPose(new Vec3(best.X, 0, best.Z), distance);
        }
    }
}
