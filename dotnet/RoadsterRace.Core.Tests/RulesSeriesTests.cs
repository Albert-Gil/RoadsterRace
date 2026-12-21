using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Rules;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2c.2: points, round ranks and series standings against fixtures/net/rules-u2/series.json.gz (series.ts and
    // the room's own score, tools/duel-audit/net-rules.ts) and, independently, against the stored U0.3 results in
    // fixtures/reference/races/tournament.json.
    public sealed class RulesSeriesTests
    {
        private readonly ITestOutputHelper output;
        public RulesSeriesTests(ITestOutputHelper output) => this.output = output;

        private static int? OptionalInt(JsonElement e) => e.ValueKind == JsonValueKind.Null ? (int?)null : e.GetInt32();
        private static double? OptionalTime(JsonElement e) => e.ValueKind == JsonValueKind.Null ? (double?)null : e.GetDouble();
        private static string[] Seats(int count) => Enumerable.Range(0, count).Select(i => "p" + i).ToArray();
        private static TournamentRound Round(int i, int version = 1) => new TournamentRound("c" + i, version);
        private static PointsTable Table(string name) => name == "online" ? PointsTable.Online : PointsTable.Local;
        private static Series Create(int schedule, IReadOnlyList<string> seats, int laps, PointsTable table) =>
            Series.Create(Enumerable.Range(0, schedule).Select(i => Round(i)).ToArray(), seats, laps, table);

        private static string Row(string seat, int points, int rank) => $"{seat} {points} #{rank}";

        private static string[] Expected(JsonElement standings) => standings.EnumerateArray().Select(e =>
            Row(e.GetProperty("seat").GetString(), e.GetProperty("points").GetInt32(), e.GetProperty("rank").GetInt32()) +
            " " + e.GetProperty("finished").GetInt32()).ToArray();

        private static string[] Actual(Series series) =>
            series.Standings().Select(r => Row(r.Seat, r.Points, r.Rank) + " " + r.Finished).ToArray();

        /// <summary>One round as the room scores it: ranks from finish times by seat, then committed in schedule order.</summary>
        private static Series Play(Series series, JsonElement times)
        {
            var finishes = Series.RankFinishes(times.EnumerateArray()
                .Select((t, i) => (series.Seats[i], OptionalTime(t))).ToArray());
            int round = series.Results.Count;
            return series.FinalizeRound(round, series.Rounds[round], finishes);
        }

        [Fact]
        public void MatchesPointsRoundRanksAndChampionshipStandings()
        {
            using var vectors = ComputerTests.Gz("rules-u2", "series.json.gz");
            var root = vectors.RootElement;
            var points = root.GetProperty("points");
            int?[] ranks = points.GetProperty("ranks").EnumerateArray().Select(OptionalInt).ToArray();
            Assert.Equal(points.GetProperty("local").EnumerateArray().Select(p => p.GetInt32()),
                ranks.Select(r => Points.For(Points.LocalTournament, r)));
            Assert.Equal(points.GetProperty("online").EnumerateArray().Select(p => p.GetInt32()),
                ranks.Select(r => Points.For(Points.Position, r)));

            int championships = 0, rounds = 0, races = 0, dnfs = 0, tiedChampions = 0;
            foreach (var vector in root.GetProperty("series").EnumerateArray())
            {
                string name = vector.GetProperty("name").GetString();
                var seats = vector.GetProperty("seats").EnumerateArray().Select(s => s.GetString()).ToArray();
                var plays = vector.GetProperty("rounds").EnumerateArray().ToList();
                var series = Create(plays.Count, seats, 1, Table(vector.GetProperty("table").GetString()));
                foreach (var play in plays)
                {
                    series = Play(series, play.GetProperty("times"));
                    var result = series.Results[series.Results.Count - 1];
                    var expected = play.GetProperty("finishes").EnumerateArray()
                        .Select(f => (OptionalInt(f.GetProperty("rank")), OptionalTime(f.GetProperty("finishTime")))).ToArray();
                    Assert.True(expected.SequenceEqual(result.Finishes.Select(f => (f.Rank, f.FinishTime))), $"{name}: finishes");
                    Assert.Equal(play.GetProperty("points").EnumerateArray().Select(p => p.GetInt32()), seats.Select(s => result.Points[s]));
                    Assert.True(Expected(play.GetProperty("standings")).SequenceEqual(Actual(series)),
                        $"{name} round {result.Round}: {string.Join(", ", Actual(series))}");
                    rounds++;
                    dnfs += result.Finishes.Count(f => !f.Rank.HasValue);
                }
                if (series.Standings().Count(r => r.Rank == 1) > 1) tiedChampions++;
                if (vector.TryGetProperty("race", out _)) races++;
                championships++;
            }
            Assert.Equal(140, races);
            Assert.True(dnfs > 0 && tiedChampions > 0);
            output.WriteLine($"{championships} series ({races} from the 70 multi-car and Solo races, both tables), {rounds} rounds, " +
                $"{dnfs} unfinished results, {tiedChampions} shared titles");
        }

        [Fact]
        public void RefusesWhatTheSeriesCoreRefusesWithItsMessage()
        {
            using var vectors = ComputerTests.Gz("rules-u2", "series.json.gz");
            int count = 0;
            foreach (var c in vectors.RootElement.GetProperty("rejections").EnumerateArray())
            {
                string name = c.GetProperty("name").GetString(), message = c.GetProperty("error").GetString();
                var seats = c.GetProperty("seats").EnumerateArray().Select(s => s.GetString()).ToArray();
                Series Build()
                {
                    var series = Create(c.GetProperty("schedule").GetInt32(), seats, c.GetProperty("laps").GetInt32(),
                        Table(c.GetProperty("table").GetString()));
                    foreach (var times in c.GetProperty("played").EnumerateArray()) series = Play(series, times);
                    return series;
                }
                Action run = () => Build();
                if (c.TryGetProperty("attempt", out var attempt))
                {
                    var series = Build();
                    var finishes = attempt.GetProperty("finishes").EnumerateArray().Select(f => new SeriesFinish(
                        f.GetProperty("seat").GetString(), OptionalInt(f.GetProperty("rank")), OptionalTime(f.GetProperty("finishTime")))).ToArray();
                    int before = series.Results.Count;
                    run = () => series.FinalizeRound(attempt.GetProperty("round").GetInt32(),
                        Round(attempt.GetProperty("circuit").GetInt32(), attempt.GetProperty("version").GetInt32()), finishes);
                    Assert.Equal(c.GetProperty("played").GetArrayLength(), before);
                }
                var error = Record.Exception(run);
                Assert.True(error != null, $"{name}: accepted");
                Assert.Equal(message, error.Message);
                count++;
            }
            output.WriteLine($"{count} rejections");
        }

        [Fact]
        public void MatchesTheStoredTournamentResults()
        {
            using var stored = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "tournament-reference.json")));
            using var vectors = ComputerTests.Gz("rules-u2", "series.json.gz");
            var root = stored.RootElement;

            // The four recorded Solo rounds: points and standings after each, as stored from the live series core.
            var tournament = root.GetProperty("tournament");
            var schedule = tournament.GetProperty("rounds").EnumerateArray()
                .Select(r => new TournamentRound(r.GetProperty("circuitId").GetString(), r.GetProperty("trackVersion").GetInt32())).ToArray();
            var series = Series.Create(schedule, Seats(4), 1, PointsTable.Local);
            var after = tournament.GetProperty("series").GetProperty("afterRound").EnumerateArray().ToList();
            var results = tournament.GetProperty("afterRound").EnumerateArray().ToList();
            for (int round = 0; round < schedule.Length; round++)
            {
                var finishes = results[round].GetProperty("results").GetProperty("finishes").EnumerateArray().Select(f => new SeriesFinish(
                    "p" + f.GetProperty("player").GetInt32(), OptionalInt(f.GetProperty("rank")), OptionalTime(f.GetProperty("finishTime")))).ToArray();
                series = series.FinalizeRound(round, schedule[round], finishes);
                foreach (var seat in series.Seats)
                    Assert.Equal(after[round].GetProperty("points").GetProperty(seat).GetInt32(), series.Results[round].Points[seat]);
                Assert.Equal(Expected(after[round].GetProperty("standings")), Actual(series));
            }
            Assert.Equal(4, after.Count);

            // The rule cases: as the series core scores them today (vectors), and every round the stored v1 or series
            // outcome accepted gives the same points, places and championship ranks.
            var today = vectors.RootElement.GetProperty("reference").EnumerateArray()
                .ToDictionary(c => c.GetProperty("name").GetString(), c => c.GetProperty("outcomes").EnumerateArray().ToList());
            int cases = 0, storedRounds = 0;
            foreach (var c in root.GetProperty("ruleCases").EnumerateArray())
            {
                string name = c.GetProperty("name").GetString();
                if (!today.TryGetValue(name, out var expected)) continue;
                int players = c.GetProperty("players").GetInt32();
                var state = Create(c.GetProperty("rounds").GetInt32(), Seats(players), 1,
                    c.TryGetProperty("table", out var table) ? Table(table.GetString()) : PointsTable.Local);
                var steps = c.GetProperty("steps").EnumerateArray().ToList();
                var outcomes = c.GetProperty("outcomes").EnumerateArray().ToList();
                for (int i = 0; i < steps.Count; i++)
                {
                    var finishes = steps[i].GetProperty("finishes").EnumerateArray().Select(f => new SeriesFinish(
                        "p" + f.GetProperty("player").GetInt32(), OptionalInt(f.GetProperty("rank")), OptionalTime(f.GetProperty("finishTime")))).ToArray();
                    string error = null;
                    try
                    {
                        state = state.FinalizeRound(steps[i].GetProperty("round").GetInt32(), Round(steps[i].GetProperty("circuit").GetInt32()), finishes);
                    }
                    catch (InvalidOperationException e) { error = e.Message; }
                    if (expected[i].TryGetProperty("error", out var message)) { Assert.Equal(message.GetString(), error); continue; }
                    Assert.Null(error);
                    var latest = state.Results[state.Results.Count - 1];
                    Assert.Equal(expected[i].GetProperty("points").EnumerateArray().Select(p => p.GetInt32()), state.Seats.Select(s => latest.Points[s]));
                    Assert.Equal(Expected(expected[i].GetProperty("standings")), Actual(state));
                    if (!outcomes[i].TryGetProperty("results", out var result)) continue;
                    var storedPoints = result.GetProperty("points");
                    Assert.Equal(storedPoints.ValueKind == JsonValueKind.Array ? storedPoints.EnumerateArray().Select(p => p.GetInt32())
                        : state.Seats.Select(s => storedPoints.GetProperty(s).GetInt32()), state.Seats.Select(s => latest.Points[s]));
                    Assert.Equal(outcomes[i].GetProperty("standings").EnumerateArray().Select(e => Row(
                            e.TryGetProperty("seat", out var seat) ? seat.GetString() : "p" + e.GetProperty("player").GetInt32(),
                            e.GetProperty("points").GetInt32(), e.GetProperty("rank").GetInt32())),
                        state.Standings().Select(r => Row(r.Seat, r.Points, r.Rank)));
                    storedRounds++;
                }
                cases++;
            }
            Assert.Equal(today.Count, cases);
            output.WriteLine($"4 stored tournament rounds; {cases} rule cases, {storedRounds} stored committed rounds");
        }
    }
}
