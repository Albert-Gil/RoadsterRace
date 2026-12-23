using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;

namespace RoadsterRace.Game.Cameras
{
    /// <summary>
    /// resize in src/presentation/scene.ts: the fixed view of a whole circuit on one screen. It turns the camera around the
    /// circuit in steps of five degrees and keeps the closest view that holds the road, the start box, every ramp and the
    /// height of a Hop inside the rectangle. On terrain the road must also be in sight, or a finger could not draw on it.
    /// </summary>
    public sealed class CourseFit
    {
        // sceneTuning.camera, laxAppearance, laxFramingAppearance, fleetCamera and yosemiteAppearance in themes.ts.
        private const double FieldOfView = .5, TerrainFieldOfView = .3, Azimuth = 5, AzimuthStep = 5;
        private const double LargeElevation = 42, PhoneElevation = 65, YosemiteElevation = 58;
        private static readonly double[] TerrainElevations = { 50, 58, 65, 72 };
        private const string Lax = "lax", Fleet = "san-diego-fleet", Yosemite = "capitan-yosemite";
        private const double Degrees = Math.PI / 180, CarHeight = VehicleContact.VehicleHeight, Gravity = VehicleRules.FlightGravity;
        private const int Kept = 8;

        private readonly TrackDefinition _track;
        private readonly TrackQueries _queries;
        private readonly DrawingSurface _surface;
        private readonly Vec3[] _points, _sight;
        private readonly double[] _terrain;
        private readonly double _highest;
        private readonly Vec3 _center;
        private readonly Dictionary<(ScreenArea, bool), CourseFrame> _fits = new Dictionary<(ScreenArea, bool), CourseFrame>();

        private readonly struct Candidate
        {
            public readonly Vec3 Away, Right, Up, Eye;
            public readonly double Distance;
            public readonly int Hidden;

            public Candidate(Vec3 away, Vec3 right, Vec3 up, Vec3 eye, double distance, int hidden)
            {
                Away = away;
                Right = right;
                Up = up;
                Eye = eye;
                Distance = distance;
                Hidden = hidden;
            }
        }

        public CourseFit(TrackDefinition track, TrackQueries queries = null, DrawingSurface surface = null)
        {
            _track = track;
            _queries = queries ?? new TrackQueries(track);
            _surface = surface ?? new DrawingSurface(track, _queries);
            if (track.Terrain != null)
            {
                _terrain = new double[track.Terrain.Rows * track.Terrain.Cols];
                for (int i = 0; i < _terrain.Length; i++) _terrain[i] = track.Terrain.ReadHeight(i % track.Terrain.Cols, i / track.Terrain.Cols);
                _highest = _terrain.Max();
            }
            var points = new List<Vec3>();
            var sight = new List<Vec3>();
            Collect(points, sight);
            _points = points.ToArray();
            _sight = sight.ToArray();
            _center = new Vec3((_points.Min(p => p.X) + _points.Max(p => p.X)) / 2, 0, (_points.Min(p => p.Z) + _points.Max(p => p.Z)) / 2);
        }

        /// <summary>The view for a screen. Turning the phone back and forth reuses earlier answers.</summary>
        /// <param name="drawing">False on menus, where the scenery is only a background and nobody draws.</param>
        public CourseFrame Frame(ScreenArea area, bool drawing = true)
        {
            if (_fits.TryGetValue((area, drawing), out var frame)) return frame;
            if (_fits.Count >= Kept) _fits.Clear();
            return _fits[(area, drawing)] = Fit(area, drawing && _track.Terrain != null);
        }

        // ------------------------------------------------------------------------------------------ what must be visible

        private void Collect(List<Vec3> points, List<Vec3> sight)
        {
            var paths = new List<IReadOnlyList<TrackPoint>> { _track.Centerline };
            if (_track.Jumps != null) paths.AddRange(_track.Jumps.Select(j => j.Branch));
            if (_track.HopShortcuts != null) paths.AddRange(_track.HopShortcuts.Select(h => h.Branch));
            foreach (var path in paths)
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < path.Count; i++)
                    {
                        var edge = TrackQueries.RoadEdge(path, i, _track.RoadWidth, side, path == _track.Centerline);
                        points.Add(new Vec3(edge.X, EdgeHeight(edge, path[i]), edge.Z));
                    }
            if (_track.Terrain != null)
            {
                for (int i = 0; i < points.Count; i += 8) sight.Add(points[i]);
                foreach (var path in paths)
                    for (int i = 0; i < path.Count; i += 4) sight.Add(new Vec3(path[i].X, path[i].Y ?? 0, path[i].Z));
            }
            foreach (var corner in new DrawingQueries(_track, _queries).StartBox())
                points.Add(new Vec3(corner.X, _track.Decks != null ? _queries.DeckPlanningHeight(corner) ?? 0 : 0, corner.Z));

            double hop = VehicleRules.HopLaunchSpeed * VehicleRules.HopLaunchSpeed / (2 * VehicleRules.HopGravity) + CarHeight + .3;
            for (int i = 0, n = points.Count; i < n; i++) points.Add(points[i] + new Vec3(0, hop, 0));
            if (_track.Jumps != null)
                foreach (var jump in _track.Jumps)
                {
                    void Fly(double along, double height) =>
                        points.Add(new Vec3(jump.From.X + jump.Forward.X * along, height, jump.From.Z + jump.Forward.Z * along));
                    foreach (double along in new[] { 8.0, 25, 45 }) Fly(along, hop + jump.LipHeight + (_track.Decks != null ? jump.TakeoffElevation ?? 0 : 0));
                    if (jump.Kind != "crest") continue;
                    double rise = jump.LaunchBoost.Value + VehicleRules.MaxSpeed * jump.LaunchSlope.Value;
                    Fly(VehicleRules.MaxSpeed * rise / Gravity, jump.TakeoffElevation.Value + rise * rise / (2 * Gravity) + CarHeight + .3);
                }
            // The apron walls of LAX and the ships of the Fleet are the readable edge of those courses.
            if (_track.Id == Lax)
                foreach (var wall in _track.Barriers.Where(b => b.Id.StartsWith("lax-apron-edge-", StringComparison.Ordinal)))
                    foreach (var p in wall.Footprint)
                    {
                        points.Add(new Vec3(p.X, wall.BaseHeight ?? 0, p.Z));
                        points.Add(new Vec3(p.X, (wall.BaseHeight ?? 0) + wall.Height, p.Z));
                    }
            if (_track.Decks == null) return;
            foreach (var deck in _track.Decks.Where(d => d.Vessel != null))
                foreach (var p in deck.Footprint)
                {
                    points.Add(new Vec3(p.X, deck.Elevation + .2, p.Z));
                    points.Add(new Vec3(p.X, -1.6, p.Z));
                }
            foreach (var barrier in _track.Barriers.Where(b => b.VesselSurfaceId != null))
                foreach (var p in barrier.Footprint) points.Add(new Vec3(p.X, (barrier.BaseHeight ?? 0) + barrier.Height, p.Z));
        }

        private double EdgeHeight(TrackPoint edge, TrackPoint middle) =>
            _track.Decks != null ? _queries.DeckPlanningHeight(edge) ?? 0
            : _track.Terrain != null ? _queries.TerrainSurface(edge).Height
            : _track.Sections != null ? _queries.RoadHeight(middle.CourseProgress ?? 0) : 0;

        // ------------------------------------------------------------------------------------------ choosing the direction

        private double Elevation(ScreenArea area) => _track.Id switch
        {
            Lax => area.Portrait ? 68 : 60,
            Fleet => area.Portrait || area.Phone ? 68 : 64,
            _ => Math.Max(_track.Id == Yosemite ? YosemiteElevation : 0, area.Phone ? PhoneElevation : LargeElevation),
        };

        private CourseFrame Fit(ScreenArea area, bool terrain)
        {
            var edges = area.Course;
            double w = area.Width, h = area.Height, aspect = w / h;
            double tangent = Math.Tan((_track.Terrain != null ? TerrainFieldOfView : FieldOfView) / 2);
            double cx = (edges.Left - edges.Right) / w, cy = (edges.Bottom - edges.Top) / h;
            double rx = Math.Max(.2, (w - edges.Left - edges.Right - 2 * area.Clearance) / w), ry = Math.Max(.2, (h - edges.Top - edges.Bottom - 2 * area.Clearance) / h);

            Candidate Look(double yawDegrees, double elevation)
            {
                double yaw = yawDegrees * Degrees;
                var away = new Vec3(Math.Sin(yaw) * Math.Cos(elevation), Math.Sin(elevation), -Math.Cos(yaw) * Math.Cos(elevation));
                var right = new Vec3(Math.Cos(yaw), 0, Math.Sin(yaw));
                // The web takes the opposite product, which points down. It thereby swaps the top and bottom insets and moves the
                // course toward the larger one, up to 28 points on an iPhone; here the road stays clear of both (U3.2.2).
                var up = Vec3.Cross(right, away);
                var direction = new CourseFrame(away, right, up, cx, cy, rx, ry, tangent, aspect, default);
                double distance = 0;
                foreach (var p in _points) distance = Math.Max(distance, direction.Needed(p - _center));
                var eye = direction.Position(new CameraPose(_center, distance));
                return new Candidate(away, right, up, eye, distance, terrain ? Hidden(eye) : 0);
            }

            double angle = Elevation(area) * Degrees;
            bool naval = _track.Id == Fleet;
            var fit = Look(naval ? (area.Portrait ? 165 : area.Phone ? 210 : 180) : Azimuth, angle);
            var choices = new List<Candidate> { fit };
            double turn = terrain && _track.Id != Yosemite ? 360 : 180;
            if (!naval)
                for (double yaw = 0; yaw < turn; yaw += AzimuthStep)
                {
                    var c = Look(yaw, angle);
                    choices.Add(c);
                    if (c.Hidden < fit.Hidden || (c.Hidden == fit.Hidden && c.Distance < fit.Distance * .995)) fit = c;
                }
            if (terrain) fit = InSight(fit, choices, angle, turn, Look);
            return new CourseFrame(fit.Away, fit.Right, fit.Up, cx, cy, rx, ry, tangent, aspect, new CameraPose(_center, fit.Distance));
        }

        // Prefers a direction from which every road point can be drawn on, and looks from higher up only when none has that.
        private Candidate InSight(Candidate fit, List<Candidate> choices, double angle, double turn, Func<double, double, Candidate> look)
        {
            int blocked = Blocked(fit.Eye, int.MaxValue);
            void Try(IEnumerable<Candidate> candidates, int count)
            {
                foreach (var c in candidates.OrderBy(c => c.Hidden).ThenBy(c => c.Distance).Take(count))
                {
                    if (blocked == 0) return;
                    int hidden = Blocked(c.Eye, blocked);
                    if (hidden >= blocked) continue;
                    fit = c;
                    blocked = hidden;
                }
            }

            Try(choices, 8);
            foreach (double degrees in TerrainElevations)
            {
                if (blocked == 0) break;
                if (degrees * Degrees < angle) continue;
                var higher = new List<Candidate>();
                for (double yaw = 0; yaw < turn; yaw += AzimuthStep) higher.Add(look(yaw, degrees * Degrees));
                Try(higher, 3);
            }
            return fit;
        }

        /// <summary>hiddenTerrainRoadPoints: a quick count of the road points behind a hill.</summary>
        private int Hidden(Vec3 eye)
        {
            var grid = _track.Terrain;
            double maxX = grid.MinX + (grid.Cols - 1) * grid.Cell, maxZ = grid.MinZ + (grid.Rows - 1) * grid.Cell;
            int hidden = 0;
            foreach (var p in _sight)
            {
                double dx = eye.X - p.X, dz = eye.Z - p.Z, span = Math.Sqrt(dx * dx + dz * dz), y = p.Y + .05;
                for (double d = 1; d < Math.Min(span, 240); d += d < 5 ? 1 : 3)
                {
                    double t = d / span, x = p.X + dx * t, z = p.Z + dz * t, ray = y + (eye.Y - y) * t + .05;
                    if (ray > _highest) break; // it only rises from here
                    if (x < grid.MinX || z < grid.MinZ || x > maxX || z > maxZ) continue;
                    if (!(TerrainHeight(grid, x, z) > ray)) continue;
                    hidden++;
                    break;
                }
            }
            return hidden;
        }

        // TrackQueries.SampleTerrain for a point inside the grid, from an array: a fit asks for millions of heights.
        private double TerrainHeight(TerrainSurface grid, double x, double z)
        {
            double u = Math.Min((x - grid.MinX) / grid.Cell, grid.Cols - 1.000001), v = Math.Min((z - grid.MinZ) / grid.Cell, grid.Rows - 1.000001);
            int col = (int)u, row = (int)v, i = row * grid.Cols + col, below = i + grid.Cols;
            u -= col;
            double near = _terrain[i] + (_terrain[i + 1] - _terrain[i]) * u, far = _terrain[below] + (_terrain[below + 1] - _terrain[below]) * u;
            return near + (far - near) * (v - row);
        }

        /// <summary>terrainDrawingOcclusion: the road points that a finger could not draw on, by the drawing ray itself.</summary>
        /// <param name="limit">Stops counting here: a direction that hides as many points as the best one cannot win.</param>
        private int Blocked(Vec3 eye, int limit)
        {
            int blocked = 0;
            foreach (var p in _sight)
            {
                if (blocked >= limit) break;
                var hit = _surface.Hit(eye, p - eye);
                if (!hit.HasValue || Math.Sqrt((hit.Value.X - p.X) * (hit.Value.X - p.X) + (hit.Value.Z - p.Z) * (hit.Value.Z - p.Z)) > .06) blocked++;
            }
            return blocked;
        }
    }
}
