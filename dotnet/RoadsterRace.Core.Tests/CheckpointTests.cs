using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.4: the compact checkpoint (Simulation/CompactCheckpoint.cs) over the 80 U2 races. A restored race must have
    // the recorded hash and keep it tick by tick, every checkpoint must fit the 1,500 byte gate (Q182 A: every tick of the
    // recorded races; the constructed worst case is reported), and damaged data must leave the race unchanged.
    public sealed class CheckpointTests
    {
        private const int Gate = 1500;
        private readonly ITestOutputHelper output;
        public CheckpointTests(ITestOutputHelper output) => this.output = output;

        /// <summary>A recording: its routes, its tick hashes and the inputs of one tick for any race built from it.</summary>
        private sealed class Recording
        {
            public string Id, Hashes;
            public bool Solo;
            public double Ticks;
            public LocalRace Race;
            public ILookup<double, RecordedPress> Presses;

            public LocalRace Fresh() => new LocalRace(Race.Cars.Select(c => c.Route).ToArray(), Race.Track, Race.Queries, Race.LapCount, Race.GridRotation);

            public Action Inputs(LocalRace race)
            {
                var computers = Solo ? new ComputerController(race) : null;
                return () =>
                {
                    foreach (var p in Presses[race.Tick]) { if (p.Ability == "hop") race.PressHop(p.Seat); else race.PressThrust(p.Seat); }
                    computers?.Step();
                };
            }

            public string Hash(double tick) => Hashes.Substring((int)tick * 16, 16);
        }

        private static IEnumerable<Recording> Recordings(Dictionary<string, G.Circuit> circuits)
        {
            using var index = System.Text.Json.JsonDocument.Parse(RouteCompilerTests.Read("corpus-u2", "index.json"));
            foreach (var entry in index.RootElement.GetProperty("list").EnumerateArray())
                yield return Multi(entry.GetProperty("id").GetString(), circuits);
            foreach (string id in SoloReplayTests.Races()) yield return Solo(id, circuits);
        }

        private static Recording Multi(string id, Dictionary<string, G.Circuit> circuits)
        {
            var r = MultiCarReplayTests.Load(id);
            return new Recording
            {
                Id = id, Hashes = r.Hashes, Ticks = r.Ticks, Race = MultiCarReplayTests.Build(r, circuits),
                Presses = r.Presses.ToLookup(p => p.Tick),
            };
        }

        private static Recording Solo(string id, Dictionary<string, G.Circuit> circuits)
        {
            var r = SoloReplayTests.Load(id);
            return new Recording
            {
                Id = id, Hashes = r.Hashes, Ticks = r.Ticks, Solo = true, Race = SoloReplayTests.Build(r, circuits).Race,
                Presses = r.HumanPresses.ToLookup(p => p.Tick),
            };
        }

        private static long[] Paces(LocalRace race) => race.Cars.Select(c => BitConverter.DoubleToInt64Bits(c.PaceLimit)).ToArray();

        [Fact]
        public void RestoredRacesKeepTheRecordedHashesAndEveryTickFitsTheGate()
        {
            var circuits = G.Circuits();
            var largest = new SortedDictionary<int, int>();
            var failures = new List<string>();
            long checkpoints = 0, bytes = 0, restores = 0, queued = 0, airborne = 0, recovering = 0, finishing = 0;
            int races = 0, soloRaces = 0, unpacedDiverged = 0;
            foreach (var recording in Recordings(circuits))
            {
                races++;
                var race = recording.Race;
                var inputs = recording.Inputs(race);
                // roundTrip is restored from every tick; follower only at some ticks and steps itself in between; late is a
                // new race restored once, mid-race, and run to the end; unpaced is the control without the CPU pace limit.
                var roundTrip = recording.Fresh();
                var afterPresses = recording.Fresh();
                var follower = recording.Fresh();
                var followerInputs = recording.Inputs(follower);
                var unpaced = recording.Solo ? recording.Fresh() : null;
                var unpacedInputs = recording.Solo ? recording.Inputs(unpaced) : null;
                LocalRace late = null;
                Action lateInputs = null;
                double lateAt = Math.Floor(recording.Ticks / 2) + 1;
                string before = null;
                bool controlRunning = recording.Solo;

                int Measure(byte[] checkpoint)
                {
                    checkpoints++;
                    bytes += checkpoint.Length;
                    largest.TryGetValue(race.Cars.Count, out int max);
                    largest[race.Cars.Count] = Math.Max(max, checkpoint.Length);
                    return checkpoint.Length;
                }

                bool Check(LocalRace other, string label)
                {
                    if (other.Hash() == recording.Hash(other.Tick)) return true;
                    failures.Add($"{recording.Id}: {label} differs at tick {other.Tick.ToString(CultureInfo.InvariantCulture)}");
                    return false;
                }

                while (!race.Finished && race.Tick < recording.Ticks)
                {
                    var checkpoint = CompactCheckpoint.Encode(race);
                    Measure(checkpoint);
                    CompactCheckpoint.Restore(roundTrip, checkpoint);
                    if (!Check(roundTrip, "a round trip")) break;
                    Assert.Equal(Paces(race), Paces(roundTrip));

                    string state = string.Join(";", race.Cars.Select(c => $"{c.State.Movement} {c.State.RecoveryCount} {c.State.Finished}"));
                    bool changed = state != before;
                    before = state;
                    if (changed || race.Tick % 97 == 0 || race.Tick % 300 == 0 || (race.Tick >= 179 && race.Tick <= 181))
                    {
                        CompactCheckpoint.Restore(follower, checkpoint);
                        restores++;
                        if (race.Cars.Any(c => c.State.Movement != "grounded")) airborne++;
                        if (race.Cars.Any(c => c.State.Time < c.State.RecoveringUntil)) recovering++;
                        if (race.Cars.Any(c => c.State.Finished)) finishing++;
                        if (controlRunning)
                        {
                            CompactCheckpoint.Restore(unpaced, checkpoint);
                            foreach (var car in unpaced.Cars) car.SetPaceLimit();
                        }
                    }
                    if (race.Tick == lateAt)
                    {
                        late = recording.Fresh();
                        lateInputs = recording.Inputs(late);
                        CompactCheckpoint.Restore(late, checkpoint);
                    }

                    inputs();
                    if (race.Cars.Any(c => c.QueuedThrust || c.QueuedHop))
                    {
                        // A checkpoint between the presses and the step keeps the queued presses.
                        var pressed = CompactCheckpoint.Encode(race);
                        Measure(pressed);
                        CompactCheckpoint.Restore(afterPresses, pressed);
                        queued++;
                        afterPresses.Step();
                        if (!Check(afterPresses, "a restore with queued presses")) break;
                    }
                    race.Step();
                    followerInputs();
                    follower.Step();
                    if (!Check(race, "the replay") || !Check(follower, "a restored race")) break;
                    if (late != null)
                    {
                        lateInputs();
                        late.Step();
                        if (!Check(late, "a new race restored mid-race")) break;
                    }
                    if (controlRunning)
                    {
                        unpacedInputs();
                        unpaced.Step();
                        if (unpaced.Hash() != recording.Hash(unpaced.Tick)) { unpacedDiverged++; controlRunning = false; }
                    }
                }
                if (recording.Solo) soloRaces++;
                Assert.NotNull(late);
                if (failures.Count == 0)
                {
                    Assert.Equal(recording.Ticks, late.Tick);
                    Assert.True(late.Finished && follower.Finished);
                }
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(80, races);
            output.WriteLine($"{checkpoints} checkpoints, mean {bytes / checkpoints} B, largest by cars: " +
                string.Join(", ", largest.Select(p => $"{p.Key}: {p.Value} B")));
            output.WriteLine($"{restores} restores then stepped ({airborne} airborne or falling, {recovering} in recovery, {finishing} with a finished car), " +
                $"{queued} with queued presses; without the pace limit {unpacedDiverged} of {soloRaces} Solo races diverged");
            Assert.True(airborne > 0 && recovering > 0 && finishing > 0 && queued > 0);
            // Negative control: the pace limit is outside stateHash, and a restore that drops it does not stay in step.
            Assert.True(unpacedDiverged > 0, "no Solo race needed the pace limit");
            Assert.All(largest.Values, max => Assert.InRange(max, 1, Gate));
        }

        // AUD-01.1.2 (audit finding F4): equal hashes do not make a raw snapshot resumable. It leaves out the CPU drivers' pace, so
        // a Solo race restored from it has the recorded hash at tick 201 and another one a step later. The compact checkpoint
        // carries the pace and goes on as recorded.
        [Theory]
        [InlineData("solo-easy-snowy-tahoe-1l", "b2abe2bad069e96c", "d3a56643ab30ea5b")]
        [InlineData("solo-normal-snowy-tahoe-1l", "3f20d7322ac27577", "41b34137dfcbb8a2")]
        [InlineData("solo-hard-snowy-tahoe-1l", "b30bc64437d9c2e8", "75cde3db234d8d3d")]
        public void SoloRacesContinueFromTheCompactCheckpointAndNotFromTheRawSnapshot(string id, string at201, string at202)
        {
            var recording = Solo(id, G.Circuits());
            Assert.Equal(at201, recording.Hash(201));
            Assert.Equal(at202, recording.Hash(202));
            var race = recording.Race;
            var inputs = recording.Inputs(race);
            while (race.Tick < 201) { inputs(); race.Step(); }

            var compact = recording.Fresh();
            CompactCheckpoint.Restore(compact, CompactCheckpoint.Encode(race));
            var raw = recording.Fresh();
            raw.Restore(race.Snapshot());
            Assert.Equal(at201, compact.Hash());
            Assert.Equal(at201, raw.Hash());
            Assert.Equal(Paces(race), Paces(compact));
            Assert.NotEqual(Paces(race), Paces(raw));

            // No driver presses or decides at this tick, so one step without input is the recorded one.
            compact.Step();
            raw.Step();
            output.WriteLine($"{id}: tick 202 compact {compact.Hash()}, raw {raw.Hash()}");
            Assert.Equal(at202, compact.Hash());
            Assert.NotEqual(at202, raw.Hash());
        }

        [Fact]
        public void ReportsTheConstructedWorstCaseAndKeepsUnusualValues()
        {
            var circuits = G.Circuits();
            var source = Multi("canyon-south-rim-6p-1l", circuits).Race;
            var routes = source.Cars.Select(c => c.Route).ToArray();
            var race = new LocalRace(routes, source.Track, source.Queries, 6);
            var other = new LocalRace(routes, source.Track, source.Queries, 6);
            race.Step();
            string section = source.Track.Sections.Select(s => s.Id).OrderByDescending(s => s.Length).First();

            // Real six-car, six-lap races on the two circuits the online room offers six seats on (no presses).
            foreach (string id in new[] { "coastal-launch-6p-1l", "golden-gate-6p-1l" })
            {
                var lines = Multi(id, circuits).Race;
                var long6 = new LocalRace(lines.Cars.Select(c => c.Route).ToArray(), lines.Track, lines.Queries, 6);
                int largest = 0;
                while (!long6.Finished && long6.Tick < 60000)
                {
                    long6.Step();
                    largest = Math.Max(largest, CompactCheckpoint.Encode(long6).Length);
                }
                Assert.True(long6.Finished);
                output.WriteLine($"{id} over 6 laps: largest {largest} B in {long6.Tick} ticks (not gated, Q182 A)");
            }

            // Constructed worst case: six cars, six laps, every continuous value a full float64 (counters stay whole, as in
            // the game), and every pair in both contact maps and the ghost set.
            var snapshot = race.Snapshot();
            snapshot.Tick = 100000;
            snapshot.Contacts.Count = 999;
            snapshot.Contacts.GhostPairs = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < 6; i++)
                for (int j = i + 1; j < 6; j++)
                {
                    string key = i + ":" + j;
                    snapshot.Contacts.LastImpact[key] = snapshot.Contacts.LastScrape[key] = 99999 * (1.0 / 60) + 1.0 / 120;
                    snapshot.Contacts.GhostPairs.Add(key);
                }
            double next = 0;
            double Full() => Math.PI * ++next + 1e-7;
            foreach (var car in snapshot.Cars)
            {
                var s = car.State;
                foreach (var property in typeof(RaceState).GetProperties())
                    if (property.PropertyType == typeof(double)) property.SetValue(s, Full());
                s.Tick = 100000; s.Lap = 6; s.Checkpoint = 48; s.HopCount = 300; s.ThrustCount = 300; s.DriftCount = 300;
                s.CollisionCount = 999; s.RecoveryCount = 99;
                s.LapTimes = Enumerable.Range(0, 6).Select(_ => Full()).ToArray();
                s.Position = new StatePoint { X = Full(), Z = Full(), Y = Full(), CourseProgress = Full(), SectionId = section };
                s.Velocity = new StatePoint { X = Full(), Z = Full() };
                s.FinishTime = Full();
                s.Movement = "airborne"; s.FlightOrigin = "crest"; s.ActiveJump = source.Track.Jumps[0].Id; s.Surface = "packed-dirt";
                s.SupportSectionId = section; s.IntendedLandingSurfaceId = source.Track.Jumps[0].LandingSurfaceId;
                car.LastSafeDistance = Full(); car.StuckTicks = 120; car.LastCollisionTick = 99999; car.CollisionNearbyUntil = Full();
                car.ProgressAnchor = Full(); car.LastRecoveryDistance = Full();
                car.LapIncidents = new LapIncidents { BarrierContacts = 999, CarContacts = 999, Recoveries = 99 };
            }
            race.Restore(snapshot);
            foreach (var car in race.Cars) car.SetPaceLimit(Full());
            var worst = CompactCheckpoint.Encode(race);
            CompactCheckpoint.Restore(other, worst);
            Assert.Equal(race.Hash(), other.Hash());
            Assert.Equal(Paces(race), Paces(other));
            output.WriteLine($"constructed worst case (6 cars, 6 laps, every continuous value float64): {worst.Length} B (not gated, Q182 A)");

            // Values the game does not produce still round-trip bit for bit, and unknown strings travel as text.
            double[] unusual = { -0.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.Epsilon, 1e300,
                int.MaxValue, int.MinValue, 4294967296.0, 0.5, -1.25, 16777217.0 };
            var odd = race.Snapshot();
            for (int i = 0; i < unusual.Length; i++)
            {
                var s = odd.Cars[i % 6].State;
                if (i < 6) { s.Distance = unusual[i]; s.Heading = unusual[i]; }
                else { s.Speed = unusual[i]; s.LineError = unusual[i]; }
            }
            odd.Cars[0].State.SupportSurfaceId = "not-in-the-table-é";
            odd.Cars[1].State.SupportSurfaceId = "";
            race.Restore(odd);
            CompactCheckpoint.Restore(other, CompactCheckpoint.Encode(race));
            Assert.Equal(race.Hash(), other.Hash());
            Assert.Empty(SnapshotDiff.Compare(race.Snapshot(), other.Snapshot()));
            Assert.Equal("not-in-the-table-é", other.Cars[0].State.SupportSurfaceId);
        }

        // The FNV-1a 32 of CompactCheckpoint, to forge a checkpoint whose checksum is right and whose content is not.
        private static void Reseal(LocalRace race, byte[] data)
        {
            uint hash = 2166136261u;
            var bytes = Encoding.UTF8.GetBytes(race.Track.Id + "@" + race.Track.Version.ToString(CultureInfo.InvariantCulture))
                .Concat(data.Take(12)).Concat(data.Skip(16));
            foreach (byte b in bytes) hash = unchecked((hash ^ b) * 16777619u);
            for (int i = 0; i < 4; i++) data[12 + i] = (byte)(hash >> (8 * i));
        }

        [Fact]
        public void RejectsDamagedAndForeignCheckpointsWithoutChangingTheRace()
        {
            var circuits = G.Circuits();
            var recording = Solo("solo-normal-snowy-tahoe-1l", circuits);
            var race = recording.Race;
            var inputs = recording.Inputs(race);
            while (race.Tick < 900) { inputs(); race.Step(); }
            var good = CompactCheckpoint.Encode(race);
            var target = recording.Fresh();
            string untouched = target.Hash();
            int rejected = 0;
            void Rejects(byte[] data, string what, LocalRace into = null)
            {
                into ??= target;
                string hash = into.Hash();
                var error = Record.Exception(() => CompactCheckpoint.Restore(into, data));
                Assert.True(error is FormatException, $"{what}: {error?.GetType().Name ?? "accepted"}");
                Assert.Equal(hash, into.Hash());
                rejected++;
            }

            for (int length = 0; length < good.Length; length++) Rejects(good.Take(length).ToArray(), $"cut at {length}");
            for (int at = 0; at < good.Length; at++)
                foreach (byte flip in new byte[] { 1, 0x80 })
                {
                    var altered = (byte[])good.Clone();
                    altered[at] ^= flip;
                    Rejects(altered, $"byte {at} ^ {flip}");
                }
            Rejects(good.Append((byte)0).ToArray(), "one byte too many");
            Rejects(null, "no data");

            // With the checksum recomputed, the state hash and the exact length still refuse it.
            var forgedHash = (byte[])good.Clone();
            forgedHash[4] ^= 1;
            Reseal(race, forgedHash);
            Rejects(forgedHash, "another state hash");
            var longer = good.Append((byte)0).ToArray();
            Reseal(race, longer);
            Rejects(longer, "resealed trailing byte");

            var otherCircuit = Solo("solo-normal-golden-gate-1l", circuits).Race;
            Rejects(good, "another circuit", otherCircuit);
            var cars = race.Cars.Select(c => c.Route).ToArray();
            Rejects(good, "another lap count", new LocalRace(cars, race.Track, race.Queries, 2));
            Rejects(good, "another seat count", new LocalRace(cars.Take(2).ToArray(), race.Track, race.Queries, 1));

            Assert.Equal(untouched, target.Hash());
            CompactCheckpoint.Restore(target, good);
            Assert.Equal(race.Hash(), target.Hash());
            output.WriteLine($"{rejected} damaged or foreign checkpoints rejected; the good one is {good.Length} B");
        }
    }
}
