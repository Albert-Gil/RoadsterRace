using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using RoadsterRace.Core.Computer;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Host;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Divergence
{
    // AUD-01.1.6 (audit finding F3): managed memory allocated by one tick of a race, by source. Building the race, its
    // routes and its CPU drivers is not part of a tick and is not counted; neither is hashing, which only checks a race.
    public static partial class Program
    {
        private sealed class Allocated
        {
            public string Circuit;
            public long Presses, Computers, Step, Events, Largest;
            public int Ticks, ZeroTicks;
            public long Total => Presses + Computers + Step + Events;

            public void Add(Allocated other)
            {
                Presses += other.Presses; Computers += other.Computers; Step += other.Step; Events += other.Events;
                Ticks += other.Ticks; ZeroTicks += other.ZeroTicks; Largest = Math.Max(Largest, other.Largest);
            }
        }

        private static int Allocations(string[] args)
        {
            var races = new List<string>();
            string json = null;
            for (int i = 0; i < args.Length; i += 2)
            {
                string value = i + 1 < args.Length ? args[i + 1] : throw new ArgumentException(args[i] + " needs a value");
                switch (args[i])
                {
                    case "--race": races.Add(value); break;
                    case "--json": json = value; break;
                    default: throw new ArgumentException("unknown option " + args[i]);
                }
            }
            string stack = Environment.GetEnvironmentVariable("DOTNET_JitObjectStackAllocation") == "0" ? "off" : "on";
            Console.WriteLine($".NET {RuntimeInformation.FrameworkDescription}, {RuntimeInformation.ProcessArchitecture}, JIT object stack allocation {stack}");
            // Positive control: a counter that misses this would also report 0 for a race that allocates.
            long control = Control();
            if (control <= 0) { Console.WriteLine("CONTROL FAILED: a deliberate allocation was not counted"); return 1; }
            Console.WriteLine($"control: a deliberate 64-byte array counts as {control} B");

            string root = Root();
            var perRace = new SortedDictionary<string, Allocated>(StringComparer.Ordinal);
            int different = 0;
            foreach (string set in new[] { "corpus-u2", "solo-u2" })
            {
                string folder = Path.Combine(root, "fixtures", "net", set);
                using var index = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "index.json")));
                var circuits = Circuits(Tracks(root), index);
                foreach (string id in Listed(index))
                {
                    if (races.Count > 0 && !races.Contains(id)) continue;
                    string path = Path.Combine(folder, id + ".json.gz");
                    var recorded = set == "solo-u2" ? LoadSolo(path) : Load(path);
                    perRace[id] = Measure(id, recorded, circuits[recorded.Circuit], ref different);
                }
            }
            if (perRace.Count == 0) throw new ArgumentException("no such race");
            Console.WriteLine("circuit, races | B per tick: total = presses + CPU drivers + step + events | ticks without allocation | largest tick");
            var all = new Allocated();
            foreach (var circuit in perRace.Values.GroupBy(r => r.Circuit).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var sum = new Allocated();
                foreach (var race in circuit) sum.Add(race);
                all.Add(sum);
                Console.WriteLine($"{circuit.Key}, {circuit.Count()} | {Line(sum)}");
            }
            Console.WriteLine($"all, {perRace.Count} | {Line(all)}");
            var hosts = races.Count == 0 ? Hosts(root) : new JsonArray();
            if (different > 0) Console.WriteLine($"{different} races ended with another hash than recorded");
            if (json != null)
                File.WriteAllText(json, new JsonObject
                {
                    ["framework"] = RuntimeInformation.FrameworkDescription, ["architecture"] = RuntimeInformation.ProcessArchitecture.ToString(),
                    ["objectStackAllocation"] = stack, ["controlBytes"] = control, ["hosts"] = hosts,
                    ["races"] = new JsonArray(perRace.Select(p => (JsonNode)new JsonObject
                    {
                        ["id"] = p.Key, ["circuit"] = p.Value.Circuit, ["ticks"] = p.Value.Ticks, ["zeroTicks"] = p.Value.ZeroTicks,
                        ["presses"] = p.Value.Presses, ["computers"] = p.Value.Computers, ["step"] = p.Value.Step,
                        ["events"] = p.Value.Events, ["largestTick"] = p.Value.Largest,
                    }).ToArray()),
                }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            Console.WriteLine(all.Total == 0 ? $"{perRace.Count} races: 0 B in every warmed tick" : $"{perRace.Count} races allocate {all.Total} B in {all.Ticks - all.ZeroTicks} of {all.Ticks} warmed ticks");
            return all.Total == 0 && different == 0 ? 0 : 1;
        }

        private static string Line(Allocated a)
        {
            string Per(long bytes) => (bytes / (double)a.Ticks).ToString("F1", CultureInfo.InvariantCulture);
            return $"{Per(a.Total)} = {Per(a.Presses)} + {Per(a.Computers)} + {Per(a.Step)} + {Per(a.Events)} | {a.ZeroTicks} of {a.Ticks} | {a.Largest} B";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long Control()
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            GC.KeepAlive(new byte[64]);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }

        // Building a race leaves this thread an open allocation block of up to 8 KB. When the background collector closes it,
        // the counter sometimes adds the unused rest, in whichever tick that happens: seen in about 1 run of 5, in another
        // race each time, and never with DOTNET_gcConcurrent=0. Closing the block here leaves nothing to add.
        private static void CloseAllocationBlock() => GC.Collect(0);

        // One warm-up race, then the measured one: both new, with the same routes.
        private static Allocated Measure(string id, Recorded recorded, TrackDefinition track, ref int different)
        {
            var compiler = new RouteCompiler(track);
            var routes = recorded.Lines.Select((line, seat) =>
            {
                var compiled = compiler.Compile(line);
                return compiled.Ok ? compiled.Route : throw new ArgumentException($"{id}: the line of seat {seat} does not compile: {compiled.Message}");
            }).ToList();
            bool solo = recorded.ComputerPresses != null;
            if (solo) routes.AddRange(Enumerable.Range(0, 3).Select(i => ComputerPlanner.Plan(compiler, recorded.Difficulty, i, recorded.Seed)));
            var queries = new TrackQueries(track);
            var presses = recorded.Presses.OrderBy(p => p.Tick).ToArray();
            Allocated result = null;
            for (int pass = 0; pass < 2; pass++)
            {
                result = new Allocated { Circuit = recorded.Circuit };
                var race = new LocalRace(routes, track, queries, recorded.Laps, recorded.GridRotation);
                var computers = solo ? new ComputerController(race) : null;
                int next = 0;
                CloseAllocationBlock();
                while (!race.Finished && race.Tick < recorded.Ticks)
                {
                    long start = GC.GetAllocatedBytesForCurrentThread();
                    for (; next < presses.Length && presses[next].Tick <= race.Tick; next++)
                    {
                        if (presses[next].Ability == "hop") race.PressHop(presses[next].Seat);
                        else race.PressThrust(presses[next].Seat);
                    }
                    long pressed = GC.GetAllocatedBytesForCurrentThread();
                    computers?.Step();
                    long decided = GC.GetAllocatedBytesForCurrentThread();
                    race.Step();
                    long stepped = GC.GetAllocatedBytesForCurrentThread();
                    race.DrainEvents();
                    long drained = GC.GetAllocatedBytesForCurrentThread();
                    result.Presses += pressed - start;
                    result.Computers += decided - pressed;
                    result.Step += stepped - decided;
                    result.Events += drained - stepped;
                    result.Largest = Math.Max(result.Largest, drained - start);
                    result.Ticks++;
                    if (drained == start) result.ZeroTicks++;
                }
                if (pass == 1 && !Agrees(id, race, recorded.Hashes)) different++;
            }
            return result;
        }

        // The audit's own method: everything RaceHost.Step does for the four-car races of the Unity Tahoe pack, which
        // includes comparing the race with its recording on every 60th tick. That check is a diagnostic, reported apart.
        private static JsonArray Hosts(string root)
        {
            var report = new JsonArray();
            string pack = Path.Combine(root, "unity", "Assets", "RoadsterRace", "Art", "Resources", "Race", "Tahoe.bytes");
            using var file = File.OpenRead(pack);
            using var gzip = new GZipStream(file, CompressionMode.Decompress);
            var script = RaceScript.Read(gzip);
            foreach (var race in script.Races.Where(r => r.Cars == 4))
            {
                var routes = RaceHost.Plan(script, race);
                long total = 0, checks = 0;
                int ticks = 0, checkTicks = 0;
                bool matches = false;
                for (int pass = 0; pass < 2; pass++)
                {
                    total = checks = ticks = checkTicks = 0;
                    var host = new RaceHost(script, race, routes);
                    CloseAllocationBlock();
                    while (!host.Finished)
                    {
                        long start = GC.GetAllocatedBytesForCurrentThread();
                        host.Step();
                        long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
                        total += bytes;
                        ticks++;
                        if (!host.HashMicroseconds.HasValue) continue;
                        checks += bytes;
                        checkTicks++;
                    }
                    matches = host.Check.Matches;
                }
                Console.WriteLine($"RaceHost {race.Id}: {total} B in {ticks} ticks, of which {checks} B in the {checkTicks} ticks that check the recording; " +
                    (matches ? "matches" : "DIFFERS"));
                report.Add(new JsonObject { ["id"] = race.Id, ["bytes"] = total, ["ticks"] = ticks, ["checkTickBytes"] = checks, ["checkTicks"] = checkTicks, ["matches"] = matches });
            }
            return report;
        }
    }
}
