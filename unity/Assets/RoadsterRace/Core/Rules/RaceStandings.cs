using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using static RoadsterRace.Core.Determinism.SharedMath;
using static RoadsterRace.Core.Geometry.Planar;

namespace RoadsterRace.Core.Rules
{
    /// <summary>Standing in src/core/local-race.ts: one car's place; tied cars share a rank and the next place is skipped.</summary>
    public readonly struct Standing
    {
        public int Player { get; }
        /// <summary>Metres around the common circuit over all laps (not along the car's own line).</summary>
        public double Progress { get; }
        public bool Finished { get; }
        public double? FinishTime { get; }
        public int Rank { get; }

        public Standing(int player, double progress, bool finished, double? finishTime, int rank)
        {
            Player = player; Progress = progress; Finished = finished; FinishTime = finishTime; Rank = rank;
        }

        internal Standing Ranked(int rank) => new Standing(Player, Progress, Finished, FinishTime, rank);
    }

    /// <summary>
    /// NET-02.2c.1: courseProgress and standings of LocalRace in src/core/local-race.ts. It only reads the race: laps,
    /// lap times and finish times are already recorded by the fixed step (Simulation/CarCommit.cs).
    /// </summary>
    public sealed class RaceStandings
    {
        /// <summary>Unfinished cars whose progress differs by less than this many metres share a rank.</summary>
        public const double ProgressTie = 0.01;

        private readonly LocalRace race;
        private readonly double[][] courseMaps;

        public RaceStandings(LocalRace race)
        {
            this.race = race ?? throw new ArgumentNullException(nameof(race));
            var track = race.Track;
            var course = new CourseProjection(track, race.Queries);
            bool branched = (track.Jumps?.Count ?? 0) > 0 || (track.HopShortcuts?.Count ?? 0) > 0;
            courseMaps = race.Cars.Select(car => CourseMap(car.Route, track, course, branched)).ToArray();
        }

        // Each route point's circuit distance, unwrapped, never decreasing and scaled so the line's end is one lap.
        private static double[] CourseMap(CompiledRoute route, TrackDefinition track, CourseProjection course, bool branched)
        {
            var projected = new double[route.Points.Count];
            for (int i = 0; i < projected.Length; i++)
            {
                var point = route.Points[i].Point;
                projected[i] = branched ? course.Project(point).Progress : Polyline.Project(point, track.Centerline, track.Distances).Progress;
            }
            double unwrapped = 0;
            var values = new double[projected.Length];
            for (int i = 1; i < projected.Length; i++)
            {
                double delta = projected[i] - projected[i - 1];
                if (delta < -track.Length / 2) delta += track.Length;
                if (delta > track.Length / 2) delta -= track.Length;
                unwrapped += delta;
                values[i] = Max(values[i - 1], unwrapped);
            }
            double length = values[values.Length - 1];
            for (int i = 0; i < values.Length; i++) values[i] = Clamp(values[i] / Max(1e-9, length)) * track.Length;
            return values;
        }

        public double CourseProgress(int player)
        {
            var car = race.Cars[player];
            var values = courseMaps[player];
            if (car.State.Finished) return race.LapCount * race.Track.Length;
            double length = car.Route.Length;
            double laps = Math.Floor(car.State.Distance / length);
            double t = Polyline.Modulo(car.State.Distance, length) / length * (values.Length - 1);
            int i = (int)Min(values.Length - 2, Math.Floor(t));
            return laps * race.Track.Length + Lerp(values[i], values[i + 1], t - i);
        }

        /// <summary>A finish time in the hundredths Results display, rounded as JavaScript rounds (ties up).</summary>
        public static double Hundredths(double seconds) => Round(seconds * 100);

        /// <summary>
        /// Finished cars first by finish time in hundredths, then the others by progress. Equal cars keep seat order, so a
        /// stable sort is required (OrderBy is stable; List.Sort is not).
        /// </summary>
        public Standing[] Standings()
        {
            var ordered = Enumerable.Range(0, race.Cars.Count)
                .Select(player =>
                {
                    var s = race.Cars[player].State;
                    return new Standing(player, CourseProgress(player), s.Finished, s.FinishTime, 0);
                })
                .OrderBy(s => s.Finished ? 0 : 1)
                .ThenBy(s => s.Finished ? Hundredths(s.FinishTime.Value) : -s.Progress)
                .ToArray();
            for (int i = 0; i < ordered.Length; i++)
            {
                bool tied = i > 0 && ordered[i].Finished == ordered[i - 1].Finished && (ordered[i].Finished
                    ? Hundredths(ordered[i].FinishTime.Value) == Hundredths(ordered[i - 1].FinishTime.Value)
                    : Math.Abs(ordered[i].Progress - ordered[i - 1].Progress) < ProgressTie);
                ordered[i] = ordered[i].Ranked(tied ? ordered[i - 1].Rank : i + 1);
            }
            return ordered;
        }
    }
}
