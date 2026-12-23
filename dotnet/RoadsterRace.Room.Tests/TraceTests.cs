using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using Xunit;
using Seat = RoadsterRace.Room.RaceRoom.Seat;

namespace RoadsterRace.Room.Tests
{
    /// <summary>
    /// The room against the 26 server traces (fixtures/net/server/traces), message by message on every connection and hash by
    /// hash, at every boundary, the silent ones included. The exceptions are those of the fixture README: `state` is judged by
    /// restoring it, `welcome` by the three fields the reference sends, and `finish` is this room's own.
    /// </summary>
    public sealed class TraceTests
    {
        public static IEnumerable<object[]> Files() =>
            Fixtures.Json("net", "server", "traces", "index.json")["list"].AsArray().Select(e => new object[] { (string)e["file"] });

        [Fact]
        public void ThereAreTwentySix() => Assert.Equal(26, Files().Count());

        [Theory]
        [MemberData(nameof(Files))]
        public void SendsWhatTheReferenceServerSent(string file) => Assert.Null(FirstDifference(file, setup => new RaceRoom(setup)));

        // Negative controls: a room without one rule must be caught, and at that rule.

        private sealed class BootstrapsFirst : RaceRoom
        {
            public BootstrapsFirst(RoomSetup setup) : base(setup) { }
            internal override void JudgeAndBootstrap(List<(int Connection, Press Press)> presses, List<Seat> joined)
            {
                foreach (var seat in joined) Bootstrap(seat);
                foreach (var (connection, press) in presses) Judge(connection, press, joined);
            }
        }

        private sealed class JudgesInArrivalOrder : RaceRoom
        {
            public JudgesInArrivalOrder(RoomSetup setup) : base(setup) { }
            internal override void JudgeAndBootstrap(List<(int Connection, Press Press)> presses, List<Seat> joined)
            {
                foreach (var (connection, press) in presses) Judge(connection, press, joined);
                foreach (var seat in joined) Bootstrap(seat);
            }
        }

        private sealed class NeverFences : RaceRoom
        {
            private readonly Dictionary<int, Seat> known = new Dictionary<int, Seat>();
            public NeverFences(RoomSetup setup) : base(setup) { }
            internal override Seat SeatOf(int connection)
            {
                if (base.SeatOf(connection) is Seat seat) known[connection] = seat;
                return known.TryGetValue(connection, out var remembered) ? remembered : null;
            }
        }

        private sealed class ForgetsPending : RaceRoom
        {
            public ForgetsPending(RoomSetup setup) : base(setup) { }
            internal override List<PendingPress> Pending() => new List<PendingPress>();
        }

        [Fact]
        public void CatchesABootstrapBuiltBeforeTheBatchIsJudged() => Assert.StartsWith("at 303, seat 0, connection 2: checkpoint.acks",
            FirstDifference("13-join-and-rival-press-same-boundary.json.gz", setup => new BootstrapsFirst(setup)));

        [Fact]
        public void CatchesABatchJudgedInArrivalOrder() => Assert.Matches("^at \\d+, seat 0, connection 1: relay.seat",
            FirstDifference("15-reversed-arrival-simultaneous-abilities.json.gz", setup => new JudgesInArrivalOrder(setup)));

        [Fact]
        public void CatchesAPressFromAFencedConnection() => Assert.StartsWith("at 337, seat 1, connection 1: 1 messages instead of 0",
            FirstDifference("11-old-socket-press-fenced.json.gz", setup => new NeverFences(setup)));

        [Fact]
        public void CatchesABootstrapWithoutItsPendingPress() => Assert.StartsWith("at 303, seat 0, connection 2: checkpoint.pending",
            FirstDifference("05-reconnect-across-queued-press.json.gz", setup => new ForgetsPending(setup)));

        // ---- Playing one trace.

        private static int Socket(int seat, int connection) => 100 * (seat + 1) + connection;

        /// <summary>Null when the room behaves as recorded, else the first difference.</summary>
        private static string FirstDifference(string file, Func<RoomSetup, RaceRoom> create)
        {
            var trace = Fixtures.Json("net", "server", "traces", file);
            string circuit = (string)trace["circuit"], hashes = (string)trace["hashes"];
            int laps = (int)trace["laps"], rotation = (int)trace["gridRotation"], countdown = (int)trace["countdownTicks"];
            var t = trace["timing"];
            var timing = new Timing((int)t["lateTicks"], (int)t["earlyTicks"], (int)t["checksumEvery"], (int)t["checkpointEvery"], (int)t["marginTicks"]);
            var lines = trace["lines"].AsArray().Select(l => (string)l).ToArray();
            var track = Fixtures.Tracks[circuit];
            var table = new Table(create(new RoomSetup("room", track, lines.Length, laps, rotation, timing, countdown)), track);

            // The part the recordings leave out: first joins, lines and the first `start`.
            for (int seat = 0; seat < lines.Length; seat++) table.Join(Socket(seat, 1));
            table.Advance();
            var identity = Enumerable.Range(0, lines.Length).Select(seat => table.Welcomes[Socket(seat, 1)]).ToArray();
            for (int seat = 0; seat < lines.Length; seat++) table.Send(Socket(seat, 1), new Line(1, seat, lines[seat]));
            table.Advance();
            table.Advance();
            var start = new JsonObject
            {
                ["ns"] = "rr-native", ["v"] = 2, ["t"] = "start", ["round"] = 1, ["circuit"] = circuit, ["laps"] = laps, ["gridRotation"] = rotation,
                ["countdownTicks"] = countdown, ["timing"] = t.DeepClone(),
                ["lines"] = new JsonArray(lines.Select((line, seat) => (JsonNode)new JsonObject { ["seat"] = seat, ["samples"] = line }).ToArray()),
            };
            for (int seat = 0; seat < lines.Length; seat++)
                if (Difference(Assert.Single(table.To(Socket(seat, 1))), JsonNode.Parse(start.ToJsonString()), null) is string wrong) return $"first start, seat {seat}: {wrong}";

            var scratch = Fixtures.Scratch(circuit, lines, laps, rotation);
            var boundaries = trace["boundaries"].AsArray().ToDictionary(b => (int)b["at"]);
            var connections = Enumerable.Range(0, lines.Length).Select(seat => (Seat: seat, Connection: 1)).ToList();
            long finishedAt = -1;
            for (int at = -countdown; at <= (int)trace["lastBoundary"]; at++)
            {
                boundaries.TryGetValue(at, out var boundary);
                var fenced = new List<int>();
                foreach (var m in boundary?["received"].AsArray() ?? new JsonArray())
                {
                    int seat = (int)m["seat"], connection = (int)m["connection"];
                    if ((string)m["message"]["t"] != "join") { table.Send(Socket(seat, connection), Wire.Read(m["message"])); continue; }
                    table.Join(Socket(seat, connection), identity[seat]);
                    fenced.Add(Socket(seat, connection - 1));
                    connections.Add((seat, connection));
                }
                table.Advance();
                if (!fenced.SequenceEqual(table.Last.Closed)) return $"at {at}: closed {string.Join(",", table.Last.Closed)} instead of {string.Join(",", fenced)}";
                if (table.Last.Sent.Any(s => !connections.Any(c => Socket(c.Seat, c.Connection) == s.Connection))) return $"at {at}: a message to an unknown connection";
                foreach (var (seat, connection) in connections)
                {
                    string where = $"at {at}, seat {seat}, connection {connection}: ";
                    var expected = (boundary?["sent"].AsArray() ?? new JsonArray())
                        .Where(m => (int)m["seat"] == seat && (int)m["connection"] == connection).Select(m => m["message"]).ToList();
                    var actual = table.To(Socket(seat, connection)).ToList();
                    if (actual.LastOrDefault() is Finish finish)
                    {
                        if (finishedAt >= 0 && finishedAt != at) return where + "a second finish";
                        if (finish.Tick != (long)trace["ticks"] || !table.Room.Race.Finished) return where + "a finish before the end";
                        finishedAt = at;
                        actual.RemoveAt(actual.Count - 1);
                    }
                    if (actual.Count != expected.Count) return where + $"{actual.Count} messages instead of {expected.Count}";
                    for (int i = 0; i < actual.Count; i++)
                        if (Difference(actual[i], expected[i], scratch) is string different) return where + different;
                }
                long tick = (long)table.Room.Race.Tick;
                if (table.Room.Race.Hash() != hashes.Substring((int)tick * 16, 16)) return $"at {at}: another state at tick {tick}";
            }
            if ((long)table.Room.Race.Tick != (long)trace["ticks"] || hashes.Length != 16 * ((long)trace["ticks"] + 1)) return "another last tick";
            // Only traces 24 and 25 reach the end of their race.
            return finishedAt >= 0 == table.Room.Race.Finished ? null : "finish does not match the end of the race";
        }

        /// <summary>Null when equal, else "type.field: ours instead of theirs".</summary>
        private static string Difference(ServerMessage message, JsonNode expected, LocalRace scratch)
        {
            var actual = Wire.Write(message).AsObject();
            var theirs = expected.DeepClone().AsObject();
            string type = (string)theirs["t"];
            if ((string)actual["t"] != type) return $"{actual["t"]} instead of {type}";
            if (message is Checkpoint checkpoint)
            {
                if (CorpusRaceTests.RestoreProblem(checkpoint, scratch) is string problem) return "checkpoint.state: " + problem;
                actual.Remove("state");
                theirs.Remove("state");
            }
            if (message is Welcome)
                foreach (string field in new[] { "seatId", "seatKey", "room", "host", "versions" }) { Assert.True(actual.Remove(field)); Assert.False(theirs.ContainsKey(field)); }
            foreach (string field in actual.Select(f => f.Key).Union(theirs.Select(f => f.Key)).ToArray())
                if (!actual.ContainsKey(field) || !theirs.ContainsKey(field) || !JsonNode.DeepEquals(actual[field], theirs[field]))
                    return $"{type}.{field}: {actual[field]?.ToJsonString() ?? "none"} instead of {theirs[field]?.ToJsonString() ?? "none"}";
            return null;
        }
    }
}
