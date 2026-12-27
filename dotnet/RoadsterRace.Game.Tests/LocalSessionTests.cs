using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Game.Flow;
using RoadsterRace.Game.Progression;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.Session;
using RoadsterRace.Game.Tournaments;
using RoadsterRace.Game.Tutorial;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Game.Tests
{
    /// <summary>U3.3.3: several people on one device, and the tutorial (fixtures/native/tutorial.json.gz).</summary>
    public sealed class LocalSessionTests
    {
        private const double Frame = 1 / 60.0;
        private readonly ITestOutputHelper _output;

        public LocalSessionTests(ITestOutputHelper output) => _output = output;

        private static Ability? AbilityOf(JsonElement e) => NativeVectors.Missing(e) ? (Ability?)null : Enum.Parse<Ability>(e.GetString(), true);
        private static double? Optional(JsonElement e) => NativeVectors.Missing(e) ? (double?)null : e.GetDouble();
        private static TutorialProgress ProgressOf(JsonElement e) =>
            new TutorialProgress { ThrustAt = Optional(e.GetProperty("thrustAt")), HopAt = Optional(e.GetProperty("hopAt")), Awaiting = AbilityOf(e.GetProperty("awaiting")) };

        private static readonly Dictionary<string, CompiledRoute> Lines = new Dictionary<string, CompiledRoute>();

        private static CompiledRoute PracticeLine(string name)
        {
            lock (Lines)
                if (!Lines.TryGetValue(name, out var line))
                {
                    var compiler = new RouteCompiler(NativeVectors.Circuit(TutorialRun.Circuit).Definition);
                    Lines[name] = line = compiler.Compile(compiler.PracticeSamples(double.Parse(name.Substring("practice-".Length)), false)).Route;
                }
            return Lines[name];
        }

        private static RacePlan TutorialPlan(string line)
        {
            var track = NativeVectors.Circuit(TutorialRun.Circuit).Definition;
            var setup = TutorialRun.Race(track, PracticeLine(line));
            Assert.Equal((0, 1, 0), (setup.Rivals, setup.Laps, setup.GridRotation));
            return new RacePlan(track, new TrackQueries(track), setup.Lines, 1, setup.Laps, setup.GridRotation);
        }

        [Fact]
        public void EveryTutorialCaseGivesTheAnswerOfTheWeb()
        {
            var (shared, cases) = NativeVectors.Load("tutorial");
            var timing = shared.GetProperty("timing");
            foreach (var (name, value) in new[]
            {
                ("thrustAfter", TutorialRun.ThrustAfter), ("hopGap", TutorialRun.HopGap), ("relaxAfter", TutorialRun.RelaxAfter), ("minSpeed", TutorialRun.MinSpeed), ("minPaceShare", TutorialRun.MinPaceShare),
                ("minLookAhead", TutorialRun.MinLookAhead), ("lookAheadSeconds", TutorialRun.LookAheadSeconds), ("turnShare", TutorialRun.TurnShare), ("relaxedTurnShare", TutorialRun.RelaxedTurnShare),
            }) NativeVectors.Same(timing.GetProperty(name), value, name);
            Assert.Equal((TutorialRun.Circuit, TutorialRun.Laps), (shared.GetProperty("circuit").GetString(), shared.GetProperty("laps").GetInt32()));
            foreach (var line in shared.GetProperty("routes").EnumerateObject())
            {
                var points = line.Value.GetProperty("points");
                var route = PracticeLine(line.Name);
                Assert.Equal(points.GetArrayLength(), route.Points.Count);
                for (int i = 0; i < route.Points.Count; i++)
                {
                    var p = route.Points[i];
                    double[] row = { p.Point.X, p.Point.Z, p.Distance, p.DesiredSpeed, p.Curvature };
                    for (int k = 0; k < row.Length; k++) NativeVectors.Same(points[i][k], row[k], $"{line.Name} point {i}");
                }
            }
            var counts = new Dictionary<string, int>();
            foreach (var c in cases)
            {
                counts[c.Function] = counts.GetValueOrDefault(c.Function) + 1;
                switch (c.Function)
                {
                    case "duePrompt":
                        var s = c.Input.GetProperty("state");
                        var state = new RaceState
                        {
                            Tick = s.GetProperty("tick").GetDouble(), Time = s.GetProperty("time").GetDouble(), Distance = s.GetProperty("distance").GetDouble(), Speed = s.GetProperty("speed").GetDouble(),
                            Movement = s.GetProperty("movement").GetString(), RecoveringUntil = s.GetProperty("recoveringUntil").GetDouble(), RecoveryWaiting = s.GetProperty("recoveryWaiting").GetBoolean(),
                            Finished = s.GetProperty("finished").GetBoolean(), ThrustReadyAt = s.GetProperty("thrustReadyAt").GetDouble(), HopReadyAt = s.GetProperty("hopReadyAt").GetDouble(),
                        };
                        Assert.True(AbilityOf(c.Expected) == TutorialRun.Due(ProgressOf(c.Input.GetProperty("progress")), state, PracticeLine(c.Input.GetProperty("route").GetString())), c.Id);
                        break;
                    case "straightAhead":
                        double share = c.Input.TryGetProperty("share", out var given) ? given.GetDouble() : TutorialRun.TurnShare;
                        Assert.True(c.Expected.GetBoolean() == TutorialRun.StraightAhead(PracticeLine(c.Input.GetProperty("route").GetString()), c.Input.GetProperty("distance").GetDouble(), c.Input.GetProperty("speed").GetDouble(), share), c.Id);
                        break;
                    case "answerPrompt":
                        var progress = ProgressOf(c.Input.GetProperty("progress"));
                        Assert.True(c.Expected.GetProperty("answered").GetBoolean() == progress.Answer(AbilityOf(c.Input.GetProperty("ability")).Value, c.Input.GetProperty("time").GetDouble()), c.Id);
                        Assert.Equal(ProgressOf(c.Expected.GetProperty("progress")), progress);
                        break;
                    case "tutorialLap":
                        // At 60 frames a second, and with six ticks in a frame: the race must freeze between two of them.
                        TutorialLap(c, Frame);
                        TutorialLap(c, 6 * Frame);
                        break;
                    default:
                        Assert.Fail("Unknown function " + c.Function);
                        break;
                }
            }
            Assert.Equal((4, 21, 6, 4), (counts["tutorialLap"], counts["duePrompt"], counts["straightAhead"], counts["answerPrompt"]));
        }

        /// <summary>The whole lap through the race that the app plays: every tick, each prompt on its tick, and the times.</summary>
        private static void TutorialLap(NativeVectors.Case c, double frame)
        {
            var session = new RaceSession(TutorialPlan(c.Input.GetProperty("route").GetString()));
            var run = new TutorialRun(session);
            var ticks = c.Input.GetProperty("ticks");
            var prompts = c.Expected.GetProperty("prompts");
            int at = 0, prompted = 0;
            session.Stepped += _ =>
            {
                var s = session.Race.Cars[0].State;
                var row = ticks[at++];
                double[] numbers = { s.Tick, s.Time, s.Distance, s.Speed };
                for (int i = 0; i < numbers.Length; i++) NativeVectors.Same(row[i], numbers[i], $"{c.Id} tick {s.Tick} column {i}");
                Assert.Equal((row[4].GetString(), row[6].GetBoolean(), row[7].GetBoolean()), (s.Movement, s.RecoveryWaiting, s.Finished));
                NativeVectors.Same(row[5], s.RecoveringUntil, c.Id);
                NativeVectors.Same(row[8], s.ThrustReadyAt, c.Id);
                NativeVectors.Same(row[9], s.HopReadyAt, c.Id);
            };
            while (session.Phase != RacePhase.Results)
            {
                session.Advance(frame);
                if (!run.Awaiting.HasValue) continue;
                var prompt = prompts[prompted++];
                Assert.True(session.Held && session.Phase == RacePhase.Racing);
                Assert.Equal((prompt.GetProperty("tick").GetInt32(), AbilityOf(prompt.GetProperty("ability"))), (session.Tick, run.Awaiting));
                string hash = session.Race.Hash();
                for (int i = 0; i < 50; i++) Assert.Equal(0, session.Advance(.05));
                Assert.Equal(prompt.GetProperty("otherAbility").GetBoolean(), run.Press(run.Awaiting == Ability.Hop ? Ability.Thrust : Ability.Hop));
                Assert.False(session.Press(0, run.Awaiting.Value), "only the tutorial releases the race");
                Assert.Equal(hash, session.Race.Hash());
                int tick = session.Tick;
                Assert.True(run.Press(run.Awaiting.Value));
                Assert.Equal((tick + 1, false), (session.Tick, session.Held));
                Assert.Equal(ProgressOf(prompt.GetProperty("progress")), run.Progress);
            }
            Assert.Equal((2, ticks.GetArrayLength()), (prompted, at));
            var end = session.Race.Cars[0].State;
            NativeVectors.Same(c.Expected.GetProperty("finishTime"), end.FinishTime, c.Id);
            Assert.Equal(c.Expected.GetProperty("lapTimes").EnumerateArray().Select(t => t.GetDouble()), end.LapTimes);
        }

        /// <summary>A pause on top of a prompt: after its countdown the race is still frozen, on the same tick, with the same prompt.</summary>
        [Fact]
        public void APauseReturnsToTheUnansweredPrompt()
        {
            var session = new RaceSession(TutorialPlan("practice-7"));
            var run = new TutorialRun(session);
            Assert.False(session.Hold() || session.Release(0, Ability.Thrust), "not while counting down");
            while (!run.Awaiting.HasValue) session.Advance(3.5 * Frame);
            int tick = session.Tick;
            string hash = session.Race.Hash();
            var pose = session.Pose(0);
            Assert.False(session.Hold());
            Assert.True(session.Pause());
            Assert.False(run.Press(Ability.Thrust), "not while paused");
            Assert.Equal(Ability.Thrust, run.Awaiting);
            Assert.True(session.Resume());
            Assert.False(run.Press(Ability.Thrust), "not while counting down");
            for (int i = 0; i < RaceSession.CountdownTicks + 100; i++) session.Advance(5 * Frame);
            Assert.Equal((RacePhase.Racing, true, tick, (Ability?)Ability.Thrust), (session.Phase, session.Held, session.Tick, run.Awaiting));
            Assert.Equal((hash, pose), (session.Race.Hash(), session.Pose(0)));
            Assert.True(run.Press(Ability.Thrust));
            Assert.Equal((tick + 1, 1.0), (session.Tick, session.Race.Cars[0].State.ThrustCount));
            // The frame of the press draws the car where it stood, and the next frames move it on.
            Assert.Equal(pose.X, session.Pose(0).X);
            Assert.Equal(1, session.Advance(Frame));
            Assert.True(run.Press(Ability.Hop), "a free press between the prompts");
        }

        [Fact]
        public void TheTutorialStoresNothingAndAllocatesNothingWhileRacing()
        {
            string path = Path.Combine(Path.GetTempPath(), "roadster-tutorial-" + Guid.NewGuid().ToString("N"));
            var folder = new SaveFolder(path);
            try
            {
                var settings = new GameSettings(folder);
                settings.Race.CircuitId = "lax";
                settings.Race.Laps = 5;
                settings.SaveRace();
                var medals = new MedalStore(folder);
                var challenges = new ChallengeStore(folder);
                string Files() => string.Join("\n", Directory.GetFiles(path).OrderBy(f => f, StringComparer.Ordinal).Select(f => Path.GetFileName(f) + " " + File.ReadAllText(f)));
                string before = Files();
                long bytes = 0;
                for (int pass = 0; pass < 3; pass++)
                {
                    var session = new RaceSession(TutorialPlan("practice-7"));
                    var run = new TutorialRun(session);
                    while (session.Phase == RacePhase.Countdown) session.Advance(Frame);
                    bytes = 0;
                    while (session.Phase == RacePhase.Racing)
                    {
                        long start = GC.GetAllocatedBytesForCurrentThread();
                        session.Advance(Frame);
                        if (run.Awaiting.HasValue) run.Press(run.Awaiting.Value);
                        bytes += GC.GetAllocatedBytesForCurrentThread() - start;
                    }
                    Assert.Empty(medals.Record(new ProgressEvidence
                    {
                        TrackId = TutorialRun.Circuit, Human = true, Finished = true, Rank = 1, Mode = GameMode.Tutorial, Source = MedalCollection.SourceOf(GameMode.Tutorial, false, false),
                    }));
                    Assert.False(challenges.Record(Challenges.AlpinePrecision, true, MedalCollection.SourceOf(GameMode.Tutorial, false, false), true));
                }
                Assert.Equal(0, bytes);
                Assert.Equal(before, Files());
                Assert.Equal(("lax", 5), (new GameSettings(folder).Race.CircuitId, new GameSettings(folder).Race.Laps));
                Assert.Throws<ArgumentException>(() => Tournament.Start(GameMode.Tutorial, Difficulty.Normal, 1, 1, 1, RacePreferences.Circuits, _ => 1, new RacePreferences()));
            }
            finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
        }

        /// <summary>The gate: the stored races of two, three and four people, from their turns to the results, every tick compared.</summary>
        [Fact]
        public void TwoToFourPeopleShareOneRace()
        {
            var races = new Dictionary<int, int>();
            int ticks = 0, presses = 0;
            foreach (string pack in RaceSessionTests.Packs())
            {
                var script = RaceSessionTests.Pack(pack);
                foreach (var race in script.Races.Where(r => r.Lines.Count >= 2 && r.Lines.Count <= Seats.Most))
                {
                    int people = race.Lines.Count;
                    Assert.Equal(people, race.Cars);
                    var flow = new PhaseMachine();
                    Assert.True(flow.Go(GamePhase.Setup) && flow.Go(GamePhase.Drawing));
                    var turns = new DrawingTurns(GameMode.Multiplayer, people);
                    var lines = RaceHost.Plan(script, race);
                    for (int seat = 0; seat < people; seat++)
                    {
                        Assert.Equal(seat, turns.Turn);
                        Assert.False(turns.Ready(0), "not before every line is there");
                        Assert.Throws<InvalidOperationException>(() => turns.Race(script.Track, 1, GameMode.Multiplayer, Difficulty.Normal, 1));
                        Assert.True(flow.Go(GamePhase.Preview));
                        var next = turns.Accept(lines[seat]);
                        Assert.Equal(seat == people - 1 ? GamePhase.Ready : GamePhase.Handoff, next);
                        Assert.True(flow.Go(next));
                        if (next == GamePhase.Handoff) Assert.True(flow.Go(GamePhase.Drawing));
                    }
                    Assert.Throws<InvalidOperationException>(() => turns.Accept(lines[0]));
                    for (int again = 0; again < 2; again++, turns.Again())
                    {
                        // From the last seat to the first; pressing twice does not count for another person.
                        for (int seat = people - 1; seat > 0; seat--) Assert.False(turns.Ready(seat) || turns.Ready(seat) || turns.IsReady(0));
                        Assert.False(turns.Ready(people) || turns.Ready(-1));
                        Assert.True(turns.Ready(0));
                    }
                    var setup = turns.Race(script.Track, race.Laps, GameMode.Multiplayer, Difficulty.Normal, 1);
                    Assert.Equal((0, race.Laps), (setup.Rivals, setup.Laps));
                    setup.GridRotation = race.GridRotation;
                    var session = new RaceSession(new RacePlan(script.Track, script.Queries, setup.Lines, setup.Lines.Count, setup.Laps, setup.GridRotation));
                    session.Stepped += s => { Assert.True(race.Hashes[s.Tick] == StateHash.Compute(s.Race.Snapshot()), $"{race.Id} differs at tick {s.Tick}"); ticks++; };
                    while (session.Phase == RacePhase.Countdown) session.Advance(Frame);
                    for (int next = 0; session.Phase == RacePhase.Racing; session.Advance(Frame))
                        for (; next < race.Presses.Count && race.Presses[next].Tick == session.Tick; next++)
                            if (session.Press(race.Presses[next].Seat, race.Presses[next].Ability == "hop" ? Ability.Hop : Ability.Thrust)) presses++;
                    Assert.Equal(race.Ticks, session.Tick);
                    Assert.Equal(race.FinishTimes, session.Race.Cars.Select(car => car.State.FinishTime.Value));
                    Assert.Equal(people, session.Standings.Standings().Select(s => s.Player).Distinct().Count());
                    races[people] = races.GetValueOrDefault(people) + 1;
                }
            }
            _output.WriteLine($"{string.Join(", ", races.OrderBy(r => r.Key).Select(r => $"{r.Value} races of {r.Key}"))}: {ticks} hashes, {presses} presses");
            Assert.Equal((11, 2, 11), (races[2], races[3], races[4]));
        }

        [Fact]
        public void OnePersonGoesStraightToTheRace()
        {
            var line = PracticeLine("practice-7");
            var track = NativeVectors.Circuit(TutorialRun.Circuit).Definition;
            foreach (var (mode, rivals) in new[] { (GameMode.SoloRace, 3), (GameMode.TimeTrial, 0), (GameMode.Tutorial, 0) })
            {
                // The number of players of an earlier multiplayer race does not count.
                var turns = new DrawingTurns(mode, 4);
                Assert.Equal(1, turns.Humans);
                Assert.Equal(GamePhase.Countdown, turns.Accept(line));
                var setup = turns.Race(track, 3, mode, Difficulty.Hard, 77);
                Assert.Equal((rivals, 3, Difficulty.Hard, 77, 0), (setup.Rivals, setup.Laps, setup.Difficulty, setup.Seed, setup.GridRotation));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => new DrawingTurns(GameMode.Multiplayer, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DrawingTurns(GameMode.Multiplayer, 5));

            // In a tournament the starting row turns, and the laps are the tournament's.
            int? Version(string id) => NativeVectors.Circuit(id).Definition.Version;
            var tour = Tournament.Start(GameMode.Multiplayer, Difficulty.Normal, 1, 2, 2, new[] { "lax", TutorialRun.Circuit }, Version, new RacePreferences())
                .Commit(0, NativeVectors.Circuit("lax").Definition, new[] { new Core.Rules.Standing(1, 0, true, 30, 1), new Core.Rules.Standing(0, 0, true, 31, 2) });
            var pair = new DrawingTurns(GameMode.Multiplayer, 2);
            pair.Accept(line);
            pair.Accept(line);
            var round = pair.Race(track, 6, GameMode.Multiplayer, Difficulty.Normal, 1, tour);
            Assert.Equal((1, 2, 0), (round.GridRotation, round.Laps, round.Rivals));
        }

        /// <summary>P1 bottom left, P2 bottom right, P3 top right, P4 top left; 3 and 4 face the others.</summary>
        [Fact]
        public void TheSeatsRunCounterclockwise() =>
            Assert.Equal(new[] { (false, false), (true, false), (true, true), (false, true) }, Enumerable.Range(0, Seats.Most).Select(s => (Seats.IsRight(s), Seats.IsOpposite(s))));

        /// <summary>Every way in which two, three or four people can vote.</summary>
        [Fact]
        public void EverybodyVotesOnWhatComesNext()
        {
            var all = (RematchChoice[])Enum.GetValues(typeof(RematchChoice));
            int ballots = 0;
            for (int people = 2; people <= Seats.Most; people++)
                for (int code = 0; code < (int)Math.Pow(3, people); code++, ballots++)
                {
                    var vote = RematchVote.For(GameMode.Multiplayer, people);
                    var choices = Enumerable.Range(0, people).Select(seat => all[code / (int)Math.Pow(3, seat) % 3]).ToArray();
                    for (int seat = people - 1; seat >= 0; seat--)
                    {
                        Assert.Null(vote.Outcome);
                        // Everybody but the last one changes their mind once.
                        if (seat > 0) Assert.True(vote.Cast(seat, RematchChoice.Home));
                        Assert.True(vote.Cast(seat, choices[seat]));
                        Assert.Equal(choices[seat], vote.Of(seat));
                    }
                    var wanted = choices.Any(c => c == RematchChoice.Home) ? RematchChoice.Home : choices.Any(c => c == RematchChoice.NewLines) ? RematchChoice.NewLines : RematchChoice.SameLines;
                    Assert.Equal(wanted, vote.Outcome);
                    Assert.False(vote.Cast(0, RematchChoice.Home), "the result stands");
                }
            Assert.Equal(9 + 27 + 81, ballots);
            Assert.Null(RematchVote.Resolve(new RematchChoice?[0]));
            var two = RematchVote.For(GameMode.Multiplayer, 2);
            Assert.False(two.Cast(2, RematchChoice.Home) || two.Cast(-1, RematchChoice.Home));

            foreach (var mode in new[] { GameMode.SoloRace, GameMode.TimeTrial, GameMode.Tutorial }) Assert.Null(RematchVote.For(mode, 4));
            int? Version(string id) => NativeVectors.Circuit(id).Definition.Version;
            var tour = Tournament.Start(GameMode.Multiplayer, Difficulty.Normal, 1, 2, 1, new[] { "lax", "lax" }, Version, new RacePreferences());
            var places = new[] { new Core.Rules.Standing(0, 0, true, 30, 1), new Core.Rules.Standing(1, 0, true, 31, 2) };
            Assert.Null(RematchVote.For(GameMode.Multiplayer, 2, tour));
            tour = tour.Commit(0, NativeVectors.Circuit("lax").Definition, places);
            Assert.Null(RematchVote.For(GameMode.Multiplayer, 2, tour));
            var end = RematchVote.For(GameMode.Multiplayer, 2, tour.Commit(1, NativeVectors.Circuit("lax").Definition, places));
            Assert.False(end.Offers(RematchChoice.NewLines) || end.Cast(0, RematchChoice.NewLines));
            Assert.True(end.Cast(0, RematchChoice.SameLines) && end.Cast(1, RematchChoice.SameLines));
            Assert.Equal(RematchChoice.SameLines, end.Outcome);
        }
    }
}
