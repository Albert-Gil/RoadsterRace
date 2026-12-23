using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Divergence
{
    // NET-03.1.1: what protocol version 2 sends as a checkpoint's `state`: the base64 text of CompactCheckpoint's bytes.
    public static partial class Program
    {
        private sealed class CheckpointSize
        {
            public double Tick;
            public int Compact, Json;
        }

        private static int Checkpoints(string[] args)
        {
            string input = null, json = null, race = null, output = null;
            int tick = -1;
            for (int i = 0; i < args.Length; i += 2)
            {
                string value = i + 1 < args.Length ? args[i + 1] : throw new ArgumentException(args[i] + " needs a value");
                switch (args[i])
                {
                    case "--in": input = value; break;
                    case "--json": json = value; break;
                    case "--race": race = value; break;
                    case "--tick": tick = int.Parse(value, CultureInfo.InvariantCulture); break;
                    case "--out": output = value; break;
                    default: throw new ArgumentException("unknown option " + args[i]);
                }
            }
            if (input != null && race == null) return MeasureCheckpoints(input, json);
            if (input == null && race != null && tick >= 0 && output != null) return ExportCheckpoint(race, tick, output);
            throw new ArgumentException("checkpoints needs --in DIR, or --race ID --tick N --out FILE");
        }

        private static Dictionary<string, TrackDefinition> CorpusCircuits(string root)
        {
            using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "fixtures", "net", "corpus-u2", "index.json")));
            return Circuits(Tracks(root), index);
        }

        private static LocalRace Build(string id, Recorded race, TrackDefinition track)
        {
            var compiler = new RouteCompiler(track);
            var routes = race.Lines.Select((line, seat) =>
            {
                var compiled = compiler.Compile(line);
                return compiled.Ok ? compiled.Route : throw new ArgumentException($"{id}: the line of seat {seat} does not compile: {compiled.Message}");
            }).ToArray();
            return new LocalRace(routes, track, new TrackQueries(track), race.Laps, race.GridRotation);
        }

        private static void Press(LocalRace race, ILookup<double, RecordedPress> presses)
        {
            foreach (var press in presses[race.Tick]) { if (press.Ability == "hop") race.PressHop(press.Seat); else race.PressThrust(press.Seat); }
        }

        private static bool Agrees(string id, LocalRace race, string hashes)
        {
            int at = (int)race.Tick * 16;
            string expected = at + 16 <= hashes.Length ? hashes.Substring(at, 16) : "(none)", actual = race.Hash();
            if (actual == expected) return true;
            Console.WriteLine($"{id}: FIRST DIVERGENCE at tick {race.Tick.ToString(CultureInfo.InvariantCulture)} (expected {expected}, actual {actual})");
            return false;
        }

        private static int Base64Length(int bytes) => 4 * ((bytes + 2) / 3);

        private static int Median(IEnumerable<int> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            return sorted[(sorted.Count + 1) / 2 - 1];
        }

        // Every race file of the folder (measure-net-sizes.mjs), replayed against its recorded hashes.
        private static int MeasureCheckpoints(string input, string json)
        {
            var files = Directory.GetFiles(input, "*.json.gz").OrderBy(f => f, StringComparer.Ordinal).ToList();
            if (files.Count == 0) throw new ArgumentException("no *.json.gz races in " + input);
            var circuits = CorpusCircuits(Root());
            var report = new JsonArray();
            var all = new List<CheckpointSize>();
            var allBytes = new List<int>();
            int failed = 0, anyTick = 0;
            Console.WriteLine("race, ticks, checkpoints | compact bytes p50 / max | any tick max | message p50 / max, compact | message p50 / max, JSON");
            foreach (string file in files)
            {
                string id = Path.GetFileName(file).Replace(".json.gz", "");
                var recorded = Load(file);
                var envelopes = Envelopes(file);
                var race = Build(id, recorded, circuits[recorded.Circuit]);
                var presses = recorded.Presses.ToLookup(p => p.Tick);
                var sizes = new List<CheckpointSize>();
                var bytes = new List<int>();
                int largest = 0;
                bool agrees = Agrees(id, race, recorded.Hashes);
                while (agrees && !race.Finished && race.Tick < recorded.Ticks)
                {
                    Press(race, presses);
                    race.Step();
                    race.DrainEvents();
                    agrees = Agrees(id, race, recorded.Hashes);
                    int length = CompactCheckpoint.Encode(race).Length;
                    largest = Math.Max(largest, length);
                    if (!envelopes.TryGetValue(race.Tick, out var envelope)) continue;
                    bytes.Add(length);
                    // `state` is a JSON string either way: the compact text goes between the quotes already counted.
                    sizes.Add(new CheckpointSize { Tick = race.Tick, Compact = envelope.Envelope + Base64Length(length), Json = envelope.Envelope - 2 + envelope.State });
                }
                if (!agrees || !race.Finished || race.Tick != recorded.Ticks || sizes.Count != envelopes.Count)
                {
                    if (agrees) Console.WriteLine($"{id}: ended at tick {race.Tick} of {recorded.Ticks} with {sizes.Count} of {envelopes.Count} checkpoints");
                    failed++;
                    continue;
                }
                all.AddRange(sizes);
                allBytes.AddRange(bytes);
                anyTick = Math.Max(anyTick, largest);
                Console.WriteLine($"{id}, {recorded.Ticks}, {sizes.Count} | {Median(bytes)} / {bytes.Max()} | {largest} | " +
                    $"{Median(sizes.Select(s => s.Compact))} / {sizes.Max(s => s.Compact)} | {Median(sizes.Select(s => s.Json))} / {sizes.Max(s => s.Json)}");
                report.Add(new JsonObject
                {
                    ["id"] = id, ["ticks"] = recorded.Ticks, ["largestAnyTick"] = largest,
                    ["checkpoints"] = new JsonArray(sizes.Select((s, i) => (JsonNode)new JsonObject
                        { ["tick"] = s.Tick, ["compactBytes"] = bytes[i], ["compactMessage"] = s.Compact, ["jsonMessage"] = s.Json }).ToArray()),
                });
            }
            if (all.Count > 0)
                Console.WriteLine($"all, {all.Count} checkpoints | {Median(allBytes)} / {allBytes.Max()} | {anyTick} | " +
                    $"{Median(all.Select(s => s.Compact))} / {all.Max(s => s.Compact)} | {Median(all.Select(s => s.Json))} / {all.Max(s => s.Json)}");
            Console.WriteLine(failed == 0 ? $"{files.Count} races, every tick matches" : $"{failed} of {files.Count} races do not match");
            if (json != null) File.WriteAllText(json, new JsonObject { ["races"] = report }.ToJsonString() + "\n");
            return failed == 0 ? 0 : 1;
        }

        private static Dictionary<double, (int Envelope, int State)> Envelopes(string path)
        {
            using var file = File.OpenRead(path);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            using var doc = JsonDocument.Parse(gzip);
            return doc.RootElement.GetProperty("checkpoints").EnumerateArray().ToDictionary(c => c.GetProperty("tick").GetDouble(),
                c => (c.GetProperty("envelope").GetInt32(), c.GetProperty("jsonState").GetInt32()));
        }

        // The states behind the version 2 checkpoint examples (fixtures/net/server/protocol): the race at the tick, and
        // the same race with a Hop queued, which no checkpoint may carry.
        private static int ExportCheckpoint(string id, int tick, string output)
        {
            string root = Root();
            var recorded = Load(Path.Combine(root, "fixtures", "net", "corpus-u2", id + ".json.gz"));
            if (tick >= recorded.Ticks) throw new ArgumentException($"{id} ends at tick {recorded.Ticks}");
            var race = Build(id, recorded, CorpusCircuits(root)[recorded.Circuit]);
            var presses = recorded.Presses.ToLookup(p => p.Tick);
            while (race.Tick < tick)
            {
                if (!Agrees(id, race, recorded.Hashes)) return 1;
                Press(race, presses);
                race.Step();
                race.DrainEvents();
            }
            if (!Agrees(id, race, recorded.Hashes)) return 1;
            JsonObject State() => new JsonObject { ["hash"] = race.Hash(), ["state"] = Convert.ToBase64String(CompactCheckpoint.Encode(race)) };
            var result = new JsonObject { ["race"] = id, ["tick"] = tick, ["checkpoint"] = State() };
            race.PressHop(0);
            result["queuedHop"] = State();
            File.WriteAllText(output, result.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Console.WriteLine($"{id} at tick {tick}: {output}");
            return 0;
        }
    }
}
