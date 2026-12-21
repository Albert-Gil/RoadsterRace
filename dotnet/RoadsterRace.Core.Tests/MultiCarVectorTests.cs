using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using Xunit;
using Xunit.Abstractions;
using static RoadsterRace.Core.Determinism.SharedMath;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;
using M = RoadsterRace.Core.Tests.MultiCarReplayTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2b.2-.3: the multi-car vectors of multi-car.mjs (the Q146 TypeScript twin) beyond the corpus races: the grid
    // allocation (corpus, identical and narrowed-gate line sets, including the staggered fallback and its error), the
    // starting ghost (a pair seeded at tick 180 and a pair first touching in substep 0 of tick 180), the contact functions
    // and, for every multi-car corpus race, the ordered resolved pairs, contact events and solver counts. All bit for bit.
    public sealed class MultiCarVectorTests
    {
        private readonly ITestOutputHelper output;
        public MultiCarVectorTests(ITestOutputHelper output) => this.output = output;

        private static JsonDocument Vectors()
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "multi-car.json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            return JsonDocument.Parse(gzip);
        }

        private static double Number(JsonElement v) => JsonSerializer.Deserialize<double>(v.GetRawText(), G.Options);
        private static bool Same(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
        private static string Bits(double v) => v.ToString("R", CultureInfo.InvariantCulture);

        private sealed class Lines
        {
            private readonly Dictionary<string, G.Circuit> circuits;
            private readonly Dictionary<string, CompiledRoute[]> routes = new Dictionary<string, CompiledRoute[]>();
            private readonly Dictionary<string, string> circuitOf = new Dictionary<string, string>();
            public Lines(Dictionary<string, G.Circuit> circuits) => this.circuits = circuits;

            public string Circuit(string race)
            {
                if (!circuitOf.TryGetValue(race, out var id)) circuitOf[race] = id = M.Load(race).Circuit;
                return id;
            }

            public CompiledRoute[] Of(string race)
            {
                if (routes.TryGetValue(race, out var cached)) return cached;
                var r = M.Load(race);
                var circuit = circuits[r.Circuit];
                return routes[race] = r.Lines.Select((line, seat) =>
                {
                    var compiled = circuit.Compiler.Compile(line);
                    Assert.True(compiled.Ok, $"{race} seat {seat}");
                    return compiled.Route;
                }).ToArray();
            }
        }

        private static readonly MethodInfo SetGateWidth = typeof(StartFinishGate).GetProperty(nameof(StartFinishGate.Width)).GetSetMethod(true);

        [Fact]
        public void AllocatesEveryGridLikeTypeScript()
        {
            using var doc = Vectors();
            var circuits = G.Circuits();
            var lines = new Lines(circuits);
            int placed = 0, errors = 0, staggered = 0;
            foreach (var entry in doc.RootElement.GetProperty("grid").EnumerateArray())
            {
                string race = entry.GetProperty("race").GetString();
                var circuit = circuits[lines.Circuit(race)];
                var all = lines.Of(race);
                var routes = entry.GetProperty("seats").EnumerateArray().Select(s => all[s.GetInt32()]).ToArray();
                int rotation = entry.GetProperty("rotation").GetInt32();
                string id = $"{race} {entry.GetProperty("kind").GetString()} seats {routes.Length} rotation {rotation}";
                var gate = circuit.Track.StartFinish;
                double width = gate.Width;
                // A narrowed gate ({ ...track, startFinish: { ...gate, width } } in TypeScript), set on this test's own track.
                if (entry.TryGetProperty("width", out var narrow)) SetGateWidth.Invoke(gate, new object[] { Number(narrow) });
                try
                {
                    if (entry.TryGetProperty("error", out var error))
                    {
                        var thrown = Assert.Throws<InvalidOperationException>(() => StartingGrid.Allocate(circuit.Track, circuit.Queries, routes, rotation));
                        Assert.Equal(error.GetString(), thrown.Message);
                        errors++;
                        continue;
                    }
                    var poses = StartingGrid.Allocate(circuit.Track, circuit.Queries, routes, rotation);
                    var expected = entry.GetProperty("poses");
                    Assert.Equal(expected.GetArrayLength(), poses.Length);
                    for (int i = 0; i < poses.Length; i++)
                        Assert.True(Same(Number(expected[i][0]), poses[i].X) && Same(Number(expected[i][1]), poses[i].Z) &&
                            Same(Number(expected[i][2]), poses[i].Heading), $"{id} seat {i}");
                    placed++;
                    if (entry.TryGetProperty("width", out _)) staggered++;
                }
                finally { SetGateWidth.Invoke(gate, new object[] { width }); }
            }
            output.WriteLine($"{placed} grids placed ({staggered} staggered on a narrowed gate), {errors} with no safe space");
            Assert.Equal((382, 40, 70), (placed, staggered, errors));
        }

        [Fact]
        public void MatchesTheStartingGhostRaces()
        {
            using var doc = Vectors();
            var circuits = G.Circuits();
            var lines = new Lines(circuits);
            int races = 0;
            foreach (var g in doc.RootElement.GetProperty("ghost").EnumerateArray())
            {
                string id = g.GetProperty("id").GetString(), kind = g.GetProperty("kind").GetString();
                var circuit = circuits[g.GetProperty("circuit").GetString()];
                var race = new LocalRace(lines.Of(g.GetProperty("race").GetString()), circuit.Track, circuit.Queries, 1, 0);
                var a = race.Cars[0];
                var b = race.Cars[1];
                if (kind == "held")
                {
                    b.State.Position = a.State.Position;
                    b.State.Heading = a.State.Heading;
                    a.SetPaceLimit(0);
                    b.SetPaceLimit(0);
                }
                else b.SetPaceLimit(0);
                var placed = g.GetProperty("placed");
                for (int i = 0; i < placed.GetArrayLength(); i++)
                {
                    var c = race.Cars[i];
                    Assert.True(Same(Number(placed[i][0]), c.State.Position.X) && Same(Number(placed[i][1]), c.State.Position.Z) &&
                        Same(Number(placed[i][2]), c.State.Heading) && (Number(placed[i][3]) == 1) == c.GridPending, $"{id} placed seat {i}");
                }
                double share = kind == "edge" ? Number(g.GetProperty("share")) : 0;
                var injected = g.GetProperty("inject");
                string hashes = g.GetProperty("hashes").GetString();
                var counters = new ContactCounters { AcceptedPairs = new List<string>() };
                race.Counters = counters;
                double? seededAt = null;
                Assert.Equal(hashes.Substring(0, 16), race.Hash());
                while (!race.Finished && race.Tick < 420)
                {
                    if (race.Tick == 240) { a.SetPaceLimit(double.PositiveInfinity); b.SetPaceLimit(double.PositiveInfinity); }
                    if (kind == "edge" && race.Tick == 180)
                    {
                        // The second car, at rest and aligned, just ahead of the first by part of its substep move.
                        var s = a.State;
                        double move = Hypot(s.Velocity.X, s.Velocity.Z) * VehicleRules.Dt / 2, ahead = circuit.Track.CarLength + move * share;
                        double x = s.Position.X + Sin(s.Heading) * ahead, z = s.Position.Z + Cos(s.Heading) * ahead;
                        var stored = injected[0];
                        Assert.True(Same(Number(stored[2]), x) && Same(Number(stored[3]), z) && Same(Number(stored[4]), s.Heading), id + " injected pose");
                        b.State.Position = new StatePoint { X = x, Z = z };
                        b.State.Heading = s.Heading;
                        b.State.Velocity = new StatePoint { X = 0, Z = 0 };
                        b.State.Speed = 0;
                        b.GridPending = false;
                    }
                    double tick = race.Tick;
                    race.Step();
                    race.DrainEvents();
                    if (seededAt == null && race.Contacts.GhostPairs != null && race.Contacts.GhostPairs.Contains("0:1")) seededAt = tick;
                    int index = (int)race.Tick;
                    Assert.True(hashes.Substring(index * 16, 16) == race.Hash(), $"{id}: first divergence at tick {index}");
                }
                Assert.Equal(g.GetProperty("ticks").GetDouble(), race.Tick);
                if (kind == "held") Assert.Equal(180, seededAt);
                else
                {
                    Assert.Null(seededAt);
                    Assert.Equal("3:0:0:1", counters.AcceptedPairs[0]);
                }
                races++;
            }
            Assert.Equal(20, races);
        }

        private static ContactBody Body(JsonElement f) => new ContactBody(Number(f[0]), Number(f[1]), Number(f[2]), Number(f[3]), Number(f[4]),
            Number(f[5]), Number(f[6]) == 1 ? "airborne" : "grounded");

        private static void Expect(JsonElement expected, double[] actual, string id)
        {
            Assert.Equal(expected.GetArrayLength(), actual.Length);
            for (int i = 0; i < actual.Length; i++)
                Assert.True(Same(Number(expected[i]), actual[i]), $"{id}[{i}]: expected {Bits(Number(expected[i]))}, actual {Bits(actual[i])}");
        }

        [Fact]
        public void MatchesTheContactFunctions()
        {
            using var doc = Vectors();
            var circuits = G.Circuits();
            int count = 0, contacts = 0, sweeps = 0;
            foreach (var p in doc.RootElement.GetProperty("pairs").EnumerateArray())
            {
                var circuit = circuits[p.GetProperty("circuit").GetString()];
                var a = Body(p.GetProperty("a"));
                var b = Body(p.GetProperty("b"));
                string id = $"{circuit.Track.Id} pair {count}";
                var contact = VehicleContact.Contact(a, b, circuit.Track, circuit.Queries);
                var expected = p.GetProperty("contact");
                if (expected.ValueKind == JsonValueKind.Null) Assert.False(contact.HasValue, id + " contact");
                else
                {
                    Assert.True(contact.HasValue, id + " contact");
                    var c = contact.Value;
                    Expect(expected, new[] { c.NormalX, c.NormalZ, c.Depth, c.PointX, c.PointZ }, id + " contact");
                    var ia = a;
                    var ib = b;
                    double impulse = VehicleContact.Impulse(ref ia, ref ib, c.NormalX, c.NormalZ);
                    Expect(p.GetProperty("impulse"), new[] { impulse, ia.VX, ia.VZ, ib.VX, ib.VZ }, id + " impulse");
                    contacts++;
                }
                var sweep = VehicleContact.Swept(Body(p.GetProperty("a0")), a, Body(p.GetProperty("b0")), b, circuit.Track, circuit.Queries);
                expected = p.GetProperty("sweep");
                if (expected.ValueKind == JsonValueKind.Null) Assert.False(sweep.HasValue, id + " sweep");
                else
                {
                    Assert.True(sweep.HasValue, id + " sweep");
                    var s = sweep.Value;
                    Expect(expected, new[] { s.Contact.NormalX, s.Contact.NormalZ, s.Contact.Depth, s.Contact.PointX, s.Contact.PointZ, s.T, s.AX, s.AZ, s.BX, s.BZ }, id + " sweep");
                    sweeps++;
                }
                count++;
            }
            output.WriteLine($"{count} pairs, {contacts} contacts with impulses, {sweeps} swept contacts");
            Assert.Equal((2040, 702, 946), (count, contacts, sweeps));
        }

        [Fact]
        public void MatchesEveryResolvedPairAndContactEventOfTheCorpusRaces()
        {
            using var doc = Vectors();
            var circuits = G.Circuits();
            long accepted = 0, events = 0;
            foreach (var v in doc.RootElement.GetProperty("races").EnumerateArray())
            {
                string id = v.GetProperty("id").GetString();
                var r = M.Load(id);
                var race = M.Build(r, circuits);
                var counters = new ContactCounters { AcceptedPairs = new List<string>() };
                race.Counters = counters;
                var result = FirstDivergence.ReplayFullRace(race, r.Hashes, r.Presses, r.Ticks);
                Assert.True(result.Matches, result.Incomplete ?? RaceReplayTests.Report(id, result.Divergence));
                var pairs = v.GetProperty("accepted");
                Assert.Equal(pairs.GetArrayLength(), counters.AcceptedPairs.Count);
                for (int i = 0; i < counters.AcceptedPairs.Count; i++)
                {
                    var parts = counters.AcceptedPairs[i].Split(':');
                    var e = pairs[i];
                    Assert.True(Same(Number(e[0]), double.Parse(parts[0], CultureInfo.InvariantCulture)) && parts[1] == e[1].GetInt32().ToString(CultureInfo.InvariantCulture) &&
                        parts[2] == e[2].GetInt32().ToString(CultureInfo.InvariantCulture) && parts[3] == e[3].GetInt32().ToString(CultureInfo.InvariantCulture),
                        $"{id} resolved pair {i}: expected {e.GetRawText()}, actual {counters.AcceptedPairs[i]}");
                }
                var contactEvents = result.PlayerEvents.Where(e => e.Event.Type == "car-impact" || e.Event.Type == "scrape").ToList();
                var stored = v.GetProperty("events");
                Assert.Equal(stored.GetArrayLength(), contactEvents.Count);
                for (int i = 0; i < contactEvents.Count; i++)
                {
                    var e = contactEvents[i];
                    var s = stored[i];
                    string label = $"{id} event {i}";
                    Assert.Equal(s[0].GetInt32() == 1 ? "car-impact" : "scrape", e.Event.Type);
                    Assert.Equal((s[1].GetInt32(), s[2].GetInt32()), (e.Player, e.OtherPlayer.Value));
                    Assert.True(Same(Number(s[3]), e.Event.Time) && Same(Number(s[4]), e.Event.Intensity.Value), label + " time and intensity");
                    if (s[5].ValueKind == JsonValueKind.Null) Assert.False(e.Event.Point.HasValue, label);
                    else Assert.True(Same(Number(s[5]), e.Event.Point.Value.X) && Same(Number(s[6]), e.Event.Point.Value.Z), label + " point");
                }
                var c = v.GetProperty("counters");
                Assert.Equal(
                    (c.GetProperty("occupancyTests").GetInt64(), c.GetProperty("eligiblePairs").GetInt64(), c.GetProperty("broadRejects").GetInt64(),
                     c.GetProperty("sweptTests").GetInt64(), c.GetProperty("narrowTests").GetInt64(), c.GetProperty("accepted").GetInt64()),
                    (counters.OccupancyTests, counters.EligiblePairs, counters.BroadRejects, counters.SweptTests, counters.NarrowTests, counters.Accepted));
                accepted += counters.Accepted;
                events += contactEvents.Count;
            }
            output.WriteLine($"{accepted} resolved pairs, {events} contact events");
            Assert.Equal((12642L, 946L), (accepted, events));
        }

        [Fact]
        public void TheAllPairsReferenceRacesTheSameAsTheBoxes()
        {
            // BROAD_PHASE 'boxes' only skips pairs whose swept and narrow tests would both return null: the all-pairs
            // reference replays the six-car corpus races tick for tick.
            var circuits = G.Circuits();
            int raced = 0;
            foreach (string id in M.Races().Where(id => id.EndsWith("-6p-1l", StringComparison.Ordinal)))
            {
                var r = M.Load(id);
                var race = M.Build(r, circuits);
                race.BroadPhase = BroadPhase.AllPairs;
                var result = FirstDivergence.ReplayFullRace(race, r.Hashes, r.Presses, r.Ticks);
                Assert.True(result.Matches, result.Incomplete ?? RaceReplayTests.Report(id, result.Divergence));
                raced++;
            }
            Assert.Equal(10, raced);
        }
    }
}
