using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;
using static RoadsterRace.Core.Route.Polyline;

namespace RoadsterRace.Core.Route
{
    // Compiler v21 (compileRoute in src/core/route.ts). Lines are accepted as drawn:
    // only lap-level checks reject. Barriers and missing support become hazards.
    public sealed partial class RouteCompiler
    {
        public const int CompilerVersion = 21;
        private const double MinimumLapProgress = .72, BackwardShare = .25, CoverageRoadWidths = .75;
        private const int CoverageBins = 40;
        private const double LongestStepRoadWidths = 2, CompiledPaceRadius = 8;
        private const string Interrupted = "The drawing was interrupted. Please redraw your lap.";

        private readonly TrackDefinition track;
        private readonly TrackQueries queries;
        private readonly CourseProjection course;
        private readonly StartFinish gate;
        private readonly DrawingCompiler stageA;
        private readonly List<(IReadOnlyList<TrackPoint> Branch, double[] Distances, double Entry, double Exit)> coverageBranches =
            new List<(IReadOnlyList<TrackPoint>, double[], double, double)>();

        public RouteCompiler(TrackDefinition track)
        {
            this.track = track;
            queries = new TrackQueries(track);
            course = new CourseProjection(track, queries);
            gate = new StartFinish(track);
            stageA = new DrawingCompiler(track);
            if (track.Jumps != null)
                foreach (var j in track.Jumps) coverageBranches.Add((j.Branch, Cumulative(j.Branch), j.EntryProgress, j.ExitProgress));
            if (track.HopShortcuts != null)
                foreach (var h in track.HopShortcuts) coverageBranches.Add((h.Branch, Cumulative(h.Branch), h.EntryProgress, h.ExitProgress));
        }

        private struct Working
        {
            public TrackPoint Point;
            public double Distance, Speed;
        }

        private static TrackPoint WithXZ(TrackPoint p, TrackPoint xz) =>
            new TrackPoint(xz.X, xz.Z, p.Y, p.SectionId, p.CourseProgress);

        private static TrackPoint[] Points(IReadOnlyList<DrawSample> samples)
        {
            var points = new TrackPoint[samples.Count];
            for (int i = 0; i < points.Length; i++) points[i] = samples[i].Point;
            return points;
        }

        // roadLeftToLine (src/core/start-finish.ts): course distance from the last of the first `count` samples to the
        // line at course progress 0, using the lap-progress projection followed along the stroke from its first sample.
        private double RoadLeftToLine(IReadOnlyList<DrawSample> samples, int count)
        {
            var previous = course.Project(samples[0].Point);
            for (int i = 1; i < count; i++)
                previous = course.Project(samples[i].Point, (samples[i - 1].Point, previous.Progress));
            return Modulo(track.Length - previous.Progress, track.Length);
        }

        // Lap-level checks only: the right direction, enough of the circuit and one lap.
        // Also returns each point's unwrapped circuit distance from the first point.
        private (RouteResult Error, double[] Course) ValidateLap(IReadOnlyList<TrackPoint> points)
        {
            double unwrapped = 0, backwards = 0;
            var previous = course.Project(points[0]);
            var drawn = Cumulative(points);
            double drawnLength = drawn[drawn.Length - 1];
            var unwrappedCourse = new double[points.Count];
            for (int i = 1; i < points.Count; i++)
            {
                var projection = course.Project(points[i], (points[i - 1], previous.Progress), drawn[i] / drawnLength * track.Length);
                double delta = projection.Progress - previous.Progress;
                if (delta < 0) backwards -= delta;
                unwrapped += delta;
                unwrappedCourse[i] = unwrapped;
                previous = projection;
            }
            if (backwards > track.Length * BackwardShare)
                return (RouteResult.Fail("Draw the way the big arrows in the start box point. Try the other direction.", points[0]), unwrappedCourse);
            if (unwrapped < track.Length * MinimumLapProgress || LapCoverage(points, drawn) < MinimumLapProgress)
                return (RouteResult.Fail("Continue around the circuit before crossing the finish line.", points[points.Count - 1]), unwrappedCourse);
            if (unwrapped > track.Length * 1.08)
                return (RouteResult.Fail("Draw just one lap, then lift near the start.", points[points.Count - 1]), unwrappedCourse);
            return (null, unwrappedCourse);
        }

        // Share of evenly spaced centerline stations the line visits, or spans with an authored branch it takes.
        private double LapCoverage(IReadOnlyList<TrackPoint> points, double[] drawn)
        {
            double near = track.RoadWidth / 2 + track.RoadWidth * CoverageRoadWidths;
            var taken = coverageBranches.Where(b =>
                Project(Sample(b.Branch, b.Distances, b.Distances[b.Distances.Length - 1] / 2), points, drawn).Distance
                    <= track.RoadWidth / 2).ToList();
            int covered = 0;
            for (int i = 0; i < CoverageBins; i++)
            {
                double at = (i + .5) / CoverageBins * track.Length;
                var station = Sample(track.Centerline, track.Distances, at);
                if (PassesWithin(station, points, near) || taken.Any(b => at >= b.Entry && at <= b.Exit)) covered++;
            }
            return (double)covered / CoverageBins;
        }

        // Lap coverage needs only the first segment inside the station's radius.
        private static bool PassesWithin(TrackPoint station, IReadOnlyList<TrackPoint> points, double radius)
        {
            double minX = station.X - radius - 1e-8, maxX = station.X + radius + 1e-8;
            double minZ = station.Z - radius - 1e-8, maxZ = station.Z + radius + 1e-8;
            for (int i = 1; i < points.Count; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                if ((a.X < minX && b.X < minX) || (a.X > maxX && b.X > maxX) ||
                    (a.Z < minZ && b.Z < minZ) || (a.Z > maxZ && b.Z > maxZ)) continue;
                double t = Clamp(Fraction(station, a, b));
                if (Hypot(station.X - Lerp(a.X, b.X, t), station.Z - Lerp(a.Z, b.Z, t)) <= radius) return true;
            }
            return false;
        }

        public RouteResult Compile(IReadOnlyList<DrawSample> input)
        {
            foreach (var p in input)
                if (!double.IsFinite(p.Point.X) || !double.IsFinite(p.Point.Z) || !double.IsFinite(p.Time))
                    return RouteResult.Fail(Interrupted);
            if (input.Count < 12) return RouteResult.Fail("Start on the line or just behind it. Draw one lap.");
            if (!gate.CanStart(input[0].Point))
                return RouteResult.Fail("Start anywhere across the line or up to 30 metres behind it.", track.Start);
            for (int i = 1; i < input.Count; i++) if (input[i].Time < input[i - 1].Time) return RouteResult.Fail(Interrupted);
            var trimmed = gate.Trim(input);
            if (trimmed.Error != null) return trimmed.Error;
            var counted = trimmed.Samples;
            // A finger cannot cover this much ground between two touch events: the stroke lost contact.
            // The synthetic early-lift closing step is not a touch step: it is judged by the road left instead (OI-17).
            double longestStep = track.RoadWidth * LongestStepRoadWidths;
            int recorded = counted.Length - (trimmed.Closing ? 1 : 0);
            for (int i = 1; i < recorded; i++)
                if (Distance(counted[i - 1].Point, counted[i].Point) > longestStep)
                    return RouteResult.Fail("Part of your line is missing. Draw one continuous lap.", counted[0].Point);
            // A closing step over the limit closes the lap only with at most CloseDistance of road left to the line.
            if (trimmed.Closing && Distance(counted[recorded - 1].Point, counted[recorded].Point) > longestStep &&
                RoadLeftToLine(counted, recorded) > StartFinish.CloseDistance)
                return RouteResult.Fail("Complete one lap and finish anywhere across the start/finish line.", counted[recorded - 1].Point);
            // Pause compression keeps the sample count.
            if (counted.Length < 12) return RouteResult.Fail("Draw all the way around the circuit.");
            var prepared = stageA.Prepare(counted);
            var samples = prepared.Samples;
            if (samples.Length < 12)
                return RouteResult.Fail("Start in the glowing box and draw one complete lap the way its arrows point.", input[0].Point);
            var rawError = ValidateLap(Points(samples)).Error;
            if (rawError != null) return rawError;
            var speeds = prepared.Speeds;
            var connection = gate.Join(samples);
            var joinedError = ValidateLap(Points(connection.Samples)).Error;
            if (joinedError != null) return joinedError;

            var joined = connection.Samples;
            var positions = new TrackPoint[joined.Length];
            for (int i = 0; i < positions.Length; i++)
                positions[i] = i == 0 || i == samples.Length - 1 ? joined[i].Point :
                    DrawSample.Interpolate(joined[i].Point, DrawSample.Interpolate(joined[i - 1].Point, joined[i + 1].Point, .5), .3);
            var ds = Cumulative(positions);
            double total = ds[ds.Length - 1];
            int count = (int)Max(120, Math.Ceiling(total / .7));
            var points = new Working[count + 1];
            int index = 0;
            for (int i = 0; i <= count; i++)
            {
                double s = total * i / count;
                while (index < ds.Length - 2 && ds[index + 1] < s) index++;
                double t = Clamp((s - ds[index]) / Max(1e-6, ds[index + 1] - ds[index]));
                points[i] = new Working { Point = DrawSample.Interpolate(positions[index], positions[index + 1], t),
                    Distance = s, Speed = Lerp(speeds[index], speeds[index + 1], t) };
            }
            var original = (Working[])points.Clone();
            // Filter tiny direction changes in metres; keep the player's intended line within 0.8 m.
            for (int pass = 0; pass < 3; pass++)
            {
                var previous = points;
                points = (Working[])previous.Clone();
                for (int i = 1; i < count; i++)
                {
                    var p = previous[i].Point;
                    TrackPoint n0 = previous[Modulo(i - 3, count)].Point, n1 = previous[Modulo(i - 1, count)].Point;
                    TrackPoint n2 = previous[Modulo(i + 1, count)].Point, n3 = previous[Modulo(i + 3, count)].Point;
                    var average = new TrackPoint((0.0 + n0.X + n1.X + n2.X + n3.X) / 4, (0.0 + n0.Z + n1.Z + n2.Z + n3.Z) / 4);
                    var candidate = Mix(p, average, .4);
                    double gap = Distance(candidate, original[i].Point);
                    points[i].Point = WithXZ(p, Mix(original[i].Point, candidate, Min(1, .8 / Max(1e-9, gap))));
                }
            }
            // Lock a short forward tangent after filtering, before distance resampling.
            double anchorAcross = gate.Coordinates(points[0].Point).Across;
            for (int i = 0; i <= count; i++)
                if (points[i].Distance < 1.5 || total - points[i].Distance < 1.5)
                    points[i].Point = WithXZ(points[i].Point, gate.GatePoint(anchorAcross, gate.Coordinates(points[i].Point).Along));
            var geometry = points;
            int radius = (int)Max(2, Round(CompiledPaceRadius / (total / count)));
            var filtered = new double[count + 1];
            for (int i = 0; i <= count; i++)
            {
                double sum = 0, weights = 0;
                for (int offset = -radius; offset <= radius; offset++)
                {
                    double weight = radius + 1 - Math.Abs(offset);
                    sum += original[Modulo(i + offset, count)].Speed * weight;
                    weights += weight;
                }
                filtered[i] = sum / weights;
            }
            // Recompute distances after smoothing so sampling and physical route progress agree.
            var shaped = new TrackPoint[geometry.Length];
            for (int i = 0; i < shaped.Length; i++) shaped[i] = geometry[i].Point;
            var smooth = Cumulative(shaped);
            double smoothLength = smooth[smooth.Length - 1];
            var resampled = new TrackPoint[count + 1];
            var distances = new double[count + 1];
            var desired = new double[count + 1];
            index = 0;
            for (int i = 0; i <= count; i++)
            {
                double s = smoothLength * i / count;
                while (index < count - 1 && smooth[index + 1] < s) index++;
                double t = Clamp((s - smooth[index]) / Max(1e-9, smooth[index + 1] - smooth[index]));
                resampled[i] = DrawSample.Interpolate(shaped[index], shaped[index + 1], t);
                distances[i] = s;
                desired[i] = Lerp(filtered[index], filtered[index + 1], t);
            }
            var located = Annotate(resampled);
            var lap = ValidateLap(located);
            if (lap.Error != null) return lap.Error;
            var curvature = new double[count + 1];
            for (int i = 0; i < count; i++)
            {
                TrackPoint a = located[Modulo(i - 6, count)], b = located[i], c = located[(i + 6) % count];
                double ab = Distance(a, b), bc = Distance(b, c), ac = Distance(a, c);
                curvature[i] = 2 * Math.Abs((b.X - a.X) * (c.Z - a.Z) - (b.Z - a.Z) * (c.X - a.X)) / Max(1e-6, ab * bc * ac);
            }
            curvature[count] = curvature[0];
            double seamSpeed = (desired[0] + desired[count]) / 2;
            desired[0] = desired[count] = seamSpeed;
            var route = new RoutePoint[count + 1];
            for (int i = 0; i <= count; i++) route[i] = new RoutePoint(located[i], distances[i], desired[i], curvature[i]);

            // Accept the line as drawn. Stretches the car cannot drive become hazards.
            var support = AssessSupports(located);
            var shortcuts = AssessHopShortcuts(located);
            List<DeckCrossing> crossings = null;
            if (track.Decks != null)
            {
                var retained = new HashSet<string>(DeckCrossings(Points(samples)).Select(c => c.Id));
                support.Jumps = support.Jumps.Where(retained.Contains).ToList();
                var final = DeckCrossings(located).Where(c => support.Jumps.Contains(c.Id)).ToList();
                for (int i = 0; i < route.Length; i++)
                {
                    if (support.Unsupported[i] || DeckVehicleSupported(located[i], HeadingAt(located, i))) continue;
                    double d = route[i].Distance;
                    if (!final.Any(c => d >= c.EntryDistance - track.CarLength && d <= c.ExitDistance)) support.Unsupported[i] = true;
                }
                crossings = DeckCrossings(located).Where(c => support.Jumps.Contains(c.Id)).ToList();
            }
            var hazards = HazardSpans(route, RouteContacts(located, shortcuts.Obstacles), support.Unsupported, lap.Course, smoothLength);
            var compiled = new CompiledRoute
            {
                Version = CompilerVersion, TrackId = track.Id, TrackVersion = track.Version, Points = route,
                Length = smoothLength, DrawingDuration = prepared.DrawingDuration,
                Jumps = support.Jumps.Count > 0 ? support.Jumps : null, Crossings = crossings,
                HopShortcuts = shortcuts.Traversals.Count > 0 ? shortcuts.Traversals : null,
                Hazards = hazards.Count > 0 ? hazards : null,
                RemovedPoints = prepared.RemovedPoints > 0 ? prepared.RemovedPoints : (int?)null,
                RemovedSeconds = prepared.RemovedPoints > 0 ? prepared.RemovedSeconds : (double?)null,
            };
            return RouteResult.Accept(compiled, new DrawingTrim { LeadIn = trimmed.LeadIn, Tail = trimmed.Tail, Joined = connection.Joined });
        }
    }
}
