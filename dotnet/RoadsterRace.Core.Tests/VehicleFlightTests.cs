using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2a.7: Hop, Thrust, flight, gravity and authored jumps against every recorded substep (vehicle-flight.mjs).
    // The 18 substeps that recover the car carry no digest here: VehicleRecoveryTests (NET-02.2a.8) checks them.
    // Owner decision 2026-12-20: the gate checks every substep, as NET-02.2a.6 did; per-tick hashes stay with NET-02.2a.
    public sealed class VehicleFlightTests
    {
        private readonly ITestOutputHelper output;
        public VehicleFlightTests(ITestOutputHelper output) => this.output = output;

        private static JsonDocument Vectors()
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "vehicle-flight.json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            return JsonDocument.Parse(gzip);
        }

        private sealed class Totals
        {
            public int Races, Steps, Digests, Recoveries, Airborne;
            public readonly Dictionary<string, int> PerRace = new Dictionary<string, int>();
            // Flight branches observed in the C# port's own state transitions (NET-02.2a.7 review F2): launches
            // (grounded to airborne), corridor entries (an airborne car acquiring an authored jump) and landings, each
            // keyed by flight origin and crossing.
            public readonly SortedDictionary<string, int> Launches = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> Entries = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> Landings = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> Events = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> Outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public void Count(SortedDictionary<string, int> map, string key) => map[key] = map.TryGetValue(key, out var n) ? n + 1 : 1;
        }

        private static double? OptionalNumber(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetDouble() : (double?)null;

        internal static string OptionalString(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        // Every field an event carries in TypeScript, and none it does not.
        internal static void SameEvent(JsonElement expected, VehicleEvent actual, string label)
        {
            Assert.True(expected.GetProperty("type").GetString() == actual.Type, label + " type");
            Assert.True(expected.GetProperty("time").GetDouble() == actual.Time, label + " time");
            Assert.True(OptionalNumber(expected, "intensity") == actual.Intensity, label + " intensity");
            Assert.True(OptionalString(expected, "crossingId") == actual.CrossingId, label + " crossingId");
            Assert.True(OptionalString(expected, "flightOrigin") == actual.FlightOrigin, label + " flightOrigin");
            Assert.True(OptionalNumber(expected, "penalty") == actual.Penalty, label + " penalty");
            if (!expected.TryGetProperty("point", out var point)) { Assert.True(actual.Point == null, label + " point"); return; }
            var p = actual.Point ?? throw new Xunit.Sdk.XunitException(label + " point missing");
            Assert.True(point.GetProperty("x").GetDouble() == p.X && point.GetProperty("z").GetDouble() == p.Z, label + " point");
            Assert.True(OptionalNumber(point, "y") == p.Y, label + " point.y");
            Assert.True(OptionalNumber(point, "courseProgress") == p.CourseProgress, label + " point.courseProgress");
            Assert.True(OptionalString(point, "sectionId") == p.SectionId, label + " point.sectionId");
        }

        private Totals Replay(Func<string, RacerCheckpoint, bool> corrupt = null)
        {
            var circuits = G.Circuits();
            using var doc = Vectors();
            var root = doc.RootElement;
            Assert.Equal(VehicleRules.Version, root.GetProperty("rules").GetInt32());
            var excluded = root.GetProperty("excluded").EnumerateObject().ToDictionary(e => e.Name, e => e.Value.Clone());
            var totals = new Totals();
            foreach (var race in root.GetProperty("races").EnumerateArray())
            {
                string id = race.GetProperty("id").GetString();
                var circuit = circuits[race.GetProperty("circuit").GetString()];
                var line = race.GetProperty("source").GetString() == "corpus" ? G.CorpusLine(id) :
                    race.GetProperty("line").EnumerateArray().Select(RouteCompilerTests.Decode).ToArray();
                var compiled = circuit.Compiler.Compile(line);
                Assert.True(compiled.Ok, id + " " + compiled.Message);
                Assert.True(RouteCompilerTests.Fingerprint(compiled) == race.GetProperty("route").GetString(), id + " route");
                var car = new CarSimulation(compiled.Route, circuit.Track, circuit.Queries);
                var current = new JsonObject();
                int index = 0, airborne = 0;
                var launches = new List<string>();
                var entries = new List<string>();
                var landings = new List<string>();
                foreach (var step in race.GetProperty("steps").EnumerateArray())
                {
                    double tick = step[0].GetDouble(), sub = step[1].GetDouble();
                    string label = $"{id} tick {tick} substep {sub}";
                    foreach (var change in step[2].EnumerateObject()) G.Set(current, change.Name, JsonNode.Parse(change.Value.GetRawText()));
                    var input = current.Deserialize<RacerCheckpoint>(G.Options);
                    foreach (var path in excluded.Keys)
                    {
                        var (owner, property) = G.Field(input, path);
                        property.SetValue(owner, G.Sentinel(property.PropertyType, property.GetValue(owner)));
                    }
                    if (corrupt != null && corrupt(id, input))
                        input.State.VerticalVelocity = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(input.State.VerticalVelocity) ^ 1);
                    string movement = input.State.Movement, activeJump = input.State.ActiveJump;
                    car.Restore(input);
                    double dt = VehicleRules.Dt / 2, now = tick * VehicleRules.Dt + sub * dt;
                    index++;
                    totals.Steps++;
                    if (step[3].ValueKind == JsonValueKind.Null)
                    {
                        // TypeScript recovers the car in this call, so the vectors hold no digest: NET-02.2a.8 ported recovery,
                        // and vehicle-recovery.json.gz checks this very substep (VehicleRecoveryTests). Here the port must
                        // recover too. The next input is a change from this one.
                        Assert.Null(car.Integrate(dt, now));
                        Assert.Contains(car.Events, e => e.Type == "recovery");
                        totals.Recoveries++;
                        continue;
                    }
                    var returned = car.Integrate(dt, now);
                    var result = car.Checkpoint();
                    var state = result.State;
                    if (movement == "airborne" || state.Movement == "airborne") airborne++;
                    if (movement == "grounded" && state.Movement == "airborne") launches.Add(state.FlightOrigin + ":" + (state.ActiveJump ?? "-"));
                    if (movement == "airborne" && activeJump == null && state.Movement == "airborne" && state.ActiveJump != null)
                        entries.Add(state.FlightOrigin + ":" + state.ActiveJump);
                    foreach (var landing in car.Events.Where(e => e.Type == "landing")) landings.Add((landing.FlightOrigin ?? "?") + ":" + (landing.CrossingId ?? "-"));
                    foreach (var path in excluded.Keys)
                    {
                        var (owner, property) = G.Field(input, path);
                        var (resultOwner, _) = G.Field(result, path);
                        Assert.True(G.SameSentinel(property.GetValue(owner), property.GetValue(resultOwner)), label + " changed excluded " + path);
                    }
                    current = JsonSerializer.SerializeToNode(result, G.Options).AsObject();
                    var masked = JsonSerializer.SerializeToNode(result, G.Options).AsObject();
                    foreach (var (path, value) in excluded) G.Set(masked, path, JsonNode.Parse(value.GetRawText()));
                    var snapshot = new RaceSnapshot
                    {
                        Tick = tick * 2 + sub,
                        Contacts = new ContactState { Count = 0 },
                        Cars = new[] { masked.Deserialize<RacerCheckpoint>(G.Options) },
                    };
                    if (returned?.CourseProgress is double progress) snapshot.Contacts.LastImpact["returned.courseProgress"] = progress;
                    if (returned?.Y is double y) snapshot.Contacts.LastImpact["returned.y"] = y;
                    Assert.True(StateHash.ComputeHex(snapshot) == step[3].GetString(), label + " digest");
                    totals.Digests++;

                    var events = step.GetArrayLength() > 4 && step[4].ValueKind == JsonValueKind.Array ?
                        step[4].EnumerateArray().ToArray() : Array.Empty<JsonElement>();
                    Assert.True(events.Length == car.Events.Count, label + " events");
                    for (int e = 0; e < events.Length; e++)
                    {
                        SameEvent(events[e], car.Events[e], label + " event " + e);
                        totals.Count(totals.Events, car.Events[e].Type);
                    }
                    var outcomes = step.GetArrayLength() > 5 && step[5].ValueKind == JsonValueKind.Object ? step[5] : default;
                    foreach (var ability in new[] { "thrust", "hop" })
                    {
                        string expected = outcomes.ValueKind == JsonValueKind.Object ? OptionalString(outcomes, ability) : null;
                        string actual = car.TakeOutcome(ability);
                        Assert.True(expected == actual, $"{label} {ability} outcome {actual}, expected {expected}");
                        if (actual != null) totals.Count(totals.Outcomes, ability + ":" + actual);
                    }
                }
                // The generator's per-race statistics must describe what the port actually did.
                var stats = race.GetProperty("stats");
                Assert.True(stats.GetProperty("airborne").GetInt32() == airborne, id + " airborne substeps");
                foreach (var (name, observed) in new[] { ("launches", launches), ("entries", entries), ("landings", landings) })
                    Assert.True(stats.GetProperty(name).EnumerateArray().Select(e => e.GetString()).SequenceEqual(observed), id + " " + name);
                totals.Airborne += airborne;
                foreach (var l in launches) totals.Count(totals.Launches, l);
                foreach (var e in entries) totals.Count(totals.Entries, e);
                foreach (var l in landings) totals.Count(totals.Landings, l);
                totals.PerRace[id] = index;
                totals.Races++;
            }
            return totals;
        }

        // Every recorded race and its substep count are pinned (NET-02.2a.6 review F1), so a dropped or truncated trace fails.
        // NET-02.2a.7 review F1: each obstacle lane has a "hop" race whose Hop clears its obstacle and a "hopmiss" race whose
        // Hop hits it (vehicle-flight.mjs selects and pins both).
        private static readonly Dictionary<string, int> ExpectedSteps = new Dictionary<string, int>
        {
            ["canyon-south-rim-1p-1l"] = 1308,
            ["canyon-south-rim-barrier"] = 229,
            ["canyon-south-rim-fall"] = 227,
            ["canyon-south-rim-hop-juniper-saddle"] = 4775,
            ["canyon-south-rim-hop-redwall-traverse"] = 4748,
            ["canyon-south-rim-hopmiss-juniper-saddle"] = 300,
            ["canyon-south-rim-hopmiss-redwall-traverse"] = 322,
            ["canyon-south-rim-jump-south-rim-crossing"] = 4994,
            ["capitan-yosemite-1p-1l"] = 1099,
            ["capitan-yosemite-barrier"] = 263,
            ["capitan-yosemite-fall"] = 272,
            ["capitan-yosemite-hop-ranger-timber-trail"] = 3990,
            ["capitan-yosemite-hopmiss-ranger-timber-trail"] = 308,
            ["capitan-yosemite-jump-cathedral-creek-crest"] = 4456,
            ["capitan-yosemite-jump-sentinel-creek-crest"] = 4408,
            ["capitan-yosemite-jump-valley-creek-crest"] = 4447,
            ["coastal-launch-1p-1l"] = 572,
            ["golden-gate-1p-1l"] = 876,
            ["golden-gate-hop-quayside-hop"] = 3288,
            ["golden-gate-hopmiss-quayside-hop"] = 116,
            ["la-nights-1p-1l"] = 1356,
            ["la-nights-fall"] = 42,
            ["la-nights-hop-backlot-alley"] = 4412,
            ["la-nights-hopmiss-backlot-alley"] = 122,
            ["la-nights-jump-channel-crossing"] = 4325,
            ["lax-1p-1l"] = 1691,
            ["lax-barrier"] = 180,
            ["lax-fall"] = 199,
            ["lax-hop-center-way"] = 7616,
            ["lax-hopmiss-center-way"] = 248,
            ["orbital-launchyard-1p-1l"] = 678,
            ["orbital-launchyard-hop-rocket-yard-tip-hop"] = 3545,
            ["orbital-launchyard-hop-service-hop"] = 3122,
            ["orbital-launchyard-hop-utility-wing-hop"] = 3026,
            ["orbital-launchyard-hopmiss-rocket-yard-tip-hop"] = 119,
            ["orbital-launchyard-hopmiss-service-hop"] = 118,
            ["orbital-launchyard-hopmiss-utility-wing-hop"] = 121,
            ["san-diego-fleet-1p-1l"] = 1383,
            ["san-diego-fleet-fall"] = 666,
            ["san-diego-fleet-hop-support-a-lane"] = 4526,
            ["san-diego-fleet-hop-support-b-lane"] = 4527,
            ["san-diego-fleet-jump-main"] = 4541,
            ["santa-monica-1p-1l"] = 1372,
            ["santa-monica-jump-pacific-hop"] = 3900,
            ["snowy-tahoe-1p-1l"] = 667,
            ["snowy-tahoe-barrier"] = 132,
            ["snowy-tahoe-hop-forestry-trail"] = 3313,
            ["snowy-tahoe-hopmiss-forestry-trail"] = 274,
        };

        private static string Text(SortedDictionary<string, int> map) => string.Join(", ", map.Select(e => e.Key + " " + e.Value));

        [Fact]
        public void MatchesEveryFlightSubstepUnderSharedMath()
        {
            var totals = Replay();
            output.WriteLine($"races {totals.Races}, substeps {totals.Steps}, digests {totals.Digests}, recovery stops {totals.Recoveries}");
            output.WriteLine("events " + string.Join(", ", totals.Events.Select(e => e.Key + " " + e.Value)));
            output.WriteLine("outcomes " + Text(totals.Outcomes));
            output.WriteLine($"airborne {totals.Airborne}; launches {Text(totals.Launches)}; entries {Text(totals.Entries)}; landings {Text(totals.Landings)}");
            foreach (var race in totals.PerRace.OrderBy(e => e.Key, StringComparer.Ordinal)) output.WriteLine($"[\"{race.Key}\"] = {race.Value},");
            Assert.Equal(ExpectedSteps.OrderBy(e => e.Key, StringComparer.Ordinal), totals.PerRace.OrderBy(e => e.Key, StringComparer.Ordinal));
            Assert.Equal(48, totals.Races);
            Assert.Equal(97219, totals.Steps);
            Assert.Equal(97201, totals.Digests);
            Assert.Equal(18, totals.Recoveries);
            Assert.Equal("collision 80, hop 67, landing 126, takeoff 69, thrust 134", Text(totals.Events));
            Assert.Equal("hop:fired 67, hop:recharging 22, hop:unavailable 2, thrust:fired 134, thrust:recharging 61", Text(totals.Outcomes));
            // NET-02.2a.7 review F2: the flight branches the port took, from its own transitions (the generator pins the same
            // totals and the permitted sweeps, which only TypeScript observes).
            Assert.Equal(15518, totals.Airborne);
            Assert.Equal("crest:cathedral-creek-crest 6, crest:sentinel-creek-crest 8, crest:south-rim-crossing 8, crest:valley-creek-crest 8, " +
                "fall:- 11, hop:- 65, hop:support-a-hop 1, hop:support-b-hop 1, ramp:carrier-a-crossing 4, ramp:carrier-b-crossing 4, " +
                "ramp:channel-crossing 1, ramp:destroyer-a-return 5, ramp:destroyer-b-return 5, ramp:pacific-hop 1, ramp:support-a-return 1, " +
                "ramp:support-b-return 1, ski:- 17", Text(totals.Launches));
            Assert.Equal("hop:destroyer-b-return 1, hop:valley-creek-crest 1", Text(totals.Entries));
            Assert.Equal("crest:cathedral-creek-crest 6, crest:sentinel-creek-crest 8, crest:south-rim-crossing 8, crest:valley-creek-crest 7, " +
                "hop:- 57, hop:support-a-hop 1, hop:support-b-hop 1, ramp:carrier-a-crossing 4, ramp:carrier-b-crossing 4, ramp:channel-crossing 1, " +
                "ramp:destroyer-a-return 4, ramp:destroyer-b-return 5, ramp:pacific-hop 1, ramp:support-a-return 1, ramp:support-b-return 1, ski:- 17",
                Text(totals.Landings));
        }

        [Fact]
        public void OneBitInputChangeFailsTheDigest()
        {
            // The lowest bit of the vertical velocity in the first Hop flight substep of the LA nights backlot lane race.
            var error = Assert.ThrowsAny<Exception>(() => Replay((id, input) => id == "la-nights-hop-backlot-alley" &&
                input.State.Movement == "airborne" && input.State.FlightOrigin == "hop"));
            Assert.Contains("la-nights-hop-backlot-alley tick", error.Message);
            Assert.Contains("digest", error.Message);
            output.WriteLine(error.Message);
        }
    }
}
