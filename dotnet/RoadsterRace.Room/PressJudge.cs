using System;
using System.Collections.Generic;

namespace RoadsterRace.Room
{
    /// <summary>Section 6 of the contract: what happens to a press when it arrives.</summary>
    public static class PressJudge
    {
        public readonly struct Verdict
        {
            /// <summary>Null when accepted, else the receipt outcome.</summary>
            public string Refusal { get; }
            /// <summary>The effective tick when accepted, else the server's next tick.</summary>
            public long Tick { get; }
            public long LastSequence { get; }
            public Verdict(string refusal, long tick, long lastSequence) { Refusal = refusal; Tick = tick; LastSequence = lastSequence; }
        }

        /// <param name="round">The current round; 0 before the first.</param>
        /// <param name="racing">The round has started, countdown included, and has not finished.</param>
        /// <param name="serverTick">The next tick to simulate; 0 during the countdown.</param>
        /// <param name="waiting">Accepted presses that no step has applied yet, of every seat.</param>
        public static Verdict Judge(Press press, long round, bool racing, long serverTick, long lastSequence, IReadOnlyList<PendingPress> waiting, Timing timing)
        {
            if (press.Round != round || !racing) return new Verdict(Outcome.NotRacing, serverTick, lastSequence);
            if (press.Sequence <= lastSequence) return new Verdict(Outcome.Duplicate, serverTick, lastSequence);
            // From here on the sequence is used up, whatever the answer.
            if (press.Tick < serverTick - timing.LateTicks) return new Verdict(Outcome.TooLate, serverTick, press.Sequence);
            if (press.Tick > serverTick + timing.EarlyTicks) return new Verdict(Outcome.TooEarly, serverTick, press.Sequence);
            foreach (var other in waiting)
                if (other.Seat == press.Seat && other.Ability == press.Ability) return new Verdict(Outcome.Duplicate, serverTick, press.Sequence);
            return new Verdict(null, Math.Max(press.Tick, serverTick), press.Sequence);
        }

        /// <summary>Application order: tick, then seat, then ability (section 6.2).</summary>
        public static int Compare(PendingPress a, PendingPress b)
        {
            int order = a.Tick.CompareTo(b.Tick);
            if (order == 0) order = a.Seat.CompareTo(b.Seat);
            return order != 0 ? order : a.Ability.CompareTo(b.Ability);
        }
    }
}
