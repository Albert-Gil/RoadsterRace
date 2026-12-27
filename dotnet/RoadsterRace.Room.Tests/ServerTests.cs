using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json.Nodes;
using RoadsterRace.Server;
using Xunit;

namespace RoadsterRace.Room.Tests
{
    /// <summary>
    /// NET-03.1.3: the server on real sockets. The test runs every boundary itself and waits for each message to arrive, so the
    /// races must equal their recordings exactly and nothing depends on the speed of the machine.
    /// </summary>
    [Collection(SocketCollection.Name)]
    public sealed class ServerTests
    {
        private static readonly RecordedRace Two = RecordedRace.Load("coastal-launch-2p-1l"), One = RecordedRace.Load("coastal-launch-1p-1l");
        /// <summary>A checksum for every tick, so a player who keeps up has seen every state.</summary>
        private static readonly Timing EveryTick = new Timing(checksumEvery: 1);

        /// <summary>The checksums a player received are those of the recording, one for every tick it was connected.</summary>
        private static void SawTheRecording(TestSocket player, RecordedRace race, long from = 1)
        {
            var seen = player.Of("checksum");
            Assert.Equal(race.Ticks - from + 1, seen.Length);
            foreach (var checksum in seen) Assert.Equal(race.Hash((long)checksum["tick"]), (string)checksum["hash"]);
        }

        // ---- Races.

        [Fact]
        public async Task TwoRoomsAtOnceRunLikeEachAlone()
        {
            var races = new[] { RecordedRace.Load("coastal-launch-6p-1l"), RecordedRace.Load("coastal-launch-4p-2l"), RecordedRace.Load("lax-4p-1l") };
            await using var table = await ServerTable.Start();
            await Task.WhenAll(races.Select((race, i) => Task.Run(async () =>
            {
                var room = table.Open("ROOM" + i, race, EveryTick);
                await room.Start();
                Assert.Equal(-1, await room.Play());
                Assert.Equal(race.Ticks, room.Tick);
                foreach (var player in room.Players)
                {
                    var finish = await player.Next("finish");
                    Assert.Equal(race.Ticks, (long)finish["tick"]);
                    SawTheRecording(player, race);
                }
            })));
            Assert.Equal(0, table.Server.Parts.Stats.RoomsFailed);
        }

        [Fact]
        public async Task APlayerWhoReadsNothingIsCutAndDisturbsNobody()
        {
            var race = RecordedRace.Load("coastal-launch-3p-1l");
            const int slow = 1;
            await using var table = await ServerTable.Start(o => { o.MaxUnsentBytes = 64 * 1024; o.SendBufferBytes = 16 * 1024; });
            // A checkpoint for every tick: about 2 MB per player, far more than both operating systems keep with these buffers.
            var timing = new Timing(checksumEvery: 1, checkpointEvery: 1);
            var stuck = table.Open("STUCK", race, timing);
            var other = table.Open("OTHER", Two, EveryTick);
            await stuck.Start(slow);
            await other.Start();
            // The stuck player presses nothing, so the race must be the recording without those presses.
            Assert.Equal(new long[] { -1, -1 }, await Task.WhenAll(
                stuck.Play(presses: seat => seat != slow, hash: Without(race, slow), paced: new[] { 0, 2 }), other.Play(paced: new[] { 0, 1 })));
            Assert.Equal(1, table.Server.Parts.Stats.ClosedFor("slow-reader"));
            foreach (int seat in new[] { 0, 2 }) await stuck.Players[seat].Next("finish");
            foreach (var player in other.Players) { await player.Next("finish"); SawTheRecording(player, Two); }
            Assert.InRange((long)JsonNode.Parse(await table.Http("/stats"))["messages"]["largestUnsentBytes"], 1, 64 * 1024 + 4096);
            // The seat is still there for the player.
            var back = await stuck.Rejoin(slow, stuck.Players[slow].Welcome);
            Assert.Equal("finish", (string)(await back.Next("finish"))["t"]);
            Assert.Equal(new[] { "welcome", "start", "checkpoint", "finish" }, back.Types());
        }

        [Fact]
        public async Task APlayerLostAsAnotherPressesDisturbsNobody()
        {
            var race = RecordedRace.Load("coastal-launch-3p-1l");
            Assert.Contains((174, 2, Ability.Thrust), race.Presses);
            await using var table = await ServerTable.Start();
            var room = table.Open("ROOM", race, EveryTick);
            await room.Start();
            bool dropped = false;
            Assert.Equal(-1, await room.Play(hash: Without(race, 1), presses: seat =>
            {
                if (seat == 2 && room.Tick == 174 && !dropped)
                {
                    // The room hears of the lost connection first, and must still wait for the press.
                    room.Players[1].Drop();
                    dropped = SpinWait.SpinUntil(() => room.Host.Posted.Lost == 1, 5000);
                }
                return seat != 1;
            }));
            Assert.True(dropped);
        }

        /// <summary>The same race without one seat's presses, straight through the simulation.</summary>
        private static Func<long, string> Without(RecordedRace race, int without)
        {
            var alone = Fixtures.Scratch(race.Circuit, race.Lines, race.Laps, race.GridRotation);
            return tick =>
            {
                while (alone.Tick < tick)
                {
                    foreach (var (at, seat, ability) in race.Presses.Where(p => p.Tick == (long)alone.Tick && p.Seat != without))
                        if (ability == Ability.Hop) alone.PressHop(seat); else alone.PressThrust(seat);
                    alone.Step();
                    alone.DrainEvents();
                }
                return alone.Hash();
            };
        }

        [Fact]
        public async Task ARoomThatFailsClosesAlone()
        {
            await using var table = await ServerTable.Start();
            var bad = table.Open("BAD", Two, new Timing(checkpointEvery: 100), create: setup => new Breaks(setup));
            var good = table.Open("GOOD", Two, EveryTick);
            await bad.Start();
            await good.Start();
            await good.Play(until: 300);
            await bad.Play(until: 99);
            await bad.Step();
            Assert.True(bad.Host.Over);
            foreach (var player in bad.Players) { await player.Ended(); Assert.Equal(WebSocketCloseStatus.InternalServerError, player.Closed); }
            Assert.Equal(-1, await good.Play());
            foreach (var player in good.Players) { await player.Next("finish"); SawTheRecording(player, Two); }
            Assert.Equal(1, table.Server.Parts.Stats.RoomsFailed);
            Assert.Equal(1, table.Server.OpenRooms);
            Assert.Contains("room-failed", table.Log.ToString());
        }

        private sealed class Breaks : RaceRoom
        {
            public Breaks(RoomSetup setup) : base(setup) { }
            internal override List<PendingPress> Pending() => throw new InvalidOperationException("broken on purpose");
        }

        // ---- Messages.

        [Fact]
        public async Task EveryClientExampleBehavesAsListedAndTheRaceGoesOn()
        {
            await using var table = await ServerTable.Start(o => o.MaxMessagesPerSecond = 1000);
            var room = table.Open("harbor42", Two, EveryTick);
            await room.Join(0);
            // The examples speak for seat 1.
            var ben = room.Players[1] = await TestSocket.Connect(table.Server);
            await ben.Send(TestSocket.Example("valid", "join-code"));
            await room.Step(1);
            Assert.Equal(1, (int)(await ben.Next("welcome"))["seat"]);

            int refused = 0;
            async Task Refused(string reason, string detail)
            {
                var reject = await ben.Next("reject", ++refused);
                Assert.Equal((reason, detail), ((string)reject["reason"], (string)reject["detail"]));
            }
            foreach (var (name, example) in MessageJsonTests.Examples("invalid"))
            {
                bool fromServer = MessageJsonTests.ServerTypes.Contains((string)example["message"]["t"]);
                bool judgedByWorker = !fromServer && ((string)example["detail"]).StartsWith("line: ");
                await ben.Send(example["message"]);
                if (judgedByWorker) { await room.Step(1); await room.Step(1); }
                await Refused((string)example["expect"], fromServer ? "type" : (string)example["detail"]);
            }
            // Three samples are a line in form, but no lap; a press before the race is not racing. The others need no answer yet.
            await ben.Send(TestSocket.Example("valid", "line"));
            await room.Step(1);
            await room.Step(1);
            await Refused("bad-line", "line: too few samples");
            foreach (string name in new[] { "press", "ping", "resync" }) await ben.Send(TestSocket.Example("valid", name));
            await room.Step(3);
            Assert.Equal("not-racing", (string)(await ben.Next("press-result"))["outcome"]);
            Assert.Equal(refused, ben.Of("reject").Length);
            var stranger = await TestSocket.Connect(table.Server);
            await stranger.Send(TestSocket.Example("valid", "join-reconnect"));
            await room.Step(1);
            Assert.Equal("not-your-seat", (string)(await stranger.Next("reject"))["reason"]);
            await stranger.Send(TestSocket.Example("valid", "join-create"));
            await TestSocket.Until(() => table.Server.OpenRooms == 2, "second room");

            for (int seat = 0; seat < 2; seat++) await room.SendLine(seat);
            await room.Step(2);
            await room.Step(2);
            // Bad messages in the middle of the race, and presses for the other seat.
            for (int i = 0; i < 20; i++)
            {
                Assert.Equal(-1, await room.Play(until: 50 * (i + 1)));
                await ben.SendText(i % 2 == 0 ? "{\"ns\":" : "[[[");
                await room.Players[0].Send(TestSocket.Message("press", ("round", 1), ("seat", 1), ("tick", room.Tick), ("ability", "hop"), ("sequence", 1)));
                room.Expect(1);
            }
            Assert.Equal(-1, await room.Play());
            foreach (var player in room.Players) { await player.Next("finish"); SawTheRecording(player, Two); }
            Assert.Equal(20, room.Players[0].Of("reject").Count(r => (string)r["reason"] == "not-your-seat"));
        }

        [Fact]
        public async Task TooMuchTooFastOrBinaryNeverStopsARoom()
        {
            await using var table = await ServerTable.Start();
            var room = table.Open("ROOM", Two, EveryTick);
            await room.Start();
            await room.Play(until: 30);

            // One byte over the limit, in several frames.
            var identity = room.Players[1].Welcome;
            var frame = Enumerable.Repeat((byte)' ', 256 * 1024).ToArray();
            for (int i = 0; i < 3; i++) await room.Players[1].SendBytes(frame, end: false);
            await room.Players[1].SendBytes(new byte[] { (byte)' ' });
            await room.Players[1].Ended();
            Assert.Equal(WebSocketCloseStatus.MessageTooBig, room.Players[1].Closed);
            await room.Step(lost: 1);
            var back = await room.Rejoin(1, identity);
            await back.Next("checkpoint");

            await back.SendBytes(new byte[] { 1, 2, 3 }, WebSocketMessageType.Binary);
            Assert.Equal("not text", (string)(await back.Next("reject"))["detail"]);

            for (int i = 0; i < 200 && back.Closed == null; i++)
            {
                try { await back.SendText("{}"); } catch (WebSocketException) { break; }
            }
            await back.Ended();
            Assert.Equal(1, table.Server.Parts.Stats.ClosedFor("too-many-messages"));
            await room.Step(lost: 1);
            await room.Rejoin(1, identity);
            // The seat had no press to lose at this point of the recording.
            Assert.DoesNotContain(Two.Presses, p => p.Seat == 1 && p.Tick <= 34);
            Assert.Equal(-1, await room.Play());
            await room.Players[0].Next("finish");
            SawTheRecording(room.Players[0], Two);
        }

        /// <summary>Review finding F1: a phone may try again before its first return was answered, and both reach one boundary.</summary>
        [Theory]
        [InlineData(false, false)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public async Task OfTwoReturnsAtOneBoundaryTheLaterOneRacesAndTheOthersAreClosed(bool racing, bool originalLost)
        {
            await using var table = await ServerTable.Start();
            var room = table.Open("ROOM", Two, EveryTick);
            if (racing) { await room.Start(); await room.Play(until: 12); }
            else { await room.Join(0); await room.Join(1); }
            var original = room.Players[0];
            if (originalLost) { original.Drop(); await room.Step(lost: 1); }
            var before = room.Host.Posted;
            await using var first = await TestSocket.Connect(table.Server);
            await first.Send(TestSocket.JoinMessage(room.Host.Code, original.Welcome));
            await TestSocket.Until(() => room.Host.Posted.Messages == before.Messages + 1, "first return");
            var second = room.Players[0] = await TestSocket.Connect(table.Server);
            await second.Send(TestSocket.JoinMessage(room.Host.Code, original.Welcome));
            await room.Step(2);

            await second.Next(racing ? "checkpoint" : "welcome");
            await first.Ended();
            await original.Ended();
            Assert.Equal(WebSocketCloseStatus.NormalClosure, first.Closed);
            if (!originalLost) Assert.Equal(WebSocketCloseStatus.NormalClosure, original.Closed);
            // Nothing of the race reaches the return that lost.
            Assert.Empty(first.Types());
            var stats = table.Server.Parts.Stats;
            Assert.Equal((originalLost ? 1 : 2, 1L), (stats.ClosedFor("seat-released"), (long)stats.Rejoins));

            if (!racing) { for (int seat = 0; seat < 2; seat++) await room.SendLine(seat); await room.Step(2); await room.Step(2); }
            Assert.Equal(-1, await room.Play());
            await second.Next("finish");
            Assert.Null(second.Closed);
            // One bootstrap in the running race, one `start` for the player who returned while drawing.
            Assert.Equal((1, 1), (second.Of("welcome").Length, second.Of("start").Length));
            Assert.Equal(racing ? 1 : 0, second.Of("checkpoint").Count(m => (string)m["reason"] == "bootstrap"));
        }

        [Fact]
        public async Task ARefusedReturnMayTryAgainAtOnce()
        {
            await using var table = await ServerTable.Start();
            var room = table.Open("ROOM", Two, EveryTick);
            await room.Start();
            await room.Play(until: 12);
            var original = room.Players[0];
            var wrong = original.Welcome.DeepClone().AsObject();
            wrong["seatKey"] = (string)room.Players[1].Welcome["seatKey"];
            var back = await room.Rejoin(0, wrong);
            Assert.Equal("not-your-seat", (string)(await back.Next("reject"))["reason"]);
            Assert.Equal((null, null), (back.Closed, original.Closed));
            await back.Send(TestSocket.JoinMessage(room.Host.Code, original.Welcome));
            await room.Step(1);
            await back.Next("checkpoint");
            await original.Ended();
            Assert.Equal(new[] { "reject", "welcome", "start", "checkpoint" }, back.Types().Take(4));
            Assert.Equal(-1, await room.Play());
        }

        // ---- Who gets what.

        [Fact]
        public async Task OnlyTheRacersReceiveLines()
        {
            await using var table = await ServerTable.Start();
            var room = table.Open("ROOM", Two, EveryTick);
            var idle = await TestSocket.Connect(table.Server);
            await room.Join(0);
            await room.Join(1);
            var left = room.Players[1];
            await left.Send(TestSocket.Message("leave"));
            await room.Step(1);
            await left.Ended();
            // The room is also told that the socket has ended.
            await room.Step(lost: 1);
            await room.Join(1);
            var third = await TestSocket.Connect(table.Server);
            await third.Send(TestSocket.JoinMessage("ROOM"));
            await room.Step(1);
            Assert.Equal("room-full", (string)(await third.Next("reject"))["reason"]);
            await room.SendLine(0);
            await room.Step(1);
            await room.Step(1);
            foreach (var player in room.Players) Assert.DoesNotContain(player.Raw, text => text.Contains(Two.Lines[0]));
            await room.SendLine(1);
            await room.Step(1);
            await room.Step(1);
            await room.Play(until: 40);
            foreach (var player in room.Players)
            {
                var start = await player.Next("start");
                Assert.Equal(Two.Lines, start["lines"].AsArray().Select(l => (string)l["samples"]));
                Assert.Single(player.Raw, text => text.Contains(Two.Lines[0]));
            }
            foreach (var outsider in new[] { idle, left, third }) Assert.DoesNotContain(outsider.Raw, text => Two.Lines.Any(text.Contains));
        }

        [Fact]
        public async Task NothingAboutAPlayerLeavesTheRoom()
        {
            await using var table = await ServerTable.Start();
            var room = table.Open("SECRETROOM", Two, new Timing(checkpointEvery: 100), create: setup => new Breaks(setup));
            await room.Start();
            await room.Play(until: 60);
            string health = await table.Http("/health"), stats = await table.Http("/stats");
            await room.Play(until: 99);
            await room.Step();
            Assert.True(room.Host.Over);
            string all = health + stats + await table.Http("/stats") + table.Log;
            Assert.Contains("room-failed", all);
            foreach (var player in room.Players)
                foreach (string secret in new[] { (string)player.Welcome["seatId"], (string)player.Welcome["seatKey"], "SECRETROOM", "Zyxwena", "127.0.0.1", Two.Lines[0].Substring(0, 32), "broken on purpose" })
                    Assert.DoesNotContain(secret, all);
            Assert.Equal(2, (int)JsonNode.Parse(stats)["connections"]["joins"]);
            Assert.Equal("coastal-launch", (string)JsonNode.Parse(health)["track"]["id"]);
        }

        // ---- Rooms.

        [Fact]
        public async Task AMessageCanOnlyCreateTheOneLiveRace()
        {
            await using var table = await ServerTable.Start(o => o.MaxRooms = 1);
            var player = await TestSocket.Connect(table.Server);
            int refused = 0;
            foreach (var (circuit, seats, laps, detail) in new[] { ("lax", 2, 1, "circuit"), ("coastal-launch", 1, 1, "seats"), ("coastal-launch", 7, 1, "seats"), ("coastal-launch", 2, 7, "laps") })
            {
                await player.Send(TestSocket.JoinMessage(null, circuit: circuit, seats: seats, laps: laps));
                Assert.Equal(("bad-message", detail), await Reason(player, ++refused));
            }
            var old = TestSocket.JoinMessage(null);
            old["versions"]["rules"] = 21;
            await player.Send(old);
            Assert.Equal(("version-mismatch", null), await Reason(player, ++refused));
            await player.Send(TestSocket.JoinMessage(null, new JsonObject { ["seatId"] = "s-1", ["seatKey"] = "k-1" }));
            Assert.Equal(("not-your-seat", null), await Reason(player, ++refused));
            Assert.Equal(0, table.Server.OpenRooms);

            await player.Send(TestSocket.JoinMessage(null));
            await TestSocket.Until(() => table.Server.OpenRooms == 1, "room");
            var second = await TestSocket.Connect(table.Server);
            await second.Send(TestSocket.JoinMessage(null));
            Assert.Equal(("room-full", "too many rooms"), await Reason(second, 1));
            await player.Send(TestSocket.JoinMessage(null));
            Assert.Equal(("bad-message", "already joined"), await Reason(player, ++refused));
        }

        private static async Task<(string, string)> Reason(TestSocket player, int n)
        {
            var reject = await player.Next("reject", n);
            return ((string)reject["reason"], (string)reject["detail"]);
        }

        [Fact]
        public async Task ARoomWaitsForPlayersWhoAllLostTheNetworkAndThenCloses()
        {
            await using var table = await ServerTable.Start(o => o.EmptyRoomHold = TimeSpan.FromSeconds(5));
            var room = table.Open("ROOM", Two, EveryTick);
            await room.Start();
            await room.Play(until: 30);
            var identities = room.Players.Select(p => p.Welcome).ToArray();
            foreach (var player in room.Players) player.Drop();
            await room.Step(lost: 2);
            for (int i = 0; i < 100; i++) await room.Step();
            Assert.Equal(131, room.Tick);
            for (int seat = 0; seat < 2; seat++) await room.Rejoin(seat, identities[seat]);
            for (int seat = 0; seat < 2; seat++) Assert.Equal(room.Tick + seat - 2, (long)(await room.Players[seat].Next("checkpoint"))["tick"]);
            foreach (var player in room.Players) player.Drop();
            await room.Step(lost: 2);
            for (int i = 0; i < 299; i++) await room.Step();
            Assert.False(room.Host.Over);
            await room.Step();
            Assert.True(room.Host.Over);
            Assert.Equal(0, table.Server.OpenRooms);
            var late = await TestSocket.Connect(table.Server);
            await late.Send(TestSocket.JoinMessage("ROOM", identities[0]));
            Assert.Equal("room-not-found", (await Reason(late, 1)).Item1);
        }

        [Fact]
        public async Task ARoomClosesOnceEverybodyLeftOrAfterTheRace()
        {
            await using var table = await ServerTable.Start(o => o.FinishedRoomHold = TimeSpan.FromSeconds(1));
            var left = table.Open("LEFT", Two);
            await left.Join(0);
            await left.Players[0].Send(TestSocket.Message("leave"));
            await left.Step(1);
            Assert.True(left.Host.Over);

            var raced = table.Open("RACED", One);
            await raced.Start();
            Assert.Equal(-1, await raced.Play());
            for (int i = 0; i < 59; i++) await raced.Step();
            Assert.False(raced.Host.Over);
            await raced.Step();
            Assert.True(raced.Host.Over);
            await raced.Players[0].Ended();
            Assert.Equal(WebSocketCloseStatus.NormalClosure, raced.Players[0].Closed);
            Assert.Equal("finish", raced.Players[0].Types().Last());

            var never = table.Open("NEVER", Two);
            await never.Join(0);
            for (int i = 0; i < 15 * 60 * 60 - 2; i++) await never.Step();
            Assert.False(never.Host.Over);
            await never.Step();
            Assert.True(never.Host.Over);
        }

        [Fact]
        public async Task GuessingCodesOrKeysBlocksTheAddress()
        {
            var time = new SetTime();
            await using var table = await ServerTable.Start(o => { o.MaxWrongGuesses = 4; o.Time = time; });
            var room = table.Open("ROOM", One);
            var guesser = await TestSocket.Connect(table.Server);
            for (int i = 0; i < 2; i++) { await guesser.Send(TestSocket.JoinMessage("NOROOM")); Assert.Equal("room-not-found", (await Reason(guesser, i + 1)).Item1); }
            for (int i = 0; i < 2; i++)
            {
                await guesser.Send(TestSocket.JoinMessage("ROOM", new JsonObject { ["seatId"] = "s-1", ["seatKey"] = "k-1" }));
                await room.Step(1);
                Assert.Equal("not-your-seat", (await Reason(guesser, i + 3)).Item1);
            }
            await guesser.Send(TestSocket.JoinMessage("ROOM"));
            await guesser.Ended();
            Assert.Equal(WebSocketCloseStatus.PolicyViolation, guesser.Closed);
            Assert.Equal(HttpStatusCode.TooManyRequests, await Upgrade(table));
            time.Now += TimeSpan.FromSeconds(59);
            Assert.Equal(HttpStatusCode.TooManyRequests, await Upgrade(table));
            time.Now += TimeSpan.FromSeconds(1);
            await room.Join(0);
        }

        private sealed class SetTime : TimeProvider
        {
            public DateTimeOffset Now = DateTimeOffset.UnixEpoch;
            public override DateTimeOffset GetUtcNow() => Now;
        }

        private static async Task<HttpStatusCode> Upgrade(ServerTable table, string origin = null)
        {
            using var socket = new ClientWebSocket();
            socket.Options.CollectHttpResponseDetails = true;
            if (origin != null) socket.Options.SetRequestHeader("Origin", origin);
            await Assert.ThrowsAsync<WebSocketException>(() => socket.ConnectAsync(new Uri(table.Server.Address), CancellationToken.None));
            return socket.HttpStatusCode;
        }

        [Fact]
        public async Task AConnectionThatNeverJoinsIsClosed()
        {
            await using var table = await ServerTable.Start(o => o.MaxWaitForJoin = TimeSpan.FromMilliseconds(300));
            var idle = await TestSocket.Connect(table.Server);
            await idle.Ended();
            Assert.Equal(WebSocketCloseStatus.PolicyViolation, idle.Closed);
            Assert.Equal(1, table.Server.Parts.Stats.ClosedFor("no-join"));
        }

        [Fact]
        public async Task OnlyThisPcAndNoWebPageCanConnect()
        {
            await using var table = await ServerTable.Start(o => o.MaxConnections = 1);
            Assert.Equal(HttpStatusCode.Forbidden, await Upgrade(table, "https://example.com"));
            await using var only = await TestSocket.Connect(table.Server);
            Assert.Equal(HttpStatusCode.ServiceUnavailable, await Upgrade(table));
            using var http = new HttpClient();
            Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync($"http://127.0.0.1:{table.Server.Port}/race")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"http://127.0.0.1:{table.Server.Port}/")).StatusCode);
            var outside = Dns.GetHostAddresses(Dns.GetHostName()).FirstOrDefault(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
            if (outside == null) return;
            using var tcp = new System.Net.Sockets.TcpClient();
            using var patience = new CancellationTokenSource(1000);
            await Assert.ThrowsAnyAsync<Exception>(() => tcp.ConnectAsync(outside, table.Server.Port, patience.Token).AsTask());
        }

        // ---- Time.

        private static long Ticks(double raceTicks) => (long)Math.Ceiling(raceTicks * Stopwatch.Frequency / 60);

        [Fact]
        public async Task TheRaceClockRisesEvenlyThroughEveryBoundary()
        {
            await using var table = await ServerTable.Start();
            var room = table.Open("ROOM", One, countdown: 3);
            await room.Join(0);
            await room.SendLine(0);
            await room.Step(1);
            Assert.False(room.Host.TryReadClock(0, out _, out _));
            await room.Step(1);
            // `start` went out at the boundary before the first of the three countdown ticks, which says -3.
            long first = room.Host.NextDue;
            for (int i = 0; i < 8; i++)
            {
                foreach (double part in new[] { 0.0, 0.25, 0.75, 0.99 })
                {
                    Assert.True(room.Host.TryReadClock(first + Ticks(i - 1 + part), out long tick, out double fraction));
                    Assert.Equal(-4 + i, tick);
                    Assert.InRange(fraction, part, part + 0.001);
                }
                await room.Step();
            }
            // A room that falls behind catches up, so its clock runs on; but only as far as it may catch up.
            Assert.True(room.Host.TryReadClock(room.Host.NextDue + Ticks(2.5), out long ahead, out _));
            Assert.Equal(room.Host.Room.Clock + 2, ahead);
            Assert.True(room.Host.TryReadClock(room.Host.NextDue + Ticks(1000), out ahead, out double rest));
            Assert.Equal((room.Host.Room.Clock + 14, 0), (ahead, rest));
        }

        [Fact]
        public async Task APingInTheRaceIsAnsweredBetweenBoundaries()
        {
            await using var table = await ServerTable.Start();
            var room = table.Open("ROOM", One, countdown: 3);
            await room.Join(0);
            await room.Players[0].Send(TestSocket.Example("valid", "ping"));
            await room.Step(1);
            await room.SendLine(0);
            await room.Step(1);
            await room.Step(1);
            // No boundary runs after this ping.
            await room.Players[0].Send(TestSocket.Example("valid", "ping"));
            var pong = await room.Players[0].Next("pong");
            Assert.Equal(("p42", 123456.5), ((string)pong["id"], (double)pong["clientMs"]));
            Assert.InRange((double)pong["fraction"], 0, 0.999999);
            Assert.Equal(new[] { "welcome", "start", "pong" }, room.Players[0].Types());
        }

        [Fact]
        public async Task AStalledRoomCatchesUpAQuarterSecondAndDropsTheRest()
        {
            await using var table = await ServerTable.Start();
            var room = table.Open("ROOM", One, countdown: 1);
            await room.Start();
            await room.Play(until: 1);
            long tick = room.Tick;
            room.Host.Pump(room.Host.NextDue + Ticks(10));
            Assert.Equal(tick + 11, room.Tick);
            room.Host.Pump(room.Host.NextDue - 1);
            Assert.Equal(tick + 11, room.Tick);
            room.Host.Pump(room.Host.NextDue + Ticks(60));
            Assert.Equal(tick + 11 + 16, room.Tick);
            Assert.InRange((double)JsonNode.Parse(await table.Http("/stats"))["boundaries"]["discardedMs"], 749, 751);
        }
    }

    /// <summary>The queue of lines to check, with jobs the test holds back.</summary>
    [Collection(SocketCollection.Name)]
    public sealed class LineWorkerTests
    {
        [Fact]
        public void ASeatHasOneLineRunningAndOneWaiting()
        {
            var track = Fixtures.Newport;
            var line = RecordedRace.Load("coastal-launch-1p-1l").Lines[0];
            var stats = new ServerStats();
            using var workers = new LineWorkers(2, stats, new ServerLog(System.IO.TextWriter.Null));
            object ana = new object(), ben = new object();
            using var hold = new ManualResetEventSlim();
            using var anaRuns = new ManualResetEventSlim();
            var done = new List<LineJob>();
            void Done(LineJob job) { lock (done) done.Add(job); }

            // The first job of Ana keeps its worker busy after the check, while the seat is free again: so hold both workers.
            var blockers = Enumerable.Range(0, 2).Select(_ => new LineJob(line, track, new object())).ToArray();
            int held = 0;
            foreach (var blocker in blockers) workers.Add(blocker, _ => { Interlocked.Increment(ref held); hold.Wait(); });
            SpinWait.SpinUntil(() => held == 2, 20000);
            var newer = Enumerable.Range(0, 5).Select(_ => new LineJob(line, track, ana)).ToArray();
            for (int i = 0; i < newer.Length; i++)
            {
                if (i > 0) newer[i - 1].Cancel();
                workers.Add(newer[i], Done);
                Assert.Equal(1, workers.Waiting);
            }
            var other = new LineJob(line, track, ben);
            workers.Add(other, Done);
            Assert.Equal(2, workers.Waiting);
            hold.Set();
            Assert.True(SpinWait.SpinUntil(() => { lock (done) return done.Count == 2; }, 20000));
            Assert.Equal(new HashSet<LineJob> { newer[4], other }, new HashSet<LineJob>(done));
            Assert.All(newer.Take(4), job => Assert.Null(job.Route));
            Assert.All(done, job => Assert.NotNull(job.Route));
        }

        [Fact]
        public void APercentileIsAtMostAnEighthTooHigh()
        {
            foreach (long us in new long[] { 0, 1, 7, 8, 9, 15, 16, 17, 100, 1000, 16667, 1000000, 60000000 })
                Assert.InRange(Durations.Top(Durations.Bucket(us)), us, us + us / 8);
            var times = new Durations();
            for (int i = 1; i <= 1000; i++) times.Add(TimeSpan.FromMicroseconds(i));
            Assert.InRange((long)times.Snapshot()["p50Us"], 500, 563);
            Assert.Equal(1000, (long)times.Snapshot()["p99Us"]);
        }
    }
}
