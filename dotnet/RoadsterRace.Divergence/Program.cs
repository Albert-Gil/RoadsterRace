using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.State;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Divergence
{
    // NET-02.2a first-divergence report (multi-car since NET-02.2b.4). From the repository root:
    //   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- replay [--race ID]... [--repeat N] [--out DIR] [--json FILE]
    //     Replays corpus-2 races (fixtures/net/corpus-u2; all 46, single- and multi-car, by default) through the C# port from their
    //     stored lines and presses, compares the stateHash v1 of every tick and reports the first divergent tick with
    //     both hashes. On a divergence it writes the port's snapshots of that tick and the one before to DIR
    //     (default: the system temp folder) and prints the commands that produce the TypeScript snapshot of the same tick
    //     (reference.mjs) and compare the two field by field. A race matches only as a complete recording: one hash for
    //     the start and one per step (ticks + 1), and every car finished at the last tick (U2.REV-1 F1); otherwise it fails
    //     with the condition that was not met. With --repeat N it then times LocalRace.Step alone over N further runs
    //     of each matching race and reports microseconds per step (the fastest run, and the median), and per car count.
    //   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- compare EXPECTED.json ACTUAL.json
    //     Field-by-field differences of two snapshots in the encodeSnapshot JSON format (net-corpus.ts).
    // Exit code: 0 when everything matches, 1 on a divergence, an incomplete recording or a difference, 2 on a usage error.
    public static class Program
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new NumberConverter() },
        };

        public static int Main(string[] args)
        {
            try
            {
                if (args.Length >= 1 && args[0] == "replay") return Replay(args.Skip(1).ToArray());
                if (args.Length == 3 && args[0] == "compare") return Compare(args[1], args[2]);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                return 2;
            }
            Console.Error.WriteLine("usage: replay [--race ID]... [--repeat N] [--out DIR] [--json FILE] | compare EXPECTED.json ACTUAL.json");
            return 2;
        }

        private static string Root()
        {
            for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir != null; dir = dir.Parent)
                if (Directory.Exists(Path.Combine(dir.FullName, "fixtures", "net", "corpus-u2"))) return dir.FullName;
            throw new ArgumentException("Run from inside the repository: fixtures/net/corpus-u2 was not found.");
        }

        private static int Replay(string[] args)
        {
            var races = new List<string>();
            int repeat = 0;
            string output = Path.GetTempPath(), json = null;
            for (int i = 0; i < args.Length; i++)
            {
                string value = i + 1 < args.Length ? args[i + 1] : throw new ArgumentException(args[i] + " needs a value");
                switch (args[i])
                {
                    case "--race": races.Add(value); break;
                    case "--repeat": repeat = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "--out": output = value; break;
                    case "--json": json = value; break;
                    default: throw new ArgumentException("unknown option " + args[i]);
                }
                i++;
            }
            string root = Root(), corpus = Path.Combine(root, "fixtures", "net", "corpus-u2"), tracks = Path.Combine(root, "fixtures", "reference", "tracks");
            using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(corpus, "index.json")));
            var checksums = index.RootElement.GetProperty("trackChecksums").EnumerateObject().ToDictionary(e => e.Name, e => e.Value.GetString());
            var catalog = TrackCatalog.Load(File.ReadAllText(Path.Combine(tracks, "index.json")), checksums,
                file => File.ReadAllText(Path.Combine(tracks, file)));
            var circuits = catalog.Circuits.ToDictionary(c => c.Definition.Id, c => c.Definition);
            if (races.Count == 0)
                races.AddRange(index.RootElement.GetProperty("list").EnumerateArray().Select(e => e.GetProperty("id").GetString()));

            Console.WriteLine($".NET {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, " +
                $"{RuntimeInformation.ProcessArchitecture}, {Environment.ProcessorCount} logical processors");
            var summary = new JsonArray();
            int divergent = 0, incomplete = 0;
            double allSteps = 0, allBest = 0;
            var bySeats = new SortedDictionary<int, (double Steps, double Weighted, int Races)>();
            foreach (string id in races)
            {
                var race = Load(Path.Combine(corpus, id + ".json.gz"));
                var track = circuits[race.Circuit];
                var queries = new TrackQueries(track);
                var compiler = new RouteCompiler(track);
                var routes = race.Lines.Select((line, seat) =>
                {
                    var compiled = compiler.Compile(line);
                    if (!compiled.Ok) throw new ArgumentException($"{id}: the line of seat {seat} does not compile: {compiled.Message}");
                    return compiled.Route;
                }).ToArray();
                var result = FirstDivergence.ReplayFullRace(new LocalRace(routes, track, queries, race.Laps, race.GridRotation), race.Hashes, race.Presses, race.Ticks);
                var entry = new JsonObject { ["id"] = id, ["seats"] = routes.Length, ["ticks"] = race.Ticks, ["match"] = result.Matches };
                if (result.Incomplete != null)
                {
                    incomplete++;
                    Console.WriteLine($"{id}: INCOMPLETE RECORDING: {result.Incomplete}");
                    entry["incomplete"] = result.Incomplete;
                }
                else if (result.Divergence != null)
                {
                    divergent++;
                    var d = result.Divergence;
                    string tick = d.Tick.ToString(CultureInfo.InvariantCulture);
                    Console.WriteLine($"{id}: FIRST DIVERGENCE at tick {tick} (expected {d.Expected}, actual {d.Actual})");
                    Directory.CreateDirectory(output);
                    string at = Path.Combine(output, $"{id}-tick{tick}.csharp.json");
                    File.WriteAllText(at, Encode(d.Snapshot));
                    string before = d.Previous == null ? null :
                        Path.Combine(output, $"{id}-tick{d.Previous.Tick.ToString(CultureInfo.InvariantCulture)}.csharp.json");
                    if (before != null) File.WriteAllText(before, Encode(d.Previous));
                    string reference = Path.Combine(output, $"{id}-tick{tick}.reference.json");
                    Console.WriteLine($"  port snapshot: {at}");
                    if (before != null) Console.WriteLine($"  preceding matched snapshot: {before}");
                    Console.WriteLine("  TypeScript snapshot of the same tick, then the field differences:");
                    Console.WriteLine($"    node --experimental-transform-types --import ./tools/duel-audit/register-source.mjs dotnet/RoadsterRace.Divergence/reference.mjs {id} {tick} \"{reference}\"");
                    Console.WriteLine($"    dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- compare \"{reference}\" \"{at}\"");
                    entry["divergence"] = new JsonObject { ["tick"] = d.Tick, ["expected"] = d.Expected, ["actual"] = d.Actual };
                }
                else
                {
                    string line = $"{id}: {race.Ticks} ticks match";
                    if (repeat > 0)
                    {
                        var micro = Time(routes, track, queries, race, repeat);
                        double best = micro.Min(), median = micro.OrderBy(v => v).ElementAt(micro.Count / 2);
                        line += $", {best.ToString("F2", CultureInfo.InvariantCulture)} µs per step (median of {repeat}: {median.ToString("F2", CultureInfo.InvariantCulture)})";
                        entry["microsecondsPerStep"] = new JsonObject { ["best"] = best, ["median"] = median, ["runs"] = repeat };
                        allSteps += race.Ticks;
                        allBest += best * race.Ticks;
                        bySeats.TryGetValue(routes.Length, out var group);
                        bySeats[routes.Length] = (group.Steps + race.Ticks, group.Weighted + best * race.Ticks, group.Races + 1);
                    }
                    Console.WriteLine(line);
                }
                summary.Add(entry);
            }
            foreach (var group in bySeats)
                Console.WriteLine($"{group.Key}-car races ({group.Value.Races}): {group.Value.Steps} steps, " +
                    $"{(group.Value.Weighted / group.Value.Steps).ToString("F2", CultureInfo.InvariantCulture)} µs per step (fastest runs, step-weighted)");
            if (allSteps > 0)
                Console.WriteLine($"all {races.Count} races: {allSteps} steps, {(allBest / allSteps).ToString("F2", CultureInfo.InvariantCulture)} µs per step (fastest runs, step-weighted)");
            if (divergent + incomplete == 0) Console.WriteLine($"{races.Count} races, every tick matches");
            else
            {
                if (divergent > 0) Console.WriteLine($"{divergent} of {races.Count} races diverge");
                if (incomplete > 0) Console.WriteLine($"{incomplete} of {races.Count} recordings are not complete races");
            }
            if (json != null)
                File.WriteAllText(json, new JsonObject
                {
                    ["runtime"] = RuntimeInformation.FrameworkDescription, ["os"] = RuntimeInformation.OSDescription,
                    ["architecture"] = RuntimeInformation.ProcessArchitecture.ToString(), ["processors"] = Environment.ProcessorCount,
                    ["races"] = summary,
                }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            return divergent + incomplete == 0 ? 0 : 1;
        }

        // Step time alone: presses, hashing and snapshots stay outside the stopwatch. The verifying replay warmed the JIT.
        private static List<double> Time(CompiledRoute[] routes, TrackDefinition track, TrackQueries queries, Recorded race, int repeat)
        {
            var presses = race.Presses.ToLookup(p => p.Tick);
            var micro = new List<double>();
            for (int run = 0; run < repeat; run++)
            {
                var sim = new LocalRace(routes, track, queries, race.Laps, race.GridRotation);
                var clock = new Stopwatch();
                while (!sim.Finished && sim.Tick < race.Ticks)
                {
                    foreach (var p in presses[sim.Tick]) { if (p.Ability == "hop") sim.PressHop(p.Seat); else sim.PressThrust(p.Seat); }
                    clock.Start();
                    sim.Step();
                    clock.Stop();
                }
                if (sim.Tick != race.Ticks) throw new InvalidOperationException("a timing run ended at a different tick");
                micro.Add(clock.Elapsed.TotalMilliseconds * 1000 / race.Ticks);
            }
            return micro;
        }

        private static int Compare(string expectedPath, string actualPath)
        {
            var expected = Decode(File.ReadAllText(expectedPath));
            var actual = Decode(File.ReadAllText(actualPath));
            var differences = SnapshotDiff.Compare(expected, actual);
            Console.WriteLine($"expected {expectedPath} (stateHash {StateHash.ComputeHex(expected)})");
            Console.WriteLine($"actual   {actualPath} (stateHash {StateHash.ComputeHex(actual)})");
            if (differences.Count == 0) { Console.WriteLine("no field differs"); return 0; }
            Console.WriteLine($"{differences.Count} fields differ, in stateHash order:");
            foreach (var d in differences) Console.WriteLine("  " + d);
            return 1;
        }

        private sealed class Recorded
        {
            public string Circuit, Hashes;
            public int Laps, GridRotation;
            public double Ticks;
            public List<DrawSample[]> Lines = new List<DrawSample[]>();
            public List<RecordedPress> Presses = new List<RecordedPress>();
        }

        private static Recorded Load(string path)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            var root = doc.RootElement;
            double? Optional(JsonElement e, string name) =>
                e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? v.GetDouble() : (double?)null;
            var race = new Recorded
            {
                Circuit = root.GetProperty("circuit").GetString(), Hashes = root.GetProperty("hashes").GetString(),
                Laps = root.GetProperty("laps").GetInt32(), GridRotation = root.GetProperty("gridRotation").GetInt32(),
                Ticks = root.GetProperty("ticks").GetDouble(),
            };
            foreach (var line in root.GetProperty("lines").EnumerateArray())
                race.Lines.Add(line.EnumerateArray().Select(e => new DrawSample(new TrackPoint(
                    e.GetProperty("x").GetDouble(), e.GetProperty("z").GetDouble(), Optional(e, "y"),
                    e.TryGetProperty("sectionId", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null,
                    Optional(e, "courseProgress")), e.GetProperty("time").GetDouble(), Optional(e, "inputTime"))).ToArray());
            foreach (var p in root.GetProperty("presses").EnumerateArray())
                race.Presses.Add(new RecordedPress(p.GetProperty("tick").GetDouble(), p.GetProperty("ability").GetString(), p.GetProperty("seat").GetInt32()));
            return race;
        }

        // encodeSnapshot in net-corpus.ts: contacts as sorted pairs, -0 and nonfinite numbers as strings.
        private static string Encode(RaceSnapshot snapshot)
        {
            var contacts = new JsonObject
            {
                ["count"] = Number(snapshot.Contacts.Count),
                ["lastImpact"] = Pairs(snapshot.Contacts.LastImpact),
                ["lastScrape"] = Pairs(snapshot.Contacts.LastScrape),
                ["ghostPairs"] = snapshot.Contacts.GhostPairs == null ? null :
                    new JsonArray(snapshot.Contacts.GhostPairs.OrderBy(k => k, StringComparer.Ordinal).Select(k => (JsonNode)k).ToArray()),
            };
            var cars = new JsonArray(snapshot.Cars.Select(c => JsonSerializer.SerializeToNode(c, Options)).ToArray());
            return new JsonObject { ["tick"] = Number(snapshot.Tick), ["contacts"] = contacts, ["cars"] = cars }
                .ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }

        private static JsonArray Pairs(Dictionary<string, double> map) =>
            new JsonArray(map.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => (JsonNode)new JsonArray(p.Key, Number(p.Value))).ToArray());

        private static JsonNode Number(double value) => JsonSerializer.SerializeToNode(value, Options);

        private static RaceSnapshot Decode(string text)
        {
            using var doc = JsonDocument.Parse(text);
            var e = doc.RootElement;
            double Value(JsonElement v) => JsonSerializer.Deserialize<double>(v.GetRawText(), Options);
            var c = e.GetProperty("contacts");
            var snapshot = new RaceSnapshot
            {
                Tick = Value(e.GetProperty("tick")),
                Contacts = new ContactState { Count = Value(c.GetProperty("count")) },
                Cars = e.GetProperty("cars").EnumerateArray().Select(car => car.Deserialize<RacerCheckpoint>(Options)).ToArray(),
            };
            foreach (var pair in c.GetProperty("lastImpact").EnumerateArray()) snapshot.Contacts.LastImpact[pair[0].GetString()] = Value(pair[1]);
            foreach (var pair in c.GetProperty("lastScrape").EnumerateArray()) snapshot.Contacts.LastScrape[pair[0].GetString()] = Value(pair[1]);
            if (c.TryGetProperty("ghostPairs", out var ghost) && ghost.ValueKind == JsonValueKind.Array)
                snapshot.Contacts.GhostPairs = new HashSet<string>(ghost.EnumerateArray().Select(g => g.GetString()));
            return snapshot;
        }

        private sealed class NumberConverter : JsonConverter<double>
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
