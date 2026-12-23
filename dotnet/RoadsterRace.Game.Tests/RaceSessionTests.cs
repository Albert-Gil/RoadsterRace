using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Vehicle;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Game.Tests
{
    // U3.1.3: a played race against the races recorded from the web. The packs hold the hash of every tick (RaceScript).
    public sealed class RaceSessionTests
    {
        private const double Frame = 1 / 60.0;
        private readonly ITestOutputHelper _output;

        public RaceSessionTests(ITestOutputHelper output) => _output = output;

        internal static RaceScript Pack(string path)
        {
            using var gzip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress);
            return RaceScript.Read(gzip);
        }

        internal static string[] Packs()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                string folder = Path.Combine(dir.FullName, "unity", "Assets", "RoadsterRace", "Art", "Resources", "Corpus");
                if (Directory.Exists(folder)) return Directory.GetFiles(folder, "*.bytes").Where(p => !p.EndsWith("Q146.bytes")).ToArray();
            }
            throw new DirectoryNotFoundException("Art/Resources/Corpus not found above " + AppContext.BaseDirectory);
        }

        private static readonly Lazy<RaceScript> Tahoe = new Lazy<RaceScript>(() => Pack(Packs().Single(p => p.Contains("snowy-tahoe"))));
        private static ScriptedRace Solo => Tahoe.Value.Races.First(r => r.Id == "solo-normal-snowy-tahoe-1l");

        internal static RacePlan Plan(RaceScript script, ScriptedRace race) =>
            new RacePlan(script.Track, script.Queries, RaceHost.Plan(script, race), race.Lines.Count, race.Laps, race.GridRotation);

        private static Ability Kind(RecordedPress press) => press.Ability == "hop" ? Ability.Hop : Ability.Thrust;

        private static void CountDown(RaceSession session)
        {
            for (int i = 0; i < RaceSession.CountdownTicks; i++)
            {
                Assert.Equal(RacePhase.Countdown, session.Phase);
                Assert.Equal(1, session.Advance(Frame));
            }
            Assert.Equal(RacePhase.Racing, session.Phase);
        }

        /// <summary>Compares every tick with the recording and returns how many it compared.</summary>
        private static Func<int> Compare(RaceSession session, ScriptedRace race)
        {
            int compared = 0;
            void Check()
            {
                Assert.True(race.Hashes[session.Tick] == StateHash.Compute(session.Race.Snapshot()), $"{race.Id} differs at tick {session.Tick}");
                compared++;
            }
            Check();
            session.Stepped += _ => Check();
            return () => compared;
        }

        // The gate of U3.1.3. A person's press goes in when its tick is next, as from a pad, and not from the script.
        [Fact]
        public void PlayedPressesRepeatAll34SoloRacesAtEveryTick()
        {
            var done = new ConcurrentBag<(string Id, int Hashes, int Presses)>();
            Parallel.ForEach(Packs(), path =>
            {
                var script = Pack(path);
                foreach (var race in script.Races.Where(r => r.Set == "solo-u2"))
                {
                    var session = new RaceSession(Plan(script, race));
                    var compared = Compare(session, race);
                    CountDown(session);
                    int next = 0, played = 0;
                    while (session.Phase == RacePhase.Racing)
                    {
                        for (; next < race.Presses.Count && race.Presses[next].Tick == session.Tick; next++)
                        {
                            // Some recordings go on pressing after the person has finished.
                            int seat = race.Presses[next].Seat;
                            bool racing = !session.Race.Cars[seat].State.Finished;
                            Assert.Equal(racing, session.Press(seat, Kind(race.Presses[next])));
                            if (racing) played++;
                        }
                        Assert.Equal(1, session.Advance(Frame));
                    }
                    Assert.Equal(RacePhase.Results, session.Phase);
                    Assert.Equal(race.Presses.Count, next);
                    Assert.Equal(race.Ticks, session.Tick);
                    Assert.Equal(race.Ticks + 1, compared());
                    Assert.Equal(race.FinishTimes, session.Race.Cars.Select(c => c.State.FinishTime.Value));
                    done.Add((race.Id, compared(), played));
                }
            });
            Assert.Equal(34, done.Select(d => d.Id).Distinct().Count());
            Assert.All(done, d => Assert.True(d.Presses > 0, d.Id + " has no press by a person"));
            _output.WriteLine($"{done.Count} races, {done.Sum(d => d.Hashes)} tick hashes, {done.Sum(d => d.Presses)} played presses");
        }

        // In the starting ghost, with a recorded press waiting for the next tick, and in the middle of the race.
        [Fact]
        public void PausesChangeNoHash()
        {
            var race = Solo;
            int waiting = (int)race.Presses.First(p => p.Tick > ContactRules.GhostStartSeconds * 60).Tick;
            int[] pauses = { 90, waiting, race.Ticks / 2 };
            Assert.Equal(3, pauses.Distinct().Count());
            var session = new RaceSession(Plan(Tahoe.Value, race));
            var compared = Compare(session, race);
            foreach (var press in race.Presses) Assert.True(session.Press((int)press.Tick, press.Seat, Kind(press)));
            int paused = 0;
            session.Stepped += s =>
            {
                if (pauses.Contains(s.Tick)) Assert.True(s.Pause());
            };
            // Uneven frames, so that a pause also falls between the ticks of one frame.
            var random = new Random(5);
            for (int frame = 0; session.Phase != RacePhase.Results && frame < 100000; frame++)
            {
                session.Advance(.001 + random.NextDouble() * .09);
                if (session.Phase != RacePhase.Paused) continue;
                int tick = session.Tick;
                Assert.Equal(pauses.OrderBy(p => p).ElementAt(paused++), tick);
                double ghost = session.Race.GhostStartRemaining;
                string hash = session.Race.Hash();
                var pose = session.Pose(0);
                for (int i = 0; i < 100; i++) Assert.Equal(0, session.Advance(.05));
                Assert.Equal(tick, session.Tick);
                Assert.Equal(ghost, session.Race.GhostStartRemaining);
                Assert.True(session.Resume());
                Assert.Equal(3, session.CountdownSeconds);
                for (int i = 0; i < RaceSession.CountdownTicks - 1; i++) session.Advance(Frame);
                Assert.Equal(RacePhase.Countdown, session.Phase);
                Assert.Equal(hash, session.Race.Hash());
                Assert.Equal(pose, session.Pose(0));
                Assert.Equal(1, session.Advance(Frame));
                // The first part of a frame draws the car where it stood, not a tick back.
                Assert.Equal(0, session.Advance(Frame / 2));
                Assert.Equal(pose.X, session.Pose(0).X);
            }
            Assert.Equal(3, paused);
            Assert.Equal(race.Ticks + 1, compared());
            Assert.Equal(race.Ticks, session.Tick);
        }

        [Fact]
        public void APressCountsOnlyForAPersonWhoIsRacing()
        {
            var race = Solo;
            var session = new RaceSession(Plan(Tahoe.Value, race));
            Assert.False(session.Press(0, Ability.Thrust));
            CountDown(session);
            foreach (int seat in new[] { -1, 1, 3, 4 })
            {
                Assert.False(session.Press(seat, Ability.Hop));
                Assert.False(session.Press(10, seat, Ability.Hop));
            }
            for (int i = 0; i < 300; i++) session.Advance(Frame);
            Assert.False(session.Press(299, 0, Ability.Hop));

            // A press that a pause catches before its tick is dropped, as on the web.
            Assert.True(session.Press(0, Ability.Thrust));
            Assert.True(session.Pause());
            Assert.False(session.Pause());
            Assert.False(session.Press(0, Ability.Thrust));
            Assert.True(session.Resume());
            Assert.False(session.Resume());
            CountDown(session);
            session.Advance(Frame);
            Assert.Equal(0, session.Race.Cars[0].State.ThrustCount);
            Assert.True(session.Press(0, Ability.Thrust));
            session.Advance(Frame);
            Assert.Equal(1, session.Race.Cars[0].State.ThrustCount);

            while (session.Phase == RacePhase.Racing) session.Advance(Frame);
            Assert.False(session.Press(0, Ability.Thrust));
            Assert.False(session.Press(session.Tick, 0, Ability.Thrust));
            Assert.False(session.Pause());
            Assert.Equal(0, session.Advance(1));
        }

        // One frame can run six ticks and the simulation reuses its event list, so every event must arrive with its own tick.
        [Fact]
        public void EveryEventArrivesInItsTickAtAnyFrameRate()
        {
            var race = Solo;
            var plan = Plan(Tahoe.Value, race);
            List<(int Tick, int Player, int? Other, string Type, double Time)> Collect(double frame)
            {
                var session = new RaceSession(plan);
                foreach (var press in race.Presses) session.Press((int)press.Tick, press.Seat, Kind(press));
                var events = new List<(int, int, int?, string, double)>();
                session.Happened += e => events.Add((session.Tick, e.Player, e.OtherPlayer, e.Event.Type, e.Event.Time));
                while (session.Phase != RacePhase.Results) session.Advance(frame);
                return events;
            }

            var expected = new List<(int, int, int?, string, double)>();
            var direct = new LocalRace(plan.Routes, plan.Track, plan.Queries, plan.Laps, plan.GridRotation);
            var computers = new ComputerController(direct);
            int next = 0;
            while (!direct.Finished)
            {
                for (; next < race.Presses.Count && race.Presses[next].Tick <= direct.Tick; next++)
                    if (race.Presses[next].Ability == "hop") direct.PressHop(0);
                    else direct.PressThrust(0);
                computers.Step();
                direct.Step();
                foreach (var e in direct.DrainEvents()) expected.Add(((int)direct.Tick, e.Player, e.OtherPlayer, e.Event.Type, e.Event.Time));
            }
            Assert.Equal(race.Cars, expected.Count(e => e.Item4 == "finish"));
            Assert.Equal(expected, Collect(Frame));
            Assert.Equal(expected, Collect(6 * Frame));
        }

        [Fact]
        public void AWarmedTickAllocatesNothing()
        {
            var race = Solo;
            var plan = Plan(Tahoe.Value, race);
            long bytes = 0;
            for (int pass = 0; pass < 3; pass++)
            {
                var session = new RaceSession(plan);
                foreach (var press in race.Presses) session.Press((int)press.Tick, press.Seat, Kind(press));
                int events = 0;
                session.Happened += _ => events++;
                session.Stepped += _ => events++;
                while (session.Phase == RacePhase.Countdown) session.Advance(Frame);
                bytes = 0;
                while (session.Phase == RacePhase.Racing)
                {
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    session.Press(0, Ability.Thrust);
                    session.Advance(Frame);
                    session.Pose(0);
                    bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                }
                Assert.True(events > race.Ticks);
            }
            Assert.Equal(0, bytes);
        }
    }
}
