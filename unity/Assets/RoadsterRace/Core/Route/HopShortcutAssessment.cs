using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;
using static RoadsterRace.Core.Route.Polyline;

namespace RoadsterRace.Core.Route
{
    // Port of assessHopShortcuts (hop-shortcuts.ts, SHORTCUT_RULES). Only a line whose
    // footprint meets a lane's named obstacle can commit to that lane.
    public sealed partial class RouteCompiler
    {
        private const double ShortcutClearance = .15, ShortcutSpacing = .35, ShortcutBackward = .5, CommitAlignment = .5;
        private readonly Dictionary<HopShortcut, double[]> branchDistances = new Dictionary<HopShortcut, double[]>();

        private (double Distance, double Progress, double Heading) ShortcutProjection(TrackPoint p, HopShortcut shortcut)
        {
            if (!branchDistances.TryGetValue(shortcut, out var ds))
                branchDistances[shortcut] = ds = Cumulative(shortcut.Branch);
            var projection = Project(p, shortcut.Branch, ds);
            int i = 0;
            while (i < ds.Length - 2 && ds[i + 1] < projection.Progress) i++;
            return (projection.Distance, projection.Progress, Heading(shortcut.Branch[i], shortcut.Branch[i + 1]));
        }

        private static (TrackPoint Point, double T)? LaneCrossing(TrackPoint a, TrackPoint b, HopShortcut shortcut, bool exit)
        {
            var path = shortcut.Branch;
            var from = exit ? path[path.Count - 2] : path[0];
            var to = exit ? path[path.Count - 1] : path[1];
            double d = Distance(from, to), fx = (to.X - from.X) / d, fz = (to.Z - from.Z) / d;
            var center = exit ? to : from;
            double Along(TrackPoint p) => (p.X - center.X) * fx + (p.Z - center.Z) * fz;
            double aa = Along(a), bb = Along(b);
            if (aa > 1e-6 || bb < -1e-6 || bb - aa <= 1e-8) return null;
            double t = Max(0, Min(1, -aa / (bb - aa)));
            var p = DrawSample.Interpolate(a, b, t);
            double across = Math.Abs((p.X - center.X) * fz - (p.Z - center.Z) * fx);
            return across <= shortcut.Width / 2 ? (p, t) : ((TrackPoint, double)?)null;
        }

        private bool InsideCorridor(TrackPoint p, double heading, HopShortcut shortcut,
            (double Distance, double Progress, double Heading) q)
        {
            double radius = track.CarWidth / 2 + (track.CarLength - track.CarWidth) / 2 *
                Math.Abs(Sin(AngleDelta(heading, q.Heading))) + ShortcutClearance;
            return q.Distance + radius <= (shortcut.ClearanceWidth ?? shortcut.Width) / 2 + 1e-6;
        }

        private bool InsideCorridor(TrackPoint p, double heading, HopShortcut shortcut) =>
            InsideCorridor(p, heading, shortcut, ShortcutProjection(p, shortcut));

        private static int Samples(TrackPoint a, TrackPoint b) => (int)Max(1, Math.Ceiling(Distance(a, b) / ShortcutSpacing));

        // Where the line's full vehicle footprint first meets a barrier: the segment index and contact point.
        private (int Index, TrackPoint Point)? ObstacleMeeting(IReadOnlyList<TrackPoint> points, TrackBarrier obstacle,
            bool centerCrossing)
        {
            double margin = track.CarLength / 2 + track.CarWidth / 2 + ShortcutClearance;
            var f = obstacle.Footprint;
            double minX = f[0].X, maxX = f[0].X, minZ = f[0].Z, maxZ = f[0].Z;
            for (int i = 1; i < f.Count; i++)
            {
                minX = Min(minX, f[i].X); maxX = Max(maxX, f[i].X);
                minZ = Min(minZ, f[i].Z); maxZ = Max(maxZ, f[i].Z);
            }
            minX -= margin; maxX += margin; minZ -= margin; maxZ += margin;
            for (int i = 1; i < points.Count; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                if (Max(a.X, b.X) < minX || Min(a.X, b.X) > maxX || Max(a.Z, b.Z) < minZ || Min(a.Z, b.Z) > maxZ) continue;
                // A broad flight corridor must not capture normal road lines merely brushing a prop's end.
                if (centerCrossing)
                {
                    int n = Samples(a, b);
                    for (int j = 0; j <= n; j++)
                    {
                        var point = DrawSample.Interpolate(a, b, (double)j / n);
                        if (Inside(point, f)) return (i, point);
                    }
                    continue;
                }
                var hit = BlockedBy(a, b, obstacle);
                if (hit.HasValue) return (i, hit.Value);
            }
            return null;
        }

        // A complete gate-to-gate pass that keeps the whole car inside the lane, moving forward.
        private HopTraversal StrictTraversal(IReadOnlyList<TrackPoint> points, double[] ds, HopShortcut shortcut, double obstacleAt)
        {
            (int Index, TrackPoint Point, double At)? entry = null, exit = null;
            for (int i = 1; i < points.Count; i++)
            {
                var hit = LaneCrossing(points[i - 1], points[i], shortcut, entry.HasValue);
                if (!hit.HasValue) continue;
                var found = (i, hit.Value.Point, Lerp(ds[i - 1], ds[i], hit.Value.T));
                if (!entry.HasValue) entry = found;
                else { exit = found; break; }
            }
            if (!entry.HasValue || !exit.HasValue) return null;
            var path = new List<TrackPoint> { entry.Value.Point };
            for (int i = entry.Value.Index; i < exit.Value.Index; i++) path.Add(points[i]);
            path.Add(exit.Value.Point);
            double furthest = 0;
            for (int i = 1; i < path.Count; i++)
            {
                var a = path[i - 1];
                var b = path[i];
                double heading = Heading(a, b);
                int n = Samples(a, b);
                for (int j = 0; j <= n; j++)
                {
                    var p = DrawSample.Interpolate(a, b, (double)j / n);
                    var q = ShortcutProjection(p, shortcut);
                    if (!InsideCorridor(p, heading, shortcut, q) || q.Progress < furthest - ShortcutBackward) return null;
                    furthest = Max(furthest, q.Progress);
                }
            }
            // Returning through the bypass or omitting the obstacle is not a shortcut traversal.
            return obstacleAt > 0 && obstacleAt < furthest ?
                new HopTraversal { Id = shortcut.Id, EntryDistance = entry.Value.At, ExitDistance = exit.Value.At } : null;
        }

        // The forgiving reading (compiler v15): commit where the line meets the obstacle heading
        // forward along the lane with the whole car inside it for a car length either side.
        private HopTraversal CommittedTraversal(IReadOnlyList<TrackPoint> points, double[] ds, HopShortcut shortcut,
            (int Index, TrackPoint Point) meeting, double obstacleAt)
        {
            var a = points[meeting.Index - 1];
            var b = points[meeting.Index];
            var q = ShortcutProjection(meeting.Point, shortcut);
            if (q.Distance > shortcut.Width / 2 || Cos(AngleDelta(Heading(a, b), q.Heading)) < CommitAlignment) return null;
            bool InLane(TrackPoint p) => ShortcutProjection(p, shortcut).Distance <= shortcut.Width / 2;
            int first = meeting.Index - 1, last = meeting.Index;
            while (first > 0 && InLane(points[first - 1])) first--;
            while (last < points.Count - 1 && InLane(points[last + 1])) last++;
            // Passing the obstacle at the lane's edge, half over a protected wing, is not a traversal.
            for (int i = first + 1; i <= last; i++)
            {
                var from = points[i - 1];
                var to = points[i];
                double heading = Heading(from, to);
                int n = Samples(from, to);
                for (int j = 0; j <= n; j++)
                {
                    var p = DrawSample.Interpolate(from, to, (double)j / n);
                    var r = ShortcutProjection(p, shortcut);
                    if (Math.Abs(r.Progress - obstacleAt) <= track.CarLength && !InsideCorridor(p, heading, shortcut, r)) return null;
                }
            }
            return new HopTraversal { Id = shortcut.Id, EntryDistance = ds[first], ExitDistance = ds[last] };
        }

        internal (List<HopTraversal> Traversals, List<string> Obstacles) AssessHopShortcuts(IReadOnlyList<TrackPoint> points)
        {
            var traversals = new List<HopTraversal>();
            var obstacles = new List<string>();
            if (track.HopShortcuts == null || track.HopShortcuts.Count == 0 || points.Count < 2) return (traversals, obstacles);
            var ds = Cumulative(points);
            foreach (var shortcut in track.HopShortcuts)
            {
                if (shortcut.Crossings != null)
                {
                    var crossings = DeckCrossings(points);
                    var x = crossings.FirstOrDefault(c => c.Id == shortcut.Crossings[0]);
                    var y = crossings.FirstOrDefault(c => c.Id == shortcut.Crossings[1]);
                    if (x != null && y != null && x.ExitDistance < y.EntryDistance)
                        traversals.Add(new HopTraversal { Id = shortcut.Id, EntryDistance = x.EntryDistance, ExitDistance = y.ExitDistance });
                    continue;
                }
                var obstacle = track.Barriers.FirstOrDefault(b => b.Id == shortcut.ObstacleId);
                if (obstacle == null) continue;
                var meeting = ObstacleMeeting(points, obstacle, shortcut.ClearanceWidth.HasValue);
                if (!meeting.HasValue) continue;
                var f = obstacle.Footprint;
                double sx = 0, sz = 0;
                for (int i = 0; i < f.Count; i++) sx += f[i].X;
                for (int i = 0; i < f.Count; i++) sz += f[i].Z;
                double obstacleAt = ShortcutProjection(new TrackPoint(sx / f.Count, sz / f.Count), shortcut).Progress;
                var traversal = StrictTraversal(points, ds, shortcut, obstacleAt) ??
                    CommittedTraversal(points, ds, shortcut, meeting.Value, obstacleAt);
                if (traversal != null && !string.IsNullOrEmpty(shortcut.ObstacleId))
                {
                    traversals.Add(traversal);
                    obstacles.Add(shortcut.ObstacleId);
                }
            }
            return (traversals, obstacles);
        }
    }
}
