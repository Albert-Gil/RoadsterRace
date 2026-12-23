using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using RoadsterRace.Core.Route;
using Xunit;

namespace RoadsterRace.Room.Tests
{
    /// <summary>What neither the traces nor the corpus shows: joining, lines, the start, leaving, and the result.</summary>
    public sealed class RoomTests
    {
        private static readonly string[] Lines = RecordedRace.Load("coastal-launch-4p-1l").Lines;

        private static Table NewTable(int seats, long? tickLimit = null, int holdTicks = 5, int countdownTicks = 0)
        {
            var track = Fixtures.Newport;
            return new Table(new RaceRoom(new RoomSetup("harbor42", track, seats, 1, countdownTicks: countdownTicks, tickLimit: tickLimit, holdTicks: holdTicks)), track);
        }

        /// <summary>A room whose players, on connections 1 to n, hold seats 0 to n - 1.</summary>
        private static Table Joined(int seats, int players, int holdTicks = 5)
        {
            var table = NewTable(seats, holdTicks: holdTicks);
            for (int i = 1; i <= players; i++) table.Join(i);
            table.Advance();
            return table;
        }

        /// <summary>Sends each player's line and runs until it is checked; the last boundary is the one that may start the race.</summary>
        private static void Draw(Table table, params (int Connection, int Seat)[] players)
        {
            foreach (var (connection, seat) in players) table.Send(connection, new Line(1, seat, Lines[connection % Lines.Length]));
            table.Advance();
            table.Advance();
        }

        private static JsonNode Example(string name) => Fixtures.Json("net", "server", "protocol", "valid", name + ".json");
        private static IEnumerable<string> Fields(JsonNode message) => message.AsObject().Select(f => f.Key).OrderBy(k => k, StringComparer.Ordinal);
        private static (string, string) Refusal(Table table, int connection) =>
            Assert.Single(table.To(connection)) is Reject r ? (r.Reason, r.Detail) : throw new InvalidOperationException("not a reject");

        // ---- The messages the traces leave out: the first welcome and start, and finish.

        [Fact]
        public void TheFirstWelcomeAndStartAreThoseOfTheContract()
        {
            var ask = Example("join-create");
            var setup = RoomSetup.FromJoin(new Join(VersionSet.Of(Fixtures.Newport), null, "Alba", "glacier", (string)ask["circuit"], (int)ask["laps"], 2),
                "harbor42", Fixtures.Newport, out string problem);
            Assert.Null(problem);
            var table = new Table(new RaceRoom(setup), Fixtures.Newport);
            table.Join(1).Join(2).Advance();
            for (int seat = 0; seat < 2; seat++)
            {
                var welcome = Wire.Write(Assert.Single(table.To(seat + 1)));
                Assert.Equal(Fields(Example("welcome")), Fields(welcome));
                Assert.Equal((seat, 0, 0, 0, "harbor42"), ((int)welcome["seat"], (int)welcome["host"], (int)welcome["round"], (int)welcome["lastSequence"], (string)welcome["room"]));
                Assert.True(JsonNode.DeepEquals(ask["versions"], welcome["versions"]));
            }
            Assert.NotEqual(table.Welcomes[1].SeatId, table.Welcomes[2].SeatId);
            Assert.NotEqual(table.Welcomes[1].SeatKey, table.Welcomes[2].SeatKey);
            Assert.Equal(32, table.Welcomes[1].SeatKey.Length);

            Draw(table, (1, 0), (2, 1));
            var expected = Example("start").AsObject();
            for (int seat = 0; seat < 2; seat++) expected["lines"][seat]["samples"] = Lines[seat + 1];
            foreach (int connection in new[] { 1, 2 }) Assert.True(JsonNode.DeepEquals(expected, Wire.Write(Assert.Single(table.To(connection)))));

            // The first countdown boundary is the next one.
            table.Send(1, new Ping("p", 0.5)).Advance();
            Assert.Equal((-180L, 0.0, 0.5), Assert.Single(table.To(1)) is Pong p ? (p.Tick, p.Fraction, p.ClientMs) : default);
        }

        [Fact]
        public void TheTimeLimitEndsTheRaceAndTheRoomStillAnswers()
        {
            var table = NewTable(2, tickLimit: 100);
            table.StartRace(Lines.Take(2).ToArray());
            for (int i = 0; i < 99; i++) Assert.DoesNotContain(table.Advance().Sent, s => s.Message is Finish);
            Assert.False(table.Room.Finished);
            table.Advance();
            Assert.True(table.Room.Finished);
            var finish = Assert.IsType<Finish>(Assert.Single(table.To(1)));
            Assert.Same(finish, Assert.Single(table.To(2)));
            Assert.Equal(100, finish.Tick);
            Assert.Equal(new[] { 1, 2 }, finish.Standings.Select(s => s.Rank));
            Assert.True(finish.Standings[0].ProgressCm > finish.Standings[1].ProgressCm);
            Assert.All(finish.Standings, s => Assert.Null(s.FinishMs));
            var written = Wire.Write(finish);
            Assert.Equal(Fields(Example("finish")), Fields(written));
            Assert.Equal(Fields(Example("finish")["standings"][0]), Fields(written["standings"][0]));

            table.Send(1, new Press(1, 0, 100, Ability.Hop, 1)).Send(1, new Ping("p", 1)).Send(1, new Resync(1, 90)).Advance();
            var answers = table.To(1).ToArray();
            Assert.Equal((Outcome.NotRacing, 100L), answers[0] is PressResult r ? (r.Outcome, r.Tick) : default);
            Assert.Equal(100, Assert.IsType<Pong>(answers[1]).Tick);
            Assert.Equal((CheckpointReason.Resync, 100L), answers[2] is Checkpoint c ? (c.Reason, c.Tick) : default);
            Assert.Equal(3, answers.Length);
            Assert.Equal(100, table.Room.Race.Tick);

            // Whoever comes back after the end also gets the result.
            table.Join(3, table.Welcomes[2]).Advance();
            Assert.Equal(new[] { typeof(Welcome), typeof(Start), typeof(Checkpoint), typeof(Finish) }, table.To(3).Select(m => m.GetType()));
        }

        [Fact]
        public void TheDefaultLimitsAreThoseOfThePlan()
        {
            var setup = new RoomSetup("r", Fixtures.Newport, 2, 3);
            Assert.Equal((180, 1800, 3 * 7200L), (setup.CountdownTicks, setup.HoldTicks, setup.TickLimit));
        }

        // ---- Joining.

        [Theory]
        [InlineData("coastal-launch", 2, 1, null)]
        [InlineData("coastal-launch", 6, 6, null)]
        [InlineData("lax", 2, 1, "circuit")]
        [InlineData(null, 2, 1, "circuit")]
        [InlineData("coastal-launch", 1, 1, "seats")]
        [InlineData("coastal-launch", 7, 1, "seats")]
        [InlineData("coastal-launch", null, 1, "seats")]
        [InlineData("coastal-launch", 2, 0, "laps")]
        [InlineData("coastal-launch", 2, 7, "laps")]
        [InlineData("coastal-launch", 2, null, "laps")]
        public void AJoinCreatesOnlyLiveRooms(string circuit, int? seats, int? laps, string expected)
        {
            var setup = RoomSetup.FromJoin(new Join(VersionSet.Of(Fixtures.Newport), null, "Ana", "ember", circuit, laps, seats), "r", Fixtures.Newport, out string problem);
            Assert.Equal((expected, expected == null), (problem, setup != null));
        }

        [Fact]
        public void RefusesAnyOtherVersionAndSaysItsOwn()
        {
            var v = VersionSet.Of(Fixtures.Newport);
            var others = new[]
            {
                new VersionSet(1, v.Rules, v.Compiler, v.Contact, v.TrackId, v.TrackVersion, v.StateHash),
                new VersionSet(v.Protocol, 23, v.Compiler, v.Contact, v.TrackId, v.TrackVersion, v.StateHash),
                new VersionSet(v.Protocol, v.Rules, 20, v.Contact, v.TrackId, v.TrackVersion, v.StateHash),
                new VersionSet(v.Protocol, v.Rules, v.Compiler, 2, v.TrackId, v.TrackVersion, v.StateHash),
                new VersionSet(v.Protocol, v.Rules, v.Compiler, v.Contact, "lax", v.TrackVersion, v.StateHash),
                new VersionSet(v.Protocol, v.Rules, v.Compiler, v.Contact, v.TrackId, 7, v.StateHash),
                new VersionSet(v.Protocol, v.Rules, v.Compiler, v.Contact, v.TrackId, v.TrackVersion, 2),
            };
            var table = NewTable(2);
            for (int i = 0; i < others.Length; i++) table.Join(i + 1, versions: others[i]);
            table.Advance();
            for (int i = 0; i < others.Length; i++)
            {
                var reject = Wire.Write(Assert.Single(table.To(i + 1)));
                Assert.Equal(RejectReason.VersionMismatch, (string)reject["reason"]);
                Assert.True(JsonNode.DeepEquals(Example("join-create")["versions"], reject["server"]));
            }
            Assert.True(table.Room.Empty);
        }

        [Fact]
        public void AFullOrStartedRoomTakesNobodyNew()
        {
            var table = Joined(2, 2);
            table.Join(3).Join(1).Advance();
            Assert.Equal((RejectReason.RoomFull, null), Refusal(table, 3));
            Assert.Equal((RejectReason.BadMessage, "already joined"), Refusal(table, 1));
            Draw(table, (1, 0), (2, 1));
            table.Send(2, new Leave()).Join(3).Advance();
            Assert.Equal(RejectReason.RoomFull, Refusal(table, 3).Item1);
        }

        [Fact]
        public void AnotherSeatsPressOrLineIsRefusedAndTheConnectionStays()
        {
            var table = Joined(2, 2);
            table.Send(1, new Line(1, 1, Lines[0])).Advance();
            Assert.Equal((RejectReason.NotYourSeat, null), Refusal(table, 1));
            Assert.Empty(table.Last.Jobs);
            Draw(table, (1, 0), (2, 1));
            table.Send(1, new Press(1, 1, 0, Ability.Hop, 1)).Advance();
            Assert.Equal((RejectReason.NotYourSeat, null), Refusal(table, 1));
            Assert.Empty(table.To(2));
            table.Send(1, new Press(1, 0, 1, Ability.Hop, 1)).Advance();
            Assert.Equal(0, Assert.IsType<Relay>(Assert.Single(table.To(2))).Seat);
        }

        // ---- Lines.

        [Fact]
        public void ABadLineIsRefusedAndMayBeSentAgain()
        {
            var table = Joined(2, 2);
            Draw(table, (2, 1));
            void Refused(string samples, string reason, string detail)
            {
                table.Send(1, new Line(1, 0, samples)).Advance();
                table.Advance();
                var refusal = Refusal(table, 1);
                Assert.Equal(reason, refusal.Item1);
                if (detail != null) Assert.Equal(detail, refusal.Item2); else Assert.False(string.IsNullOrEmpty(refusal.Item2));
                Assert.Empty(table.To(2));
            }
            Refused(Lines[0].Substring(1), RejectReason.BadMessage, "line: length");
            Refused(Lines[0].Substring(0, 3 * DrawnLine.SampleChars), RejectReason.BadLine, "line: too few samples");
            // Half a lap: the compiler refuses it with its own text.
            Refused(Lines[0].Substring(0, Lines[0].Length / DrawnLine.SampleChars / 2 * DrawnLine.SampleChars), RejectReason.BadLine, null);
            table.Send(1, new Line(2, 0, Lines[0])).Advance();
            Assert.Equal((RejectReason.BadLine, "round"), Refusal(table, 1));
            Assert.Equal(0, table.Room.Round);
            Draw(table, (1, 0));
            Assert.IsType<Start>(Assert.Single(table.To(1)));
            table.Send(1, new Line(1, 0, Lines[0])).Advance();
            Assert.Equal((RejectReason.BadLine, "round"), Refusal(table, 1));
        }

        [Fact]
        public void ANewerLineReplacesTheOneStillBeingChecked()
        {
            var table = Joined(2, 2);
            Draw(table, (2, 1));
            table.HoldJobs = true;
            table.Send(1, new Line(1, 0, "not a line")).Send(1, new Line(1, 0, Lines[0])).Advance();
            table.Send(1, new Line(1, 0, Lines[3])).Advance();
            Assert.Equal(3, table.Held.Count);
            // Neither the old refusal nor the old route reaches the race.
            table.Return(table.Held[0]).Return(table.Held[1]).Advance();
            Assert.Empty(table.Last.Sent);
            table.Return(table.Held[2]).Advance();
            Assert.Equal(new[] { Lines[3], Lines[2] }, Assert.IsType<Start>(Assert.Single(table.To(1))).Lines);
        }

        [Fact]
        public void ALineOfAPlayerWhoLeftReachesNobody()
        {
            var table = Joined(2, 2);
            Draw(table, (2, 1));
            table.HoldJobs = true;
            table.Send(1, new Line(1, 0, Lines[0])).Advance();
            table.Send(1, new Leave()).Join(3).Advance();
            table.Return(table.Held[0]).Advance();
            Assert.Empty(table.Last.Sent);
            Assert.Equal(0, table.Room.Round);
        }

        // ---- Leaving before the start (Q226 A).

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TheOthersGoOnWhenAPlayerLeavesAndTheirNumbersCloseUp(bool dropped)
        {
            var table = Joined(4, 4);
            Draw(table, (1, 0), (3, 2), (4, 3));
            var before = table.Welcomes.ToDictionary(w => w.Key, w => w.Value);
            Assert.Empty(table.Last.Sent);
            if (dropped)
            {
                table.Drop(2).Advance();
                for (int i = 1; i < 4; i++) table.Advance();
                Assert.Equal(0, table.Room.Round);
                Assert.Empty(table.Last.Sent);
            }
            else table.Send(2, new Leave());
            table.Advance();
            Assert.Equal(dropped ? Array.Empty<int>() : new[] { 2 }, table.Last.Closed);
            Assert.Equal(1, table.Room.Round);
            Assert.Empty(table.To(2));
            foreach (var (connection, seat) in new[] { (1, 0), (3, 1), (4, 2) })
            {
                var messages = table.To(connection).ToArray();
                Assert.Equal(2, messages.Length);
                var welcome = Assert.IsType<Welcome>(messages[0]);
                Assert.Equal((seat, 0, 0, before[connection].SeatId, before[connection].SeatKey), (welcome.Seat, welcome.Host, welcome.Round, welcome.SeatId, welcome.SeatKey));
                Assert.Equal(new[] { Lines[1], Lines[3], Lines[0] }, Assert.IsType<Start>(messages[1]).Lines);
            }
            // The race is the one those three lines give, and a player presses under the new number only.
            var expected = Fixtures.Scratch(RoomSetup.LiveCircuit, new[] { Lines[1], Lines[3], Lines[0] }, 1, 0);
            table.Send(4, new Press(1, 3, 0, Ability.Thrust, 1)).Send(3, new Press(1, 1, 0, Ability.Thrust, 1)).Advance();
            Assert.Equal(new[] { "relay", "reject" }, table.To(4).Select(m => (string)Wire.Write(m)["t"]));
            Assert.Equal(RejectReason.NotYourSeat, table.To(4).OfType<Reject>().Single().Reason);
            expected.PressThrust(1);
            expected.Step();
            Assert.Equal(expected.Hash(), table.Room.Race.Hash());
        }

        [Fact]
        public void TheHostRolePassesOnAndClosesUpToo()
        {
            var table = Joined(3, 3);
            Draw(table, (2, 1), (3, 2));
            table.Send(1, new Leave()).Advance();
            Assert.Equal((0, 0), (table.Welcomes[2].Seat, table.Welcomes[2].Host));
            Assert.Equal((1, 0), (table.Welcomes[3].Seat, table.Welcomes[3].Host));
        }

        [Fact]
        public void NobodyIsRenumberedWhenTheLastSeatLeaves()
        {
            var table = Joined(3, 3);
            Draw(table, (1, 0), (2, 1));
            table.Send(3, new Leave()).Advance();
            Assert.IsType<Start>(Assert.Single(table.To(1)));
            Assert.IsType<Start>(Assert.Single(table.To(2)));
        }

        [Fact]
        public void ANewPlayerMayTakeTheFreeSeatBeforeTheStart()
        {
            var table = Joined(3, 3);
            Draw(table, (1, 0));
            table.Send(2, new Leave()).Advance();
            table.Join(4).Advance();
            Assert.Equal(1, table.Welcomes[4].Seat);
            Assert.NotEqual(table.Welcomes[2].SeatId, table.Welcomes[4].SeatId);
            // The room waits for the new player as well.
            Draw(table, (3, 2));
            Assert.Equal(0, table.Room.Round);
            Draw(table, (4, 1));
            Assert.All(new[] { 1, 3, 4 }, c => Assert.IsType<Start>(Assert.Single(table.To(c))));
        }

        [Fact]
        public void LeavingAndComingBackDoesNotShrinkTheRoom()
        {
            // A seat is given up only until somebody takes it, so players who have not joined yet are still waited for.
            var table = Joined(4, 2);
            for (int connection = 2; connection < 5; connection++)
            {
                table.Send(connection, new Leave()).Advance();
                table.Join(connection + 1).Advance();
                Assert.Equal(1, table.Welcomes[connection + 1].Seat);
            }
            table.Join(6).Advance();
            Draw(table, (1, 0), (5, 1), (6, 2));
            for (int i = 0; i < 20; i++) Assert.Empty(table.Advance().Sent);
            table.Join(7).Advance();
            Draw(table, (7, 3));
            Assert.Equal(4, Assert.IsType<Start>(Assert.Single(table.To(1))).Lines.Count);
        }

        [Fact]
        public void OnePlayerAloneNeverStarts()
        {
            var table = Joined(2, 2);
            Draw(table, (1, 0));
            table.Send(2, new Leave()).Advance();
            for (int i = 0; i < 20; i++) Assert.Empty(table.Advance().Sent);
            Assert.False(table.Room.Empty);
            table.Join(3).Advance();
            Draw(table, (3, 1));
            Assert.Equal(1, table.Room.Round);
            Assert.True(Joined(2, 1).Send(1, new Leave()) is var alone && alone.Advance().Closed.Single() == 1 && alone.Room.Empty);
        }

        [Fact]
        public void ADroppedPlayerComesBackToTheSeatAndTheLine()
        {
            var table = Joined(2, 2, holdTicks: 10);
            Draw(table, (1, 0));
            var identity = table.Welcomes[1];
            table.Drop(1).Advance();
            for (int i = 0; i < 8; i++) table.Advance();
            table.Join(3, identity).Send(3, new Ping("p", 1)).Advance();
            // No race yet: no start, no checkpoint and no clock to report.
            var welcome = Assert.IsType<Welcome>(Assert.Single(table.To(3)));
            Assert.Equal((0, 0, identity.SeatId), (welcome.Seat, welcome.Round, welcome.SeatId));
            for (int i = 0; i < 20; i++) table.Advance();
            Draw(table, (2, 1));
            Assert.Equal(Lines[1], Assert.IsType<Start>(Assert.Single(table.To(3))).Lines[0]);
        }

        // ---- Reconnecting and leaving during the race. The traces hold the bootstrap itself.

        [Fact]
        public void OnlyTheRightKeyTakesASeatBack()
        {
            var table = Joined(2, 2);
            var (mine, other) = (table.Welcomes[1], table.Welcomes[2]);
            Join With(string id, string key) => new Join(VersionSet.Of(Fixtures.Newport), "r", "Ana", "ember", seatId: id, seatKey: key);
            table.Send(11, With(mine.SeatId, other.SeatKey)).Send(12, With(mine.SeatId, null)).Send(13, With(null, mine.SeatKey)).Send(14, With("s-0", mine.SeatKey)).Advance();
            foreach (int connection in new[] { 11, 12, 13, 14 }) Assert.Equal((RejectReason.NotYourSeat, "seat identity"), Refusal(table, connection));
            Assert.Empty(table.Last.Closed);
            // Of two returns in one batch the later one holds the seat.
            table.Join(15, mine).Join(16, mine).Advance();
            Assert.Equal(new[] { 1, 15 }, table.Last.Closed);
            Assert.Empty(table.To(15));
            Assert.IsType<Welcome>(Assert.Single(table.To(16)));
        }

        [Fact]
        public void ADroppedPlayerMissesTheStartAndRejoinsUnderTheNewNumber()
        {
            var table = Joined(3, 3, holdTicks: 1000);
            Draw(table, (1, 0), (3, 2));
            var identity = table.Welcomes[3];
            table.Drop(3).Advance();
            table.Send(2, new Leave()).Advance();
            // The race starts without waiting for the lost connection.
            Assert.Equal(new[] { 1, 1 }, table.Last.Sent.Select(s => s.Connection));
            var expected = Fixtures.Scratch(RoomSetup.LiveCircuit, new[] { Lines[1], Lines[3] }, 1, 0);
            void Step() { table.Advance(); expected.Step(); Assert.Equal(expected.Hash(), table.Room.Race.Hash()); }
            for (int i = 0; i < 59; i++) { Step(); Assert.All(table.Last.Sent, s => Assert.Equal(1, s.Connection)); }
            table.Join(4, identity);
            Step();
            var bootstrap = table.To(4).Take(3).ToArray();
            Assert.Equal((1, 1, identity.SeatId), bootstrap[0] is Welcome w ? (w.Seat, w.Round, w.SeatId) : default);
            Assert.Equal(new[] { Lines[1], Lines[3] }, Assert.IsType<Start>(bootstrap[1]).Lines);
            var checkpoint = Assert.IsType<Checkpoint>(bootstrap[2]);
            Assert.Equal((CheckpointReason.Bootstrap, 59L), (checkpoint.Reason, checkpoint.Tick));
            Assert.Null(CorpusRaceTests.RestoreProblem(checkpoint, Fixtures.Scratch(RoomSetup.LiveCircuit, new[] { Lines[1], Lines[3] }, 1, 0)));
            // It takes part again at once: this very tick has a checksum.
            Assert.Equal(60, Assert.IsType<Checksum>(Assert.Single(table.To(4).Skip(3))).Tick);
            table.Send(4, new Press(1, 1, 60, Ability.Thrust, 1));
            expected.PressThrust(1);
            Step();
            Assert.Equal(new[] { "relay", "press-result" }, table.To(4).Select(m => (string)Wire.Write(m)["t"]));
        }

        [Fact]
        public void APressFromAFinishedCarLeavesNothingBehind()
        {
            var recorded = RecordedRace.Load("coastal-launch-2p-1l");
            int first = recorded.FinishTimes[0] < recorded.FinishTimes[1] ? 0 : 1;
            var table = NewTable(2);
            table.StartRace(recorded.Lines);
            var sequence = new long[2];
            var arrivals = recorded.Presses.ToLookup(p => p.Tick);
            void Step(long at)
            {
                foreach (var p in arrivals[at]) table.Send(p.Seat + 1, new Press(1, p.Seat, p.Tick, p.Ability, ++sequence[p.Seat]));
                table.Advance();
                Assert.Equal(recorded.Hash(at + 1), table.Room.Race.Hash());
            }
            long tick = 0;
            while (!table.Room.Race.Cars[first].State.Finished) Step(tick++);
            Assert.False(table.Room.Finished);
            foreach (var ability in new[] { Ability.Hop, Ability.Thrust }) table.Send(first + 1, new Press(1, first, tick, ability, ++sequence[first]));
            Step(tick++);
            Assert.Equal(new[] { Outcome.Unavailable, Outcome.Unavailable }, table.To(first + 1).OfType<PressResult>().Select(r => r.Outcome));
            table.Send(first + 1, new Resync(1, tick)).Advance();
            var checkpoint = table.To(first + 1).OfType<Checkpoint>().First();
            Assert.Null(CorpusRaceTests.RestoreProblem(checkpoint, Fixtures.Scratch(recorded.Circuit, recorded.Lines, recorded.Laps, recorded.GridRotation)));
            for (tick++; !table.Room.Finished; tick++) Step(tick);
            Assert.Equal(recorded.Ticks, tick);
        }

        [Fact]
        public void NothingCountsAfterALeaveOnTheSameConnection()
        {
            var table = NewTable(2);
            table.StartRace(Lines.Take(2).ToArray());
            table.Send(1, new Press(1, 0, 0, Ability.Hop, 1)).Send(1, new Leave()).Send(1, new Press(1, 0, 0, Ability.Thrust, 2)).Send(1, new Ping("p", 1)).Advance();
            Assert.Equal(new[] { (Ability.Hop, 1L) }, table.To(2).OfType<Relay>().Select(r => (r.Ability, r.Sequence)));
            Assert.DoesNotContain(table.To(1), m => m is Pong);
            Assert.Equal(new[] { 1 }, table.Last.Closed);
        }

        [Fact]
        public void TheCarOfAPlayerWhoLeavesRacesOnUnchanged()
        {
            // The other phones simulate that car too, so taking it out would part them from the server.
            var recorded = RecordedRace.Load("coastal-launch-2p-1l");
            var table = NewTable(2);
            table.StartRace(recorded.Lines);
            var sequence = new long[2];
            long last = recorded.Presses.Where(p => p.Seat == 1).Max(p => p.Tick);
            for (long at = 0; !table.Room.Finished; at++)
            {
                // Seat 1 sends two ticks ahead and leaves with its last press still waiting.
                foreach (var p in recorded.Presses.Where(p => p.Tick - 2 * p.Seat == at)) table.Send(p.Seat + 1, new Press(1, p.Seat, p.Tick, p.Ability, ++sequence[p.Seat]));
                if (at == last - 1) table.Send(2, new Leave());
                table.Advance();
                Assert.Equal(recorded.Hash(at + 1), table.Room.Race.Hash());
                if (at >= last - 1) Assert.Empty(table.To(2));
            }
            Assert.Equal(2, Assert.Single(table.To(1).OfType<Finish>()).Standings.Count(s => s.FinishMs != null));
            table.Join(3, table.Welcomes[2]).Advance();
            Assert.Equal(RejectReason.NotYourSeat, Refusal(table, 3).Item1);
            Assert.False(table.Room.Empty);
            table.Send(1, new Leave()).Advance();
            Assert.True(table.Room.Empty);
        }
    }
}
