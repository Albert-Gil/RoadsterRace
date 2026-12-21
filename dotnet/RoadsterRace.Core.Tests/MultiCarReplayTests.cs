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
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2b.4: the multi-car fixed step (LocalRace: grid allocation, the starting ghost, recovery occupancy, swept car
    // contacts, impulses and scrapes) against every tick hash of the 36 multi-car corpus-2 races (fixtures/net/corpus-u2,
    // contact v3, Q173 A), from their stored lines and presses only. Each race must end at its recorded tick with every
    // car finished, match its stored snapshots field by field, every finish time bit for bit and its event counts.
    public sealed class MultiCarReplayTests
    {
        private readonly ITestOutputHelper output;
        public MultiCarReplayTests(ITestOutputHelper output) => this.output = output;

        internal sealed class Recorded
        {
            public string Id, Circuit, Hashes;
            public int Laps, GridRotation, Contact;
            public double Ticks;
            public List<DrawSample[]> Lines = new List<DrawSample[]>();
            public List<RecordedPress> Presses = new List<RecordedPress>();
            public List<(double Tick, RaceSnapshot State)> Snapshots = new List<(double, RaceSnapshot)>();
            public double?[] FinishTimes;
            public int Contacts, Recoveries, HazardCrashes, Hops, Thrusts;
        }

        internal static string[] Races()
        {
            using var index = JsonDocument.Parse(RouteCompilerTests.Read("corpus-u2", "index.json"));
            return index.RootElement.GetProperty("list").EnumerateArray()
                .Where(e => e.GetProperty("seats").GetInt32() > 1).Select(e => e.GetProperty("id").GetString()).ToArray();
        }

        internal static Recorded Load(string id)
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "corpus-u2", id + ".json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            var root = doc.RootElement;
            var versions = root.GetProperty("versions");
            var r = new Recorded
            {
                Id = root.GetProperty("id").GetString(), Circuit = root.GetProperty("circuit").GetString(),
                Hashes = root.GetProperty("hashes").GetString(), Laps = root.GetProperty("laps").GetInt32(),
                GridRotation = root.GetProperty("gridRotation").GetInt32(), Ticks = root.GetProperty("ticks").GetDouble(),
                Contact = versions.GetProperty("contact").GetInt32(),
            };
            Assert.Equal(VehicleRules.Version, versions.GetProperty("rules").GetInt32());
            Assert.Equal(StateHash.Version, versions.GetProperty("stateHash").GetInt32());
            double? Optional(JsonElement e, string name) =>
                e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetDouble() : (double?)null;
            foreach (var line in root.GetProperty("lines").EnumerateArray())
                r.Lines.Add(line.EnumerateArray().Select(e => new DrawSample(new TrackPoint(e.GetProperty("x").GetDouble(),
                    e.GetProperty("z").GetDouble(), Optional(e, "y"),
                    e.TryGetProperty("sectionId", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null,
                    Optional(e, "courseProgress")), e.GetProperty("time").GetDouble())).ToArray());
            foreach (var p in root.GetProperty("presses").EnumerateArray())
                r.Presses.Add(new RecordedPress(p.GetProperty("tick").GetDouble(), p.GetProperty("ability").GetString(), p.GetProperty("seat").GetInt32()));
            foreach (var s in root.GetProperty("snapshots").EnumerateArray())
                r.Snapshots.Add((s.GetProperty("tick").GetDouble(), RaceReplayTests.DecodeSnapshot(s.GetProperty("state"))));
            var summary = root.GetProperty("summary");
            r.FinishTimes = summary.GetProperty("finishTimes").EnumerateArray()
                .Select(f => f.ValueKind == JsonValueKind.Null ? (double?)null : f.GetDouble()).ToArray();
            r.Contacts = summary.GetProperty("contacts").GetInt32();
            r.Recoveries = summary.GetProperty("recoveries").GetInt32();
            r.HazardCrashes = summary.GetProperty("hazardCrashes").GetInt32();
            r.Hops = summary.GetProperty("hops").GetInt32();
            r.Thrusts = summary.GetProperty("thrusts").GetInt32();
            Assert.Equal(16 * (r.Ticks + 1), r.Hashes.Length);
            return r;
        }

        internal static LocalRace Build(Recorded r, Dictionary<string, G.Circuit> circuits)
        {
            var circuit = circuits[r.Circuit];
            var routes = r.Lines.Select((line, seat) =>
            {
                var compiled = circuit.Compiler.Compile(line);
                Assert.True(compiled.Ok, $"{r.Id} seat {seat} {compiled.Message}");
                return compiled.Route;
            }).ToArray();
            return new LocalRace(routes, circuit.Track, circuit.Queries, r.Laps, r.GridRotation);
        }

        [Fact]
        public void MatchesEveryTickHashOfTheThirtySixMultiCarCorpusRaces()
        {
            var circuits = G.Circuits();
            var ids = Races();
            double totalTicks = 0;
            int contacts = 0, recoveries = 0, hazardCrashes = 0, hops = 0, thrusts = 0, cars = 0;
            var failures = new List<string>();
            var total = new ContactCounters();
            foreach (string id in ids)
            {
                var r = Load(id);
                Assert.Equal(ContactRules.Version, r.Contact);
                var race = Build(r, circuits);
                race.Counters = new ContactCounters();
                var result = FirstDivergence.ReplayFullRace(race, r.Hashes, r.Presses, r.Ticks);
                if (!result.Matches) { failures.Add(result.Incomplete ?? RaceReplayTests.Report(id, result.Divergence)); continue; }
                for (int seat = 0; seat < race.Cars.Count; seat++)
                {
                    double? expected = r.FinishTimes[seat], actual = race.Cars[seat].State.FinishTime;
                    Assert.True(expected.HasValue && actual.HasValue &&
                        BitConverter.DoubleToInt64Bits(expected.Value) == BitConverter.DoubleToInt64Bits(actual.Value), $"{id} seat {seat} finish time");
                }
                int Count(string type) => result.Events.Count(e => e.Type == type);
                int crashes = result.Events.Count(e => e.Type == "recovery" && (e.Penalty ?? 0) > 0);
                Assert.Equal((r.Contacts, r.Recoveries, r.HazardCrashes, r.Hops, r.Thrusts),
                    (Count("car-impact"), Count("recovery"), crashes, Count("hop"), Count("thrust")));
                Assert.Equal(r.Laps * race.Cars.Count, Count("finish") + Count("lap"));
                Assert.Equal(r.Contacts, race.Contacts.Count);
                totalTicks += r.Ticks;
                cars += race.Cars.Count;
                contacts += Count("car-impact"); recoveries += Count("recovery"); hops += Count("hop"); thrusts += Count("thrust");
                hazardCrashes += crashes;
                var k = race.Counters;
                total.Accepted += k.Accepted; total.SweptOnly += k.SweptOnly; total.RecoveryWaits += k.RecoveryWaits;
                total.GhostSeeded += k.GhostSeeded; total.GhostSkips += k.GhostSkips; total.BroadRejects += k.BroadRejects;
                total.EligiblePairs += k.EligiblePairs; total.OccupancyTests += k.OccupancyTests;
                output.WriteLine($"{id}: {r.Ticks} ticks, {Count("car-impact")} impacts, {Count("scrape")} scrapes, {Count("recovery")} recoveries");
            }
            Assert.True(failures.Count == 0, string.Join("\n", failures));
            Assert.Equal(36, ids.Length);
            output.WriteLine($"solver: {total.Accepted} resolved pair contacts ({total.SweptOnly} swept only), {total.GhostSeeded} ghost pairs " +
                $"seeded, {total.GhostSkips} ghost skips, {total.RecoveryWaits} recovery waits ({total.OccupancyTests} occupancy tests), " +
                $"{total.EligiblePairs} eligible pairs ({total.BroadRejects} rejected by boxes)");
            output.WriteLine($"{ids.Length} races, {cars} cars, {totalTicks} ticks, {contacts} impacts, {recoveries} recoveries, " +
                $"{hazardCrashes} hazard crashes, {hops} Hops, {thrusts} Thrusts");
        }

        [Fact]
        public void MatchesEveryStoredMultiCarSnapshotFieldByField()
        {
            var circuits = G.Circuits();
            int compared = 0;
            foreach (string id in Races())
            {
                var r = Load(id);
                var race = Build(r, circuits);
                var presses = r.Presses.ToLookup(p => p.Tick);
                foreach (var (tick, stored) in r.Snapshots)
                {
                    while (!race.Finished && race.Tick < tick)
                    {
                        foreach (var p in presses[race.Tick]) { if (p.Ability == "hop") race.PressHop(p.Seat); else race.PressThrust(p.Seat); }
                        race.Step();
                    }
                    Assert.Equal(tick, race.Tick);
                    var differences = SnapshotDiff.Compare(stored, race.Snapshot());
                    Assert.True(differences.Count == 0, $"{id} tick {tick}: " + string.Join("; ", differences.Take(8)));
                    compared++;
                }
            }
            output.WriteLine($"{compared} snapshots");
        }
    }
}
