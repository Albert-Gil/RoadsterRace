using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using RoadsterRace.Bots;
using Xunit;

namespace RoadsterRace.Room.Tests
{
    /// <summary>The NET-03.1.5 measurement: only on request, because it takes about an hour and needs a quiet machine.</summary>
    [AttributeUsage(AttributeTargets.Method)]
    internal sealed class OnRequestAttribute : FactAttribute
    {
        public OnRequestAttribute() { if (LoadTests.Mode == null) Skip = "Runs with NET_LOAD=pc or NET_LOAD=ci (docs/benchmarks/2026-12-25-net-03-1-5-load.md)."; }
    }

    [Collection(SocketCollection.Name)]
    public sealed class LoadTests
    {
        // NET_LOAD: "pc" for everything, "ci" for one round without six laps, "costs" for the parts of a tick alone.
        // Folders count from the repository. NET_LOAD_OUT: for the results. NET_LOAD_SIX_LAPS: the races/ folder of measure-net-sizes.mjs.
        // NET_LOAD_ONLY: plays only the scenarios whose name starts with it, and judges only those.
        internal static string Mode => Setting("NET_LOAD");
        private static string Setting(string name) => Environment.GetEnvironmentVariable(name) is string { Length: > 0 } value ? value : null;
        private static readonly string Repository = Path.GetDirectoryName(Fixtures.Root);
        private const string Newport = "coastal-launch";

        /// <summary>The whole path in real time: another process, every window filled, and both ends counting the same bytes.</summary>
        [Fact]
        public async Task CountsEveryByteOfTwoRoomsAndAReconnect()
        {
            var scenario = new LoadScenario
            {
                Name = "check", Rooms = new[] { "coastal-launch-2p-1l", "coastal-launch-3p-1l" },
                Change = (room, race) => { if (room == 1) { race.Kind = "reconnect"; race.Bots.Add(new LoadBot { Seat = 1, DropAt = 300, Away = 200 }); } },
            };
            var output = await scenario.Play(Recordings.Load(Repository));
            Assert.All(scenario.Result.Races, r => { Assert.Empty(r.Report.Problems); Assert.True(r.Report.Finished); });
            Assert.Equal(new[] { 0, 1 }, scenario.Result.Races.Select(r => r.Report.Reconnects));
            Assert.Equal("{\"confirmedByBots\":1,\"unconfirmedByBots\":0,\"equalToAcceptedPresses\":1,\"differentFromAcceptedPresses\":0}", output["summary"]["resumedStates"].ToJsonString());
            var connections = scenario.Result.Races.SelectMany(r => r.Players).SelectMany(p => p).ToArray();
            Assert.Equal(6, connections.Length);
            foreach (var traffic in connections)
            {
                Assert.True(traffic.Down[Window.Join].Payload > 10_000, "no start");
                Assert.True(traffic.Down[Window.Racing].Messages > 0 && traffic.Up[Window.Racing].Messages > 0, "no racing traffic");
                if (traffic.Broken) continue;
                // Counted twice, in the messages and in the bytes of the TCP stream. The server adds its closing message, and
                // the .NET client a sign of life of 6 bytes every 30 seconds.
                Assert.InRange(traffic.SocketIn.Value - traffic.HandshakeIn - traffic.Down.Values.Sum(f => f.Payload + f.Framing), 2, 60);
                Assert.InRange(traffic.SocketOut.Value - traffic.HandshakeOut - traffic.Up.Values.Sum(f => f.Payload + f.Framing), 0, 12);
            }
            var returned = Assert.Single(connections, t => t.Returning);
            Assert.True(returned.StateAt >= returned.StartAt && returned.StartAt > returned.BeganAt);
            // The server counts what it sends itself. Only the connection that was dropped can have lost some of it.
            Assert.InRange((long)output["summary"]["payloadSentByServer"] - (long)output["summary"]["payloadReceivedByBots"], 0, 10_000);
            Assert.Equal(0, scenario.Stats.RoomsFailed);
        }

        /// <summary>The same windows without a clock, against a sum made outside the bots.</summary>
        [Fact]
        public void PutsEveryMessageInItsWindow()
        {
            var race = new BotTests.VirtualRace(RecordedRace.Load("coastal-launch-2p-1l"));
            race.Run();
            foreach (var bot in race.Bots)
            {
                var traffic = Assert.Single(bot.Traffic);
                var events = bot.Segments.Single().Events;
                // The `finish` is one of the events; pongs are not among them.
                Assert.Equal(events.Count, traffic.RacingTypes.Where(t => t.Key != nameof(Pong)).Sum(t => t.Value.Messages));
                Assert.Equal(1, traffic.RacingTypes[nameof(Finish)].Messages);
                Assert.Equal(events.OfType<Checkpoint>().Sum(c => (long)Server.ServerMessageWriter.Write(c).Length), traffic.RacingTypes[nameof(Checkpoint)].Payload);
                Assert.Equal(2, traffic.Down[Window.Join].Messages);
                // Three pings at the start and then one every half second, for three seconds.
                Assert.InRange(traffic.Down[Window.Countdown].Messages, 7, 9);
                Assert.Equal(0, traffic.Down[Window.After].Messages);
                Assert.Equal(race.Race.Ticks, traffic.FinishTick);
            }
        }

        [OnRequest]
        public async Task Measure()
        {
            string folder = Path.Combine(Repository, Setting("NET_LOAD_OUT") ?? Path.Combine("artifacts", "net-03-1-5", Mode));
            string only = Setting("NET_LOAD_ONLY") ?? "";
            Directory.CreateDirectory(folder);
            // A run that was stopped goes on after its last finished scenario. For a new measurement, use an empty folder.
            bool started = File.Exists(Path.Combine(folder, "six-laps.jsonl"));
            void Write(string file, JsonObject line) => File.AppendAllText(Path.Combine(folder, file), line.ToJsonString() + "\n");
            Write("machine.jsonl", Machine());

            // ---- The parts of a tick, and with them the circuit that costs the most.
            string[] circuits = Fixtures.Tracks.Keys.OrderBy(c => c, StringComparer.Ordinal).ToArray();
            // One uncounted round first: the runtime improves its code while it runs, and the first circuits would pay for it.
            foreach (string c in circuits) TickCosts.Measure(RecordedRace.Load(c + "-6p-1l"), 2);
            var costs = circuits.Select(c => TickCosts.Measure(RecordedRace.Load(c + "-6p-1l"), Mode == "ci" ? 3 : 6)).ToArray();
            if (!started) foreach (var cost in costs) Write("tick-costs.jsonl", cost);
            if (!started) foreach (string c in new[] { Newport, "lax" }) Write("tick-costs.jsonl", TickCosts.Measure(RecordedRace.Load(c + "-4p-1l"), Mode == "ci" ? 3 : 6));
            if (!started) foreach (int bytes in new[] { 130, 2300 }) Write("send-costs.jsonl", await TickCosts.MeasureSend(bytes, 20_000));
            string heaviest = (string)costs.OrderByDescending(c => (double)c["stepMeanUs"]).First()["circuit"];
            // LAX has the largest `start` and the longest race.
            var heavy = new[] { "lax", heaviest }.Distinct().ToArray();
            if (Mode == "costs") return;

            // ---- Six laps on every circuit, in virtual time.
            string sixLaps = Path.Combine(Repository, Setting("NET_LOAD_SIX_LAPS") ?? Path.Combine("artifacts", "net-03-1-1", "races"));
            string Six(string circuit) => Path.Combine(sixLaps, circuit + "-6p-6l.json.gz");
            var problems = new List<string>();
            bool virtualLaps = Mode == "pc" && "virtual six laps".StartsWith(only, StringComparison.Ordinal);
            if (virtualLaps) problems.AddRange(await PlayMissing(Path.Combine(folder, "six-laps.jsonl"), "race", circuits.Select(c => c + "-6p-6l").ToArray(),
                race => Task.FromResult(SixLaps(RecordedRace.LoadFile(Path.Combine(sixLaps, race + ".json.gz")))), SixLapProblems));

            // ---- Real time.
            var recordings = Recordings.Load(Repository);
            var scenarios = new List<LoadScenario>();
            int rounds = Mode == "ci" ? 1 : 3;
            for (int round = 1; round <= rounds; round++)
                foreach (string circuit in heavy.Prepend(Newport))
                    foreach (int seats in new[] { 4, 6 })
                        // The second heavy circuit only alone and at the most, to keep the whole run near an hour.
                        foreach (int rooms in circuit == Newport || circuit == "lax" ? new[] { 1, 2, 3, 4 } : new[] { 1, 4 })
                            scenarios.Add(new LoadScenario { Name = $"normal {circuit} {seats} seats {rooms} rooms, round {round}", Rooms = Enumerable.Repeat($"{circuit}-{seats}p-1l", rooms).ToArray() });
            // By then every other line of the four rooms is checked.
            const double Together = 6000;
            var four = Enumerable.Repeat("lax-6p-1l", 4).ToArray();
            void Slow(LoadRace race) { race.Kind = "slow-reader"; race.Bots.Add(new LoadBot { Seat = 2, ReadPause = 250 }); }
            void All(LoadRace race) { race.Kind = "joint-reconnect"; for (int seat = 0; seat < 6; seat++) race.Bots.Add(new LoadBot { Seat = seat, DropAt = 1500, Away = 800 }); }
            scenarios.Add(new LoadScenario { Name = "load together", Rooms = four, LastJoinMs = _ => Together });
            // Checkpoints are 300 ticks apart, so with 75 between the rooms none of them meet.
            scenarios.Add(new LoadScenario { Name = "load staggered", Rooms = four, LastJoinMs = room => Together + room * 1250 });
            scenarios.Add(new LoadScenario { Name = "load one slow reader", Rooms = four, LastJoinMs = _ => Together, Change = (room, race) => { if (room == 0) Slow(race); } });
            scenarios.Add(new LoadScenario { Name = "load one joint reconnect", Rooms = four, LastJoinMs = _ => Together, Change = (room, race) => { if (room == 1) All(race); } });
            scenarios.Add(new LoadScenario { Name = "load both", Rooms = four, LastJoinMs = _ => Together, Change = (room, race) => { if (room == 0) Slow(race); if (room == 1) All(race); } });
            scenarios.Add(new LoadScenario { Name = "load both staggered", Rooms = four, LastJoinMs = room => Together + room * 1250, Change = (room, race) => { if (room == 0) Slow(race); if (room == 1) All(race); } });
            if (Mode == "pc")
            {
                scenarios.Add(new LoadScenario { Name = "six laps", Rooms = heavy.Prepend(Newport).Select(Six).ToArray() });
                // Small buffers on both sides, or the operating system would keep what the player does not read for most of the race.
                scenarios.Add(new LoadScenario
                {
                    Name = "blocked six laps", Rooms = new[] { Six("lax"), Six("lax") }, Options = o => o.SendBufferBytes = 4096, LastJoinMs = _ => Together,
                    Change = (room, race) => { if (room == 0) { race.Kind = "blocked"; race.Bots.Add(new LoadBot { Seat = 2, BlocksAt = 600, ReceiveBufferBytes = 4096 }); } },
                });
            }

            // Everything is compiled by the runtime before the first figure counts.
            await new LoadScenario { Name = "warm-up", Rooms = new[] { "coastal-launch-6p-1l", "coastal-launch-4p-1l" } }.Play(recordings);
            var selected = scenarios.Where(s => s.Name.StartsWith(only, StringComparison.Ordinal)).ToDictionary(s => s.Name);
            Assert.True(virtualLaps || selected.Count > 0, $"NET_LOAD_ONLY={only} selects nothing.");
            problems.AddRange(await PlayMissing(Path.Combine(folder, "scenarios.jsonl"), "name", selected.Keys, name => selected[name].Play(recordings), ScenarioProblems));
            File.AppendAllLines(Path.Combine(folder, "problems.txt"), problems);
            Assert.Empty(problems);
        }

        /// <summary>
        /// Plays the cases that have no row in the file yet and then judges every selected row as it is stored, those of earlier
        /// runs included. Review finding F5: a run that was resumed must not pass over what failed before it. A stored failure
        /// stays one; to measure again, use an empty folder.
        /// </summary>
        private static async Task<List<string>> PlayMissing(string file, string key, IReadOnlyCollection<string> cases, Func<string, Task<JsonObject>> play, Func<JsonObject, IEnumerable<string>> judge)
        {
            ILookup<string, JsonObject> Rows() => (File.Exists(file) ? File.ReadAllLines(file) : Array.Empty<string>()).Select(l => JsonNode.Parse(l).AsObject()).ToLookup(row => (string)row[key]);
            var problems = new List<string>();
            var stored = Rows();
            foreach (string missing in cases.Where(c => !stored.Contains(c)))
            {
                try { File.AppendAllText(file, (await play(missing)).ToJsonString() + "\n"); }
                // The other cases still count, and the run fails at the end.
                catch (Exception e) { problems.Add($"{missing}: {e.GetType().Name} {e.Message}"); }
            }
            stored = Rows();
            foreach (string name in cases)
            {
                if (!stored.Contains(name)) problems.Add(name + ": no result");
                foreach (var row in stored[name]) problems.AddRange(judge(row).Select(p => $"{name}{p}"));
            }
            return problems;
        }

        private static IEnumerable<string> ScenarioProblems(JsonObject row)
        {
            var reports = row["bots"]["races"].AsArray().Select(r => r["report"]).ToArray();
            foreach (var report in reports)
            {
                foreach (var problem in report["problems"].AsArray()) yield return $", {report["kind"]}: {problem}";
                if (!(bool)report["finished"]) yield return $", {report["kind"]}: not finished";
            }
            if (reports.Length != (int)row["rooms"]) yield return $": {reports.Length} races in {row["rooms"]} rooms";
            if ((long)row["server"]["rooms"]["failed"] > 0) yield return ": a room failed";
        }

        private static IEnumerable<string> SixLapProblems(JsonObject row) =>
            (int)row["problems"] > 0 ? new[] { $": {row["problems"]} problems" } : Array.Empty<string>();

        /// <summary>The published row of a scenario, changed as the test says, in a folder that a second run goes on with.</summary>
        [Fact]
        public async Task AResumedMeasurementStillFailsForWhatIsStoredOrMissing()
        {
            using var published = new StreamReader(new GZipStream(File.OpenRead(Path.Combine(Repository, "docs", "benchmarks", "results", "net-03-1-5", "pc", "scenarios.jsonl.gz")), CompressionMode.Decompress));
            string good = published.ReadLine();
            string name = (string)JsonNode.Parse(good)["name"];
            string folder = Directory.CreateTempSubdirectory("net-load-").FullName;
            try
            {
                int files = 0;
                async Task<List<string>> Resume(Action<JsonObject> change, params string[] others)
                {
                    string file = Path.Combine(folder, $"{++files}.jsonl");
                    var row = JsonNode.Parse(good).AsObject();
                    change(row);
                    File.WriteAllText(file, row.ToJsonString() + "\n");
                    var played = new List<string>();
                    var problems = await PlayMissing(file, "name", others.Prepend(name).ToArray(), missing =>
                    {
                        played.Add(missing);
                        if (missing == "breaks") throw new TimeoutException("too slow");
                        var next = JsonNode.Parse(good).AsObject();
                        next["name"] = missing;
                        return Task.FromResult(next);
                    }, ScenarioProblems);
                    // What is stored is never played again, whatever it says.
                    Assert.Equal(others, played);
                    Assert.Equal(others.Count(o => o != "breaks") + 1, File.ReadAllLines(file).Length);
                    return problems;
                }
                JsonNode Report(JsonObject row) => row["bots"]["races"][0]["report"];
                Assert.Empty(await Resume(_ => { }));
                Assert.Empty(await Resume(_ => { }, "next"));
                Assert.Equal(new[] { name + ", steady: bot 0: no checksum for tick 30" }, await Resume(row => Report(row)["problems"].AsArray().Add("bot 0: no checksum for tick 30"), "next"));
                Assert.Equal(new[] { name + ", steady: not finished" }, await Resume(row => Report(row)["finished"] = false));
                Assert.Equal(new[] { name + ": a room failed" }, await Resume(row => row["server"]["rooms"]["failed"] = 1));
                Assert.Equal(new[] { name + ": 0 races in 1 rooms" }, await Resume(row => row["bots"]["races"].AsArray().Clear()));
                Assert.Equal(new[] { "breaks: TimeoutException too slow", "breaks: no result" }, await Resume(_ => { }, "breaks", "next"));
            }
            finally { Directory.Delete(folder, recursive: true); }
        }

        /// <summary>Traffic of a race without a clock. The answers to pings are a little shorter here than in real time, where they carry a part of a tick.</summary>
        private static JsonObject SixLaps(RecordedRace recorded)
        {
            var race = new BotTests.VirtualRace(recorded);
            while (!race.Finished)
            {
                race.Step();
                if (race.Tick >= 0 && race.Hash() != recorded.Hash(race.Tick)) throw new InvalidOperationException($"{recorded.Id}: another state at tick {race.Tick}");
            }
            var traffic = race.Bots.Select(b => b.Traffic.Single()).ToArray();
            JsonObject Rate(Func<Traffic, Flow> flow) => LoadScenario.Spread(traffic.Select(t => (flow(t).Payload + flow(t).Framing) * 60.0 / recorded.Ticks));
            return new JsonObject
            {
                ["race"] = recorded.Id, ["ticks"] = recorded.Ticks, ["presses"] = recorded.Presses.Count, ["problems"] = race.Bots.Sum(b => b.Problems.Count),
                ["racingDownBytesPerSecond"] = Rate(t => t.Down[Window.Racing]), ["racingUpBytesPerSecond"] = Rate(t => t.Up[Window.Racing]),
                ["byType"] = new JsonObject(traffic[0].RacingTypes.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => new KeyValuePair<string, JsonNode>(k, Rate(t => t.RacingTypes[k])))),
                ["startDownBytes"] = LoadScenario.Spread(traffic.Select(t => (double)(t.Down[Window.Join].Payload + t.Down[Window.Join].Framing))),
            };
        }

        private static JsonObject Machine()
        {
            string Run(string file, params string[] arguments)
            {
                var start = new ProcessStartInfo(file) { RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Repository };
                foreach (string argument in arguments) start.ArgumentList.Add(argument);
                using var process = Process.Start(start);
                string text = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                return text.Trim();
            }
            return new JsonObject
            {
                ["utc"] = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm"), ["mode"] = Mode, ["commit"] = Run("git", "rev-parse", "HEAD"), ["changedFiles"] = Run("git", "status", "--porcelain", "--", "dotnet", "unity/Assets/RoadsterRace/Core").Length > 0,
                ["os"] = RuntimeInformation.OSDescription, ["runtime"] = RuntimeInformation.FrameworkDescription, ["architecture"] = RuntimeInformation.ProcessArchitecture.ToString(),
                ["cpu"] = OperatingSystem.IsWindows() ? Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") : File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name", StringComparison.Ordinal)),
                ["processors"] = Environment.ProcessorCount, ["serverGc"] = GCSettings.IsServerGC, ["latencyMode"] = GCSettings.LatencyMode.ToString(),
            };
        }
    }
}
