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
using RoadsterRace.Core.Computer;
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
    //   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- solo [--race ID]... [--repeat N]
    //     NET-02.5.3: replays the Solo races (fixtures/net/solo-u2; all 34 by default) from their header and human line: the
    //     CPU routes from ComputerPlanner and the CPU decisions from ComputerController, called after the human presses and
    //     before each step. Reports the first divergent tick, or a CPU press log that differs. With --repeat N it then times
    //     LocalRace.Step and ComputerController.Step separately over N further runs (microseconds per tick, fastest run).
    //   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- compare EXPECTED.json ACTUAL.json
    //     Field-by-field differences of two snapshots in the encodeSnapshot JSON format (net-corpus.ts).
    //   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- corpus [--out DIR] [--expect-arch X64|Arm64]
    //     NET-02.3.1: replays every race of both sets (46 corpus-2 and 34 Solo) and writes report.json and report.md listing
    //     each race that does not match (Corpus.cs). --negative-control instead proves that tampered recordings are listed.
    //   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- checkpoints --in DIR [--json FILE]
    //     NET-03.1.1: replays the recorded races in DIR (tools/duel-audit/measure-net-sizes.mjs) against their hashes and
    //     reports the size of every scheduled checkpoint, compact and as JSON (Checkpoints.cs). With --race ID --tick N
    //     --out FILE instead, it writes the compact state of a corpus-2 race at a tick, for the protocol examples.
    //   dotnet run --project dotnet/RoadsterRace.Divergence -c Release -- allocations [--race ID]... [--json FILE]
    //     AUD-01.1.6: managed memory allocated per warmed tick of all 80 races, by source, then by RaceHost for the Tahoe
    //     pack (Allocations.cs). Exit code 1 when a tick allocates. Set DOTNET_JitObjectStackAllocation=0 to count objects
    //     that this JIT keeps on the stack; Unity's runtimes do not.
    // Exit code: 0 when everything matches, 1 on a divergence, an incomplete recording or a difference, 2 on a usage error.
    public static partial class Program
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
                if (args.Length >= 1 && args[0] == "solo") return Solo(args.Skip(1).ToArray());
                if (args.Length >= 1 && args[0] == "corpus") return Corpus(args.Skip(1).ToArray());
                if (args.Length >= 1 && args[0] == "checkpoints") return Checkpoints(args.Skip(1).ToArray());
                if (args.Length >= 1 && args[0] == "allocations") return Allocations(args.Skip(1).ToArray());
                if (args.Length == 3 && args[0] == "compare") return Compare(args[1], args[2]);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                return 2;
            }
            Console.Error.WriteLine("usage: replay [--race ID]... [--repeat N] [--out DIR] [--json FILE] | solo [--race ID]... [--repeat N] | " +
                "corpus [--out DIR] [--expect-arch ARCH] [--negative-control] | " +
                "checkpoints --in DIR [--json FILE] | checkpoints --race ID --tick N --out FILE | allocations [--race ID]... [--json FILE] | compare EXPECTED.json ACTUAL.json");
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
            string root = Root(), corpus = Path.Combine(root, "fixtures", "net", "corpus-u2"), tracks = Tracks(root);
            using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(corpus, "index.json")));
            var circuits = Circuits(tracks, index);
            if (races.Count == 0) races.AddRange(Listed(index));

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
                var (result, routes, _) = ReplayRecorded(id, race, track, queries);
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

        private static int Solo(string[] args)
        {
            var races = new List<string>();
            int repeat = 0;
            for (int i = 0; i < args.Length; i++)
            {
                string value = i + 1 < args.Length ? args[i + 1] : throw new ArgumentException(args[i] + " needs a value");
                switch (args[i])
                {
                    case "--race": races.Add(value); break;
                    case "--repeat": repeat = int.Parse(value, CultureInfo.InvariantCulture); break;
                    default: throw new ArgumentException("unknown option " + args[i]);
                }
                i++;
            }
            string root = Root(), solo = Path.Combine(root, "fixtures", "net", "solo-u2");
            using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(solo, "index.json")));
            var circuits = Circuits(Tracks(root), index);
            if (races.Count == 0) races.AddRange(Listed(index));
            Console.WriteLine($".NET {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription}, " +
                $"{RuntimeInformation.ProcessArchitecture}, {Environment.ProcessorCount} logical processors");
            int failed = 0;
            double allTicks = 0, allStep = 0, allComputer = 0;
            foreach (string id in races)
            {
                var recorded = LoadSolo(Path.Combine(solo, id + ".json.gz"));
                var track = circuits[recorded.Circuit];
                var queries = new TrackQueries(track);
                var (result, routes, log) = ReplayRecorded(id, recorded, track, queries);
                var cpu = recorded.ComputerPresses;
                double ticks = recorded.Ticks;
                int laps = recorded.Laps, rotation = recorded.GridRotation;
                var humanPresses = recorded.Presses;
                if (!result.Matches)
                {
                    failed++;
                    Console.WriteLine(result.Incomplete != null ? $"{id}: INCOMPLETE RECORDING: {result.Incomplete}" :
                        $"{id}: FIRST DIVERGENCE at tick {result.Divergence.Tick.ToString(CultureInfo.InvariantCulture)} " +
                        $"(expected {result.Divergence.Expected}, actual {result.Divergence.Actual})");
                    continue;
                }
                if (!log.SequenceEqual(cpu))
                {
                    failed++;
                    Console.WriteLine($"{id}: CPU PRESSES DIFFER ({log.Count} issued, {cpu.Count} recorded)");
                    continue;
                }
                string text = $"{id}: {ticks} ticks and {cpu.Count} CPU presses match";
                if (repeat > 0)
                {
                    var byTick = humanPresses.ToLookup(p => p.Tick);
                    double bestStep = double.PositiveInfinity, bestComputer = double.PositiveInfinity;
                    for (int run = 0; run < repeat; run++)
                    {
                        var sim = new LocalRace(routes, track, queries, laps, rotation);
                        var drivers = new ComputerController(sim);
                        var step = new Stopwatch();
                        var decide = new Stopwatch();
                        while (!sim.Finished && sim.Tick < ticks)
                        {
                            foreach (var p in byTick[sim.Tick]) { if (p.Ability == "hop") sim.PressHop(p.Seat); else sim.PressThrust(p.Seat); }
                            decide.Start();
                            drivers.Step();
                            decide.Stop();
                            step.Start();
                            sim.Step();
                            step.Stop();
                        }
                        if (sim.Tick != ticks) throw new InvalidOperationException("a timing run ended at a different tick");
                        bestStep = Math.Min(bestStep, step.Elapsed.TotalMilliseconds * 1000 / ticks);
                        bestComputer = Math.Min(bestComputer, decide.Elapsed.TotalMilliseconds * 1000 / ticks);
                    }
                    text += $", step {bestStep.ToString("F2", CultureInfo.InvariantCulture)} µs, CPU controller {bestComputer.ToString("F2", CultureInfo.InvariantCulture)} µs per tick (fastest of {repeat})";
                    allTicks += ticks;
                    allStep += bestStep * ticks;
                    allComputer += bestComputer * ticks;
                }
                Console.WriteLine(text);
            }
            if (allTicks > 0)
                Console.WriteLine($"all {races.Count} Solo races: {allTicks} ticks, step {(allStep / allTicks).ToString("F2", CultureInfo.InvariantCulture)} µs, " +
                    $"CPU controller {(allComputer / allTicks).ToString("F2", CultureInfo.InvariantCulture)} µs per tick (fastest runs, tick-weighted)");
            Console.WriteLine(failed == 0 ? $"{races.Count} Solo races, every tick and CPU press matches" : $"{failed} of {races.Count} Solo races differ");
            return failed == 0 ? 0 : 1;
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
            public int Laps, GridRotation, Seed;
            public Difficulty Difficulty;
            public double Ticks;
            // A corpus race holds every seat's line and press. A Solo race holds the human's only, and the CPU press log.
            public List<DrawSample[]> Lines = new List<DrawSample[]>();
            public List<RecordedPress> Presses = new List<RecordedPress>();
            public List<(double Tick, int Seat, string Ability)> ComputerPresses;
        }

        private static string Tracks(string root) => Path.Combine(root, "fixtures", "reference", "tracks");

        private static IEnumerable<string> Listed(JsonDocument index) =>
            index.RootElement.GetProperty("list").EnumerateArray().Select(e => e.GetProperty("id").GetString());

        // The canonical tracks, checked against the checksums the fixture set was recorded with.
        private static Dictionary<string, TrackDefinition> Circuits(string tracks, JsonDocument index)
        {
            var checksums = index.RootElement.GetProperty("trackChecksums").EnumerateObject().ToDictionary(e => e.Name, e => e.Value.GetString());
            var catalog = TrackCatalog.Load(File.ReadAllText(Path.Combine(tracks, "index.json")), checksums,
                file => File.ReadAllText(Path.Combine(tracks, file)));
            return catalog.Circuits.ToDictionary(c => c.Definition.Id, c => c.Definition);
        }

        // The routes, the race and every tick hash. A Solo recording gets the three planned CPU routes and the controller,
        // whose presses are returned as the log to compare with the recorded ones.
        private static (ReplayResult Result, CompiledRoute[] Routes, List<(double Tick, int Seat, string Ability)> Log) ReplayRecorded(
            string id, Recorded race, TrackDefinition track, TrackQueries queries)
        {
            var compiler = new RouteCompiler(track);
            var routes = race.Lines.Select((line, seat) =>
            {
                var compiled = compiler.Compile(line);
                if (!compiled.Ok) throw new ArgumentException($"{id}: the line of seat {seat} does not compile: {compiled.Message}");
                return compiled.Route;
            }).ToList();
            bool solo = race.ComputerPresses != null;
            if (solo) routes.AddRange(Enumerable.Range(0, 3).Select(i => ComputerPlanner.Plan(compiler, race.Difficulty, i, race.Seed)));
            var all = routes.ToArray();
            var sim = new LocalRace(all, track, queries, race.Laps, race.GridRotation);
            var log = new List<(double Tick, int Seat, string Ability)>();
            Action beforeStep = null;
            if (solo)
            {
                var controller = new ComputerController(sim);
                var pressed = new List<(int Seat, string Ability)>();
                beforeStep = () =>
                {
                    pressed.Clear();
                    controller.Step(pressed);
                    foreach (var (seat, ability) in pressed) log.Add((sim.Tick, seat, ability));
                };
            }
            return (FirstDivergence.ReplayFullRace(sim, race.Hashes, race.Presses, race.Ticks, beforeStep), all, log);
        }

        private static Recorded LoadSolo(string path)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            var r = doc.RootElement;
            double? Optional(JsonElement e, string name) =>
                e.TryGetProperty(name, out var v) && v.ValueKind != JsonValueKind.Null ? JsonSerializer.Deserialize<double>(v.GetRawText(), Options) : (double?)null;
            double Number(JsonElement e, string name) => JsonSerializer.Deserialize<double>(e.GetProperty(name).GetRawText(), Options);
            var race = new Recorded
            {
                Circuit = r.GetProperty("circuit").GetString(), Hashes = r.GetProperty("hashes").GetString(),
                Difficulty = DriverProfiles.Parse(r.GetProperty("difficulty").GetString()), Seed = r.GetProperty("seed").GetInt32(),
                Laps = r.GetProperty("laps").GetInt32(), GridRotation = r.GetProperty("gridRotation").GetInt32(),
                Ticks = r.GetProperty("ticks").GetDouble(), ComputerPresses = new List<(double, int, string)>(),
            };
            race.Lines.Add(r.GetProperty("line").EnumerateArray().Select(e => new DrawSample(new TrackPoint(Number(e, "x"), Number(e, "z"), Optional(e, "y"),
                e.TryGetProperty("sectionId", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null, Optional(e, "courseProgress")),
                Number(e, "time"), Optional(e, "inputTime"))).ToArray());
            foreach (var p in r.GetProperty("presses").EnumerateArray())
            {
                double tick = p.GetProperty("tick").GetDouble();
                int seat = p.GetProperty("seat").GetInt32();
                string ability = p.GetProperty("ability").GetString();
                if (p.GetProperty("source").GetString() == "human") race.Presses.Add(new RecordedPress(tick, ability, seat));
                else race.ComputerPresses.Add((tick, seat, ability));
            }
            return race;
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
