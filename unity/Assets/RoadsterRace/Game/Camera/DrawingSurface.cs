using System;
using System.Collections.Generic;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Game.Cameras
{
    /// <summary>
    /// The heights a finger draws on, and the way back from the screen to the course: groundPoint and project in
    /// src/presentation/scene.ts, planningHeight in planning-height.ts and drawingRay in src/core/elevation.ts.
    /// </summary>
    public sealed class DrawingSurface
    {
        /// <summary>Flat courses: the line is drawn just above the road.</summary>
        public const double LineLift = .15;
        private const double CourseWindow = 64;

        private readonly TrackDefinition _track;
        private readonly TrackQueries _queries;
        private readonly double _low, _high;
        // The centerline and every Hop lane, piece by piece, with the course distance at both ends.
        private readonly List<(TrackPoint A, TrackPoint B, double From, double To, double HeightA, double HeightB)> _pieces =
            new List<(TrackPoint, TrackPoint, double, double, double, double)>();

        public DrawingSurface(TrackDefinition track, TrackQueries queries = null)
        {
            _track = track;
            _queries = queries ?? new TrackQueries(track);
            if (track.Terrain != null)
            {
                for (int row = 0; row < track.Terrain.Rows; row++)
                    for (int col = 0; col < track.Terrain.Cols; col++)
                    {
                        double height = track.Terrain.ReadHeight(col, row);
                        _low = Math.Min(_low, height);
                        _high = Math.Max(_high, height);
                    }
                return;
            }
            if (track.Sections == null) return;
            for (int i = 1; i < track.Centerline.Count; i++)
                Add(track.Centerline[i - 1], track.Centerline[i], track.Distances[i - 1], track.Distances[i]);
            if (track.HopShortcuts == null) return;
            foreach (var lane in track.HopShortcuts)
            {
                var along = new double[lane.Branch.Count];
                for (int i = 1; i < along.Length; i++) along[i] = along[i - 1] + Distance(lane.Branch[i - 1], lane.Branch[i]);
                double length = along[along.Length - 1];
                for (int i = 1; i < along.Length; i++)
                    Add(lane.Branch[i - 1], lane.Branch[i], Mix(lane.EntryProgress, lane.ExitProgress, along[i - 1] / length),
                        Mix(lane.EntryProgress, lane.ExitProgress, along[i] / length));
            }
        }

        private void Add(TrackPoint a, TrackPoint b, double from, double to) => _pieces.Add((a, b, from, to, RoadHeight(a, from), RoadHeight(b, to)));
        private double RoadHeight(TrackPoint p, double progress) => (_track.Decks == null ? null : _queries.DeckPlanningHeight(p)) ?? _queries.RoadHeight(progress);
        private static double Mix(double a, double b, double t) => a + (b - a) * t;
        private static double Distance(TrackPoint a, TrackPoint b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

        /// <summary>The height of the drawing guide: the road, or a straight bridge from a ramp to its landing.</summary>
        public double Height(TrackPoint p)
        {
            if (_track.Decks != null) return _queries.DeckPlanningHeight(p) ?? 0;
            if (_track.Terrain != null) return _queries.TerrainSurface(p).Height;
            if (_track.Sections != null) return p.Y ?? _queries.LocateRoad(p).Height;
            if (_track.Jumps == null) return 0;
            foreach (var jump in _track.Jumps)
            {
                var (along, across) = TrackQueries.JumpCoordinates(p, jump);
                if (Math.Abs(across) > jump.Width / 2 || along < 0 || along > jump.RampLength + jump.Gap) continue;
                return along <= jump.RampLength ? along / jump.RampLength * jump.LipHeight : (1 - (along - jump.RampLength) / jump.Gap) * jump.LipHeight;
            }
            return 0;
        }

        /// <summary>Where a drawn point appears in the scene.</summary>
        public Vec3 Place(TrackPoint p) => new Vec3(p.X, p.Y ?? Height(p) + LineLift, p.Z);

        /// <summary>The course point under a screen ray, or null when the ray misses the course.</summary>
        /// <param name="previous">The last drawn point. On roads that cross it decides which level the finger is on.</param>
        public TrackPoint? Hit(Vec3 eye, Vec3 ray, TrackPoint? previous = null) =>
            _track.Terrain != null ? OnTerrain(eye, ray, previous) : _track.Sections != null ? OnRoad(eye, ray, previous) : OnFlat(eye, ray);

        private TrackPoint? OnFlat(Vec3 eye, Vec3 ray)
        {
            if (Math.Abs(ray.Y) < 1e-8) return null;
            if (_track.Jumps != null)
                foreach (var jump in _track.Jumps)
                    for (int part = 0; part < 2; part++)
                    {
                        bool gap = part == 1;
                        double start = gap ? jump.RampLength : 0, end = gap ? jump.RampLength + jump.Gap : jump.RampLength;
                        double slope = gap ? -jump.LipHeight / jump.Gap : jump.LipHeight / jump.RampLength;
                        double height = LineLift + (gap ? jump.LipHeight : 0)
                            + slope * ((eye.X - jump.From.X) * jump.Forward.X + (eye.Z - jump.From.Z) * jump.Forward.Z - start) - eye.Y;
                        double at = height / (ray.Y - slope * (ray.X * jump.Forward.X + ray.Z * jump.Forward.Z));
                        var p = At(eye, ray, at);
                        var (along, across) = TrackQueries.JumpCoordinates(p, jump);
                        if (at > 0 && along >= start && along <= end && Math.Abs(across) <= jump.Width / 2) return p;
                    }
            return At(eye, ray, (LineLift - eye.Y) / ray.Y);
        }

        private static TrackPoint At(Vec3 eye, Vec3 ray, double t) => new TrackPoint(eye.X + ray.X * t, eye.Z + ray.Z * t);

        private TrackPoint? OnTerrain(Vec3 eye, Vec3 ray, TrackPoint? previous)
        {
            if (ray.Y >= -1e-8) return null;
            double Above(double t) => eye.Y + ray.Y * t - _queries.TerrainSurface(At(eye, ray, t)).Height;
            // Find the first surface in steps of two metres, then halve. Stepping cannot jump between the sides of a steep hill.
            double from = Math.Max(0, (_high + 5 - eye.Y) / ray.Y), to = (_low - 5 - eye.Y) / ray.Y, step = 2 / ray.Length, above = from;
            for (double t = from; t <= to + step; t += step)
            {
                double at = Math.Min(t, to);
                if (eye.Y + ray.Y * at - _queries.SampleTerrain(At(eye, ray, at)) > 6 || Above(at) > 0) { above = at; continue; }
                double lo = above, hi = at;
                for (int i = 0; i < 18; i++)
                {
                    double mid = (lo + hi) / 2;
                    if (Above(mid) > 0) lo = mid;
                    else hi = mid;
                }
                var hit = At(eye, ray, (lo + hi) / 2);
                var road = _queries.LocateRoad(hit, previous?.CourseProgress);
                return new TrackPoint(hit.X, hit.Z, _queries.TerrainSurface(hit).Height, road.Section?.Id, road.Progress);
            }
            return null;
        }

        private TrackPoint? OnRoad(Vec3 eye, Vec3 ray, TrackPoint? previous)
        {
            double length = _track.Length, hint = previous?.CourseProgress ?? 0, best = double.PositiveInfinity;
            double Near(double progress) => progress + Math.Floor((hint - progress) / length + .5) * length;
            TrackPoint? found = null;
            foreach (var (a, b, from, to, heightA, heightB) in _pieces)
            {
                if (Math.Abs(Near((from + to) / 2) - hint) > CourseWindow) continue;
                double dx = b.X - a.X, dz = b.Z - a.Z, piece = Math.Sqrt(dx * dx + dz * dz);
                if (piece == 0) piece = 1;
                double grade = (heightB - heightA) / piece, nx = -grade * dx / piece, nz = -grade * dz / piece;
                double facing = nx * ray.X + ray.Y + nz * ray.Z;
                if (Math.Abs(facing) < 1e-8) continue;
                double at = (nx * (a.X - eye.X) + heightA - eye.Y + nz * (a.Z - eye.Z)) / facing;
                if (at < 0) continue;
                var p = At(eye, ray, at);
                double t = Math.Max(0, Math.Min(1, ((p.X - a.X) * dx + (p.Z - a.Z) * dz) / (piece * piece)));
                double x = p.X - Mix(a.X, b.X, t), z = p.Z - Mix(a.Z, b.Z, t), progress = Near(Mix(from, to, t));
                double reach = previous.HasValue ? Distance(p, previous.Value) * 1.75 + 2 : 16;
                double score = Math.Sqrt(x * x + z * z) + Math.Max(0, Math.Abs(progress - hint) - reach) * .8;
                if (score >= best) continue;
                best = score;
                found = _track.Decks != null
                    ? new TrackPoint(p.X, p.Z, _queries.DeckPlanningHeight(p) ?? Mix(heightA, heightB, t), _queries.DeckAt(p)?.Id ?? "fleet-road", progress)
                    : new TrackPoint(p.X, p.Z, _queries.RoadHeight(progress), _queries.SectionAt(progress).Id, progress);
            }
            return found;
        }
    }
}
