using System;
using System.Collections.Generic;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;

namespace RoadsterRace.Game.Drawings
{
    /// <summary>A stretch of the lap's course distance, from (included) to (excluded).</summary>
    public readonly struct DrawingSector
    {
        public int Index { get; }
        public double From { get; }
        public double To { get; }

        public DrawingSector(int index, double from, double to)
        {
            Index = index;
            From = from;
            To = to;
        }
    }

    /// <summary>The View preference of the web: Auto, By sector or Whole circuit.</summary>
    public enum DrawingMode { Auto, Sectors, Whole }

    /// <summary>
    /// src/core/drawing-sectors.ts and src/app/drawing-mode.ts: the zoomed sectors of phone drawing, and the timing rules that
    /// keep a line drawn in several touches at the pace of one. SharedMath keeps the results equal to the web's, bit for bit.
    /// </summary>
    public static class DrawingSectors
    {
        // SECTOR_RULES, in metres except Search (a share of a sector's length).
        private const double CorridorMargin = 14, GateMargin = 30, Search = .2;
        /// <summary>PHONE_SHORT_SIDE_MAX: every iPhone's short side is 320 to 440 points, every iPad's at least 744.</summary>
        public const double PhoneShortSideMax = 500;

        internal static double Distance(TrackPoint a, TrackPoint b) => Hypot(a.X - b.X, a.Z - b.Z);

        public static bool PhoneSized(bool touch, double width, double height) => touch && Min(width, height) <= PhoneShortSideMax;

        /// <summary>The sector count of beginDrawing in src/main.ts; 1 means one stroke for the whole lap.</summary>
        /// <param name="authored">The circuit's own count, <see cref="CanonicalTrack.PhoneDrawingSectors"/>; 1 when it has none.</param>
        public static int Count(int authored, DrawingMode mode, bool phone, bool tutorial)
        {
            if (tutorial || mode == DrawingMode.Whole || (mode == DrawingMode.Auto && !phone)) return 1;
            return authored > 1 ? authored : mode == DrawingMode.Sectors ? 2 : 1;
        }

        // Turning (radians) of the centerline within 10 m of a course distance.
        private static double Turning(DrawingQueries course, double at)
        {
            var a = course.Centerline(at - 10);
            var b = course.Centerline(at);
            var c = course.Centerline(at + 10);
            double h1 = Atan2(b.X - a.X, b.Z - a.Z), h2 = Atan2(c.X - b.X, c.Z - b.Z);
            return Math.Abs(Atan2(Sin(h2 - h1), Cos(h2 - h1)));
        }

        /// <summary>drawingSectors: boundaries on straights, away from the gate and from every jump and Hop corridor.</summary>
        public static DrawingSector[] Split(DrawingQueries course, double count)
        {
            var track = course.Track;
            double length = track.Length;
            int n = (int)Max(1, Min(4, Round(count)));
            if (n == 1) return new[] { new DrawingSector(0, 0, length) };
            var corridors = new List<(double From, double To)>();
            if (track.Jumps != null)
                foreach (var j in track.Jumps) corridors.Add((j.EntryProgress - CorridorMargin, j.ExitProgress + CorridorMargin));
            if (track.HopShortcuts != null)
                foreach (var h in track.HopShortcuts) corridors.Add((h.EntryProgress - CorridorMargin, h.ExitProgress + CorridorMargin));
            bool Blocked(double s)
            {
                if (s < GateMargin || s > length - GateMargin) return true;
                foreach (var (from, to) in corridors) if (s >= from && s <= to) return true;
                return false;
            }

            var bounds = new List<double> { 0 };
            for (int k = 1; k < n; k++)
            {
                double ideal = k * length / n, span = Search * length / n, last = bounds[bounds.Count - 1];
                double best = ideal, cost = double.PositiveInfinity;
                for (double s = ideal - span * 2; s <= ideal + span * 2; s += 2)
                {
                    if (Blocked(s) || s <= last + GateMargin) continue;
                    double off = Math.Abs(s - ideal);
                    double c = Turning(course, s) * 4 + off / span * (off > span ? 3 : .6);
                    if (c < cost) { cost = c; best = s; }
                }
                // Long corridors can cover the whole search window: take the nearest open spot after the previous boundary.
                if (double.IsPositiveInfinity(cost))
                {
                    double nearest = double.NaN;
                    for (double s = last + GateMargin; s < length - GateMargin; s += 2)
                        if (!Blocked(s) && (double.IsNaN(nearest) || Math.Abs(s - ideal) < Math.Abs(nearest - ideal))) nearest = s;
                    if (double.IsNaN(nearest)) break;
                    best = nearest;
                }
                bounds.Add(best);
            }
            bounds.Add(length);
            var sectors = new DrawingSector[bounds.Count - 1];
            for (int i = 0; i < sectors.Length; i++) sectors[i] = new DrawingSector(i, bounds[i], bounds[i + 1]);
            return sectors;
        }

        /// <summary>sectorAt: the sector that holds a course distance (0 at the line, not wrapped).</summary>
        public static DrawingSector At(IReadOnlyList<DrawingSector> sectors, double progress)
        {
            foreach (var sector in sectors) if (progress < sector.To) return sector;
            return sectors[sectors.Count - 1];
        }

        /// <summary>
        /// drawnProgress: how far around the course a line has travelled, in metres from the start line, not wrapped. It is
        /// slightly negative behind the line and about minus one lap for a lap drawn backwards.
        /// </summary>
        /// <param name="visit">Receives the index and progress of every sample that was measured.</param>
        public static double Progress(IReadOnlyList<DrawSample> line, DrawingQueries course, Action<int, double> visit = null)
        {
            if (line.Count == 0) return 0;
            var last = line[0].Point;
            double previous = course.Project(last).Progress, length = course.Track.Length;
            double unwrapped = previous > length / 2 ? previous - length : previous;
            for (int i = 1; i < line.Count; i++)
            {
                var point = line[i].Point;
                if (i < line.Count - 1 && Distance(point, last) < 1.5) continue;
                double next = course.Project(point, (last, previous)).Progress;
                unwrapped += next - previous;
                visit?.Invoke(i, unwrapped);
                last = point;
                previous = next;
            }
            return unwrapped;
        }

        /// <summary>upcomingCourse: centerline points from a course distance onwards, wrapping at the line.</summary>
        public static TrackPoint[] Upcoming(DrawingQueries course, double from, double ahead, double step = 4)
        {
            var points = new List<TrackPoint>();
            for (double s = from; s <= from + Min(ahead, course.Track.Length); s += step) points.Add(course.Centerline(s));
            return points.ToArray();
        }

        /// <summary>
        /// joinSectorTail: retimes the last five metres of a lifted stroke at the pace the finger came in with, so hesitating
        /// before the lift does not slow the car. Returns that pace in milliseconds per metre, or null when there is none.
        /// </summary>
        /// <param name="preserved">Samples before this index keep their time.</param>
        public static double? JoinTail(List<DrawSample> line, int preserved = 0)
        {
            int pivot = line.Count - 1;
            double tail = 0;
            while (pivot > 0 && tail < 5) { tail += Distance(line[pivot].Point, line[pivot - 1].Point); pivot--; }
            int start = pivot;
            double approach = 0;
            while (start > 0 && approach < 12) { approach += Distance(line[start].Point, line[start - 1].Point); start--; }
            if (approach < 1) return tail > .1 ? (line[line.Count - 1].Time - line[pivot].Time) / tail : (double?)null;
            double pace = (line[pivot].Time - line[start].Time) / approach;
            for (int i = Math.Max(pivot + 1, preserved); i < line.Count; i++)
            {
                var previous = line[i - 1];
                var p = line[i];
                line[i] = new DrawSample(p.Point, previous.Time + Distance(previous.Point, p.Point) * pace, p.InputTime);
            }
            return pace;
        }

        /// <summary>
        /// sectorSampleDuration: the time a zoomed movement would have taken at the overview's scale, easing from the incoming
        /// pace into the measured one over the first six metres after a new touch.
        /// </summary>
        public static double SampleDuration(double rawMs, double zoom, double metres, double fromJoin, double? incoming = null)
        {
            double measured = rawMs / zoom;
            if (!incoming.HasValue || fromJoin >= 6) return measured;
            if (rawMs == 0 && fromJoin == 0) return metres * incoming.Value;
            double t = Max(0, Min(1, (fromJoin + metres / 2 - 1) / 5));
            double blend = t * t * (3 - 2 * t);
            return metres * incoming.Value * (1 - blend) + measured * blend;
        }

        /// <summary>
        /// Which sample a new touch grabs (continueStroke in src/main.ts): the nearest on screen, or null when none is within
        /// the radius. Candidates come from the end of the line backwards, and a later sample wins within half a point.
        /// </summary>
        public static int? Grab(IReadOnlyList<(int Sample, double X, double Y)> candidates, double x, double y, double radius)
        {
            int best = -1;
            double nearest = double.PositiveInfinity;
            foreach (var (sample, sx, sy) in candidates)
            {
                double gap = Hypot(sx - x, sy - y);
                if (gap < nearest - .5) { nearest = gap; best = sample; }
            }
            return best < 0 || nearest > radius ? (int?)null : best;
        }
    }
}
