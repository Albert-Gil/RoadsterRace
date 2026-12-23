using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Determinism;
using RoadsterRace.Core.Simulation;
using Xunit;
using Xunit.Abstractions;

namespace RoadsterRace.Room.Tests
{
    /// <summary>
    /// All 46 corpus-u2 races, sent to a room only as `line` and `press` messages: every tick must have its recorded hash,
    /// every checkpoint must restore to its hash, and the result must be the recorded one.
    /// </summary>
    public sealed class CorpusRaceTests
    {
        private readonly ITestOutputHelper output;
        public CorpusRaceTests(ITestOutputHelper output) => this.output = output;

        public static IEnumerable<object[]> Races() => RecordedRace.Ids().Select(id => new object[] { id });

        /// <summary>A receiver's checks of section 7.1 on a race that is not live; null when it may adopt the checkpoint.</summary>
        internal static string RestoreProblem(Checkpoint checkpoint, LocalRace scratch)
        {
            if (checkpoint.State.Length > 8192) return "longer than a receiver accepts";
            try { CompactCheckpoint.Restore(scratch, Convert.FromBase64String(checkpoint.State)); }
            catch (FormatException e) { return e.Message; }
            if (scratch.Hash() != checkpoint.Hash) return "another hash";
            if (scratch.Tick != checkpoint.Tick) return "another tick";
            if (scratch.Snapshot().Cars.Any(car => car.QueuedHop || car.QueuedThrust)) return "a queued press";
            if (checkpoint.Acks.Count != scratch.Cars.Count) return "not one ack per seat";
            for (int i = 0; i < checkpoint.Pending.Count; i++)
            {
                var press = checkpoint.Pending[i];
                if (press.Tick < checkpoint.Tick || press.Sequence > checkpoint.Acks[press.Seat]) return "a pending press out of range";
                if (i > 0 && PressJudge.Compare(checkpoint.Pending[i - 1], press) >= 0) return "pending presses out of order";
            }
            return null;
        }

        [Fact]
        public void ThereAreFortySix() => Assert.Equal(46, RecordedRace.Ids().Length);

        [Theory]
        [MemberData(nameof(Races))]
        public void KeepsEveryHashWhenSentAsMessages(string id)
        {
            var recorded = RecordedRace.Load(id);
            int seats = recorded.Lines.Length;
            var track = Fixtures.Tracks[recorded.Circuit];
            const int Countdown = 60;
            var table = new Table(new RaceRoom(new RoomSetup("room", track, seats, recorded.Laps, recorded.GridRotation, countdownTicks: Countdown)), track)
                .StartRace(recorded.Lines);
            Assert.All(Enumerable.Range(1, seats), c => Assert.Equal(recorded.Lines, ((Start)Assert.Single(table.To(c))).Lines));

            // Every press comes 6 (seat 0) to 1 (seat 5) ticks ahead, inside the early window, so it waits in the room and in
            // its checkpoints and still acts at its recorded tick.
            static long Arrival((long Tick, int Seat, Ability Ability) p) => p.Tick - (6 - p.Seat);
            var arrivals = recorded.Presses.ToLookup(Arrival);
            var sequence = new long[seats];
            var scratch = Fixtures.Scratch(recorded.Circuit, recorded.Lines, recorded.Laps, recorded.GridRotation);
            int checksums = 0, checkpoints = 0, pending = 0, results = 0;
            Finish finish = null;
            Assert.Equal(recorded.Hash(0), table.Room.Race.Hash());
            for (long at = -Countdown; finish == null; at++)
            {
                Assert.True(at <= recorded.Ticks, "the race runs past its recorded end");
                foreach (var p in arrivals[at]) table.Send(p.Seat + 1, new Press(1, p.Seat, p.Tick, p.Ability, ++sequence[p.Seat]));
                table.Advance();
                if (at < 0) continue;
                Assert.Equal(at + 1, table.Room.Race.Tick);
                if (table.Room.Race.Hash() != recorded.Hash(at + 1)) Assert.Fail($"first divergence at tick {at + 1}");
                foreach (var message in table.Last.Sent.Select(s => s.Message))
                    switch (message)
                    {
                        case PressResult r: Assert.Contains(r.Outcome, new[] { Outcome.Fired, Outcome.Recharging, Outcome.Unavailable }); results++; break;
                        case Reject r: Assert.Fail(r.Reason); break;
                        case Checksum c: Assert.Equal((at + 1, recorded.Hash(at + 1)), (c.Tick, c.Hash)); checksums++; break;
                    }
                foreach (var checkpoint in table.To(1).OfType<Checkpoint>())
                {
                    Assert.Equal((CheckpointReason.Scheduled, recorded.Hash(at + 1)), (checkpoint.Reason, checkpoint.Hash));
                    Assert.Null(RestoreProblem(checkpoint, scratch));
                    Assert.Equal(recorded.Presses.Where(p => p.Tick > at && Arrival(p) <= at).OrderBy(p => p.Tick).ThenBy(p => p.Seat).ThenBy(p => p.Ability)
                        .Select(p => (p.Seat, p.Ability, p.Tick)), checkpoint.Pending.Select(p => (p.Seat, p.Ability, p.Tick)));
                    checkpoints++;
                    pending += checkpoint.Pending.Count;
                }
                finish = table.To(1).OfType<Finish>().SingleOrDefault();
            }
            Assert.Equal(recorded.Ticks, finish.Tick);
            Assert.Equal(recorded.Presses.Count, results);
            if (id == "coastal-launch-2p-1l") Assert.True(pending > 0, "no checkpoint carried a waiting press");
            Assert.Equal((recorded.Ticks / 30 * seats, recorded.Ticks / 300), ((long)checksums, (long)checkpoints));
            Assert.All(Enumerable.Range(1, seats), c => Assert.Same(finish, table.To(c).Last()));

            var standings = Fixtures.Json("net", "rules-u2", "standings.json.gz")["races"].AsArray().Single(r => (string)r["id"] == id && (string)r["source"] == "corpus-u2")
                ["samples"].AsArray().Last()["standings"].AsArray();
            Assert.Equal(standings.Select(s => ((int)s["player"], (int)s["rank"], (long?)SharedMath.Round((double)s["finishTime"] * 1000), (long)SharedMath.Round((double)s["progress"] * 100))),
                finish.Standings.Select(s => (s.Seat, s.Rank, s.FinishMs, s.ProgressCm)));
            Assert.All(finish.Standings, s => Assert.Equal((long)SharedMath.Round(recorded.FinishTimes[s.Seat] * 1000), s.FinishMs));
            output.WriteLine($"{recorded.Ticks} ticks, {results} presses, {checkpoints} checkpoints with {pending} pending presses");
        }
    }
}
