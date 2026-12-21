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
    }
}
