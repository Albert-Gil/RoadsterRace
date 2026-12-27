using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using RoadsterRace.Bots;
using RoadsterRace.Core.Track;
using RoadsterRace.Server;
using Xunit;

namespace RoadsterRace.Room.Tests
{
    /// <summary>
    /// NET-03.1.4: the bots. Their JSON is their own, so reading with one side and writing with the other checks both. In virtual
    /// time a room and its bots exchange bytes without sockets; one or two messages are then falsified, and the bots must notice.
    /// </summary>
    public sealed class BotTests
    {
        private static readonly VersionSet Versions = VersionSet.Of(Fixtures.Newport);
        private static readonly RecordedRace Two = RecordedRace.Load("coastal-launch-2p-1l");

        private static byte[] Utf8(JsonNode json) => JsonSerializer.SerializeToUtf8Bytes(json);

        // ---- The examples.

        [Fact]
        public void BothSidesOfTheJsonAgreeOnEveryValidExample()
        {
            int fromServer = 0, fromClient = 0;
            foreach (var (name, example) in MessageJsonTests.Examples("valid"))
            {
                byte[] again;
                if (MessageJsonTests.ServerTypes.Contains((string)example["t"]))
                {
                    var message = BotMessages.Read(Utf8(example), out string problem);
                    Assert.Equal((name, null), (name, problem));
                    again = ServerMessageWriter.Write(message);
                    fromServer++;
                }
                else { again = BotMessages.Write(ClientMessageReader.Read(Utf8(example), Versions, out _)); fromClient++; }
                Assert.True(JsonNode.DeepEquals(example, JsonNode.Parse(again)), name);
            }
            Assert.Equal((11, 8), (fromServer, fromClient));
        }

        [Fact]
        public void RefusesEveryInvalidStartAndCheckpointExample()
        {
            var refused = new List<string>();
            foreach (var (name, example) in MessageJsonTests.Examples("invalid"))
            {
                string type = (string)example["message"]["t"], detail = (string)example["detail"];
                if (!MessageJsonTests.ServerTypes.Contains(type)) continue;
                var message = BotMessages.Read(Utf8(example["message"]), out string problem);
                if (example["needs"] != null)
                {
                    Assert.Null(problem);
                    problem = Replay.RestoreProblem((Checkpoint)message, Fixtures.Scratch(Two.Circuit, Two.Lines, Two.Laps, Two.GridRotation));
                }
                Assert.Equal((name, detail), (name, problem));

                // The same message in the middle of a race: dropped, and asked for again once.
                if (type == "finish") continue;
                var race = new VirtualRace(Two);
                race.Run(untilTick: 40);
                var bot = race.Bots[0];
                int events = bot.Segments[0].Events.Count;
                for (int i = 0; i < 2; i++) bot.Receive(Utf8(example["message"]), race.Now);
                Assert.Equal((2, 1, 1, events), (bot.Rejected, bot.Resyncs, bot.Segments.Count, bot.Segments[0].Events.Count));
                refused.Add(type);
            }
            Assert.Equal((17, 4), (refused.Count(t => t == "checkpoint"), refused.Count(t => t == "start")));
        }

        // ---- Virtual time.

        /// <summary>One room and its bots, one boundary per tick, with every message as bytes. Presses always arrive in time.</summary>
        internal sealed class VirtualRace
        {
            private readonly TrackDefinition track;
            private readonly VersionSet versions;
            private readonly RaceRoom room;
            private readonly List<RoomInput> next = new List<RoomInput>();
            private readonly int[] connection;
            private int lastConnection;
            public readonly BotClient[] Bots;
            public readonly RecordedRace Race;
            public double Now;
            /// <summary>Changes, replaces (or drops, with null) a message to a bot.</summary>
            public Func<int, JsonObject, JsonObject> Tamper;

            public VirtualRace(RecordedRace race, long? tickLimit = null, Func<RoomSetup, RaceRoom> create = null)
            {
                Race = race;
                track = Fixtures.Tracks[race.Circuit];
                versions = VersionSet.Of(track);
                var setup = new RoomSetup("CODE", track, race.Lines.Length, race.Laps, race.GridRotation, tickLimit: tickLimit);
                room = create == null ? new RaceRoom(setup) : create(setup);
                Bots = race.Lines.Select((line, seat) => new BotClient(track, line, race.Presses.Where(p => p.Seat == seat).Select(p => (p.Tick, p.Ability)))).ToArray();
                connection = new int[Bots.Length];
                for (int i = 0; i < Bots.Length; i++) { Bots[i].Enter("CODE"); connection[i] = ++lastConnection; }
            }

            public long Tick => room.Race == null ? -1 : (long)room.Race.Tick;
            public bool Finished => room.Finished;
            public string Hash() => room.Race.Hash();

            public void Drop(int bot) { next.Add(RoomInput.Dropped(connection[bot])); connection[bot] = 0; }
            public void Return(int bot) { Bots[bot].Return(); connection[bot] = ++lastConnection; }

            public void Step()
            {
                Now += 1000.0 / 60;
                for (int i = 0; i < Bots.Length; i++)
                {
                    if (connection[i] == 0) continue;
                    Bots[i].Run(Now);
                    while (Bots[i].Take() is byte[] message)
                        next.Add(RoomInput.Received(connection[i], ClientMessageReader.Read(message, versions, out _)));
                }
                var batch = next.ToArray();
                next.Clear();
                var output = room.Advance(batch);
                foreach (var job in output.Jobs) { job.Run(); next.Add(RoomInput.Checked(job)); }
                foreach (var sent in output.Sent)
                {
                    int bot = Array.IndexOf(connection, sent.Connection);
                    if (bot < 0) continue;
                    // Without a change the bot gets the server's own bytes: written again, a base64 text would be longer.
                    byte[] json = ServerMessageWriter.Write(sent.Message);
                    if (Tamper != null) json = Tamper(bot, JsonNode.Parse(json).AsObject()) is JsonObject message ? Utf8(message) : null;
                    if (json != null) Bots[bot].Receive(json, Now);
                }
            }

            public void Run(long untilTick = long.MaxValue) { while (Tick < untilTick && !room.Finished) Step(); }

            public List<string> Verify(out Counts counts, out List<Dictionary<long, string>> hashes, long? tickLimit = null)
            {
                counts = new Counts();
                hashes = new List<Dictionary<long, string>>();
                var problems = new List<string>();
                foreach (var bot in Bots)
                {
                    problems.AddRange(bot.Problems);
                    foreach (var segment in bot.Segments) hashes.Add(Replay.Check(segment, bot.Identity.Seat, track, problems, counts, tickLimit));
                }
                return problems;
            }
        }

        [Fact]
        public void BotsRepeatTheRecordingAndConfirmEverythingAcrossAReconnect()
        {
            var race = new VirtualRace(RecordedRace.Load("coastal-launch-5p-1l"));
            // Away between two of its presses, so that none is lost.
            var own = race.Race.Presses.Where(p => p.Seat == 2).Select(p => p.Tick).ToArray();
            long gap = own.Zip(own.Skip(1)).First(g => g.Second - g.First > 60).First;
            race.Run(gap + 5);
            race.Drop(2);
            for (int i = 0; i < 20; i++) race.Step();
            race.Return(2);
            race.Run();
            Assert.Empty(race.Verify(out var counts, out var hashes));
            Assert.Equal(race.Race.Presses.Count, race.Bots.Sum(b => b.OnTime));
            Assert.Equal(6, hashes.Count);
            foreach (var known in hashes) Assert.All(known, k => Assert.Equal(race.Race.Hash(k.Key), k.Value));
            Assert.Equal(race.Race.Ticks + 1, hashes[0].Count);
            Assert.InRange(hashes[3].Count, race.Race.Ticks - gap - 40, race.Race.Ticks - gap - 20);
            Assert.Equal((5, race.Race.Presses.Count), (counts.Finishes, counts.Outcomes));
            Assert.InRange(counts.Checksums, 5 * (race.Race.Ticks / 30) - 1, 5 * (race.Race.Ticks / 30));
        }

        [Theory]
        [InlineData("checksum", "another checksum at tick 600")]
        [InlineData("press-result", "press result unavailable instead of fired")]
        [InlineData("finish", "other standings")]
        [InlineData("relay lost", "another checksum")]
        [InlineData("relay ability", "another checksum")]
        [InlineData("relay tick", "another checksum")]
        [InlineData("pending", "checkpoint at tick 300: other pending presses")]
        [InlineData("acks", "checkpoint at tick 300: an older sequence")]
        public void NoticesOneFalseMessage(string what, string problem)
        {
            int changed = 0;
            var race = new VirtualRace(Two);
            race.Tamper = (bot, m) =>
            {
                if (bot != 0 || changed > 0 || (string)m["t"] != what.Split(' ')[0] && !(what == "pending" || what == "acks")) return m;
                switch (what)
                {
                    case "checksum": if ((long)m["tick"] != 600) return m; m["hash"] = "0123456789abcdef"; break;
                    case "press-result": m["outcome"] = "unavailable"; break;
                    case "finish": m["standings"][1]["progressCm"] = (long)m["standings"][1]["progressCm"] + 1; break;
                    case "relay lost": m = null; break;
                    case "relay ability": m["ability"] = (string)m["ability"] == "hop" ? "thrust" : "hop"; break;
                    case "relay tick": m["tick"] = (long)m["tick"] + 1; break;
                    default:
                        if ((string)m["t"] != "checkpoint") return m;
                        // The recording has a press at tick 300, which this checkpoint must list.
                        if (what == "pending") m["pending"] = new JsonArray();
                        else { m["pending"] = new JsonArray(); foreach (var ack in m["acks"].AsArray()) ack["sequence"] = 0; }
                        break;
                }
                changed++;
                return m;
            };
            race.Run();
            var problems = race.Verify(out _, out _);
            Assert.Equal(1, changed);
            Assert.Contains(problems, p => p.StartsWith(problem, StringComparison.Ordinal));
        }

        /// <summary>Review finding F2: what arrives may all be right while something that must arrive is missing.</summary>
        [Theory]
        [InlineData("press-result", 1, "no result of press 1 at tick")]
        [InlineData("press-result too-late", 1, "press result too-late for press 1, which has its answer")]
        [InlineData("press-result too-late", 1, "no result of press 1 at tick")]
        [InlineData("press-result tick", 1, "press result for press 1 at tick")]
        [InlineData("press-result twice", 1, "press result for press 1 at tick")]
        [InlineData("checkpoint", int.MaxValue, "no checkpoint for tick 600")]
        [InlineData("checksum", int.MaxValue, "no checksum for ticks 30 to ")]
        [InlineData("checkpoint", 1, "no checkpoint for tick 300")]
        [InlineData("checksum", 1, "no checksum for tick 30")]
        [InlineData("relay own", 1, "no answer to press 1")]
        public void NoticesWhatNeverArrived(string what, int times, string problem)
        {
            int changed = 0;
            var race = new VirtualRace(Two);
            race.Tamper = (bot, m) =>
            {
                if (bot != 0 || changed >= times || (string)m["t"] != what.Split(' ')[0] || what == "relay own" && (int)m["seat"] != 0) return m;
                changed++;
                switch (what)
                {
                    case "press-result too-late": m["outcome"] = "too-late"; return m;
                    case "press-result tick": m["tick"] = (long)m["tick"] + 1; return m;
                    case "press-result twice": race.Bots[0].Receive(Utf8(m), race.Now); return m;
                    default: return null;
                }
            };
            race.Run();
            var problems = race.Verify(out _, out _);
            Assert.InRange(changed, 1, times);
            Assert.Contains(problems, p => p.StartsWith(problem, StringComparison.Ordinal));
        }

        /// <summary>Review finding F4: at the time limit a race legally ends with unfinished cars, and only then.</summary>
        [Fact]
        public void AcceptsUnfinishedCarsAtTheTimeLimitOnly()
        {
            // Between the finishes of the two cars, and long before both.
            long between = (long)(Two.FinishTimes.Average() * 60);
            foreach (long limit in new[] { between, 700 })
            {
                List<string> Verify(long ended, Func<int, JsonObject, JsonObject> tamper = null)
                {
                    var race = new VirtualRace(Two, ended) { Tamper = tamper };
                    race.Run();
                    Assert.Equal(ended, race.Tick);
                    var finish = race.Bots[1].Finish;
                    Assert.Equal((ended, limit == 700 ? 2 : 1), (finish.Tick, finish.Standings.Count(s => s.FinishMs == null)));
                    return race.Verify(out _, out _, limit);
                }
                Assert.Empty(Verify(limit));
                Assert.Equal(Enumerable.Repeat("finish before every car had finished", 2), Verify(limit - 1));
                Assert.Equal("other standings", Assert.Single(Verify(limit, (bot, m) =>
                {
                    if (bot == 0 && (string)m["t"] == "finish") m["standings"].AsArray().Single(s => (int)s["rank"] == 2)["finishMs"] = 1000 * limit / 60;
                    return m;
                })));
            }
            // A race that goes on after the limit is as wrong as one that ends before it.
            var late = new VirtualRace(Two);
            late.Run();
            Assert.Equal(Enumerable.Repeat("finish after the time limit", 2), late.Verify(out _, out _, Two.Ticks - 1));
            // The bots know the live server's limit without being told.
            foreach (int laps in new[] { 1, 6 }) Assert.Equal(new RoomSetup("CODE", Fixtures.Newport, 2, laps).TickLimit, Replay.LiveTickLimit(laps));
        }

        /// <summary>A connection that broke has no last message to count up to, but whatever came shows what must have come before it.</summary>
        [Fact]
        public void NoticesWhatIsMissingBeforeAndAfterAReconnect()
        {
            foreach (bool after in new[] { false, true })
            {
                var race = new VirtualRace(Two);
                race.Tamper = (bot, m) => bot == 1 && (string)m["t"] == "checksum" && (long)m["tick"] == (after ? 420 : 270) ? null : m;
                race.Run(320);
                race.Drop(1);
                for (int i = 0; i < 10; i++) race.Step();
                race.Return(1);
                race.Run();
                Assert.Equal(after ? "no checksum for tick 420" : "no checksum for tick 270", Assert.Single(race.Verify(out _, out _)));
            }
        }

        /// <summary>
        /// Review finding F3: everybody loses the connection with the relay of an accepted press still on its way. No bot can
        /// confirm the state it returns to; the presses the room accepted can, and they show a wrong state or a missing press.
        /// </summary>
        [Fact]
        public void AcceptedPressesConfirmAReturnThatNoBotCan()
        {
            var accepted = new AcceptedPresses();
            var race = new VirtualRace(Two, create: setup => new AcceptedPresses.Room(setup, accepted));
            race.Run(320);
            JsonObject lost = null;
            race.Tamper = (_, m) =>
            {
                if ((string)m["t"] == "relay") lost ??= m;
                return lost == null ? m : null;
            };
            while (lost == null) race.Step();
            race.Drop(0);
            race.Drop(1);
            for (int i = 0; i < 20; i++) race.Step();
            race.Tamper = null;
            race.Return(0);
            race.Return(1);
            race.Run();
            Assert.Empty(race.Verify(out _, out var hashes));
            var segments = race.Bots.SelectMany((b, bot) => b.Segments.Select(s => (bot, s))).Zip(hashes, (s, h) => (s.bot, s.s, h)).ToArray();
            var resumed = Replay.Resumed(segments, Fixtures.Newport, race.Tick, likeTheRecording: false);
            Assert.Equal(new[] { (0, false), (1, false) }, resumed.Select(r => (r.Bot, r.Confirmed)));

            List<string> Differences() => accepted.Differences(resumed, Two.Circuit, Two.Lines, Two.Laps, Two.GridRotation);
            Assert.Equal(1 + race.Bots.Sum(b => b.OnTime + b.Retimed), accepted.All.Count);
            Assert.Empty(Differences());
            string right = resumed[1].Hash;
            resumed[1].Hash = "0123456789abcdef";
            Assert.StartsWith($"bot 1: resumed at tick {resumed[1].Tick}", Assert.Single(Differences()), StringComparison.Ordinal);
            resumed[1].Hash = right;
            accepted.Forget((int)lost["seat"], (long)lost["sequence"]);
            Assert.Equal(2, Differences().Count);
        }

        [Fact]
        public void ABadBootstrapIsNeverPlayedAndItsReplacementIs()
        {
            var race = new VirtualRace(Two);
            race.Run(320);
            race.Drop(1);
            for (int i = 0; i < 10; i++) race.Step();
            bool falsified = false;
            race.Tamper = (bot, m) =>
            {
                if (bot != 1 || falsified || (string)m["t"] != "checkpoint") return m;
                Assert.Equal("bootstrap", (string)m["reason"]);
                falsified = true;
                // One bit of the state; the hash still says what it should be.
                byte[] state = Convert.FromBase64String((string)m["state"]);
                state[^10] ^= 1;
                m["state"] = Convert.ToBase64String(state);
                return m;
            };
            race.Return(1);
            race.Step();
            Assert.True(falsified);
            Assert.False(race.Bots[1].HasRace);
            race.Run();
            Assert.Equal("resync", race.Bots[1].Segments[1].Bootstrap.Reason);
            Assert.Equal("checkpoint: restore", Assert.Single(race.Verify(out _, out var hashes)));
            foreach (var known in hashes) Assert.All(known, k => Assert.Equal(hashes[0][k.Key], k.Value));
        }
    }

    /// <summary>Whole races in real time, over sockets, with the server's own threads.</summary>
    [Collection(SocketCollection.Name)]
    public sealed class RealTimeTests
    {
        [Fact]
        public async Task RacesWithASlowReaderAndReconnectsMatchEverywhere()
        {
            var recordings = Recordings.Load(AppContext.BaseDirectory);
            RaceScript Script(string kind, string id, Action<BotScript[]> change)
            {
                var recording = recordings.Races.Single(r => r.Id == id);
                var bots = recording.Lines.Select((line, seat) => new BotScript { Line = line, Presses = recording.Presses[seat] }).ToArray();
                change(bots);
                return new RaceScript { Kind = kind, Recording = recording, Bots = bots, Seed = id.Length };
            }
            var log = new StringWriter();
            await using var server = await RaceServer.StartAsync(new ServerOptions { Port = 0 }, RaceServer.LoadTrack(), log);
            var races = new[]
            {
                Script("steady", "coastal-launch-2p-1l", _ => { }),
                Script("slow-reader", "coastal-launch-3p-1l", bots => bots[1].Network.ReadPause = 200),
                Script("joint-reconnect", "coastal-launch-5p-1l", bots => { foreach (var bot in bots) bot.Drops = new[] { (400L, 800) }; }),
                Script("delay", "coastal-launch-2p-1l-hazard", bots =>
                {
                    foreach (var bot in bots) { bot.Network.RoundTrip = 80; bot.Network.Jitter = 20; }
                    bots[1].Drops = new[] { (200L, 300), (700L, 1500) };
                }),
            }.Select(script => new BotRace(new Uri(server.Address), recordings.Track, script)).ToArray();
            await Task.WhenAll(races.Select(race => race.Play()));
            var reports = races.Select(race => race.Verify()).ToArray();

            // How many presses were on time depends on the machine; that everybody computed the same race does not.
            foreach (var report in reports) { Assert.Empty(report.Problems); Assert.True(report.Finished); }
            Assert.Equal(new[] { 0, 0, 5, 2 }, reports.Select(r => r.Reconnects));
            Assert.All(reports, r => Assert.Equal(0, r.CutByServer));
            Assert.Equal(4, server.Parts.Stats.RacesFinished);
            Assert.Equal(0, server.Parts.Stats.RoomsFailed);
            string written = JsonSerializer.Serialize(reports) + log;
            foreach (var identity in races.SelectMany(race => race.Identities))
                foreach (string secret in new[] { identity.SeatId, identity.SeatKey, identity.Room }) Assert.DoesNotContain(secret, written);
        }
    }
}
