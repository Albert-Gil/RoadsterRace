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
    }
}
