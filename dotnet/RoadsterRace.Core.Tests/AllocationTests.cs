using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Simulation;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // AUD-01.1.6 (audit finding F3): a warmed race allocates no managed memory in any tick, and the working memory that made
    // this possible belongs to one race, so races on the same circuit can run at the same time.
    public sealed class AllocationTests
    {
        private readonly ITestOutputHelper output;
        public AllocationTests(ITestOutputHelper output) => this.output = output;

        /// <summary>One recorded race, ready to run any number of times.</summary>
        private sealed class Recording
        {
            public string Id, Circuit, Hashes;
            public bool Solo;
            public double Ticks;
            public LocalRace Race;
            public RecordedPress[] Presses;

            public Run Start() => new Run(this);
            public string Hash(double tick) => Hashes.Substring((int)tick * 16, 16);
        }

        /// <summary>One run of a recording: the presses, the CPU drivers and the step of each tick.</summary>
        private sealed class Run
        {
            private readonly Recording recording;
            private readonly ComputerController computers;
            private int next;
            public readonly LocalRace Race;

            public Run(Recording recording)
            {
                this.recording = recording;
                var r = recording.Race;
                Race = new LocalRace(r.Cars.Select(c => c.Route).ToArray(), r.Track, r.Queries, r.LapCount, r.GridRotation);
                if (recording.Solo) computers = new ComputerController(Race);
            }

            public bool Done => Race.Finished || Race.Tick >= recording.Ticks;

            public int Tick()
            {
                for (; next < recording.Presses.Length && recording.Presses[next].Tick <= Race.Tick; next++)
                {
                    var press = recording.Presses[next];
                    if (press.Ability == "hop") Race.PressHop(press.Seat);
                    else Race.PressThrust(press.Seat);
                }
                computers?.Step();
                Race.Step();
                return Race.DrainEvents().Count;
            }

            public bool Matches => Race.Hash() == recording.Hash(Race.Tick);
        }

        private static List<Recording> Recordings()
        {
            var circuits = G.Circuits();
            var all = new List<Recording>();
            using var index = System.Text.Json.JsonDocument.Parse(RouteCompilerTests.Read("corpus-u2", "index.json"));
            foreach (var entry in index.RootElement.GetProperty("list").EnumerateArray())
            {
                string id = entry.GetProperty("id").GetString();
                var r = MultiCarReplayTests.Load(id);
                all.Add(new Recording { Id = id, Circuit = r.Circuit, Hashes = r.Hashes, Ticks = r.Ticks,
                    Race = MultiCarReplayTests.Build(r, circuits), Presses = r.Presses.OrderBy(p => p.Tick).ToArray() });
            }
            foreach (string id in SoloReplayTests.Races())
            {
                var r = SoloReplayTests.Load(id);
                all.Add(new Recording { Id = id, Circuit = r.Circuit, Hashes = r.Hashes, Ticks = r.Ticks, Solo = true,
                    Race = SoloReplayTests.Build(r, circuits).Race, Presses = r.HumanPresses.OrderBy(p => p.Tick).ToArray() });
            }
            return all;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static object Deliberate() => new byte[64];

        [Fact]
        public void NoWarmedTickOfTheEightyRacesAllocates()
        {
            var recordings = Recordings();
            double ticks = 0;
            int events = 0;
            var failures = new List<string>();
            foreach (var recording in recordings)
            {
                for (var warm = recording.Start(); !warm.Done;) warm.Tick();
                var run = recording.Start();
                // The background collector sometimes counts the unused rest of this thread's open allocation block (up to
                // 8 KB) as allocated when it closes it. Closing the block first leaves nothing to count.
                GC.Collect(0);
                while (!run.Done)
                {
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    events += run.Tick();
                    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                    if (bytes != 0) { failures.Add($"{recording.Id}: {bytes} B in the step to tick {run.Race.Tick}"); break; }
                }
                ticks += run.Race.Tick;
                if (!run.Matches) failures.Add($"{recording.Id}: another hash at tick {run.Race.Tick}");
            }
            output.WriteLine($"{recordings.Count} races, {ticks} ticks, {events} events");
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(80, recordings.Count);
            Assert.True(events > 1000, "the races produce events, so event ticks are covered");
            long start = GC.GetAllocatedBytesForCurrentThread();
            GC.KeepAlive(Deliberate());
            Assert.True(GC.GetAllocatedBytesForCurrentThread() - start >= 64, "the counter sees a deliberate allocation");
        }

        [Fact]
        public async Task TwoRacesOnOneCircuitGiveTheHashesTheyGiveAlone()
        {
            // Per circuit the fullest corpus race and a Solo race: they share the track and its queries, nothing else.
            var pairs = Recordings().GroupBy(r => r.Circuit).Select(g => (Multi: g.Where(r => !r.Solo).OrderByDescending(r => r.Race.Cars.Count).First(),
                Solo: g.Last(r => r.Solo))).ToList();
            Assert.Equal(10, pairs.Count);
            foreach (var (multi, solo) in pairs)
            {
                Assert.Same(multi.Race.Queries, solo.Race.Queries);
                // Tick by tick in turn, on one thread.
                Run a = multi.Start(), b = solo.Start();
                while (!a.Done || !b.Done)
                {
                    if (!a.Done) { a.Tick(); Assert.True(a.Matches, $"{multi.Id} beside {solo.Id} at tick {a.Race.Tick}"); }
                    if (!b.Done) { b.Tick(); Assert.True(b.Matches, $"{solo.Id} beside {multi.Id} at tick {b.Race.Tick}"); }
                }
                // At the same time, on two threads.
                using var together = new Barrier(2);
                string Race(Recording recording)
                {
                    var run = recording.Start();
                    together.SignalAndWait();
                    while (!run.Done)
                    {
                        run.Tick();
                        if (!run.Matches) return $"{recording.Id} at tick {run.Race.Tick}";
                    }
                    return null;
                }
                var results = await Task.WhenAll(new[] { multi, solo }.Select(r => Task.Factory.StartNew(() => Race(r), default,
                    TaskCreationOptions.LongRunning, TaskScheduler.Default)));
                Assert.All(results, Assert.Null);
            }
            output.WriteLine(string.Join("; ", pairs.Select(p => p.Multi.Id + " + " + p.Solo.Id)));
        }
    }
}
