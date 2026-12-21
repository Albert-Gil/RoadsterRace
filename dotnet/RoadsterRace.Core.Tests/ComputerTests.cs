using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using Xunit;
using Xunit.Abstractions;
using G = RoadsterRace.Core.Tests.VehicleGroundTests;

namespace RoadsterRace.Core.Tests
{
    // NET-02.5.2: the CPU planner (computerRoute) against the 90 NET-02.5.1 route fixtures, and the driver profiles,
    // planned-grip cache and thrust decisions against the Q146 twin (computer.mjs).
    public sealed class ComputerTests
    {
        private readonly ITestOutputHelper output;

        public ComputerTests(ITestOutputHelper output) => this.output = output;

        private static readonly Lazy<Dictionary<string, G.Circuit>> Circuits = new Lazy<Dictionary<string, G.Circuit>>(G.Circuits);

        internal static JsonDocument Gz(params string[] path)
        {
            using var file = File.OpenRead(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(path).ToArray()));
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            return JsonDocument.Parse(gzip);
        }

        internal static double Number(JsonElement v) => JsonSerializer.Deserialize<double>(v.GetRawText(), G.Options);
        private static double? Optional(JsonElement v) => v.ValueKind == JsonValueKind.Null ? (double?)null : Number(v);
        internal static bool Same(double a, double b) => BitConverter.DoubleToInt64Bits(a) == BitConverter.DoubleToInt64Bits(b);
        private static bool Same(double? a, double? b) => a.HasValue == b.HasValue && (!a.HasValue || Same(a.Value, b.Value));
        private static string Bits(double? v) => v.HasValue ? v.Value.ToString("R", CultureInfo.InvariantCulture) : "absent";

        private static readonly HashSet<string> RouteKeys = new HashSet<string>(StringComparer.Ordinal)
            { "version", "trackId", "trackVersion", "points", "length", "drawingDuration", "cleanup", "jumps", "crossings", "hopShortcuts", "hazards" };

        /// <summary>The first difference between a stored CompiledRoute (JSON, unset fields omitted) and a C# route, or null.</summary>
        internal static string RouteDifference(JsonElement e, CompiledRoute r)
        {
            foreach (var p in e.EnumerateObject()) if (!RouteKeys.Contains(p.Name)) return $"unexpected field {p.Name}";
            bool Has(string name, out JsonElement v) => e.TryGetProperty(name, out v);
            if (e.GetProperty("version").GetInt32() != r.Version) return "version";
            if (e.GetProperty("trackId").GetString() != r.TrackId) return "trackId";
            if (e.GetProperty("trackVersion").GetInt32() != r.TrackVersion) return "trackVersion";
            if (!Same(Number(e.GetProperty("length")), r.Length)) return $"length {Bits(Number(e.GetProperty("length")))} vs {Bits(r.Length)}";
            if (!Same(Number(e.GetProperty("drawingDuration")), r.DrawingDuration)) return "drawingDuration";
            if (Has("cleanup", out var cleanup))
            {
                if (r.RemovedPoints != cleanup.GetProperty("removedPoints").GetInt32() ||
                    !Same(Number(cleanup.GetProperty("removedSeconds")), r.RemovedSeconds)) return "cleanup";
            }
            else if (r.RemovedPoints.HasValue || r.RemovedSeconds.HasValue) return "cleanup present";
            if (Has("jumps", out var jumps))
            {
                if (r.Jumps == null || !jumps.EnumerateArray().Select(j => j.GetString()).SequenceEqual(r.Jumps)) return "jumps";
            }
            else if (r.Jumps != null) return "jumps present";
            if (Has("crossings", out var crossings))
            {
                var list = crossings.EnumerateArray().ToList();
                if (r.Crossings == null || r.Crossings.Count != list.Count) return "crossing count";
                for (int i = 0; i < list.Count; i++)
                {
                    var c = r.Crossings[i];
                    if (list[i].GetProperty("id").GetString() != c.Id || !Same(Number(list[i].GetProperty("entryDistance")), c.EntryDistance) ||
                        !Same(Number(list[i].GetProperty("exitDistance")), c.ExitDistance) ||
                        list[i].GetProperty("activation").GetString() != c.Activation) return $"crossing {i}";
                }
            }
            else if (r.Crossings != null) return "crossings present";
            if (Has("hopShortcuts", out _) || r.HopShortcuts != null) return "hopShortcuts (none expected)";
            if (Has("hazards", out _) || r.Hazards != null) return "hazards (none expected)";
            var points = e.GetProperty("points").EnumerateArray().ToList();
            if (points.Count != r.Points.Count) return $"point count {points.Count} vs {r.Points.Count}";
            for (int i = 0; i < points.Count; i++)
            {
                var j = points[i];
                var p = r.Points[i];
                double? Field(string name) => j.TryGetProperty(name, out var v) ? Number(v) : (double?)null;
                foreach (var (name, expected, actual) in new[]
                {
                    ("x", Field("x"), (double?)p.Point.X), ("z", Field("z"), p.Point.Z), ("y", Field("y"), p.Point.Y),
                    ("courseProgress", Field("courseProgress"), p.Point.CourseProgress), ("distance", Field("distance"), p.Distance),
                    ("desiredSpeed", Field("desiredSpeed"), p.DesiredSpeed), ("curvature", Field("curvature"), p.Curvature),
                })
                    if (!Same(expected, actual)) return $"point {i} {name}: {Bits(expected)} vs {Bits(actual)}";
                string section = j.TryGetProperty("sectionId", out var s) ? s.GetString() : null;
                if (section != p.Point.SectionId) return $"point {i} sectionId";
            }
            return null;
        }

        [Fact]
        public void CpuFixtureIndexUsesTheCanonicalTracksAndVersions()
        {
            using var index = JsonDocument.Parse(RouteCompilerTests.Read("cpu", "index.json"));
            var root = index.RootElement;
            Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
            Assert.Equal("Q146", root.GetProperty("math").GetProperty("set").GetString());
            Assert.Equal(DriverProfiles.ComputerVersion, root.GetProperty("versions").GetProperty("computer").GetInt32());
            Assert.Equal(RouteCompiler.CompilerVersion, root.GetProperty("versions").GetProperty("compiler").GetInt32());
            Assert.Equal(Vehicle.VehicleRules.Version, root.GetProperty("versions").GetProperty("rules").GetInt32());
            Assert.Equal(90, root.GetProperty("routes").GetInt32());
            using var corpus = JsonDocument.Parse(RouteCompilerTests.Read("corpus-u2", "index.json"));
            var checksums = corpus.RootElement.GetProperty("trackChecksums");
            foreach (var c in root.GetProperty("circuits").EnumerateArray())
            {
                string id = c.GetProperty("id").GetString();
                Assert.Equal(checksums.GetProperty(id).GetString(), c.GetProperty("trackChecksum").GetString());
                Assert.Equal(Circuits.Value[id].Track.Version, c.GetProperty("trackVersion").GetInt32());
            }
        }

        [Fact]
        public void CpuLinesMatchTheNet0251Fixtures()
        {
            using var index = JsonDocument.Parse(RouteCompilerTests.Read("cpu", "index.json"));
            int routes = 0, points = 0;
            var failures = new List<string>();
            foreach (var entry in index.RootElement.GetProperty("circuits").EnumerateArray())
            {
                string id = entry.GetProperty("id").GetString();
                var circuit = Circuits.Value[id];
                using var file = Gz("cpu", entry.GetProperty("file").GetString());
                Assert.Equal(id, file.RootElement.GetProperty("id").GetString());
                foreach (var c in file.RootElement.GetProperty("cases").EnumerateArray())
                {
                    var difficulty = DriverProfiles.Parse(c.GetProperty("difficulty").GetString());
                    int opponent = c.GetProperty("opponent").GetInt32();
                    Assert.Equal(DriverProfiles.Drivers[opponent].Name, c.GetProperty("driver").GetString());
                    var route = ComputerPlanner.Plan(circuit.Compiler, difficulty, opponent, c.GetProperty("seed").GetInt32());
                    string difference = RouteDifference(c.GetProperty("route"), route);
                    if (difference != null) failures.Add($"{id}/{difficulty}/{opponent}: {difference}");
                    routes++;
                    points += route.Points.Count;
                }
            }
            output.WriteLine($"{routes} CPU routes, {points} points");
            Assert.Empty(failures);
            Assert.Equal(90, routes);
            Assert.Equal(88187, points);
        }

        private static string Thrust(CompiledRoute route, G.Circuit circuit, JsonElement speeds, double spacing)
        {
            var race = new LocalRace(new[] { route }, circuit.Track, circuit.Queries, 1);
            var controller = new ComputerController(race);
            var s = race.Cars[0].State;
            var decisions = new System.Text.StringBuilder();
            foreach (var speed in speeds.EnumerateArray().Select(Number))
                for (double d = 0; d < route.Length; d += spacing)
                {
                    s.Distance = d;
                    s.Speed = speed;
                    decisions.Append(controller.ShouldThrust(0) ? '1' : '0');
                }
            return decisions.ToString();
        }

        private static string GripDifference(JsonElement expected, CompiledRoute route, G.Circuit circuit)
        {
            var grip = new PlannedGrip(route, circuit.Queries).Values;
            var values = expected.EnumerateArray().Select(Number).ToList();
            if (values.Count != grip.Count) return $"grip count {values.Count} vs {grip.Count}";
            for (int i = 0; i < values.Count; i++) if (!Same(values[i], grip[i])) return $"grip {i}: {Bits(values[i])} vs {Bits(grip[i])}";
            return null;
        }

        private static DrawSample Row(JsonElement row)
        {
            var point = new TrackPoint(Number(row[0]), Number(row[1]), Optional(row[4]), row[6].ValueKind == JsonValueKind.String ? row[6].GetString() : null,
                Optional(row[5]));
            return new DrawSample(point, Number(row[2]), Optional(row[3]));
        }

        private static DrawSample[] CorpusLine(string race, int seat)
        {
            using var doc = Gz("corpus-u2", race + ".json.gz");
            double? Field(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? Number(v) : (double?)null;
            return doc.RootElement.GetProperty("lines")[seat].EnumerateArray().Select(e => new DrawSample(new TrackPoint(
                Number(e.GetProperty("x")), Number(e.GetProperty("z")), Field(e, "y"),
                e.TryGetProperty("sectionId", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null,
                Field(e, "courseProgress")), Number(e.GetProperty("time")), Field(e, "inputTime"))).ToArray();
        }

        [Fact]
        public void DriverProfilesPlannedGripAndThrustDecisionsMatchTheTwin()
        {
            using var vectors = Gz("computer.json.gz");
            var root = vectors.RootElement;
            var profile = root.GetProperty("profile");
            Assert.Equal(DriverProfiles.ComputerVersion, profile.GetProperty("computer").GetInt32());
            foreach (var d in new[] { Difficulty.Easy, Difficulty.Normal, Difficulty.Hard })
            {
                string name = d.ToString().ToLowerInvariant();
                Assert.True(Same(Number(profile.GetProperty("tuning").GetProperty(name)), DriverProfiles.Tuning("lax", d)), name);
                var fleet = profile.GetProperty("trackTuning").GetProperty("san-diego-fleet");
                double expected = fleet.TryGetProperty(name, out var v) ? Number(v) : Number(profile.GetProperty("tuning").GetProperty(name));
                Assert.True(Same(expected, DriverProfiles.Tuning("san-diego-fleet", d)), "fleet " + name);
            }
            Assert.Single(profile.GetProperty("trackTuning").EnumerateObject());
            var driving = profile.GetProperty("driving");
            foreach (var (name, value) in new[]
            {
                ("decisionTicks", (double)DriverProfiles.DecisionTicks), ("cornerGripShare", DriverProfiles.CornerGripShare),
                ("brakingShare", DriverProfiles.BrakingShare), ("responseSeconds", DriverProfiles.ResponseSeconds),
                ("followingSeconds", DriverProfiles.FollowingSeconds), ("trafficRange", DriverProfiles.TrafficRange),
                ("minimumGap", DriverProfiles.MinimumGap), ("lineOffset", DriverProfiles.LineOffset),
                ("lineVariation", DriverProfiles.LineVariation), ("gripSampleSpacing", DriverProfiles.GripSampleSpacing),
                ("thrustGripShare", DriverProfiles.ThrustGripShare),
            })
                Assert.True(Same(Number(driving.GetProperty(name)), value), name);
            Assert.Equal(11, driving.EnumerateObject().Count());
            var drivers = profile.GetProperty("drivers").EnumerateArray().ToList();
            Assert.Equal(DriverProfiles.Drivers.Count, drivers.Count);
            for (int i = 0; i < drivers.Count; i++)
            {
                Assert.Equal(drivers[i].GetProperty("name").GetString(), DriverProfiles.Drivers[i].Name);
                Assert.Equal(drivers[i].GetProperty("paint").GetString(), DriverProfiles.Drivers[i].Paint);
            }

            var speeds = root.GetProperty("speeds");
            double spacing = Number(root.GetProperty("spacing"));
            var failures = new List<string>();
            int grips = 0, decisions = 0;
            void Check(string label, CompiledRoute route, G.Circuit circuit, JsonElement expected)
            {
                string grip = GripDifference(expected.GetProperty("grip"), route, circuit);
                if (grip != null) failures.Add($"{label}: {grip}");
                string thrust = Thrust(route, circuit, speeds, spacing), stored = expected.GetProperty("thrust").GetString();
                if (thrust != stored)
                {
                    int at = Enumerable.Range(0, Math.Min(thrust.Length, stored.Length)).FirstOrDefault(i => thrust[i] != stored[i]);
                    failures.Add($"{label}: thrust decision {at} of {stored.Length} (C# {thrust.Length})");
                }
                grips += expected.GetProperty("grip").GetArrayLength();
                decisions += stored.Length;
            }
            foreach (var c in root.GetProperty("cases").EnumerateArray())
            {
                var circuit = Circuits.Value[c.GetProperty("circuit").GetString()];
                var difficulty = DriverProfiles.Parse(c.GetProperty("difficulty").GetString());
                int opponent = c.GetProperty("opponent").GetInt32();
                Check($"{circuit.Track.Id}/{difficulty}/{opponent}", ComputerPlanner.Plan(circuit.Compiler, difficulty, opponent,
                    c.GetProperty("seed").GetInt32()), circuit, c);
            }
            foreach (var l in root.GetProperty("lines").EnumerateArray())
            {
                string race = l.GetProperty("race").GetString();
                int seat = l.GetProperty("seat").GetInt32();
                using var doc = Gz("corpus-u2", race + ".json.gz");
                var circuit = Circuits.Value[doc.RootElement.GetProperty("circuit").GetString()];
                var compiled = circuit.Compiler.Compile(CorpusLine(race, seat));
                Assert.True(compiled.Ok, $"{race} seat {seat}");
                Check($"{race}/{seat}", compiled.Route, circuit, l);
            }
            foreach (var w in root.GetProperty("weave").EnumerateArray())
            {
                var circuit = Circuits.Value[w.GetProperty("circuit").GetString()];
                var compiled = circuit.Compiler.Compile(w.GetProperty("samples").EnumerateArray().Select(Row).ToArray());
                Assert.True(compiled.Ok, circuit.Track.Id + " weave");
                Check(circuit.Track.Id + "/weave", compiled.Route, circuit, w);
            }
            output.WriteLine($"{grips} planned-grip values, {decisions} thrust decisions");
            Assert.Empty(failures);
            Assert.Equal(90 + 61 + 10, root.GetProperty("cases").GetArrayLength() + root.GetProperty("lines").GetArrayLength() +
                root.GetProperty("weave").GetArrayLength());
        }

        [Fact]
        public void TheSimulationNeverReadsThePlannedGrip()
        {
            // Actual forces use real surface queries: only the CPU controller may consult the conservative planned grip.
            var root = CoreSourceTree.Root();
            foreach (var folder in new[] { "Vehicle", "Simulation", "Recovery", "Geometry", "Route", "State", "Track" })
                foreach (var file in Directory.GetFiles(Path.Combine(root, folder), "*.cs", SearchOption.AllDirectories))
                {
                    string text = File.ReadAllText(file);
                    Assert.False(text.Contains("PlannedGrip") || text.Contains("RoadsterRace.Core.Computer"), file);
                }
        }
    }
}
