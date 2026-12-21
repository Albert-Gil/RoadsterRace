using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Vehicle;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2a: the integrated single-car fixed step (SingleCarRace: integrate, the contact passes, commitMotion and the
    // tick) against every tick hash of the ten single-car corpus-2 races (fixtures/net/corpus-u2), from their stored
    // lines and presses only. Each race must also end at its recorded tick and match its stored snapshots field by field,
    // its finish time bit for bit and its event counts.
    public sealed class RaceReplayTests
    {
        private readonly ITestOutputHelper output;
        public RaceReplayTests(ITestOutputHelper output) => this.output = output;

        internal sealed class Recorded
        {
            public string Id, Circuit, Hashes;
            public int Laps;
            public double Ticks;
            public List<RecordedPress> Presses = new List<RecordedPress>();
            public List<(double Tick, RaceSnapshot State)> Snapshots = new List<(double, RaceSnapshot)>();
            public double? FinishTime;
            public int Recoveries, HazardCrashes, Hops, Thrusts;
        }

        internal static readonly string[] Races =
        {
            "canyon-south-rim-1p-1l", "capitan-yosemite-1p-1l", "coastal-launch-1p-1l", "golden-gate-1p-1l", "la-nights-1p-1l",
            "lax-1p-1l", "orbital-launchyard-1p-1l", "san-diego-fleet-1p-1l", "santa-monica-1p-1l", "snowy-tahoe-1p-1l",
        };

        internal static Recorded Load(string id)
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "corpus-u2", id + ".json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            var root = doc.RootElement;
            var r = new Recorded
            {
                Id = root.GetProperty("id").GetString(), Circuit = root.GetProperty("circuit").GetString(),
                Hashes = root.GetProperty("hashes").GetString(), Laps = root.GetProperty("laps").GetInt32(),
                Ticks = root.GetProperty("ticks").GetDouble(),
            };
            Assert.Equal(VehicleRules.Version, root.GetProperty("versions").GetProperty("rules").GetInt32());
            Assert.Equal(StateHash.Version, root.GetProperty("versions").GetProperty("stateHash").GetInt32());
            Assert.Equal(1, root.GetProperty("lines").GetArrayLength());
            foreach (var p in root.GetProperty("presses").EnumerateArray())
            {
                Assert.Equal(0, p.GetProperty("seat").GetInt32());
                r.Presses.Add(new RecordedPress(p.GetProperty("tick").GetDouble(), p.GetProperty("ability").GetString()));
            }
            foreach (var s in root.GetProperty("snapshots").EnumerateArray())
                r.Snapshots.Add((s.GetProperty("tick").GetDouble(), DecodeSnapshot(s.GetProperty("state"))));
            var summary = root.GetProperty("summary");
            var finish = summary.GetProperty("finishTimes")[0];
            r.FinishTime = finish.ValueKind == JsonValueKind.Null ? (double?)null : finish.GetDouble();
            r.Recoveries = summary.GetProperty("recoveries").GetInt32();
            r.HazardCrashes = summary.GetProperty("hazardCrashes").GetInt32();
            r.Hops = summary.GetProperty("hops").GetInt32();
            r.Thrusts = summary.GetProperty("thrusts").GetInt32();
            Assert.Equal(0, summary.GetProperty("contacts").GetInt32());
            Assert.Equal(16 * (r.Ticks + 1), r.Hashes.Length);
            return r;
        }

        /// <summary>A snapshot in the encodeSnapshot JSON format (net-corpus.ts): -0 and nonfinite numbers as strings.</summary>
        internal static RaceSnapshot DecodeSnapshot(JsonElement e)
        {
            double Number(JsonElement v) => JsonSerializer.Deserialize<double>(v.GetRawText(), G.Options);
            var contacts = e.GetProperty("contacts");
            var snapshot = new RaceSnapshot
            {
                Tick = Number(e.GetProperty("tick")),
                Contacts = new ContactState { Count = Number(contacts.GetProperty("count")) },
                Cars = e.GetProperty("cars").EnumerateArray().Select(c => c.Deserialize<RacerCheckpoint>(G.Options)).ToArray(),
            };
            foreach (var pair in contacts.GetProperty("lastImpact").EnumerateArray()) snapshot.Contacts.LastImpact[pair[0].GetString()] = Number(pair[1]);
            foreach (var pair in contacts.GetProperty("lastScrape").EnumerateArray()) snapshot.Contacts.LastScrape[pair[0].GetString()] = Number(pair[1]);
            var ghost = contacts.GetProperty("ghostPairs");
            if (ghost.ValueKind != JsonValueKind.Null) snapshot.Contacts.GhostPairs = new HashSet<string>(ghost.EnumerateArray().Select(g => g.GetString()));
            return snapshot;
        }

        internal static SingleCarRace Build(Recorded r, Dictionary<string, G.Circuit> circuits)
        {
            var circuit = circuits[r.Circuit];
            var compiled = circuit.Compiler.Compile(G.CorpusLine(r.Id));
            Assert.True(compiled.Ok, r.Id + " " + compiled.Message);
            return new SingleCarRace(compiled.Route, circuit.Track, circuit.Queries, r.Laps);
        }

        /// <summary>
        /// Steps with the recorded presses up to a target tick. A finished race no longer advances, so the loop also stops at
        /// the finish and the target is asserted afterwards: an early finish fails at once instead of looping (U2.REV-1 F3).
        /// </summary>
        internal static void StepTo(SingleCarRace race, ILookup<double, string> presses, double target, string id)
        {
            while (!race.Finished && race.Tick < target)
            {
                foreach (var ability in presses[race.Tick]) { if (ability == "hop") race.PressHop(); else race.PressThrust(); }
                race.Step();
            }
            Assert.True(race.Tick == target, $"{id}: reached tick {race.Tick.ToString(CultureInfo.InvariantCulture)}, not " +
                $"{target.ToString(CultureInfo.InvariantCulture)}" + (race.Finished ? " (finished early)" : ""));
        }

        [Fact]
        public void MatchesEveryTickHashOfTheTenSingleCarCorpusRaces()
        {
            var circuits = G.Circuits();
            double totalTicks = 0;
            int recoveries = 0, hazardCrashes = 0, hops = 0, thrusts = 0;
            var lines = new List<string>();
            foreach (string id in Races)
            {
                var r = Load(id);
                var race = Build(r, circuits);
                var result = FirstDivergence.Replay(race, r.Hashes, r.Presses, r.Ticks);
                Assert.True(result.Divergence == null, Report(id, result.Divergence));
                Assert.Equal(r.Ticks, race.Tick);
                Assert.True(race.Finished, id + " finished");
                Assert.True(r.FinishTime.HasValue && BitConverter.DoubleToInt64Bits(r.FinishTime.Value) ==
                    BitConverter.DoubleToInt64Bits(race.Car.State.FinishTime.Value), id + " finish time");
                int Count(string type) => result.Events.Count(e => e.Type == type);
                Assert.Equal(r.Recoveries, Count("recovery"));
                Assert.Equal(r.HazardCrashes, result.Events.Count(e => e.Type == "recovery" && (e.Penalty ?? 0) > 0));
                Assert.Equal(r.Hops, Count("hop"));
                Assert.Equal(r.Thrusts, Count("thrust"));
                Assert.Equal(r.Laps, Count("finish") + Count("lap"));
                totalTicks += r.Ticks;
                recoveries += Count("recovery"); hops += Count("hop"); thrusts += Count("thrust");
                hazardCrashes += result.Events.Count(e => e.Type == "recovery" && (e.Penalty ?? 0) > 0);
                lines.Add($"{id}: {r.Ticks} ticks, {Count("recovery")} recoveries, {Count("hop")} hops, {Count("thrust")} thrusts");
            }
            // The corpus's own totals (index.json coverage): ten recoveries, one hazard crash, 45 Hops, 69 Thrusts.
            Assert.Equal(10, Races.Length);
            Assert.Equal(22793, totalTicks);
            Assert.Equal((10, 1, 45, 69), (recoveries, hazardCrashes, hops, thrusts));
            foreach (var line in lines) output.WriteLine(line);
            output.WriteLine($"{totalTicks} ticks");
        }

        [Fact]
        public void MatchesEveryStoredSnapshotFieldByField()
        {
            var circuits = G.Circuits();
            int compared = 0;
            foreach (string id in Races)
            {
                var r = Load(id);
                var race = Build(r, circuits);
                var presses = r.Presses.ToLookup(p => p.Tick, p => p.Ability);
                foreach (var (tick, stored) in r.Snapshots)
                {
                    StepTo(race, presses, tick, id);
                    var differences = SnapshotDiff.Compare(stored, race.Snapshot());
                    Assert.True(differences.Count == 0, $"{id} tick {tick}: " + string.Join("; ", differences.Take(8)));
                    compared++;
                }
            }
            // 82 stored snapshots in the ten races (NET-02.2a.1).
            Assert.Equal(82, compared);
        }

        [Fact]
        public void ReportsTheFirstDivergentTickAndItsFields()
        {
            var circuits = G.Circuits();
            var r = Load("snowy-tahoe-1p-1l");
            // One wrong recorded hash at tick 1234: the report stops there and keeps the port's snapshots of 1233 and 1234.
            var hashes = r.Hashes.Substring(0, 1234 * 16) + (r.Hashes[1234 * 16] == '0' ? "1" : "0") + r.Hashes.Substring(1234 * 16 + 1);
            var result = FirstDivergence.Replay(Build(r, circuits), hashes, r.Presses, r.Ticks);
            Assert.NotNull(result.Divergence);
            Assert.Equal(1234, result.Divergence.Tick);
            Assert.Equal(r.Hashes.Substring(1234 * 16, 16), result.Divergence.Actual);
            Assert.Equal(1233, result.Divergence.Previous.Tick);
            Assert.Equal(1234, result.Divergence.Snapshot.Tick);
            output.WriteLine(Report("snowy-tahoe-1p-1l (one recorded hash changed)", result.Divergence));

            // One bit of the car's heading flipped after tick 700: the port diverges at 701 at the latest, and the diff
            // against the clean race at the first divergent tick names the fields that differ, starting with the heading.
            var race = Build(r, circuits);
            StepTo(race, r.Presses.ToLookup(p => p.Tick, p => p.Ability), 700, r.Id);
            var corrupted = race.Snapshot();
            corrupted.Cars[0].State.Heading = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(corrupted.Cars[0].State.Heading) ^ 1);
            race.Restore(corrupted);
            result = FirstDivergence.Replay(race, r.Hashes, r.Presses.Where(p => p.Tick >= 700), r.Ticks);
            Assert.NotNull(result.Divergence);
            Assert.Equal(700, result.Divergence.Tick);
            var clean = Build(r, circuits);
            Assert.Null(FirstDivergence.Replay(clean, r.Hashes.Substring(0, 701 * 16), r.Presses, 700).Divergence);
            var differences = SnapshotDiff.Compare(clean.Snapshot(), result.Divergence.Snapshot);
            Assert.Equal(new[] { "cars[0].state.heading" }, differences.Select(d => d.Path).ToArray());
            output.WriteLine(differences[0].ToString());
        }

        [Fact]
        public void AFullRaceRequiresEveryHashAndAFinish()
        {
            // U2.REV-1 F1: the report tool's full-race check. The original Newport Island race (1,246 ticks) is complete.
            var circuits = G.Circuits();
            var r = Load("coastal-launch-1p-1l");
            var result = FirstDivergence.ReplayFullRace(Build(r, circuits), r.Hashes, r.Presses, r.Ticks);
            Assert.True(result.Matches, result.Incomplete ?? Report(r.Id, result.Divergence));

            // Its recorded length cut to 300 with all 1,247 hashes kept: rejected before any step for the hash count.
            var race = Build(r, circuits);
            result = FirstDivergence.ReplayFullRace(race, r.Hashes, r.Presses, 300);
            Assert.False(result.Matches);
            Assert.Null(result.Divergence);
            Assert.Equal("the recording holds 1247 tick hashes for 300 ticks (expected 301: the start and one per step)", result.Incomplete);
            Assert.Equal(0, race.Tick);

            // Hashes trimmed to the 301 of that prefix too: every hash matches but the car is still racing at 300.
            race = Build(r, circuits);
            result = FirstDivergence.ReplayFullRace(race, r.Hashes.Substring(0, 301 * 16), r.Presses, 300);
            Assert.False(result.Matches);
            Assert.Null(result.Divergence);
            Assert.Equal("the car is still racing at tick 300, where the recording ends: a full race must finish at its last recorded tick",
                result.Incomplete);
            Assert.False(race.Finished);

            // The library replay still checks a prefix on purpose (the tick-700 probe above).
            Assert.True(FirstDivergence.Replay(Build(r, circuits), r.Hashes.Substring(0, 301 * 16), r.Presses, 300).Matches);
            output.WriteLine(result.Incomplete);
        }

        [Fact]
        public void ALengthMismatchKeepsTheTwoLastMatchedSnapshots()
        {
            // U2.REV-1 F2: the recording claims one more tick (1,247) and hash than Newport Island runs. The race finishes at
            // 1,246 with every hash matching; the report keeps the snapshots of 1,246 and 1,245, each with its recorded hash.
            var circuits = G.Circuits();
            var r = Load("coastal-launch-1p-1l");
            var result = FirstDivergence.ReplayFullRace(Build(r, circuits), r.Hashes + new string('0', 16), r.Presses, 1247);
            var d = result.Divergence;
            Assert.NotNull(d);
            Assert.Null(result.Incomplete);
            Assert.Equal((1246.0, "1247 ticks", "1246 ticks"), (d.Tick, d.Expected, d.Actual));
            Assert.Equal(1246, d.Snapshot.Tick);
            Assert.Equal(1245, d.Previous.Tick);
            Assert.Equal(r.Hashes.Substring(1246 * 16, 16), StateHash.ComputeHex(d.Snapshot));
            Assert.Equal(r.Hashes.Substring(1245 * 16, 16), StateHash.ComputeHex(d.Previous));

            // A different start hash: only the tick-0 snapshot, with no preceding one.
            var start = (r.Hashes[0] == '0' ? "1" : "0") + r.Hashes.Substring(1);
            d = FirstDivergence.ReplayFullRace(Build(r, circuits), start, r.Presses, r.Ticks).Divergence;
            Assert.Equal(0, d.Tick);
            Assert.Equal(0, d.Snapshot.Tick);
            Assert.Null(d.Previous);
        }

        [Fact]
        public void SteppingToATargetStopsAtAnEarlyFinish()
        {
            // U2.REV-1 F3: Newport Island finishes at 1,246. A finished race no longer advances, so a target of 1,247 used to
            // loop for ever; StepTo now fails at once, naming the race and the tick reached.
            var circuits = G.Circuits();
            var r = Load("coastal-launch-1p-1l");
            var race = Build(r, circuits);
            var presses = r.Presses.ToLookup(p => p.Tick, p => p.Ability);
            var failure = Assert.ThrowsAny<Xunit.Sdk.XunitException>(() => StepTo(race, presses, 1247, r.Id));
            Assert.Contains("coastal-launch-1p-1l: reached tick 1246, not 1247 (finished early)", failure.Message);
            Assert.True(race.Finished);
            for (int i = 0; i < 10; i++) race.Step();
            Assert.Equal(1246, race.Tick);
            StepTo(race, presses, 1246, r.Id);
        }

        [Fact]
        public void MatchesEveryTickHashOfTheGridAndContactPassRaces()
        {
            // race-ticks.mjs. Grid races: the car placed at gridPose(track, slot) with gridPending, as LocalRace places a
            // multi-car grid. Line races: the NET-02.2a.6-.8 fixture lines on which the contact pass recomputes a speed a
            // flight substep left stale (eleven times in all, its only effect in any race; MatchesEveryContactPassVector
            // covers its barrier separation).
            var circuits = G.Circuits();
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "race-ticks.json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            double Number(JsonElement v) => JsonSerializer.Deserialize<double>(v.GetRawText(), G.Options);
            var fixtures = new Dictionary<string, JsonDocument>();
            int grid = 0, held = 0, contact = 0, changes = 0;
            double ticksChecked = 0;
            try
            {
                foreach (var race in doc.RootElement.GetProperty("races").EnumerateArray())
                {
                    string id = race.GetProperty("id").GetString(), kind = race.GetProperty("kind").GetString();
                    var circuit = circuits[race.GetProperty("circuit").GetString()];
                    SingleCarRace sim;
                    var script = new List<(double Tick, string Kind, double Value)>();
                    ILookup<double, string> presses;
                    if (kind == "grid")
                    {
                        var compiled = circuit.Compiler.Compile(G.CorpusLine(race.GetProperty("corpus").GetString()));
                        Assert.True(compiled.Ok, id);
                        sim = new SingleCarRace(compiled.Route, circuit.Track, circuit.Queries, race.GetProperty("laps").GetInt32());
                        var pose = StartingGrid.Pose(circuit.Track, race.GetProperty("slot").GetInt32());
                        var expected = race.GetProperty("pose");
                        Assert.True(Same(Number(expected[0]), pose.X) && Same(Number(expected[1]), pose.Z) && Same(Number(expected[2]), pose.Heading), id + " pose");
                        sim.Car.PlaceOnGrid(pose.X, pose.Z, pose.Heading);
                        script = race.GetProperty("script").EnumerateArray().Select(e => (e[0].GetDouble(), e[1].GetString(),
                            e.GetArrayLength() > 2 ? Number(e[2]) : 0)).ToList();
                        presses = race.GetProperty("presses").EnumerateArray().ToLookup(e => e[0].GetDouble(), e => e[1].GetString());
                    }
                    else
                    {
                        Assert.Equal("contact", kind);
                        string fixture = race.GetProperty("fixture").GetString(), source = race.GetProperty("source").GetString();
                        if (!fixtures.TryGetValue(fixture, out var stored))
                        {
                            using var f = File.OpenRead(Path.Combine(AppContext.BaseDirectory, fixture + ".json.gz"));
                            using var z = new GZipStream(f, CompressionMode.Decompress);
                            fixtures[fixture] = stored = JsonDocument.Parse(z);
                        }
                        var line = stored.RootElement.GetProperty("races").EnumerateArray().First(r => r.GetProperty("id").GetString() == source)
                            .GetProperty("line").EnumerateArray().Select(RouteCompilerTests.Decode).ToArray();
                        var compiled = circuit.Compiler.Compile(line);
                        Assert.True(RouteCompilerTests.Fingerprint(compiled) == race.GetProperty("route").GetString(), id + " route");
                        sim = new SingleCarRace(compiled.Route, circuit.Track, circuit.Queries, 1);
                        bool pressing = race.GetProperty("pressing").GetBoolean();
                        // The corpus schedule for seat 0 (net-corpus.ts pressesAt).
                        presses = Enumerable.Range(0, 4801).SelectMany(t => pressing ? (t > 0 && t % 300 == 0 ? new[] { "thrust" } : new string[0])
                            .Concat(t % 480 == 240 ? new[] { "hop" } : new string[0]).Select(a => (Tick: (double)t, Ability: a)) : new (double, string)[0])
                            .ToLookup(p => p.Tick, p => p.Ability);
                    }
                    string hashes = race.GetProperty("hashes").GetString();
                    double ticks = race.GetProperty("ticks").GetDouble();
                    Assert.Equal(hashes.Substring(0, 16), sim.Hash());
                    var recoveries = new List<double>();
                    double cleared = -1;
                    while (!sim.Finished && sim.Tick < ticks)
                    {
                        foreach (var (tick, action, value) in script)
                            if (tick == sim.Tick) { if (action == "pace") sim.Car.SetPaceLimit(value); else sim.Car.MarkContact(sim.Tick * VehicleRules.Dt); }
                        foreach (var ability in presses[sim.Tick]) { if (ability == "hop") sim.PressHop(); else sim.PressThrust(); }
                        sim.Step();
                        if (sim.DrainEvents().Any(e => e.Type == "recovery")) recoveries.Add(sim.Tick);
                        if (cleared < 0 && !sim.Car.GridPending) cleared = sim.Tick;
                        int index = (int)sim.Tick;
                        Assert.True(hashes.Substring(index * 16, 16) == sim.Hash(), $"{id}: first divergence at tick {index}");
                    }
                    Assert.Equal(ticks, sim.Tick);
                    ticksChecked += ticks;
                    if (kind == "grid")
                    {
                        grid++;
                        Assert.Equal(race.GetProperty("stats").GetProperty("gridClearedAt").GetDouble(), cleared);
                        if (id.EndsWith("-held", StringComparison.Ordinal)) { held++; Assert.Equal(120, recoveries.FirstOrDefault()); }
                    }
                    else
                    {
                        contact++;
                        Assert.True(sim.Finished, id + " finished");
                        Assert.True(sim.Car.ContactPassChanges > 0, id + " contact pass recomputes the speed");
                        changes += sim.Car.ContactPassChanges;
                    }
                }
            }
            finally
            {
                foreach (var d in fixtures.Values) d.Dispose();
            }
            Assert.Equal((30, 10, 9, 11), (grid, held, contact, changes));
            output.WriteLine($"{grid} grid races ({held} held), {contact} line races with {changes} contact-pass speed recomputations, {ticksChecked} ticks");
        }

        [Fact]
        public void MatchesEveryContactPassVector()
        {
            // race-ticks.mjs "passes": a car pushed into a barrier (grounded, over the speed cap, with a -0 velocity
            // component; in a permitted Hop above a Hop lane's obstacle and in a ramp flight there), after the four contact
            // passes of one substep of the real stepRacers.
            var circuits = G.Circuits();
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "race-ticks.json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            var lines = new Dictionary<string, JsonDocument>();
            int count = 0, moved = 0;
            try
            {
                foreach (var v in doc.RootElement.GetProperty("passes").EnumerateArray())
                {
                    string id = v.GetProperty("id").GetString(), fixture = v.GetProperty("fixture").GetString(), source = v.GetProperty("source").GetString();
                    var circuit = circuits[v.GetProperty("circuit").GetString()];
                    DrawSample[] line;
                    if (fixture == "corpus-u2") line = G.CorpusLine(source);
                    else
                    {
                        if (!lines.TryGetValue(fixture, out var stored))
                        {
                            using var f = File.OpenRead(Path.Combine(AppContext.BaseDirectory, fixture + ".json.gz"));
                            using var z = new GZipStream(f, CompressionMode.Decompress);
                            lines[fixture] = stored = JsonDocument.Parse(z);
                        }
                        line = stored.RootElement.GetProperty("races").EnumerateArray().First(r => r.GetProperty("id").GetString() == source)
                            .GetProperty("line").EnumerateArray().Select(RouteCompilerTests.Decode).ToArray();
                    }
                    var compiled = circuit.Compiler.Compile(line);
                    Assert.True(compiled.Ok, id);
                    var car = new CarSimulation(compiled.Route, circuit.Track, circuit.Queries, v.GetProperty("laps").GetInt32());
                    var input = v.GetProperty("input").Deserialize<RacerCheckpoint>(G.Options);
                    var output = v.GetProperty("output").Deserialize<RacerCheckpoint>(G.Options);
                    car.Restore(input);
                    double now = input.State.Tick * VehicleRules.Dt;
                    Assert.True(!input.State.Finished && now >= input.State.RecoveringUntil && !input.State.RecoveryWaiting, id + " enabled");
                    for (int pass = 0; pass < SingleCarRace.ContactPasses; pass++) car.ApplyContactPass(0, 0, 0, 0);
                    var differences = SnapshotDiff.Compare(new RaceSnapshot { Cars = new[] { output } }, new RaceSnapshot { Cars = new[] { car.Checkpoint() } });
                    Assert.True(differences.Count == 0, id + ": " + string.Join("; ", differences.Take(6)));
                    if (!Same(input.State.Position.X, output.State.Position.X) || !Same(input.State.Position.Z, output.State.Position.Z)) moved++;
                    count++;
                }
            }
            finally
            {
                foreach (var d in lines.Values) d.Dispose();
            }
            Assert.Equal((35, 28), (count, moved));
        }

        private static bool Same(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);

        internal static string Report(string id, Divergence d) => d == null ? id + ": every tick matches" :
            $"{id}: first divergence at tick {d.Tick.ToString(CultureInfo.InvariantCulture)} (expected {d.Expected}, actual {d.Actual})";
    }
}
