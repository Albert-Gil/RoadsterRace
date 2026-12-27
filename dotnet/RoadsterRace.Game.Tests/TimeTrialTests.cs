using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Game.Saves;
using RoadsterRace.Game.TimeTrial;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Game.Tests
{
    /// <summary>U3.3.1: laps recorded, replayed and kept as on the web (fixtures/native/lap-recorder.json.gz), and a ghost that changes no race.</summary>
    public sealed class TimeTrialTests : IDisposable
    {
        private const double Frame = 1 / 60.0;
        private const string Key = "coastal-launch:8:22:21";
        private readonly string _path = Path.Combine(Path.GetTempPath(), "roadster-laps-" + Guid.NewGuid().ToString("N"));
        private readonly ITestOutputHelper _output;

        public TimeTrialTests(ITestOutputHelper output) => _output = output;

        public void Dispose()
        {
            if (Directory.Exists(_path)) Directory.Delete(_path, true);
            if (File.Exists(_path)) File.Delete(_path);
        }

        private static void SameFrame(JsonElement row, ReplayFrame actual, string label)
        {
            double[] values = { actual.T, actual.X, actual.Z, actual.Y, actual.Heading };
            for (int i = 0; i < values.Length; i++) NativeVectors.Same(row[i], values[i], label + " column " + i);
            Assert.True(row[5].GetBoolean() == actual.Thrust, label + " thrust");
        }

        private static List<(int Sample, LapRecord Record)> Record(NativeVectors.Case c)
        {
            var recorder = new LapRecorder(c.Input.GetProperty("key").GetString());
            var records = new List<(int, LapRecord)>();
            var laps = c.Input.GetProperty("laps").EnumerateArray().Select(l => (State: l[0].GetInt32(), Duration: l[1].GetDouble())).ToArray();
            int index = 0;
            foreach (var row in c.Input.GetProperty("states").EnumerateArray())
            {
                var state = new RaceState
                {
                    Time = row[0].GetDouble(), Position = new StatePoint { X = row[1].GetDouble(), Z = row[2].GetDouble() }, Elevation = row[3].GetDouble(),
                    Heading = row[4].GetDouble(), ThrustUntil = row[5].GetDouble(), Finished = row[6].GetBoolean(),
                    LapTimes = laps.Where(l => l.State <= index).Select(l => l.Duration).ToArray(),
                };
                var record = recorder.Sample(state);
                if (record != null) records.Add((index, record));
                index++;
            }
            return records;
        }

        [Fact]
        public async Task EveryRecordedCaseGivesTheAnswerOfTheWeb()
        {
            var (shared, cases) = NativeVectors.Load("lap-recorder");
            var counts = new Dictionary<string, int>();
            LapRecord Named(string name)
            {
                var source = shared.GetProperty("records").GetProperty(name);
                if (!source.TryGetProperty("case", out var id)) return new LapRecord(source.GetProperty("key").GetString()) { Duration = source.GetProperty("duration").GetDouble() };
                return Record(cases.Single(c => c.Id == id.GetString()))[source.GetProperty("index").GetInt32()].Record;
            }
            foreach (var c in cases)
            {
                counts[c.Function] = counts.GetValueOrDefault(c.Function) + 1;
                switch (c.Function)
                {
                    case "lapRecordKey":
                        Assert.Equal(c.Expected.GetString(), LapRecord.KeyOf(NativeVectors.Circuit(c.Input.GetProperty("trackId").GetString()).Definition));
                        break;
                    case "LapRecorder":
                        var records = Record(c);
                        Assert.True(c.Expected.GetArrayLength() == records.Count, c.Id);
                        for (int i = 0; i < records.Count; i++)
                        {
                            var expected = c.Expected[i].GetProperty("record");
                            string label = c.Id + " lap " + i;
                            Assert.True(c.Expected[i].GetProperty("sample").GetInt32() == records[i].Sample, label);
                            Assert.Equal(expected.GetProperty("key").GetString(), records[i].Record.Key);
                            NativeVectors.Same(expected.GetProperty("duration"), records[i].Record.Duration, label);
                            var frames = expected.GetProperty("frames");
                            Assert.True(frames.GetArrayLength() == records[i].Record.Count, label + " frames");
                            for (int f = 0; f < records[i].Record.Count; f++) SameFrame(frames[f], records[i].Record[f], label + " frame " + f);
                        }
                        break;
                    case "replayPose":
                        bool shown = Named(c.Input.GetProperty("record").GetString()).Pose(c.Input.GetProperty("time").GetDouble(), out var pose);
                        Assert.True(shown == !NativeVectors.Missing(c.Expected), c.Id);
                        if (!shown) break;
                        foreach (var (name, value) in new[] { ("t", pose.T), ("x", pose.X), ("z", pose.Z), ("y", pose.Y), ("heading", pose.Heading) })
                            NativeVectors.Same(c.Expected.GetProperty(name), value, c.Id + " " + name);
                        Assert.True(c.Expected.GetProperty("thrust").GetBoolean() == pose.Thrust, c.Id);
                        break;
                    case "validRecord":
                        Assert.True(c.Expected.GetBoolean() == (LapRecord.Parse(c.Input.GetProperty("value").GetRawText(), c.Input.GetProperty("key").GetString()) != null), c.Id);
                        break;
                    case "saveLap":
                        // A file where the folder should be: nothing can be stored.
                        File.WriteAllText(_path, "x");
                        var store = new LapStore(new SaveFolder(_path));
                        var loaded = new List<double?>();
                        foreach (var step in c.Input.GetProperty("steps").EnumerateArray())
                            if (step.TryGetProperty("save", out var time)) await store.Save(new LapRecord(Key) { Duration = time.GetDouble() });
                            else loaded.Add((await store.Load(Key))?.Duration);
                        Assert.Equal(c.Expected.GetProperty("loaded").EnumerateArray().Select(e => NativeVectors.Missing(e) ? (double?)null : e.GetDouble()), loaded);
                        break;
                    default:
                        Assert.Fail("Unknown function " + c.Function);
                        break;
                }
            }
            Assert.Equal((10, 6, 9, 15, 1), (counts["lapRecordKey"], counts["LapRecorder"], counts["replayPose"], counts["validRecord"], counts["saveLap"]));
        }

        private static LapRecord Lap(string key, double duration)
        {
            var lap = new LapRecord(key) { Duration = duration };
            lap.Add(new ReplayFrame { X = 1 / 3.0, Heading = -0.0 });
            lap.Add(new ReplayFrame { T = duration, Z = 1e-300, Y = Math.PI, Thrust = true });
            return lap;
        }

        [Fact]
        public async Task TheFastestLapOfACircuitSurvivesAColdStart()
        {
            LapStore Fresh() => new LapStore(new SaveFolder(_path));
            var store = Fresh();
            Assert.Null((await store.Load(Key)));
            Assert.False(Directory.Exists(_path), "reading creates nothing");
            await store.Save(Lap(Key, 30.1));
            await store.Save(Lap("lax:6:22:21", 50));
            Assert.Equal(new[] { "lap-coastal-launch.v1.json", "lap-lax.v1.json" }, Directory.GetFiles(_path).Select(Path.GetFileName).OrderBy(n => n, StringComparer.Ordinal));

            store = Fresh();
            Assert.Null(store.Best(Key));
            var lap = await store.Load(Key);
            Assert.Same(lap, store.Best(Key));
            var wanted = Lap(Key, 30.1);
            Assert.Equal((wanted.Duration, wanted.Count), (lap.Duration, lap.Count));
            for (int i = 0; i < lap.Count; i++) Assert.Equal(wanted[i], lap[i]);

            // Saved without loading first: the faster lap in the file stays, and the next load finds it.
            store = Fresh();
            await store.Save(Lap(Key, 31));
            Assert.Equal(31, store.Best(Key).Duration);
            Assert.Equal(30.1, (await store.Load(Key)).Duration);
            Assert.Equal(30.1, (await Fresh().Load(Key)).Duration);

            // A lap of older rules does not count, and a new one takes its place.
            Assert.Null((await Fresh().Load("coastal-launch:8:23:21")));
            await Fresh().Save(Lap("coastal-launch:8:23:21", 40));
            Assert.Equal(40, (await Fresh().Load("coastal-launch:8:23:21")).Duration);
            Assert.Null((await Fresh().Load(Key)));
            File.WriteAllText(Path.Combine(_path, "lap-coastal-launch.v1.json"), "{\"version\":1");
            Assert.Null((await Fresh().Load(Key)));
        }

        private static IEnumerable<(RaceScript Script, ScriptedRace Race)> OneCarRaces() =>
            RaceSessionTests.Packs().Select(RaceSessionTests.Pack).SelectMany(s => s.Races.Where(r => r.Cars == 1).Select(r => (s, r)));

        private static RaceSession Session(RacePlan plan, ScriptedRace race)
        {
            var session = new RaceSession(plan);
            foreach (var press in race.Presses) Assert.True(session.Press((int)press.Tick, press.Seat, press.Ability == "hop" ? Ability.Hop : Ability.Thrust));
            return session;
        }

        /// <summary>The gate: every tick of the stored races has its recorded hash with the ghost on, off, and with storage that fails.</summary>
        [Fact]
        public async Task TheGhostChangesNoRace()
        {
            int races = 0, ticks = 0, shown = 0;
            File.WriteAllText(_path, "x");
            foreach (var (script, race) in OneCarRaces())
            {
                races++;
                var plan = RaceSessionTests.Plan(script, race);
                var store = new LapStore(new SaveFolder(_path));
                string key = LapRecord.KeyOf(plan.Track);
                double recoveries = 0;
                foreach (bool ghost in new[] { false, true, true })
                {
                    var session = Session(plan, race);
                    var run = new TimeTrialRun(session, store, ghost);
                    // From the second race on there is a lap to run against.
                    bool known = run.Best != null;
                    while (session.Phase != RacePhase.Results)
                    {
                        if (session.Advance(Frame) == 0 || session.Phase == RacePhase.Countdown) continue;
                        Assert.True(race.Hashes[session.Tick] == StateHash.Compute(session.Race.Snapshot()), $"{race.Id} differs at tick {session.Tick}");
                        ticks++;
                        if (session.Phase != RacePhase.Racing) continue;
                        bool drawn = run.Ghost(out var pose);
                        Assert.Equal(ghost && known, drawn);
                        if (!drawn) continue;
                        shown++;
                        // The same line and presses: the ghost is where the car is, but for the 30 frames a second (a recovery is a leap).
                        var car = session.Race.Cars[0].State;
                        if (race.Laps == 1 && recoveries == 0)
                            Assert.True(Math.Abs(pose.X - car.Position.X) < .3 && Math.Abs(pose.Z - car.Position.Z) < .3, $"{race.Id} tick {session.Tick}: {pose.X - car.Position.X}, {pose.Z - car.Position.Z}");
                    }
                    Assert.Equal(race.Ticks, session.Tick);
                    recoveries = session.Race.Cars[0].State.RecoveryCount;
                    double fastest = session.Race.Cars[0].State.LapTimes.Min();
                    Assert.Equal((fastest, !known), (run.Best.Duration, run.NewBest));
                    await run.Save();
                    Assert.Equal(fastest, store.Best(key).Duration);
                }
            }
            Assert.True(races >= 10 && shown > 10000, $"{races} races, {shown} ghosts");
            _output.WriteLine($"{races} one-car races, three times each: {ticks} hashes, {shown} ghost poses");
        }

        /// <summary>Several laps of Newport. The ghost holds still between two crossings of the line, also when the player is faster than it.</summary>
        [Fact]
        public async Task TheGhostChangesOnlyOnTheLine()
        {
            var (script, race) = OneCarRaces().First(r => r.Script.Track.Id == "coastal-launch");
            var one = RaceSessionTests.Plan(script, race);
            var plan = new RacePlan(one.Track, one.Queries, one.Routes, 1, 4, 0);
            var store = new LapStore(new SaveFolder(_path));
            await store.Save(Lap(LapRecord.KeyOf(plan.Track), 1000));
            var session = new RaceSession(plan);
            var run = new TimeTrialRun(session, store, true);
            Assert.Equal(1000, run.Best.Duration);
            LapRecord ghost = run.Best;
            int laps = 0, changes = 0;
            double wanted = 1000;
            while (session.Phase != RacePhase.Results)
            {
                // Thrust in the third lap only, to make it another time.
                if (laps == 2) session.Press(0, Ability.Thrust);
                session.Advance(Frame);
                var times = session.Race.Cars[0].State.LapTimes;
                if (run.Best != ghost)
                {
                    changes++;
                    Assert.True(times.Length == laps + 1, "changed within a lap");
                    ghost = run.Best;
                }
                if (times.Length > laps) wanted = Math.Min(wanted, times[laps++]);
                Assert.Equal(wanted, run.Best.Duration);
                // A ghost that is faster than the car is gone when its lap is over.
                var car = session.Race.Cars[0].State;
                Assert.Equal(car.Time - car.LapStartedAt <= ghost.Duration, run.Ghost(out _));
            }
            Assert.Equal(4, laps);
            Assert.InRange(changes, 2, 4);

            // Saving again without a new lap leaves the file alone.
            await run.Save();
            string file = Directory.GetFiles(_path).Single();
            File.WriteAllText(file, "x");
            await run.Save();
            Assert.Equal("x", File.ReadAllText(file));
            _output.WriteLine($"{laps} laps, {changes} new best: {string.Join(", ", session.Race.Cars[0].State.LapTimes)}");
        }

        /// <summary>The rule of 0 bytes while racing (Q216 A), with the recorder, a new best lap in every race and the ghost.</summary>
        [Fact]
        public void RecordingAllocatesNothingWhileRacing()
        {
            var (script, race) = OneCarRaces().First(r => r.Script.Track.Id == "coastal-launch");
            var one = RaceSessionTests.Plan(script, race);
            var plan = new RacePlan(one.Track, one.Queries, one.Routes, 1, 3, 0);
            long Bytes(bool record)
            {
                long bytes = 0;
                for (int pass = 0; pass < 3; pass++)
                {
                    var session = new RaceSession(plan);
                    var run = record ? new TimeTrialRun(session, new LapStore(new SaveFolder(_path)), true) : null;
                    while (session.Phase == RacePhase.Countdown) session.Advance(Frame);
                    bytes = 0;
                    while (session.Phase == RacePhase.Racing)
                    {
                        long before = GC.GetAllocatedBytesForCurrentThread();
                        if (session.Tick % 900 == 0) session.Press(0, Ability.Thrust);
                        session.Advance(Frame);
                        run?.Ghost(out _);
                        bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                    }
                }
                return bytes;
            }
            long without = Bytes(false), with = Bytes(true);
            _output.WriteLine($"{without} bytes without the recorder, {with} with it");
            Assert.Equal(0, without);
            Assert.Equal(0, with);
        }
    }
}
