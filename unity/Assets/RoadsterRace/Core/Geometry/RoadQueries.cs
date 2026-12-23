using System;
using System.Collections.Generic;
using RoadsterRace.Core.Track;
using P = RoadsterRace.Core.Track.TrackPoint;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Geometry
{
    /// <summary>
    /// The nearest road to a point (<see cref="TrackQueries.LocateRoad"/>). A struct and not a tuple: a tuple of eight values
    /// nests the last one in another tuple, which Unity's Mono boxes each time one is made (24 bytes; AUD-01.1.6).
    /// </summary>
    public readonly struct RoadLocation
    {
        public double Distance { get; }
        public double Progress { get; }
        public double Score { get; }
        public P Point { get; }
        public string BranchId { get; }
        public RoadSection Section { get; }
        public double Height { get; }
        public double SupportWidth { get; }

        public RoadLocation(double distance, double progress, double score, P point, string branchId, RoadSection section,
            double height, double supportWidth)
        {
            Distance = distance; Progress = progress; Score = score; Point = point; BranchId = branchId; Section = section;
            Height = height; SupportWidth = supportWidth;
        }
    }

    public sealed partial class TrackQueries
    {
        private readonly TrackDefinition track;
        private readonly SegmentGrid road;
        public SegmentGrid Centerline { get; }

        public TrackQueries(TrackDefinition track)
        {
            this.track = track;
            Centerline = new SegmentGrid(track.Centerline, track.Distances);
            road = track.HopShortcuts == null ? Centerline :
                new SegmentGrid(track.Centerline, track.Distances, track.HopShortcuts);
            boxes = new Box[track.Barriers.Count];
            for (int i = 0; i < boxes.Length; i++) boxes[i] = new Box(track.Barriers[i].Footprint);
        }

        public static P RoadEdge(IReadOnlyList<P> path, int index, double width, int side, bool closed = true)
        {
            int n = closed ? path.Count - 1 : path.Count, i = index % n;
            var p = path[index];
            if (!closed && (i == 0 || i == n - 1))
            {
                var start = path[i == 0 ? 0 : i - 1];
                var end = path[i == 0 ? 1 : i];
                double d = Nonzero(Distance(start, end));
                return new P(p.X - (end.Z - start.Z) / d * width / 2 * side, p.Z + (end.X - start.X) / d * width / 2 * side);
            }
            var a = path[(i + n - 1) % n];
            var b = path[(i + 1) % n];
            double da = Nonzero(Distance(a, p)), db = Nonzero(Distance(p, b));
            double nx = -(p.Z - a.Z) / da - (b.Z - p.Z) / db, nz = (p.X - a.X) / da + (b.X - p.X) / db;
            double length = Nonzero(Hypot(nx, nz));
            nx /= length;
            nz /= length;
            double dot = Math.Abs(nx * -(b.Z - p.Z) / db + nz * (b.X - p.X) / db);
            double radius = width / 2 * side / Max(.8, dot);
            return new P(p.X + nx * radius, p.Z + nz * radius);
        }

        private double Wrap(double s) => ((s % track.Length) + track.Length) % track.Length;
        public RoadSection SectionAt(double s)
        {
            if (track.Sections == null) return null;
            double p = Wrap(s);
            var sections = track.Sections;
            for (int i = 0; i < sections.Count; i++)
            {
                var section = sections[i];
                if (p >= section.From - 1e-6 && p < section.To - 1e-6) return section;
            }
            return sections[0];
        }

        private static double Profile(IReadOnlyList<ProfileSample> samples, double at, bool terrain = false)
        {
            for (int i = 1; i < samples.Count; i++)
            {
                var a = samples[i - 1];
                var b = samples[i];
                if (at > b.Distance) continue;
                double t = (at - a.Distance) / Nonzero(b.Distance - a.Distance);
                return Lerp(a.Value, b.Value, terrain ? t : Clamp(t));
            }
            return samples[samples.Count - 1].Value;
        }

        public double RoadSupportWidth(double s, RoadSection own = null)
        {
            var section = own ?? SectionAt(s);
            if (section == null) return track.RoadWidth;
            if (!(section.SupportWidths?.Count > 0)) return section.SupportWidth;
            return Profile(section.SupportWidths, Clamp((own == null ? Wrap(s) : s) - section.From, section.To - section.From));
        }

        public double RoadHeight(double s)
        {
            double at = Wrap(s);
            if (track.Decks != null)
            {
                var ds = track.Distances;
                int lo = 0, hi = ds.Count - 1;
                while (lo + 1 < hi)
                {
                    int mid = (lo + hi) / 2;
                    if (ds[mid] <= at) lo = mid;
                    else hi = mid;
                }
                var p = Mix(track.Centerline[lo], track.Centerline[hi], (at - ds[lo]) / Max(1e-9, ds[hi] - ds[lo]));
                return DeckPlanningHeight(p) ?? 0;
            }
            if (track.Terrain != null) return Profile(track.Terrain.RoadHeights, at, true);
            var section = SectionAt(s);
            return section == null ? 0 : Profile(section.Heights, Clamp(at - section.From, section.To - section.From));
        }

        public double RoadGrade(double s) => (RoadHeight(s + .15) - RoadHeight(s - .15)) / .3;

        public RoadLocation LocateRoad(P p, double? previous = null, double window = 12)
        {
            var r = road.Search(p, previous ?? p.CourseProgress, track.Length, window + track.RoadWidth * 2, window);
            var section = SectionAt(r.Progress);
            double? height = track.Decks == null ? null : DeckPlanningHeight(p);
            if (height == null && r.Branch != null && track.Terrain?.BranchHeights != null &&
                track.Terrain.BranchHeights.TryGetValue(r.Branch.Id, out double y)) height = y;
            double width = r.Branch != null ? r.Branch.Width + 2 : section == null ? 0 : RoadSupportWidth(r.Progress);
            return new RoadLocation(r.Distance, r.Progress, r.Score, r.Point, r.Branch?.Id, section, height ?? RoadHeight(r.Progress), width);
        }

        public double SampleTerrain(P p)
        {
            var t = track.Terrain;
            double x = Clamp((p.X - t.MinX) / t.Cell, t.Cols - 1.000001), z = Clamp((p.Z - t.MinZ) / t.Cell, t.Rows - 1.000001);
            int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
            double Row(int row) => Lerp(t.ReadHeight(i, row), t.ReadHeight(i + 1, row), x - i);
            return Lerp(Row(j), Row(j + 1), z - j);
        }

        public (double Height, double RoadDistance, string BranchId) TerrainSurface(P p)
        {
            // A stale progress hint must never choose a different physical height.
            var r = LocateRoad(new P(p.X, p.Z));
            for (int i = 0; i < boxes.Length; i++)
            {
                var b = track.Barriers[i];
                if (boxes[i].Overlaps(p, p, 0) && Inside(p, b.Footprint))
                    return (b.BaseHeight ?? 0, r.Distance, r.BranchId);
            }
            double t = Clamp((r.Distance - track.RoadWidth / 2 - .15) / 1.5);
            return (Lerp(r.Height, SampleTerrain(p), t * t * (3 - 2 * t)), r.Distance, r.BranchId);
        }
    }
}
