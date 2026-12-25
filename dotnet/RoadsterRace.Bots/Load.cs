using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace RoadsterRace.Bots
{
    /// <summary>NET-03.1.5: races for rooms that the measurement has opened inside the server's process.</summary>
    internal sealed class LoadPlan
    {
        public string Server { get; set; }
        public List<LoadRace> Races { get; set; } = new List<LoadRace>();
    }

    internal sealed class LoadRace
    {
        public string Room { get; set; }
        /// <summary>See <see cref="Recordings.Race"/>.</summary>
        public string Recording { get; set; }
        public string Kind { get; set; } = "steady";
        /// <summary>When the last player joins, after the bots' start (<see cref="RaceScript.LastJoinAt"/>).</summary>
        public double? LastJoinMs { get; set; }
        /// <summary>The players that do something else than play; seats that are not here just play.</summary>
        public List<LoadBot> Bots { get; set; } = new List<LoadBot>();
    }

    internal sealed class LoadBot
    {
        public int Seat { get; set; }
        public int ReadPause { get; set; }
        public int? ReceiveBufferBytes { get; set; }
        public long? BlocksAt { get; set; }
        public long? DropAt { get; set; }
        public int Away { get; set; }
    }

    internal sealed class LoadResult
    {
        public List<LoadRaceResult> Races { get; set; } = new List<LoadRaceResult>();
    }

    internal sealed class LoadRaceResult
    {
        public RaceReport Report { get; set; }
        public string Circuit { get; set; }
        /// <summary>By seat, then by connection.</summary>
        public List<List<Traffic>> Players { get; set; }
    }

    internal static class Load
    {
        public static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, DictionaryKeyPolicy = JsonNamingPolicy.CamelCase, Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        public static async Task<int> Play(string planFile, string resultFile)
        {
            FineTimer.Use();
            var plan = JsonSerializer.Deserialize<LoadPlan>(File.ReadAllText(planFile), Json);
            var recordings = Recordings.Load(Directory.GetCurrentDirectory());
            var loaded = plan.Races.Select(r => r.Recording).Distinct().ToDictionary(r => r, recordings.Race);
            // The lines are compiled here once before the clock starts, so that the first `start` is not answered late.
            foreach (var recording in loaded.Values) Replay.Prepare(recording, recordings.Tracks[recording.Circuit]);
            double began = BotRace.Now;
            var races = plan.Races.Select((race, i) =>
            {
                var recording = loaded[race.Recording];
                var bots = recording.Lines.Select((line, seat) => new BotScript { Line = line, Presses = recording.Presses[seat] }).ToArray();
                foreach (var bot in race.Bots)
                {
                    bots[bot.Seat].Network = new Network { ReadPause = bot.ReadPause, ReceiveBufferBytes = bot.ReceiveBufferBytes };
                    bots[bot.Seat].BlocksAt = bot.BlocksAt;
                    if (bot.DropAt is long tick) bots[bot.Seat].Drops = new[] { (tick, bot.Away) };
                }
                return (Race: new BotRace(new Uri(plan.Server), recordings.Tracks[recording.Circuit], new RaceScript
                    { Kind = race.Kind, Recording = recording, Laps = recording.Laps, Bots = bots, Seed = i, Room = race.Room, LastJoinAt = began + race.LastJoinMs }), recording.Circuit);
            }).ToArray();
            await Task.WhenAll(races.Select(r => r.Race.Play()));
            var result = new LoadResult { Races = races.AsParallel().AsOrdered().Select(r => new LoadRaceResult { Report = r.Race.Verify(), Circuit = r.Circuit, Players = r.Race.Traffic.ToList() }).ToList() };
            // Times count from one moment of this process, not from the PC's start.
            foreach (var traffic in result.Races.SelectMany(r => r.Players).SelectMany(p => p))
                (traffic.BeganAt, traffic.StartAt, traffic.StateAt, traffic.FinishAt) = (After(traffic.BeganAt), After(traffic.StartAt), After(traffic.StateAt), After(traffic.FinishAt));
            double? After(double? at) => at is double time ? Math.Round(time - began, 2) : (double?)null;
            File.WriteAllText(resultFile, JsonSerializer.Serialize(result, Json));
            return result.Races.All(r => r.Report.Finished && r.Report.Problems.Count == 0) ? 0 : 1;
        }
    }
}
