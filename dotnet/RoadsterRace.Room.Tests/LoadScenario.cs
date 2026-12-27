using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using RoadsterRace.Bots;
using RoadsterRace.Server;

namespace RoadsterRace.Room.Tests
{
    /// <summary>
    /// NET-03.1.5: races in real time against a new server in this process, with the bots in a process of their own, so that the
    /// processor time and memory measured here are the server's. The rooms are opened through <see cref="RaceServer.Open"/>,
    /// which no message or option can reach.
    /// </summary>
    internal sealed class LoadScenario
    {
        public string Name;
        /// <summary>One room per recording; see <see cref="Recordings.Race"/>.</summary>
        public string[] Rooms;
        /// <summary>When the last player of each room joins, by room; null for as soon as possible.</summary>
        public Func<int, double?> LastJoinMs = _ => null;
        /// <summary>The kind and the bots of a room that do more than play.</summary>
        public Action<int, LoadRace> Change = (_, race) => { };
        public Action<ServerOptions> Options = _ => { };

        public JsonObject Output;
        public LoadResult Result;
        public ServerStats Stats;

        /// <summary>Plays the races and returns every figure.</summary>
        public async Task<JsonObject> Play(Recordings recordings)
        {
            string plan = Path.GetTempFileName(), answer = Path.GetTempFileName();
            var log = new StringWriter();
            var options = new ServerOptions { Port = 0 };
            Options(options);
            var races = Rooms.Select(recordings.Race).ToArray();
            var accepted = races.Select(_ => new AcceptedPresses()).ToArray();
            using var self = Process.GetCurrentProcess();
            Collect();
            long heapBefore = GC.GetTotalMemory(false), workingSetBefore = Environment.WorkingSet;
            var pauseBefore = GC.GetTotalPauseDuration();
            var collectionsBefore = Enumerable.Range(0, 3).Select(GC.CollectionCount).ToArray();
            var samples = new List<(double At, bool AllRacing, double CpuMs, long Allocated, long Heap, long WorkingSet, long Ticks)>();
            double largestPauseMs = 0;
            try
            {
                var server = await RaceServer.StartAsync(options, Fixtures.Newport, log);
                Stats = server.Parts.Stats;
                RoomHost[] hosts;
                await using (server)
                {
                    long now = Stopwatch.GetTimestamp();
                    hosts = races.Select((race, i) =>
                    {
                        var setup = new RoomSetup("LOAD" + i, Fixtures.Tracks[race.Circuit], race.Lines.Length, race.Laps, race.GridRotation);
                        return server.Open(setup, new AcceptedPresses.Room(setup, accepted[i]), now);
                    }).ToArray();
                    foreach (var host in hosts) host.RunOwnThread();
                    File.WriteAllText(plan, JsonSerializer.Serialize(new LoadPlan
                    {
                        Server = server.Address,
                        Races = Rooms.Select((recording, i) => { var race = new LoadRace { Room = "LOAD" + i, Recording = recording, LastJoinMs = LastJoinMs(i) }; Change(i, race); return race; }).ToList(),
                    }, Load.Json));
                    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(Fixtures.Root) };
                    foreach (string argument in new[] { Path.Combine(AppContext.BaseDirectory, "RoadsterRace.Bots.dll"), "--load", plan, "--json", answer }) start.ArgumentList.Add(argument);
                    using var bots = Process.Start(start);
                    var errors = bots.StandardError.ReadToEndAsync();
                    _ = bots.StandardOutput.ReadToEndAsync();
                    var clock = Stopwatch.StartNew();
                    long lastCollection = GC.GetGCMemoryInfo(GCKind.Any).Index;
                    var patience = TimeSpan.FromSeconds(120 + 180 * races.Max(r => r.Laps));
                    while (!bots.HasExited)
                    {
                        self.Refresh();
                        samples.Add((clock.Elapsed.TotalSeconds, hosts.All(h => h.Room.Clock > 0 && !h.Room.Finished), self.TotalProcessorTime.TotalMilliseconds,
                            GC.GetTotalAllocatedBytes(), GC.GetTotalMemory(false), Environment.WorkingSet, hosts.Sum(h => Math.Max(0, h.Room.Clock))));
                        var collection = GC.GetGCMemoryInfo(GCKind.Any);
                        if (collection.Index != lastCollection) { lastCollection = collection.Index; largestPauseMs = Math.Max(largestPauseMs, LongestPauseMs(collection)); }
                        if (clock.Elapsed > patience) { bots.Kill(); throw new TimeoutException(Name); }
                        await Task.WhenAny(bots.WaitForExitAsync(), Task.Delay(500));
                    }
                    string text = File.ReadAllText(answer);
                    if (text.Length == 0) throw new InvalidOperationException($"{Name}: the bots failed: {await errors}");
                    Result = JsonSerializer.Deserialize<LoadResult>(text, Load.Json);
                    var closing = Stopwatch.StartNew();
                    while (server.OpenRooms > 0 && closing.Elapsed < TimeSpan.FromSeconds(5)) await Task.Delay(10);
                }
                var pauses = GC.GetTotalPauseDuration() - pauseBefore;
                var collections = Enumerable.Range(0, 3).Select(g => (JsonNode)(GC.CollectionCount(g) - collectionsBefore[g])).ToArray();
                var statistics = Stats.Snapshot(0, 0);
                statistics.Remove("memory");
                statistics.Remove("uptimeSeconds");
                var racing = samples.Where(s => s.AllRacing).ToArray();
                var (first, last) = racing.Length > 1 ? (racing[0], racing[^1]) : (default, default);
                double seconds = last.At - first.At;
                long ticks = last.Ticks - first.Ticks;
                hosts = null;
                Collect();
                Output = new JsonObject
                {
                    ["name"] = Name, ["rooms"] = Rooms.Length, ["seats"] = new JsonArray(races.Select(r => (JsonNode)r.Lines.Length).ToArray()),
                    ["races"] = new JsonArray(races.Select(r => (JsonNode)r.Id).ToArray()), ["lineWorkers"] = options.LineWorkers, ["sendBufferBytes"] = options.SendBufferBytes,
                    ["whileAllRace"] = seconds <= 0 ? null : new JsonObject
                    {
                        ["seconds"] = Math.Round(seconds, 1), ["ticks"] = ticks, ["cpuMsPerSecond"] = Math.Round((last.CpuMs - first.CpuMs) / seconds, 2),
                        ["cpuUsPerRoomTick"] = Math.Round((last.CpuMs - first.CpuMs) * 1000 / ticks, 1), ["allocatedBytesPerRoomTick"] = (last.Allocated - first.Allocated) / ticks,
                    },
                    ["memory"] = new JsonObject
                    {
                        ["heapBefore"] = heapBefore, ["heapAfter"] = GC.GetTotalMemory(false), ["heapMax"] = samples.Max(s => s.Heap),
                        ["workingSetBefore"] = workingSetBefore, ["workingSetMax"] = samples.Max(s => s.WorkingSet), ["workingSetAfter"] = Environment.WorkingSet,
                        ["collections"] = new JsonArray(collections), ["pauseMs"] = Math.Round(pauses.TotalMilliseconds, 2), ["largestPauseSeenMs"] = Math.Round(largestPauseMs, 2),
                        ["seconds"] = new JsonArray(samples.Where((_, i) => i % 10 == 0).Select(s => (JsonNode)Math.Round(s.At)).ToArray()),
                        ["heapKb"] = new JsonArray(samples.Where((_, i) => i % 10 == 0).Select(s => (JsonNode)(s.Heap / 1024)).ToArray()),
                        ["workingSetKb"] = new JsonArray(samples.Where((_, i) => i % 10 == 0).Select(s => (JsonNode)(s.WorkingSet / 1024)).ToArray()),
                    },
                    ["server"] = statistics,
                };
                // Only now, so that the replay is in none of the figures above.
                int different = 0;
                for (int i = 0; i < races.Length; i++)
                {
                    var report = Result.Races[i].Report;
                    var wrong = accepted[i].Differences(report.Resumed, races[i].Circuit, races[i].Lines, races[i].Laps, races[i].GridRotation);
                    report.Problems.AddRange(wrong);
                    different += wrong.Count;
                }
                Output["summary"] = Summary();
                Output["summary"]["resumedStates"] = new JsonObject
                {
                    ["confirmedByBots"] = Result.Races.Sum(r => r.Report.BootstrapsConfirmed), ["unconfirmedByBots"] = Result.Races.Sum(r => r.Report.BootstrapsUnconfirmed),
                    ["equalToAcceptedPresses"] = Result.Races.Sum(r => r.Report.Resumed.Count) - different, ["differentFromAcceptedPresses"] = different,
                };
                Output["bots"] = JsonSerializer.SerializeToNode(Result, Load.Json);
                return Output;
            }
            finally { File.Delete(plan); File.Delete(answer); }
        }

        private static double LongestPauseMs(GCMemoryInfo collection)
        {
            double longest = 0;
            foreach (var pause in collection.PauseDurations) longest = Math.Max(longest, pause.TotalMilliseconds);
            return longest;
        }

        private static void Collect() { for (int i = 0; i < 2; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); } GC.Collect(); }

        private static long Bytes(Flow flow) => flow.Payload + flow.Framing;

        /// <summary>The three windows. A seat that lost its connection is not in the racing rate: while away it receives nothing.</summary>
        private JsonObject Summary()
        {
            var players = Result.Races.SelectMany(r => r.Players).ToArray();
            var firsts = players.Select(p => p[0]).ToArray();
            var steady = players.Where(p => p.Count == 1 && p[0].FinishTick > 0).Select(p => p[0]).ToArray();
            var returns = players.SelectMany(p => p.Skip(1)).Where(t => t.StateAt != null).ToArray();
            JsonObject Rates(Func<Traffic, Dictionary<Window, Flow>> way) => Spread(steady.Select(t => Bytes(way(t)[Window.Racing]) * (double)RoomSetup.TicksPerSecond / t.FinishTick.Value));
            // Everything the connections carried, counted below the WebSocket.
            var whole = players.Where(p => p.All(t => t.SocketIn != null)).ToArray();
            double origin = Result.Races.Min(r => r.Players.Min(p => p[0].StartAt ?? double.MaxValue));
            return new JsonObject
            {
                ["problems"] = Result.Races.Sum(r => r.Report.Problems.Count), ["finished"] = Result.Races.Count(r => r.Report.Finished),
                ["recordings"] = new JsonArray(Result.Races.Select(r => (JsonNode)(r.Report.Kind + ": " + r.Report.Recording)).ToArray()),
                ["pressesRetimed"] = Result.Races.Sum(r => r.Report.Retimed), ["reconnects"] = Result.Races.Sum(r => r.Report.Reconnects), ["cutByServer"] = Result.Races.Sum(r => r.Report.CutByServer),
                ["startOffsetsMs"] = new JsonArray(Result.Races.Select(r => (JsonNode)Math.Round(r.Players.Min(p => p[0].StartAt ?? double.NaN) - origin, 1)).ToArray()),
                ["racingSeats"] = steady.Length, ["racingDownBytesPerSecond"] = Rates(t => t.Down), ["racingUpBytesPerSecond"] = Rates(t => t.Up),
                ["startDownBytes"] = Spread(firsts.Select(t => (double)Bytes(t.Down[Window.Join]))), ["startUpBytes"] = Spread(firsts.Select(t => (double)Bytes(t.Up[Window.Join]))),
                // A room starts once its last line is checked, so only the last player's time shows the server's own part.
                ["lastPlayerJoinToStartMs"] = Spread(Result.Races.Select(r => r.Players.Max(p => p[0].BeganAt)).Zip(Result.Races.Select(r => r.Players.Max(p => p[0].StartAt)), (b, s) => (s - b) ?? double.NaN)),
                ["rejoinDownBytes"] = Spread(returns.Select(t => (double)Bytes(t.Down[Window.Join]))), ["rejoinUpBytes"] = Spread(returns.Select(t => (double)Bytes(t.Up[Window.Join]))),
                ["rejoinToStartMs"] = Spread(returns.Select(t => t.StartAt.Value - t.BeganAt.Value)), ["rejoinToStateMs"] = Spread(returns.Select(t => t.StateAt.Value - t.BeganAt.Value)),
                ["sessionSocketInBytes"] = Spread(whole.Select(p => (double)p.Sum(t => t.SocketIn.Value))), ["sessionSocketOutBytes"] = Spread(whole.Select(p => (double)p.Sum(t => t.SocketOut.Value))),
                ["sessionInPerRaceSecond"] = Spread(whole.Where(p => p[^1].FinishTick > 0).Select(p => p.Sum(t => t.SocketIn.Value) * 60.0 / p[^1].FinishTick.Value)),
                // Both ends count the same messages; a difference would mean lost or miscounted bytes. Only meaningful when no connection broke.
                ["payloadSentByServer"] = Stats.BytesOut, ["payloadReceivedByBots"] = players.SelectMany(p => p).Sum(t => t.Down.Values.Sum(f => f.Payload)),
                ["unexplainedSocketBytesIn"] = Spread(whole.SelectMany(p => p).Where(t => !t.Broken).Select(t => (double)(t.SocketIn.Value - t.HandshakeIn - t.Down.Values.Sum(Bytes)))),
                ["unexplainedSocketBytesOut"] = Spread(whole.SelectMany(p => p).Where(t => !t.Broken).Select(t => (double)(t.SocketOut.Value - t.HandshakeOut - t.Up.Values.Sum(Bytes)))),
            };
        }

        internal static JsonObject Spread(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(v => v).ToArray();
            return sorted.Length == 0 ? null : new JsonObject { ["n"] = sorted.Length, ["min"] = Math.Round(sorted[0], 1), ["mean"] = Math.Round(sorted.Average(), 1), ["max"] = Math.Round(sorted[^1], 1) };
        }
    }
}
