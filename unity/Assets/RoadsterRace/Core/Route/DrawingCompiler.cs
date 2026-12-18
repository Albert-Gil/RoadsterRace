using System;
using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Route
{
    // Stage A consumes the counted interval (gate-relative milliseconds).
    // Trimming, validation and joining belong to the caller in stage B.
    public sealed class DrawingCompiler
    {
        private const double BackwardTolerance = .08;
        private readonly TrackDefinition track;
        private readonly TrackQueries queries;
        private readonly CourseProjection course;

        public DrawingCompiler(TrackDefinition track)
        {
            this.track = track;
            queries = new TrackQueries(track);
            course = new CourseProjection(track, queries);
        }

        public (DrawSample[] Samples, double[] Speeds, double DrawingDuration, int RemovedPoints, double RemovedSeconds)
            Prepare(IReadOnlyList<DrawSample> counted)
        {
            if (counted.Count == 0) throw new ArgumentException("Expected a counted stroke.", nameof(counted));
            var timed = DrawingPace.CompressPauses(counted);
            if (track.Sections != null || track.Terrain != null) Annotate(timed);
            double duration = timed[timed.Length - 1].Time / 1000;
            var clean = Clean(timed);
            // v21 applies the pause bound again after reconnecting deleted stretches.
            var samples = DrawingPace.Resample(clean.Samples);
            return (samples, DrawingPace.GestureSpeeds(samples, track.Length), duration,
                clean.RemovedPoints, clean.RemovedSeconds);
        }

        private void Annotate(DrawSample[] samples)
        {
            double progress = samples[0].Point.CourseProgress ?? 0;
            for (int i = 0; i < samples.Length; i++)
            {
                var sample = samples[i];
                var p = sample.Point;
                double window = i == 0 ? 12 : Max(12, Distance(p, samples[i - 1].Point) * 1.75 + 2);
                var r = queries.LocateRoad(p, progress, window);
                progress = r.Progress;
                double y = track.Terrain == null ? r.Height : queries.TerrainSurface(p).Height;
                var point = new TrackPoint(p.X, p.Z, y, r.Section?.Id, progress);
                samples[i] = new DrawSample(point, sample.Time, sample.InputTime);
            }
        }

        private readonly struct Node
        {
            public readonly DrawSample Sample;
            public readonly double Progress, Index;
            public readonly bool Far;

            public Node(DrawSample sample, double progress, double index, bool far = false)
            {
                Sample = sample;
                Progress = progress;
                Index = index;
                Far = far;
            }
        }

        private static void Append(List<Node> nodes, Node node)
        {
            if (Distance(node.Sample.Point, nodes[nodes.Count - 1].Sample.Point) > .08) nodes.Add(node);
            else if (nodes.Count > 1) nodes[nodes.Count - 1] = node;
        }

        private static (double T, double U)? Intersection(TrackPoint a, TrackPoint b, TrackPoint c, TrackPoint d)
        {
            double ax = b.X - a.X, az = b.Z - a.Z, bx = d.X - c.X, bz = d.Z - c.Z;
            double determinant = ax * bz - az * bx;
            if (Math.Abs(determinant) < 1e-8) return null;
            double cx = c.X - a.X, cz = c.Z - a.Z;
            double t = (cx * bz - cz * bx) / determinant, u = (cx * az - cz * ax) / determinant;
            if (t < 0 || t > 1 || u < 0 || u > 1) return null;
            return (t, u);
        }

        // Test a return to a previous point before testing segment crossings.
        // Collinear out-and-back spurs have no unique intersection.
        private static bool CutLoop(List<Node> path, Node current, double[] ds, double window)
        {
            var point = current.Sample.Point;
            for (int i = path.Count - 2; i >= 0; i--)
            {
                var old = path[i];
                if (Math.Abs(current.Progress - old.Progress) > window) break;
                double travel = ds[(int)current.Index] - ds[(int)Math.Floor(old.Index)];
                if (Distance(point, old.Sample.Point) < .4 && travel > 1.5)
                {
                    path.RemoveRange(i + 1, path.Count - i - 1);
                    return true;
                }
            }

            var tail = path[path.Count - 1];
            for (int i = path.Count - 3; i >= 0; i--)
            {
                var a = path[i];
                var b = path[i + 1];
                if (Math.Abs(current.Progress - a.Progress) > window) break;
                var hit = Intersection(a.Sample.Point, b.Sample.Point, tail.Sample.Point, point);
                if (!hit.HasValue) continue;
                var (t, u) = hit.Value;
                // Position and progress follow the old segment. Time and
                // fractional source index follow the returning gesture.
                var sample = new DrawSample(DrawSample.Interpolate(a.Sample.Point, b.Sample.Point, t),
                    Lerp(tail.Sample.Time, current.Sample.Time, u));
                path.RemoveRange(i + 1, path.Count - i - 1);
                path.Add(new Node(sample, Lerp(a.Progress, b.Progress, t), Lerp(tail.Index, current.Index, u)));
                return true;
            }
            return false;
        }

        private (DrawSample[] Samples, int RemovedPoints, double RemovedSeconds) Clean(DrawSample[] samples)
        {
            var ds = DrawingPace.Cumulative(samples);
            double total = ds[ds.Length - 1];
            if (total == 0) return (samples, 0, 0);
            double first = course.Project(samples[0].Point).Progress, previous = first;
            var path = new List<Node>(samples.Length) { new Node(samples[0], 0, 0) };
            bool repaired = false;
            for (int i = 1; i < samples.Length; i++)
            {
                var p = samples[i];
                var r = course.Project(p.Point, (samples[i - 1].Point, previous), ds[i] / total * track.Length);
                previous = r.Progress;
                var node = new Node(p, r.Progress - first, i, r.Distance > track.RoadWidth);
                if (CutLoop(path, node, ds, track.RoadWidth * 2.5)) repaired = true;
                Append(path, node);
            }

            var nodes = new List<Node>(path.Count) { path[0] };
            for (int i = 1; i < path.Count; i++)
            {
                var node = path[i];
                // Far off the road the projected course direction is unreliable.
                if (!node.Far && node.Progress < -BackwardTolerance) { repaired = true; continue; }
                while (!node.Far && nodes.Count > 1 && !nodes[nodes.Count - 1].Far
                    && nodes[nodes.Count - 1].Progress > node.Progress + BackwardTolerance)
                {
                    nodes.RemoveAt(nodes.Count - 1);
                    repaired = true;
                }
                Append(nodes, node);
            }
            if (!repaired) return (samples, 0, 0);

            double LocalPace(double index)
            {
                int i = (int)Round(index), a = (int)Max(0, i - 2), b = (int)Min(samples.Length - 1, i + 2);
                return (ds[b] - ds[a]) / Max(1, samples[b].Time - samples[a].Time);
            }

            var cleaned = new DrawSample[nodes.Count];
            cleaned[0] = samples[0];
            double time = samples[0].Time;
            for (int i = 1; i < nodes.Count; i++)
            {
                var a = nodes[i - 1];
                var b = nodes[i];
                time += b.Index == a.Index + 1
                    ? b.Sample.Time - a.Sample.Time
                    : Distance(a.Sample.Point, b.Sample.Point) / Max(.001, (LocalPace(a.Index) + LocalPace(b.Index)) / 2);
                cleaned[i] = b.Sample.AtTime(time);
            }
            return (cleaned, (int)Max(1, samples.Length - cleaned.Length),
                Max(0, (samples[samples.Length - 1].Time - time) / 1000));
        }
    }
}
