using System;
using System.Collections.Generic;
using System.Linq;
using static RoadsterRace.Core.Determinism.SharedMath;

namespace RoadsterRace.Core.Rules
{
    public enum PointsTable { Local, Online }

    /// <summary>One scheduled race: a circuit at its version.</summary>
    public readonly struct TournamentRound
    {
        public string CircuitId { get; }
        public int TrackVersion { get; }
        public TournamentRound(string circuitId, int trackVersion) { CircuitId = circuitId; TrackVersion = trackVersion; }
    }

    /// <summary>One seat's result in a round; a null rank is a car that did not finish, withdrew or sat out.</summary>
    public readonly struct SeriesFinish
    {
        public string Seat { get; }
        public int? Rank { get; }
        public double? FinishTime { get; }
        public SeriesFinish(string seat, int? rank, double? finishTime) { Seat = seat; Rank = rank; FinishTime = finishTime; }
    }

    public sealed class SeriesRound
    {
        public int Round { get; }
        public IReadOnlyList<SeriesFinish> Finishes { get; }
        public IReadOnlyDictionary<string, int> Points { get; }
        internal SeriesRound(int round, IReadOnlyList<SeriesFinish> finishes, IReadOnlyDictionary<string, int> points)
        {
            Round = round; Finishes = finishes; Points = points;
        }
    }

    public readonly struct SeriesRow
    {
        public string Seat { get; }
        public int Points { get; }
        public int Finished { get; }
        public int Rank { get; }
        public SeriesRow(string seat, int points, int finished, int rank) { Seat = seat; Points = points; Finished = finished; Rank = rank; }
    }

    /// <summary>
    /// NET-02.2c.2: src/core/series.ts, the series keyed by seat ids that local tours and the online Grand Prix score with.
    /// Immutable: each committed round returns a new series. Saved-series versions and migration are not part of this port
    /// (saves are outside U2). The error messages are the TypeScript ones.
    /// </summary>
    public sealed class Series
    {
        public IReadOnlyList<string> Seats { get; }
        public int Laps { get; }
        public PointsTable Table { get; }
        public IReadOnlyList<TournamentRound> Rounds { get; }
        public IReadOnlyList<SeriesRound> Results { get; }

        private Series(IReadOnlyList<string> seats, int laps, PointsTable table, IReadOnlyList<TournamentRound> rounds,
            IReadOnlyList<SeriesRound> results)
        {
            Seats = seats; Laps = laps; Table = table; Rounds = rounds; Results = results;
        }

        public static Series Create(IReadOnlyList<TournamentRound> rounds, IReadOnlyList<string> seats, int laps, PointsTable table)
        {
            if (seats.Distinct(StringComparer.Ordinal).Count() != seats.Count || seats.Count < 2 || seats.Count > 8)
                throw new ArgumentException("A series needs two to eight distinct seats.");
            if (rounds.Count < 1 || rounds.Count > 12) throw new ArgumentException("Choose one to twelve races.");
            if (laps < 1 || laps > 6) throw new ArgumentException("Choose between one and six laps.");
            return new Series(seats.ToArray(), laps, table, rounds.ToArray(), Array.Empty<SeriesRound>());
        }

        /// <summary>
        /// The ranks the room gives a finished race (score in src/online/room-machine.ts): competition ranks on hundredths
        /// among the seats with a positive finish time; every other seat gets no rank and no time.
        /// </summary>
        public static SeriesFinish[] RankFinishes(IReadOnlyList<(string Seat, double? FinishTime)> finishes)
        {
            var rows = finishes.Select(f => (f.Seat, Time: f.FinishTime is double t && IsFinite(t) && t > 0 ? t : (double?)null)).ToArray();
            var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
            int place = 0;
            double? last = null;
            var timed = rows.Where(r => r.Time.HasValue).OrderBy(r => RaceStandings.Hundredths(r.Time.Value)).ToArray();
            for (int i = 0; i < timed.Length; i++)
            {
                double hundredths = RaceStandings.Hundredths(timed[i].Time.Value);
                if (hundredths != last) place = i + 1;
                last = hundredths;
                ranks[timed[i].Seat] = place;
            }
            return rows.Select(r => new SeriesFinish(r.Seat, ranks.TryGetValue(r.Seat, out int rank) ? rank : (int?)null, r.Time)).ToArray();
        }

        /// <summary>Commits round <paramref name="round"/> once, in order: every seat exactly once; ranks follow finish times at displayed hundredths.</summary>
        public Series FinalizeRound(int round, TournamentRound circuit, IReadOnlyList<SeriesFinish> finishes)
        {
            if (round != Results.Count || round < 0 || round >= Rounds.Count ||
                Rounds[round].CircuitId != circuit.CircuitId || Rounds[round].TrackVersion != circuit.TrackVersion)
                throw new InvalidOperationException("This round cannot be scored.");
            if (finishes.Count != Seats.Count || finishes.Select(f => f.Seat).Distinct(StringComparer.Ordinal).Count() != finishes.Count ||
                finishes.Any(f => !Seats.Contains(f.Seat, StringComparer.Ordinal)))
                throw new InvalidOperationException("Every seat needs one result.");
            if (finishes.Any(f => f.Rank.HasValue && !(f.FinishTime is double t && IsFinite(t) && t > 0)))
                throw new InvalidOperationException("Invalid finish time.");
            var finished = finishes.Where(f => f.Rank.HasValue).OrderBy(f => RaceStandings.Hundredths(f.FinishTime.Value)).ToArray();
            int rank = 1;
            for (int i = 0; i < finished.Length; i++)
            {
                if (i > 0 && RaceStandings.Hundredths(finished[i].FinishTime.Value) != RaceStandings.Hundredths(finished[i - 1].FinishTime.Value))
                    rank = i + 1;
                if (finished[i].Rank != rank) throw new InvalidOperationException("Invalid finish order.");
            }
            var table = Table == PointsTable.Local ? Rules.Points.LocalTournament : Rules.Points.Position;
            var points = finishes.ToDictionary(f => f.Seat, f => Rules.Points.For(table, f.Rank), StringComparer.Ordinal);
            var stored = finishes.Select(f => new SeriesFinish(f.Seat, f.Rank, f.Rank.HasValue ? f.FinishTime : null)).ToArray();
            return new Series(Seats, Laps, Table, Rounds, Results.Append(new SeriesRound(round, stored, points)).ToArray());
        }

        /// <summary>
        /// Local: points only, equal points share a rank. Online: points, then rounds finished, then total time over finished
        /// rounds; equal on all three share a rank. Equal rows keep seat order.
        /// </summary>
        public SeriesRow[] Standings()
        {
            var rows = Seats.Select((seat, order) =>
            {
                int points = 0, finished = 0;
                double total = 0;
                foreach (var result in Results)
                {
                    points += result.Points.TryGetValue(seat, out int p) ? p : 0;
                    var mine = result.Finishes.First(f => f.Seat == seat);
                    if (!mine.Rank.HasValue) continue;
                    finished++;
                    total += mine.FinishTime.Value;
                }
                return (Seat: seat, Order: order, Points: points, Finished: finished, Time: RaceStandings.Hundredths(total));
            }).ToArray();
            bool local = Table == PointsTable.Local;
            var sorted = rows.OrderBy(r => -r.Points).ThenBy(r => local ? 0 : -r.Finished).ThenBy(r => local ? 0 : r.Time)
                .ThenBy(r => r.Order).ToArray();
            var ranked = new SeriesRow[sorted.Length];
            for (int i = 0; i < sorted.Length; i++)
            {
                var r = sorted[i];
                bool tied = i > 0 && sorted[i - 1].Points == r.Points &&
                    (local || (sorted[i - 1].Finished == r.Finished && sorted[i - 1].Time == r.Time));
                ranked[i] = new SeriesRow(r.Seat, r.Points, r.Finished, tied ? ranked[i - 1].Rank : i + 1);
            }
            return ranked;
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
