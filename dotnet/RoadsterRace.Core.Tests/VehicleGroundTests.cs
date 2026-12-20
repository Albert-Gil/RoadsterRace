using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;
using RoadsterRace.Core.Vehicle;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Core.Tests
{
    // NET-02.2a.6: ground dynamics against every pure-ground substep of twenty single-car races (vehicle-ground.mjs).
    public sealed class VehicleGroundTests
    {
        private readonly ITestOutputHelper output;
        public VehicleGroundTests(ITestOutputHelper output) => this.output = output;

        internal static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            Converters = { new NumberConverter() },
        };

        internal sealed class Circuit
        {
            public TrackDefinition Track;
            public TrackQueries Queries;
            public RouteCompiler Compiler;
        }

        internal static Dictionary<string, Circuit> Circuits()
        {
            using var index = JsonDocument.Parse(RouteCompilerTests.Read("corpus-u2", "index.json"));
            var hashes = index.RootElement.GetProperty("trackChecksums").EnumerateObject()
                .ToDictionary(e => e.Name, e => e.Value.GetString());
            var catalog = TrackCatalog.Load(RouteCompilerTests.Read("tracks", "index.json"), hashes,
                file => RouteCompilerTests.Read("tracks", file));
            return catalog.Circuits.ToDictionary(c => c.Definition.Id, c => new Circuit
            {
                Track = c.Definition, Queries = new TrackQueries(c.Definition), Compiler = new RouteCompiler(c.Definition),
            });
        }

        private static JsonDocument Vectors()
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "vehicle-ground.json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            return JsonDocument.Parse(gzip);
        }

        internal static DrawSample[] CorpusLine(string id)
        {
            using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "corpus-u2", id + ".json.gz"));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            double? Optional(JsonElement e, string name) =>
                e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetDouble() : (double?)null;
            return doc.RootElement.GetProperty("lines")[0].EnumerateArray().Select(e => new DrawSample(new TrackPoint(
                e.GetProperty("x").GetDouble(), e.GetProperty("z").GetDouble(), Optional(e, "y"),
                e.TryGetProperty("sectionId", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null,
                Optional(e, "courseProgress")), e.GetProperty("time").GetDouble())).ToArray();
        }

        // "state.time" -> RaceState.Time, "lastSafeDistance" -> RacerCheckpoint.LastSafeDistance.
        internal static (object Owner, PropertyInfo Property) Field(RacerCheckpoint c, string path)
        {
            object owner = c;
            string name = path;
            if (path.StartsWith("state.", StringComparison.Ordinal)) { owner = c.State; name = path.Substring(6); }
            var property = owner.GetType().GetProperty(char.ToUpperInvariant(name[0]) + name.Substring(1))
                ?? throw new InvalidOperationException("Unknown checkpoint field " + path);
            return (owner, property);
        }

        // A value no correct ground step can read without changing the result.
        internal static object Sentinel(Type type, object current) =>
            type == typeof(double) ? double.NaN :
            // A checkpoint turns a non-finite nullable number into null (as TypeScript does), so use a finite one.
            type == typeof(double?) ? (double?)-7.5e7 :
            type == typeof(bool) ? !(bool)current :
            type == typeof(string) ? "\u0001excluded" :
            type == typeof(double[]) ? new[] { double.NaN } :
            type == typeof(LapIncidents) ? new LapIncidents { BarrierContacts = double.NaN, CarContacts = double.NaN, Recoveries = double.NaN } :
            throw new InvalidOperationException("No sentinel for " + type);

        internal static bool SameSentinel(object a, object b) => a switch
        {
            double x => b is double y && BitConverter.DoubleToInt64Bits(x) == BitConverter.DoubleToInt64Bits(y),
            double[] x => x.Length == 1 && double.IsNaN(((double[])b).Single()),
            LapIncidents => double.IsNaN(((LapIncidents)b).BarrierContacts) && double.IsNaN(((LapIncidents)b).CarContacts) &&
                double.IsNaN(((LapIncidents)b).Recoveries),
            _ => Equals(a, b),
        };

        internal static void Set(JsonObject root, string path, JsonNode value)
        {
            var parts = path.Split('.');
            var node = root;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                if (!(node[parts[i]] is JsonObject child)) node[parts[i]] = child = new JsonObject();
                node = child;
            }
            node[parts[^1]] = value;
        }

        private sealed class Totals
        {
            public int Races, Steps, Collisions, Events;
            public readonly Dictionary<string, int> PerRace = new Dictionary<string, int>();
        }

        // Review F1 (2026-12-20): every race and its full substep count are pinned, so a dropped or truncated trace fails.
        private static readonly Dictionary<string, int> ExpectedSteps = new Dictionary<string, int>
        {
            ["canyon-south-rim-1p-1l"] = 3602, ["capitan-yosemite-1p-1l"] = 3548, ["coastal-launch-1p-1l"] = 1920,
            ["golden-gate-1p-1l"] = 3167, ["la-nights-1p-1l"] = 4130, ["lax-1p-1l"] = 5077,
            ["orbital-launchyard-1p-1l"] = 2431, ["san-diego-fleet-1p-1l"] = 2861, ["santa-monica-1p-1l"] = 3897,
            ["snowy-tahoe-1p-1l"] = 2702,
            ["coastal-launch-barrier"] = 2510, ["santa-monica-barrier"] = 4337, ["canyon-south-rim-barrier"] = 5381,
            ["snowy-tahoe-barrier"] = 4189, ["capitan-yosemite-barrier"] = 4980, ["lax-barrier"] = 8297,
        };

        private Totals Replay(Func<string, JsonElement, int, bool> corrupt = null)
        {
            var circuits = Circuits();
            using var doc = Vectors();
            var root = doc.RootElement;
            Assert.Equal(VehicleRules.Version, root.GetProperty("rules").GetInt32());
            var excluded = root.GetProperty("excluded").EnumerateObject().ToDictionary(e => e.Name, e => e.Value.Clone());
            var totals = new Totals();
            foreach (var race in root.GetProperty("races").EnumerateArray())
            {
                string id = race.GetProperty("id").GetString();
                var circuit = circuits[race.GetProperty("circuit").GetString()];
                var line = race.GetProperty("source").GetString() == "corpus" ? CorpusLine(id) :
                    race.GetProperty("line").EnumerateArray().Select(RouteCompilerTests.Decode).ToArray();
                var compiled = circuit.Compiler.Compile(line);
                Assert.True(compiled.Ok, id + " " + compiled.Message);
                Assert.True(RouteCompilerTests.Fingerprint(compiled) == race.GetProperty("route").GetString(), id + " route");
                var car = new CarSimulation(compiled.Route, circuit.Track, circuit.Queries);
                var current = new JsonObject();
                int index = 0;
                foreach (var step in race.GetProperty("steps").EnumerateArray())
                {
                    double tick = step[0].GetDouble(), sub = step[1].GetDouble();
                    string label = $"{id} tick {tick} substep {sub}";
                    foreach (var change in step[2].EnumerateObject()) Set(current, change.Name, JsonNode.Parse(change.Value.GetRawText()));
                    var input = current.Deserialize<RacerCheckpoint>(Options);
                    foreach (var path in excluded.Keys)
                    {
                        var (owner, property) = Field(input, path);
                        property.SetValue(owner, Sentinel(property.PropertyType, property.GetValue(owner)));
                    }
                    if (corrupt != null && corrupt(id, step, index)) input.State.Speed = BitConverter.Int64BitsToDouble(BitConverter.DoubleToInt64Bits(input.State.Speed) ^ 1);
                    car.Restore(input);
                    double dt = VehicleRules.Dt / 2, now = tick * VehicleRules.Dt + sub * dt;
                    var returned = car.Integrate(dt, now);
                    var result = car.Checkpoint();
                    foreach (var path in excluded.Keys)
                    {
                        var (owner, property) = Field(input, path);
                        var (resultOwner, _) = Field(result, path);
                        Assert.True(SameSentinel(property.GetValue(owner), property.GetValue(resultOwner)), label + " changed excluded " + path);
                    }
                    current = JsonSerializer.SerializeToNode(result, Options).AsObject();
                    var masked = JsonSerializer.SerializeToNode(result, Options).AsObject();
                    foreach (var (path, value) in excluded) Set(masked, path, JsonNode.Parse(value.GetRawText()));
                    var snapshot = new RaceSnapshot
                    {
                        Tick = tick * 2 + sub,
                        Contacts = new ContactState { Count = 0 },
                        Cars = new[] { masked.Deserialize<RacerCheckpoint>(Options) },
                    };
                    if (returned?.CourseProgress is double progress) snapshot.Contacts.LastImpact["returned.courseProgress"] = progress;
                    if (returned?.Y is double y) snapshot.Contacts.LastImpact["returned.y"] = y;
                    string digest = StateHash.ComputeHex(snapshot);
                    Assert.True(digest == step[3].GetString(), label + " digest");
                    var events = step.GetArrayLength() > 4 ? step[4].EnumerateArray().ToArray() : Array.Empty<JsonElement>();
                    Assert.True(events.Length == car.Events.Count, label + " events");
                    for (int e = 0; e < events.Length; e++)
                    {
                        var expected = events[e];
                        var actual = car.Events[e];
                        Assert.Equal(expected.GetProperty("type").GetString(), actual.Type);
                        Assert.Equal(expected.GetProperty("time").GetDouble(), actual.Time);
                        Assert.Equal(expected.GetProperty("intensity").GetDouble(), actual.Intensity);
                        Assert.Equal(expected.GetProperty("point").GetProperty("x").GetDouble(), actual.Point.Value.X);
                        Assert.Equal(expected.GetProperty("point").GetProperty("z").GetDouble(), actual.Point.Value.Z);
                        if (actual.Type == "collision") totals.Collisions++;
                    }
                    totals.Events += events.Length;
                    totals.Steps++;
                    index++;
                }
                totals.PerRace[id] = index;
                totals.Races++;
            }
            return totals;
        }

        [Fact]
        public void MatchesEveryGroundSubstepUnderSharedMath()
        {
            var totals = Replay();
            output.WriteLine($"races {totals.Races}, ground substeps {totals.Steps}, collision events {totals.Collisions}");
            Assert.Equal(16, totals.Races);
            Assert.Equal(ExpectedSteps.OrderBy(e => e.Key, StringComparer.Ordinal),
                totals.PerRace.OrderBy(e => e.Key, StringComparer.Ordinal));
            Assert.Equal(63029, totals.Steps);
            Assert.Equal(13, totals.Collisions);
        }

        [Fact]
        public void OneBitInputChangeFailsTheDigest()
        {
            var error = Assert.ThrowsAny<Exception>(() => Replay((id, _, index) => id == "coastal-launch-1p-1l" && index == 500));
            Assert.Contains("coastal-launch-1p-1l tick", error.Message);
            Assert.Contains("digest", error.Message);
        }

        [Fact]
        public void RulesMatchTheGeometrySurfaceConstants()
        {
            foreach (var circuit in Circuits().Values)
            {
                var profile = VehicleRules.Surface(circuit.Track);
                var road = circuit.Queries.SampleSurface(circuit.Track.Centerline[0]);
                Assert.Equal(0, road.SandAmount);
                Assert.Equal(profile.Grip, road.Grip);
                Assert.Equal(VehicleRules.AsphaltResponse, road.Response);
                Assert.Equal(profile.Drag, road.Drag);
                Assert.Equal(profile.Road, road.Surface);
                var far = circuit.Queries.SampleSurface(new TrackPoint(1e5, 1e5));
                Assert.Equal(1, far.SandAmount);
                Assert.Equal(Lerp(profile.Grip, profile.LooseGrip, 1), far.Grip);
                Assert.Equal(Lerp(VehicleRules.AsphaltResponse, VehicleRules.SandResponse, 1), far.Response);
                Assert.Equal(profile.Loose, far.Surface);
            }
        }

        // Review F2 (2026-12-20): the endpoints above clamp, so sample inside the grip transition. On a circuit with no
        // sections, decks, paved areas, jumps or Hop branches the blend depends only on the centreline distance. Take the
        // longest straight and step 0.6 m beyond the vehicle-clear edge on each side; a side where another part of the
        // road is nearer is skipped. The expected blend uses VehicleRules.SurfaceTransition, so either copy changing fails.
        [Fact]
        public void RulesMatchTheGeometryTransitionWidth()
        {
            int checkedSides = 0;
            foreach (var circuit in Circuits().Values.OrderBy(c => c.Track.Id, StringComparer.Ordinal))
            {
                var track = circuit.Track;
                if (track.Sections != null || track.Decks != null || track.PavedAreas != null || track.Jumps != null ||
                    track.HopShortcuts != null) continue;
                var profile = VehicleRules.Surface(track);
                double edge = (track.RoadWidth - track.CarWidth) / 2;
                var line = track.Centerline;
                int longest = Enumerable.Range(1, line.Count - 1)
                    .OrderByDescending(i => Math.Sqrt(Square(line[i].X - line[i - 1].X) + Square(line[i].Z - line[i - 1].Z))).First();
                TrackPoint a = line[longest - 1], b = line[longest];
                double length = Math.Sqrt(Square(b.X - a.X) + Square(b.Z - a.Z));
                foreach (int side in new[] { 1, -1 })
                {
                    double offset = side * (edge + .6);
                    var p = new TrackPoint((a.X + b.X) / 2 - (b.Z - a.Z) / length * offset, (a.Z + b.Z) / 2 + (b.X - a.X) / length * offset);
                    double excess = circuit.Queries.Centerline.Project(p).Distance - edge;
                    if (Math.Abs(excess - .6) > 1e-9) continue;
                    double blend = excess / VehicleRules.SurfaceTransition;
                    Assert.InRange(blend, .4, .6);
                    var sample = circuit.Queries.SampleSurface(p);
                    string label = $"{track.Id} side {side}";
                    Assert.True(blend == sample.SandAmount, $"{label}: blend {sample.SandAmount}, expected {blend}");
                    Assert.Equal(Lerp(profile.Grip, profile.LooseGrip, blend), sample.Grip);
                    Assert.Equal(Lerp(VehicleRules.AsphaltResponse, VehicleRules.SandResponse, blend), sample.Response);
                    Assert.Equal(profile.Drag, sample.Drag);
                    Assert.Equal(profile.Loose, sample.Surface);
                    output.WriteLine($"{label}: excess {excess}, blend {blend}");
                    checkedSides++;
                }
            }
            Assert.True(checkedSides > 0, "no transition sample");
        }

        private static double Square(double v) => v * v;

        private static double Lerp(double a, double b, double t) => a + (b - a) * t;

        internal sealed class NumberConverter : JsonConverter<double>
        {
            public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Number) return reader.GetDouble();
                return reader.GetString() switch
                {
                    "-0" => -0.0,
                    "Infinity" => double.PositiveInfinity,
                    "-Infinity" => double.NegativeInfinity,
                    "NaN" => double.NaN,
                    _ => throw new JsonException("Invalid number"),
                };
            }

            public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options)
            {
                if (double.IsNaN(value)) writer.WriteStringValue("NaN");
                else if (double.IsPositiveInfinity(value)) writer.WriteStringValue("Infinity");
                else if (double.IsNegativeInfinity(value)) writer.WriteStringValue("-Infinity");
                else if (value == 0 && double.IsNegative(value)) writer.WriteStringValue("-0");
                else writer.WriteNumberValue(value);
            }
        }
    }
}
