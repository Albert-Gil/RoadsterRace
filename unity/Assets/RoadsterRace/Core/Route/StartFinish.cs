using System;
using System.Collections.Generic;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Route
{
    // Port of src/core/start-finish.ts (GATE_RULES). The counted lap starts at the
    // first forward gate crossing and ends at the first finish crossing after 45%.
    internal sealed class StartFinish
    {
        internal const double LeadIn = 30, LongitudinalTolerance = 1, LateralTolerance = 8, StartBeyond = 8;
        internal const double FinishLateral = 24, CloseDistance = 40, BlendDistance = 20, MinimumPhysicalLap = .45;

        private readonly TrackDefinition track;
        private readonly double cx, cz, fx, fz, width, leadIn;

        internal StartFinish(TrackDefinition track)
        {
            this.track = track;
            var g = track.StartFinish;
            if (g != null)
            {
                cx = g.Center.X; cz = g.Center.Z; fx = g.Forward.X; fz = g.Forward.Z;
                width = g.Width; leadIn = g.LeadIn;
                return;
            }
            var c = track.Start;
            var next = track.Centerline[1];
            double length = Nonzero(Distance(c, next));
            cx = c.X; cz = c.Z; fx = (next.X - c.X) / length; fz = (next.Z - c.Z) / length;
            width = track.RoadWidth; leadIn = LeadIn;
        }

        internal double Width => width;

        internal (double Along, double Across) Coordinates(TrackPoint p)
        {
            double dx = p.X - cx, dz = p.Z - cz;
            return (dx * fx + dz * fz, dx * fz - dz * fx);
        }

        internal TrackPoint GatePoint(double across, double along = 0) =>
            new TrackPoint(cx + fx * along + fz * across, cz + fz * along - fx * across);

        private static double ClampTo(double v, double lo, double hi) => Max(lo, Min(hi, v));

        private static DrawSample Moved(DrawSample s, TrackPoint xz) =>
            new DrawSample(new TrackPoint(xz.X, xz.Z, s.Point.Y, s.Point.SectionId, s.Point.CourseProgress),
                s.Time, s.InputTime);

        internal bool CanStart(TrackPoint point)
        {
            var p = Coordinates(point);
            return p.Along >= -leadIn - .001 && p.Along <= StartBeyond + .001 &&
                Math.Abs(p.Across) <= width / 2 + LateralTolerance + .001;
        }

        private DrawSample Project(TrackPoint p, double time) =>
            new DrawSample(GatePoint(ClampTo(Coordinates(p).Across, -width / 2, width / 2)), time);

        private DrawSample? Crossing(DrawSample a, DrawSample b, double lateral = LateralTolerance)
        {
            var aa = Coordinates(a.Point);
            var bb = Coordinates(b.Point);
            if (aa.Along > 1e-7 || bb.Along < -1e-7 || bb.Along - aa.Along <= 1e-7) return null;
            double t = ClampTo(-aa.Along / (bb.Along - aa.Along), 0, 1);
            var point = DrawSample.Interpolate(a.Point, b.Point, t);
            if (Math.Abs(Coordinates(point).Across) > width / 2 + lateral) return null;
            return Project(point, Lerp(a.Time, b.Time, t));
        }

        private (DrawSample Sample, int Next, List<DrawSample> LeadIn)? DrawingStart(IReadOnlyList<DrawSample> samples)
        {
            if (samples.Count == 0 || !CanStart(samples[0].Point)) return null;
            if (Coordinates(samples[0].Point).Along >= -1e-7)
                return (Project(samples[0].Point, samples[0].Time), 1, new List<DrawSample> { samples[0] });
            for (int i = 1; i < samples.Count; i++)
            {
                var hit = Crossing(samples[i - 1], samples[i]);
                if (!hit.HasValue) continue;
                var lead = new List<DrawSample>(i + 1);
                for (int k = 0; k < i; k++) lead.Add(samples[k]);
                lead.Add(hit.Value);
                return (hit.Value, i, lead);
            }
            return null;
        }

        // Closing: the last step is the synthetic early-lift closure onto the gate, not a recorded touch step.
        internal (DrawSample[] Samples, IReadOnlyList<DrawSample> LeadIn, IReadOnlyList<DrawSample> Tail, RouteResult Error, bool Closing)
            Trim(IReadOnlyList<DrawSample> samples)
        {
            var start = DrawingStart(samples);
            if (!start.HasValue)
                return (null, null, null, RouteResult.Fail("Cross the start line in the direction of the arrows.", track.Start), false);
            var lap = new List<DrawSample> { start.Value.Sample };
            var tail = new List<DrawSample>();
            double travelled = 0;
            bool ended = false, closing = false;
            for (int i = start.Value.Next; i < samples.Count; i++)
            {
                var p = samples[i];
                var before = lap[lap.Count - 1];
                var hit = Crossing(before, p, FinishLateral);
                travelled += Distance(before.Point, p.Point);
                if (travelled >= track.Length * MinimumPhysicalLap && hit.HasValue)
                {
                    lap.Add(hit.Value);
                    tail.Add(hit.Value);
                    for (int k = i; k < samples.Count; k++) tail.Add(samples[k]);
                    ended = true;
                    break;
                }
                lap.Add(p);
            }
            if (!ended)
            {
                var last = lap[lap.Count - 1];
                var at = Coordinates(last.Point);
                if (travelled < track.Length * MinimumPhysicalLap || at.Along < -CloseDistance ||
                    at.Along > LongitudinalTolerance || Math.Abs(at.Across) > width / 2 + FinishLateral)
                    return (null, null, null, RouteResult.Fail(
                        "Complete one lap and finish anywhere across the start/finish line.", last.Point), false);
                if (at.Along >= -LongitudinalTolerance) lap[lap.Count - 1] = Project(last.Point, last.Time);
                else
                {
                    int k = lap.Count - 1;
                    while (k > 0 && Distance(lap[k].Point, last.Point) < 10) k--;
                    double pace = Distance(lap[k].Point, last.Point) / Max(1, last.Time - lap[k].Time);
                    var end = Project(last.Point, last.Time);
                    lap.Add(new DrawSample(end.Point, last.Time + Distance(last.Point, end.Point) / Max(.004, pace)));
                    closing = true;
                }
            }
            double time = lap[0].Time;
            var counted = new DrawSample[lap.Count];
            for (int i = 0; i < counted.Length; i++) counted[i] = lap[i].AtTime(lap[i].Time - time);
            return (counted, start.Value.LeadIn, tail, null, closing);
        }

        // Adjust only the first and last 20 m. A zero lateral derivative at the gate gives a forward seam.
        internal (DrawSample[] Samples, bool Joined) Join(IReadOnlyList<DrawSample> samples)
        {
            var ds = DrawingPace.Cumulative(samples);
            double total = ds[ds.Length - 1];
            var first = Coordinates(samples[0].Point);
            var last = Coordinates(samples[samples.Count - 1].Point);
            double across = (first.Across + last.Across) / 2;
            var anchor = GatePoint(across);
            double span = Min(BlendDistance, total / 4);
            DrawSample Shift(DrawSample p, double amount) =>
                Moved(p, new TrackPoint(p.Point.X + fz * amount, p.Point.Z - fx * amount));
            var points = new DrawSample[samples.Count];
            for (int i = 0; i < points.Length; i++)
            {
                var p = samples[i];
                double fromStart = ds[i], toEnd = total - ds[i];
                if (i == 0 || i == samples.Count - 1) points[i] = Moved(p, anchor);
                else if (fromStart < span)
                {
                    double u = fromStart / span, w = 1 - u * u * (3 - 2 * u);
                    points[i] = Shift(p, (across - first.Across) * w);
                }
                else if (toEnd < span)
                {
                    double u = toEnd / span, w = 1 - u * u * (3 - 2 * u);
                    points[i] = Shift(p, (across - last.Across) * w);
                }
                else points[i] = p;
            }
            if (points.Length >= 4)
                foreach (var (i, sign) in new[] { (1, 1.0), (points.Length - 2, -1.0) })
                {
                    double along = Min(1, Distance(points[i].Point, anchor));
                    points[i] = Moved(points[i], GatePoint(across, along * sign));
                }
            bool joined = Distance(samples[0].Point, samples[samples.Count - 1].Point) > .15 ||
                Math.Abs(first.Along) > .1 || Math.Abs(last.Along) > .1;
            return (points, joined);
        }
    }
}
