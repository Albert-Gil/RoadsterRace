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
    // Port of routeContacts, blockedRouteSection (barriers.ts) and hazardSpans (hazards.ts).
    public sealed partial class RouteCompiler
    {
        private const double MergeGap = 8, ResetMargin = 3;
        private readonly Dictionary<string, TrackQueries> subsets = new Dictionary<string, TrackQueries>();

        // TypeScript filters track.barriers and queries the copy. Only whether any
        // remaining barrier touches matters here, so a filtered copy is equivalent.
        private TrackQueries Subset(Func<TrackBarrier, bool> keep, string key)
        {
            if (subsets.TryGetValue(key, out var cached)) return cached;
            var barriers = track.Barriers.Where(keep).ToArray();
            var copy = new TrackDefinition
            {
                Id = track.Id, Version = track.Version, Name = track.Name, Centerline = track.Centerline,
                RoadWidth = track.RoadWidth, CarWidth = track.CarWidth, CarLength = track.CarLength, Barriers = barriers,
                Length = track.Length, Distances = track.Distances, Start = track.Start, StartFinish = track.StartFinish,
                Bridges = track.Bridges, Supports = track.Supports, WaterOpenings = track.WaterOpenings, Jumps = track.Jumps,
                HopShortcuts = track.HopShortcuts, Sections = track.Sections, Surface = track.Surface, Terrain = track.Terrain,
                TerrainTakeoffs = track.TerrainTakeoffs, Decks = track.Decks, PavedAreas = track.PavedAreas,
            };
            var result = new TrackQueries(copy);
            subsets[key] = result;
            return result;
        }

        private bool ApprovedCrestCrossing(TrackPoint p)
        {
            if (track.Sections == null || track.Jumps == null || !p.CourseProgress.HasValue) return false;
            foreach (var j in track.Jumps)
                if (j.Kind == "crest" && p.CourseProgress.Value >= j.EntryProgress && p.CourseProgress.Value <= j.ExitProgress &&
                    Math.Abs((p.X - j.From.X) * j.Forward.Z - (p.Z - j.From.Z) * j.Forward.X) <= (j.Width - track.CarWidth) / 2)
                    return true;
            return false;
        }

        private double ContactElevation(TrackPoint p) =>
            track.Sections != null || track.Terrain != null ? p.Y ?? 0 : 0;

        // Per-point vehicle contact along a drawn line: capsule at the point, heading along the line.
        internal bool[] RouteContacts(IReadOnlyList<TrackPoint> points, IReadOnlyCollection<string> permitted)
        {
            string key = "route\n" + string.Join("\n", permitted);
            var physical = permitted.Count == 0 ? queries : Subset(b => !permitted.Contains(b.Id), key);
            var crossing = track.Sections == null ? physical :
                Subset(b => !permitted.Contains(b.Id) && b.Kind != "cliff-face", key + "\ncrossing");
            var blocked = new bool[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                var used = ApprovedCrestCrossing(p) ? crossing : physical;
                blocked[i] = used.BarrierContact(p, HeadingAt(points, i), 0, ContactElevation(p)).HasValue;
            }
            return blocked;
        }

        // blockedRouteSection(points, { ...track, barriers: [obstacle] }) for one segment.
        private TrackPoint? BlockedBy(TrackPoint a, TrackPoint b, TrackBarrier obstacle)
        {
            var local = Subset(x => ReferenceEquals(x, obstacle), "obstacle\n" + obstacle.Id);
            var crossing = track.Sections == null ? local :
                Subset(x => ReferenceEquals(x, obstacle) && x.Kind != "cliff-face", "obstacle\n" + obstacle.Id + "\ncrossing");
            double heading = Heading(a, b);
            int count = (int)Max(1, Math.Ceiling(Distance(a, b) / .4));
            for (int j = 0; j <= count; j++)
            {
                var p = DrawSample.Interpolate(a, b, (double)j / count);
                var used = ApprovedCrestCrossing(p) ? crossing : local;
                if (used.BarrierContact(p, heading, .12, ContactElevation(p)).HasValue) return p;
            }
            return null;
        }

        internal List<RouteHazard> HazardSpans(IReadOnlyList<RoutePoint> points, bool[] blocked, bool[] unsupported,
            IReadOnlyList<double> course, double length)
        {
            int n = points.Count - 1;
            var clear = new bool[n];
            bool any = false, all = true;
            for (int i = 0; i < n; i++)
            {
                clear[i] = !(blocked[i] || unsupported[i]);
                any |= clear[i];
                all &= clear[i];
            }
            var spans = new List<RouteHazard>();
            if (all || !any) return spans;
            double spacing = length / n;
            int gapPoints = (int)Math.Ceiling((MergeGap + track.CarLength) / spacing);
            // Start scanning just after a long clear stretch so no span is split by the lap seam.
            int origin = 0;
            for (int i = 0; i < n; i++)
            {
                int run = 0;
                while (run < n && clear[Modulo(i - run, n)]) run++;
                if (run >= gapPoints || run == n) { origin = i + 1; break; }
            }
            int resetPoints = (int)Math.Ceiling(ResetMargin / spacing);
            for (int k = 0; k < n; k++)
            {
                int i = origin + k;
                if (clear[Modulo(i, n)]) continue;
                int end = i;
                string kind = blocked[Modulo(i, n)] ? "barrier" : "support";
                // Extend until a clear stretch long enough to hold the car.
                for (int j = i + 1; j < origin + n + gapPoints; j++)
                {
                    if (!clear[Modulo(j, n)])
                    {
                        end = j;
                        if (blocked[Modulo(j, n)]) kind = "barrier";
                        continue;
                    }
                    int run = 0;
                    while (run < gapPoints && clear[Modulo(j + run, n)]) run++;
                    if (run >= gapPoints) break;
                    j += run - 1;
                }
                double At(int index) => points[Modulo(index, n)].Distance + Math.Floor((double)index / n) * length;
                double CourseAt(int index) => course[Modulo(index, n)] + Math.Floor((double)index / n) * track.Length;
                int reset = end + 1 + resetPoints;
                double from = At(i), to = At(reset), wrapped = Modulo(from, length);
                spans.Add(new RouteHazard { From = wrapped, To = to - (from - wrapped),
                    Course = Max(0, CourseAt(reset) - CourseAt(i)), Kind = kind });
                k = end - origin;
            }
            return spans.OrderBy(s => s.From).ToList();
        }
    }
}
