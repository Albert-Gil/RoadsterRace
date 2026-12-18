using System;
using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Route
{
    // route-cleanup.ts uses an asymmetric progress penalty on flat tracks.
    // Nearest distance alone can switch to the return leg of a hairpin.
    internal sealed class CourseProjection
    {
        private readonly TrackDefinition track;
        private readonly TrackQueries queries;
        private readonly List<(SegmentGrid Grid, double Length, double Entry, double Exit, bool Manual)> branches =
            new List<(SegmentGrid, double, double, double, bool)>();

        internal CourseProjection(TrackDefinition track, TrackQueries queries)
        {
            this.track = track;
            this.queries = queries;
            if (track.Sections != null) return;
            if (track.Decks == null && track.Jumps != null)
                foreach (var j in track.Jumps) Add(j.Branch, j.EntryProgress, j.ExitProgress, false);
            if (track.HopShortcuts != null)
                foreach (var h in track.HopShortcuts) Add(h.Branch, h.EntryProgress, h.ExitProgress, true);
        }

        private void Add(IReadOnlyList<TrackPoint> points, double entry, double exit, bool manual)
        {
            var ds = new double[points.Count];
            for (int i = 1; i < ds.Length; i++) ds[i] = ds[i - 1] + Distance(points[i - 1], points[i]);
            branches.Add((new SegmentGrid(points, ds), ds[ds.Length - 1], entry, exit, manual));
        }

        internal (double Distance, double Progress) Project(TrackPoint p,
            (TrackPoint Point, double Progress)? previous = null, double? expected = null)
        {
            double movement = previous.HasValue ? Distance(p, previous.Value.Point) : 0;
            double prior = previous?.Progress ?? 0;
            if (track.Sections != null)
            {
                var road = queries.LocateRoad(p, previous?.Progress, Max(12, movement * 1.75 + 2));
                return (road.Distance, road.Progress);
            }

            double best = double.PositiveInfinity, gap = best, progress = 0;
            void Consider(double d, double at)
            {
                double lap = previous.HasValue ? Round((prior - at) / track.Length) : 0;
                for (int shift = 0; shift < (previous.HasValue ? 2 : 1); shift++)
                {
                    double s = at + (lap + shift) * track.Length;
                    double delta = previous.HasValue ? s - prior : 0;
                    double forward = Max(0, delta - movement * 1.75 - 2);
                    double backward = Max(0, -delta - Max(3, movement * .4));
                    double score = d + forward * .65 + backward * 20
                        + (expected.HasValue ? Math.Abs(s - expected.Value) * .8 : 0);
                    if (score < best) { best = score; gap = d; progress = s; }
                }
            }

            // Course order breaks ties. Nonnegative penalties let us skip
            // segments whose bounding box already exceeds the winning score.
            for (int i = 1; i < track.Centerline.Count; i++)
            {
                var a = track.Centerline[i - 1];
                var b = track.Centerline[i];
                double bound = best + 1e-8;
                if ((a.X < p.X - bound && b.X < p.X - bound) || (a.X > p.X + bound && b.X > p.X + bound)
                    || (a.Z < p.Z - bound && b.Z < p.Z - bound) || (a.Z > p.Z + bound && b.Z > p.Z + bound)) continue;
                double t = Clamp(Fraction(p, a, b));
                Consider(Distance(p, Mix(a, b, t)), Lerp(track.Distances[i - 1], track.Distances[i], t));
            }

            // Only the closest branch competes. Manual forks cannot steal
            // a normal inside line that fits the full vehicle on the road.
            double nearest = double.PositiveInfinity, along = 0;
            bool manual = false;
            foreach (var branch in branches)
            {
                var candidate = branch.Grid.Project(p);
                if (candidate.Distance >= nearest) continue;
                nearest = candidate.Distance;
                along = Lerp(branch.Entry, branch.Exit, candidate.Progress / branch.Length);
                manual = branch.Manual;
            }
            if (nearest < double.PositiveInfinity && (!manual || gap > (track.RoadWidth - track.CarWidth) / 2))
                Consider(nearest, along);
            return (gap, progress);
        }
    }
}
