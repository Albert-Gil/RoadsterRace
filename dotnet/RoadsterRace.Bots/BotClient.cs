using System;
using System.Collections.Generic;
using System.Linq;
using RoadsterRace.Core.Simulation;
using RoadsterRace.Core.Track;
using RoadsterRace.Room;

namespace RoadsterRace.Bots
{
    /// <summary>
    /// One headless player without a socket or a clock: messages and times go in, messages come out. It keeps the client rules
    /// that the server depends on (sections 6.1 and 7): the pings and the lead, sequences, checking a `start` or checkpoint
    /// before using it, and pressing nothing until a bootstrap is complete. It simulates only after the race
    /// (<see cref="Replay"/>); a live, rewinding client is NET-03.2.
    /// </summary>
    internal sealed class BotClient
    {
        private const double TickMs = 1000.0 / 60;
        private const int PingsAtFirst = 3, PingEveryTicksAtFirst = 6, PingEveryTicks = 30, KeptSamples = 8;

        private readonly TrackDefinition track;
        private readonly string line;
        private readonly (long Tick, Ability Ability)[] plan;
        private readonly Queue<ClientMessage> outgoing = new Queue<ClientMessage>();
        private readonly List<(double ClientMs, double RoundTrip, double Tick)> samples = new List<(double, double, double)>();
        private readonly Dictionary<long, long> unanswered = new Dictionary<long, long>();
        private int nextPlanned, pongs, pings, lost;
        private double nextPing, staleBefore;
        private long sequence, floor;
        private bool live, asked, lineSent, returning, racing;
        private LocalRace scratch;

        public BotClient(TrackDefinition track, string line, IEnumerable<(long Tick, Ability Ability)> plan)
        {
            this.track = track;
            this.line = line;
            this.plan = plan.OrderBy(p => p.Tick).ToArray();
        }

        /// <summary>The newest `welcome`. It holds the seat key, so it never goes into a report.</summary>
        public Welcome Identity { get; private set; }
        public List<Segment> Segments { get; } = new List<Segment>();
        private Segment Current => Segments.Count == 0 ? null : Segments[^1];
        public Finish Finish { get; private set; }
        public List<string> Problems { get; } = new List<string>();
        public int Planned => plan.Length;
        public int Sent, OnTime, Retimed, Rejected, Resyncs;
        /// <summary>Planned presses that were never sent: due while away, due only after the race was over, or due before that and missed (a stalled machine, or a fault here).</summary>
        public int Skipped, AfterFinish, Missed;
        /// <summary>Refused presses by the server's reason.</summary>
        public Dictionary<string, int> Refused { get; } = new Dictionary<string, int>();
        /// <summary>Presses whose connection, or whose race, ended before the answer came.</summary>
        public int Unanswered => lost + unanswered.Count;
        /// <summary>Racing on this connection, with everything a client needs before it may press.</summary>
        public bool Ready => live && pongs >= PingsAtFirst;
        public bool HasRace => live;
        /// <summary>One per connection.</summary>
        public List<Traffic> Traffic { get; } = new List<Traffic>();
        private Window Window => !live ? Window.Join : !racing ? Window.Countdown : Finish == null ? Window.Racing : Window.After;

        /// <summary>The next message as it goes to the socket, or null.</summary>
        public byte[] Take()
        {
            if (!outgoing.TryDequeue(out var message)) return null;
            byte[] json = BotMessages.Write(message);
            Traffic[^1].Up[Window].Add(json.Length, masked: true);
            return json;
        }

        // ---- Connections.

        public void Create(int seats, int laps) => Join(new Join(VersionSet.Of(track), null, "Bot", "ember", track.Id, laps, seats));
        public void Enter(string room) => Join(new Join(VersionSet.Of(track), room, "Bot", "ember"));
        public void Return() => Join(new Join(VersionSet.Of(track), Identity.Room, "Bot", "ember", seatId: Identity.SeatId, seatKey: Identity.SeatKey));

        public void Leave() => outgoing.Enqueue(new Leave());

        private void Join(Join join)
        {
            outgoing.Clear();
            samples.Clear();
            lost += unanswered.Count;
            unanswered.Clear();
            returning = Segments.Count > 0;
            pongs = pings = 0;
            nextPing = staleBefore = double.NegativeInfinity;
            live = asked = lineSent = racing = false;
            floor = 0;
            Traffic.Add(new Traffic { Returning = Traffic.Count > 0 });
            outgoing.Enqueue(join);
        }

        // ---- Receiving.

        public void Receive(ReadOnlySpan<byte> json, double now)
        {
            var message = BotMessages.Read(json, out string problem);
            // The race begins with the first message that is not the answer to a ping of the countdown; `finish` still belongs to it.
            bool joining = !live;
            if (live && !(message is Pong { Tick: < 0 })) racing = true;
            Traffic[^1].Received(message, json.Length, Window);
            if (problem != null) { Discard("message: " + problem); return; }
            Take(message, now);
            if (joining && message is Start) Traffic[^1].StartAt = now;
            if (joining && live) Traffic[^1].StateAt = now;
            if (message is Finish finish) (Traffic[^1].FinishAt, Traffic[^1].FinishTick) = (now, finish.Tick);
        }

        private void Take(ServerMessage message, double now)
        {
            switch (message)
            {
                case Welcome m:
                    Identity = m;
                    sequence = m.LastSequence;
                    if (m.Round == 0 && !lineSent) { lineSent = true; outgoing.Enqueue(new Line(1, m.Seat, line)); }
                    break;
                case Start m: TakeStart(m); break;
                case Checkpoint m: TakeCheckpoint(m); break;
                case Pong m:
                    if (m.ClientMs >= staleBefore) samples.RemoveAll(s => s.ClientMs < staleBefore);
                    samples.Add((m.ClientMs, now - m.ClientMs, m.Tick + m.Fraction));
                    if (samples.Count > KeptSamples) samples.RemoveAt(0);
                    pongs++;
                    break;
                case Reject m: Problems.Add($"rejected: {m.Reason} {m.Detail}"); break;
                case Relay m when m.Seat == Identity.Seat && Answered(m.Sequence, out long stamped):
                    if (m.Tick == stamped) OnTime++; else { Retimed++; Estimate(now); }
                    Current.Events.Add(m);
                    break;
                case PressResult m when m.Outcome != Outcome.Fired && m.Outcome != Outcome.Recharging && m.Outcome != Outcome.Unavailable:
                    if (Answered(m.Sequence, out _)) Refused[m.Outcome] = Refused.GetValueOrDefault(m.Outcome) + 1;
                    else Problems.Add($"press result {m.Outcome} for press {m.Sequence}, which has its answer");
                    Estimate(now);
                    break;
                case Finish m:
                    for (; nextPlanned < plan.Length; nextPlanned++)
                        if (plan[nextPlanned].Tick >= m.Tick) AfterFinish++; else if (returning) Skipped++; else Missed++;
                    Finish = m;
                    Current.Events.Add(m);
                    break;
                default: if (live) Current.Events.Add(message); break;
            }
        }

        /// <summary>
        /// A press gets its answer, a relay or a refusal. The server judges a connection's presses in order (section 6), so an
        /// earlier one without an answer will never get it.
        /// </summary>
        private bool Answered(long answered, out long stamped)
        {
            if (!unanswered.Remove(answered, out stamped)) return false;
            foreach (long earlier in unanswered.Keys.Where(k => k < answered).ToArray())
            {
                Problems.Add($"no answer to press {earlier}");
                unanswered.Remove(earlier);
                lost++;
            }
            return true;
        }

        private void TakeStart(Start m)
        {
            if (m.Circuit != track.Id || Identity == null || Identity.Seat >= m.Lines.Count || m.Lines[Identity.Seat] != line) { Discard("start: not this race"); return; }
            scratch = Replay.Race(m, track);
            Segments.Add(new Segment { Start = m });
            // After a rejoin, `welcome` names the round, and the race state comes with the bootstrap checkpoint.
            live = Identity.Round == 0;
        }

        private void TakeCheckpoint(Checkpoint m)
        {
            if (Current == null) { Discard("checkpoint: before start"); return; }
            if (m.Round != Current.Start.Round) { Discard("checkpoint: round"); return; }
            // An older one is stale, not wrong.
            if (m.Tick < floor) return;
            if (Replay.RestoreProblem(m, scratch) is string problem) { Discard("checkpoint: " + problem); return; }
            floor = m.Tick;
            if (m.Reason != CheckpointReason.Scheduled) asked = false;
            if (live) { Current.Events.Add(m); return; }
            // The bootstrap, or the answer to the request that followed a bad one.
            Current.Bootstrap = m;
            live = true;
        }

        /// <summary>Section 7.1: what fails a check is dropped before it changes anything, and asked for again, once at a time.</summary>
        private void Discard(string problem)
        {
            Rejected++;
            Problems.Add(problem);
            AskResync();
        }

        public void AskResync()
        {
            if (Current == null || asked) return;
            asked = true;
            Resyncs++;
            outgoing.Enqueue(new Resync(Current.Start.Round, floor));
        }

        // ---- Time.

        /// <summary>A press missed its tick, so the clock estimate may be old: ask again and forget the older samples.</summary>
        private void Estimate(double now) { staleBefore = now; nextPing = now; }

        /// <summary>The tick this client would simulate now (section 6.1): the server's clock when a ping arrived, plus the time since it left, plus the margin.</summary>
        public long Target(double now)
        {
            var best = samples.OrderBy(s => s.RoundTrip).First();
            return (long)Math.Floor(best.Tick + (now - best.ClientMs) / TickMs + Current.Start.Timing.MarginTicks);
        }

        /// <summary>Call this every few milliseconds: it pings, and presses what is due.</summary>
        public void Run(double now)
        {
            if (Current == null || Finish != null) return;
            if (now >= nextPing)
            {
                outgoing.Enqueue(new Ping("p" + ++pings, now));
                nextPing = now + (pongs < PingsAtFirst ? PingEveryTicksAtFirst : PingEveryTicks) * TickMs;
            }
            if (!Ready) return;
            long target = Target(now);
            // What the player would have pressed while disconnected is not sent.
            if (returning) for (; nextPlanned < plan.Length && plan[nextPlanned].Tick < target; nextPlanned++) Skipped++;
            returning = false;
            for (; nextPlanned < plan.Length && plan[nextPlanned].Tick <= target; nextPlanned++)
            {
                var (tick, ability) = plan[nextPlanned];
                unanswered[++sequence] = tick;
                Sent++;
                outgoing.Enqueue(new Press(Current.Start.Round, Identity.Seat, tick, ability, sequence));
            }
        }
    }
}
