using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.WebSockets;
using System.Threading;
using RoadsterRace.Room;

namespace RoadsterRace.Server
{
    /// <summary>
    /// One room in real time. Sockets and line workers only <see cref="Post"/>; one thread runs the boundaries, by default the
    /// room's own, so a slow room never delays another. An error in a room closes that room alone.
    /// </summary>
    internal sealed class RoomHost
    {
        /// <summary>The live server's limit for catching up after a stall. What is older is dropped: the race then pauses that long.</summary>
        private const int MaxCatchUpTicks = RoomSetup.TicksPerSecond / 4;

        /// <summary>The race clock as of one boundary, for answering a `ping` on the receiving thread.</summary>
        private sealed class ClockReading
        {
            public long At, Tick;
            public bool Running;
        }

        private readonly RaceRoom room;
        private readonly ServerParts server;
        private readonly ServerOptions options;
        private readonly ServerStats stats;
        private readonly Action<RoomHost> closed;

        private readonly object gate = new object();
        private List<(RoomInput Input, Connection From, int Bytes)> inbox = new List<(RoomInput, Connection, int)>();
        private long posted, postedLost;
        private bool over;
        private volatile bool stopping;

        // Only the room's thread uses these.
        private readonly Dictionary<int, Connection> members = new Dictionary<int, Connection>();
        private readonly HashSet<int> seated = new HashSet<int>();
        private long origin, boundary, emptySince = -1, finishedSince = -1;
        private bool everSeated, started;
        private (ServerMessage Message, byte[] Bytes) written;
        private byte[] startBytes;

        private volatile ClockReading clock;

        public string Code { get; }

        /// <param name="now">A time in ticks of <see cref="Stopwatch"/>; the first boundary is due then.</param>
        /// <param name="closed">Called once, when the room is over.</param>
        public RoomHost(string code, RaceRoom room, long now, ServerParts server, Action<RoomHost> closed)
        {
            Code = code; this.room = room; origin = now; this.server = server; options = server.Options; stats = server.Stats; this.closed = closed;
        }

        internal RaceRoom Room => room;
        public bool Over { get { lock (gate) return over; } }
        /// <summary>Everything ever posted, for tests that wait until it has arrived: messages and checked lines, and ended connections.</summary>
        internal (long Messages, long Lost) Posted { get { lock (gate) return (posted - postedLost, postedLost); } }
        internal long NextDue => Due(boundary);

        // ---- From any thread.

        /// <summary>Queues something for the next boundary; false when the room is over.</summary>
        public bool Post(RoomInput input, Connection from, int bytes)
        {
            lock (gate)
            {
                if (over) return false;
                inbox.Add((input, from, bytes));
                posted++;
                if (input.Message == null && input.Job == null) postedLost++;
                return true;
            }
        }

        /// <summary>
        /// The race clock at a moment: S at the boundary that simulates tick S, rising evenly to S + 1 at the next one. False
        /// before `start`.
        /// </summary>
        public bool TryReadClock(long now, out long tick, out double fraction)
        {
            var reading = clock;
            tick = 0;
            fraction = 0;
            if (reading == null) return false;
            tick = reading.Tick;
            if (!reading.Running) return true;
            long elapsed = Math.Clamp(now - reading.At, 0, MaxCatchUpTicks * Stopwatch.Frequency / RoomSetup.TicksPerSecond) * RoomSetup.TicksPerSecond;
            tick += elapsed / Stopwatch.Frequency;
            fraction = (double)(elapsed % Stopwatch.Frequency) / Stopwatch.Frequency;
            return true;
        }

        // ---- The room's thread.

        public void RunOwnThread() => new Thread(() =>
        {
            while (!Over)
            {
                if (stopping) { End(WebSocketCloseStatus.EndpointUnavailable, "server-stopping"); return; }
                long wait = Due(boundary) - Stopwatch.GetTimestamp();
                if (wait > 0) Thread.Sleep((int)Math.Max(1, wait * 1000 / Stopwatch.Frequency));
                else Pump(Stopwatch.GetTimestamp());
            }
        }) { IsBackground = true, Name = "room" }.Start();

        public void Stop() => stopping = true;

        /// <summary>Whole-number arithmetic from one origin, so 60 boundaries are exactly one second.</summary>
        private long Due(long n) => origin + n * Stopwatch.Frequency / RoomSetup.TicksPerSecond;

        /// <summary>Runs every boundary that is due.</summary>
        public void Pump(long now)
        {
            long behind = now - Due(boundary), most = MaxCatchUpTicks * Stopwatch.Frequency / RoomSetup.TicksPerSecond;
            if (behind < 0) return;
            long discarded = Math.Max(0, behind - most);
            origin += discarded;
            stats.Behind(Span(behind), Span(discarded));
            while (Due(boundary) <= now && !Over)
            {
                stats.Late.Add(Span(now - Due(boundary)));
                try { RunBoundary(); }
                catch (Exception e)
                {
                    server.Log.Fault("room-failed", e);
                    Interlocked.Increment(ref stats.RoomsFailed);
                    End(WebSocketCloseStatus.InternalServerError, "room-failed");
                }
            }
        }

        private static TimeSpan Span(long stopwatchTicks) => TimeSpan.FromSeconds((double)stopwatchTicks / Stopwatch.Frequency);

        private void RunBoundary()
        {
            List<(RoomInput Input, Connection From, int Bytes)> batch;
            lock (gate) { batch = inbox; inbox = new List<(RoomInput, Connection, int)>(); }
            var inputs = new RoomInput[batch.Count];
            var joining = new List<(Connection From, bool Again)>();
            for (int i = 0; i < inputs.Length; i++)
            {
                inputs[i] = batch[i].Input;
                batch[i].From?.Taken(batch[i].Bytes);
                if (!(inputs[i].Message is Join join)) continue;
                members[batch[i].From.Id] = batch[i].From;
                joining.Add((batch[i].From, join.SeatId != null));
            }

            long began = Stopwatch.GetTimestamp();
            var output = room.Advance(inputs);
            long ran = Stopwatch.GetTimestamp();

            var refusals = new Dictionary<int, Reject>();
            foreach (var sent in output.Sent)
            {
                if (sent.Message is Welcome && members.ContainsKey(sent.Connection)) seated.Add(sent.Connection);
                // The first one answers the `join`.
                if (sent.Message is Reject reject) refusals.TryAdd(sent.Connection, reject);
            }
            // Before anything is sent: a refused client may answer at once with another `join`, which must find its connection free.
            var refused = new Dictionary<int, Connection>();
            foreach (var (connection, again) in joining)
            {
                if (seated.Contains(connection.Id)) { everSeated = true; Interlocked.Increment(ref again ? ref stats.Rejoins : ref stats.Joins); continue; }
                // Not refused: another return for its seat arrived at this same boundary and won. It stays a member, to be closed below.
                if (output.Closed.Contains(connection.Id)) continue;
                refused[connection.Id] = connection;
                Forget(connection.Id);
                if (refusals.TryGetValue(connection.Id, out var refusal) && refusal.Reason == RejectReason.NotYourSeat) server.Limiter.Wrong(connection.Address);
                connection.Room = null;
            }
            var starting = new List<Connection>();
            foreach (var sent in output.Sent)
            {
                if (!members.TryGetValue(sent.Connection, out var to) && !refused.TryGetValue(sent.Connection, out to)) continue;
                if (sent.Message is Reject reject) stats.Rejected(reject.Reason);
                if (sent.Message is Start) starting.Add(to);
                to.Send(Bytes(sent.Message), counted: !(sent.Message is Start));
            }
            foreach (int gone in output.Closed) if (members.TryGetValue(gone, out var fenced)) { Forget(gone); fenced.Close(WebSocketCloseStatus.NormalClosure, "seat-released"); }
            foreach (var item in batch) if (item.Input.Job == null && item.Input.Message == null) Forget(item.From.Id);
            foreach (var job in output.Jobs) server.Lines.Add(job, done => Post(RoomInput.Checked(done), null, 0));

            if (room.Round > 0)
            {
                if (!started) { started = true; Interlocked.Increment(ref stats.RacesStarted); }
                // Published after this boundary's messages are queued, so a `pong` never comes before `start` or a bootstrap.
                // The next boundary says `room.Clock`, so this one was one tick before it.
                clock = room.Finished ? new ClockReading { Tick = room.Clock } : new ClockReading { At = Due(boundary), Tick = room.Clock - 1, Running = true };
                foreach (var connection in starting) connection.HasStart = true;
            }
            stats.Boundary.Add(Stopwatch.GetElapsedTime(began, ran));
            stats.Sending.Add(Stopwatch.GetElapsedTime(ran));
            boundary++;
            EndWhenDone();
        }

        /// <summary>A message to several seats is written once, and `start` once per race.</summary>
        private byte[] Bytes(ServerMessage message)
        {
            if (message is Start) return startBytes ??= ServerMessageWriter.Write(message);
            if (written.Message != message) written = (message, ServerMessageWriter.Write(message));
            return written.Bytes;
        }

        private void Forget(int connection) { members.Remove(connection); seated.Remove(connection); }

        private void EndWhenDone()
        {
            bool Held(ref long since, bool condition, TimeSpan hold)
            {
                if (!condition) { since = -1; return false; }
                if (since < 0) since = boundary;
                return boundary - since >= hold.TotalSeconds * RoomSetup.TicksPerSecond;
            }
            if (room.Finished && finishedSince < 0) Interlocked.Increment(ref stats.RacesFinished);
            // A room everybody left is over at once. One that everybody lost waits, or a shared network failure would end the race.
            if (everSeated && room.Empty) End(WebSocketCloseStatus.NormalClosure, "room-empty");
            else if (Held(ref emptySince, members.Count == 0, options.EmptyRoomHold)) End(WebSocketCloseStatus.NormalClosure, "room-empty");
            else if (Held(ref finishedSince, room.Finished, options.FinishedRoomHold)) End(WebSocketCloseStatus.NormalClosure, "race-over");
            else if (!started && boundary >= options.MaxWaitForStart.TotalSeconds * RoomSetup.TicksPerSecond) End(WebSocketCloseStatus.NormalClosure, "never-started");
        }

        /// <summary>Closes the room and everybody in it. From the room's thread, or once that thread has stopped.</summary>
        public void End(WebSocketCloseStatus status, string why)
        {
            List<(RoomInput Input, Connection From, int Bytes)> left;
            lock (gate)
            {
                if (over) return;
                over = true;
                left = inbox;
                inbox = new List<(RoomInput, Connection, int)>();
            }
            clock = null;
            foreach (var member in members.Values.ToArray()) member.Close(status, why);
            // A `join` that arrived just too late may try another room.
            foreach (var item in left)
            {
                item.From?.Taken(item.Bytes);
                if (!(item.Input.Message is Join) || members.ContainsKey(item.From.Id)) continue;
                item.From.Room = null;
                item.From.Refuse(new Reject(RejectReason.RoomNotFound));
            }
            members.Clear();
            closed(this);
            server.Log.Event("room-closed", ("why", why), ("boundaries", boundary));
        }
    }
}
