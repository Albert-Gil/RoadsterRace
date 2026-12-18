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
    // Port of assessSupports (support.ts) and deckCrossings (decks.ts). Nothing here
    // rejects a line: unsupported points become hazards and approved jumps are excused.
    public sealed partial class RouteCompiler
    {
        internal TrackPoint[] Annotate(IReadOnlyList<TrackPoint> points)
        {
            var result = new TrackPoint[points.Count];
            if (track.Sections == null && track.Terrain == null)
            {
                for (int i = 0; i < result.Length; i++) result[i] = points[i];
                return result;
            }
            double progress = points.Count > 0 ? points[0].CourseProgress ?? 0 : 0;
            for (int i = 0; i < result.Length; i++)
            {
                var p = points[i];
                double window = i == 0 ? 12 : Max(12, Distance(p, points[i - 1]) * 1.75 + 2);
                var r = queries.LocateRoad(p, progress, window);
                progress = r.Progress;
                double y = track.Terrain == null ? r.Height : queries.TerrainSurface(p).Height;
                result[i] = new TrackPoint(p.X, p.Z, y, r.Section?.Id, progress);
            }
            return result;
        }

        private bool DeckVehicleSupported(TrackPoint p, double heading, string id = null) =>
            track.Decks != null && queries.VehicleSupported(p, heading, id);

        // Every crossing is recognized separately and in route order, including alternate returns.
        internal List<DeckCrossing> DeckCrossings(IReadOnlyList<TrackPoint> points)
        {
            var ds = Cumulative(points);
            var found = new List<DeckCrossing>();
            if (track.Jumps != null) foreach (var j in track.Jumps)
            {
                double half = (j.Width - track.CarWidth) / 2;
                var c = new (double Along, double Across)[points.Count];
                for (int i = 0; i < c.Length; i++) c[i] = TrackQueries.JumpCoordinates(points[i], j);
                int a = -1;
                for (int i = 1; i < c.Length; i++)
                    if (c[i - 1].Along <= 0 && c[i].Along > 0 && Math.Abs(c[i].Across) <= half) { a = i; break; }
                if (a < 0) continue;
                int b = -1;
                for (int i = a + 1; i < c.Length; i++)
                    if (c[i].Along >= j.RampLength + j.Gap + track.CarLength / 2 && Math.Abs(c[i].Across) <= half &&
                        DeckVehicleSupported(points[i], Heading(points[i - 1], points[i]), j.LandingSurfaceId)) { b = i; break; }
                if (b < 0) continue;
                bool forward = true;
                for (int i = a; i <= b && forward; i++)
                    forward = Math.Abs(c[i].Across) <= half && (i == a || c[i].Along >= c[i - 1].Along - .5);
                if (!forward) continue;
                found.Add(new DeckCrossing { Id = j.Id, EntryDistance = ds[a], ExitDistance = ds[b],
                    Activation = j.Activation ?? "automatic" });
            }
            // A support-ship entry and return must both be present, forward and in order.
            var rejected = new HashSet<string>();
            if (track.HopShortcuts != null) foreach (var lane in track.HopShortcuts)
            {
                if (lane.Crossings == null) continue;
                var x = found.FirstOrDefault(v => v.Id == lane.Crossings[0]);
                var y = found.FirstOrDefault(v => v.Id == lane.Crossings[1]);
                if (x == null || y == null || x.ExitDistance >= y.EntryDistance)
                    foreach (var id in lane.Crossings) rejected.Add(id);
            }
            return found.Where(v => !rejected.Contains(v.Id)).OrderBy(v => v.EntryDistance).ToList();
        }

        // A forward pass from the ramp entry to beyond the landing, inside the corridor at both ends.
        private bool RampTraversal(IReadOnlyList<TrackPoint> points, TrackJump jump)
        {
            double half = (jump.Width - track.CarWidth) / 2;
            var c = new (double Along, double Across)[points.Count];
            for (int i = 0; i < c.Length; i++) c[i] = TrackQueries.JumpCoordinates(points[i], jump);
            int entry = -1;
            for (int i = 1; i < c.Length; i++)
                if (c[i - 1].Along <= 0 && c[i].Along > 0 && Math.Abs(c[i].Across) <= half) { entry = i; break; }
            if (entry < 0) return false;
            int exit = -1;
            for (int i = entry + 1; i < c.Length; i++)
                if (c[i].Along >= jump.RampLength + jump.Gap + track.CarLength / 2 && Math.Abs(c[i].Across) <= half)
                { exit = i; break; }
            if (exit <= 0) return false;
            for (int i = entry + 1; i <= exit; i++) if (!(c[i].Along >= c[i - 1].Along - .5)) return false;
            return true;
        }

        private TrackJump Crest()
        {
            if (track.Jumps != null) foreach (var j in track.Jumps) if (j.Kind == "crest") return j;
            return null;
        }

        // The natural crest: enter and leave the flight section inside its corridor, moving forward.
        private bool CrestTraversal(IReadOnlyList<TrackPoint> located)
        {
            var jump = Crest();
            if (jump == null) return false;
            double half = (jump.Width - track.CarWidth) / 2;
            int first = -1, last = -1;
            for (int i = 0; i < located.Count; i++)
            {
                if (queries.SectionAt(located[i].CourseProgress ?? 0)?.Flight != true) continue;
                if (first < 0) first = i;
                last = i;
            }
            if (first < 0) return false;
            bool Inside(TrackPoint p) => Math.Abs(TrackQueries.JumpCoordinates(p, jump).Across) <= half;
            if (!Inside(located[first]) || !Inside(located[last])) return false;
            for (int i = first + 1; i <= last; i++)
                if (!(located[i].CourseProgress.Value >= located[i - 1].CourseProgress.Value - .5)) return false;
            return true;
        }

        internal (List<string> Jumps, bool[] Unsupported) AssessSupports(IReadOnlyList<TrackPoint> points)
        {
            var unsupported = new bool[points.Count];
            if (track.Decks != null)
            {
                var crossings = DeckCrossings(points);
                var ds = Cumulative(points);
                for (int i = 0; i < points.Count; i++)
                {
                    var p = points[i];
                    if (DeckVehicleSupported(p, HeadingAt(points, i))) continue;
                    bool excused = false;
                    if (track.Jumps != null) foreach (var j in track.Jumps)
                    {
                        var c = TrackQueries.JumpCoordinates(p, j);
                        var crossing = crossings.FirstOrDefault(v => v.Id == j.Id);
                        if (crossing != null && ds[i] >= crossing.EntryDistance - track.CarLength &&
                            ds[i] <= crossing.ExitDistance && c.Along >= -track.CarLength &&
                            Math.Abs(c.Across) <= (j.Width - track.CarWidth) / 2) { excused = true; break; }
                    }
                    unsupported[i] = !excused;
                }
                return (crossings.Select(c => c.Id).ToList(), unsupported);
            }
            if (track.Sections != null)
            {
                var located = Annotate(points);
                bool crest = CrestTraversal(located);
                var jump = Crest();
                double sideHalf = track.CarLength / 2 - .1;
                for (int i = 0; i < located.Length; i++)
                {
                    var p = located[i];
                    var r = queries.LocateRoad(p);
                    if (!string.IsNullOrEmpty(points[i].SectionId) && points[i].SectionId != p.SectionId &&
                        Math.Abs((points[i].Y ?? r.Height) - r.Height) > .75) { unsupported[i] = true; continue; }
                    if (r.Section?.Flight == true) { unsupported[i] = !crest; continue; }
                    double heading = HeadingAt(located, i), sin = Sin(heading), cos = Cos(heading);
                    bool failed = false;
                    for (int f = -1; f <= 1 && !failed; f += 2)
                        for (int side = -1; side <= 1 && !failed; side += 2)
                        {
                            var probe = new TrackPoint(
                                p.X + sin * sideHalf * f + cos * track.CarWidth / 2 * side,
                                p.Z + cos * sideHalf * f - sin * track.CarWidth / 2 * side,
                                p.Y, p.SectionId, p.CourseProgress);
                            var q = queries.LocateRoad(probe);
                            bool edgeFlight = q.Section?.Flight == true && jump != null &&
                                Math.Abs(TrackQueries.JumpCoordinates(probe, jump).Across) <= (track.RoadWidth - track.CarWidth) / 2;
                            bool road = q.Section != null && q.Section.Flight != true && q.Distance <= q.SupportWidth / 2 + 1e-6;
                            if (!road && !edgeFlight) failed = true;
                        }
                    unsupported[i] = failed;
                }
                return (crest && jump != null ? new List<string> { jump.Id } : new List<string>(), unsupported);
            }
            if (track.Supports == null) return (new List<string>(), unsupported);
            var approved = (track.Jumps ?? Array.Empty<TrackJump>()).Where(j => RampTraversal(points, j)).ToList();
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (queries.VehicleSupported(p, HeadingAt(points, i))) continue;
                unsupported[i] = !approved.Any(j =>
                {
                    var c = TrackQueries.JumpCoordinates(p, j);
                    return c.Along >= -track.CarLength && c.Along <= j.CorridorLength &&
                        Math.Abs(c.Across) <= (j.Width - track.CarWidth) / 2;
                });
            }
            return (approved.Select(j => j.Id).ToList(), unsupported);
        }
    }
}
