using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using RoadsterRace.Core.Track;
using RoadsterRace.Room;

namespace RoadsterRace.Bots
{
    /// <summary>What one bot does in a race.</summary>
    internal sealed class BotScript
    {
        public string Line;
        public (long Tick, Ability Ability)[] Presses = Array.Empty<(long, Ability)>();
        public Network Network = new Network();
        /// <summary>Loses its connection when its own clock reaches the tick, and comes back after so many milliseconds.</summary>
        public (long Tick, int Away)[] Drops = Array.Empty<(long, int)>();
        /// <summary>Stops reading for good when its own clock reaches the tick, until the server ends that connection.</summary>
        public long? BlocksAt;
    }

    internal sealed class RaceScript
    {
        /// <summary>What this race is meant to exercise, for the report.</summary>
        public string Kind = "steady";
        /// <summary>The recording the bots repeat exactly, or null.</summary>
        public Recording Recording;
        public int Laps = 1;
        public BotScript[] Bots;
        public int Seed;
        /// <summary>A room that is already open and waits for this race; null to create one.</summary>
        public string Room;
        /// <summary>
        /// When the last player joins, by <see cref="BotRace.Now"/>. The others' lines are checked by then, so rooms with the same
        /// race start almost together, or a chosen time apart. Null for at once.
        /// </summary>
        public double? LastJoinAt;
    }

    /// <summary>The result of one race, without anything that names a room or a player.</summary>
    internal sealed class RaceReport
    {
        public string Kind { get; set; }
        public string Lines { get; set; }
        public int Seats { get; set; }
        public int Laps { get; set; }
        public bool Finished { get; set; }
        public long Ticks { get; set; }
        public int Planned { get; set; }
        public int Sent { get; set; }
        public int OnTime { get; set; }
        public int Retimed { get; set; }
        public Dictionary<string, int> Refused { get; set; }
        public int Unanswered { get; set; }
        public int NotSentWhileAway { get; set; }
        public int DueAfterFinish { get; set; }
        /// <summary>Due before the finish on a working connection, and still not sent.</summary>
        public int Missed { get; set; }
        public int Reconnects { get; set; }
        /// <summary>Bots cut by the server that came back by themselves.</summary>
        public int CutByServer { get; set; }
        /// <summary>From the first attempt to a verified race state and three pongs.</summary>
        public double LongestReturnMs { get; set; }
        public int Checksums { get; set; }
        public int Checkpoints { get; set; }
        public int Outcomes { get; set; }
        /// <summary>States given to a returning bot that another bot, the recording or a replay of the whole race reached too, with the same hash.</summary>
        public int BootstrapsConfirmed { get; set; }
        public int BootstrapsUnconfirmed { get; set; }
        /// <summary>"equal", "different", or why it cannot be compared.</summary>
        public string Recording { get; set; }
        public List<string> Problems { get; set; } = new List<string>();
    }

    /// <summary>One race of bots against a server, and the check of everything they received.</summary>
    internal sealed class BotRace
    {
        private readonly Uri server;
        private readonly TrackDefinition track;
        private readonly RaceScript script;
        private readonly Player[] players;
        private readonly RaceReport report;

        private sealed class Player
        {
            public BotScript Script;
            public BotClient Client;
            public int Index, Reconnects, Cut;
            public double LongestReturn;
        }

        public BotRace(Uri server, TrackDefinition track, RaceScript script)
        {
            this.server = server;
            this.track = track;
            this.script = script;
            players = script.Bots.Select((b, i) => new Player { Script = b, Index = i, Client = new BotClient(track, b.Line, b.Presses) }).ToArray();
            report = new RaceReport { Kind = script.Kind, Lines = script.Recording?.Id ?? "mixed", Seats = players.Length, Laps = script.Laps };
        }

        /// <summary>The bots' clock, in milliseconds.</summary>
        internal static double Now => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

        /// <summary>For the test that no report holds any of it.</summary>
        internal IEnumerable<Welcome> Identities => players.Select(p => p.Client.Identity);

        /// <summary>Per player, what each of its connections carried.</summary>
        internal IEnumerable<List<Traffic>> Traffic => players.Select(p => p.Client.Traffic);

        /// <summary>Plays the race in real time. <see cref="Verify"/> comes later, so that its work does not disturb other races.</summary>
        public async Task Play()
        {
            double latest = Now + 1000 * (60 + script.Laps * 120);
            var running = new List<Task>();
            // One after the other, because a new player gets the lowest free seat.
            foreach (var player in players)
            {
                if (player.Index == players.Length - 1) while (Now < script.LastJoinAt) await Task.Delay(1);
                running.Add(Play(player, latest));
                while (Locked(player, c => c.Identity == null) && Now < latest && !running[^1].IsCompleted) await Task.Delay(2);
            }
            await Task.WhenAll(running);
        }

        private static T Locked<T>(Player player, Func<BotClient, T> read) { lock (player.Client) return read(player.Client); }

        private async Task Play(Player player, double latest)
        {
            var drops = new Queue<(long Tick, int Away)>(player.Script.Drops);
            long? blocksAt = player.Script.BlocksAt;
            for (int connection = 0; ; connection++)
            {
                double began = Now;
                using var socket = await BotSocket.Connect(server, player.Script.Network, script.Seed * 100 + player.Index * 10 + connection,
                    bytes => { lock (player.Client) player.Client.Receive(bytes, Now); });
                lock (player.Client)
                {
                    if (player.Client.Identity != null) player.Client.Return();
                    else if (script.Room != null) player.Client.Enter(script.Room);
                    else if (player.Index == 0) player.Client.Create(players.Length, script.Laps);
                    else player.Client.Enter(Locked(players[0], c => c.Identity.Room));
                    player.Client.Traffic[^1].BeganAt = began;
                }
                void Count(bool broken)
                {
                    lock (player.Client)
                    {
                        var traffic = player.Client.Traffic[^1];
                        (traffic.SocketIn, traffic.SocketOut, traffic.HandshakeIn, traffic.HandshakeOut, traffic.Broken) = (socket.In, socket.Out, socket.HandshakeIn, socket.HandshakeOut, broken);
                    }
                }
                bool returning = connection > 0;
                int away = -1;
                while (!socket.Ended)
                {
                    bool drop = false;
                    lock (player.Client)
                    {
                        player.Client.Run(Now);
                        if (player.Client.Finish != null) player.Client.Leave();
                        while (player.Client.Take() is byte[] message) socket.Send(message);
                        if (player.Client.Finish == null && player.Client.Ready)
                        {
                            if (returning) { returning = false; player.LongestReturn = Math.Max(player.LongestReturn, Now - began); }
                            long target = player.Client.Target(Now);
                            drop = drops.Count > 0 && target >= drops.Peek().Tick;
                            if (target >= blocksAt) { blocksAt = null; socket.Block(); }
                        }
                    }
                    if (Now > latest) { player.Client.Problems.Add("the race did not finish in time"); return; }
                    // The room closes the connection once it has the `leave`.
                    if (player.Client.Finish != null) { for (double sent = Now; !socket.Ended && Now < sent + 3000;) await Task.Delay(5); Count(broken: !socket.Ended); return; }
                    if (drop) { away = drops.Dequeue().Away; await socket.Drop(); } else await Task.Delay(2);
                }
                Count(broken: true);
                if (player.Client.Finish != null) return;
                if (player.Client.Identity == null) { player.Client.Problems.Add("the connection ended before a seat was given"); return; }
                player.Reconnects++;
                if (away < 0) { player.Cut++; away = 200; }
                await Task.Delay(away);
            }
        }

        /// <summary>Replays what every bot received and compares it with the server, the other bots and the recording.</summary>
        public RaceReport Verify()
        {
            var counts = new Counts();
            var hashes = new List<Dictionary<long, string>>[players.Length];
            for (int i = 0; i < players.Length; i++)
            {
                var client = players[i].Client;
                var problems = new List<string>(client.Problems);
                hashes[i] = client.Segments.Select(s => Replay.Check(s, client.Identity.Seat, track, problems, counts)).ToList();
                if (client.Identity?.Seat != i) problems.Add("another seat than expected");
                report.Problems.AddRange(problems.Select(p => $"bot {i}: {p}"));
            }
            var clients = players.Select(p => p.Client).ToArray();
            report.Finished = clients.All(c => c.Finish != null);
            if (!report.Finished) report.Problems.Add("not every bot got the result");
            else if (clients.Select(c => string.Join(";", c.Finish.Standings.Select(Replay.Text))).Distinct().Count() != 1) report.Problems.Add("bots got different results");
            report.Ticks = clients.Max(c => c.Finish?.Tick ?? 0);
            report.Planned = clients.Sum(c => c.Planned);
            report.Sent = clients.Sum(c => c.Sent);
            report.OnTime = clients.Sum(c => c.OnTime);
            report.Retimed = clients.Sum(c => c.Retimed);
            report.Refused = clients.SelectMany(c => c.Refused).GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.Sum(r => r.Value));
            report.Unanswered = clients.Sum(c => c.Unanswered);
            report.NotSentWhileAway = clients.Sum(c => c.Skipped);
            report.DueAfterFinish = clients.Sum(c => c.AfterFinish);
            report.Missed = clients.Sum(c => c.Missed);
            if (report.Finished && report.Planned != report.Sent + report.NotSentWhileAway + report.DueAfterFinish + report.Missed) report.Problems.Add("presses unaccounted for");
            report.Reconnects = players.Sum(p => p.Reconnects);
            report.CutByServer = players.Sum(p => p.Cut);
            report.LongestReturnMs = Math.Round(players.Max(p => p.LongestReturn), 1);
            report.Checksums = counts.Checksums;
            report.Checkpoints = counts.Checkpoints;
            report.Outcomes = counts.Outcomes;

            // Every state that any bot computed from the presses, which must be the same for all of them.
            var known = new Dictionary<long, string>();
            foreach (var (tick, hash) in hashes.SelectMany(h => h).SelectMany(h => h))
                if (!known.TryAdd(tick, hash) && known[tick] != hash) { report.Problems.Add($"bots computed different states at tick {tick}"); break; }
            report.Recording = CompareWithRecording(known);
            // A returning bot is given a state it cannot check by itself. One that got there from an earlier tick can, and so can the recording.
            var segments = clients.SelectMany((c, bot) => c.Segments.Select((s, i) => (Segment: s, Hashes: hashes[bot][i]))).ToArray();
            // When all return together nobody has, but nobody could press meanwhile either: then the race from its start, with the
            // presses the bots know, leads to the same state. Unless one was accepted just before and its relay lost with everybody.
            Dictionary<long, string> whole = null;
            foreach (var (segment, _) in segments.Where(s => s.Segment.Bootstrap != null))
            {
                long tick = segment.Bootstrap.Tick;
                bool reached = report.Recording == "equal" || segments.Any(s => (s.Segment.Bootstrap?.Tick ?? 0) < tick && s.Hashes.ContainsKey(tick));
                if (!reached) whole ??= Replay.Whole(segments.Select(s => s.Segment).ToArray(), track, report.Ticks);
                if (reached || whole.TryGetValue(tick, out string hash) && hash == segment.Bootstrap.Hash) report.BootstrapsConfirmed++;
                else report.BootstrapsUnconfirmed++;
            }
            return report;
        }

        private string CompareWithRecording(Dictionary<long, string> known)
        {
            var recording = script.Recording;
            if (recording == null) return "mixed lines";
            if (recording.GridRotation != 0 && script.Room == null) return "rotated grid";
            if (report.OnTime != report.Planned) return "presses late or not sent";
            // After a joint reconnect a few ticks may be missing here; the states after them still depend on all presses before.
            if (report.Ticks == recording.Ticks && known.ContainsKey(recording.Ticks) && known.All(k => k.Value == recording.Hash(k.Key))) return "equal";
            report.Problems.Add("another race than the recording");
            return "different";
        }
    }
}
