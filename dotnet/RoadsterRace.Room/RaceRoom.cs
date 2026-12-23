using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using RoadsterRace.Core.Determinism;
using RoadsterRace.Core.Geometry;
using RoadsterRace.Core.Route;
using RoadsterRace.Core.Rules;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;

namespace RoadsterRace.Room
{
    /// <summary>One thing that happened since the last boundary: a message, a lost connection or a finished line job.</summary>
    public readonly struct RoomInput
    {
        public int Connection { get; }
        /// <summary>Null when the connection was lost.</summary>
        public ClientMessage Message { get; }
        public LineJob Job { get; }

        private RoomInput(int connection, ClientMessage message, LineJob job) { Connection = connection; Message = message; Job = job; }

        /// <param name="connection">The host's number for the socket: above 0 and never used again.</param>
        public static RoomInput Received(int connection, ClientMessage message) => new RoomInput(connection, message, null);
        public static RoomInput Dropped(int connection) => new RoomInput(connection, null, null);
        public static RoomInput Checked(LineJob job) => new RoomInput(0, null, job);
    }

    public readonly struct Sent
    {
        public int Connection { get; }
        public ServerMessage Message { get; }
        public Sent(int connection, ServerMessage message) { Connection = connection; Message = message; }
    }

    /// <summary>What the host does after one boundary: send in order, then close, and run the jobs.</summary>
    public sealed class RoomOutput
    {
        public List<Sent> Sent { get; } = new List<Sent>();
        public List<int> Closed { get; } = new List<int>();
        public List<LineJob> Jobs { get; } = new List<LineJob>();
    }

    /// <summary>
    /// NET-03.1.2: one native race room, from the first join to the result, in virtual time. The host calls
    /// <see cref="Advance"/> once per 60 Hz tick boundary with everything that arrived since the last one; the room never
    /// reads a clock, opens a socket or starts a thread, and one thread at a time may use it. The order inside a boundary is
    /// that of docs/NET_PROTOCOL_V1.md section 6.
    /// </summary>
    public class RaceRoom
    {
        private const int Nobody = 0;

        internal sealed class Seat
        {
            public string Id, Key;
            /// <summary>The seat's one live connection, or <see cref="Nobody"/>.</summary>
            public int Connection;
            public long LastSequence;
            /// <summary>The newest line sent. A worker may still be checking it: read its result only after it came back.</summary>
            public LineJob Line;
            /// <summary>The accepted line's route; null until the newest line is accepted.</summary>
            public CompiledRoute Route;
            public int DroppedTicks;
            /// <summary>Left during the race: the car drives on, but nobody can take the seat again.</summary>
            public bool Released;
        }

        private readonly RoomSetup setup;
        private readonly VersionSet versions;
        private Seat[] seats;
        private Seat host;
        /// <summary>Free seats the start does not wait for, because their player left (Q226 A); a new player ends that.</summary>
        private readonly HashSet<int> givenUp = new HashSet<int>();
        private readonly List<PendingPress> waiting = new List<PendingPress>();
        private LocalRace race;
        private Start start;
        private Finish finish;
        private int countdown;
        private RoomOutput output;

        public RaceRoom(RoomSetup setup)
        {
            this.setup = setup ?? throw new ArgumentNullException(nameof(setup));
            if (!setup.Timing.Valid) throw new ArgumentException("The timing breaks section 6.");
            versions = VersionSet.Of(setup.Track);
            seats = new Seat[setup.Seats];
        }

        /// <summary>0 before the race, then 1: the prototype runs one race.</summary>
        public int Round => start == null ? 0 : start.Round;
        public bool Finished => finish != null;
        /// <summary>Nobody holds a seat, so the host can drop the room.</summary>
        public bool Empty => seats.All(s => s == null || s.Released);
        internal LocalRace Race => race;
        internal IReadOnlyList<Seat> Seats => seats;

        /// <summary>The next tick to simulate; 0 during the countdown.</summary>
        private long Tick => race == null ? 0 : (long)race.Tick;

        /// <summary>What a `pong` built at the next boundary says: that boundary's tick, negative during the countdown.</summary>
        public long Clock => countdown > 0 ? -countdown : Tick;

        /// <summary>Runs one tick boundary.</summary>
        public RoomOutput Advance(IReadOnlyList<RoomInput> inputs)
        {
            output = new RoomOutput();
            var joined = new List<Seat>();
            foreach (var input in inputs)
                if (input.Message is Join join && TakeSeat(input.Connection, join) is Seat seat && !joined.Contains(seat)) joined.Add(seat);

            var presses = new List<(int Connection, Press Press)>();
            var others = new List<RoomInput>();
            var gone = new HashSet<int>();
            foreach (var input in inputs)
            {
                if (input.Message is Join || gone.Contains(input.Connection)) continue;
                if (input.Message is Press press) presses.Add((input.Connection, press));
                else others.Add(input);
                // Nothing counts after a `leave` or a lost connection.
                if (input.Job == null && (input.Message == null || input.Message is Leave)) gone.Add(input.Connection);
            }
            JudgeAndBootstrap(presses, joined);
            foreach (var input in others) Handle(input);

            if (race == null) { ExpireDropped(); TryStart(); }
            else if (countdown > 0) countdown--;
            else if (finish == null) Step();
            return output;
        }

        // ---- Joins, fencing and seats.

        /// <summary>The seat this join gives the connection, or null when it is refused.</summary>
        private Seat TakeSeat(int connection, Join join)
        {
            Seat Refuse(string reason, string detail, VersionSet server = null) { Send(connection, new Reject(reason, detail, server)); return null; }
            if (SeatOf(connection) != null) return Refuse(RejectReason.BadMessage, "already joined");
            if (!versions.Matches(join.Versions)) return Refuse(RejectReason.VersionMismatch, null, versions);
            if (join.SeatId != null || join.SeatKey != null)
            {
                var held = seats.FirstOrDefault(s => s != null && !s.Released && s.Id == join.SeatId && SameKey(s.Key, join.SeatKey));
                if (held == null) return Refuse(RejectReason.NotYourSeat, "seat identity");
                // From here on the old connection holds no seat, so nothing that still arrives on it counts (section 7.2).
                if (held.Connection != Nobody) output.Closed.Add(held.Connection);
                held.Connection = connection;
                return held;
            }
            if (race != null) return Refuse(RejectReason.RoomFull, "the race has started");
            int free = Array.IndexOf(seats, null);
            if (free < 0) return Refuse(RejectReason.RoomFull, null);
            var seat = seats[free] = new Seat { Id = "s-" + Secret(8), Key = Secret(16), Connection = connection };
            host ??= seat;
            givenUp.Remove(free);
            return seat;
        }

        private static string Secret(int bytes)
        {
            var data = new byte[bytes];
            RandomNumberGenerator.Fill(data);
            return string.Concat(data.Select(b => b.ToString("x2")));
        }

        private static bool SameKey(string key, string offered) =>
            offered != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(offered));

        /// <summary>The seat a connection speaks for; null for one that never joined, was fenced or has left.</summary>
        internal virtual Seat SeatOf(int connection) =>
            connection == Nobody ? null : seats.FirstOrDefault(s => s != null && s.Connection == connection);

        private int NumberOf(Seat seat) => Array.IndexOf(seats, seat);

        private void Release(Seat seat)
        {
            if (seat.Connection != Nobody) output.Closed.Add(seat.Connection);
            seat.Connection = Nobody;
            // The other phones simulate this car too, so a started race keeps it and its accepted presses.
            if (race != null) { seat.Released = true; return; }
            int number = NumberOf(seat);
            seat.Line?.Cancel();
            seats[number] = null;
            givenUp.Add(number);
            if (host == seat) host = seats.FirstOrDefault(s => s != null);
        }

        private void ExpireDropped()
        {
            foreach (var seat in seats.Where(s => s != null).ToArray())
            {
                seat.DroppedTicks = seat.Connection == Nobody ? seat.DroppedTicks + 1 : 0;
                if (seat.DroppedTicks >= setup.HoldTicks) Release(seat);
            }
        }

        // ---- The start.

        private void TryStart()
        {
            var players = seats.Where(s => s != null).ToArray();
            int needed = Math.Max(Math.Min(RoomSetup.MinLiveSeats, setup.Seats), setup.Seats - givenUp.Count);
            if (players.Length < needed || players.Any(s => s.Route == null)) return;
            // Q226 A: numbers stay fixed while players draw and close up only now, when no `line` can still be under way.
            bool renumbered = seats.Take(players.Length).Contains(null);
            seats = players;
            var track = setup.Track;
            race = new LocalRace(players.Select(s => s.Route).ToArray(), track, new TrackQueries(track), setup.Laps, setup.GridRotation);
            countdown = setup.CountdownTicks;
            if (renumbered) foreach (var seat in seats) Send(seat.Connection, WelcomeFor(seat));
            start = new Start(1, track.Id, setup.Laps, setup.CountdownTicks, setup.GridRotation, setup.Timing, players.Select(s => s.Line.Samples).ToArray());
            Broadcast(start);
        }

        private Welcome WelcomeFor(Seat seat) => new Welcome(NumberOf(seat), seat.Id, seat.Key, setup.Code, NumberOf(host), Round, seat.LastSequence, versions);

        // ---- Messages.

        /// <summary>
        /// The whole batch is judged seat by seat before any bootstrap is built, so the result does not depend on which
        /// connection the server read first.
        /// </summary>
        internal virtual void JudgeAndBootstrap(List<(int Connection, Press Press)> presses, List<Seat> joined)
        {
            foreach (var (connection, press) in presses.OrderBy(p => SeatOf(p.Connection) is Seat s ? NumberOf(s) : -1)) Judge(connection, press, joined);
            foreach (var seat in joined.OrderBy(NumberOf)) Bootstrap(seat);
        }

        internal void Judge(int connection, Press press, IReadOnlyCollection<Seat> joined)
        {
            var seat = SeatOf(connection);
            if (seat == null) return;
            int number = NumberOf(seat);
            if (press.Seat != number) { Send(connection, new Reject(RejectReason.NotYourSeat)); return; }
            var verdict = PressJudge.Judge(press, Round, race != null && finish == null, Tick, seat.LastSequence, waiting, setup.Timing);
            seat.LastSequence = verdict.LastSequence;
            if (verdict.Refusal != null)
            {
                Send(connection, new PressResult(press.Round, press.Sequence, press.Ability, verdict.Refusal, verdict.Tick));
                return;
            }
            waiting.Add(new PendingPress(number, press.Ability, press.Sequence, verdict.Tick));
            // A seat that joins at this boundary finds the press in its checkpoint's pending list instead.
            foreach (var other in seats)
                if (!joined.Contains(other)) Send(other.Connection, new Relay(Round, number, press.Ability, press.Sequence, verdict.Tick));
        }

        internal void Bootstrap(Seat seat)
        {
            Send(seat.Connection, WelcomeFor(seat));
            if (race == null) return;
            Send(seat.Connection, start);
            Send(seat.Connection, CheckpointNow(CheckpointReason.Bootstrap));
            if (finish != null) Send(seat.Connection, finish);
        }

        private void Handle(RoomInput input)
        {
            if (input.Job != null) { TakeLine(input.Job); return; }
            var seat = SeatOf(input.Connection);
            if (seat == null) return;
            switch (input.Message)
            {
                case null: seat.Connection = Nobody; break;
                case Leave _: Release(seat); break;
                // Before the start there is no race clock to report.
                case Ping ping when race != null: Send(input.Connection, new Pong(ping.Id, ping.ClientMs, Clock)); break;
                case Resync resync when race != null && resync.Round == Round: Send(input.Connection, CheckpointNow(CheckpointReason.Resync)); break;
                case Line line when line.Seat != NumberOf(seat): Send(input.Connection, new Reject(RejectReason.NotYourSeat)); break;
                case Line line when race != null || line.Round != 1: Send(input.Connection, new Reject(RejectReason.BadLine, "round")); break;
                case Line line:
                    seat.Route = null;
                    seat.Line?.Cancel();
                    output.Jobs.Add(seat.Line = new LineJob(line.Samples, setup.Track, seat));
                    break;
            }
        }

        private void TakeLine(LineJob job)
        {
            var seat = seats.FirstOrDefault(s => s != null && s.Line == job);
            if (seat == null) return;
            seat.Route = job.Route;
            if (job.Refusal != null) Send(seat.Connection, job.Refusal);
        }

        // ---- The race.

        private void Step()
        {
            long tick = Tick;
            var due = waiting.Where(p => p.Tick == tick).ToList();
            due.Sort(PressJudge.Compare);
            waiting.RemoveAll(p => p.Tick == tick);
            foreach (var press in due) { if (press.Ability == Ability.Hop) race.PressHop(press.Seat); else race.PressThrust(press.Seat); }
            race.Step();
            race.DrainEvents();
            foreach (var press in due)
                Send(seats[press.Seat].Connection, new PressResult(Round, press.Sequence, press.Ability,
                    race.Cars[press.Seat].TakeOutcome(Abilities.Name(press.Ability)) ?? Outcome.Unavailable, press.Tick));
            if (Tick % setup.Timing.ChecksumEvery == 0) Broadcast(new Checksum(Round, Tick, race.Hash()));
            if (Tick % setup.Timing.CheckpointEvery == 0) Broadcast(CheckpointNow(CheckpointReason.Scheduled));
            if (!race.Finished && Tick < setup.TickLimit) return;
            // Rounded as the live room does (src/duels/protocol.ts).
            finish = new Finish(Round, Tick, new RaceStandings(race).Standings().Select(s => new FinishPlace(s.Player, s.Rank,
                s.Finished ? (long)SharedMath.Round(s.FinishTime.Value * 1000) : (long?)null, (long)SharedMath.Round(s.Progress * 100))).ToArray());
            Broadcast(finish);
        }

        private Checkpoint CheckpointNow(string reason) => new Checkpoint(Round, reason, Tick, race.Hash(),
            Convert.ToBase64String(CompactCheckpoint.Encode(race)), seats.Select(s => s.LastSequence).ToArray(), Pending());

        /// <summary>The accepted presses the next steps will apply, in application order.</summary>
        internal virtual List<PendingPress> Pending()
        {
            var pending = new List<PendingPress>(waiting);
            pending.Sort(PressJudge.Compare);
            return pending;
        }

        private void Send(int connection, ServerMessage message)
        {
            if (connection != Nobody) output.Sent.Add(new Sent(connection, message));
        }

        private void Broadcast(ServerMessage message)
        {
            foreach (var seat in seats) Send(seat.Connection, message);
        }
    }
}
