using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Vehicle
{
    public readonly struct SweepResult
    {
        public TrackPoint Position { get; }
        public TrackPoint Velocity { get; }
        public double Impact { get; }
        public TrackPoint? Point { get; }
        public bool Collided { get; }

        public SweepResult(TrackPoint position, TrackPoint velocity, double impact, TrackPoint? point, bool collided)
        {
            Position = position;
            Velocity = velocity;
            Impact = impact;
            Point = point;
            Collided = collided;
        }
    }

    // sweepVehicle and blockedRouteSection from src/core/barriers.ts. In flight the sweep protects barrier columns and lets
    // a manual Hop clear only the barriers it is permitted (NET-02.2a.7); blockedRouteSection is only used on the ground.
    public sealed class BarrierSweep
    {
        private readonly TrackDefinition track;
        private readonly TrackQueries queries;
        private readonly TrackQueries crossing;

        public BarrierSweep(TrackDefinition track, TrackQueries queries)
        {
            this.track = track;
            this.queries = queries;
            // An approved crest crossing ignores cliff faces (barriers.ts, blockedRouteSection).
            crossing = track.Sections == null ? queries : new TrackQueries(new TrackDefinition
            {
                Id = track.Id, Version = track.Version, Name = track.Name, Centerline = track.Centerline,
                RoadWidth = track.RoadWidth, CarWidth = track.CarWidth, CarLength = track.CarLength,
                Barriers = track.Barriers.Where(b => b.Kind != "cliff-face").ToArray(),
                Length = track.Length, Distances = track.Distances, Start = track.Start, StartFinish = track.StartFinish,
                Bridges = track.Bridges, Supports = track.Supports, WaterOpenings = track.WaterOpenings, Jumps = track.Jumps,
                HopShortcuts = track.HopShortcuts, Sections = track.Sections, Surface = track.Surface, Terrain = track.Terrain,
                TerrainTakeoffs = track.TerrainTakeoffs, Decks = track.Decks, PavedAreas = track.PavedAreas,
            });
        }

        private static double Dot(TrackPoint a, TrackPoint b) => a.X * b.X + a.Z * b.Z;

        /// <summary>Bounded swept capsule: samples are closer than 1/5 of its radius, including rotational motion.</summary>
        public SweepResult Sweep(TrackPoint from, TrackPoint to, double oldHeading, double heading, TrackPoint velocity,
            double fromHeight, double toHeight, bool protectFlight = false, IReadOnlyList<string> permitted = null)
        {
            double angle = Polyline.AngleDelta(oldHeading, heading);
            double travel = Distance(from, to) + System.Math.Abs(angle) * track.CarLength / 2;
            double steps = Max(1, System.Math.Ceiling(travel / .18));
            // The moving point keeps the start's height, section and course progress, as the spread copy does.
            double x = from.X, z = from.Z;
            double mx = (to.X - from.X) / steps, mz = (to.Z - from.Z) / steps;
            double vx = velocity.X, vz = velocity.Z;
            double impact = 0;
            TrackPoint? point = null;
            bool collided = false;
            for (double i = 1; i <= steps; i++)
            {
                x += mx;
                z += mz;
                for (int pass = 0; pass < 4; pass++)
                {
                    var at = new TrackPoint(x, z, from.Y, from.SectionId, from.CourseProgress);
                    var contact = queries.BarrierContact(at, oldHeading + angle * i / steps, 0,
                        fromHeight + (toHeight - fromHeight) * i / steps, protectFlight, permitted);
                    if (!contact.HasValue) break;
                    collided = true;
                    var n = contact.Value.Normal;
                    double incoming = Min(0, vx * n.X + vz * n.Z);
                    impact = Max(impact, -incoming);
                    point = contact.Value.Point;
                    x += n.X * (contact.Value.Depth + .002);
                    z += n.Z * (contact.Value.Depth + .002);
                    double friction = 1 - Min(.2, -incoming * .007);
                    double nvx = (vx - n.X * incoming) * friction, nvz = (vz - n.Z * incoming) * friction;
                    vx = nvx;
                    vz = nvz;
                    double blocked = Min(0, mx * n.X + mz * n.Z);
                    double nmx = (mx - n.X * blocked) * friction, nmz = (mz - n.Z * blocked) * friction;
                    mx = nmx;
                    mz = nmz;
                }
            }
            return new SweepResult(new TrackPoint(x, z, from.Y, from.SectionId, from.CourseProgress), new TrackPoint(vx, vz),
                impact, point, collided);
        }

        /// <summary>
        /// blockedRouteSection([a, b], track): the first capsule (0.12 m clearance) along the segment that meets a barrier.
        /// TypeScript tests only barriers whose boxes meet the segment's swept rectangle; every other barrier fails the
        /// capsule box test first, so testing the whole set gives the same answer.
        /// </summary>
        public bool Blocked(TrackPoint a, TrackPoint b)
        {
            double heading = Atan2(b.X - a.X, b.Z - a.Z);
            double count = Max(1, System.Math.Ceiling(Distance(a, b) / .4));
            for (double j = 0; j <= count; j++)
            {
                var p = DrawSample.Interpolate(a, b, j / count);
                var used = ApprovedCrestCrossing(p) ? crossing : queries;
                double elevation = track.Sections != null || track.Terrain != null ? p.Y ?? 0 : 0;
                if (used.BarrierContact(p, heading, .12, elevation).HasValue) return true;
            }
            return false;
        }

        /// <summary>blockedRouteSection(points, track) as a yes or no: the segments in order, stopping at the first blocked one.</summary>
        public bool Blocked(IReadOnlyList<TrackPoint> points)
        {
            for (int i = 1; i < points.Count; i++) if (Blocked(points[i - 1], points[i])) return true;
            return false;
        }

        private bool ApprovedCrestCrossing(TrackPoint p)
        {
            if (track.Sections == null || track.Jumps == null || !p.CourseProgress.HasValue) return false;
            for (int i = 0; i < track.Jumps.Count; i++)
            {
                var j = track.Jumps[i];
                if (j.Kind == "crest" && p.CourseProgress.Value >= j.EntryProgress && p.CourseProgress.Value <= j.ExitProgress &&
                    System.Math.Abs((p.X - j.From.X) * j.Forward.Z - (p.Z - j.From.Z) * j.Forward.X) <= (j.Width - track.CarWidth) / 2)
                    return true;
            }
            return false;
        }
    }
}
