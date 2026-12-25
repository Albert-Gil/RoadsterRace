using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading.Tasks;
using RoadsterRace.Room;

namespace RoadsterRace.Bots
{
    // NET-03.1.4, from the repository root, with a server running (dotnet/RoadsterRace.Server):
    //   dotnet run --project dotnet/RoadsterRace.Bots -c Release -- [--races 100] [--parallel 10] [--server ws://127.0.0.1:2568/race] [--json FILE]
    //     Plays Newport Island races in real time with 2 to 6 bots each, some with reconnects, delay or a slow reader, and
    //     replays everything each bot received. Exit code: 0 when every race finished without a problem and the run covered what
    //     it should, 1 otherwise, 2 on a usage error.
    //   dotnet run --project dotnet/RoadsterRace.Bots -c Release -- --load PLAN --json FILE
    //     NET-03.1.5: plays the races of a LoadPlan in rooms that are already open, and writes a LoadResult. The measurement in
    //     RoadsterRace.Room.Tests starts it.
    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            if (args.Length == 4 && args[0] == "--load" && args[2] == "--json") return await Load.Play(args[1], args[3]);
            int races = 100, parallel = 10;
            string server = "ws://127.0.0.1:2568/race", json = null;
            for (int i = 0; i < args.Length; i += 2)
            {
                string value = i + 1 < args.Length ? args[i + 1] : null;
                bool number = int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0;
                if (args[i] == "--races" && number) races = n;
                else if (args[i] == "--parallel" && number) parallel = n;
                else if (args[i] == "--server" && value != null) server = value;
                else if (args[i] == "--json" && value != null) json = value;
                else { Console.Error.WriteLine("usage: [--races N] [--parallel N] [--server URL] [--json FILE]"); return 2; }
            }
            FineTimer.Use();
            var recordings = Recordings.Load(Directory.GetCurrentDirectory());
            var reports = new List<RaceReport>();
            for (int first = 0; first < races; first += parallel)
            {
                var wave = Enumerable.Range(first, Math.Min(parallel, races - first)).Select(i => new BotRace(new Uri(server), recordings.Track, Script(i, recordings))).ToArray();
                await Task.WhenAll(wave.Select(race => race.Play()));
                // Only now, so that replaying takes no time from a live race.
                reports.AddRange(wave.AsParallel().AsOrdered().Select(race => race.Verify()));
                foreach (var r in reports.Skip(first))
                    Console.WriteLine($"{r.Kind,-15} {r.Lines,-28} {r.Seats} seats {r.Laps} laps {r.Ticks,5} ticks, presses {r.OnTime}/{r.Planned} on time, {r.Retimed} retimed, " +
                        $"{r.Reconnects} reconnects, {r.Checksums} checksums, {r.Checkpoints} checkpoints, recording: {r.Recording}{string.Concat(r.Problems.Select(p => "\n    PROBLEM " + p))}");
            }
            var missing = Missing(reports);
            var summary = Summary(reports, missing, parallel);
            var options = new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
            Console.WriteLine(JsonSerializer.Serialize(summary, options));
            if (json != null) File.WriteAllText(json, JsonSerializer.Serialize(new { summary, races = reports }, options) + "\n");
            return missing.Count == 0 && reports.All(r => r.Finished && r.Problems.Count == 0) ? 0 : 1;
        }

        // ---- The mix: every race follows from its number.

        internal static RaceScript Script(int i, Recordings recordings)
        {
            var random = new Random(i);
            int seats = 2 + i % 5, round = i / 5;
            var choices = recordings.Races.Where(r => r.Lines.Length == seats && r.Laps == 1).ToArray();
            var recording = choices[round / 4 % choices.Length];
            // Every fourth round mixes the lines of all recordings, each with the presses that belong to it.
            bool mixed = round % 4 == 3;
            var pool = recordings.Races.SelectMany(r => r.Lines.Select((line, seat) => (Line: line, Presses: r.Presses[seat]))).ToArray();
            var bots = Enumerable.Range(0, seats).Select(seat =>
            {
                var (line, presses) = mixed ? pool[random.Next(pool.Length)] : (recording.Lines[seat], recording.Presses[seat]);
                return new BotScript { Line = line, Presses = presses };
            }).ToArray();
            var script = new RaceScript { Seed = i, Bots = bots, Laps = i % 25 == 24 ? 2 : 1 };
            script.Recording = mixed || script.Laps != recording.Laps ? null : recording;
            switch (round % 4)
            {
                // Twenty-five of 100 races lose one player, some twice.
                case 1:
                    script.Kind = "reconnect";
                    int tick = random.Next(20, 700);
                    bots[random.Next(seats)].Drops = seats % 2 == 0 ? new[] { (Tick: (long)tick, Away: random.Next(50, 3000)) }
                        : new[] { (Tick: (long)tick, Away: random.Next(50, 1000)), (Tick: (long)tick + 300, Away: random.Next(50, 1000)) };
                    break;
                case 2 when round % 8 == 2:
                    script.Kind = "joint-reconnect";
                    foreach (var bot in bots) bot.Drops = new[] { (Tick: 400L, Away: 800) };
                    break;
                case 2:
                    script.Kind = "slow-reader";
                    bots[random.Next(seats)].Network.ReadPause = 200;
                    break;
                case 3:
                    script.Kind = "delay";
                    foreach (var bot in bots) { bot.Network.RoundTrip = random.Next(20, 200); bot.Network.Jitter = random.Next(0, 20); }
                    break;
            }
            return script;
        }

        /// <summary>What the exit gate wants to see at least once; without it, a green result would say too little.</summary>
        internal static List<string> Missing(IReadOnlyList<RaceReport> reports)
        {
            var missing = new List<string>();
            int reconnected = reports.Count(r => r.Reconnects > 0);
            if (reconnected * 5 < reports.Count) missing.Add($"only {reconnected} races with a reconnect");
            foreach (string kind in new[] { "steady", "reconnect", "joint-reconnect", "slow-reader", "delay" }) if (reports.All(r => r.Kind != kind)) missing.Add("no race: " + kind);
            // Both recordings with four seats start from a rotated grid, which a live room never does.
            foreach (int seats in new[] { 2, 3, 5, 6 }) if (!reports.Any(r => r.Seats == seats && r.Recording == "equal")) missing.Add($"no race of {seats} equal to its recording");
            int missed = reports.Sum(r => r.Missed);
            if (missed > 0) missing.Add($"{missed} presses due before the finish were not sent");
            return missing;
        }

        private static object Summary(IReadOnlyList<RaceReport> reports, List<string> missing, int parallel) => new
        {
            races = reports.Count, parallel, finished = reports.Count(r => r.Finished), problems = reports.Sum(r => r.Problems.Count), missing,
            bySeats = reports.GroupBy(r => r.Seats).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(CultureInfo.InvariantCulture), g => new { races = g.Count(), equalToRecording = g.Count(r => r.Recording == "equal") }),
            byKind = reports.GroupBy(r => r.Kind).ToDictionary(g => g.Key, g => g.Count()),
            byRecording = reports.GroupBy(r => r.Recording).ToDictionary(g => g.Key, g => g.Count()),
            racesWithReconnect = reports.Count(r => r.Reconnects > 0), reconnects = reports.Sum(r => r.Reconnects), cutByServer = reports.Sum(r => r.CutByServer),
            longestReturnMs = reports.Max(r => r.LongestReturnMs), bootstrapsConfirmed = reports.Sum(r => r.BootstrapsConfirmed), bootstrapsUnconfirmed = reports.Sum(r => r.BootstrapsUnconfirmed),
            ticks = reports.Sum(r => r.Ticks), checksums = reports.Sum(r => r.Checksums), checkpoints = reports.Sum(r => r.Checkpoints), outcomes = reports.Sum(r => r.Outcomes),
            pressesPlanned = reports.Sum(r => r.Planned), pressesSent = reports.Sum(r => r.Sent), pressesOnTime = reports.Sum(r => r.OnTime), pressesRetimed = reports.Sum(r => r.Retimed),
            pressesRefused = reports.SelectMany(r => r.Refused).GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.Sum(r => r.Value)), pressesUnanswered = reports.Sum(r => r.Unanswered), notSentWhileAway = reports.Sum(r => r.NotSentWhileAway), dueAfterFinish = reports.Sum(r => r.DueAfterFinish), missed = reports.Sum(r => r.Missed),
        };
    }
}
