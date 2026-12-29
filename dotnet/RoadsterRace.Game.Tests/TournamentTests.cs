using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Vehicle;
using RoadsterRace.Game.Progression;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Game.Tests
{
    /// <summary>U3.3.2: tournaments, medals and challenges as on the web (fixtures/native), and a round that counts exactly once.</summary>
    public sealed class TournamentTests : IDisposable
    {
        private const string TourFile = "tournament.v1.json";
        private readonly string _path = Path.Combine(Path.GetTempPath(), "roadster-tour-" + Guid.NewGuid().ToString("N"));
        private readonly ITestOutputHelper _output;

        public TournamentTests(ITestOutputHelper output) => _output = output;

        public void Dispose()
        {
            if (Directory.Exists(_path)) Directory.Delete(_path, true);
            if (File.Exists(_path)) File.Delete(_path);
        }

        private static int? Version(string circuit) => NativeVectors.Circuits.FirstOrDefault(c => c.Definition.Id == circuit)?.Definition.Version;

        /// <summary>The list that the app asks before any circuit is read: the contracts, and the circuits that the app carries.</summary>
        [Fact]
        public void TheAppKnowsTheVersionOfEveryCircuit()
        {
            Assert.Equal(RacePreferences.Circuits.OrderBy(id => id, StringComparer.Ordinal), NativeVectors.Circuits.Select(c => c.Definition.Id).OrderBy(id => id, StringComparer.Ordinal));
            foreach (string id in RacePreferences.Circuits) Assert.Equal((id, Version(id)), (id, CircuitVersions.Of(id)));
            foreach (string pack in RaceSessionTests.Packs())
            {
                var track = RaceSessionTests.Pack(pack).Track;
                Assert.Equal((track.Id, track.Version), (track.Id, CircuitVersions.Of(track.Id)));
            }
            Assert.Null(CircuitVersions.Of("newport"));
        }

        private void Put(string name, string text)
        {
            Directory.CreateDirectory(_path);
            string file = Path.Combine(_path, name);
            if (text == null) File.Delete(file);
            else File.WriteAllText(file, text);
        }

        private string Stored(string name) => new SaveFolder(_path).Read(name);

        private TournamentDesk Desk(out MedalStore medals, out ChallengeStore challenges)
        {
            var folder = new SaveFolder(_path);
            medals = new MedalStore(folder);
            challenges = new ChallengeStore(folder);
            return new TournamentDesk(folder, Version, medals, challenges);
        }

        private TournamentDesk Desk() => Desk(out _, out _);

        /// <summary>The same JSON value; the order of members does not count.</summary>
        private static void SameJson(JsonElement expected, JsonElement actual, string label)
        {
            if (NativeVectors.Missing(expected) && NativeVectors.Missing(actual)) return;
            Assert.True(expected.ValueKind == actual.ValueKind, $"{label}: expected {expected}, got {actual}");
            if (expected.ValueKind == JsonValueKind.Object)
            {
                var names = expected.EnumerateObject().Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
                Assert.True(names.SequenceEqual(actual.EnumerateObject().Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal)), $"{label}: expected {expected}, got {actual}");
                foreach (string name in names) SameJson(expected.GetProperty(name), actual.GetProperty(name), label + "." + name);
            }
            else if (expected.ValueKind == JsonValueKind.Array)
            {
                Assert.True(expected.GetArrayLength() == actual.GetArrayLength(), $"{label}: expected {expected}, got {actual}");
                for (int i = 0; i < expected.GetArrayLength(); i++) SameJson(expected[i], actual[i], $"{label}[{i}]");
            }
            else if (expected.ValueKind == JsonValueKind.Number) NativeVectors.Same(expected, actual.GetDouble(), label);
            else Assert.True(expected.ToString() == actual.ToString(), $"{label}: expected {expected}, got {actual}");
        }

        private static void SameText(JsonElement expected, string actual, string label) => SameJson(expected, actual == null ? default : JsonDocument.Parse(actual).RootElement, label);

        private static Standing[] Standings(JsonElement finishes, string seat = "seat") => finishes.EnumerateArray().Select(f =>
        {
            bool placed = !NativeVectors.Missing(f.GetProperty("rank"));
            var id = f.GetProperty(seat);
            return new Standing(id.ValueKind == JsonValueKind.Number ? id.GetInt32() : int.Parse(id.GetString().Substring(1)), 0, placed, placed ? f.GetProperty("finishTime").GetDouble() : (double?)null, placed ? f.GetProperty("rank").GetInt32() : 0);
        }).ToArray();

        private static void SameStandings(JsonElement expected, SeriesRow[] actual, string label)
        {
            string wanted = string.Join(" ", expected.EnumerateArray().Select(r => (r.TryGetProperty("seat", out var seat) ? seat.GetString() : "p" + r.GetProperty("player")) + ":" + r.GetProperty("points") + "#" + r.GetProperty("rank")));
            Assert.True(wanted == string.Join(" ", actual.Select(r => $"{r.Seat}:{r.Points}#{r.Rank}")), label + ": " + wanted);
        }

        [Fact]
        public void EverySavedTournamentGivesTheAnswerOfTheWeb()
        {
            int loads = 0, tours = 0;
            foreach (var c in NativeVectors.Load("tournament-resume").Cases)
            {
                Dispose();
                if (c.Function == "loadTournament")
                {
                    loads++;
                    string text = c.Input.GetProperty("stored").GetString();
                    var parsed = Tournament.Parse(text, Version, out _);
                    SameText(c.Expected.GetProperty("parsed"), parsed?.ToJson(), c.Id + " parsed");
                    bool blocked = c.Input.TryGetProperty("storage", out _);
                    if (blocked) File.WriteAllText(_path, "x");
                    else if (text != null) Put(TourFile, text);
                    var desk = Desk();
                    SameText(c.Expected.GetProperty("loaded"), desk.Saved?.ToJson(), c.Id + " loaded");
                    Assert.True(c.Expected.GetProperty("incompatible").GetBoolean() == desk.Incompatible, c.Id);
                    // Text for text: also a migrated tournament is stored as the web stores it.
                    if (!blocked) Assert.Equal(c.Expected.GetProperty("storedAfter").GetString(), Stored(TourFile));
                    continue;
                }
                Assert.Equal("tournamentRounds", c.Function);
                tours++;
                var steps = c.Expected.GetProperty("steps");
                Put(TourFile, steps[0].GetProperty("stored").GetString());
                for (int i = 0; i < steps.GetArrayLength(); i++)
                {
                    // Every round after a cold start.
                    var desk = Desk();
                    if (i > 0)
                    {
                        Assert.True(desk.Resume());
                        var round = desk.Active.Series.Rounds[i - 1];
                        Assert.True(desk.Commit(NativeVectors.Circuit(round.CircuitId).Definition, Standings(c.Input.GetProperty("rounds")[i - 1])));
                        desk = Desk();
                    }
                    string label = $"{c.Id} step {i}";
                    var step = steps[i];
                    SameText(step.GetProperty("resumed"), desk.Saved.ToJson(), label);
                    SameJson(JsonDocument.Parse(step.GetProperty("stored").GetString()).RootElement, JsonDocument.Parse(Stored(TourFile)).RootElement, label + " stored");
                    SameStandings(step.GetProperty("standings"), desk.Saved.Series.Standings(), label);
                    bool done = NativeVectors.Missing(step.GetProperty("nextRound"));
                    Assert.Equal(done, desk.Saved.Complete);
                    Assert.True(desk.Resume());
                    if (!done)
                    {
                        Assert.Equal(step.GetProperty("nextRound").GetInt32(), desk.Round);
                        Assert.Equal(step.GetProperty("gridRotation").GetInt32(), desk.Active.NextRace(NativeVectors.Circuit("lax").Definition).GridRotation);
                    }
                    Assert.Equal(step.GetProperty("onExit").GetString() == "save", desk.AsksBeforeLeaving);
                    desk.Leave();
                    Assert.Equal(done, Stored(TourFile) == null);
                }
            }
            Assert.Equal((52, 2), (loads, tours));
        }

        private static Tournament Tour(int players = 2, params string[] circuits) =>
            Tournament.Start(GameMode.Multiplayer, Difficulty.Normal, 5, players, 1, circuits.Length > 0 ? circuits : new[] { "lax", "snowy-tahoe" }, Version, new RacePreferences());

        /// <summary>The rule cases of U0.3. The message of a refusal is the web's own; here it is only a refusal.</summary>
        [Fact]
        public void TheTwelveChampionshipCasesMatch()
        {
            using var file = JsonDocument.Parse(File.ReadAllText(NativeVectors.FilePath("fixtures", "reference", "races", "tournament.json")));
            int cases = 0, refused = 0;
            foreach (var c in file.RootElement.GetProperty("ruleCases").EnumerateArray())
            {
                cases++;
                string name = c.GetProperty("name").GetString();
                bool online = c.TryGetProperty("table", out var table) && table.GetString() == "online";
                var ids = new[] { "lax", "snowy-tahoe", "golden-gate" }.Take(c.GetProperty("rounds").GetInt32()).ToArray();
                int players = c.GetProperty("players").GetInt32();
                var tour = online ? null : Tour(players, ids);
                // Six seats are online play, which only the shared rules know.
                var series = Series.Create(ids.Select(id => new TournamentRound(id, Version(id).Value)).ToArray(), Enumerable.Range(0, players).Select(i => "p" + i).ToArray(), 1, online ? PointsTable.Online : PointsTable.Local);
                int at = 0;
                foreach (var step in c.GetProperty("steps").EnumerateArray())
                {
                    var outcome = c.GetProperty("outcomes")[at++];
                    int round = step.GetProperty("round").GetInt32();
                    string circuit = ids[step.GetProperty("circuit").GetInt32()];
                    var finishes = Standings(step.GetProperty("finishes"), "player");
                    if (outcome.TryGetProperty("error", out _))
                    {
                        refused++;
                        if (c.TryGetProperty("rulesVersionDelta", out var delta))
                            Assert.Null(Tournament.Parse(tour.ToJson().Replace("\"rulesVersion\":22", "\"rulesVersion\":" + (22 + delta.GetInt32())), Version, out _));
                        else Assert.Throws<InvalidOperationException>(() => tour.Commit(round, NativeVectors.Circuit(circuit).Definition, finishes));
                        continue;
                    }
                    if (online) series = series.FinalizeRound(round, series.Rounds[round], finishes.Select(f => new SeriesFinish("p" + f.Player, f.Rank, f.FinishTime)).ToArray());
                    else
                    {
                        tour = tour.Commit(round, NativeVectors.Circuit(circuit).Definition, finishes);
                        // As after a cold start: the points are counted again from the file.
                        tour = Tournament.Parse(tour.ToJson(), Version, out _);
                        series = tour.Series;
                    }
                    var points = outcome.GetProperty("results").GetProperty("points");
                    for (int seat = 0; seat < players; seat++)
                        Assert.True((points.ValueKind == JsonValueKind.Array ? points[seat] : points.GetProperty("p" + seat)).GetInt32() == series.Results[round].Points["p" + seat], name);
                    SameStandings(outcome.GetProperty("standings"), series.Standings(), name);
                }
            }
            Assert.Equal(12, cases);
            Assert.True(refused >= 5, refused + " refusals");
        }

        /// <summary>The stored four-round Solo tour, raced: set up by the tournament, every tick compared, saved after each round and read back.</summary>
        [Fact]
        public void TheStoredFourRoundTourIsRacedToItsStandings()
        {
            using var file = JsonDocument.Parse(File.ReadAllText(NativeVectors.FilePath("fixtures", "reference", "races", "tournament.json")));
            var stored = file.RootElement.GetProperty("tournament");
            var races = RaceSessionTests.Packs().Select(RaceSessionTests.Pack).SelectMany(s => s.Races.Where(r => r.Id.StartsWith("tournament-")).Select(r => (Script: s, Race: r))).ToDictionary(r => r.Race.Id);
            var rounds = stored.GetProperty("rounds").EnumerateArray().Select(r => races[r.GetProperty("race").GetString()]).ToArray();
            var desk = Desk();
            desk.Start(Tournament.Start(GameMode.SoloRace, Difficulty.Normal, rounds[0].Race.Seed, 1, 1, rounds.Select(r => r.Script.Track.Id).ToArray(), Version, new RacePreferences()));
            int ticks = 0;
            for (int i = 0; i < rounds.Length; i++)
            {
                desk = Desk();
                Assert.True(desk.Resume());
                Assert.Equal(i, desk.Round);
                var (script, race) = rounds[i];
                var line = RaceHost.Plan(script, race)[0];
                var setup = desk.Active.NextRace(script.Track, line);
                Assert.Equal((race.Seed, race.GridRotation, race.Laps, race.Difficulty, race.Cars - 1), (setup.Seed, setup.GridRotation, setup.Laps, (Difficulty?)setup.Difficulty, setup.Rivals));
                var routes = new List<CompiledRoute> { line };
                for (int rival = 0; rival < setup.Rivals; rival++) routes.Add(ComputerPlanner.Plan(script.Compiler, setup.Difficulty, rival, setup.Seed));
                var session = new RaceSession(new RacePlan(script.Track, script.Queries, routes, 1, setup.Laps, setup.GridRotation));
                foreach (var press in race.Presses) Assert.True(session.Press((int)press.Tick, press.Seat, press.Ability == "hop" ? Ability.Hop : Ability.Thrust));
                session.Stepped += s =>
                {
                    ticks++;
                    Assert.True(race.Hashes[s.Tick] == StateHash.Compute(s.Race.Snapshot()), $"{race.Id} differs at tick {s.Tick}");
                };
                Assert.False(desk.Commit(session), "a race that has not ended");
                while (session.Phase != RacePhase.Results) session.Advance(1 / 60.0);
                Assert.True(desk.Commit(session));
                Assert.False(desk.Commit(session), "the same race again");
                var after = stored.GetProperty("afterRound")[i];
                SameStandings(after.GetProperty("standings"), desk.Active.Series.Standings(), race.Id);
                Assert.Equal(after.GetProperty("results").GetProperty("points").EnumerateArray().Select(p => p.GetInt32()), Enumerable.Range(0, 4).Select(s => desk.Active.Series.Results[i].Points["p" + s]));
            }
            Assert.True(Desk().Saved.Complete);
            _output.WriteLine($"four rounds, {ticks} hashes");
        }

        private static Standing[] Result(params double[] times) => times.Select((t, i) => new Standing(i, 0, true, t, times.Count(x => x < t) + 1)).ToArray();

        /// <summary>
        /// The states of the folder at every step of SaveFolder.Write and Delete, for a text that replaces another and for a first
        /// one. "half" is a part of the new text.
        /// </summary>
        private static IEnumerable<(string Step, string File, string New, string Old)> Interruptions(string before, string after)
        {
            string half = after.Substring(0, after.Length / 2);
            yield return ("nothing yet", before, null, null);
            yield return (".new is empty", before, "", null);
            yield return (".new is half", before, half, null);
            yield return (".new is whole", before, after, null);
            if (before != null) yield return ("the file is .old", null, after, before);
            yield return ("the file is new", after, null, before);
            yield return ("done", after, null, null);
        }

        /// <summary>The gate: close the app at any step of storing any round. After the restart every round counts once and the standings are those of a tour without a stop.</summary>
        [Fact]
        public void ClosingTheAppAtAnyPointCountsEveryRoundOnce()
        {
            var cup = MedalCollection.FindCup("pacific");
            var results = new[] { Result(40, 41, 42), Result(52, 51, 50), Result(60, 61, 62) };
            Tournament New() => Tournament.Start(GameMode.Multiplayer, Difficulty.Normal, 5, 3, 2, cup.Rounds, Version, new RacePreferences(), cup.Id);
            var texts = new List<string> { null, New().ToJson() };
            var whole = New();
            foreach (var result in results) texts.Add((whole = whole.Commit(whole.Round, NativeVectors.Circuit(cup.Rounds[whole.Round]).Definition, result)).ToJson());
            int stops = 0;
            for (int i = 1; i < texts.Count; i++)
                foreach (var (step, file, next, old) in Interruptions(texts[i - 1], texts[i]))
                {
                    string label = $"save {i}, {step}";
                    Dispose();
                    Put(TourFile, file);
                    Put(TourFile + ".new", next);
                    Put(TourFile + ".old", old);
                    var desk = Desk(out var medals, out _);
                    stops++;
                    if (desk.Saved == null)
                    {
                        Assert.True(i == 1 && !desk.Incompatible, label);
                        desk.Start(New());
                    }
                    Assert.True(desk.Saved.Round == Math.Max(0, i - 1) || desk.Saved.Round == Math.Max(0, i - 2), label + ": round " + desk.Saved.Round);
                    int awards = medals.Collection.Cups.Count;
                    Assert.Equal(desk.Saved.Complete ? 1 : 0, awards);
                    desk.Resume();
                    while (!desk.Active.Complete)
                    {
                        desk.BeginRound();
                        var track = NativeVectors.Circuit(cup.Rounds[desk.Round]).Definition;
                        Assert.True(desk.Commit(track, results[desk.Round]));
                        Assert.False(desk.Commit(track, results[desk.Round]), label + ": twice");
                    }
                    Assert.Equal(whole.ToJson(), Stored(TourFile));
                    Assert.Equal(new[] { "pacific" }, Desk(out medals, out _).Saved.Complete ? medals.Collection.Cups : null);
                }

            // Discarding: an older text never comes back.
            foreach (var (file, old) in new[] { (texts[3], texts[2]), (texts[3], (string)null), (null, texts[2]), (null, null) })
            {
                Dispose();
                Put(TourFile, file);
                Put(TourFile + ".old", old);
                string left = Desk().Saved?.ToJson();
                Assert.Equal(file ?? old, left);
                stops++;
            }
            _output.WriteLine(stops + " places to stop");
        }

        [Fact]
        public void ADiscardedTournamentStaysAwayAndAFailedOneStaysWhole()
        {
            var tour = Tour();
            foreach (var (file, old) in new[] { (tour.ToJson(), tour.ToJson()), (null, tour.ToJson()), (tour.ToJson(), null), ("{", null) })
            {
                Put(TourFile, file);
                Put(TourFile + ".old", old);
                Put(TourFile + ".new", "x");
                var desk = Desk();
                desk.Discard();
                Assert.False(desk.SaveFailed || desk.Incompatible || desk.WouldReplace);
                Assert.Empty(Directory.GetFiles(_path));
                desk.Discard();
                Assert.False(desk.SaveFailed);
            }
            Put(TourFile, tour.ToJson());
            // ".old" goes first; when it cannot, the current text must stay.
            Directory.CreateDirectory(Path.Combine(_path, TourFile + ".old"));
            var blocked = Desk();
            blocked.Discard();
            Assert.True(blocked.SaveFailed);
            Assert.Equal(tour.ToJson(), Stored(TourFile));
        }

        [Fact]
        public void LeavingAsksOnlyWithRoundsLeft()
        {
            var desk = Desk();
            Assert.False(desk.Resume() || desk.AsksBeforeLeaving || desk.WouldReplace);
            desk.Start(Tour());
            Assert.True(desk.AsksBeforeLeaving && desk.WouldReplace);
            Assert.True(desk.Commit(NativeVectors.Circuit("lax").Definition, Result(30, 31)));
            // Round 1 is over but its results still show: nothing counts until the next round begins.
            Assert.False(desk.Commit(NativeVectors.Circuit("snowy-tahoe").Definition, Result(30, 31)));
            desk.Leave();
            Assert.Null(desk.Active);
            Assert.Equal(1, desk.Saved.Round);
            Assert.True(desk.Resume());
            Assert.Throws<InvalidOperationException>(() => desk.Commit(NativeVectors.Circuit("lax").Definition, Result(30, 31)));
            Assert.Equal(1, desk.Active.Round);
            Assert.True(desk.Commit(NativeVectors.Circuit("snowy-tahoe").Definition, Result(31, 30)));
            Assert.False(desk.AsksBeforeLeaving);
            Assert.All(desk.Active.Series.Standings(), row => Assert.Equal((16, 1), (row.Points, row.Rank)));
            desk.Replay();
            Assert.Equal((0, 0, true), (desk.Active.Round, desk.Round, desk.AsksBeforeLeaving));
            Assert.Equal(new[] { "lax", "snowy-tahoe" }, desk.Active.Series.Rounds.Select(r => r.CircuitId));
        }

        /// <summary>A tournament of other rules cannot go on; the names, paints and laps in their own file are not touched by that.</summary>
        [Fact]
        public void AnIncompatibleTournamentLeavesThePreferences()
        {
            var settings = new GameSettings(new SaveFolder(_path));
            settings.Race.Laps = 5;
            settings.Race.Drivers[0].Name = "Ana";
            settings.Race.Drivers[1].Paint = "crimson";
            settings.SaveRace();
            Put(TourFile, Tour().ToJson().Replace("\"rulesVersion\":22", "\"rulesVersion\":21"));
            var desk = Desk();
            Assert.True(desk.Incompatible && desk.Saved == null && !desk.Resume());
            var race = new GameSettings(new SaveFolder(_path)).Race;
            Assert.Equal((5, "Ana", "crimson"), (race.Laps, race.Drivers[0].Name, race.Drivers[1].Paint));
            Assert.NotNull(Stored(TourFile));
            desk.Start(Tournament.Start(GameMode.SoloRace, Difficulty.Hard, 9, 1, race.Laps, Tournament.Schedule(null, null), Version, race));
            Assert.False(Desk().Incompatible);

            var tour = Desk().Saved;
            Assert.Equal(NativeVectors.Circuits.Select(c => c.Definition.Id), tour.Series.Rounds.Select(r => r.CircuitId));
            Assert.Equal(new[] { "Ana", "Apex", "Vector", "Pulse" }, tour.Drivers.Select(d => d.Name));
            var other = new RacePreferences();
            tour.Restore(other);
            Assert.Equal((5, "Ana", "Player 2"), (other.Laps, other.Drivers[0].Name, other.Drivers[1].Name));
            Assert.Equal(MedalCollection.FindCup("fleet").Rounds, Tournament.Schedule("fleet", new[] { "lax" }));
            Assert.Equal(new[] { "lax", "lax" }, Tournament.Schedule(null, new[] { "lax", "lax" }));
            Assert.Throws<ArgumentException>(() => Tour(2, "lax"));
            Assert.Throws<ArgumentException>(() => Tour(1));
        }

        // -------------------------------------------------------------------------------------------------- medals and challenges

        private static ProgressEvidence Evidence(JsonElement e)
        {
            Assert.True(GameModes.TryParse(e.GetProperty("mode").GetString(), out var mode));
            var difficulty = NativeVectors.Get(e, "difficulty");
            return new ProgressEvidence
            {
                TrackId = e.GetProperty("trackId").GetString(), Human = e.GetProperty("human").GetBoolean(), Source = Source(e.GetProperty("source")), Mode = mode,
                Difficulty = NativeVectors.Missing(difficulty) ? (Difficulty?)null : DriverProfiles.Parse(difficulty.GetString()), Lap = LapOf(NativeVectors.Get(e, "lap")),
                Finished = Flag(e, "finished"), Rank = e.TryGetProperty("rank", out var rank) ? rank.GetInt32() : (int?)null,
                CupId = NativeVectors.Get(e, "cupId") is var cup && !NativeVectors.Missing(cup) ? cup.GetString() : null, CupComplete = Flag(e, "cupComplete"),
            };
        }

        private static bool Flag(JsonElement e, string name) => e.TryGetProperty(name, out var value) && value.GetBoolean();
        private static EvidenceSource Source(JsonElement e) => Enum.Parse<EvidenceSource>(e.GetString(), true);
        private static LapSummary? LapOf(JsonElement e) => NativeVectors.Missing(e) ? (LapSummary?)null : new LapSummary(e.GetProperty("lap").GetDouble(), NativeVectors.Number(e.GetProperty("duration")),
            new LapIncidents { BarrierContacts = e.GetProperty("barrierContacts").GetDouble(), CarContacts = e.GetProperty("carContacts").GetDouble(), Recoveries = e.GetProperty("recoveries").GetDouble() });

        private static MedalCollection Medals(JsonElement state) => MedalCollection.Parse(state.GetRawText());
        private static void SameList(JsonElement expected, IEnumerable<string> actual, string label) =>
            Assert.True(expected.EnumerateArray().Select(e => e.GetString()).SequenceEqual(actual), $"{label}: expected {expected}, got {string.Join(", ", actual)}");

        [Fact]
        public void EveryMedalCaseGivesTheAnswerOfTheWeb()
        {
            var (shared, cases) = NativeVectors.Load("progression");
            SameJson(shared.GetProperty("cups"), JsonSerializer.SerializeToElement(MedalCollection.CupList.Select(c => new { id = c.Id, name = c.Name, rounds = c.Rounds })), "cups");
            SameJson(shared.GetProperty("rewards"), JsonSerializer.SerializeToElement(MedalCollection.Rewards.Select(r => new { id = r.Id, kind = r.IsPaint ? "finish" : "badge", name = r.Name, medals = r.Medals })), "rewards");
            JsonElement Badges(MedalCollection m) => JsonSerializer.SerializeToElement(m.Badges().Select(b => new { id = b.Id, name = b.Name }));
            foreach (var c in cases)
            {
                Dispose();
                switch (c.Function)
                {
                    case "awardProgression":
                        var before = Medals(c.Input.GetProperty("state"));
                        var after = before.Award(Evidence(c.Input.GetProperty("evidence")));
                        SameText(c.Expected.GetProperty("state"), after.ToJson(), c.Id);
                        SameList(c.Expected.GetProperty("awards"), after.NewSince(before), c.Id);
                        break;
                    case "unlockedRewards":
                        var state = Medals(c.Input.GetProperty("state"));
                        Assert.Equal(c.Expected.GetProperty("medals").GetInt32(), state.Count);
                        SameList(c.Expected.GetProperty("rewards"), state.Unlocked.Select(r => r.Id), c.Id);
                        SameJson(c.Expected.GetProperty("badges"), Badges(state), c.Id);
                        SameList(c.Expected.GetProperty("paints"), MedalCollection.Rewards.Where(r => r.IsPaint && state.PaintUnlocked(r.Id)).Select(r => r.Id), c.Id);
                        break;
                    case "newAwards":
                        SameList(c.Expected, Medals(c.Input.GetProperty("after")).NewSince(Medals(c.Input.GetProperty("before"))), c.Id);
                        break;
                    case "badgeChoices":
                        SameJson(c.Expected, Badges(Medals(c.Input.GetProperty("state"))), c.Id);
                        break;
                    case "paintUnlocked":
                        Assert.True(c.Expected.GetBoolean() == Medals(c.Input.GetProperty("state")).PaintUnlocked(c.Input.GetProperty("id").GetString()), c.Id);
                        break;
                    case "mergeProgression":
                        SameText(c.Expected, Medals(c.Input.GetProperty("a")).Merge(Medals(c.Input.GetProperty("b"))).ToJson(), c.Id);
                        break;
                    case "evidenceSource":
                        Assert.True(GameModes.TryParse(c.Input.GetProperty("mode").GetString(), out var mode));
                        Assert.Equal(c.Expected.GetString(), MedalCollection.SourceOf(mode, Flag(c.Input, "practice"), Flag(c.Input, "watching")).ToString().ToLowerInvariant());
                        break;
                    case "ProgressionStore":
                        MedalStoreCase(c);
                        break;
                    default:
                        Assert.Fail("Unknown function " + c.Function);
                        break;
                }
            }
            Assert.Equal(59, cases.Count);
            var parsed = NativeVectors.Load("saves").Cases.Where(c => c.Function == "parseProgression").ToArray();
            foreach (var c in parsed) SameText(c.Expected, MedalCollection.Parse(c.Input.GetProperty("text").GetString()).ToJson(), c.Id);
            Assert.Equal(13, parsed.Length);
        }

        private void MedalStoreCase(NativeVectors.Case c)
        {
            const string file = "progression.v1.json";
            if (c.Input.GetProperty("storage").GetString() != "ok") File.WriteAllText(_path, "x");
            else if (c.Input.GetProperty("initial").GetString() is string text) Put(file, text);
            var store = new MedalStore(new SaveFolder(_path));
            void Check(JsonElement expected, string label)
            {
                Assert.True(expected.GetProperty("persistent").GetBoolean() == store.Persistent, label);
                SameText(expected.GetProperty("state"), store.Collection.ToJson(), label);
            }
            Check(c.Expected[0], c.Id);
            int at = 0;
            foreach (var evidence in c.Input.GetProperty("evidence").EnumerateArray())
            {
                if (c.Input.TryGetProperty("otherCopyWrites", out var other) && other.GetProperty("before").GetInt32() == at) Put(file, other.GetProperty("text").GetString());
                var expected = c.Expected[++at];
                SameList(expected.GetProperty("awards"), store.Record(Evidence(evidence)), c.Id + " " + at);
                Check(expected, c.Id + " " + at);
                Assert.Equal(expected.GetProperty("stored").GetString(), Stored(file));
            }
        }

        [Fact]
        public void EveryChallengeCaseGivesTheAnswerOfTheWeb()
        {
            var (shared, cases) = NativeVectors.Load("challenges");
            SameJson(shared.GetProperty("challenges"), JsonSerializer.SerializeToElement(Challenges.All.Select(c => new
            {
                id = c.Id, name = c.Name, venue = c.Venue, circuitId = c.CircuitId, mode = c.Mode.Id(), objective = c.Objective, format = c.Format, number = c.Number,
            })), "challenges");
            foreach (var c in cases)
            {
                Dispose();
                string Cup() => NativeVectors.Get(c.Input, "cupId") is var id && NativeVectors.Missing(id) ? null : id.GetString();
                (GameMode, Difficulty?) Options(JsonElement o)
                {
                    Assert.True(GameModes.TryParse(o.GetProperty("mode").GetString(), out var m));
                    return (m, DriverProfiles.Parse(o.GetProperty("difficulty").GetString()));
                }
                switch (c.Function)
                {
                    case "ChallengeLapTracker":
                        var config = c.Input.GetProperty("config");
                        Assert.True(GameModes.TryParse(config.GetProperty("mode").GetString(), out var mode));
                        var lap = new ChallengeLap(c.Input.GetProperty("challenge").GetString(), config.GetProperty("trackId").GetString(), mode, config.GetProperty("laps").GetInt32(),
                            config.GetProperty("human").GetBoolean(), Source(config.GetProperty("source")),
                            NativeVectors.Missing(NativeVectors.Get(c.Input, "crossings")) ? Array.Empty<string>() : c.Input.GetProperty("crossings").EnumerateArray().Select(e => e.GetString()));
                        Assert.True(c.Expected.GetProperty("eligible").GetBoolean() == lap.Eligible, c.Id);
                        int at = 0;
                        foreach (var e in c.Input.GetProperty("events").EnumerateArray())
                        {
                            string Text(string name) => e.TryGetProperty(name, out var value) ? value.GetString() : null;
                            bool success = lap.Observe(new VehicleEvent(Text("type"), e.GetProperty("time").GetDouble(), null, null, Text("crossingId"), Text("flightOrigin"), null, LapOf(NativeVectors.Get(e, "lapSummary"))));
                            var expected = c.Expected.GetProperty("observed")[at++];
                            Assert.True((expected.GetProperty("success").GetBoolean(), expected.GetProperty("vessels").GetInt32(), expected.GetProperty("completed").GetBoolean()) == (success, lap.Vessels, lap.Completed), c.Id + " event " + at);
                        }
                        break;
                    case "frontierChallengeConfig":
                        var (kind, level) = Options(c.Input);
                        Assert.True(c.Expected.GetBoolean() == Challenges.IsFrontier(kind, level, c.Input.GetProperty("laps").GetInt32(), Cup(),
                            c.Input.GetProperty("rounds").EnumerateArray().Select(r => new TournamentRound(r.GetProperty("circuitId").GetString(), 1)).ToArray()), c.Id);
                        break;
                    case "frontierChallengeComplete":
                        var stored = c.Input.GetProperty("state");
                        var series = Series.Create(stored.GetProperty("rounds").EnumerateArray().Select(r => new TournamentRound(r.GetProperty("circuitId").GetString(), r.GetProperty("trackVersion").GetInt32())).ToArray(),
                            stored.GetProperty("seats").EnumerateArray().Select(s => s.GetString()).ToArray(), stored.GetProperty("laps").GetInt32(), PointsTable.Local);
                        foreach (var r in stored.GetProperty("results").EnumerateArray())
                            series = series.FinalizeRound(series.Results.Count, series.Rounds[series.Results.Count], Standings(r.GetProperty("finishes")).Select(s => new SeriesFinish("p" + s.Player, s.Finished ? s.Rank : (int?)null, s.FinishTime)).ToArray());
                        var (played, difficulty) = Options(c.Input.GetProperty("options"));
                        Assert.True(c.Expected.GetBoolean() == Challenges.FrontierWon(series, played, difficulty, Cup()), c.Id);
                        break;
                    case "validChallengeEvidence":
                        Assert.True(c.Expected.GetBoolean() == Challenges.IsEvidence(c.Input.GetProperty("id").GetString(), Flag(c.Input, "human"), Source(c.Input.GetProperty("source")), Flag(c.Input, "completed")), c.Id);
                        break;
                    case "ChallengeStore":
                        ChallengeStoreCase(c);
                        break;
                    default:
                        Assert.Fail("Unknown function " + c.Function);
                        break;
                }
            }
            Assert.Equal(46, cases.Count);
            var parsed = NativeVectors.Load("saves").Cases.Where(c => c.Function == "parseChallenges").ToArray();
            foreach (var c in parsed) SameText(c.Expected, ChallengeStore.ToJson(ChallengeStore.Parse(c.Input.GetProperty("text").GetString())), c.Id);
            Assert.Equal(7, parsed.Length);
        }

        private void ChallengeStoreCase(NativeVectors.Case c)
        {
            const string file = "challenges.v1.json";
            if (c.Input.GetProperty("storage").GetString() != "ok") File.WriteAllText(_path, "x");
            else if (c.Input.GetProperty("initial").GetString() is string text) Put(file, text);
            var store = new ChallengeStore(new SaveFolder(_path));
            int at = 0;
            foreach (var expected in c.Expected.EnumerateArray())
            {
                if (at > 0)
                {
                    var e = c.Input.GetProperty("evidence")[at - 1];
                    Assert.True(expected.GetProperty("fresh").GetBoolean() == store.Record(e.GetProperty("id").GetString(), Flag(e, "human"), Source(e.GetProperty("source")), Flag(e, "completed")), c.Id + " " + at);
                    Assert.Equal(expected.GetProperty("stored").GetString(), Stored(file));
                }
                Assert.True(expected.GetProperty("persistent").GetBoolean() == store.Persistent, c.Id + " " + at);
                SameText(expected.GetProperty("state"), ChallengeStore.ToJson(store.Completed), c.Id + " " + at);
                at++;
            }
        }

        /// <summary>The Frontier challenge through the desk: won once, also when the app closes between the file and the reward.</summary>
        [Fact]
        public void TheFrontierChallengeIsWonOnceAndNeverWithoutTheTitle()
        {
            var cup = MedalCollection.FindCup("frontier");
            foreach (bool win in new[] { true, false })
            {
                Dispose();
                var desk = Desk(out var medals, out var challenges);
                desk.Start(Tournament.Start(GameMode.SoloRace, Difficulty.Hard, 73149, 1, 1, cup.Rounds, Version, new RacePreferences(), cup.Id, true));
                foreach (string id in cup.Rounds)
                {
                    Assert.Empty(challenges.Completed);
                    Assert.Empty(medals.Collection.Cups);
                    desk.BeginRound();
                    Assert.True(desk.Commit(NativeVectors.Circuit(id).Definition, win ? Result(30, 31, 32, 33) : Result(33, 30, 31, 32)));
                }
                Assert.Equal(win ? new[] { Challenges.FrontierChampion } : new string[0], challenges.Completed);
                Assert.Equal(new[] { "frontier" }, medals.Collection.Cups);
                File.Delete(Path.Combine(_path, "challenges.v1.json"));
                File.Delete(Path.Combine(_path, "progression.v1.json"));
                desk = Desk(out medals, out challenges);
                Assert.Equal(win ? 1 : 0, challenges.Completed.Count);
                Assert.Equal(new[] { "frontier" }, medals.Collection.Cups);
                Assert.True(desk.Resume());
                Assert.Equal(2, desk.Round);
            }
        }
    }
}
