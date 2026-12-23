using System.Collections.Generic;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using static RoadsterRace.Core.Determinism.SharedMath;

namespace RoadsterRace.Game.Drawings
{
    /// <summary>A ramp, or a Hop onto a support ship, that the drawn pace is too slow to clear. Speeds are in m/s.</summary>
    public sealed class RampWarning
    {
        public string Id { get; }
        /// <summary>True when the player must press Hop there; false for a ramp the car takes by itself.</summary>
        public bool Hop { get; }
        public TrackPoint Point { get; }
        public double Needed { get; }
        public double Drawn { get; }

        public RampWarning(string id, bool hop, TrackPoint point, double needed, double drawn)
        {
            Id = id;
            Hop = hop;
            Point = point;
            Needed = needed;
            Drawn = drawn;
        }
    }

    /// <summary>Measured landing speeds, valid for one rules version and one version of each circuit.</summary>
    public sealed class ClearingTable
    {
        /// <summary>src/content/ramp-clearing.json. A test compares them; the web's tools/ramp-clearing.mjs measures it.</summary>
        public static readonly ClearingTable Current = new ClearingTable(22, new Dictionary<string, (int, IReadOnlyDictionary<string, double>)>
        {
            ["san-diego-fleet"] = (6, new Dictionary<string, double>
            {
                ["carrier-a-crossing"] = 16, ["destroyer-a-return"] = 16.5, ["carrier-b-crossing"] = 17.25, ["destroyer-b-return"] = 12.75,
                ["support-a-return"] = 15.75, ["support-b-return"] = 17, ["support-a-hop"] = 16.25, ["support-b-hop"] = 17.25,
            }),
        });

        public int Rules { get; }
        public IReadOnlyDictionary<string, (int Version, IReadOnlyDictionary<string, double> Crossings)> Tracks { get; }

        public ClearingTable(int rules, IReadOnlyDictionary<string, (int, IReadOnlyDictionary<string, double>)> tracks)
        {
            Rules = rules;
            Tracks = tracks;
        }

        /// <summary>The circuit's speeds, or null when the table is stale or has none for it.</summary>
        public IReadOnlyDictionary<string, double> For(TrackDefinition track) =>
            Rules == VehicleRules.Version && Tracks.TryGetValue(track.Id, out var entry) && entry.Version == track.Version ? entry.Crossings : null;
    }

    /// <summary>src/core/ramp-warnings.ts: advice on the preview. It never changes a line or a race.</summary>
    public static class RampWarnings
    {
        /// <summary>Asked for above the landing limit, because the car only approaches the drawn pace.</summary>
        public const double SpeedMargin = .5;
        /// <summary>How far before the ramp the drawn pace already decides the takeoff speed, in metres.</summary>
        public const double Approach = 6;

        public static List<RampWarning> Find(CompiledRoute route, TrackDefinition track, ClearingTable table = null)
        {
            var warnings = new List<RampWarning>();
            var speeds = (table ?? ClearingTable.Current).For(track);
            if (speeds == null || route.Crossings == null) return warnings;
            foreach (var crossing in route.Crossings)
            {
                TrackJump jump = null;
                if (track.Jumps != null)
                    foreach (var j in track.Jumps) if (j.Id == crossing.Id) { jump = j; break; }
                if (jump == null || !speeds.TryGetValue(crossing.Id, out double landing)) continue;
                double from = crossing.EntryDistance - Approach, to = crossing.EntryDistance + jump.RampLength;
                double drawn = double.PositiveInfinity;
                foreach (var p in route.Points) if (p.Distance >= from && p.Distance <= to) drawn = Min(drawn, p.DesiredSpeed);
                if (!(drawn < landing + SpeedMargin)) continue;
                var at = RouteSampler.Sample(route, crossing.EntryDistance).Point;
                warnings.Add(new RampWarning(crossing.Id, crossing.Activation == "hop", new TrackPoint(at.X, at.Z), landing + SpeedMargin, drawn));
            }
            return warnings;
        }
    }
}
