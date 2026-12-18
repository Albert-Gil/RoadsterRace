using System.Collections.Generic;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Core.Route
{
    // Compiler v21 output, mirroring CompiledRoute in src/core/types.ts.
    // Optional TypeScript members are null here when TypeScript omits them.
    public readonly struct RoutePoint
    {
        public TrackPoint Point { get; }
        public double Distance { get; }
        public double DesiredSpeed { get; }
        public double Curvature { get; }

        public RoutePoint(TrackPoint point, double distance, double desiredSpeed, double curvature)
        {
            Point = point;
            Distance = distance;
            DesiredSpeed = desiredSpeed;
            Curvature = curvature;
        }
    }

    public sealed class RouteHazard
    {
        public double From { get; internal set; }
        public double To { get; internal set; }
        public double Course { get; internal set; }
        public string Kind { get; internal set; }
    }

    public sealed class HopTraversal
    {
        public string Id { get; internal set; }
        public double EntryDistance { get; internal set; }
        public double ExitDistance { get; internal set; }
    }

    public sealed class DeckCrossing
    {
        public string Id { get; internal set; }
        public double EntryDistance { get; internal set; }
        public double ExitDistance { get; internal set; }
        public string Activation { get; internal set; }
    }

    public sealed class CompiledRoute
    {
        public int Version { get; internal set; }
        public string TrackId { get; internal set; }
        public int TrackVersion { get; internal set; }
        public IReadOnlyList<RoutePoint> Points { get; internal set; }
        public double Length { get; internal set; }
        public double DrawingDuration { get; internal set; }
        public int? RemovedPoints { get; internal set; }
        public double? RemovedSeconds { get; internal set; }
        public IReadOnlyList<string> Jumps { get; internal set; }
        public IReadOnlyList<HopTraversal> HopShortcuts { get; internal set; }
        public IReadOnlyList<RouteHazard> Hazards { get; internal set; }
        public IReadOnlyList<DeckCrossing> Crossings { get; internal set; }
    }

    // Raw lead-in and tail are display-only. They never enter geometry, pace or validation.
    public sealed class DrawingTrim
    {
        public IReadOnlyList<DrawSample> LeadIn { get; internal set; }
        public IReadOnlyList<DrawSample> Tail { get; internal set; }
        public bool Joined { get; internal set; }
    }

    public sealed class RouteResult
    {
        public bool Ok { get; private set; }
        public string Message { get; private set; }
        public TrackPoint? Point { get; private set; }
        public CompiledRoute Route { get; private set; }
        public DrawingTrim Drawing { get; private set; }

        internal static RouteResult Fail(string message, TrackPoint? point = null) =>
            new RouteResult { Message = message, Point = point };

        internal static RouteResult Accept(CompiledRoute route, DrawingTrim drawing) =>
            new RouteResult { Ok = true, Route = route, Drawing = drawing };
    }
}
