using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Vehicle;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2a.8: recovery, the hazard penalty hold, the second-recovery rule and the ability refill, against every
    // recorded call (vehicle-recovery.mjs). Same gate as NET-02.2a.6 and .7: every recorded substep or call matches;
    // per-tick hashes stay with NET-02.2a (the stuck-tick detection that calls Recover lives in commitMotion).
    public sealed class VehicleRecoveryTests
    {
        private readonly ITestOutputHelper output;
        public VehicleRecoveryTests(ITestOutputHelper output) => this.output = output;

        private static JsonDocument Vectors(string name)
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, name));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            return JsonDocument.Parse(gzip);
        }

        private sealed class Totals
        {
            public int Races, Steps;
            public readonly Dictionary<string, int> PerRace = new Dictionary<string, int>();
            // Observed from the C# port's own calls, not from the vectors: the kind of each recorded call, the branch
            // Recover took, the events and the press outcomes.
            public readonly SortedDictionary<string, int> Kinds = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> Branches = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> Events = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly SortedDictionary<string, int> Outcomes = new SortedDictionary<string, int>(StringComparer.Ordinal);
            public readonly HashSet<string> RecoveryCircuits = new HashSet<string>(StringComparer.Ordinal);
            // (race, tick, substep) of every "i" call, to cross-check the substeps vehicle-flight.json.gz stops at.
            public readonly HashSet<string> FlightRecoveries = new HashSet<string>(StringComparer.Ordinal);
            public void Count(SortedDictionary<string, int> map, string key) => map[key] = map.TryGetValue(key, out var n) ? n + 1 : 1;
        }

        private static string BranchName(RecoveryBranch branch) => branch switch
        {
            RecoveryBranch.Hazard => "hazard",
            RecoveryBranch.Repeat => "repeat",
            RecoveryBranch.BackAfterBlockedRepeat => "repeat-blocked",
            _ => "back",
        };

        private Totals Replay(Func<string, string, RacerCheckpoint, bool> corrupt = null)
        {
            var circuits = G.Circuits();
            using var doc = Vectors("vehicle-recovery.json.gz");
            var root = doc.RootElement;
            Assert.Equal(VehicleRules.Version, root.GetProperty("rules").GetInt32());
            var excluded = root.GetProperty("excluded").EnumerateObject().ToDictionary(e => e.Name, e => e.Value.Clone());
            var totals = new Totals();
            foreach (var race in root.GetProperty("races").EnumerateArray())
            {
                string id = race.GetProperty("id").GetString();
                string circuitId = race.GetProperty("circuit").GetString();
                var circuit = circuits[circuitId];
                var line = race.GetProperty("source").GetString() == "corpus" ? G.CorpusLine(id) :
                    race.GetProperty("line").EnumerateArray().Select(RouteCompilerTests.Decode).ToArray();
                var compiled = circuit.Compiler.Compile(line);
                Assert.True(compiled.Ok, id + " " + compiled.Message);
                Assert.True(RouteCompilerTests.Fingerprint(compiled) == race.GetProperty("route").GetString(), id + " route");
                Assert.Equal(race.GetProperty("hazards").GetInt32(), compiled.Route.Hazards?.Count ?? 0);
                var car = new CarSimulation(compiled.Route, circuit.Track, circuit.Queries);
                var current = new JsonObject();
                int index = 0;
                foreach (var step in race.GetProperty("steps").EnumerateArray())
                {
                    string kind = step[0].GetString();
                    double tick = step[1].GetDouble(), sub = step[2].GetDouble();
                    string label = $"{id} {kind} tick {tick} substep {sub}";
                    foreach (var change in step[4].EnumerateObject()) G.Set(current, change.Name, JsonNode.Parse(change.Value.GetRawText()));
                    var input = current.Deserialize<RacerCheckpoint>(G.Options);
                    foreach (var path in excluded.Keys)
                    {
                        var (owner, property) = G.Field(input, path);
                        property.SetValue(owner, G.Sentinel(property.PropertyType, property.GetValue(owner)));
                    }
                    if (corrupt != null && corrupt(id, kind, input))
                        input.State.ThrustReadyAt = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(input.State.ThrustReadyAt) ^ 1);
                    double recoveries = input.State.RecoveryCount;
                    car.Restore(input);
                    double dt = VehicleRules.Dt / 2;
                    index++;
                    totals.Steps++;
                    StatePoint? returned = null;
                    if (kind == "r") car.Recover(step[3].GetDouble());
                    else
                    {
                        Assert.True(step[3].ValueKind == JsonValueKind.Null, label + " now");
                        returned = car.Integrate(dt, tick * VehicleRules.Dt + sub * dt);
                    }
                    var result = car.Checkpoint();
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
                    Assert.True(StateHash.ComputeHex(snapshot) == step[5].GetString(), label + " digest");

                    // The port's own view of the call: a hold is an integrate call that recovers nothing and freezes the car.
                    bool recovered = result.State.RecoveryCount > recoveries;
                    Assert.True(recovered == (kind == "i" || kind == "r"), label + " recovery count");
                    // A frozen or recovered car returns no position; a direct Recover call returns nothing at all.
                    if (kind != "r") Assert.True(returned == null == (kind == "h" || kind == "i"), label + " returned");
                    string branch = step.GetArrayLength() > 8 && step[8].ValueKind == JsonValueKind.String ? step[8].GetString() : null;
                    if (recovered)
                    {
                        Assert.True(BranchName(car.LastRecoveryBranch) == branch, $"{label} branch {BranchName(car.LastRecoveryBranch)}, expected {branch}");
                        totals.Count(totals.Branches, kind + ":" + branch);
                        totals.RecoveryCircuits.Add(circuitId);
                        if (kind == "i") totals.FlightRecoveries.Add($"{id}|{tick}|{sub}");
                    }
                    else Assert.True(branch == null, label + " branch");
                    totals.Count(totals.Kinds, kind);

                    var events = step.GetArrayLength() > 6 && step[6].ValueKind == JsonValueKind.Array ?
                        step[6].EnumerateArray().ToArray() : Array.Empty<JsonElement>();
                    Assert.True(events.Length == car.Events.Count, label + " events");
                    for (int e = 0; e < events.Length; e++)
                    {
                        VehicleFlightTests.SameEvent(events[e], car.Events[e], label + " event " + e);
                        totals.Count(totals.Events, car.Events[e].Type);
                    }
                    var outcomes = step.GetArrayLength() > 7 && step[7].ValueKind == JsonValueKind.Object ? step[7] : default;
                    foreach (var ability in new[] { "thrust", "hop" })
                    {
                        string expected = outcomes.ValueKind == JsonValueKind.Object ? VehicleFlightTests.OptionalString(outcomes, ability) : null;
                        string actual = car.TakeOutcome(ability);
                        Assert.True(expected == actual, $"{label} {ability} outcome {actual}, expected {expected}");
                        if (actual != null) totals.Count(totals.Outcomes, ability + ":" + actual);
                    }
                }
                totals.PerRace[id] = index;
                totals.Races++;
            }
            return totals;
        }

        private static string Text(SortedDictionary<string, int> map) => string.Join(", ", map.Select(e => e.Key + " " + e.Value));

        // Every recorded race and its call count are pinned (as NET-02.2a.6 review F1 asked of .6), so a dropped or
        // truncated trace fails.
        private static readonly Dictionary<string, int> ExpectedSteps = new Dictionary<string, int>
        {
            ["canyon-south-rim-1p-1l"] = 152,
            ["canyon-south-rim-barrier"] = 480,
            ["canyon-south-rim-barrier-mash"] = 480,
            ["canyon-south-rim-crash"] = 514,
            ["canyon-south-rim-crash-mash"] = 514,
            ["canyon-south-rim-edge"] = 18,
            ["canyon-south-rim-fall"] = 359,
            ["canyon-south-rim-fall-mash"] = 359,
            ["canyon-south-rim-hopmiss-juniper-saddle"] = 379,
            ["canyon-south-rim-hopmiss-redwall-traverse"] = 386,
            ["canyon-south-rim-probe"] = 1041,
            ["capitan-yosemite-1p-1l"] = 345,
            ["capitan-yosemite-crash"] = 279,
            ["capitan-yosemite-crash-mash"] = 279,
            ["capitan-yosemite-edge"] = 18,
            ["capitan-yosemite-probe"] = 999,
            ["coastal-launch-crash"] = 334,
            ["coastal-launch-crash-mash"] = 334,
            ["coastal-launch-edge"] = 18,
            ["coastal-launch-probe"] = 1041,
            ["golden-gate-crash"] = 266,
            ["golden-gate-crash-mash"] = 266,
            ["golden-gate-edge"] = 18,
            ["golden-gate-probe"] = 1041,
            ["la-nights-1p-1l"] = 150,
            ["la-nights-crash"] = 248,
            ["la-nights-crash-mash"] = 248,
            ["la-nights-edge"] = 18,
            ["la-nights-fall"] = 307,
            ["la-nights-fall-mash"] = 307,
            ["la-nights-probe"] = 1041,
            ["lax-edge"] = 18,
            ["lax-fall"] = 345,
            ["lax-fall-mash"] = 345,
            ["lax-hopmiss-center-way"] = 373,
            ["lax-probe"] = 1041,
            ["orbital-launchyard-crash"] = 224,
            ["orbital-launchyard-crash-mash"] = 224,
            ["orbital-launchyard-edge"] = 18,
            ["orbital-launchyard-probe"] = 1041,
            ["san-diego-fleet-1p-1l"] = 151,
            ["san-diego-fleet-crash"] = 294,
            ["san-diego-fleet-crash-mash"] = 294,
            ["san-diego-fleet-edge"] = 36,
            ["san-diego-fleet-fall"] = 310,
            ["san-diego-fleet-fall-mash"] = 310,
            ["san-diego-fleet-probe"] = 999,
            ["santa-monica-1p-1l"] = 756,
            ["santa-monica-crash"] = 251,
            ["santa-monica-crash-mash"] = 251,
            ["santa-monica-edge"] = 18,
            ["santa-monica-probe"] = 1041,
            ["snowy-tahoe-crash"] = 291,
            ["snowy-tahoe-edge"] = 18,
            ["snowy-tahoe-probe"] = 1041,
        };

        [Fact]
        public void MatchesEveryRecoveryCallUnderSharedMath()
        {
            var totals = Replay();
            output.WriteLine($"races {totals.Races}, calls {totals.Steps}");
            output.WriteLine("kinds " + Text(totals.Kinds));
            output.WriteLine("branches " + Text(totals.Branches));
            output.WriteLine("events " + Text(totals.Events));
            output.WriteLine("outcomes " + Text(totals.Outcomes));
            output.WriteLine("circuits " + string.Join(", ", totals.RecoveryCircuits.OrderBy(c => c, StringComparer.Ordinal)));
            foreach (var race in totals.PerRace.OrderBy(e => e.Key, StringComparer.Ordinal)) output.WriteLine($"[\"{race.Key}\"] = {race.Value},");
            Assert.Equal(ExpectedSteps.OrderBy(e => e.Key, StringComparer.Ordinal), totals.PerRace.OrderBy(e => e.Key, StringComparer.Ordinal));
            Assert.Equal(55, totals.Races);
            Assert.Equal(21929, totals.Steps);
            // The branches and kinds the port itself took (the generator pins the same totals from TypeScript).
            Assert.Equal("h 18639, i 33, p 3091, r 166", Text(totals.Kinds));
            Assert.Equal("i:back 11, i:hazard 20, i:repeat 2, r:back 75, r:hazard 51, r:repeat 40", Text(totals.Branches));
            Assert.Equal("collision 15, hop 74, recovery 199, splash 18, thrust 73", Text(totals.Events));
            Assert.Equal("hop:fired 74, hop:recharging 371, hop:unavailable 6154, thrust:fired 73, thrust:recharging 371, thrust:unavailable 6130",
                Text(totals.Outcomes));
            // Every circuit has recoveries, so each one's road, support and deck handling is exercised.
            Assert.Equal("canyon-south-rim, capitan-yosemite, coastal-launch, golden-gate, la-nights, lax, orbital-launchyard, san-diego-fleet, santa-monica, snowy-tahoe",
                string.Join(", ", totals.RecoveryCircuits.OrderBy(c => c, StringComparer.Ordinal)));
        }

        [Fact]
        public void CoversEveryRecoveryTheFlightVectorsStopAt()
        {
            // vehicle-flight.json.gz records 18 substeps with a null digest: the .7 port stopped there. Each is now an "i"
            // call here, and its digest is checked by the replay.
            var totals = Replay();
            using var doc = Vectors("vehicle-flight.json.gz");
            var stops = doc.RootElement.GetProperty("races").EnumerateArray().SelectMany(r => r.GetProperty("steps").EnumerateArray()
                .Where(s => s[3].ValueKind == JsonValueKind.Null).Select(s => $"{r.GetProperty("id").GetString()}|{s[0].GetDouble()}|{s[1].GetDouble()}")).ToList();
            Assert.Equal(18, stops.Count);
            foreach (var stop in stops) Assert.True(totals.FlightRecoveries.Contains(stop), "not covered: " + stop);
        }

        [Fact]
        public void OneBitInputChangeFailsTheDigest()
        {
            // The lowest bit of the Thrust ready time in the first hold substep of the LAX probe race.
            var error = Assert.ThrowsAny<Exception>(() => Replay((id, kind, input) => id == "lax-probe" && kind == "h"));
            Assert.Contains("lax-probe h tick", error.Message);
            Assert.Contains("digest", error.Message);
            output.WriteLine(error.Message);
        }
    }
}
