using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using RoadsterRace.Core.Determinism;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using RoadsterRace.Server;

namespace RoadsterRace.Room.Tests
{
    /// <summary>
    /// NET-03.1.5: what the parts of one tick cost, each timed alone on a recorded race. `/stats` times a whole boundary and
    /// cannot separate them.
    /// </summary>
    internal static class TickCosts
    {
        private sealed class Times
        {
            private readonly List<double> us = new List<double>();
            public T Of<T>(Func<T> work) { long began = Stopwatch.GetTimestamp(); T result = work(); us.Add(Stopwatch.GetElapsedTime(began).TotalMicroseconds); return result; }
            public void Add(TimeSpan time) => us.Add(time.TotalMicroseconds);
            public void Clear() => us.Clear();
            public double Mean => us.Average();
            public JsonObject Summary()
            {
                var sorted = us.OrderBy(t => t).ToArray();
                double At(double p) => Math.Round(sorted[(int)Math.Ceiling(p * sorted.Length) - 1], 1);
                return new JsonObject { ["count"] = sorted.Length, ["meanUs"] = Math.Round(sorted.Average(), 2), ["p50Us"] = At(0.5), ["p99Us"] = At(0.99), ["maxUs"] = At(1) };
            }
        }

        /// <param name="passes">The first one only warms up and is not counted.</param>
        public static JsonObject Measure(RecordedRace recorded, int passes)
        {
            Times create = new Times(), step = new Times(), hash = new Times(), checkpoint = new Times(), checksumJson = new Times(), checkpointJson = new Times(), standings = new Times();
            var timing = new Timing();
            var presses = recorded.Presses.ToLookup(p => p.Tick);
            var acks = new long[recorded.Lines.Length];
            var track = Fixtures.Tracks[recorded.Circuit];
            var compiler = new RouteCompiler(track);
            var routes = recorded.Lines.Select(line => compiler.Compile(DrawnLine.Decode(line, out _)).Route).ToArray();
            for (int pass = 0; pass < passes; pass++)
            {
                if (pass == 1) foreach (var times in new[] { create, step, hash, checkpoint, checksumJson, checkpointJson, standings }) times.Clear();
                // What a room does once, at the boundary that sends `start`; the lines are compiled before.
                var race = create.Of(() => new LocalRace(routes, track, new TrackQueries(track), recorded.Laps, recorded.GridRotation));
                while (!race.Finished)
                {
                    var due = presses[(long)race.Tick].ToArray();
                    step.Of(() =>
                    {
                        foreach (var p in due) { if (p.Ability == Ability.Hop) race.PressHop(p.Seat); else race.PressThrust(p.Seat); }
                        race.Step();
                        race.DrainEvents();
                        return 0;
                    });
                    long tick = (long)race.Tick;
                    if (tick % timing.ChecksumEvery != 0) continue;
                    string text = hash.Of(race.Hash);
                    if (text != recorded.Hash(tick)) throw new InvalidOperationException($"{recorded.Id}: another state at tick {tick}");
                    checksumJson.Of(() => ServerMessageWriter.Write(new Checksum(1, tick, text)));
                    if (tick % timing.CheckpointEvery != 0) continue;
                    string state = checkpoint.Of(() => Convert.ToBase64String(CompactCheckpoint.Encode(race)));
                    checkpointJson.Of(() => ServerMessageWriter.Write(new Checkpoint(1, CheckpointReason.Scheduled, tick, text, state, acks, Array.Empty<PendingPress>())));
                }
                // Once per race, at the boundary that sends `finish`.
                standings.Of(() => new RaceStandings(race).Standings());
            }
            return new JsonObject
            {
                ["circuit"] = recorded.Circuit, ["cars"] = recorded.Lines.Length, ["ticks"] = recorded.Ticks, ["passes"] = passes - 1, ["stepMeanUs"] = Math.Round(step.Mean, 2),
                ["createRace"] = create.Summary(), ["step"] = step.Summary(), ["hash"] = hash.Summary(), ["checkpoint"] = checkpoint.Summary(), ["checksumJson"] = checksumJson.Summary(), ["checkpointJson"] = checkpointJson.Summary(), ["standings"] = standings.Summary(),
            };
        }

        /// <summary>One message to a socket on this PC whose other side reads at once: the time until the system has taken it.</summary>
        public static async Task<JsonObject> MeasureSend(int bytes, int count)
        {
            using var listener = new Socket(SocketType.Stream, ProtocolType.Tcp);
            listener.Bind(new IPEndPoint(IPAddress.IPv6Loopback, 0));
            listener.Listen(1);
            using var client = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            var accepting = listener.AcceptAsync();
            await client.ConnectAsync(listener.LocalEndPoint);
            using var accepted = await accepting;
            accepted.NoDelay = true;
            using var from = WebSocket.CreateFromStream(new NetworkStream(accepted), new WebSocketCreationOptions { IsServer = true });
            using var to = WebSocket.CreateFromStream(new NetworkStream(client), new WebSocketCreationOptions());
            var reading = Task.Run(async () => { var buffer = new byte[1 << 14]; for (int left = count + count / 4; left > 0;) if ((await to.ReceiveAsync(buffer, CancellationToken.None)).EndOfMessage) left--; });
            var message = Enumerable.Repeat((byte)'a', bytes).ToArray();
            var times = new Times();
            for (int i = -count / 4; i < count; i++)
            {
                long began = Stopwatch.GetTimestamp();
                await from.SendAsync(message, WebSocketMessageType.Text, true, CancellationToken.None);
                if (i >= 0) times.Add(Stopwatch.GetElapsedTime(began));
            }
            await reading;
            var summary = times.Summary();
            summary["bytes"] = bytes;
            return summary;
        }
    }
}
